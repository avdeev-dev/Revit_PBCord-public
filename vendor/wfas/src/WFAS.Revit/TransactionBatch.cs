using System;
using System.Threading;
using Autodesk.Revit.DB;
namespace WFAS.Revit
{
    // Synchronous batch; no transaction group may span host callbacks.
    public static class TransactionBatch
    {
        public static void Run(Document document,string name,Action work,CancellationToken token=default(CancellationToken))
        {
            if(document==null||!document.IsValidObject)throw new ArgumentException("Invalid document.",nameof(document));
            if(work==null)throw new ArgumentNullException(nameof(work));
            if(document.IsReadOnly||document.IsModifiable)throw new InvalidOperationException("Writable document without an open transaction required.");
            token.ThrowIfCancellationRequested();
            using(var group=new TransactionGroup(document,name))
            {
                if(group.Start()!=TransactionStatus.Started)throw new InvalidOperationException("Transaction group did not start.");
                try
                {
                    work();
                    token.ThrowIfCancellationRequested();
                    if(group.Assimilate()!=TransactionStatus.Committed)throw new InvalidOperationException("Transaction group did not commit.");
                }
                catch
                {
                    if(group.GetStatus()==TransactionStatus.Started && group.RollBack()!=TransactionStatus.RolledBack)
                        throw new InvalidOperationException("Transaction group rollback failed.");
                    throw;
                }
            }
        }
    }
}
