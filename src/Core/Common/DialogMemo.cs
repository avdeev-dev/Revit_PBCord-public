using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PBCord
{
    // One synchronous modal dialog only. Do not retain API objects as values.
    internal sealed class DialogMemo<TKey,TValue>
    {
        readonly Dictionary<TKey,TValue> entries = new Dictionary<TKey,TValue>();
        internal long Hits { get; private set; }
        internal long Misses { get; private set; }
        internal long ElapsedMs { get; private set; }
        internal TValue Get(TKey key, Func<TValue> factory)
        {
            if (entries.TryGetValue(key,out var value)) { Hits++; return value; }
            Misses++;
            var timer=Stopwatch.StartNew();
            try
            {
                value=factory();
                entries.Add(key,value);
                return value;
            }
            finally { ElapsedMs+=timer.ElapsedMilliseconds; }
        }
        // Keep cumulative counters for diagnostics; release all keys and values.
        internal void Clear()=>entries.Clear();
    }
}
