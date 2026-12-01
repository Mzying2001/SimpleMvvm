using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;

namespace Mzying2001.SimpleMvvm.Ioc
{
    /// <summary>
    /// A simple Inversion of Control (IoC) container.
    /// </summary>
    public class SimpleIoc
    {
        private sealed class InstanceEntry
        {
            public Type Type { get; set; }
            public Lifetime Lifetime { get; set; }
            public object Instance { get; set; }
            public bool IsCreated { get; set; }
            public Func<object[], object> Factory { get; set; }
            public Thread Creator { get; set; }
            public bool IsRemoved { get; set; }
            public bool DisposeWhenCreated { get; set; }
        }

        private readonly object _gate = new object();
        private readonly Dictionary<Type, InstanceEntry> _instanceRegistry = new Dictionary<Type, InstanceEntry>();
        private readonly Dictionary<Thread, List<InstanceEntry>> _activeFactories = new Dictionary<Thread, List<InstanceEntry>>();
        private readonly Dictionary<Thread, InstanceEntry> _waitingForCreation = new Dictionary<Thread, InstanceEntry>();

        private object Resolve(InstanceEntry entry, params object[] args)
        {
            var thread = Thread.CurrentThread;
            lock (_gate)
            {
                if (!entry.IsRemoved && _activeFactories.TryGetValue(thread, out var path) && path.Contains(entry))
                {
                    var types = path.ConvertAll(registration => registration.Type);
                    types.Add(entry.Type);
                    throw CircularDependency(types);
                }

                while (!entry.IsRemoved && entry.Creator != null)
                    WaitForCreation(entry, thread);

                if (entry.IsRemoved)
                    throw UnableToResolve(entry.Type);

                if (entry.Lifetime != Lifetime.Transient)
                {
                    if (entry.IsCreated)
                        return entry.Instance;

                    entry.Creator = thread;
                }

                BeginFactory(entry, thread);
            }

            return Create(entry, args, thread);
        }

        private void BeginFactory(InstanceEntry entry, Thread thread)
        {
            if (!_activeFactories.TryGetValue(thread, out var path))
            {
                path = new List<InstanceEntry>();
                _activeFactories.Add(thread, path);
            }

            path.Add(entry);
        }

        private void WaitForCreation(InstanceEntry entry, Thread thread)
        {
            // Follow only the waits managed by this container. Factories run outside the gate.
            var types = new List<Type> { entry.Type };
            var dependency = entry;
            while (!dependency.IsRemoved && dependency.Creator is Thread creator)
            {
                if (creator == thread)
                    throw CircularDependency(types);
                if (!_waitingForCreation.TryGetValue(creator, out dependency))
                    break;
                types.Add(dependency.Type);
            }

            _waitingForCreation.Add(thread, entry);
            try
            {
                Monitor.Wait(_gate);
            }
            finally
            {
                _waitingForCreation.Remove(thread);
            }
        }

        private static InvalidOperationException CircularDependency(List<Type> types)
        {
            return new InvalidOperationException($"Circular dependency detected: {string.Join(" -> ", types)}.");
        }

        private object Create(InstanceEntry entry, object[] args, Thread thread, bool createImmediately = false)
        {
            object instance = null;
            bool succeeded = false;
            bool invalidated = false;
            bool disposeWhenCreated = false;
            try
            {
                instance = entry.Factory(args);
                if (createImmediately && entry.Lifetime == Lifetime.Transient && instance is IDisposable temporary)
                    temporary.Dispose();
                succeeded = true;
            }
            finally
            {
                lock (_gate)
                {
                    var path = _activeFactories[thread];
                    path.RemoveAt(path.Count - 1);
                    if (path.Count == 0)
                        _activeFactories.Remove(thread);

                    if (entry.Creator == thread)
                    {
                        if (createImmediately && !succeeded &&
                            _instanceRegistry.TryGetValue(entry.Type, out var registered) && ReferenceEquals(registered, entry))
                        {
                            _instanceRegistry.Remove(entry.Type);
                            entry.IsRemoved = true;
                        }

                        invalidated = entry.IsRemoved;
                        bool singleton = entry.Lifetime != Lifetime.Transient;
                        disposeWhenCreated = singleton && entry.DisposeWhenCreated;
                        if (singleton && !invalidated)
                        {
                            entry.Instance = instance;
                            entry.IsCreated = succeeded;
                        }
                        entry.Creator = null;
                        Monitor.PulseAll(_gate);
                    }
                }
            }

            if (invalidated)
            {
                if (disposeWhenCreated && instance is IDisposable disposable)
                    disposable.Dispose();
                throw UnableToResolve(entry.Type);
            }

            return instance;
        }

