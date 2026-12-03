using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Text;
namespace WFAS.Diagnostics
{
    // Numeric metrics and fixed codes only; no model names, paths or exception messages.
    public sealed class RunDiagnostics : IDisposable
    {
        readonly Stopwatch clock=Stopwatch.StartNew();
        readonly string file;
        readonly object sync=new object();
        bool finished;
        public static string DirectoryFor(string product) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),product,"Diagnostics");
        public string ReportPath => file;
        public RunDiagnostics(string product,string operation)
        {
            try {
                var dir=DirectoryFor(product);
                Directory.CreateDirectory(dir);
                file=Path.Combine(dir,DateTime.UtcNow.ToString("yyyyMMddTHHmmss",CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N")+".tsv");
                Write("start",operation,0);
                foreach(var old in Directory.GetFiles(dir,"*.tsv"))
                    if(File.GetLastWriteTimeUtc(old)<DateTime.UtcNow.AddDays(-30))try{File.Delete(old);}catch(IOException){}catch(UnauthorizedAccessException){}
            } catch(Exception e){Trace.TraceWarning("Diagnostics unavailable: "+e.GetType().Name);}
        }
        static string Safe(string s)
        {
            if(string.IsNullOrEmpty(s)||s.Length>80)return "invalid_code";
            foreach(char c in s)if(!(c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'))return "invalid_code";
            return s;
        }
        void Write(string kind,string code,long value)
        {
            if(file==null)return;
            try {File.AppendAllText(file,DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)+"\t"+clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture)+"\t"+Safe(kind)+"\t"+Safe(code)+"\t"+value.ToString(CultureInfo.InvariantCulture)+Environment.NewLine,Encoding.UTF8);}
            catch(Exception e){Trace.TraceWarning("Diagnostics write failed: "+e.GetType().Name);}
        }
        public void Metric(string code,long value){lock(sync){if(!finished)Write("metric",code,value);}}
        public void Memory(){Metric("managed_bytes",GC.GetTotalMemory(false));try{using(var p=Process.GetCurrentProcess())Metric("process_working_set_bytes",p.WorkingSet64);}catch(Exception){}}
        public void Finish(string outcome){lock(sync){if(finished)return;Write("finish",outcome,clock.ElapsedMilliseconds);finished=true;}}
        public void Dispose()=>Finish("incomplete");
    }
}
