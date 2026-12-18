using System;
using UnityEngine;

/// <summary>
/// The player's movement preferences, kept in PlayerPrefs (they belong to the player, not to a save slot):
/// teleport style (blink or dash) and whether the left stick also walks smoothly. Changed from the game menu.
/// </summary>
public static class LocomotionSettings
{
    const string ModeKey = "Casino_TeleportMode";
    const string SmoothKey = "Casino_SmoothMove";

    public static event Action Changed;

    public static CasinoTeleportationProvider.Mode TeleportMode
    {
        get => (CasinoTeleportationProvider.Mode)PlayerPrefs.GetInt(ModeKey, 0);
        set { PlayerPrefs.SetInt(ModeKey, (int)value); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    /// <summary>Off by default: the game is played with teleport, both sticks aim it (forward) and snap-turn (sideways).</summary>
    public static bool SmoothMove
    {
        get => PlayerPrefs.GetInt(SmoothKey, 0) == 1;
        set { PlayerPrefs.SetInt(SmoothKey, value ? 1 : 0); PlayerPrefs.Save(); Changed?.Invoke(); }
    }

    public static string ModeName(CasinoTeleportationProvider.Mode m) => m == CasinoTeleportationProvider.Mode.Dash ? "DASH" : "BLINK";
}
