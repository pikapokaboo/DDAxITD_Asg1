#if UNITY_EDITOR
using UnityEditor;

[InitializeOnLoad]
public static class PlantHarvestStatsPlayModeReset
{
    static PlantHarvestStatsPlayModeReset()
    {
        EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
    }

    private static void OnPlayModeStateChanged(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingPlayMode)
            PlantHarvestStats.Reset();
    }
}
#endif
