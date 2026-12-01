using Mzying2001.SimpleMvvm.Internal;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Mzying2001.SimpleMvvm.Messaging
{
    /// <summary>
    /// The Messenger is a class allowing objects to exchange messages.
    /// </summary>
    public class Messenger
    {
        private readonly object _gate = new object();
        private readonly Dictionary<string, List<WeakAction<object>>>
            _subscriptions = new Dictionary<string, List<WeakAction<object>>>();

        /// <summary>
        /// Registers a single-cast delegate to receive messages for the specified token.
        /// </summary>
        /// <param name="token">The message token.</param>
        /// <param name="action">The delegate to invoke when a message is sent.</param>
        /// <param name="keepAlive">
        /// True to keep the delegate's bound target alive for the lifetime of the subscription.
        /// False to allow the bound target to be collected.
        /// </param>
        /// <exception cref="ArgumentNullException"><paramref name="token"/> or <paramref name="action"/> is null.</exception>
        /// <exception cref="ArgumentException"><paramref name="action"/> is multicast.</exception>
        public bool Register(string token, Action<object> action, bool keepAlive = false)
        {
            if (token == null)
                throw new ArgumentNullException(nameof(token));

            var subscription = new WeakAction<object>(action, keepAlive);
            lock (_gate)
            {
                if (!_subscriptions.TryGetValue(token, out var list))
                {
                    list = new List<WeakAction<object>>();
                    _subscriptions.Add(token, list);
                }

                list.Add(subscription);
            }

            return true;
        }

        /// <summary>
        /// Removes the most recently registered subscription for the token whose delegate equals
        /// the supplied delegate.
        /// </summary>
        /// <returns>True if a matching subscription was removed. Otherwise, false.</returns>
        public bool Unregister(string token, Action<object> action)
        {
            lock (_gate)
            {
                if (!_subscriptions.TryGetValue(token, out var list))
                    return false;

                int index = list.FindLastIndex(subscription => subscription.Matches(action));
                if (index >= 0)
                    list.RemoveAt(index);

                RemoveDeadSubscriptions(token, list);
                return index >= 0;
            }
        }

        /// <summary>
        /// Unregister all delegates.
        /// </summary>
        public bool UnregisterAll(string token)
        {
            lock (_gate)
                return _subscriptions.Remove(token);
        }

        private int RemoveDeadSubscriptions(string token, List<WeakAction<object>> list)
        {
            int removed = list.RemoveAll(subscription => !subscription.IsAlive);
            if (list.Count == 0)
                _subscriptions.Remove(token);
            return removed;
        }

        /// <summary>
        /// Removes dead subscriptions for the specified token and removes the token if it becomes empty.
        /// </summary>
        public int Cleanup(string token)
        {
            lock (_gate)
            {
                return _subscriptions.TryGetValue(token, out var list) ? RemoveDeadSubscriptions(token, list) : 0;
            }
        }

        /// <summary>
        /// Removes dead subscriptions for all tokens and removes any tokens that become empty.
        /// </summary>
        public int CleanupAll()
        {
            lock (_gate)
            {
                int total = 0;
                foreach (string token in _subscriptions.Keys.ToArray())
                    total += RemoveDeadSubscriptions(token, _subscriptions[token]);
                return total;
            }
        }

        /// <summary>
        /// Send message.
        /// </summary>
        public void Send(string token, object message)
        {
            WeakAction<object>[] actions;
            lock (_gate)
            {
                if (!_subscriptions.TryGetValue(token, out var list))
                    return;
                actions = list.ToArray();
            }

            foreach (var item in actions)
                item.TryInvoke(message);
        }

        /// <summary>
        /// Send message asynchronously.
        /// </summary>
        public async Task SendAsync(string token, object message)
        {
            await Task.Run(() => Send(token, message));
        }



        /// <summary>
        /// Global messenger object.
        /// </summary>
        public static Messenger Global { get; } = new Messenger();
    }
}
