using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace WFAS.Runtime
{
    // Signal must schedule a future host callback, never invoke DrainOne inline.
    // The host owns context validation and calls DrainOne only in valid API context.
    public sealed class RequestQueue<TContext> : IDisposable
    {
        private interface IRequest { void Run(TContext context); void Fail(Exception error); }
        private sealed class Request<TResult> : IRequest
        {
            private readonly Func<TContext,CancellationToken,TResult> work;
            private readonly CancellationToken token;
            private readonly TaskCompletionSource<TResult> completion =
                new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            private CancellationTokenRegistration registration;
            public Request(Func<TContext,CancellationToken,TResult> work,CancellationToken token)
            {
                this.work=work; this.token=token;
                registration=token.Register(()=>completion.TrySetCanceled());
            }
            public Task<TResult> Task => completion.Task;
            public void Run(TContext context)
            {
                // Stop cancellation callback before executing: running work cancels cooperatively.
                registration.Dispose();
                if(completion.Task.IsCompleted) return;
                try { token.ThrowIfCancellationRequested(); completion.TrySetResult(work(context,token)); }
                catch(OperationCanceledException) when(token.IsCancellationRequested) { completion.TrySetCanceled(); }
                catch(Exception e) { completion.TrySetException(e); }
            }
            public void Fail(Exception error) { registration.Dispose(); completion.TrySetException(error); }
        }
        private readonly object gate=new object();
        private readonly Queue<IRequest> pending=new Queue<IRequest>();
        private readonly Func<bool> signal;
        private bool scheduled, running, disposed;
        public RequestQueue(Func<bool> signal) { this.signal=signal??throw new ArgumentNullException(nameof(signal)); }
        public Task<TResult> Enqueue<TResult>(Func<TContext,CancellationToken,TResult> work,CancellationToken token=default(CancellationToken))
        {
            if(work==null) throw new ArgumentNullException(nameof(work));
            lock(gate)
            {
                if(disposed) throw new ObjectDisposedException(nameof(RequestQueue<TContext>));
                var request=new Request<TResult>(work,token);
                pending.Enqueue(request);
                Schedule();
                return request.Task;
            }
        }
        private void Schedule()
        {
            if(disposed || scheduled || running || pending.Count==0) return;
            scheduled=true;
            try { if(signal()) return; }
            catch(Exception e) { Reject(e); return; }
            Reject(new InvalidOperationException("Host rejected request signal."));
        }
        private void Reject(Exception error)
        {
            scheduled=false;
            while(pending.Count>0) pending.Dequeue().Fail(error);
        }
        // A deferred host signal may fail after Schedule has returned.
        public void RejectScheduled(Exception error)
        {
            if(error==null)throw new ArgumentNullException(nameof(error));
            lock(gate) { if(scheduled && !running) Reject(error); }
        }
        public bool DrainOne(TContext context)
        {
            IRequest request;
            lock(gate)
            {
                if(running) throw new InvalidOperationException("Reentrant host callback.");
                scheduled=false;
                if(disposed || pending.Count==0) return false;
                running=true;
                request=pending.Dequeue();
            }
            try { request.Run(context); }
            finally { lock(gate) { running=false; Schedule(); } }
            return true;
        }
        public bool IsBusy { get { lock(gate) return running || pending.Count>0; } }
        public void Dispose()
        {
            lock(gate)
            {
                if(disposed) return;
                disposed=true;
                Reject(new ObjectDisposedException(nameof(RequestQueue<TContext>)));
            }
        }
    }
}
