using SkyCD.SDK.Attributes;
using SkyCD.SDK.Scanning.Metadata.Gathering;
using Xunit;

namespace SkyCD.Plugin.Metadata.Audio.Tests;

public sealed class PluginAssemblyTests
{
    [Fact]
    public void AssemblyExposesPluginCapabilities()
    {
        var capability = typeof(AudioMetadataPlugin);
        Assert.True(typeof(IMetadataGathererCapability).IsAssignableFrom(capability));
        Assert.Contains(capability.Assembly.GetCustomAttributesData(),
            attribute => attribute.AttributeType == typeof(PluginIdAttribute));
    }
}
