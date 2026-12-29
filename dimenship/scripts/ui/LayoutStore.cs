using System.Collections.Generic;
using Dimenship.Shell;

namespace Dimenship.Ui;

/// <summary>Reads and writes the layout file. All degraded-input decisions belong to LayoutSerializer.</summary>
public static class LayoutStore
{
    private const string Path = "user://layout.json";

    public static LayoutState Load(IReadOnlyDictionary<PanelId, PanelDescriptor> known, LayoutState defaults)
    {
        var text = UserFile.Read(Path);
        var result = LayoutSerializer.Load(text, known, defaults);
        UserFile.Settle(Path, "layout", unusable: text is not null && result.UsedDefault, result.Warnings);
        return result.State;
    }

    public static void Save(LayoutState state) => UserFile.Write(Path, LayoutSerializer.ToJson(state));
}
