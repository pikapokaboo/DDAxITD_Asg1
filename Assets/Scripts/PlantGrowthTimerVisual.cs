using UnityEngine;

/// <summary>
/// Shared visual settings for the editor sample and the in-game plant timer.
/// </summary>
public static class PlantGrowthTimerVisual
{
    // Keep these shared values the same in the Scene preview and in Play Mode.
    public const float CharacterSize = 0.05f;
    public const int FontSize = 36;

    /// <summary>Applies the common font, size, colour, alignment, and shadow settings.</summary>
    public static void Configure(TextMesh text)
    {
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = FontSize;
        text.characterSize = CharacterSize;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = Color.white;
        text.fontStyle = FontStyle.Bold;

        MeshRenderer meshRenderer = text.GetComponent<MeshRenderer>();
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
    }

    /// <summary>
    /// Stops a scaled pot from making its timer text larger or smaller.
    /// </summary>
    public static void KeepWorldScaleIndependentOfParent(Transform label)
    {
        Vector3 parentScale = label.parent != null ? label.parent.lossyScale : Vector3.one;
        label.localScale = new Vector3(
            InverseScale(parentScale.x),
            InverseScale(parentScale.y),
            InverseScale(parentScale.z));
    }

    /// <summary>Turns the label toward the camera so it can be read.</summary>
    public static void FaceCamera(Transform label, Camera camera)
    {
        if (camera != null)
            label.rotation = Quaternion.LookRotation(label.position - camera.transform.position, Vector3.up);
    }

    private static float InverseScale(float value)
    {
        return 1f / Mathf.Max(0.0001f, Mathf.Abs(value));
    }
}
