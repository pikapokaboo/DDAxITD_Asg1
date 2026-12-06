#if UNITY_EDITOR
using UnityEditor;

/// <summary>
/// Clears temporary harvest totals when the player exits Play Mode.
/// </summary>
[InitializeOnLoad]
public static class PlantHarvestStatsPlayModeReset
{
    static PlantHarvestStatsPlayModeReset()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        // Harvest totals are for the current play session only.
        if (state == PlayModeStateChange.ExitingPlayMode)
            PlantHarvestStats.Reset();
    }
}
#endif
