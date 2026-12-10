using Dalamud.Hooking;

namespace Luna;

public readonly struct HookResolveData
{
    public readonly string Name      = string.Empty;
    public readonly string Signature = string.Empty;
    public readonly nint   Address   = nint.Zero;

    public HookResolveData(string name, string signature)
    {
        Name      = name;
        Signature = signature;
    }

    public HookResolveData(string name, nint address)
    {
        Name    = name;
        Address = address;
    }

    public Hook<T> CreateHook<T>(SharedLifetimeHacks lifetime, T detour) where T : Delegate
    {
        if (!string.IsNullOrEmpty(Signature))
            return lifetime.CreatePersistentHook(Signature, detour, enabled: false);

        ArgumentOutOfRangeException.ThrowIfEqual(Address, nint.Zero);
        return lifetime.CreatePersistentHook(Address, detour, enabled: false);
    }
}
