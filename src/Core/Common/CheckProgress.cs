using System;
using System.Threading;
using System.Diagnostics;
namespace PBCord
{
    internal sealed class CheckProgress : IProgressSink, IDisposable
    {
        readonly WFAS.UI.CheckProgressWindow window;
        readonly CancellationToken token;
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly ProgressCadence cadence=new ProgressCadence();
        string phase="Подготовка…";
        int total=1,view,views;
        public CheckProgress(WFAS.Runtime.OperationGate.Lease lease,int count)
        {
            token=lease.Token;views=count;
            window=new WFAS.UI.CheckProgressWindow(VersionInfo.Product+" "+VersionInfo.Short,FluentTheme.RevitDark(),lease.RequestCancel);
        }
        public void BeginView(int index,string name){view=index;Phase(name,1);}
        public void Phase(string text,int count){token.ThrowIfCancellationRequested();phase=text;total=Math.Max(1,count);window.Update(phase,0,total,view,views);cadence.Reset(clock.ElapsedMilliseconds);}
        public void Report(int current){token.ThrowIfCancellationRequested();if(cadence.ShouldPublish(clock.ElapsedMilliseconds))window.Update(phase,current,total,view,views);}
        public void Dispose()=>window.Dispose();
    }
}
