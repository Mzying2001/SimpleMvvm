using System;
using System.Threading;
using System.Windows.Input;
#if !NETSTANDARD
using System.Windows.Threading;
#endif

namespace Mzying2001.SimpleMvvm.Command
{
    /// <summary>
    /// Abstract base class for commands that implements the <see cref="ICommand"/> interface.
    /// </summary>
    public abstract class AbstractCommand : ICommand
    {
        private readonly object _notificationLock = new object();
        private EventHandler _canExecuteChanged;
        private SynchronizationContext _notificationContext;
        private Thread _notificationThread;

        /// <summary>
        /// Occurs when command availability changes. The first subscription with a synchronization
        /// context or existing WPF dispatcher determines the notification thread.
        /// </summary>
        public event EventHandler CanExecuteChanged
        {
            add
            {
                lock (_notificationLock)
                {
                    if (value != null && _notificationContext == null)
                        CaptureNotificationContext();
                    _canExecuteChanged += value;
                }
            }
            remove
            {
                lock (_notificationLock)
                    _canExecuteChanged -= value;
            }
        }

        private void CaptureNotificationContext()
        {
            var thread = Thread.CurrentThread;
            var context = SynchronizationContext.Current;
            if (context?.GetType() == typeof(SynchronizationContext))
                context = null;

#if !NETSTANDARD
            if (context == null)
            {
                var dispatcher = Dispatcher.FromThread(thread);
                if (dispatcher != null)
                    context = new DispatcherSynchronizationContext(dispatcher);
            }
#endif

            if (context != null)
            {
                _notificationContext = context;
                _notificationThread = thread;
            }
        }

        /// <inheritdoc/>
        bool ICommand.CanExecute(object parameter)
        {
            return GetCanExecute(parameter);
        }

        /// <inheritdoc/>
        void ICommand.Execute(object parameter)
        {
            InvokeExecute(parameter);
        }

        /// <summary>
        /// Raises the CanExecuteChanged event, posting to the notification thread when called from another thread.
        /// </summary>
        public void RaiseCanExecuteChanged()
        {
            EventHandler handlers;
            SynchronizationContext context;
            Thread thread;
            lock (_notificationLock)
            {
                handlers = _canExecuteChanged;
                context = _notificationContext;
                thread = _notificationThread;
            }

            if (handlers == null)
                return;

            if (context == null || thread == Thread.CurrentThread)
                handlers(this, EventArgs.Empty);
            else
                context.Post(_ => handlers(this, EventArgs.Empty), null);
        }

        /// <summary>
        /// Gets the value that indicates whether the command can execute in its current state.
        /// </summary>
        protected abstract bool GetCanExecute(object parameter);

        /// <summary>
        /// Invokes the command execution logic.
        /// </summary>
        protected abstract void InvokeExecute(object parameter);
    }
}
