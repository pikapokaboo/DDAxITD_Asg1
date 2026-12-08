/// <summary>
/// Every plant type in the game. Each one is unlocked by scanning its real seed packet.
/// When adding a species, also add it to SpeciesCounts/SpeciesFlags (PlayerProfileData.cs),
/// the species list in the PlayerDataSettings asset, and the Base_Pot prefab's stage settings.
/// </summary>
public enum PlantSpecies
{
    Banana,
    Cactus,
    Chili
}
