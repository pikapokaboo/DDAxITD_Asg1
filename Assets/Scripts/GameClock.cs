using System;
using UnityEngine;

/// <summary>
/// The game's "now". Plants grow by real time, so if the game trusted the phone's clock, a player
/// could move the clock forward a week and finish every plant instantly.
/// Once the player is signed in, Firebase reports how far the phone's clock is from its servers'
/// clock. Adding that difference gives the true time even if the phone's clock was changed.
/// Without a connection it falls back to the phone's clock.
/// </summary>
public static class GameClock
{
    // How far the phone's clock is behind the server's clock. Zero until Firebase reports it.
    private static TimeSpan serverOffset = TimeSpan.Zero;

    /// <summary>True once Firebase has reported the server time, so the clock can be trusted.</summary>
    public static bool IsUsingServerTime { get; private set; }

    /// <summary>The current time in UTC, corrected to the server's clock when known.</summary>
    public static DateTime UtcNow => DateTime.UtcNow + serverOffset;

    /// <summary>The current time as milliseconds since 1 January 1970, the format the website reads easily.</summary>
    public static long UnixTimeMilliseconds => new DateTimeOffset(UtcNow).ToUnixTimeMilliseconds();

    /// <summary>
    /// Today's date in the time zone where daily rewards reset (set in PlayerDataSettings).
    /// </summary>
    public static DateTime TodayInRewardTimeZone =>
        UtcNow.AddHours(PlayerDataSettings.Current.DailyResetUtcOffsetHours).Date;

    /// <summary>Called by the Player Profile with Firebase's ".info/serverTimeOffset" value.</summary>
    public static void SetServerOffset(double offsetMilliseconds)
    {
        serverOffset = TimeSpan.FromMilliseconds(offsetMilliseconds);
        IsUsingServerTime = true;

        // A large difference usually means the phone's clock was changed by hand.
        if (Math.Abs(offsetMilliseconds) > 60000)
            Debug.Log($"The phone's clock is {offsetMilliseconds / 1000:0} seconds away from the server. Using the server's time.");
    }

    // Start from the phone's clock again each time Play is pressed, even with domain reload off.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetAtPlayStart()
    {
        serverOffset = TimeSpan.Zero;
        IsUsingServerTime = false;
    }
}
