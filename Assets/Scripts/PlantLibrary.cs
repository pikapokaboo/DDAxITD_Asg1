using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Finds the plant data assets in Assets/Resources/Plants, so any script can ask
/// "what are the details for Chili?" without a reference set up in the scene.
/// The shop and archive screens can use All to list every plant.
/// </summary>
public static class PlantLibrary
{
    // Resources.LoadAll looks inside this folder of any "Resources" folder.
    private const string ResourceFolder = "Plants";

    private static Dictionary<PlantSpecies, PlantSpeciesData> plantsBySpecies;
    private static List<PlantSpeciesData> allPlants;

    /// <summary>Every plant asset, in the order of the PlantSpecies list.</summary>
    public static IReadOnlyList<PlantSpeciesData> All
    {
        get
        {
            LoadIfNeeded();
            return allPlants;
        }
    }

    /// <summary>Returns the asset for one plant, or null (with a warning) if it is missing.</summary>
    public static PlantSpeciesData Get(PlantSpecies species)
    {
        LoadIfNeeded();
        if (plantsBySpecies.TryGetValue(species, out PlantSpeciesData data))
            return data;

        Debug.LogWarning($"No plant asset for {species} was found in Assets/Resources/{ResourceFolder}. " +
                         "Create one with Assets > Create > Garden > Plant Species.");
        return null;
    }

    private static void LoadIfNeeded()
    {
        if (plantsBySpecies != null)
            return;

        plantsBySpecies = new Dictionary<PlantSpecies, PlantSpeciesData>();
        foreach (PlantSpeciesData data in Resources.LoadAll<PlantSpeciesData>(ResourceFolder))
        {
            if (plantsBySpecies.ContainsKey(data.Species))
            {
                Debug.LogWarning($"Two plant assets are set to {data.Species}. Only '{plantsBySpecies[data.Species].name}' is used.", data);
                continue;
            }

            plantsBySpecies.Add(data.Species, data);
        }

        // Sort by the order in the PlantSpecies list, so menus always show plants the same way.
        allPlants = new List<PlantSpeciesData>(plantsBySpecies.Values);
        allPlants.Sort((first, second) => first.Species.CompareTo(second.Species));
    }
}
