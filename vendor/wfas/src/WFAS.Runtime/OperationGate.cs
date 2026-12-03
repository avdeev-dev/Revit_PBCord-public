using System;
using System.Threading;
namespace WFAS.Runtime
{
    // One synchronous operation at a time; cancellation is cooperative.
    public sealed class OperationGate
    {
        readonly object sync=new object();
        Lease active;
        public bool IsBusy { get { lock(sync)return active!=null; } }
        public Lease TryEnter()
        {
            lock(sync){if(active!=null)return null;return active=new Lease(this);}
        }
        public sealed class Lease:IDisposable
        {
            readonly OperationGate owner;
            readonly CancellationTokenSource source=new CancellationTokenSource();
            readonly CancellationToken token;
            internal Lease(OperationGate owner){this.owner=owner;token=source.Token;}
            public CancellationToken Token=>token;
            // Only cooperative polling is supported; do not register blocking callbacks.
            public void RequestCancel()
            {
                lock(owner.sync){if(owner.active==this)source.Cancel();}
            }
            public void Dispose()
            {
                lock(owner.sync){if(owner.active!=this)return;owner.active=null;source.Dispose();}
            }
        }
    }
}
