using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Configuration;
using SkyCD.TestSupport;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;
using Xunit;

namespace SkyCD.Plugin.Metadata.Audio.Ui.Tests;

public sealed class ConfigurationViewTests
{
    [AvaloniaFact]
    public async Task AcceptReturnsTheEditedSetting()
    {
        var database = new InMemoryPluginSettingsStorage();
        var storage = database.GetSettingsCollection<AudioCdSettingsRecord, string>();
        var capability = new AudioCdConfigurationPlugin(database);
        using var page = await Assert.Single(capability.ConfigurationPages).Value.CreatePageAsync(TestContext.Current.CancellationToken);

        var view = Assert.IsAssignableFrom<UserControl>(page.Content);
        view.FindControl<CheckBox>("OfflineCheckBox")!.IsChecked = true;
        Assert.True(page.IsChanged);
        Assert.True(await page.ValidateAsync(TestContext.Current.CancellationToken));
        await page.CommitAsync(TestContext.Current.CancellationToken);
        Assert.False(page.IsChanged);

        Assert.True(storage.Get().Offline);
    }
}
