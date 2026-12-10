using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

/// <summary>
/// Looks after every planted pot, including while the app is in the background or closed.
/// - Runs one "garden clock" based on the phone's real date and time, so time away still counts.
/// - Saves all plants to a file on the phone (one per account) and respawns them when the game opens again.
/// - Tells the Player Profile when a plant dies, so the account's "plants killed" count stays correct.
/// - Schedules phone notifications for plants that need care, are dying, or are ready to harvest.
/// Add one Garden Manager to the game scene.
/// </summary>
public class GardenManager : MonoBehaviour
{
    private const string SaveFileName = "garden_save.json";

    [Header("Plant settings")]
    [Tooltip("The Base_Pot prefab. Its Base Pot Seed Planter holds every plant's stage prefabs, growth " +
             "times and care times. Leave empty to use the pot from the scene's pot spawn button.")]
    [SerializeField] private GameObject basePotPrefab;

    [Header("Restoring saved plants")]
    [Tooltip("Camera used to place restored plants in front of the player. Leave empty to use the main camera.")]
    [SerializeField] private Transform arCamera;
    [Tooltip("How far in front of the camera restored plants appear on the floor, in metres.")]
    [SerializeField, Min(0.1f)] private float restoreDistance = 0.6f;
    [Tooltip("Space between restored plants, which are placed in a row, in metres.")]
    [SerializeField, Min(0.05f)] private float restoreSpacing = 0.3f;
    [Tooltip("Used only if AR has not found the floor in time: the floor is assumed to be this far below the camera, in metres.")]
    [SerializeField, Min(0f)] private float fallbackFloorBelowCamera = 1.2f;
    [Tooltip("Longest time to wait for AR to start tracking and find the floor before placing restored plants anyway, in seconds.")]
    [SerializeField, Min(0f)] private float maxWaitForTracking = 10f;
    [Tooltip("Seconds the player sees their plants as they left them before the time away is applied, " +
             "so they can watch the plants grow or wilt.")]
    [SerializeField, Min(0f)] private float catchUpDelay = 1.5f;

    [Header("Notifications")]
    [Tooltip("Send phone notifications while the game is in the background or closed.")]
    [SerializeField] private bool sendNotifications = true;
    [Tooltip("How many minutes before a neglected plant dies to send a final warning.")]
    [SerializeField, Min(1f)] private float deathWarningMinutes = 10f;

    [Header("Saving")]
    [Tooltip("How often the garden is saved while playing, in seconds. It is also saved whenever the app is " +
             "minimised or closed, and whenever a plant is added, cared for or removed.")]
    [SerializeField, Min(1f)] private float autoSaveSeconds = 10f;

    /// <summary>The garden in the current scene, or null if none was added.</summary>
    public static GardenManager Instance { get; private set; }

    // The data for every plant. The plant objects in the world only display this data.
    private readonly List<PlantState> plants = new List<PlantState>();
    // The planter on the Base_Pot prefab, used as the list of all plant settings.
    private BasePotSeedPlanter plantCatalog;
    // Every plant state is correct for this moment. Advancing the clock moves them all forward.
    private DateTime clockUtc;
    // While true, the saved plants have not been placed in the world yet.
    private bool isRestoring = true;
    private float clockHeldUntil;
    private float nextAutoSaveTime;

    /// <summary>The Base_Pot prefab, used to turn a cleared dead plant back into an empty pot.</summary>
    public GameObject BasePotPrefab => basePotPrefab;
    public Vector3 TimerLocalPosition { get; private set; } = Vector3.up;
    public Quaternion TimerLocalRotation { get; private set; } = Quaternion.identity;

    // Each account gets its own garden file, so two players sharing a phone keep separate gardens.
    // Without a signed-in player (testing in the Editor) the original shared file is used.
    // The path is fixed when the garden loads, so the last save still reaches the right file
    // even if the player signs out while leaving the scene.
    private string loadedSaveFilePath;
    private string SaveFilePath => loadedSaveFilePath
        ?? Path.Combine(Application.persistentDataPath, SaveFileNameForPlayer());

    private static string SaveFileNameForPlayer()
    {
        string userId = PlayerProfile.SignedInUserId;
        return string.IsNullOrEmpty(userId) ? SaveFileName : $"garden_save_{userId}.json";
    }

