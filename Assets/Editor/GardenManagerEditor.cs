#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Adds buttons to the Garden Manager's Inspector: one to clear all saved plants, and
/// Play Mode test buttons that skip time and show which notifications would be sent.
/// </summary>
[CustomEditor(typeof(GardenManager))]
public class GardenManagerEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        GardenManager garden = (GardenManager)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Saved plants", EditorStyles.boldLabel);
        DrawClearButton(garden);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Testing (Play Mode only)", EditorStyles.boldLabel);
        DrawTestButtons(garden);
    }

    private static void DrawClearButton(GardenManager garden)
    {
        if (!GUILayout.Button("Clear All Saved Plants"))
            return;

        // Ask first, because the plants cannot be brought back.
        bool confirmed = EditorUtility.DisplayDialog(
            "Clear all saved plants?",
            "This deletes every saved plant on this computer" +
            (Application.isPlaying ? " and removes the plants in the scene." : ".") +
            " This cannot be undone.",
            "Clear", "Cancel");

        if (confirmed)
            garden.ClearAllSavedPlants();
    }

    private static void DrawTestButtons(GardenManager garden)
    {
        // These buttons change the running game, so they only work in Play Mode.
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Skip 10 min"))
                garden.PretendTimePassed(10f);
            if (GUILayout.Button("Skip 30 min"))
                garden.PretendTimePassed(30f);
            if (GUILayout.Button("Skip 2 hours"))
                garden.PretendTimePassed(120f);
            EditorGUILayout.EndHorizontal();

            if (GUILayout.Button("Log Notifications That Would Be Sent"))
                garden.LogNotificationsThatWouldBeSent();
        }
    }
}
#endif
