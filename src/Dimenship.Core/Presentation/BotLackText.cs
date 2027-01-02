using Dimenship.Core.Content;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Why a bot cannot do its work, as every screen and a trip's report say it. Written once, so that the picker that offers a
/// bot and the report that explains its trip cannot give two reasons for one fault.
/// </summary>
public static class BotLackText
{
    /// <summary>
    /// The words for <paramref name="lack"/>, which <paramref name="reading"/> answered. A bot that cannot fly has no
    /// thruster or one too weak, and what the player would change is not the same; a broken part is named by what it was. A bot that lacks nothing has no words, and
    /// a caller that asks for them is refused rather than shown an empty reason.
    /// </summary>
    public static string Of(BotLack lack, BotReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return lack switch
        {
            BotLack.NoTool => "NO TOOL",
            BotLack.ShortOfPower => "SHORT OF POWER",
            BotLack.CannotFly => reading.HasThruster ? "TOO HEAVY FOR ITS THRUSTER" : "NO THRUSTER",
            BotLack.NoHold => "NO ROOM FOR CARGO",
            BotLack.BrokenTool => reading.Weapon is null ? "BROKEN TOOL" : "BROKEN WEAPON",
            BotLack.BrokenPowerCore => "BROKEN POWER CORE",
            BotLack.BrokenThruster => "BROKEN THRUSTER",
            BotLack.NoCamouflage => "NO CAMOUFLAGE",
            BotLack.BrokenCamouflage => "BROKEN CAMOUFLAGE",
            BotLack.NoHoverEngine => "NO HOVER ENGINE",
            _ => throw new ArgumentOutOfRangeException(nameof(lack), lack, "A lack with no words."),
        };
    }

    /// <summary>
    /// <c>SE-K8 is short of power.</c> The same as a sentence about the bot called <paramref name="name"/>, which a launch is refused with. It
    /// has words for what no site turns a bot away for today, so that one that asks for more does not refuse with the wrong reason. A lack without words
    /// throws what is no refusal: a launch would otherwise tell the player of our fault as if it were the bot's.
    /// </summary>
    public static string Refusal(string name, BotLack lack, BotReading reading)
    {
        ArgumentNullException.ThrowIfNull(reading);
        return lack switch
        {
            BotLack.NoTool => $"{name} has no tool.",
            BotLack.ShortOfPower => $"{name} is short of power.",
            BotLack.CannotFly => reading.HasThruster ? $"{name} is too heavy for its thruster." : $"{name} has no thruster.",
            BotLack.NoHold => $"{name} has no room for cargo.",
            BotLack.BrokenTool => $"{name} has a broken {(reading.Weapon is null ? "tool" : "weapon")}.",
            BotLack.BrokenPowerCore => $"{name} has a broken power core.",
            BotLack.BrokenThruster => $"{name} has a broken thruster.",
            BotLack.NoCamouflage => $"{name} has no camouflage.",
            BotLack.BrokenCamouflage => $"{name} has broken camouflage.",
            BotLack.NoHoverEngine => $"{name} has no hover engine.",
            _ => throw new InvalidOperationException($"{name} was refused, and lacks nothing with words ({lack})."),
        };
    }
}