    /// <summary>
    /// Gardens saved before accounts existed used one shared file. The first player to sign in
    /// on this phone takes it over, so their existing plants are not lost.
    /// </summary>
    private void MoveSharedSaveToPlayer()
    {
        string sharedPath = Path.Combine(Application.persistentDataPath, SaveFileName);
        if (SaveFilePath == sharedPath || File.Exists(SaveFilePath) || !File.Exists(sharedPath))
            return;

        try
        {
            File.Move(sharedPath, SaveFilePath);
            Debug.Log("Moved the existing garden save to the signed-in player's account.", this);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not move the old garden save: " + exception.Message, this);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning("There is more than one Garden Manager. Removing the extra one.", this);
            Destroy(this);
            return;
        }

        Instance = this;
        FindPlantCatalog();
        // Nothing should be scheduled while the player is in the game.
        PlantNotifications.CancelAll();
        LoadGarden();
        // Players from before pots were sold keep enough pots for the plants they already have.
        PlayerProfile.Instance.EnsureOwnsAtLeastPots(plants.Count);
        GardenPots.NotifyChanged();
    }

    private void Start()
    {
        StartCoroutine(RestoreSavedPlants());
    }

    private void Update()
    {
        // Hold the clock while restoring or during the short catch-up delay. Time is not lost:
        // the next tick covers the whole gap.
        if (isRestoring || Time.realtimeSinceStartup < clockHeldUntil)
            return;

        AdvanceClockToNow();

        if (Time.realtimeSinceStartup >= nextAutoSaveTime)
            SaveGarden();
    }

