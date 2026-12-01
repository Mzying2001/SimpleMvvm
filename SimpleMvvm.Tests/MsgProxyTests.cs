using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm.Messaging;
using System;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class MsgProxyTests
    {
        [TestMethod]
        public void NewProxyHasEmptyArgumentsAndNoResult()
        {
            var proxy = new MsgProxy();

            Assert.IsFalse(proxy.Handled);
            Assert.AreEqual(0, proxy.Args.Length);
            Assert.IsNull(proxy.Result);
            Assert.IsNull(proxy.GetResult<string>());
            Assert.AreEqual(0, proxy.GetResult<int>());
        }

        [TestMethod]
        public void HandlerCanReadArgumentsAndReturnAResultThroughTheMessenger()
        {
            const string token = "sum";
            var messenger = new Messenger();
            messenger.Register(token, message =>
            {
                var request = (MsgProxy)message;
                request.Result = request.GetArg<int>(0) + request.GetArg<int>(1);
                request.Handled = true;
            }, keepAlive: true);
            var proxy = new MsgProxy { Args = new object[] { 3, 7 } };

            messenger.Send(token, proxy);

            Assert.IsTrue(proxy.Handled);
            Assert.AreEqual(10, proxy.GetResult<int>());
        }

        [TestMethod]
        public void ArgumentConversionSupportsAssignableValuesAndNullDefaults()
        {
            var proxy = new MsgProxy { Args = new object[] { "text", null } };

            Assert.AreEqual("text", proxy.GetArg<object>(0));
            Assert.IsNull(proxy.GetArg<string>(1));
            Assert.AreEqual(0, proxy.GetArg<int>(1));
        }

        [TestMethod]
        public void ProxyRejectsIncompatibleArgumentAndResultTypes()
        {
            var proxy = new MsgProxy { Args = new object[] { 1 }, Result = "2" };

            Assert.ThrowsException<InvalidCastException>(() => proxy.GetArg<long>(0));
            Assert.ThrowsException<InvalidCastException>(() => proxy.GetResult<int>());
        }

        [DataTestMethod]
        [DataRow(-1)]
        [DataRow(1)]
        public void ProxyRejectsIndicesOutsideTheArguments(int index)
        {
            var proxy = new MsgProxy { Args = new object[] { 1 } };

            var exception = Assert.ThrowsException<ArgumentOutOfRangeException>(() => proxy.GetArg<int>(index));

            Assert.AreEqual("index", exception.ParamName);
        }

        [TestMethod]
        public void NullArgumentArrayRejectsReads()
        {
            var proxy = new MsgProxy { Args = null };

            var exception = Assert.ThrowsException<ArgumentOutOfRangeException>(() => proxy.GetArg<object>(0));

            Assert.AreEqual("index", exception.ParamName);
        }
    }
}
