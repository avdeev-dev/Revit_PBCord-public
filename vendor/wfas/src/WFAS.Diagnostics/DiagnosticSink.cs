using System;
namespace WFAS.Diagnostics
{
    public enum Severity { Info, Warning, Error }
    public sealed class DiagnosticEntry
    {
        public DateTimeOffset Timestamp {get;}=DateTimeOffset.UtcNow;
        public Severity Severity {get;}
        public string Code {get;}
        public string Message {get;}
        public DiagnosticEntry(Severity severity,string code,string message)
        { Severity=severity; Code=code??""; Message=message??""; }
    }
    // Host controls storage and redaction. Do not send model data, credentials or paths by default.
    public interface IDiagnosticSink { void Write(DiagnosticEntry entry); }
    public sealed class NullDiagnosticSink : IDiagnosticSink
    { public void Write(DiagnosticEntry entry) {} }
}