    // Unity calls this when the app is minimised (true) and when the player returns (false).
    // Unity does not run while the app is in the background, so prepare everything here.
    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused)
        {
            SaveGarden(true);
            ScheduleNotifications();
        }
        else
        {
            PlantNotifications.CancelAll();
            // Let the player see their plants before the time away is applied.
            clockHeldUntil = Time.realtimeSinceStartup + catchUpDelay;
        }
    }

    private void OnApplicationQuit()
    {
        SaveGarden(true);
        ScheduleNotifications();
    }

    private void OnDestroy()
    {
        if (Instance != this)
            return;

        // Covers leaving the scene, such as signing out.
        SaveGarden(true);
        Instance = null;
    }

    // ---------- Plant list ----------

    /// <summary>Starts tracking a newly planted seed.</summary>
    public void AddPlant(PlantState plant)
    {
        if (!plants.Contains(plant))
            plants.Add(plant);
        SaveGarden(true);
        GardenPots.NotifyChanged();
    }

    /// <summary>Stops tracking a plant that was harvested or cleared.</summary>
    public void RemovePlant(PlantState plant)
    {
        plants.Remove(plant);
        SaveGarden(true);
        GardenPots.NotifyChanged();
    }

    /// <summary>How many pots have a plant in them (alive or dead), so GardenPots can count pots in use.</summary>
    public int PlantCount => plants.Count;

    /// <summary>How many plants are still alive (growing or ready to harvest). Dead plants waiting to be cleared do not count.</summary>
    public int LivingPlantCount => CountLiving(plants);

    /// <summary>True until the saved plants have been placed back in the world, so counts are not final yet.</summary>
    public bool IsRestoring => isRestoring;

    /// <summary>Returns the growth, care and death settings for a species.</summary>
    public PlantCareRules GetRules(PlantSpecies species)
    {
        return plantCatalog.GetCareRules(species);
    }

    /// <summary>Returns the prefab for a species and stage, or its dead version.</summary>
    public GameObject GetStagePrefab(PlantSpecies species, int stage, bool dead)
    {
        return plantCatalog.GetStagePrefab(species, stage, dead);
    }

    // ---------- Clock ----------

    /// <summary>Moves every plant forward by the real time since the last update.</summary>
    private void AdvanceClockToNow()
    {
        DateTime now = GameClock.UtcNow;
        float secondsPassed = (float)(now - clockUtc).TotalSeconds;
        clockUtc = now;

        // A negative gap means the phone's clock was moved backwards. Skip it instead of reversing.
        if (secondsPassed <= 0f)
            return;

        foreach (PlantState plant in plants)
        {
            if (plant.isPaused)
                continue;

            bool wasAlive = !plant.isDead;
            plant.Advance(secondsPassed, GetRules(plant.species));

            // Count each death once, at the moment it happens. This includes plants that died while
            // the app was closed, because the time away is applied here too.
            if (wasAlive && plant.isDead)
                PlayerProfile.Instance.RecordPlantDeath(plant.species);
        }
    }

    // ---------- Saving and loading ----------

    /// <summary>The contents of the save file.</summary>
    [Serializable]
    private class GardenSaveData
    {
        // The moment the plant states were correct for, in milliseconds since 1970.
        // DateTime cannot be saved directly, and this format is easy for the website to read.
        public long savedAtUnixMs;
        // The older way of saving the moment, kept only so save files from before still load.
        // Firebase cannot store numbers this large exactly, so new saves leave it at 0.
        public long savedAtUtcTicks;
        public List<PlantState> plants = new List<PlantState>();

        public DateTime SavedAtUtc => savedAtUnixMs > 0
            ? DateTimeOffset.FromUnixTimeMilliseconds(savedAtUnixMs).UtcDateTime
            : new DateTime(savedAtUtcTicks, DateTimeKind.Utc);
    }

    /// <summary>
    /// Saves every plant to the phone, and online when signed in. Pass uploadNow for important
    /// moments (planting, harvesting, closing the app); otherwise online saves are spaced out.
    /// </summary>
    public void SaveGarden(bool uploadNow = false)
    {
        nextAutoSaveTime = Time.realtimeSinceStartup + autoSaveSeconds;
        if (plantCatalog == null)
            return;

        foreach (PlantState plant in plants)
            plant.speciesName = plant.species.ToString();

        GardenSaveData data = new GardenSaveData
        {
            savedAtUnixMs = new DateTimeOffset(clockUtc).ToUnixTimeMilliseconds(),
            plants = plants
        };
        string json = JsonUtility.ToJson(data);

        try
        {
            File.WriteAllText(SaveFilePath, json);
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Could not save the garden on this phone: " + exception.Message, this);
        }

        // Existing is used instead of Instance so closing the app never creates a new profile.
        if (PlayerProfile.Existing != null)
            PlayerProfile.Existing.UploadGarden(json, uploadNow);
    }

    private void LoadGarden()
    {
        clockUtc = GameClock.UtcNow;
        loadedSaveFilePath = Path.Combine(Application.persistentDataPath, SaveFileNameForPlayer());
        MoveSharedSaveToPlayer();
        if (plantCatalog == null)
            return;

        // The phone's save and the online save can differ, for example after playing on another
        // phone. Use whichever was saved most recently.
        GardenSaveData localSave = ReadLocalSave();
        GardenSaveData cloudSave = PlayerProfile.Existing != null ? ParseSave(PlayerProfile.Existing.CloudGardenJson) : null;
        GardenSaveData newestSave = localSave;
        if (cloudSave != null && (localSave == null || cloudSave.SavedAtUtc > localSave.SavedAtUtc))
            newestSave = cloudSave;

        if (newestSave == null)
            return;

        foreach (PlantState plant in newestSave.plants)
        {
            if (plant != null && plant.stage >= 1 && plant.stage <= PlantState.FinalStage)
                plants.Add(plant);
        }

        // Start the clock from the save time, so the first update applies all the time away.
        DateTime savedAt = newestSave.SavedAtUtc;
        if (savedAt < clockUtc)
            clockUtc = savedAt;

        string source = newestSave == cloudSave ? "online" : "on this phone";
        Debug.Log($"Loaded {plants.Count} plant(s) saved {source}. Time away: {(GameClock.UtcNow - clockUtc).TotalMinutes:0.0} minutes.", this);
    }

    private GardenSaveData ReadLocalSave()
    {
        return ReadSaveFile(SaveFilePath);
    }

    private static GardenSaveData ReadSaveFile(string path)
    {
        if (!File.Exists(path))
            return null;

        try
        {
            return ParseSave(File.ReadAllText(path));
        }
        catch (Exception exception)
        {
            Debug.LogWarning("The garden save file on this phone could not be read: " + exception.Message);
            return null;
        }
    }

    /// <summary>
    /// How many pots hold a plant, read from the newest garden save. Used outside the game scene,
    /// such as in the shop, where there is no Garden Manager to ask.
    /// </summary>
    public static int CountSavedPlants()
    {
        GardenSaveData newestSave = ReadNewestSave();
        return newestSave != null ? newestSave.plants.Count : 0;
    }

    /// <summary>Like CountSavedPlants, but only counts plants that are still alive.</summary>
    public static int CountSavedLivingPlants()
    {
        GardenSaveData newestSave = ReadNewestSave();
        return newestSave != null ? CountLiving(newestSave.plants) : 0;
    }

    // The garden is saved on the phone and in the cloud; the newer of the two is the real one.
    private static GardenSaveData ReadNewestSave()
    {
        GardenSaveData localSave = ReadSaveFile(Path.Combine(Application.persistentDataPath, SaveFileNameForPlayer()));
        GardenSaveData cloudSave = PlayerProfile.Existing != null ? ParseSave(PlayerProfile.Existing.CloudGardenJson) : null;
        if (cloudSave != null && (localSave == null || cloudSave.SavedAtUtc > localSave.SavedAtUtc))
            return cloudSave;
        return localSave;
    }

    private static int CountLiving(List<PlantState> plantList)
    {
        int count = 0;
        foreach (PlantState plant in plantList)
        {
            if (plant != null && !plant.isDead)
                count++;
        }
        return count;
    }

    /// <summary>Turns saved text back into garden data. Returns null if it is empty or damaged.</summary>
    private static GardenSaveData ParseSave(string json)
    {
        if (string.IsNullOrEmpty(json))
            return null;

        try
        {
            GardenSaveData data = JsonUtility.FromJson<GardenSaveData>(json);
            return data != null && data.plants != null ? data : null;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("A garden save could not be read: " + exception.Message);
            return null;
        }
    }

    // ---------- Restoring plants into the AR world ----------

    /// <summary>
    /// Places the saved plants in front of the camera once AR is ready, then starts the clock.
    /// AR cannot remember real-world positions between launches, so plants appear in a row.
    /// </summary>
    private IEnumerator RestoreSavedPlants()
    {
        if (plants.Count > 0)
        {
            yield return WaitForArTracking();
            SpawnSavedPlants();
        }

        isRestoring = false;
        clockHeldUntil = Time.realtimeSinceStartup + catchUpDelay;
    }

    private IEnumerator WaitForArTracking()
    {
        // Start looking for flat surfaces now so the floor can be found before placing plants.
        ARFloorFinder.EnsurePlaneDetection();

        // Without an AR Session (for example in a plain test scene) there is nothing to wait for.
        if (FindAnyObjectByType<ARSession>() == null)
            yield break;

        // Wait until AR is tracking and has found the floor, or give up after the time limit.
        float stopWaitingTime = Time.realtimeSinceStartup + maxWaitForTracking;
        while ((ARSession.state != ARSessionState.SessionTracking || !ARFloorFinder.HasFoundFloor)
               && Time.realtimeSinceStartup < stopWaitingTime)
            yield return null;

        // Wait one more frame so the camera has its tracked position.
        yield return null;
    }

    /// <summary>Places every saved plant in a row on the floor in front of the camera.</summary>
    private void SpawnSavedPlants()
    {
        Transform cameraTransform = arCamera != null ? arCamera
            : Camera.main != null ? Camera.main.transform : null;
        if (cameraTransform == null)
        {
            Debug.LogWarning("No camera found, so saved plants could not be placed.", this);
            return;
        }

        Vector3 rowCentre = ARFloorFinder.FindFloorPointAhead(cameraTransform, restoreDistance, fallbackFloorBelowCamera);
        Quaternion facing = ARFloorFinder.FacingSameWayAsCamera(cameraTransform);
        // The row runs left to right across the player's view.
        Vector3 right = facing * Vector3.right;
        // Restored pots use the same AR size as newly placed ones, and smaller pots sit closer together.
        float arScale = PlayerDataSettings.Current.ArObjectScale;

        for (int i = 0; i < plants.Count; i++)
        {
            PlantState plant = plants[i];
            GameObject prefab = GetStagePrefab(plant.species, plant.stage, plant.isDead);
            if (prefab == null)
                prefab = GetStagePrefab(plant.species, plant.stage, false);
            if (prefab == null)
            {
                Debug.LogWarning($"No prefab for {plant.species} stage {plant.stage}, so it was not restored.", this);
                continue;
            }

            float offsetAlongRow = (i - (plants.Count - 1) * 0.5f) * restoreSpacing * arScale;
            GameObject plantObject = Instantiate(prefab, rowCentre + right * offsetAlongRow, facing);
            // Planted pots keep the placed Base_Pot size, so restored ones match.
            plantObject.transform.localScale = basePotPrefab.transform.localScale * arScale;
            // Rest it on the floor before the label is added, so the label does not count as part of the model.
            ARFloorFinder.RestOnFloor(plantObject, rowCentre.y);
            PlantGrowth.AttachTo(plantObject, plant, plant.stage, plant.isDead);
        }
    }

    // ---------- Notifications ----------

    /// <summary>
    /// Predicts what will happen to each plant while the player is away and schedules reminders.
    /// </summary>
    private void ScheduleNotifications()
    {
        PlantNotifications.CancelAll();
        if (!sendNotifications || plantCatalog == null)
            return;

        foreach (PlantState plant in plants)
        {
            if (plant.IsGrowing)
                SchedulePlantNotifications(plant);
        }
    }

    private void SchedulePlantNotifications(PlantState plant)
    {
        PlantCareRules rules = GetRules(plant.species);
        PlantForecast forecast = plant.Forecast(rules);
        string plantName = plant.species.ToString();
        DateTime now = GameClock.UtcNow;

        // 1. The moment the water runs out and growth stops. (Fertiliser is optional, so no alert for it.)
        if (forecast.secondsUntilNeedsCare >= 0f)
        {
            DateTime needsCareTime = clockUtc.AddSeconds(forecast.secondsUntilNeedsCare);
            if (needsCareTime > now)
            {
                PlantNotifications.Schedule(needsCareTime,
                    $"Your {plantName} plant needs water!",
                    $"Give it water within {FormatMinutes(rules.deathGraceSeconds / 60f)} or it will die.");
            }
        }

        // 2. A final warning shortly before the plant dies.
        if (forecast.secondsUntilDeath >= 0f)
        {
            DateTime deathTime = clockUtc.AddSeconds(forecast.secondsUntilDeath);
            DateTime warningTime = deathTime.AddMinutes(-deathWarningMinutes);
            // If the warning moment has already passed, warn soon after the app is closed instead.
            if (warningTime < now)
                warningTime = now.AddSeconds(5);

            if (deathTime > warningTime)
            {
                float minutesLeft = (float)(deathTime - warningTime).TotalMinutes;
                PlantNotifications.Schedule(warningTime,
                    $"Your {plantName} plant is dying!",
                    $"Give it water in the next {FormatMinutes(minutesLeft)} to save it.");
            }
        }

        // 3. The moment it is ready to harvest.
        if (forecast.secondsUntilFullyGrown >= 0f)
        {
            DateTime grownTime = clockUtc.AddSeconds(forecast.secondsUntilFullyGrown);
            if (grownTime > now)
            {
                PlantNotifications.Schedule(grownTime,
                    $"Your {plantName} plant is fully grown!",
                    "Open your garden to harvest it.");
            }
        }
    }

    private static string FormatMinutes(float minutes)
    {
        int wholeMinutes = Mathf.Max(1, Mathf.CeilToInt(minutes));
        return wholeMinutes == 1 ? "1 minute" : $"{wholeMinutes} minutes";
    }

    // ---------- Setup ----------

    /// <summary>
    /// Finds the Base_Pot prefab and reads its timer position. If none is assigned, the pot spawn
    /// button's prefab is used.
    /// </summary>
    private void FindPlantCatalog()
    {
        if (basePotPrefab == null)
        {
            foreach (SpawnObject spawner in FindObjectsByType<SpawnObject>(FindObjectsSortMode.None))
            {
                if (spawner.objectToSpawn != null
                    && spawner.objectToSpawn.GetComponent<BasePotSeedPlanter>() != null)
                {
                    basePotPrefab = spawner.objectToSpawn;
                    break;
                }
            }
        }

        plantCatalog = basePotPrefab != null ? basePotPrefab.GetComponent<BasePotSeedPlanter>() : null;
        if (plantCatalog == null)
        {
            Debug.LogError("Garden Manager needs the Base_Pot prefab. Assign it in the Inspector.", this);
            enabled = false;
            return;
        }

        Transform timerLocation = basePotPrefab.transform.Find("Timer Location");
        if (timerLocation != null)
        {
            TimerLocalPosition = timerLocation.localPosition;
            TimerLocalRotation = timerLocation.localRotation;
        }
    }

    // ---------- Clearing and testing (used by the buttons in the Inspector) ----------

    /// <summary>
    /// Removes every plant: the ones in the world, the save file and any scheduled notifications.
    /// Works in Play Mode and in Edit Mode (where only the save file exists).
    /// </summary>
    public void ClearAllSavedPlants()
    {
        if (Application.isPlaying)
        {
            // Destroy the plant objects too, so the save is not rebuilt from them.
            foreach (PlantGrowth plantObject in FindObjectsByType<PlantGrowth>(FindObjectsSortMode.None))
                Destroy(plantObject.gameObject);

            plants.Clear();
            PlantNotifications.CancelAll();
            GardenPots.NotifyChanged();
        }

        if (File.Exists(SaveFilePath))
            File.Delete(SaveFilePath);
        Debug.Log("Cleared all saved plants.", this);
    }

    /// <summary>Moves the clock back so the next update acts as if the player was away. Play Mode only.</summary>
    /// <summary>
    /// Admin Speed Up: jumps the garden straight to the next thing that happens to any plant (it needs water,
    /// grows a stage, becomes fully grown, or dies). Tap again to jump to the next one, so a demo can show a
    /// plant needing water and then dying without waiting. Does nothing for normal players.
    /// Returns a short description of what happened, or null if nothing was skipped.
    /// </summary>
    public string SkipToNextCheckpoint()
    {
        if (!PlayerProfile.Instance.IsAdmin || isRestoring)
            return null;

        // Find the plant whose next checkpoint comes soonest.
        PlantState soonestPlant = null;
        PlantCheckpoint soonestCheckpoint = PlantCheckpoint.Dies;
        float soonestSeconds = float.PositiveInfinity;
        foreach (PlantState plant in plants)
        {
            if (plant.isPaused)
                continue;

            float seconds = plant.SecondsUntilNextCheckpoint(GetRules(plant.species), out PlantCheckpoint checkpoint);
            if (seconds >= 0f && seconds < soonestSeconds)
            {
                soonestSeconds = seconds;
                soonestPlant = plant;
                soonestCheckpoint = checkpoint;
            }
        }

        if (soonestPlant == null)
            return "Nothing to skip: plant a seed first.";

        // Move the clock back by the gap (plus a hair, so rounding cannot stop just short of it), then update.
        // The clock is never moved ahead of real time, so saves never look like they come from the future
        // (which the database rules would reject).
        clockUtc = clockUtc.AddSeconds(-(soonestSeconds + 0.05f));
        AdvanceClockToNow();
        SaveGarden();

        string message = $"Skipped {FormatDuration(soonestSeconds)}: {DescribeCheckpoint(soonestPlant.species, soonestCheckpoint)}";
        Debug.Log("Speed Up. " + message, this);
        return message;
    }

    private static string DescribeCheckpoint(PlantSpecies species, PlantCheckpoint checkpoint)
    {
        PlantSpeciesData plant = PlantLibrary.Get(species);
        string plantName = plant != null ? plant.DisplayName : species.ToString();

        switch (checkpoint)
        {
            case PlantCheckpoint.NeedsWater: return $"your {plantName} needs water!";
            case PlantCheckpoint.GrowsStage: return $"your {plantName} grew!";
            case PlantCheckpoint.FullyGrown: return $"your {plantName} is ready to harvest!";
            default: return $"your {plantName} died.";
        }
    }

    // Turns seconds into short text such as "45 min" or "2 h 10 min".
    private static string FormatDuration(float seconds)
    {
        int minutes = Mathf.Max(1, Mathf.RoundToInt(seconds / 60f));
        return minutes < 60 ? $"{minutes} min" : $"{minutes / 60} h {minutes % 60} min";
    }

    public void PretendTimePassed(float minutes)
    {
        clockUtc = clockUtc.AddMinutes(-minutes);
        Debug.Log($"Pretending {minutes} minutes passed.", this);
    }

    /// <summary>Prints the notifications that would be sent if the app closed now. Play Mode only.</summary>
    public void LogNotificationsThatWouldBeSent()
    {
        ScheduleNotifications();
    }
}
