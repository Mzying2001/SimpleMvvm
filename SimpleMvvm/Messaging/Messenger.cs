using Mzying2001.SimpleMvvm.Internal;
using System;
using System.Collections.Concurrent;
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
        private readonly ConcurrentDictionary<string, List<WeakAction<object>>>
            _dic = new ConcurrentDictionary<string, List<WeakAction<object>>>();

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
            var list = _dic.GetOrAdd(token, _ => new List<WeakAction<object>>());

            lock (list)
            {
                list.Add(new WeakAction<object>(action, keepAlive));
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
            bool result = false;

            if (_dic.TryGetValue(token, out var list))
            {
                lock (list)
                {
                    for (int i = list.Count - 1; i >= 0; i--)
                    {
                        if (list[i].Matches(action))
                        {
                            list.RemoveAt(i);
                            result = true;
                            break;
                        }
                    }

                    Cleanup(list);
                }
            }

            return result;
        }

        /// <summary>
        /// Unregister all delegates.
        /// </summary>
        public bool UnregisterAll(string token)
        {
            return _dic.TryRemove(token, out _);
        }

        /// <summary>
        /// Removes dead subscriptions from the specified list.
        /// </summary>
        private static int Cleanup(List<WeakAction<object>> list)
        {
            return list.RemoveAll(x => !x.IsAlive);
        }

        /// <summary>
        /// Removes dead subscriptions for the specified token.
        /// </summary>
        public int Cleanup(string token)
        {
            if (_dic.TryGetValue(token, out var list))
            {
                lock (list)
                {
                    return Cleanup(list);
                }
            }

            return 0;
        }

        /// <summary>
        /// Removes dead subscriptions for all tokens.
        /// </summary>
        public int CleanupAll()
        {
            int total = 0;

            foreach (var list in _dic.Values.ToArray())
            {
                lock (list)
                {
                    total += Cleanup(list);
                }
            }

            return total;
        }

        /// <summary>
        /// Send message.
        /// </summary>
        public void Send(string token, object message)
        {
            if (_dic.TryGetValue(token, out var list))
            {
                WeakAction<object>[] actions;

                lock (list)
                {
                    actions = list.ToArray();
                }

                foreach (var item in actions)
                {
                    item.TryInvoke(message);
                }
            }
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
