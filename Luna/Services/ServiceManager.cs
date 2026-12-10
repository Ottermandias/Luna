using System.Reflection;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Luna;

/// <summary> A service manager that handles some additional things like Dalamud services for Dependency Injection. </summary>
/// <remarks> Call <see cref="EnsureRequiredServices"/> when finished setting up to create the service provider. </remarks>
public class ServiceManager : IDisposable, IAsyncDisposable
{
    private static readonly Type ServiceType     = typeof(IService);
    private static readonly Type ScopedType      = typeof(IScopedService);
    private static readonly Type SingletonType   = typeof(ISingletonService);
    private static readonly Type ConstructedType = typeof(IConstructedService);
    private static readonly Type RequiredType    = typeof(IRequiredService);
    private static readonly Type CreatableType   = typeof(ICreatableService);

    private readonly MainLogger        _logger;
    private readonly ServiceCollection _collection   = [];
    private readonly HashSet<object>   _ownedObjects = [];

    /// <summary> Keeps track of the time required to launch all services. </summary>
    public readonly StartTimeTracker Timers = new();

    /// <summary> The base service provider after setup. </summary>
    private ServiceProvider? _provider;

    /// <summary> Whether a provider was constructed. </summary>
    public bool HasProvider
        => _provider is not null;

    /// <summary> The current scope, if any. </summary>
    private AsyncServiceScope? _scope;

    /// <summary> Whether we are currently within a scope. </summary>
    public bool InScope
        => _scope is not null;

    private IServiceProvider? Provider
        => _scope?.ServiceProvider ?? _provider;

    /// <summary> Create a service manager. </summary>
    /// <param name="logger"> The logger to use. </param>
    /// <param name="name"> The name for the window system if requested. Requires IUiBuilder to be available. </param>
    public ServiceManager(MainLogger logger, string? name = null)
    {
        _logger = logger;

        // Add logging services and self.
        _collection.AddSingleton(ServiceDescriptor.Singleton(typeof(ILogger<>), typeof(MainLogger<>)));
        _collection.AddSingleton<ILogger>(_logger);
        _collection.AddSingleton<LunaLogger>(_logger);
        _collection.AddSingleton(_logger);
        _collection.AddSingleton(this);
        if (name is not null)
            _collection.AddScoped(WindowSystem.Factory(name));
    }

    /// <summary> Enter a new scope. This only supports entering a single scope, which has to be exited before entering another one. </summary>
    public void EnterScope()
    {
        lock (this)
        {
            if (!HasProvider)
                throw new Exception("No service provider was constructed.");
            if (InScope)
                throw new Exception("This service manager does not support nested scopes.");

            _scope = _provider!.CreateAsyncScope();
        }
    }

    /// <summary> Exit an existing scope. </summary>
    public ValueTask ExitScope()
    {
        lock (this)
        {
            if (!InScope)
                throw new Exception("No scope was entered.");

            var ret = _scope!.Value.DisposeAsync();
            _scope = null;
            return ret;
        }
    }

    /// <summary> Get all services that implement a specific interface or class. </summary>
    /// <typeparam name="T"> The interface or class to implement. </typeparam>
    /// <returns> An enumeration of all services that can be assigned to objects of type <typeparamref name="T"/>. </returns>
    public IEnumerable<T> GetServicesImplementing<T>()
    {
        if (_provider is null)
            yield break;

        var type = typeof(T);
        foreach (var typeDescriptor in _collection)
        {
            if (typeDescriptor.Lifetime is ServiceLifetime.Singleton or ServiceLifetime.Scoped
             && typeDescriptor.ServiceType.IsAssignableTo(type))
                yield return (T)Provider!.GetRequiredService(typeDescriptor.ServiceType);
        }
    }

    /// <summary> Get a service of specific type. </summary>
    /// <typeparam name="T"> The type of service to get. </typeparam>
    /// <returns> The service, if available. If not, it will throw. </returns>
    public T GetService<T>() where T : class
        => Provider!.GetRequiredService<T>();

