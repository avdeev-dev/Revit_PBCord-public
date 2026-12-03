using System;
using System.Threading;
using System.Threading.Tasks;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
using WFAS.Runtime;
using System.Windows.Threading;

namespace WFAS.Revit
{
    // Construct and dispose on the Revit UI thread in valid API context.
    // Enqueue delegates must be synchronous and return detached data, not API objects.
    public sealed class ExternalEventQueue : IExternalEventHandler, IDisposable
    {
        private readonly ExternalEvent externalEvent;
        private readonly RequestQueue<UIApplication> queue;
        private bool disposed;
        private readonly Dispatcher dispatcher;
        private readonly object lifecycle = new object();
        public ExternalEventQueue()
        {
            dispatcher = Dispatcher.CurrentDispatcher;
            externalEvent = ExternalEvent.Create(this);
            queue = new RequestQueue<UIApplication>(ScheduleRaise);
        }
        private bool ScheduleRaise()
        {
            if(dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)return false;
            var operation=dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(() =>
            {
                try
                {
                    var status=externalEvent.Raise();
                    if(status!=ExternalEventRequest.Accepted)
                        queue.RejectScheduled(new InvalidOperationException("External event signal: "+status));
                }
                catch(Exception e){queue.RejectScheduled(e);}
            }));
            operation.Task.ContinueWith(t =>
            {
                if(t.IsCanceled||t.IsFaulted)queue.RejectScheduled(new InvalidOperationException("Deferred external event signal failed."));
            },TaskScheduler.Default);
            return true;
        }
        public bool IsBusy => queue.IsBusy;
        public Task<TResult> Enqueue<TResult>(Func<UIApplication,CancellationToken,TResult> work, CancellationToken token = default(CancellationToken))
        {
            lock(lifecycle) { if(disposed)throw new ObjectDisposedException(nameof(ExternalEventQueue)); return queue.Enqueue(work,token); }
        }
        // Capture expectedDocument only from a valid API context. Never dereference it on a worker.
        public Task<TResult> EnqueueForDocument<TResult>(Document expectedDocument, Func<UIApplication,Document,CancellationToken,TResult> work, CancellationToken token = default(CancellationToken))
        {
            if(expectedDocument == null) throw new ArgumentNullException(nameof(expectedDocument));
            if(work == null) throw new ArgumentNullException(nameof(work));
            return Enqueue((app,ct) =>
            {
                var active = app.ActiveUIDocument?.Document;
                if(!expectedDocument.IsValidObject || active == null || !active.Equals(expectedDocument))
                    throw new InvalidOperationException("The original document is no longer active.");
                return work(app,active,ct);
            },token);
        }
        public void Execute(UIApplication app) => queue.DrainOne(app);
        public string GetName() => "WFAS request queue";
        public void Dispose()
        {
            dispatcher.VerifyAccess();
            lock(lifecycle)
            {
            if(disposed) return;
            if(queue.IsBusy || externalEvent.IsPending) throw new InvalidOperationException("Wait for pending requests before disposing.");
            queue.Dispose();
            externalEvent.Dispose();
            disposed=true;
            }
        }
    }
}
