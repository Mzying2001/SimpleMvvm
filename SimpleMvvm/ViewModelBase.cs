using System;
using System.Threading;

namespace Mzying2001.SimpleMvvm
{
    /// <summary>
    /// Base class for ViewModels.
    /// </summary>
    public abstract class ViewModelBase : NotificationObject
    {
        private SynchronizationContext _syncContext
            = SynchronizationContext.Current;

        /// <summary>
        /// Initializes a new ViewModel and captures the current synchronization context.
        /// </summary>
        public ViewModelBase()
        {
        }

        /// <summary>
        /// Set the UI thread context.
        /// </summary>
        protected void SetUIThreadContext(SynchronizationContext context)
        {
            if (context == null)
                throw new ArgumentNullException(nameof(context));
            _syncContext = context;
        }

        /// <summary>
        /// Get the UI thread context.
        /// </summary>
        protected SynchronizationContext GetUIThreadContext()
        {
            return _syncContext;
        }

        /// <summary>
        /// Invoke an action on the UI thread.
        /// </summary>
        protected void InvokeOnUIThread(Action action)
        {
            _syncContext.Send(_ => action(), null);
        }

        /// <summary>
        /// Invoke an action on the UI thread asynchronously.
        /// </summary>
        protected void InvokeOnUIThreadAsync(Action action)
        {
            _syncContext.Post(_ => action(), null);
        }
    }
}
