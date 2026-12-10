using System.Reflection;
using Dalamud.Hooking;
using Dalamud.Plugin.Services;

namespace Luna;

/// <summary>
///   For shared services, We have to make sure that Dalamud does not clean up plugin-scoped framework subscriptions or hooks on disposal of the creating plugin.
///   So we provide the option to directly subscribe to Dalamud's global framework service instead of the plugin-scoped <see cref="IFramework"/>,
///   and to remove hook created via the plugin-scoped <see cref="IGameInteropProvider"/> from being tracked for the plugin. 
/// </summary>
/// <remarks> This uses reflection on Dalamud internals but fails fast if anything can not be found where it should be. </remarks>
public sealed class SharedLifetimeHacks : ISingletonService
{
    private readonly IGameInteropProvider _interop;
    private readonly object               _framework;
    private readonly object               _trackedHooks;
    private readonly EventInfo            _updateEvent;
    private readonly MethodInfo           _removeTrackedHook;

    public SharedLifetimeHacks(IFramework framework, IGameInteropProvider interop)
    {
        _interop = interop;
        var globalFrameworkAccessor = framework.GetType().GetField("frameworkService", BindingFlags.NonPublic | BindingFlags.Instance);
        _framework = globalFrameworkAccessor?.GetValue(framework)
         ?? throw new Exception("Could not obtain global framework service from Dalamud.");
        _updateEvent = _framework.GetType().GetEvent("Update", BindingFlags.Public | BindingFlags.Instance)
         ?? throw new Exception("Could not obtain global framework update event.");

        var trackedHooksAccessor = interop.GetType().GetField("trackedHooks", BindingFlags.NonPublic | BindingFlags.Instance);
        _trackedHooks = trackedHooksAccessor?.GetValue(interop)
         ?? throw new Exception("Could not obtain plugin-scoped hook tracker from Dalamud.");
        _removeTrackedHook = _trackedHooks.GetType().GetMethod("Remove", BindingFlags.Public | BindingFlags.Instance)
         ?? throw new Exception("Could not obtain removal method for hook tracking.");
    }

    /// <summary> Subscribe to Dalamud's global framework event instead of a plugin-scoped one. </summary>
    /// <remarks> This means that the caller is responsible for disposal and there is no safety net. </remarks>
    public event IFramework.OnUpdateDelegate OnUpdate
    {
        add => _updateEvent.AddEventHandler(_framework, value);
        remove => _updateEvent.RemoveEventHandler(_framework, value);
    }

    /// <summary> Create a hook that will not be tracked as belonging to the plugin that creates it. </summary>
    /// <typeparam name="T"> The delegate type. </typeparam>
    /// <param name="address"> The address to place the hook on. </param>
    /// <param name="detour"> The detour to invoke. </param>
    /// <param name="enabled"> Whether the hook should start out enabled. </param>
    /// <returns> The created hook. </returns>
    /// <remarks> This means that the caller is responsible for disposal and there is no safety net. </remarks>
    public Hook<T> CreatePersistentHook<T>(nint address, T detour, bool enabled = true) where T : Delegate
        => MakePersistent(_interop.HookFromAddress(address, detour), enabled);

    /// <summary> Create a hook that will not be tracked as belonging to the plugin that creates it. </summary>
    /// <typeparam name="T"> The delegate type. </typeparam>
    /// <param name="signature"> The signature to scan for. </param>
    /// <param name="detour"> The detour to invoke. </param>
    /// <param name="enabled"> Whether the hook should start out enabled. </param>
    /// <returns> The created hook. </returns>
    /// <remarks> This means that the caller is responsible for disposal and there is no safety net. </remarks>
    public Hook<T> CreatePersistentHook<T>(string signature, T detour, bool enabled = true) where T : Delegate
        => MakePersistent(_interop.HookFromSignature(signature, detour), enabled);

    private Hook<T> MakePersistent<T>(Hook<T> hook, bool enabled) where T : Delegate
    {
        try
        {
            _removeTrackedHook.Invoke(_trackedHooks, [hook]);
            if (enabled)
                hook.Enable();
        }
        catch
        {
            hook.Dispose();
            throw;
        }

        return hook;
    }
}
