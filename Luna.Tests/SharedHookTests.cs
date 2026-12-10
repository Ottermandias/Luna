using Dalamud.Plugin;
using Luna.Generators;

namespace Luna.Tests;

[SharedHook("LifetimeTestHook")]
public delegate int LifetimeTestDelegate(nint actor, int value);

[SharedHook("VoidLifetimeTestHook")]
public delegate void VoidLifetimeTestDelegate(nint actor);

public class SharedHookTests
{
    [Theory]
    [InlineData(typeof(LifetimeTestHook))]
    [InlineData(typeof(VoidLifetimeTestHook))]
    public void GeneratedWrapperAcceptsSharedLifetimeService(Type wrapper)
    {
        // Compile both return paths and verify the public construction contract without installing a native hook.
        Assert.NotNull(wrapper.GetConstructor(
        [
            typeof(LunaLogger),
            typeof(SharedLifetimeHacks),
            typeof(IDalamudPluginInterface),
            typeof(Version),
            typeof(string),
            typeof(HookResolveData),
        ]));
    }
}
