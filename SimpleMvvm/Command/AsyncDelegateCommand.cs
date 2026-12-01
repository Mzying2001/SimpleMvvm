using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Mzying2001.SimpleMvvm.Command
{
    /// <summary>
    /// Defines an asynchronous delegate command.
    /// </summary>
    public class AsyncDelegateCommand : DelegateCommand
    {
        private int _pendingExecutions;
        private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

        /// <summary>
        /// Gets the command invocation delegate or sets a synchronous action to run through the command.
        /// </summary>
        public override Action<object> Execute
        {
            get => InvokeExecuteAsync;
            set
            {
                ExecuteAsync = value == null ? (Func<object, Task>)null : parameter =>
                {
                    value(parameter);
                    return Task.FromResult(0);
                };
            }
        }

        /// <summary>
        /// Asynchronous method to be called when the command is invoked.
        /// </summary>
        public virtual Func<object, Task> ExecuteAsync { get; set; }

        /// <summary>
        /// Occurs when a command invocation fails. If there are no subscribers, the failure is traced.
        /// Exceptions from direct calls to the <see cref="ExecuteAsync"/> delegate are returned to the caller.
        /// </summary>
        public event EventHandler<AsyncCommandExecutionFailedEventArgs> ExecutionFailed;

        /// <summary>
        /// Invokes the ExecuteAsync method.
        /// </summary>
        private async void InvokeExecuteAsync(object parameter)
        {
            bool startsQueue = Interlocked.Increment(ref _pendingExecutions) == 1;
            try
            {
                if (startsQueue)
                    RaiseCanExecuteChanged();

                await _semaphore.WaitAsync();
                try
                {
                    var executeAsync = ExecuteAsync;
                    if (executeAsync != null)
                        await executeAsync(parameter);
                }
                finally
                {
                    _semaphore.Release();
                }
            }
            catch (OperationCanceledException)
            {
                // Cancellation completes the command without reporting a failure.
            }
            catch (Exception exception)
            {
                ReportExecutionFailure(exception, parameter);
            }
            finally
            {
                if (Interlocked.Decrement(ref _pendingExecutions) == 0)
                    RaiseCanExecuteChanged();
            }
        }

        private void ReportExecutionFailure(Exception exception, object parameter)
        {
            var handlers = ExecutionFailed;
            if (handlers == null)
            {
                Trace.TraceError("Async command failed: {0}", exception);
                return;
            }

            var args = new AsyncCommandExecutionFailedEventArgs(exception, parameter);
            foreach (EventHandler<AsyncCommandExecutionFailedEventArgs> handler in handlers.GetInvocationList())
            {
                try
                {
                    handler(this, args);
                }
                catch (Exception handlerException)
                {
                    Trace.TraceError("Async command failed: {0}{1}ExecutionFailed handler failed: {2}",
                        exception, Environment.NewLine, handlerException);
                }
            }
        }

        /// <summary>
        /// Checks whether the command can execute and has no pending executions.
        /// </summary>
        protected override bool GetCanExecute(object parameter)
        {
            return Volatile.Read(ref _pendingExecutions) == 0 && base.GetCanExecute(parameter);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AsyncDelegateCommand"/> class.
        /// </summary>
        public AsyncDelegateCommand()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AsyncDelegateCommand"/> class with the specified execute action.
        /// </summary>
        public AsyncDelegateCommand(Func<object, Task> executeAction)
        {
            ExecuteAsync = executeAction;
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AsyncDelegateCommand"/> class with the specified execute action.
        /// </summary>
        /// <param name="executeAction">The action to run, or null to leave it unset.</param>
        public AsyncDelegateCommand(Func<Task> executeAction) : this(executeAction == null ? (Func<object, Task>)null : _ => executeAction())
        {
        }
    }

    /// <summary>
    /// Describes a failed asynchronous command invocation.
    /// </summary>
    public sealed class AsyncCommandExecutionFailedEventArgs : EventArgs
    {
        internal AsyncCommandExecutionFailedEventArgs(Exception exception, object parameter)
        {
            Exception = exception;
            Parameter = parameter;
        }

        /// <summary>
        /// Gets the exception thrown by the command.
        /// </summary>
        public Exception Exception { get; }

        /// <summary>
        /// Gets the parameter supplied to the command.
        /// </summary>
        public object Parameter { get; }
    }
}
