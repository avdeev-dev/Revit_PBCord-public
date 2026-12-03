using System;
using System.Threading;
using System.Threading.Tasks;
using WFAS.Runtime;
static void Check(bool value) { if(!value) throw new Exception("Runtime assertion failed"); }
int signals=0;
using var q=new RequestQueue<int>(()=>{signals++;return true;});
var a=q.Enqueue((c,t)=>c+1);
var b=q.Enqueue((c,t)=>c+2);
Check(signals==1 && q.IsBusy);
Check(q.DrainOne(10) && await a==11 && signals==2);
Check(q.DrainOne(20) && await b==22 && !q.IsBusy);
using var cts=new CancellationTokenSource();
var canceled=q.Enqueue<int>((c,t)=>throw new Exception("Must not run"),cts.Token);
cts.Cancel(); q.DrainOne(0); Check(canceled.IsCanceled);
var failed=q.Enqueue<int>((c,t)=>throw new ArgumentException());
q.DrainOne(0); Check(failed.IsFaulted); _=failed.Exception;
using var refused=new RequestQueue<int>(()=>false);
var rejected=refused.Enqueue((c,t)=>c); Check(rejected.IsFaulted); _=rejected.Exception;
var pending=q.Enqueue((c,t)=>c); q.Dispose(); Check(pending.IsFaulted); _=pending.Exception;
Console.WriteLine("Runtime smoke tests passed");

using var deferred=new RequestQueue<int>(()=>true);
var first=deferred.Enqueue((c,t)=>c);
var second=deferred.Enqueue((c,t)=>c);
deferred.RejectScheduled(new InvalidOperationException("Deferred signal refused"));
Check(first.IsFaulted && second.IsFaulted && !deferred.IsBusy); _=first.Exception; _=second.Exception;
var retry=deferred.Enqueue((c,t)=>c+1); Check(deferred.DrainOne(4)&&await retry==5);

var gate=new OperationGate();
var lease=gate.TryEnter(); Check(lease!=null&&gate.IsBusy&&gate.TryEnter()==null);
lease.Dispose(); Check(!gate.IsBusy);
using var nextLease=gate.TryEnter(); lease.Dispose(); Check(gate.IsBusy&&nextLease!=null);
