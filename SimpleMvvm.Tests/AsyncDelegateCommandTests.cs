using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm.Command;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Input;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class AsyncDelegateCommandTests
    {
        [TestMethod]
        [Timeout(10000)]
        public async Task AsyncCommandRunsConfiguredActionsAndAllowsAnUnsetAction()
        {
            var calls = new List<object>();
            var parameter = new object();
            var command = new AsyncDelegateCommand();
            ((ICommand)command).Execute(parameter);

            command.ExecuteAsync = value =>
            {
                calls.Add(value);
                return Task.CompletedTask;
            };
            await command.ExecuteAsync(parameter);

            var withParameter = new AsyncDelegateCommand(value =>
            {
                calls.Add(value);
                return Task.CompletedTask;
            });
            ((ICommand)withParameter).Execute("parameter");

            var withoutParameter = new AsyncDelegateCommand(() =>
            {
                calls.Add("parameterless");
                return Task.CompletedTask;
            });
            withoutParameter.Execute(parameter);

            CollectionAssert.AreEqual(new[] { parameter, "parameter", "parameterless" }, calls);
        }

        [TestMethod]
        public void NullParameterlessAsyncActionLeavesCommandUnconfigured()
        {
            var command = new AsyncDelegateCommand((Func<Task>)null);
            Assert.IsNull(command.ExecuteAsync);
            ((ICommand)command).Execute(null);
        }

        [TestMethod]
        [Timeout(10000)]
        public async Task GenericAsyncCommandPassesValuesAndTreatsNullAsDefault()
        {
            var values = new List<int>();
            var command = new AsyncDelegateCommand<int>(value =>
            {
                values.Add(value);
                return Task.CompletedTask;
            });

            ((ICommand)command).Execute(7);
            await command.ExecuteAsync(null);

            CollectionAssert.AreEqual(new[] { 7, 0 }, values);
            await Assert.ThrowsExceptionAsync<InvalidCastException>(() => command.ExecuteAsync("7"));
        }

        [TestMethod]
        [Timeout(10000)]
        public async Task GenericAsyncCommandUsesAnActionAssignedAfterConstruction()
        {
            var command = new AsyncDelegateCommand<string>();
            var values = new List<string>();
            await command.ExecuteAsync("before assignment");

            command.ExecuteAsyncGeneric = value =>
            {
                values.Add(value);
                return Task.CompletedTask;
            };
            await command.ExecuteAsync("value");
            await command.ExecuteAsync(null);

            CollectionAssert.AreEqual(new[] { "value", null }, values);
        }

        [TestMethod]
        [Timeout(15000)]
        public void CommandDisablesDuringExecutionAndRaisesEventsWhenItStartsAndFinishes()
        {
            var completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            var context = new QueuedSynchronizationContext();
            var command = new AsyncDelegateCommand(() => completion.Task);
            ICommand binding = command;
            var states = new List<bool>();
            command.CanExecuteFunc = parameter => Equals(parameter, "allowed");
            command.CanExecuteChanged += (sender, args) => states.Add(binding.CanExecute("allowed"));

            Assert.IsTrue(binding.CanExecute("allowed"));
            Assert.IsFalse(binding.CanExecute("denied"));
            context.Run(() => binding.Execute("allowed"));

            Assert.IsFalse(binding.CanExecute("allowed"));
            CollectionAssert.AreEqual(new[] { false }, states);

            completion.SetResult(null);
            context.RunUntil(() => binding.CanExecute("allowed"));

            CollectionAssert.AreEqual(new[] { false, true }, states);
            Assert.IsFalse(binding.CanExecute("denied"));
        }

        [TestMethod]
        [Timeout(15000)]
        public void ConsecutiveExecutionsRunOneAtATime()
        {
            var first = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            var second = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            var context = new QueuedSynchronizationContext();
            var started = new List<string>();
            var command = new AsyncDelegateCommand<string>(parameter =>
            {
                started.Add(parameter);
                return parameter == "first" ? first.Task : second.Task;
            });
            ICommand binding = command;
            var states = new List<bool>();
            binding.CanExecuteChanged += (sender, args) => states.Add(binding.CanExecute(null));

            context.Run(() =>
            {
                binding.Execute("first");
                binding.Execute("second");
            });

            CollectionAssert.AreEqual(new[] { "first" }, started);
            Assert.IsFalse(binding.CanExecute(null));

            first.SetResult(null);
            context.RunUntil(() => started.Count == 2);

            CollectionAssert.AreEqual(new[] { "first", "second" }, started);
            Assert.IsFalse(binding.CanExecute(null));

            second.SetResult(null);
            context.RunUntil(() => binding.CanExecute(null));
            CollectionAssert.AreEqual(new[] { false, true }, states);
        }

        [TestMethod]
        [Timeout(15000)]
        public void CommandReportsExecutionFailureAndCanRunAgain()
        {
            var completion = new TaskCompletionSource<object>(TaskCreationOptions.RunContinuationsAsynchronously);
            var expected = new InvalidOperationException("execution failed");
            var context = new QueuedSynchronizationContext();
            var command = new AsyncDelegateCommand(() => completion.Task);
            ICommand binding = command;
            var states = new List<bool>();
            var parameter = new object();
            AsyncCommandExecutionFailedEventArgs failure = null;
            command.ExecutionFailed += (sender, args) => failure = args;
            command.CanExecuteChanged += (sender, args) => states.Add(binding.CanExecute(null));
            context.Run(() => binding.Execute(parameter));

            completion.SetException(expected);
            context.RunUntil(() => binding.CanExecute(null));
            bool drained = false;
            context.Post(_ => drained = true, null);
            context.RunUntil(() => drained);
            Assert.AreSame(expected, failure.Exception);
            Assert.AreSame(parameter, failure.Parameter);
            var ranAgain = false;
            command.ExecuteAsync = _ =>
            {
                ranAgain = true;
                return Task.CompletedTask;
            };
            context.Run(() => binding.Execute(null));

            Assert.IsTrue(ranAgain);
            Assert.IsTrue(binding.CanExecute(null));
            CollectionAssert.AreEqual(new[] { false, true, false, true }, states);
        }

        [TestMethod]
        public async Task BaseExecuteAsyncSetterConfiguresGenericCommand()
        {
            var values = new List<object>();
            AsyncDelegateCommand command = new AsyncDelegateCommand<int>();

            command.ExecuteAsync = value =>
            {
                values.Add(value);
                return Task.CompletedTask;
            };
            await command.ExecuteAsync(7);
            command.ExecuteAsync = null;
            await command.ExecuteAsync(8);

            CollectionAssert.AreEqual(new object[] { 7 }, values);
        }

        [TestMethod]
        public void CancellationDoesNotReportExecutionFailure()
        {
            var context = new QueuedSynchronizationContext();
            var command = new AsyncDelegateCommand(() => Task.FromCanceled(new System.Threading.CancellationToken(true)));
            bool reported = false;
            command.ExecutionFailed += (sender, args) => reported = true;
            ICommand binding = command;

            context.Run(() => binding.Execute(null));
            bool drained = false;
            context.Post(_ => drained = true, null);
            context.RunUntil(() => drained);

            Assert.IsFalse(reported);
            Assert.IsTrue(binding.CanExecute(null));
        }
    }
}
