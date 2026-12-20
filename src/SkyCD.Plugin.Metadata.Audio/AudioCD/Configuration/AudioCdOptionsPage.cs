using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Metadata.Audio.AudioCD.Models;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.SDK.Collections;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Metadata.Audio.AudioCD.Configuration;

internal sealed class AudioCdOptionsPage(IPluginSettingsCollection<AudioCdSettingsRecord, string> storage,
    IUserInterfaceService? userInterface) : IPluginConfigurationPage
{
    public string Title => "Audio CD";
    public string Group => "Metadata";

    public Task OpenAsync(CancellationToken cancellationToken = default) =>
        userInterface?.AvailableConfigurationPages.TryGetValue("plugin:SkyCD.Plugin.Metadata.Audio/skycd.audio-cd.settings", out var page) == true
            ? page.OpenAsync(cancellationToken) : Task.CompletedTask;

    public Task<IPluginConfigurationPageInstance> CreatePageAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IPluginConfigurationPageInstance>(new Instance(storage));
    }

    private sealed class Instance : IPluginConfigurationPageInstance
    {
        private readonly IPluginSettingsCollection<AudioCdSettingsRecord, string> storage;
        private readonly AudioCdConfigurationEditor editor;
        private AudioCdSettingsRecord saved;
        private AudioCdConfigurationPage? view;

        internal Instance(IPluginSettingsCollection<AudioCdSettingsRecord, string> storage)
        {
            this.storage = storage;
            editor = new AudioCdConfigurationEditor(storage.Get().ToDictionary());
            saved = AudioCdSettingsRecord.From(editor.BuildSettings());
        }

        public object Content => view ??= new AudioCdConfigurationPage(editor);
        public bool IsChanged => saved != ReadSettings();
        public Task<bool> ValidateAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(true);
        }

        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var current = ReadSettings();
            if (saved != current)
            {
                storage.Save(current);
                saved = current;
            }
            return Task.CompletedTask;
        }

        private AudioCdSettingsRecord ReadSettings()
        {
            view?.UpdateDraft();
            return AudioCdSettingsRecord.From(editor.BuildSettings());
        }
    }
}
