using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Threading;

namespace SimpleMvvm.Tests
{
    internal sealed class QueuedSynchronizationContext : SynchronizationContext
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);
        private readonly BlockingCollection<Action> _callbacks = new BlockingCollection<Action>();

        public int SendCount { get; private set; }

        public override void Send(SendOrPostCallback callback, object state)
        {
            SendCount++;
            Run(() => callback(state));
        }

        public override void Post(SendOrPostCallback callback, object state)
        {
            _callbacks.Add(() => callback(state));
        }

        public void Run(Action action)
        {
            var previous = Current;
            SetSynchronizationContext(this);
            try
            {
                action();
            }
            finally
            {
                SetSynchronizationContext(previous);
            }
        }

        public void RunNext()
        {
            RunNext(Timeout);
        }

        public void RunUntil(Func<bool> condition)
        {
            var elapsed = Stopwatch.StartNew();
            while (!condition())
            {
                var remaining = Timeout - elapsed.Elapsed;
                Assert.IsTrue(remaining > TimeSpan.Zero, "Timed out waiting for the expected state.");
                RunNext(remaining);
            }
        }

        private void RunNext(TimeSpan timeout)
        {
            Assert.IsTrue(_callbacks.TryTake(out var callback, timeout), "Timed out waiting for a posted callback.");
            Run(callback);
        }
    }
}
