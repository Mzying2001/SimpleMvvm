using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm.Command;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class DelegateCommandTests
    {
        [TestMethod]
        public void DelegateCommandRunsConfiguredActionsAndAllowsAnUnsetAction()
        {
            var calls = new List<object>();
            var parameter = new object();
            var command = new DelegateCommand();
            ICommand binding = command;
            binding.Execute(parameter);

            command.Execute = calls.Add;
            binding.Execute(parameter);
            ((ICommand)new DelegateCommand(calls.Add)).Execute("parameter");
            ((ICommand)new DelegateCommand(() => calls.Add("parameterless"))).Execute(parameter);

            CollectionAssert.AreEqual(new[] { parameter, "parameter", "parameterless" }, calls);
        }

        [TestMethod]
        public void NullParameterlessActionLeavesCommandUnconfigured()
        {
            var command = new DelegateCommand((Action)null);
            ((ICommand)command).Execute(null);
            Assert.IsNull(command.Execute);
        }

        [TestMethod]
        public void CanExecuteUsesItsFlagBeforeEvaluatingThePredicate()
        {
            var command = new DelegateCommand();
            ICommand binding = command;
            var allowed = new object();
            var denied = new object();
            var evaluated = new List<object>();

            Assert.IsTrue(command.CanExecute);
            Assert.IsTrue(binding.CanExecute(null));

            command.CanExecuteFunc = parameter =>
            {
                evaluated.Add(parameter);
                return ReferenceEquals(allowed, parameter);
            };

            Assert.IsTrue(binding.CanExecute(allowed));
            Assert.IsFalse(binding.CanExecute(denied));
            command.CanExecute = false;
            Assert.IsFalse(binding.CanExecute(allowed));
            CollectionAssert.AreEqual(new[] { allowed, denied }, evaluated);
        }

        [TestMethod]
        public void CanExecuteChangedReportsFlagChangesAndExplicitRaises()
        {
            var command = new DelegateCommand();
            ICommand binding = command;
            var states = new List<bool>();
            EventHandler handler = (sender, args) =>
            {
                Assert.AreSame(command, sender);
                Assert.AreSame(EventArgs.Empty, args);
                states.Add(binding.CanExecute(null));
            };
            binding.CanExecuteChanged += handler;

            command.CanExecute = true;
            command.CanExecute = false;
            command.CanExecute = false;
            command.CanExecute = true;
            command.RaiseCanExecuteChanged();
            binding.CanExecuteChanged -= handler;
            command.CanExecute = false;

            CollectionAssert.AreEqual(new[] { false, true, true }, states);
        }

        [TestMethod]
        public void ReplacingCanExecutePredicateNotifiesWhenTheDelegateChanges()
        {
            var command = new DelegateCommand();
            ICommand binding = command;
            var states = new List<bool>();
            binding.CanExecuteChanged += (sender, args) => states.Add(binding.CanExecute(null));
            Func<object, bool> deny = _ => false;

            command.CanExecuteFunc = deny;
            command.CanExecuteFunc = deny;
            command.CanExecuteFunc = null;

            CollectionAssert.AreEqual(new[] { false, true }, states);
        }

        [TestMethod]
        public void CanExecuteChangedUsesTheSubscriptionContextAcrossThreads()
        {
            var command = new DelegateCommand();
            var context = new QueuedSynchronizationContext();
            int owner = Thread.CurrentThread.ManagedThreadId;
            int notifiedOn = 0;
            context.Run(() => command.CanExecuteChanged += (sender, args) =>
                notifiedOn = Thread.CurrentThread.ManagedThreadId);

            Task.Run(() => command.CanExecute = false).GetAwaiter().GetResult();
            Assert.AreEqual(0, notifiedOn);
            context.RunNext();

            Assert.AreEqual(owner, notifiedOn);
        }

        [TestMethod]
        public void GenericCommandPassesValuesAndTreatsNullAsDefault()
        {
            var values = new List<int>();
            var command = new DelegateCommand<int>(values.Add);
            ICommand binding = command;

            binding.Execute(7);
            command.Execute(null);

            CollectionAssert.AreEqual(new[] { 7, 0 }, values);
            Assert.ThrowsException<InvalidCastException>(() => binding.Execute("7"));
        }

        [TestMethod]
        public void GenericCommandsRejectIncompatibleParametersBeforeEvaluatingPredicate()
        {
            var synchronous = new DelegateCommand<int>();
            var asynchronous = new AsyncDelegateCommand<int>();
            int evaluations = 0;
            synchronous.CanExecuteFunc = asynchronous.CanExecuteFunc = _ =>
            {
                evaluations++;
                return true;
            };

            foreach (ICommand command in new ICommand[] { synchronous, asynchronous })
            {
                Assert.IsFalse(command.CanExecute("7"));
                Assert.IsTrue(command.CanExecute(7));
                Assert.IsTrue(command.CanExecute(null));
            }

            Assert.AreEqual(4, evaluations);
        }

        [TestMethod]
        public void BaseExecuteSetterConfiguresGenericCommands()
        {
            var values = new List<object>();
            DelegateCommand synchronous = new DelegateCommand<int>();
            DelegateCommand asynchronous = new AsyncDelegateCommand<int>();

            foreach (var command in new[] { synchronous, asynchronous })
            {
                command.Execute = values.Add;
                ((ICommand)command).Execute(7);
                command.Execute = null;
                ((ICommand)command).Execute(8);
            }

            CollectionAssert.AreEqual(new object[] { 7, 7 }, values);
        }

        [TestMethod]
        public void GenericCommandUsesAnActionAssignedAfterConstruction()
        {
            var command = new DelegateCommand<string>();
            ICommand binding = command;
            var values = new List<string>();
            binding.Execute("before assignment");

            command.ExecuteGeneric = values.Add;
            binding.Execute("value");
            binding.Execute(null);

            CollectionAssert.AreEqual(new[] { "value", null }, values);
        }
    }
}
