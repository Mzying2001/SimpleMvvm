using Mzying2001.SimpleMvvm.Internal;
using System;
using System.Threading.Tasks;

namespace Mzying2001.SimpleMvvm.Command
{
    /// <summary>
    /// Defines an asynchronous delegate command with a generic parameter.
    /// </summary>
    public class AsyncDelegateCommand<TParam> : AsyncDelegateCommand
    {
        /// <summary>
        /// Gets the generic invocation delegate or sets an asynchronous action to receive the typed parameter.
        /// </summary>
        public override Func<object, Task> ExecuteAsync
        {
            get => InvokeExecuteAsyncGeneric;
            set => ExecuteAsyncGeneric = value == null ? (Func<TParam, Task>)null : parameter => value(parameter);
        }

        /// <summary>
        /// Asynchronous method to be called when the command is invoked.
        /// </summary>
        public Func<TParam, Task> ExecuteAsyncGeneric { get; set; }

        /// <summary>
        /// Invokes the ExecuteAsyncGeneric method.
        /// </summary>
        private async Task InvokeExecuteAsyncGeneric(object parameter)
        {
            var executeAsync = ExecuteAsyncGeneric;
            if (executeAsync != null)
            {
                var param = TypeHelper.Cast<TParam>(parameter);
                await executeAsync(param);
            }
        }

        /// <summary>
        /// Checks that the parameter is null or assignable to <typeparamref name="TParam"/> before evaluating command availability.
        /// </summary>
        protected override bool GetCanExecute(object parameter)
        {
            return TypeHelper.CanCast<TParam>(parameter) && base.GetCanExecute(parameter);
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AsyncDelegateCommand{TParam}"/> class.
        /// </summary>
        public AsyncDelegateCommand()
        {
        }

        /// <summary>
        /// Initializes a new instance of the <see cref="AsyncDelegateCommand{TParam}"/> class with the specified execute action.
        /// </summary>
        public AsyncDelegateCommand(Func<TParam, Task> executeAsync)
        {
            ExecuteAsyncGeneric = executeAsync;
        }
    }
}
