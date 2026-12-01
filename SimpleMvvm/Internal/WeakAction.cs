using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Mzying2001.SimpleMvvm.Internal
{
    /// <summary>
    /// Holds a single-cast action with optional retention of its target.
    /// </summary>
    internal sealed class WeakAction<T>
    {
        private readonly Action<T> _strongAction;
        private readonly WeakReference<object> _weakTarget;
        private readonly ConditionalWeakTable<object, Action<T>> _actionsByTarget;

        public WeakAction(Action<T> action, bool keepAlive)
        {
            if (action == null)
                throw new ArgumentNullException(nameof(action));

            if (action.GetInvocationList().Length > 1)
                throw new ArgumentException("Only single cast actions are supported.", nameof(action));

            var target = action.Target;

            if (keepAlive || target == null)
            {
                _strongAction = action;
            }
            else
            {
                _weakTarget = new WeakReference<object>(target);
                // Retain the original delegate only while its bound target is alive.
                _actionsByTarget = new ConditionalWeakTable<object, Action<T>>();
                _actionsByTarget.Add(target, action);
            }
        }

        public bool IsAlive => _strongAction != null || _weakTarget.TryGetTarget(out _);

        public bool TryInvoke(T arg)
        {
            if (!TryGetAction(out var action))
                return false;

            try
            {
                action(arg);
                return true;
            }
            catch (Exception exception)
            {
                // Preserve the exception wrapping callers received from MethodInfo.Invoke.
                throw new TargetInvocationException(exception);
            }
        }

        public bool Matches(Action<T> action)
        {
            return action != null && TryGetAction(out var registered) && registered == action;
        }

        private bool TryGetAction(out Action<T> action)
        {
            action = _strongAction;
            return action != null || (_weakTarget.TryGetTarget(out var target) && _actionsByTarget.TryGetValue(target, out action));
        }
    }
}
