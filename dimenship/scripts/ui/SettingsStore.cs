using Dimenship.Shell;

namespace Dimenship.Ui;

/// <summary>Reads and writes the settings file. All degraded-input decisions belong to SettingsSerializer.</summary>
public static class SettingsStore
{
    private const string Path = "user://settings.json";

    public static SettingsState Load(SettingsState defaults)
    {
        var text = UserFile.Read(Path);
        var result = SettingsSerializer.Load(text, defaults);
        UserFile.Settle(Path, "settings", unusable: text is not null && result.UsedDefault, result.Warnings);
        return result.State;
    }

    public static void Save(SettingsState state) => UserFile.Write(Path, SettingsSerializer.ToJson(state));
}
