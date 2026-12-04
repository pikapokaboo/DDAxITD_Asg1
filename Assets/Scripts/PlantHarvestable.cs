using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Final-stage plants are harvested by clicking or tapping them.
/// </summary>
public class PlantHarvestable : MonoBehaviour
{
    private PlantSpecies species;
    private Camera inputCamera;
    private bool harvested;

    public void Configure(PlantSpecies plantSpecies)
    {
        species = plantSpecies;
    }

    private void Awake()
    {
        inputCamera = Camera.main;
    }

    private void Update()
    {
        if (harvested)
            return;

        if (inputCamera == null)
            inputCamera = Camera.main;
        if (inputCamera == null || !PointerPressedThisFrame(out Vector2 screenPosition))
            return;

        Ray ray = inputCamera.ScreenPointToRay(screenPosition);
        if (RayHitsPlantVisual(ray))
            Harvest();
    }

    private bool RayHitsPlantVisual(Ray ray)
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == transform || !renderer.enabled)
                continue;

            if (renderer.bounds.IntersectRay(ray))
                return true;
        }

        return false;
    }

    private void Harvest()
    {
        harvested = true;
        PlantHarvestStats.RecordHarvest(species);
        Destroy(gameObject);
    }

    private static bool PointerPressedThisFrame(out Vector2 screenPosition)
    {
        if (Touchscreen.current != null
            && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)
        {
            screenPosition = Touchscreen.current.primaryTouch.position.ReadValue();
            return true;
        }

        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
        {
            screenPosition = Mouse.current.position.ReadValue();
            return true;
        }

        screenPosition = default;
        return false;
    }
}
