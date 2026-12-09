using System;
using System.Collections.Generic;
using System.Globalization;
using Firebase.Auth;
using Firebase.Database;
using Firebase.Extensions;
using UnityEngine;

/// <summary>
/// The signed-in player's account data: coins, unlocked seeds, inventory, harvest records and plants killed.
/// It loads from the Firebase Realtime Database when the player signs in, and saves back a moment after
/// anything changes, so the website always sees recent values.
///
/// There is always exactly one, created automatically the first time PlayerProfile.Instance is used.
/// It survives scene changes, so the login scene can load it and the game scene can use it.
/// If nobody signed in (for example pressing Play on the game scene directly), it works on a
/// temporary local copy that is never saved.
/// </summary>
public class PlayerProfile : MonoBehaviour
{
    // Every player's data is stored under users/{their Firebase user id}.
    private const string UsersPath = "users";
    // Wait this long after a change before saving, so a burst of changes becomes one save.
    private const float SaveDelaySeconds = 2f;
    // How long to wait before trying again after a save fails.
    private const float SaveRetrySeconds = 30f;
    // How long signing in waits for the player's data before showing an error.
    private const float LoadTimeLimitSeconds = 15f;
    // Every player's planted pots are stored separately under gardens/{their Firebase user id}.
    private const string GardensPath = "gardens";
    // Small garden changes upload at most this often. Important changes upload straight away.
    private const float GardenUploadIntervalSeconds = 30f;
    // Dates are saved as text like 2026-12-09 so the website can read them easily.
    private const string DateFormat = "yyyy-MM-dd";

    private static PlayerProfile instance;

    private PlayerProfileData data = new PlayerProfileData();
    private DatabaseReference userReference;
    private DatabaseReference gardenReference;
    private string userId;
    private bool saveQueued;
    private float saveDueTime;
    private float nextGardenUploadTime;
    private bool isListeningForServerTime;
    private bool hasCheckedDailyReward;

    // ---------- Events for UI (none is connected yet) ----------

    /// <summary>Called after any value changes, so coin counters and inventories can refresh.</summary>
    public static event Action Changed;
    /// <summary>Called when a harvest is rolled, so a reward pop-up can show the result.</summary>
    public static event Action<HarvestedProduce> HarvestRolled;
    /// <summary>Called the first time a seed packet is scanned for a species.</summary>
    public static event Action<PlantSpecies> SeedUnlocked;
    /// <summary>Called when the first sign-in of the day gives coins, so a pop-up can show the streak.</summary>
    public static event Action<DailyReward> DailyRewardClaimed;

    /// <summary>
    /// The profile if one already exists, without creating one. Use this while the app is closing,
    /// when creating a new object would leave it behind in the scene.
    /// </summary>
    public static PlayerProfile Existing => instance;

