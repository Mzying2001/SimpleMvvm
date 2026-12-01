using Microsoft.VisualStudio.TestTools.UnitTesting;
using Mzying2001.SimpleMvvm.Ioc;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace SimpleMvvm.Tests
{
    [TestClass]
    public class SimpleIocTests
    {
        [TestMethod]
        public void RegisterInstanceUsesTheRequestedTypeAndRejectsDuplicates()
        {
            var container = new SimpleIoc();
            var first = new Service();
            var second = new Service();

            Assert.IsFalse(container.IsRegistered<IService>());
            Assert.IsTrue(container.Register<IService>(first));
            Assert.IsFalse(container.Register<IService>(second));

            Assert.IsTrue(container.IsRegistered(typeof(IService)));
            Assert.IsFalse(container.IsRegistered<Service>());
            Assert.AreSame(first, container.GetInstance<IService>());
            Assert.AreSame(first, container.GetInstance(typeof(IService)));
        }

        [TestMethod]
        public void RegisteredTypesHonorSingletonAndTransientLifetimes()
        {
            var singletons = new SimpleIoc();
            var transients = new SimpleIoc();

            Assert.IsTrue(singletons.Register<Service>(createImmediately: true));
            Assert.IsTrue(transients.Register<Service>(Lifetime.Transient));

            Assert.AreSame(singletons.GetInstance<Service>(), singletons.GetInstance<Service>());
            Assert.AreNotSame(transients.GetInstance<Service>(), transients.GetInstance<Service>());
        }

        [TestMethod]
        public void EagerTransientDisposesTheInstanceCreatedDuringRegistration()
        {
            var container = new SimpleIoc();
            var eager = new DisposableService();
            var resolved = new DisposableService();
            var instances = new Queue<DisposableService>(new[] { eager, resolved });

            Assert.IsTrue(container.Register(() => instances.Dequeue(), createImmediately: true, lifetime: Lifetime.Transient));
            Assert.AreEqual(1, eager.DisposeCount);
            Assert.AreSame(resolved, container.GetInstance<DisposableService>());
            Assert.IsTrue(container.Unregister<DisposableService>());
            Assert.AreEqual(0, resolved.DisposeCount);
        }

        [TestMethod]
        public void FailedDisposalOfAnEagerTransientRollsBackRegistration()
        {
            var container = new SimpleIoc();
            var expected = new InvalidOperationException("disposal failure");
            var actual = Assert.ThrowsException<InvalidOperationException>(() => container.Register(
                () => new DisposableService { OnDispose = () => throw expected },
                createImmediately: true, lifetime: Lifetime.Transient));

            Assert.AreSame(expected, actual);
            Assert.IsFalse(container.IsRegistered<DisposableService>());
        }

        [TestMethod]
        public void SingletonFactoryRunsOnFirstResolution()
        {
            var container = new SimpleIoc();
            var calls = 0;
            Assert.IsTrue(container.Register<Service>(() =>
            {
                calls++;
                return new Service();
            }, Lifetime.Singleton));

            Assert.AreEqual(0, calls);
            var service = container.GetInstance<Service>();
            Assert.AreSame(service, container.GetInstance<Service>());
            Assert.AreEqual(1, calls);
        }

        [TestMethod]
        public void ImmediateRegistrationInvokesTheFactoryOnlyForTheAcceptedRegistration()
        {
            var container = new SimpleIoc();
            var service = new Service();
            var calls = 0;
            Func<Service> factory = () =>
            {
                calls++;
                return service;
            };

            Assert.IsTrue(container.Register<Service>(factory, createImmediately: true));
            Assert.AreEqual(1, calls);
            Assert.IsFalse(container.Register<Service>(factory, createImmediately: true));
            Assert.AreSame(service, container.GetInstance<Service>());
            Assert.AreEqual(1, calls);
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void SingletonCachesASuccessfulNullFactoryResult(bool createImmediately)
        {
            var container = new SimpleIoc();
            int calls = 0;
            Assert.IsTrue(container.Register<Service>(() =>
            {
                calls++;
                return null;
            }, createImmediately: createImmediately));

            Assert.IsNull(container.GetInstance<Service>());
            Assert.IsNull(container.GetInstance<Service>());
            Assert.AreEqual(1, calls);
        }

        [DataTestMethod]
        [DataRow(Lifetime.Singleton)]
        [DataRow(Lifetime.Transient)]
        public void ParameterizedFactoryReceivesArgumentsWhenCreatingAnInstance(Lifetime lifetime)
        {
            var container = new SimpleIoc();
            Assert.IsTrue(container.Register<ParameterizedService>(
                args => new ParameterizedService((string)args[0], (int)args[1]), lifetime));

            var first = container.GetInstance<ParameterizedService>("first", 10);
            var second = (ParameterizedService)container.GetInstance(typeof(ParameterizedService), "second", 20);

            Assert.AreEqual("first", first.Name);
            Assert.AreEqual(10, first.Value);
            if (lifetime == Lifetime.Singleton)
            {
                Assert.AreSame(first, second);
            }
            else
            {
                Assert.AreNotSame(first, second);
                Assert.AreEqual("second", second.Name);
                Assert.AreEqual(20, second.Value);
            }
        }

        [DataTestMethod]
        [DataRow(Lifetime.Singleton)]
        [DataRow(Lifetime.Transient)]
        public void EagerFactoryFailureRollsBackRegistration(Lifetime lifetime)
        {
            var container = new SimpleIoc();
            var expected = new InvalidOperationException("eager failure");
            var actual = Assert.ThrowsException<InvalidOperationException>(() =>
                container.Register<Service>(() => throw expected, createImmediately: true, lifetime: lifetime));

            Assert.AreSame(expected, actual);
            Assert.IsFalse(container.IsRegistered<Service>());
            Assert.IsTrue(container.Register<Service>());
        }

        [TestMethod]
        [Timeout(15000)]
        public async Task FailedEagerFactoryPreservesAReplacementRegistration()
        {
            var container = new SimpleIoc();
            var replacement = new Service();
            var expected = new InvalidOperationException("eager failure");
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                var registration = Task.Run(() => container.Register<Service>(() =>
                {
                    entered.Set();
                    Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
                    throw expected;
                }, createImmediately: true));

                try
                {
                    Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5)));
                    Assert.IsTrue(container.Unregister<Service>());
                    Assert.IsTrue(container.Register(replacement));
                }
                finally
                {
                    release.Set();
                }

                var actual = await Assert.ThrowsExceptionAsync<InvalidOperationException>(async () => await registration);
                Assert.AreSame(expected, actual);
                Assert.AreSame(replacement, container.GetInstance<Service>());
            }
        }

        [TestMethod]
        [Timeout(15000)]
        public async Task ConcurrentResolutionsShareOneSingleton()
        {
            var container = new SimpleIoc();
            var calls = 0;
            container.Register<Service>(() =>
            {
                Interlocked.Increment(ref calls);
                return new Service();
            });

            using (var start = new Barrier(2))
            {
                Func<Service> resolve = () =>
                {
                    Assert.IsTrue(start.SignalAndWait(TimeSpan.FromSeconds(5)), "Both callers should reach the barrier.");
                    return container.GetInstance<Service>();
                };
                var first = Task.Factory.StartNew(resolve, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                var second = Task.Factory.StartNew(resolve, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                var instances = await Task.WhenAll(first, second);

                Assert.AreSame(instances[0], instances[1]);
                Assert.AreEqual(1, calls);
            }
        }

        [TestMethod]
        [Timeout(15000)]
        public async Task ConcurrentFactoryCycleReportsBothTypesWithoutDeadlocking()
        {
            var container = new SimpleIoc();
            using (var entered = new Barrier(2))
            {
                int serviceCalls = 0;
                int otherCalls = 0;
                container.Register<Service>(() =>
                {
                    if (Interlocked.Increment(ref serviceCalls) == 1)
                        Assert.IsTrue(entered.SignalAndWait(TimeSpan.FromSeconds(5)));
                    container.GetInstance<OtherService>();
                    return new Service();
                });
                container.Register<OtherService>(() =>
                {
                    if (Interlocked.Increment(ref otherCalls) == 1)
                        Assert.IsTrue(entered.SignalAndWait(TimeSpan.FromSeconds(5)));
                    container.GetInstance<Service>();
                    return new OtherService();
                });

                var first = Task.Factory.StartNew(() => Assert.ThrowsException<InvalidOperationException>(
                    () => container.GetInstance<Service>()), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                var second = Task.Factory.StartNew(() => Assert.ThrowsException<InvalidOperationException>(
                    () => container.GetInstance<OtherService>()), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
                var completion = Task.WhenAll(first, second);
                Assert.AreSame(completion, await Task.WhenAny(completion, Task.Delay(3000)), "Circular resolution should complete.");
                foreach (var exception in await completion)
                {
                    StringAssert.Contains(exception.Message, nameof(Service));
                    StringAssert.Contains(exception.Message, nameof(OtherService));
                }
            }
        }

        [TestMethod]
        public void RecursiveFactoriesReportTheCycleAndAllowRetry()
        {
            var container = new SimpleIoc();
            bool recursive = true;
            container.Register<Service>(() =>
            {
                container.GetInstance<OtherService>();
                return new Service();
            });
            container.Register<OtherService>(() =>
            {
                if (recursive)
                    container.GetInstance<Service>();
                return new OtherService();
            }, Lifetime.Transient);

            var exception = Assert.ThrowsException<InvalidOperationException>(() => container.GetInstance<Service>());
            StringAssert.Contains(exception.Message, nameof(Service));
            StringAssert.Contains(exception.Message, nameof(OtherService));
            recursive = false;
            Assert.IsNotNull(container.GetInstance<Service>());
        }

        [TestMethod]
        public void ResolutionUsesAnAssignableRegistrationUntilAnExactRegistrationExists()
        {
            var container = new SimpleIoc();
            var assignable = new Service();
            var exact = new OtherService();
            container.Register(assignable);

            Assert.IsFalse(container.IsRegistered<IService>());
            Assert.AreSame(assignable, container.GetInstance<IService>());

            container.Register<IService>(exact);

            Assert.AreSame(exact, container.GetInstance<IService>());
            Assert.AreSame(assignable, container.GetInstance<Service>());
        }

        [TestMethod]
        public void ResolutionReportsAmbiguityUntilAnExplicitChoiceIsRegistered()
        {
            var container = new SimpleIoc();
            var first = new Service();
            var second = new OtherService();
            container.Register(first);
            container.Register(second);

            var exception = Assert.ThrowsException<InvalidOperationException>(() => container.GetInstance<IService>());
            StringAssert.Contains(exception.Message, typeof(IService).ToString());
            StringAssert.Contains(exception.Message, typeof(Service).ToString());
            StringAssert.Contains(exception.Message, typeof(OtherService).ToString());

            container.Register<IService>(first);
            Assert.AreSame(first, container.GetInstance<IService>());
            container.SetTypeMapping<IService, OtherService>();
            Assert.AreSame(second, container.GetInstance<IService>());
        }

        [TestMethod]
        public void ExplicitMappingOverridesExactRegistrationAndCanBeReplacedOrRemoved()
        {
            var container = new SimpleIoc();
            var exact = new Service();
            var mapped = new Service();
            var replacement = new OtherService();
            container.Register<IService>(exact);
            container.Register(mapped);
            container.Register(replacement);
            Assert.IsNull(container.GetMappedType<IService>());

            container.SetTypeMapping<IService, Service>();
            Assert.AreEqual(typeof(Service), container.GetMappedType(typeof(IService)));
            Assert.AreSame(mapped, container.GetInstance<IService>());

            container.SetTypeMapping(typeof(IService), typeof(OtherService));
            Assert.AreEqual(typeof(OtherService), container.GetMappedType<IService>());
            Assert.AreSame(replacement, container.GetInstance(typeof(IService)));

            Assert.IsTrue(container.RemoveTypeMapping<IService>());
            Assert.IsFalse(container.RemoveTypeMapping(typeof(IService)));
            Assert.IsNull(container.GetMappedType<IService>());
            Assert.AreSame(exact, container.GetInstance<IService>());
        }

        [TestMethod]
        public void ResolutionRequiresARegistrationForTheMappedType()
        {
            var container = new SimpleIoc();
            Assert.ThrowsException<KeyNotFoundException>(() => container.GetInstance<Service>());

            container.Register<IService>(new Service());
            container.SetTypeMapping<IService, OtherService>();

            Assert.ThrowsException<KeyNotFoundException>(() => container.GetInstance<IService>());
        }

        [TestMethod]
        public void UnregisterDisposesTheStoredInstanceByDefault()
        {
            var container = new SimpleIoc();
            var service = new DisposableService();
            container.Register(service);

            Assert.IsTrue(container.Unregister(typeof(DisposableService)));
            Assert.IsFalse(container.Unregister(typeof(DisposableService)));
            Assert.IsFalse(container.IsRegistered<DisposableService>());
            Assert.AreEqual(1, service.DisposeCount);
            Assert.ThrowsException<KeyNotFoundException>(() => container.GetInstance<DisposableService>());
        }

        [TestMethod]
        public void UnregisterCanLeaveTheStoredInstanceUndisposed()
        {
            var container = new SimpleIoc();
            var service = new DisposableService();
            container.Register<DisposableService>(() => service);
            Assert.AreSame(service, container.GetInstance<DisposableService>());

            Assert.IsTrue(container.Unregister<DisposableService>(disposeInstance: false));

            Assert.IsFalse(container.IsRegistered<DisposableService>());
            Assert.AreEqual(0, service.DisposeCount);
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        [Timeout(15000)]
        public async Task UnregisterInvalidatesASingletonStillBeingCreated(bool disposeInstance)
        {
            var container = new SimpleIoc();
            var original = new DisposableService();
            var replacement = new DisposableService();
            using (var entered = new ManualResetEventSlim())
            using (var release = new ManualResetEventSlim())
            {
                container.Register(() =>
                {
                    entered.Set();
                    Assert.IsTrue(release.Wait(TimeSpan.FromSeconds(5)));
                    return original;
                });

                var resolution = Task.Run(() => container.GetInstance<DisposableService>());
                try
                {
                    Assert.IsTrue(entered.Wait(TimeSpan.FromSeconds(5)));
                    Assert.IsTrue(container.Unregister<DisposableService>(disposeInstance));
                    Assert.IsTrue(container.Register(replacement));
                }
                finally
                {
                    release.Set();
                }

                await Assert.ThrowsExceptionAsync<KeyNotFoundException>(async () => await resolution);
                Assert.AreEqual(disposeInstance ? 1 : 0, original.DisposeCount);
                Assert.AreSame(replacement, container.GetInstance<DisposableService>());
                Assert.AreEqual(0, replacement.DisposeCount);
            }
        }

        [TestMethod]
        public void UnregisterDoesNotCreateALazyInstanceOrDisposeATransientInstance()
        {
            var container = new SimpleIoc();
            var calls = 0;
            Func<DisposableService> factory = () =>
            {
                calls++;
                return new DisposableService();
            };

            container.Register<DisposableService>(factory);
            Assert.IsTrue(container.Unregister<DisposableService>());
            Assert.AreEqual(0, calls);

            container.Register<DisposableService>(factory, Lifetime.Transient);
            var transient = container.GetInstance<DisposableService>();
            Assert.IsTrue(container.Unregister<DisposableService>());
            Assert.AreEqual(1, calls);
            Assert.AreEqual(0, transient.DisposeCount);
        }

        [TestMethod]
        public void RegistrationRejectsNullInstancesAndFactories()
        {
            var container = new SimpleIoc();

            Assert.AreEqual("instance", Assert.ThrowsException<ArgumentNullException>(
                () => container.Register<Service>((Service)null)).ParamName);
            Assert.AreEqual("factory", Assert.ThrowsException<ArgumentNullException>(
                () => container.Register<Service>((Func<Service>)null)).ParamName);
            Assert.AreEqual("factory", Assert.ThrowsException<ArgumentNullException>(
                () => container.Register<Service>((Func<object[], Service>)null)).ParamName);
            Assert.IsFalse(container.IsRegistered<Service>());
        }

        [TestMethod]
        public void TypeBasedOperationsRejectNullTypeArguments()
        {
            var container = new SimpleIoc();

            Assert.AreEqual("type", Assert.ThrowsException<ArgumentNullException>(() => container.IsRegistered(null)).ParamName);
            Assert.AreEqual("type", Assert.ThrowsException<ArgumentNullException>(() => container.GetInstance(null)).ParamName);
            Assert.AreEqual("type", Assert.ThrowsException<ArgumentNullException>(() => container.Unregister(null)).ParamName);
            Assert.AreEqual("abstraction", Assert.ThrowsException<ArgumentNullException>(() => container.GetMappedType(null)).ParamName);
            Assert.AreEqual("abstraction", Assert.ThrowsException<ArgumentNullException>(() => container.RemoveTypeMapping(null)).ParamName);
            Assert.AreEqual("abstraction", Assert.ThrowsException<ArgumentNullException>(
                () => container.SetTypeMapping(null, typeof(Service))).ParamName);
            Assert.AreEqual("implementation", Assert.ThrowsException<ArgumentNullException>(
                () => container.SetTypeMapping(typeof(IService), null)).ParamName);
        }

        [TestMethod]
        public void InvalidMappingLeavesTheExistingMappingInPlace()
        {
            var container = new SimpleIoc();
            container.SetTypeMapping<IService, Service>();

            Assert.ThrowsException<ArgumentException>(() => container.SetTypeMapping(typeof(IService), typeof(object)));

            Assert.AreEqual(typeof(Service), container.GetMappedType<IService>());
        }

        [TestMethod]
        public void GlobalReturnsTheSameContainer()
        {
            var global = SimpleIoc.Global;
            Assert.IsNotNull(global);
            Assert.AreSame(global, SimpleIoc.Global);
        }

        private interface IService
        {
        }

        private sealed class Service : IService
        {
        }

        private sealed class OtherService : IService
        {
        }

        private sealed class ParameterizedService
        {
            public ParameterizedService(string name, int value)
            {
                Name = name;
                Value = value;
            }

            public string Name { get; }
            public int Value { get; }
        }

        private sealed class DisposableService : IDisposable
        {
            public int DisposeCount { get; private set; }
            public Action OnDispose { get; set; }

            public void Dispose()
            {
                DisposeCount++;
                OnDispose?.Invoke();
            }
        }
    }
}
