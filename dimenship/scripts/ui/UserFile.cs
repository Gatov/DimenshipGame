using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// How a file of the player's under <c>user://</c> is read, put aside and written, whatever it holds. The layout and the
/// settings are the only two there are, and a second set of I/O conventions for the second one would be a second set of
/// bugs. What a file's text means is its serializer's to say.
/// </summary>
public static class UserFile
{
    /// <summary>
    /// The file's text, or null when there is none, and when there is one that will not open, which is warned of. The read
    /// handle is closed before this returns: Godot's FileAccess opens without FILE_SHARE_DELETE, so on Windows
    /// <see cref="Settle"/>'s rename against a still-open handle fails with a sharing violation.
    /// </summary>
    public static string? Read(string path)
    {
        if (!FileAccess.FileExists(path))
        {
            return null;
        }

        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file is null)
        {
            GD.PushWarning($"Could not open {path}: {FileAccess.GetOpenError()}");
            return null;
        }

        return file.GetAsText();
    }

    /// <summary>
    /// What follows a read: a file nothing could be made of is renamed to <c>.bad</c>, and what its serializer had to say is
    /// warned of under <paramref name="name"/>. Kept and not deleted, because these are files a player edits by hand, and an
    /// unreadable one is a bug report: deleting it destroys the only evidence of what went wrong.
    /// </summary>
    public static void Settle(string path, string name, bool unusable, IReadOnlyList<string> warnings)
    {
        if (unusable)
        {
            var quarantine = path + ".bad";
            var renameError = DirAccess.RenameAbsolute(
                ProjectSettings.GlobalizePath(path),
                ProjectSettings.GlobalizePath(quarantine));
            if (renameError != Error.Ok)
            {
                GD.PushWarning($"Could not quarantine {path} to {quarantine}: {renameError}");
            }
        }

        foreach (var warning in warnings)
        {
            GD.PushWarning($"{name}: {warning}");
        }
    }

    public static void Write(string path, string text)
    {
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Write);
        if (file is null)
        {
            GD.PushWarning($"Could not write {path}: {FileAccess.GetOpenError()}");
            return;
        }

        file.StoreString(text);
    }
}