        private bool TryAdd(InstanceEntry entry, bool createImmediately = false)
        {
            var thread = Thread.CurrentThread;
            lock (_gate)
            {
                if (_instanceRegistry.ContainsKey(entry.Type))
                    return false;

                _instanceRegistry.Add(entry.Type, entry);
                if (createImmediately)
                {
                    entry.Creator = thread;
                    BeginFactory(entry, thread);
                }
            }

            if (createImmediately)
                Create(entry, new object[0], thread, createImmediately: true);

            return true;
        }

        private readonly ConcurrentDictionary<Type, Type>
            _typeMappings = new ConcurrentDictionary<Type, Type>();

        /// <summary>
        /// Checks if the type is registered in the IoC container.
        /// </summary>
        public bool IsRegistered(Type type)
        {
            ThrowIfArgumentNull(type, nameof(type));
            lock (_gate)
                return _instanceRegistry.ContainsKey(type);
        }

        /// <summary>
        /// Checks if the type is registered in the IoC container.
        /// </summary>
        public bool IsRegistered<T>()
        {
            return IsRegistered(typeof(T));
        }

        /// <summary>
        /// Registers an instance to the IoC container.
        /// </summary>
        /// <returns>True if the instance was registered, false if it was already registered.</returns>
        public bool Register<T>(T instance)
        {
            Type type = typeof(T);
            ThrowIfArgumentNull(instance, nameof(instance));

            return TryAdd(new InstanceEntry
            { Type = type, Lifetime = Lifetime.Singleton, Instance = instance, IsCreated = true });
        }

        /// <summary>
        /// Registers a type to the IoC container using constructor injection.
        /// </summary>
        /// <returns>True if the type was registered, false if it was already registered.</returns>
        public bool Register<T>(Lifetime lifetime)
            where T : new()
        {
            return Register<T>(false, lifetime);
        }

        /// <summary>
        /// Registers a type to the IoC container using constructor injection.
        /// </summary>
        /// <returns>True if the type was registered, false if it was already registered.</returns>
        /// <remarks>Immediate creation disposes any temporary disposable transient instance.
        /// If creation or disposal fails, the registration is removed and the exception is propagated.</remarks>
        public bool Register<T>(bool createImmediately = false, Lifetime lifetime = Lifetime.Singleton)
            where T : new()
        {
            return Register(() => new T(), createImmediately, lifetime);
        }

        /// <summary>
        /// Registers a factory method to the IoC container.
        /// </summary>
        /// <returns>True if the type was registered, false if it was already registered.</returns>
        public bool Register<T>(Func<T> factory, Lifetime lifetime)
        {
            return Register(factory, false, lifetime);
        }

        /// <summary>
        /// Registers a factory method to the IoC container.
        /// </summary>
        /// <returns>True if the type was registered, false if it was already registered.</returns>
        /// <remarks>Immediate creation disposes any temporary disposable transient instance.
        /// If creation or disposal fails, the registration is removed and the exception is propagated.</remarks>
        public bool Register<T>(Func<T> factory, bool createImmediately = false, Lifetime lifetime = Lifetime.Singleton)
        {
            Type type = typeof(T);
            ThrowIfArgumentNull(factory, nameof(factory));

            var entry = new InstanceEntry
            { Type = type, Lifetime = lifetime, Factory = _ => factory() };

            return TryAdd(entry, createImmediately);
        }

        /// <summary>
        /// Registers a factory method with parameters to the IoC container.
        /// </summary>
        /// <returns>True if the type was registered, false if it was already registered.</returns>
        public bool Register<T>(Func<object[], T> factory, Lifetime lifetime = Lifetime.Singleton)
        {
            Type type = typeof(T);
            ThrowIfArgumentNull(factory, nameof(factory));

            return TryAdd(new InstanceEntry { Type = type, Lifetime = lifetime, Factory = args => factory(args) });
        }

        /// <summary>
        /// Unregisters a type from the IoC container.
        /// </summary>
        /// <param name="type">The registered type to remove.</param>
        /// <param name="disposeInstance">Whether to dispose the singleton. If it is still being created,
        /// the factory's caller disposes it when creation finishes.</param>
        public bool Unregister(Type type, bool disposeInstance = true)
        {
            ThrowIfArgumentNull(type, nameof(type));

            object instance;
            lock (_gate)
            {
                if (!_instanceRegistry.TryGetValue(type, out var entry))
                    return false;

                _instanceRegistry.Remove(type);
                entry.IsRemoved = true;
                entry.DisposeWhenCreated = disposeInstance;
                instance = entry.Instance;
                Monitor.PulseAll(_gate);
            }

            if (disposeInstance && instance is IDisposable disposable)
                disposable.Dispose();
            return true;
        }

