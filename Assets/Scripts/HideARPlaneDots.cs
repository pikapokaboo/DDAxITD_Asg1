using UnityEngine;
using UnityEngine.XR.Templates.AR;

/// <summary>
/// Hides the white dot pattern AR draws on detected floors and tables, but keeps
/// the soft shadows under pots and the hiding of objects behind the real floor.
/// Add this component to the AR plane prefab (ARFeatheredOcclusionPlane).
/// </summary>
public class HideARPlaneDots : MonoBehaviour
{
    private void Start()
    {
        // The template's fader turns the dots on in its Awake and keeps setting their
        // strength every frame, so the dots are hidden by telling the fader to target zero.
        // Start runs after every Awake, so this always wins.
        ARPlaneMeshVisualizerFader fader = GetComponent<ARPlaneMeshVisualizerFader>();
        if (fader != null)
        {
            fader.visualizeSurfaces = false;
            fader.SetVisualsImmediate(0f);
            return;
        }

        // Without a fader, set the dot strength on this plane's own copy of the material.
        // In the plane shader, "_PlaneAlpha" only affects the dots, not the shadows.
        MeshRenderer planeRenderer = GetComponent<MeshRenderer>();
        if (planeRenderer != null)
        {
            foreach (Material material in planeRenderer.materials)
            {
                if (material.HasProperty("_PlaneAlpha"))
                    material.SetFloat("_PlaneAlpha", 0f);
            }
        }
    }
}
