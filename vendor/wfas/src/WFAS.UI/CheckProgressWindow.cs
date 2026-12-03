using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace WFAS.UI
{
    // Dedicated STA for presentation only. Never pass Revit objects or API callbacks.
    internal sealed class CheckProgressWindow : IDisposable
    {
        readonly object sync=new object();
        readonly Thread thread;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        readonly Action cancel;
        string phase="Подготовка…";
        int current,total=1,view,views=1;
        bool stopping;
        int cancelled;
        public CheckProgressWindow(string title,bool dark,Action cancel)
        {
            this.cancel=cancel??throw new ArgumentNullException(nameof(cancel));
            thread=new Thread(()=>Run(title,dark)){IsBackground=true,Name="WFAS progress UI"};
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }
        public void Update(string text,int done,int max,int viewIndex,int viewCount)
        {
            lock(sync){phase=text??"";total=Math.Max(1,max);current=Math.Max(0,Math.Min(done,total));view=viewIndex;views=Math.Max(1,viewCount);}
        }
        void RequestCancel()
        {
            if(Interlocked.Exchange(ref cancelled,1)==0)cancel();
        }
        void Run(string title,bool dark)
        {
            Dispatcher dispatcher=Dispatcher.CurrentDispatcher;
            try
            {
                var p=PanePalette.Make(dark);
                var w=new Window{Title=title,Width=480,SizeToContent=SizeToContent.Height,ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen,ShowInTaskbar=false,Background=p.Bg,Foreground=p.Text,FontFamily=new System.Windows.Media.FontFamily("Segoe UI")};
                var panel=new StackPanel{Margin=new Thickness(20)};
                var heading=new TextBlock{Text="Выполнение проверки",FontSize=20,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,16)};
                var stage=new TextBlock{TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,8)};
                var bar=new ProgressBar{Height=8,Minimum=0,Maximum=100,Foreground=p.Accent,Background=p.Ctl};
                var detail=new TextBlock{Foreground=p.Text2,Margin=new Thickness(0,8,0,16)};
                var button=new Button{Content="Отменить",MinHeight=32,MinWidth=110,HorizontalAlignment=HorizontalAlignment.Right,Background=p.Ctl,Foreground=p.Text,BorderBrush=p.Border};
                button.Click+=(s,e)=>RequestCancel();
                w.Closing+=(s,e)=>{lock(sync){if(stopping)return;}e.Cancel=true;RequestCancel();};
                panel.Children.Add(heading);panel.Children.Add(stage);panel.Children.Add(bar);panel.Children.Add(detail);panel.Children.Add(button);w.Content=panel;
                var timer=new DispatcherTimer(DispatcherPriority.Background){Interval=TimeSpan.FromMilliseconds(100)};
                timer.Tick+=(s,e)=>{
                    string text;int n,m,v,vs;bool stop;
                    lock(sync){text=phase;n=current;m=total;v=view;vs=views;stop=stopping;}
                    if(stop){timer.Stop();w.Close();dispatcher.BeginInvokeShutdown(DispatcherPriority.Normal);return;}
                    bool requested=Volatile.Read(ref cancelled)!=0;
                    stage.Text=requested?"Отмена запрошена — ожидание безопасной точки…":text;
                    bar.Value=100.0*n/m;
                    detail.Text=$"Вид {v} из {vs} · {n} из {m} · {elapsed.Elapsed:hh\\:mm\\:ss}";
                    button.IsEnabled=!requested;button.Content=requested?"Отмена…":"Отменить";
                };
                w.Show();timer.Start();Dispatcher.Run();timer.Stop();
            }
            catch(Exception e){Trace.TraceError(e.ToString());}
            finally{if(!dispatcher.HasShutdownStarted)dispatcher.InvokeShutdown();}
        }
        public void Dispose()
        {
            lock(sync)stopping=true;
            if(Thread.CurrentThread!=thread&&!thread.Join(2000))Trace.TraceWarning("WFAS progress UI shutdown delayed.");
        }
    }
}