        /// <summary>
        /// Unregisters a type from the IoC container.
        /// </summary>
        /// <param name="disposeInstance">Whether to dispose the singleton, including one whose creation is still in progress.</param>
        public bool Unregister<T>(bool disposeInstance = true)
        {
            return Unregister(typeof(T), disposeInstance);
        }

        /// <summary>
        /// Gets an instance of the specified type from the IoC container.
        /// </summary>
        /// <exception cref="KeyNotFoundException">The type has no matching registration or its registration was removed during resolution.</exception>
        /// <exception cref="InvalidOperationException">Resolution encountered a circular dependency or multiple compatible registrations.</exception>
        public object GetInstance(Type type, params object[] args)
        {
            ThrowIfArgumentNull(type, nameof(type));

            if (_typeMappings.TryGetValue(type, out Type mappedType))
                type = mappedType;

            return Resolve(FindEntry(type), args);
        }

        private InstanceEntry FindEntry(Type type)
        {
            lock (_gate)
            {
                if (_instanceRegistry.TryGetValue(type, out var entry))
                    return entry;

                var candidates = new List<InstanceEntry>();
                foreach (var pair in _instanceRegistry)
                {
                    if (type.IsAssignableFrom(pair.Key))
                        candidates.Add(pair.Value);
                }

                if (candidates.Count == 1)
                    return candidates[0];
                if (candidates.Count > 1)
                {
                    var names = candidates.ConvertAll(candidate => candidate.Type.ToString());
                    names.Sort(StringComparer.Ordinal);
                    throw new InvalidOperationException(
                        $"Multiple registrations match type {type}: {string.Join(", ", names)}. Set an explicit type mapping.");
                }
            }

            throw UnableToResolve(type);
        }

        private static KeyNotFoundException UnableToResolve(Type type)
        {
            return new KeyNotFoundException($"Unable to resolve type {type}.");
        }

        /// <summary>
        /// Gets an instance of the specified type from the IoC container.
        /// </summary>
        /// <exception cref="KeyNotFoundException">The type has no matching registration or its registration was removed during resolution.</exception>
        /// <exception cref="InvalidOperationException">Resolution encountered a circular dependency or multiple compatible registrations.</exception>
        public T GetInstance<T>(params object[] args)
        {
            return (T)GetInstance(typeof(T), args);
        }

        /// <summary>
        /// Sets a type mapping for the IoC container.
        /// </summary>
        /// <exception cref="ArgumentException"></exception>
        public void SetTypeMapping(Type abstraction, Type implementation)
        {
            ThrowIfArgumentNull(abstraction, nameof(abstraction));
            ThrowIfArgumentNull(implementation, nameof(implementation));

            if (!abstraction.IsAssignableFrom(implementation))
                throw new ArgumentException($"Type {implementation} is not assignable to {abstraction}.");

            _typeMappings[abstraction] = implementation;
        }

        /// <summary>
        /// Sets a type mapping for the IoC container.
        /// </summary>
        /// <exception cref="ArgumentException"></exception>
        public void SetTypeMapping<TAbstraction, TImplementation>()
            where TImplementation : TAbstraction
        {
            SetTypeMapping(typeof(TAbstraction), typeof(TImplementation));
        }

        /// <summary>
        /// Removes a type mapping from the IoC container.
        /// </summary>
        public bool RemoveTypeMapping(Type abstraction)
        {
            ThrowIfArgumentNull(abstraction, nameof(abstraction));
            return _typeMappings.TryRemove(abstraction, out _);
        }

        /// <summary>
        /// Removes a type mapping from the IoC container.
        /// </summary>
        public bool RemoveTypeMapping<TAbstraction>()
        {
            return RemoveTypeMapping(typeof(TAbstraction));
        }

        /// <summary>
        /// Gets the mapped type for the specified abstraction.
        /// </summary>
        /// <returns>The mapped type, or null if no mapping exists.</returns>
        public Type GetMappedType(Type abstraction)
        {
            ThrowIfArgumentNull(abstraction, nameof(abstraction));

            if (_typeMappings.TryGetValue(abstraction, out Type implementation))
                return implementation;

            return null;
        }

        /// <summary>
        /// Gets the mapped type for the specified abstraction.
        /// </summary>
        /// <returns>The mapped type, or null if no mapping exists.</returns>
        public Type GetMappedType<TAbstraction>()
        {
            return GetMappedType(typeof(TAbstraction));
        }

        /// <summary>
        /// Throws an ArgumentNullException if the value is null.
        /// </summary>
        private static void ThrowIfArgumentNull(object value, string name)
        {
            if (value == null)
                throw new ArgumentNullException(name);
        }



        /// <summary>
        /// Global instance of the IoC container.
        /// </summary>
        public static SimpleIoc Global { get; } = new SimpleIoc();
    }
}
