using System;
using System.Threading;
using Autodesk.Revit.DB;

namespace WFAS.Revit
{
    public static class Transactions
    {
        // Only for standalone transactions in valid API context; caller owns failure handling.
        public static TResult Run<TResult>(Document document,string name,Func<TResult> work,CancellationToken token=default(CancellationToken))
        {
            if(document==null || !document.IsValidObject) throw new ArgumentException("Invalid document.",nameof(document));
            if(work==null) throw new ArgumentNullException(nameof(work));
            if(document.IsModifiable || document.IsReadOnly) throw new InvalidOperationException("Standalone writable document required.");
            token.ThrowIfCancellationRequested();
            using(var transaction=new Transaction(document,name))
            {
                if(transaction.Start()!=TransactionStatus.Started) throw new InvalidOperationException("Transaction did not start.");
                try
                {
                    var result=work();
                    token.ThrowIfCancellationRequested();
                    var status=transaction.Commit();
                    if(status!=TransactionStatus.Committed) throw new InvalidOperationException("Transaction status: "+status);
                    return result;
                }
                catch
                {
                    if(transaction.GetStatus()==TransactionStatus.Started) transaction.RollBack();
                    throw;
                }
            }
        }
    }
}
