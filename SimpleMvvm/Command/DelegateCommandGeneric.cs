using Mzying2001.SimpleMvvm.Internal;
using System;

namespace Mzying2001.SimpleMvvm.Command
{
    /// <summary>
    /// Defines delegate command with generic parameter.
    /// </summary>
    public class DelegateCommand<TParam> : DelegateCommand
    {
        /// <summary>
        /// Gets the command invocation delegate or sets an action to receive the typed parameter.
        /// </summary>
        public override Action<object> Execute
        {
            get => InvokeExecuteGeneric;
            set => ExecuteGeneric = value == null ? (Action<TParam>)null : parameter => value(parameter);
        }

        /// <summary>
        /// Generic Execute delegate.
        /// </summary>
        public Action<TParam> ExecuteGeneric { get; set; }

        /// <summary>
        /// Invokes the ExecuteGeneric method.
        /// </summary>
        private void InvokeExecuteGeneric(object parameter)
        {
            ExecuteGeneric?.Invoke(TypeHelper.Cast<TParam>(parameter));
        }

        /// <summary>
        /// Checks that the parameter is null or assignable to <typeparamref name="TParam"/> before evaluating command availability.
        /// </summary>
        protected override bool GetCanExecute(object parameter)
        {
            return TypeHelper.CanCast<TParam>(parameter) && base.GetCanExecute(parameter);
        }

        /// <summary>
        /// Instantiate a generic DelegateCommand.
        /// </summary>
        public DelegateCommand()
        {
        }

        /// <summary>
        /// Instantiate a generic DelegateCommand with Execute Action.
        /// </summary>
        public DelegateCommand(Action<TParam> executeAction)
        {
            ExecuteGeneric = executeAction;
        }
    }
}
