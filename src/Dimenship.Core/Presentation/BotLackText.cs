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
            _ => throw new ArgumentOutOfRangeException(nameof(lack), lack, "A lack with no words."),
        };
    }
}
