using System.Reflection;
using SkyCD.Testing;
using Xunit;

namespace SkyCD.Plugin.Metadata.Audio.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var metadata = PluginAssemblyMetadata.Inspect(Assembly.Load("SkyCD.Plugin.Metadata.Audio"));

        Assert.NotEmpty(metadata.CapabilityTypes);
    }
}
