using System;
namespace WFAS.Diagnostics
{
    public sealed class ProgressSnapshot
    {
        public string Phase {get;}
        public int Completed {get;}
        public int Total {get;}
        public double? Fraction => Total==0 ? (double?)null : (double)Completed/Total;
        public ProgressSnapshot(string phase,int completed,int total)
        {
            if(total<0 || completed<0 || completed>total) throw new ArgumentOutOfRangeException(nameof(completed));
            Phase=phase??""; Completed=completed; Total=total;
        }
    }
}
