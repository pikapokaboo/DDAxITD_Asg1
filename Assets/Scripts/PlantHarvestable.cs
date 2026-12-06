using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Lets the player harvest a fully grown plant with a click or phone tap.
/// </summary>
public class PlantHarvestable : MonoBehaviour
{
    // Set by the planter so the right hidden harvest total is increased.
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
        // Plant models may not have colliders, so check their visible bounds instead.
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
        // Harvesting removes the complete spawnable pot and plant object.
        Destroy(gameObject);
    }

    /// <summary>
    /// Reads a new touch or mouse press without starting a drag.
    /// </summary>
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
