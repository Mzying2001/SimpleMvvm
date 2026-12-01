using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class MessengerTests
    {
        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void UnregisterRemovesOnlyTheMatchingSubscriber(bool unregisterFirst)
        {
            const string token = "test";
            var messenger = new Messenger();
            var first = new Subscriber();
            var second = new Subscriber();
            messenger.Register(token, first.Receive);
            messenger.Register(token, second.Receive);

            var removed = unregisterFirst ? first : second;
            var remaining = unregisterFirst ? second : first;
            Assert.IsTrue(messenger.Unregister(token, removed.Receive));
            messenger.Send(token, new object());

            Assert.AreEqual(0, removed.Deliveries);
            Assert.AreEqual(1, remaining.Deliveries);
            GC.KeepAlive(first);
            GC.KeepAlive(second);
        }

        [DataTestMethod]
        [DataRow(false, false)]
        [DataRow(true, false)]
        [DataRow(false, true)]
        [DataRow(true, true)]
        public void CleanupPreservesStaticSubscribersAndRemovesCollectedTargets(bool keepAlive, bool allTokens)
        {
            const string token = "static-and-weak";
            var messenger = new Messenger();
            var deliveries = new List<string>();
            Assert.IsTrue(messenger.Register(token, RecordStaticDelivery, keepAlive));
            var weakTarget = RegisterTemporarySubscriber(messenger, token, false);
            CollectSubscriber(weakTarget);

            Assert.AreEqual(1, allTokens ? messenger.CleanupAll() : messenger.Cleanup(token));
            messenger.Send(token, deliveries);
            Assert.IsTrue(messenger.Unregister(token, RecordStaticDelivery));
            messenger.Send(token, deliveries);

            CollectionAssert.AreEqual(new[] { "received" }, deliveries);
        }

        [TestMethod]
        [Timeout(10000)]
        public async Task SendAndSendAsyncDeliverOnlyToMatchingToken()
        {
            var messenger = new Messenger();
            var matching = new List<object>();
            var other = new List<object>();
            Assert.IsTrue(messenger.Register("matching", matching.Add, keepAlive: true));
            Assert.IsTrue(messenger.Register("other", other.Add, keepAlive: true));
            var message = new object();

            messenger.Send("matching", message);
            await messenger.SendAsync("matching", null);
            messenger.Send("unknown", message);
            await messenger.SendAsync("unknown", message);

            CollectionAssert.AreEqual(new[] { message, null }, matching);
            Assert.AreEqual(0, other.Count);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        [Timeout(10000)]
        public async Task SendAndSendAsyncPreserveHandlerExceptionWrapping(bool keepAlive)
        {
            var messenger = new Messenger();
            var expected = new InvalidOperationException("handler failed");
            Action<object> action = _ => throw expected;
            messenger.Register("failure", action, keepAlive);

            var synchronousException = Assert.ThrowsException<TargetInvocationException>(
                () => messenger.Send("failure", null));
            var asynchronousException = await Assert.ThrowsExceptionAsync<TargetInvocationException>(
                () => messenger.SendAsync("failure", null));

            Assert.AreSame(expected, synchronousException.InnerException);
            Assert.AreSame(expected, asynchronousException.InnerException);
            GC.KeepAlive(action);
        }

        [TestMethod]
        public void DuplicateSubscriptionsAreDeliveredAndRemovedIndividually()
        {
            const string token = "duplicate";
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            Assert.IsTrue(messenger.Register(token, subscriber.Receive));
            Assert.IsTrue(messenger.Register(token, subscriber.Receive));

            Assert.IsFalse(messenger.Unregister(token, subscriber.Ignore));
            Assert.IsFalse(messenger.Unregister("unknown", subscriber.Receive));
            messenger.Send(token, null);
            Assert.AreEqual(2, subscriber.Deliveries);

            Assert.IsTrue(messenger.Unregister(token, subscriber.Receive));
            messenger.Send(token, null);
            Assert.AreEqual(3, subscriber.Deliveries);

            Assert.IsTrue(messenger.Unregister(token, subscriber.Receive));
            Assert.IsFalse(messenger.Unregister(token, subscriber.Receive));
            messenger.Send(token, null);
            Assert.AreEqual(3, subscriber.Deliveries);
            GC.KeepAlive(subscriber);
        }

        [TestMethod]
        public void UnregisterDoesNotMatchTheLastHandlerOfAMulticastDelegate()
        {
            const string token = "multicast";
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            Action<object> multicast = subscriber.Ignore;
            multicast += subscriber.Receive;
            messenger.Register(token, subscriber.Receive);

            Assert.IsFalse(messenger.Unregister(token, multicast));
            messenger.Send(token, null);

            Assert.AreEqual(1, subscriber.Deliveries);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void BoundStaticActionsAreInvokedAndMatchedByTheirBoundTarget(bool keepAlive)
        {
            const string token = "bound-static";
            var messenger = new Messenger();
            var first = new Subscriber();
            var second = new Subscriber();
            messenger.Register(token, CreateBoundStaticAction(first), keepAlive);
            messenger.Register(token, CreateBoundStaticAction(second), keepAlive);

            messenger.Send(token, null);
            Assert.AreEqual(1, first.Deliveries);
            Assert.AreEqual(1, second.Deliveries);

            Assert.IsTrue(messenger.Unregister(token, CreateBoundStaticAction(first)));
            messenger.Send(token, null);
            Assert.AreEqual(1, first.Deliveries);
            Assert.AreEqual(2, second.Deliveries);
            GC.KeepAlive(first);
            GC.KeepAlive(second);
        }

        [TestMethod]
        public void UnregisterAllRemovesOnlyTheSpecifiedToken()
        {
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            var second = new Subscriber();
            messenger.Register("removed", subscriber.Receive, keepAlive: true);
            messenger.Register("removed", second.Receive, keepAlive: true);
            messenger.Register("remaining", subscriber.Receive, keepAlive: true);

            Assert.IsTrue(messenger.UnregisterAll("removed"));
            Assert.IsFalse(messenger.UnregisterAll("removed"));
            messenger.Send("removed", null);
            messenger.Send("remaining", null);

            Assert.AreEqual(1, subscriber.Deliveries);
            Assert.AreEqual(0, second.Deliveries);
        }

        [TestMethod]
        public void RegisterRejectsNullAndMulticastActions()
        {
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            Action<object> multicast = subscriber.Receive;
            multicast += subscriber.Ignore;

            var nullException = Assert.ThrowsException<ArgumentNullException>(() => messenger.Register("null", null));
            var multicastException = Assert.ThrowsException<ArgumentException>(() => messenger.Register("multicast", multicast));
            Assert.AreEqual("action", nullException.ParamName);
            Assert.AreEqual("action", multicastException.ParamName);
            messenger.Send("multicast", null);
            Assert.AreEqual(0, subscriber.Deliveries);
            Assert.IsFalse(messenger.UnregisterAll("null"));
            Assert.IsFalse(messenger.UnregisterAll("multicast"));
        }

        [TestMethod]
        public void UnregisteringTheLastSubscriberRemovesTheToken()
        {
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            messenger.Register("token", subscriber.Receive, keepAlive: true);

            Assert.IsTrue(messenger.Unregister("token", subscriber.Receive));
            Assert.IsFalse(messenger.UnregisterAll("token"));
        }

        [TestMethod]
        [Timeout(15000)]
        public async Task RemovingLastSubscribersDoesNotLoseConcurrentRegistrations()
        {
            var messenger = new Messenger();
            var outgoing = new Subscriber();
            var incoming = new Subscriber();
            const int tokenCount = 100;
            for (int i = 0; i < tokenCount; i++)
                messenger.Register(i.ToString(), outgoing.Receive, keepAlive: true);

            using (var start = new System.Threading.Barrier(2))
            {
                var remove = Task.Run(() =>
                {
                    Assert.IsTrue(start.SignalAndWait(TimeSpan.FromSeconds(5)));
                    for (int i = 0; i < tokenCount; i++)
                        Assert.IsTrue(messenger.Unregister(i.ToString(), outgoing.Receive));
                    messenger.CleanupAll();
                });
                var add = Task.Run(() =>
                {
                    Assert.IsTrue(start.SignalAndWait(TimeSpan.FromSeconds(5)));
                    for (int i = 0; i < tokenCount; i++)
                        messenger.Register(i.ToString(), incoming.Receive, keepAlive: true);
                });
                await Task.WhenAll(remove, add);
            }

            for (int i = 0; i < tokenCount; i++)
                messenger.Send(i.ToString(), null);
            Assert.AreEqual(tokenCount, incoming.Deliveries);
            Assert.AreEqual(0, outgoing.Deliveries);
        }

        [TestMethod]
        public void SendingSkipsACollectedTargetAndCleanupCountsAcrossTokens()
        {
            var messenger = new Messenger();
            var live = new Subscriber();
            messenger.Register("first", live.Receive, keepAlive: true);
            var first = RegisterTemporarySubscriber(messenger, "first", false);
            var second = RegisterTemporarySubscriber(messenger, "second", false);
            var third = RegisterTemporarySubscriber(messenger, "third", false);
            CollectSubscriber(first);
            CollectSubscriber(second);
            CollectSubscriber(third);

            messenger.Send("first", null);

            Assert.AreEqual(1, live.Deliveries);
            Assert.AreEqual(0, messenger.Cleanup("unknown"));
            Assert.AreEqual(1, messenger.Cleanup("first"));
            Assert.AreEqual(0, messenger.Cleanup("first"));
            Assert.AreEqual(2, messenger.CleanupAll());
            Assert.AreEqual(0, messenger.CleanupAll());
            Assert.IsFalse(messenger.UnregisterAll("second"));
            Assert.IsFalse(messenger.UnregisterAll("third"));
        }

        [TestMethod]
        public void WeakSubscriptionCanDeliverAfterCollectionWhileItsTargetIsAlive()
        {
            const string token = "live-weak-target";
            var messenger = new Messenger();
            var subscriber = new Subscriber();
            RegisterWeakSubscriber(messenger, token, subscriber);
            CollectGarbage();

            Assert.AreEqual(0, messenger.Cleanup(token));
            messenger.Send(token, null);
            Assert.AreEqual(1, subscriber.Deliveries);
            GC.KeepAlive(subscriber);
        }

        [TestMethod]
        public void WeakBoundStaticSubscriptionIsRemovedAfterItsTargetIsCollected()
        {
            const string token = "weak-bound-static";
            var messenger = new Messenger();
            var target = RegisterTemporarySubscriber(messenger, token, false, bindStatic: true);
            CollectSubscriber(target);

            messenger.Send(token, null);
            Assert.AreEqual(1, messenger.Cleanup(token));
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void KeepAlivePreservesBoundTargetThroughCollection(bool bindStatic)
        {
            const string token = "kept";
            var messenger = new Messenger();
            var target = RegisterTemporarySubscriber(messenger, token, true, bindStatic);
            CollectGarbage();

            Assert.AreEqual(0, messenger.Cleanup(token));
            messenger.Send(token, null);

            var subscriber = (Subscriber)target.Target;
            Assert.IsNotNull(subscriber);
            Assert.AreEqual(1, subscriber.Deliveries);
        }

        [TestMethod]
        public void GlobalReturnsTheSameMessenger()
        {
            var global = Messenger.Global;
            Assert.IsNotNull(global);
            Assert.AreSame(global, Messenger.Global);
        }

        private static void RecordStaticDelivery(object message)
        {
            ((List<string>)message).Add("received");
        }

        private static Action<object> CreateBoundStaticAction(Subscriber subscriber)
        {
            Action<Subscriber, object> receive = ReceiveBoundMessage;
            return (Action<object>)Delegate.CreateDelegate(typeof(Action<object>), subscriber, receive.Method);
        }

        private static void ReceiveBoundMessage(Subscriber subscriber, object message)
        {
            subscriber.Receive(message);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static void RegisterWeakSubscriber(Messenger messenger, string token, Subscriber subscriber)
        {
            messenger.Register(token, subscriber.Receive);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static WeakReference RegisterTemporarySubscriber(
            Messenger messenger, string token, bool keepAlive, bool bindStatic = false)
        {
            var subscriber = new Subscriber();
            var action = bindStatic ? CreateBoundStaticAction(subscriber) : (Action<object>)subscriber.Receive;
            messenger.Register(token, action, keepAlive);
            return new WeakReference(subscriber);
        }

        private static void CollectSubscriber(WeakReference subscriber)
        {
            for (int attempt = 0; attempt < 5 && subscriber.IsAlive; attempt++)
            {
                CollectGarbage();
            }

            Assert.IsFalse(subscriber.IsAlive, "The weak subscription target should be collectible.");
        }

        private static void CollectGarbage()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private sealed class Subscriber
        {
            public int Deliveries { get; private set; }

            public void Receive(object message)
            {
                Deliveries++;
            }

            public void Ignore(object message)
            {
            }
        }
    }
}
