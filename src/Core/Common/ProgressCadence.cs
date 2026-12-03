namespace PBCord
{
    // Presentation cadence only. Cancellation must be checked before calling this.
    internal sealed class ProgressCadence
    {
        readonly long intervalMs;
        long last;
        internal ProgressCadence(long intervalMs=100){this.intervalMs=intervalMs;}
        internal void Reset(long now)=>last=now;
        internal bool ShouldPublish(long now)
        {
            if(now-last<intervalMs)return false;
            last=now;return true;
        }
    }
}
