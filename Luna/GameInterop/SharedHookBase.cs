using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace Luna;

public abstract class SharedHookBase(IDalamudPluginInterface pluginInterface, string tag) : IDisposable
{
    public readonly    string                                   Tag       = tag;
    protected readonly ConcurrentDictionary<Delegate, Delegate> BeforeMap = [];
    protected readonly ConcurrentDictionary<Delegate, Delegate> AfterMap  = [];

    protected readonly IDalamudPluginInterface PluginInterface = pluginInterface;
    protected          IIdDataShareAdapter?    Hook;
    private            bool                    _isDisposed;
    public bool IsDisposed
        => _isDisposed;

    public abstract void UnsubscribeBefore(Delegate subscriber);
    public abstract void UnsubscribeAfter(Delegate subscriber);
    protected abstract bool CheckCompatibility();

    public void Dispose()
    {
        if (Interlocked.CompareExchange(ref _isDisposed, true, false))
            return;

        foreach (var (@delegate, _) in BeforeMap)
            UnsubscribeBefore(@delegate);

        foreach (var (@delegate, _) in AfterMap)
            UnsubscribeAfter(@delegate);

        // Maps are cleared implicitly through unsubscription.
        PluginInterface.RelinquishData(Tag);
        Hook = null;
    }
}
