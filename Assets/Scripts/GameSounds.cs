using UnityEngine;

/// <summary>
/// One place to choose the game's sound effects and their volumes.
/// The settings live in the "GameSounds" asset inside Assets/Resources, so any script can play
/// a sound without needing a reference set up in the scene. Select that asset to swap clips.
/// </summary>
[CreateAssetMenu(fileName = "GameSounds", menuName = "Garden/Game Sounds")]
public class GameSounds : ScriptableObject
{
    // Resources.Load finds the asset by this name inside any "Resources" folder.
    private const string ResourcePath = "GameSounds";

    [Header("Care supplies")]
    [Tooltip("Plays while the watering can pours.")]
    [SerializeField] private AudioClip waterPour;
    [SerializeField, Range(0f, 1f)] private float waterPourVolume = 0.8f;
    [Tooltip("Plays while the fertiliser pours.")]
    [SerializeField] private AudioClip fertiliserPour;
    [SerializeField, Range(0f, 1f)] private float fertiliserPourVolume = 0.8f;

    [Header("Plants")]
    [Tooltip("Plays when a plant grows to its next stage.")]
    [SerializeField] private AudioClip levelUp;
    [SerializeField, Range(0f, 1f)] private float levelUpVolume = 0.8f;

    [Header("Objects")]
    [Tooltip("Plays when an object is spawned, and when a used item or seed shrinks away.")]
    [SerializeField] private AudioClip pop;
    [SerializeField, Range(0f, 1f)] private float popVolume = 0.8f;

    [Header("Money and shop")]
    [Tooltip("Plays whenever the player earns coins (harvest sold, daily reward).")]
    [SerializeField] private AudioClip money;
    [SerializeField, Range(0f, 1f)] private float moneyVolume = 0.8f;
    [Tooltip("Plays when something is bought in the shop.")]
    [SerializeField] private AudioClip purchase;
    [SerializeField, Range(0f, 1f)] private float purchaseVolume = 0.8f;

    [Header("Buttons")]
    [Tooltip("Short click played when any button is tapped, so the player knows the tap registered.")]
    [SerializeField] private AudioClip buttonTap;
    [SerializeField, Range(0f, 1f)] private float buttonTapVolume = 0.6f;

    private static GameSounds settings;
    private static bool hasWarnedMissingSettings;

    // ---------- Sounds used by the game ----------

    /// <summary>Plays the pop sound once.</summary>
    public static void PlayPop()
    {
        GameSounds sounds = Load();
        if (sounds != null)
            PlayOnce(sounds.pop, sounds.popVolume);
    }

    /// <summary>Plays the level-up sound once.</summary>
    public static void PlayLevelUp()
    {
        GameSounds sounds = Load();
        if (sounds != null)
            PlayOnce(sounds.levelUp, sounds.levelUpVolume);
    }

    /// <summary>Plays the cha-ching sound once, for earning coins.</summary>
    public static void PlayMoney()
    {
        GameSounds sounds = Load();
        if (sounds != null)
            PlayOnce(sounds.money, sounds.moneyVolume);
    }

    /// <summary>Plays the ding sound once, for a successful purchase.</summary>
    public static void PlayPurchase()
    {
        GameSounds sounds = Load();
        if (sounds != null)
            PlayOnce(sounds.purchase, sounds.purchaseVolume);
    }

    /// <summary>Plays the button blip once.</summary>
    public static void PlayButtonTap()
    {
        GameSounds sounds = Load();
        if (sounds != null)
            PlayOnce(sounds.buttonTap, sounds.buttonTapVolume);
    }

    /// <summary>
    /// Starts the pouring sound for a supply. It plays from an Audio Source on the supply,
    /// so it can be stopped when the pour ends. Returns null if no clip is set.
    /// </summary>
    public static AudioSource StartPouring(CareSupplyType supplyType, GameObject supply)
    {
        GameSounds sounds = Load();
        if (sounds == null)
            return null;

        bool isWater = supplyType == CareSupplyType.Water;
        AudioClip clip = isWater ? sounds.waterPour : sounds.fertiliserPour;
        if (clip == null)
            return null;

        AudioSource source = supply.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = isWater ? sounds.waterPourVolume : sounds.fertiliserPourVolume;
        // Repeat the clip if it is shorter than the pour.
        source.loop = true;
        // 2D sound: the same volume wherever the phone is, which suits small AR scenes.
        source.spatialBlend = 0f;
        source.Play();
        return source;
    }

    // ---------- Helpers ----------

    /// <summary>
    /// Plays a clip on a temporary object that removes itself when the clip ends.
    /// Using a separate object means the sound keeps playing even if the item that
    /// triggered it is deleted straight away.
    /// </summary>
    private static void PlayOnce(AudioClip clip, float volume)
    {
        if (clip == null)
            return;

        GameObject soundObject = new GameObject("One-Shot Sound: " + clip.name);
        // Keep the sound alive through a scene change, for example a button that opens another scene.
        Object.DontDestroyOnLoad(soundObject);
        AudioSource source = soundObject.AddComponent<AudioSource>();
        source.spatialBlend = 0f;
        source.PlayOneShot(clip, volume);
        Object.Destroy(soundObject, clip.length + 0.1f);
    }

    private static GameSounds Load()
    {
        if (settings == null)
            settings = Resources.Load<GameSounds>(ResourcePath);

        if (settings == null && !hasWarnedMissingSettings)
        {
            hasWarnedMissingSettings = true;
            Debug.LogWarning("No GameSounds asset found in a Resources folder, so sound effects are off. " +
                             "Create one with Assets > Create > Garden > Game Sounds inside Assets/Resources.");
        }

        return settings;
    }
}
