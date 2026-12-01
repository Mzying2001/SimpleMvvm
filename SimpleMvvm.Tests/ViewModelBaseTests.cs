using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm;
using System;
using System.Threading;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class ViewModelBaseTests
    {
        [TestMethod]
        public void ConstructorCapturesCurrentContext()
        {
            var context = new QueuedSynchronizationContext();
            var previous = SynchronizationContext.Current;
            TestViewModel model = null;

            context.Run(() => model = new TestViewModel());

            Assert.AreSame(context, model.Context);
            Assert.AreSame(previous, SynchronizationContext.Current);
        }

        [TestMethod]
        public void InvocationsUseReplacementContextAndPostDefersExecution()
        {
            var original = new QueuedSynchronizationContext();
            var replacement = new QueuedSynchronizationContext();
            TestViewModel model = null;
            original.Run(() => model = new TestViewModel());
            model.SetContext(replacement);
            SynchronizationContext sentContext = null;
            SynchronizationContext postedContext = null;

            model.Invoke(() => sentContext = SynchronizationContext.Current);
            model.Post(() => postedContext = SynchronizationContext.Current);

            Assert.AreSame(replacement, model.Context);
            Assert.AreSame(replacement, sentContext);
            Assert.AreEqual(1, replacement.SendCount);
            Assert.AreEqual(0, original.SendCount);
            Assert.IsNull(postedContext);

            replacement.RunNext();

            Assert.AreSame(replacement, postedContext);
        }

        [TestMethod]
        public void UiInvocationExplainsHowToSetMissingContext()
        {
            var previous = SynchronizationContext.Current;
            SynchronizationContext.SetSynchronizationContext(null);
            try
            {
                var model = new TestViewModel();
                var send = Assert.ThrowsException<InvalidOperationException>(() => model.Invoke(() => { }));
                var post = Assert.ThrowsException<InvalidOperationException>(() => model.Post(() => { }));
                StringAssert.Contains(send.Message, "SetUIThreadContext");
                Assert.AreEqual(send.Message, post.Message);
            }
            finally
            {
                SynchronizationContext.SetSynchronizationContext(previous);
            }
        }

        [TestMethod]
        public void SetContextRejectsNullAndKeepsTheCurrentContext()
        {
            var model = new TestViewModel();
            var context = new QueuedSynchronizationContext();
            model.SetContext(context);

            var exception = Assert.ThrowsException<ArgumentNullException>(() => model.SetContext(null));

            Assert.AreEqual("context", exception.ParamName);
            Assert.AreSame(context, model.Context);
        }

        private sealed class TestViewModel : ViewModelBase
        {
            public SynchronizationContext Context => GetUIThreadContext();

            public void SetContext(SynchronizationContext context)
            {
                SetUIThreadContext(context);
            }

            public void Invoke(Action action)
            {
                InvokeOnUIThread(action);
            }

            public void Post(Action action)
            {
                InvokeOnUIThreadAsync(action);
            }
        }
    }
}