    /// <summary> Get a service of specific type. </summary>
    /// <param name="type"> The type of service to get. </param>
    /// <returns> The service, if available. If not, it will throw. </returns>
    public object GetService(Type type)
        => Provider!.GetRequiredService(type);


    /// <summary> Create the provider and ensure that all services implementing <see cref="IRequiredService"/> that have been registered are created. </summary>
    public void EnsureRequiredServices(CancellationToken cancel)
    {
        BuildProvider();
        foreach (var service in _collection)
        {
            cancel.ThrowIfCancellationRequested();
            if (!service.ServiceType.IsAssignableTo(RequiredType))
                continue;

            try
            {
                Provider!.GetRequiredService(service.ServiceType);
            }
            catch (Exception e)
            {
                _logger.Fatal($"Could not instantiate required service {service.ServiceType}:\n{e}");
                throw;
            }
        }
    }

    /// <summary> Create the provider. </summary>
    public void BuildProvider()
    {
        _provider ??= _collection.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes  = false,
        });
    }

    /// <summary> Add a specific type as a singleton to the collection. </summary>
    /// <typeparam name="T"> The type to add. </typeparam>
    /// <returns> This object to chain calls. </returns>
    /// <remarks> Singletons are objects that are only instantiated once. This needs to be called before <see cref="EnsureRequiredServices"/>. </remarks>
    public ServiceManager AddSingleton<T>()
        => AddService(typeof(T), false);

    /// <summary> Add a specific type as a scoped service to the collection. </summary>
    /// <typeparam name="T"> The type to add. </typeparam>
    /// <returns> This object to chain calls. </returns>
    /// <remarks> Scoped services are objects that are only instantiated once per scope, and disposed when the scope is disposed. This needs to be called before <see cref="EnsureRequiredServices"/>. </remarks>
    public ServiceManager AddScoped<T>()
        => AddService(typeof(T), true);

    /// <summary> Add an open generic type singleton to the collection. </summary>
    /// <param name="queryType"> The type of the objects queried from the service provider. </param>
    /// <param name="implementationType"> The type implementing the query type. If null, <see cref="queryType"/> will be used. </param>
    /// <remarks> Use for example with <c>typeof(Generic&lt;&gt;)</c>. </remarks>
    public ServiceManager AddGenericSingleton(Type queryType, Type? implementationType = null)
    {
        _collection.AddSingleton(queryType, implementationType ?? queryType);
        return this;
    }

    /// <summary> Add a specific type as a singleton to the collection but so that it is constructed via factory method. </summary>
    /// <param name="factory"> The function that gets invoked to create this type. </param>
    /// <typeparam name="T"> The type to add. </typeparam>
    /// <returns> This object to chain calls. </returns>
    /// <remarks> Singletons are objects that are only instantiated once. This needs to be called before <see cref="EnsureRequiredServices"/>. </remarks>
    public ServiceManager AddSingleton<T>(Func<IServiceProvider, T> factory) where T : class
    {
        _collection.AddSingleton(Func);
        return this;

        T Func(IServiceProvider p)
        {
            _logger.Verbose($"Constructing Service {typeof(T).Name} with custom factory function.");
            using var timer = Timers.Measure(typeof(T).Name);
            return factory(p);
        }
    }

    /// <summary> Add a specific type as a scoped service to the collection but so that it is constructed via factory method. </summary>
    /// <param name="factory"> The function that gets invoked to create this type. </param>
    /// <typeparam name="T"> The type to add. </typeparam>
    /// <returns> This object to chain calls. </returns>
    public ServiceManager AddScoped<T>(Func<IServiceProvider, T> factory) where T : class
    {
        _collection.AddScoped(Func);
        return this;

        T Func(IServiceProvider p)
        {
            _logger.Verbose($"Constructing scoped Service {typeof(T).Name} with custom factory function.");
            using var timer = Timers.Measure(typeof(T).Name);
            return factory(p);
        }
    }

    /// <summary> Add all services from an assembly implementing <see cref="IService"/> and that are neither interfaces, nor abstract, nor open generics, to the collection. </summary>
    /// <param name="assembly"> The assembly to fetch the services from. </param>
    public void AddIServices(Assembly assembly)
    {
        foreach (var type in assembly.ExportedTypes.Where(ValidType))
        {
            if (ConstructedType.IsAssignableFrom(type))
                continue;

            if (_collection.All(t => t.ServiceType != type))
                AddService(type, ScopedType.IsAssignableFrom(type));
        }

        return;

        static bool ValidType(Type type)
        {
            if (type.ContainsGenericParameters || type == CreatableType)
                return false;

            if (!ServiceType.IsAssignableFrom(type))
                return false;

            if (CreatableType.IsAssignableFrom(type))
                return true;

            return !(type.IsInterface || type.IsAbstract);
        }
    }

    /// <summary> Add Dalamud-provided services, including the plugin interface and UI builder, to the collection as singletons. </summary>
    /// <param name="pi"> The plugin interface to fetch the services from. </param>
    /// <returns> This object to chain calls. </returns>
    public ServiceManager AddDalamudServices(IDalamudPluginInterface pi)
        => AddExistingService(pi)
            .AddExistingService(pi.UiBuilder)
            .AddDalamudServices();

    /// <summary> Add an existing object as a singleton service for a specific type. </summary>
    /// <typeparam name="T"> The type of the object. </typeparam>
    /// <param name="service"> The existing service. </param>
    /// <param name="takeOwnership"> If the object is an <see cref="IDisposable"/> and this is true, the service container will dispose it at the end of its lifetime. </param>
    /// <returns> This object to chain calls. </returns>
    public ServiceManager AddExistingService<T>(T service, bool takeOwnership = false) where T : class
    {
        _collection.AddSingleton(service);
        if (takeOwnership && service is IDisposable or IAsyncDisposable)
            _ownedObjects.Add(service);

        return this;
    }

    /// <summary> Dispose all services created via this service provider or taken ownership of. </summary>
    public void Dispose()
    {
        _logger.Debug("Disposing all services.");
        _scope?.Dispose();
        _provider?.Dispose();
        foreach (var disposable in _ownedObjects)
        {
            switch (disposable)
            {
                case IDisposable d:       d.Dispose(); break;
                case IAsyncDisposable ad: ad.DisposeAsync().AsTask().GetAwaiter().GetResult(); break;
            }
        }

        _ownedObjects.Clear();
        _provider = null;
        _scope    = null;
        _logger.Debug("Disposed all services.");
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        _logger.Debug("Disposing all services.");
        if (_scope is { } scope)
            await scope.DisposeAsync().ConfigureAwait(false);

        if (_provider is not null)
            await _provider.DisposeAsync().ConfigureAwait(false);

        await Task.WhenAll(_ownedObjects.OfType<IAsyncDisposable>().Select(o => o.DisposeAsync().AsTask())).ConfigureAwait(false);
        foreach (var disposable in _ownedObjects.Where(o => o is not IAsyncDisposable))
            (disposable as IDisposable)?.Dispose();
        _ownedObjects.Clear();
        _provider = null;
        _scope    = null;
        _logger.Debug("Disposed all services.");
        GC.SuppressFinalize(this);
    }

    /// <summary> Wrapper for adding singletons with some custom logging and timing. </summary>
    private ServiceManager AddService(Type type, bool @scoped)
    {
        CheckService(type, @scoped);
        if (@scoped)
            _collection.AddScoped(type, Func);
        else
            _collection.AddSingleton(type, Func);
        return this;

        object Func(IServiceProvider p)
        {
            var factory        = GetConstructorMethod(type);
            var parameterTypes = factory.GetParameters();
            var arguments      = parameterTypes.Select(t => p.GetRequiredService(t.ParameterType)).ToArray();
            _logger.Verbose(
                $"Constructing Service {type.Name} with {string.Join(", ", parameterTypes.Select(name => $"{name.ParameterType}"))}.");
            using var timer = Timers.Measure(type.Name);
            try
            {
                return factory switch
                {
                    ConstructorInfo constructor => constructor.Invoke(arguments),
                    _ => factory.Invoke(null, arguments) ?? throw new InvalidOperationException($"{type.Name}.Create returned null."),
                };
            }
            catch (Exception e)
            {
                _logger.Fatal($"Could not instantiate service {type}:\n{e}");
                throw;
            }
        }
    }


    /// <summary> Add Dalamud-provided services to the collection as singletons. The <see cref="IDalamudPluginInterface"/> must be added separately. </summary>
    /// <returns> This object to chain calls. </returns>
    private ServiceManager AddDalamudServices()
    {
        var iType = typeof(IDalamudService);
        foreach (var type in iType.Assembly.ExportedTypes.Where(t => iType.IsAssignableFrom(t)))
        {
            if (_collection.All(t => t.ServiceType != type))
                AddDalamudService(type);
        }

        return this;
    }

    /// <summary> Wrapper for adding singletons from Dalamud with some custom logging and timing. </summary>
    private void AddDalamudService(Type type)
    {
        _collection.AddSingleton(type, Func);
        return;

        object Func(IServiceProvider p)
        {
            var pi = p.GetRequiredService<IDalamudPluginInterface>();
            _logger.Verbose($"Constructing Service {type.Name} using Dalamud service provider.");
            object service;
            using (Timers.Measure(type.Name))
            {
                service = pi.GetRequiredService(type);
            }

            if (service is IDisposable disposableInterface)
                _ownedObjects.Add(disposableInterface);
            return service;
        }
    }

    [Conditional("DEBUG")]
    private void CheckService(Type type, bool @scoped)
    {
        if (!type.IsAssignableTo(ServiceType))
            return;

        var constructed = type.IsAssignableTo(ConstructedType);
        if (constructed)
            throw new Exception($"{type.Name} implements {ConstructedType.Name} but is being registered in the service manager.");

        var shouldBeScoped = type.IsAssignableTo(ScopedType);
        if (shouldBeScoped != scoped)
            throw new Exception($"{type.Name} implements {ScopedType.Name} but is being registered as a singleton.");

        var count = (scoped ? 1 : 0)
          + (type.IsAssignableTo(SingletonType) ? 1 : 0)
          + (constructed ? 1 : 0);
        _ = count switch
        {
            1 => true,
            0 => throw new Exception(
                $"{type.Name} implements {ServiceType.Name} but neither of {ScopedType.Name}, {SingletonType.Name}, or {ConstructedType.Name}."),
            _ => throw new Exception(
                $"{type.Name} implements multiple of {ScopedType.Name}, {SingletonType.Name}, {ConstructedType.Name}."),
        };
    }


    /// <summary> Get the factory method for the type based on its tagged type. </summary>
    private static MethodBase GetConstructorMethod(Type type)
    {
        if (!CreatableType.IsAssignableFrom(type))
            return (MethodBase?)type.GetConstructors().MaxBy(c => c.GetParameters().Length)
             ?? throw new InvalidOperationException($"No public constructor available for {type.Name}.");

        var factories = type.GetMethods(BindingFlags.Public | BindingFlags.Static)
            .Where(m => m is { Name: "Create", ContainsGenericParameters: false } && m.ReturnType == type)
            .ToList();
        if (factories.Count is not 1)
            throw new InvalidOperationException($"{type.Name} must declare exactly one public static Create method returning {type.Name}.");

        return factories[0];
    }
}
