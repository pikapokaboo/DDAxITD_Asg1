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

    /// <summary>
    /// True for a seed the player owns that the Seed Delivery Spawner placed (for example one bought in the
    /// shop), rather than the free seed shown on a scanned packet. Planting it should not hide that packet's seed.
    /// </summary>
    public bool PlacedFromInventory { get; set; }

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
