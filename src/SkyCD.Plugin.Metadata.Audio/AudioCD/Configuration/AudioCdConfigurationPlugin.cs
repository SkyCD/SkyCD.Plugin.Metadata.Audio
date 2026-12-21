using System.Collections.Generic;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;
using SkyCD.SDK.UI.Configuration;
using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.UI;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Configuration;

public sealed class AudioCdConfigurationPlugin : IPluginConfigurationCapability
{
    public AudioCdConfigurationPlugin(IPluginDatabaseService database, IUserInterfaceService? userInterface = null)
    {
        ConfigurationPages = new Dictionary<string, IPluginConfigurationPage>
        {
            ["skycd.audio-cd.settings"] = new AudioCdOptionsPage(database.GetSettingsCollection<AudioCdSettingsRecord, string>(), userInterface)
        };
    }

    public IReadOnlyDictionary<string, IPluginConfigurationPage> ConfigurationPages { get; }
}
