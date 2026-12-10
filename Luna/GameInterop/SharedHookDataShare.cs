using Dalamud.Plugin.Ipc;

namespace Luna;

public abstract class SharedHookDataShare(LunaLogger log, SharedLifetimeHacks lifetime, Version version, HookResolveData hookData)
    : IIdDataShareAdapter
{
    /// <inheritdoc/>
    public Version Version { get; } = version;

    /// <inheritdoc/>
    public event Action? Disposed;

    public readonly    HookResolveData      HookData = hookData;
    protected readonly LunaLogger           Log      = log;
    protected readonly SharedLifetimeHacks Lifetime = lifetime;

    public bool IsDisposed { get; private set; }

    public void Dispose()
    {
        if (IsDisposed)
            return;

        Dispose(true);
        IsDisposed = true;
        if (Disposed is null)
            return;

        foreach (var subscriber in Delegate.EnumerateInvocationList(Disposed))
        {
            try
            {
                subscriber.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error($"Error invoking Disposed event of shared hook:\n{ex}");
            }
        }
    }

    protected virtual void Dispose(bool _)
    { }
}
