#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Draws a temporary timer sample above the Base Pot in the Scene view only.
/// </summary>
[CustomEditor(typeof(BasePotSeedPlanter))]
public class BasePotTimerPreviewEditor : Editor
{
    private const string LocationName = "Timer Location";

    private GameObject previewObject;
    private TextMesh previewText;
    private Transform previewParent;

    private void OnEnable()
    {
        EditorApplication.update += UpdatePreview;
    }

    private void OnDisable()
    {
        EditorApplication.update -= UpdatePreview;
        DestroyPreview();
    }

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        EditorGUILayout.HelpBox(
            "Scene-view sample only. It is attached to Timer Location and hidden during Play mode.",
            MessageType.Info);
    }

    private void OnSceneGUI()
    {
        UpdatePreview();
    }

    private void UpdatePreview()
    {
        // Never show or save this sample while the game is running.
        if (EditorApplication.isPlaying || target == null)
        {
            SetPreviewVisible(false);
            return;
        }

        Transform location = FindTimerLocation(((BasePotSeedPlanter)target).transform);
        if (location == null)
        {
            SetPreviewVisible(false);
            return;
        }

        if (previewObject == null || previewText == null || previewParent != location)
            CreatePreview(location);

        previewObject.transform.localPosition = Vector3.zero;
        previewObject.transform.localRotation = Quaternion.identity;
        PlantGrowthTimerVisual.KeepWorldScaleIndependentOfParent(previewObject.transform);
        previewText.text = "Next stage\n00:59:58";
        if (previewText.font == null)
            previewText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        previewText.characterSize = PlantGrowthTimerVisual.CharacterSize;
        previewText.alignment = TextAlignment.Center;
        previewText.anchor = TextAnchor.MiddleCenter;

        Camera sceneCamera = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.camera
            : null;
        PlantGrowthTimerVisual.FaceCamera(previewObject.transform, sceneCamera);

        SetPreviewVisible(true);
    }

    private static Transform FindTimerLocation(Transform pot)
    {
        foreach (Transform child in pot.GetComponentsInChildren<Transform>(true))
        {
            if (child != pot && child.name == LocationName)
                return child;
        }

        return null;
    }

    private void CreatePreview(Transform location)
    {
        DestroyPreview();
        previewParent = location;
        previewObject = new GameObject("Timer Preview")
        {
            // Unity removes this editor-only object instead of saving it in the scene or prefab.
            hideFlags = HideFlags.HideAndDontSave
        };
        previewObject.transform.SetParent(location, false);

        previewText = previewObject.AddComponent<TextMesh>();
        PlantGrowthTimerVisual.Configure(previewText);
    }

    private void SetPreviewVisible(bool visible)
    {
        if (previewObject != null && previewObject.activeSelf != visible)
            previewObject.SetActive(visible);
    }

    private void DestroyPreview()
    {
        if (previewObject != null)
            DestroyImmediate(previewObject);
        previewObject = null;
        previewText = null;
        previewParent = null;
    }
}
#endif
