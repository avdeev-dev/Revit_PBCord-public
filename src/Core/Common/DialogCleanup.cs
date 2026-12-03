using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace PBCord
{
    // Window-local, UI-thread lifetime. Each cleanup runs even if another fails.
    internal sealed class DialogCleanup : IDisposable
    {
        readonly List<Action> actions = new List<Action>();
        bool disposed;
        internal void Add(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));
            if (disposed) throw new ObjectDisposedException(nameof(DialogCleanup));
            actions.Add(action);
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            for (int i = actions.Count - 1; i >= 0; i--)
            {
                try { actions[i](); }
                catch (Exception ex) { Trace.TraceWarning("PBCord dialog cleanup: " + ex.GetType().Name); }
            }
            actions.Clear();
        }
    }
}
