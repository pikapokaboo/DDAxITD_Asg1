using UnityEngine;

/// <summary>
/// Identifies which plant a seed grows, even after the seed prefab is duplicated or renamed.
/// Add this component to each seed prefab and select its plant type in the Inspector.
/// </summary>
public class PlantSeed : MonoBehaviour
{
    [Header("Seed type")]
    [Tooltip("Choose the plant that grows when this seed is placed in a base pot.")]
    [SerializeField] private PlantSpecies plantSpecies;

    public PlantSpecies Species => plantSpecies;

    /// <summary>Returns the tracked prefab name so a planted seed stays consumed.</summary>
    public string TrackedPrefabName
    {
        get
        {
            switch (plantSpecies)
            {
                case PlantSpecies.Banana: return "Banana_Seeds";
                case PlantSpecies.Cactus: return "Cactus_Seeds";
                case PlantSpecies.Chili: return "Chili_Seeds";
                default: return string.Empty;
            }
        }
    }
}