    /// <summary>The one player profile. Created automatically when first needed.</summary>
    public static PlayerProfile Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject profileObject = new GameObject("Player Profile");
                instance = profileObject.AddComponent<PlayerProfile>();
                // Keep the profile when the login scene changes to the game scene.
                if (Application.isPlaying)
                    DontDestroyOnLoad(profileObject);
            }

            return instance;
        }
    }

    /// <summary>The signed-in player's Firebase user id, or null. Does not create the profile.</summary>
    public static string SignedInUserId => instance != null ? instance.userId : null;

    /// <summary>True when the data belongs to a signed-in account and is saved online.</summary>
    public bool IsSignedIn => userReference != null;

    /// <summary>
    /// The saved values, for showing in UI. Change them only through the methods below,
    /// so the change is saved and the Changed event runs.
    /// </summary>
    public PlayerProfileData Data => data;

    public int Coins => data.coins;
    public int FertiliserCount => data.fertiliser;
    public IReadOnlyList<HarvestedProduce> Produce => data.produce;

    // True when testing without an account: seeds and fertiliser are not used up.
    private bool UsesFreeTestItems => !IsSignedIn && PlayerDataSettings.Current.UnlimitedItemsWhenSignedOut;

    // ---------- Signing in and out ----------

    /// <summary>
    /// Loads the player's data from the database, or creates it for a new account.
    /// onFinished receives true when loading worked, or false and an error message.
    /// </summary>
    public void LoadForUser(FirebaseUser user, Action<bool, string> onFinished)
    {
        if (user == null)
        {
            onFinished?.Invoke(false, "Nobody is signed in.");
            return;
        }

        DatabaseReference reference;
        DatabaseReference gardenRef;
        try
        {
            FirebaseDatabase database = GetDatabase();
            reference = database.GetReference(UsersPath).Child(user.UserId);
            gardenRef = database.GetReference(GardensPath).Child(user.UserId);
            ListenForServerTime(database);
        }
        catch (Exception exception)
        {
            // Usually means the database address is missing. See the PlayerDataSettings asset.
            Debug.LogError("Could not connect to the Firebase Realtime Database: " + exception.Message, this);
            onFinished?.Invoke(false, "Could not connect to the game database. " + exception.Message);
            return;
        }

        // Without internet the database can wait forever, so give up after a time limit.
        // "finished" makes sure only one of the two (the answer or the time limit) is used.
        bool finished = false;
        StartCoroutine(FailLoadAfterTimeLimit(() =>
        {
            if (finished)
                return;
            finished = true;
            Debug.LogWarning("Loading the player's data took too long.", this);
            onFinished?.Invoke(false, "Could not reach the game database. Check your internet connection and try again.");
        }));

        // Step 1: load the account (coins, seeds, records).
        reference.GetValueAsync().ContinueWithOnMainThread(profileTask =>
        {
            if (finished)
                return;

            if (profileTask.IsFaulted || profileTask.IsCanceled)
            {
                finished = true;
                Debug.LogError("Could not load the player's data: " + DescribeFailure(profileTask), this);
                onFinished?.Invoke(false, "Could not load your account data. " + DescribeFailure(profileTask));
                return;
            }

            // Step 2: load the plants saved online, so the garden can follow the player to a new phone.
            gardenRef.GetValueAsync().ContinueWithOnMainThread(gardenTask =>
            {
                if (finished)
                    return;
                finished = true;

                if (gardenTask.IsFaulted || gardenTask.IsCanceled)
                {
                    Debug.LogError("Could not load the player's garden: " + DescribeFailure(gardenTask), this);
                    onFinished?.Invoke(false, "Could not load your garden. " + DescribeFailure(gardenTask));
                    return;
                }

                FinishLoading(user, reference, gardenRef, profileTask.Result, gardenTask.Result);
                onFinished?.Invoke(true, null);
            });
        });
    }

    /// <summary>Switches the profile to the loaded account once all of its data has arrived.</summary>
    private void FinishLoading(FirebaseUser user, DatabaseReference profileRef, DatabaseReference gardenRef,
        DataSnapshot profileSnapshot, DataSnapshot gardenSnapshot)
    {
        bool isNewAccount = !profileSnapshot.Exists;
        PlayerProfileData loadedData = isNewAccount
            ? CreateNewAccountData()
            : JsonUtility.FromJson<PlayerProfileData>(profileSnapshot.GetRawJsonValue());

        if (loadedData == null)
            loadedData = CreateNewAccountData();
        loadedData.FillMissingParts();
        // Keep the email up to date so the website can show who the account belongs to.
        loadedData.email = user.Email;

        // Only switch to the account once its data has arrived, so empty data is never saved over it.
        data = loadedData;
        userId = user.UserId;
        userReference = profileRef;
        gardenReference = gardenRef;
        CloudGardenJson = gardenSnapshot.Exists ? gardenSnapshot.GetRawJsonValue() : null;
        hasCheckedDailyReward = false;
        PendingDailyReward = null;

        if (isNewAccount)
            SaveNow();

        Debug.Log($"Loaded player data for {user.Email}: {data.coins} coins.", this);
        Changed?.Invoke();
    }

    private static string DescribeFailure(System.Threading.Tasks.Task task)
    {
        return task.Exception != null ? task.Exception.GetBaseException().Message : "The request was cancelled.";
    }

    /// <summary>
    /// Asks Firebase how far the phone's clock is from the server's, so the game clock cannot be
    /// cheated by changing the phone's time. Firebase keeps sending updates while connected.
    /// </summary>
    private void ListenForServerTime(FirebaseDatabase database)
    {
        if (isListeningForServerTime)
            return;

        isListeningForServerTime = true;
        database.GetReference(".info/serverTimeOffset").ValueChanged += (sender, args) =>
        {
            if (args.DatabaseError == null && args.Snapshot != null && args.Snapshot.Value != null)
                GameClock.SetServerOffset(Convert.ToDouble(args.Snapshot.Value));
        };
    }

    private static System.Collections.IEnumerator FailLoadAfterTimeLimit(Action onTimeLimitReached)
    {
        yield return new WaitForSecondsRealtime(LoadTimeLimitSeconds);
        onTimeLimitReached();
    }

    /// <summary>Saves any waiting changes, then forgets the account. Call this when the player signs out.</summary>
    public void SignOut()
    {
        if (saveQueued)
            SaveNow();

        userReference = null;
        gardenReference = null;
        userId = null;
        CloudGardenJson = null;
        PendingDailyReward = null;
        data = new PlayerProfileData();
        Changed?.Invoke();
    }

    // ---------- Garden saved online ----------

    /// <summary>
    /// The plants saved online when the player signed in, kept up to date with each upload.
    /// The Garden Manager compares it with the phone's own save and uses whichever is newer.
    /// </summary>
    public string CloudGardenJson { get; private set; }

    /// <summary>
    /// Saves the garden online. Small changes are grouped so the garden uploads at most once every
    /// few seconds; pass uploadNow for important moments, such as planting or closing the app.
    /// </summary>
    public void UploadGarden(string gardenJson, bool uploadNow)
    {
        if (!IsSignedIn || gardenReference == null || string.IsNullOrEmpty(gardenJson))
            return;

        CloudGardenJson = gardenJson;
        if (!uploadNow && Time.unscaledTime < nextGardenUploadTime)
            return;

        nextGardenUploadTime = Time.unscaledTime + GardenUploadIntervalSeconds;
        gardenReference.SetRawJsonValueAsync(gardenJson).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
                Debug.LogWarning("Could not save the garden online. It is still saved on this phone. " + DescribeFailure(task));
        });
    }

    // ---------- Daily reward ----------

    /// <summary>A daily reward given this session, for a pop-up to show. Null if none.</summary>
    public DailyReward PendingDailyReward { get; private set; }

    /// <summary>Call after the reward pop-up has been shown, so it is not shown twice.</summary>
    public void MarkDailyRewardShown()
    {
        PendingDailyReward = null;
    }

    /// <summary>
    /// Gives coins the first time the player signs in each day. Signing in on days in a row builds
    /// a streak that adds bonus coins, up to a limit. Uses the server's date so it cannot be cheated
    /// by changing the phone's clock.
    /// </summary>
    private void TryClaimDailyReward()
    {
        PlayerDataSettings settings = PlayerDataSettings.Current;
        DateTime today = GameClock.TodayInRewardTimeZone;
        string todayText = today.ToString(DateFormat, CultureInfo.InvariantCulture);
        if (data.lastDailyRewardDate == todayText)
            return;

        string yesterdayText = today.AddDays(-1).ToString(DateFormat, CultureInfo.InvariantCulture);
        data.dailyStreak = data.lastDailyRewardDate == yesterdayText ? data.dailyStreak + 1 : 1;
        data.lastDailyRewardDate = todayText;

        int bonusDays = Mathf.Min(data.dailyStreak, settings.DailyRewardMaxStreakDays) - 1;
        int coins = settings.DailyRewardCoins + bonusDays * settings.DailyRewardBonusPerStreakDay;

        // EarnCoins also saves the new date and streak.
        EarnCoins(coins);
        PendingDailyReward = new DailyReward(coins, data.dailyStreak);
        Debug.Log($"Daily reward: {coins} coins for a {data.dailyStreak}-day streak.", this);
        DailyRewardClaimed?.Invoke(PendingDailyReward);
    }

    // ---------- Coins ----------

    /// <summary>Adds coins the player earned, such as from selling produce.</summary>
    public void EarnCoins(int amount)
    {
        if (amount <= 0)
            return;

        data.coins += amount;
        data.totalCoinsEarned += amount;
        MarkChanged();
    }

    /// <summary>Takes coins if the player has enough. Returns false and changes nothing if not.</summary>
    public bool TrySpendCoins(int amount)
    {
        if (amount < 0 || data.coins < amount)
            return false;

        data.coins -= amount;
        MarkChanged();
        return true;
    }

    // ---------- Seeds ----------

    public bool IsSeedUnlocked(PlantSpecies species) => data.unlockedSeeds.Get(species);

    public int SeedCount(PlantSpecies species) => data.seeds.Get(species);

    /// <summary>True if the player can plant this species right now.</summary>
    public bool HasSeed(PlantSpecies species) => UsesFreeTestItems || data.seeds.Get(species) > 0;

    /// <summary>
    /// Unlocks a species after its seed packet is scanned, and gives one free seed to plant now.
    /// Returns true only the first time; scanning the same packet again does nothing.
    /// </summary>
    public bool UnlockSeed(PlantSpecies species)
    {
        if (data.unlockedSeeds.Get(species))
            return false;

        data.unlockedSeeds.Set(species, true);
        data.seeds.Add(species, 1);
        Debug.Log($"Unlocked {species} seeds and added one free seed.", this);
        MarkChanged();
        SeedUnlocked?.Invoke(species);
        return true;
    }

    /// <summary>Adds seeds, for example from the shop.</summary>
    public void AddSeeds(PlantSpecies species, int amount)
    {
        if (amount <= 0)
            return;

        data.seeds.Add(species, amount);
        MarkChanged();
    }

    /// <summary>Uses up one seed when it is planted. Returns false if the player has none.</summary>
    public bool TryUseSeed(PlantSpecies species)
    {
        if (UsesFreeTestItems)
            return true;
        if (data.seeds.Get(species) <= 0)
            return false;

        data.seeds.Add(species, -1);
        MarkChanged();
        return true;
    }

    // ---------- Fertiliser ----------

    public bool HasFertiliser => UsesFreeTestItems || data.fertiliser > 0;

    /// <summary>Adds fertiliser, for example from the shop.</summary>
    public void AddFertiliser(int amount)
    {
        if (amount <= 0)
            return;

        data.fertiliser += amount;
        MarkChanged();
    }

    /// <summary>Uses up one fertiliser when it is poured. Returns false if the player has none.</summary>
    public bool TryUseFertiliser()
    {
        if (UsesFreeTestItems)
            return true;
        if (data.fertiliser <= 0)
            return false;

        data.fertiliser--;
        MarkChanged();
        return true;
    }

    // ---------- Plant records ----------

    /// <summary>Counts a plant that died from lack of water.</summary>
    public void RecordPlantDeath(PlantSpecies species)
    {
        data.plantsKilled++;
        data.plantsKilledBySpecies.Add(species, 1);
        MarkChanged();
    }

    /// <summary>
    /// Counts a fully grown plant and rolls its random produce, which goes into the inventory to sell.
    /// hadCarefulCare is true when the plant never ran out of water.
    /// </summary>
    public HarvestedProduce RecordHarvest(PlantSpecies species, bool hadCarefulCare)
    {
        data.fullyGrown.Add(species, 1);

        HarvestedProduce produce = HarvestRoller.Roll(species, hadCarefulCare, IsPityDue());
        UpdatePityCounter(produce);
        UpdatePersonalBest(species, produce);
        data.produce.Add(produce);
        Debug.Log($"Harvested {produce.yield} {produce.quality} {produce.species} " +
                  $"({produce.weightGrams} g), worth {produce.sellValue} coins.", this);

        MarkChanged();
        HarvestRolled?.Invoke(produce);
        return produce;
    }

    /// <summary>
    /// The pity counter: after a set number of harvests in a row without a rare result,
    /// the next harvest is guaranteed to be at least the pity quality. A limit of 0 turns this off.
    /// </summary>
    private bool IsPityDue()
    {
        int limit = PlayerDataSettings.Current.PityAfterHarvests;
        return limit > 0 && data.harvestsSinceRare + 1 >= limit;
    }

    private void UpdatePityCounter(HarvestedProduce produce)
    {
        if (produce.Quality >= PlayerDataSettings.Current.PityQuality)
            data.harvestsSinceRare = 0;
        else
            data.harvestsSinceRare++;
    }

    /// <summary>Keeps the most valuable harvest of each plant, for a "personal best" display.</summary>
    private void UpdatePersonalBest(PlantSpecies species, HarvestedProduce produce)
    {
        HarvestedProduce currentBest = data.personalBests.Get(species);
        if (currentBest != null && produce.sellValue <= currentBest.sellValue)
            return;

        produce.wasPersonalBest = true;
        data.personalBests.Set(species, produce);
    }

    /// <summary>
    /// The archive page for a plant opens after the player has grown that plant to full size once.
    /// </summary>
    public bool IsArchiveUnlocked(PlantSpecies species) => data.fullyGrown.Get(species) > 0;

    /// <summary>Takes one harvest out of the inventory. Used by the shop when it is sold.</summary>
    public bool TryRemoveProduce(string produceId, out HarvestedProduce removed)
    {
        removed = data.produce.Find(item => item.id == produceId);
        if (removed == null)
            return false;

        data.produce.Remove(removed);
        MarkChanged();
        return true;
    }

    // ---------- Saving ----------

    private void Update()
    {
        if (saveQueued && Time.unscaledTime >= saveDueTime)
            SaveNow();

        // The daily reward waits for the server's time, so changing the phone's date cannot claim it twice.
        if (IsSignedIn && !hasCheckedDailyReward && GameClock.IsUsingServerTime)
        {
            hasCheckedDailyReward = true;
            TryClaimDailyReward();
        }
    }

    // Unity does not run in the background, so save straight away when the app is minimised or closed.
    private void OnApplicationPause(bool isPaused)
    {
        if (isPaused && saveQueued)
            SaveNow();
    }

    private void OnApplicationQuit()
    {
        if (saveQueued)
            SaveNow();
    }

    /// <summary>Tells listeners about a change and schedules a save shortly after.</summary>
    private void MarkChanged()
    {
        if (!saveQueued)
            saveDueTime = Time.unscaledTime + SaveDelaySeconds;
        saveQueued = true;
        Changed?.Invoke();
    }

    /// <summary>Writes all the player's data to the database. Does nothing when nobody is signed in.</summary>
    private void SaveNow()
    {
        saveQueued = false;
        if (!IsSignedIn)
            return;

        data.lastSavedAtUnixMs = GameClock.UnixTimeMilliseconds;
        string json = JsonUtility.ToJson(data);

        DatabaseReference savedReference = userReference;
        savedReference.SetRawJsonValueAsync(json).ContinueWithOnMainThread(task =>
        {
            if (!task.IsFaulted && !task.IsCanceled)
                return;

            string details = task.Exception != null ? task.Exception.GetBaseException().Message : "The request was cancelled.";
            Debug.LogWarning($"Could not save the player's data. Trying again in {SaveRetrySeconds} seconds. " + details);

            // Try again later, but only if the same player is still signed in.
            if (userReference == savedReference && !saveQueued)
            {
                saveQueued = true;
                saveDueTime = Time.unscaledTime + SaveRetrySeconds;
            }
        });
    }

    private static PlayerProfileData CreateNewAccountData()
    {
        PlayerDataSettings settings = PlayerDataSettings.Current;
        return new PlayerProfileData
        {
            coins = settings.StartingCoins,
            fertiliser = settings.StartingFertiliser,
            createdAtUnixMs = GameClock.UnixTimeMilliseconds
        };
    }

    /// <summary>Uses the address from the settings asset if one is given, otherwise google-services.json.</summary>
    private static FirebaseDatabase GetDatabase()
    {
        string url = PlayerDataSettings.Current.DatabaseUrl;
        return string.IsNullOrEmpty(url) ? FirebaseDatabase.DefaultInstance : FirebaseDatabase.GetInstance(url);
    }

    private void OnDestroy()
    {
        if (instance == this)
            instance = null;
    }
}

/// <summary>The coins given by one daily reward and the streak that earned them.</summary>
public class DailyReward
{
    public readonly int coins;
    public readonly int streakDays;

    public DailyReward(int coins, int streakDays)
    {
        this.coins = coins;
        this.streakDays = streakDays;
    }
}
