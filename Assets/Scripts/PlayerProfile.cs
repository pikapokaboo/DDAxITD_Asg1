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
    // Accounts listed under admins/{user id} with the value true are admins (set by hand in the Firebase console).
    private const string AdminsPath = "admins";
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

    // ---------- Events for UI (PlayerStatLabel and ShopBuyButton listen to Changed) ----------

    /// <summary>Called after any value changes, so coin counters and inventories can refresh.</summary>
    public static event Action Changed;
    /// <summary>Called when a harvest is rolled, so a reward pop-up can show the result.</summary>
    public static event Action<HarvestedProduce> HarvestRolled;
    /// <summary>Called the first time a seed packet is scanned for a species.</summary>
    public static event Action<PlantSpecies> SeedUnlocked;
    /// <summary>Called when the first sign-in of the day gives coins, so a pop-up can show the streak.</summary>
    public static event Action<DailyReward> DailyRewardClaimed;
    /// <summary>Called when a plant is grown to full size for the first time, opening its Archive page.</summary>
    public static event Action<PlantSpecies> ArchivePageUnlocked;
    /// <summary>Called once, when the last Archive page opens: the player has reached the game's goal.</summary>
    public static event Action ArchiveCompleted;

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

    // True when testing without an account: seeds and fertiliser are not used up.
    private bool UsesFreeTestItems => !IsSignedIn && PlayerDataSettings.Current.UnlimitedItemsWhenSignedOut;

    /// <summary>
    /// True for the team's own accounts (listed under "admins" in the database), for showcasing and testing.
    /// Admins have unlimited coins, seeds and fertiliser, every pot, and the Speed Up button. Plants and Archive
    /// pages still unlock the normal way (scan, then grow), so the whole game can be shown in a demo.
    /// </summary>
    public bool IsAdmin { get; private set; }

    /// <summary>
    /// True when seeds, fertiliser and pots never run out: for admins, or when testing signed out
    /// (pressing Play on the game scene without logging in). Coins are only unlimited for admins.
    /// </summary>
    public bool HasUnlimitedItems => IsAdmin || UsesFreeTestItems;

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
        DatabaseReference adminRef;
        try
        {
            FirebaseDatabase database = GetDatabase();
            reference = database.GetReference(UsersPath).Child(user.UserId);
            gardenRef = database.GetReference(GardensPath).Child(user.UserId);
            adminRef = database.GetReference(AdminsPath).Child(user.UserId);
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

                if (gardenTask.IsFaulted || gardenTask.IsCanceled)
                {
                    finished = true;
                    Debug.LogError("Could not load the player's garden: " + DescribeFailure(gardenTask), this);
                    onFinished?.Invoke(false, "Could not load your garden. " + DescribeFailure(gardenTask));
                    return;
                }

                // Step 3: check whether this is one of the team's admin accounts.
                adminRef.GetValueAsync().ContinueWithOnMainThread(adminTask =>
                {
                    if (finished)
                        return;
                    finished = true;

                    FinishLoading(user, reference, gardenRef, profileTask.Result, gardenTask.Result, ReadAdminFlag(adminTask));
                    onFinished?.Invoke(true, null);
                });
            });
        });
    }

    /// <summary>
    /// True only if the database holds "true" at admins/{user id}. Any problem reading it (for example
    /// database rules that do not allow it yet) simply means a normal player, so signing in never fails here.
    /// </summary>
    private bool ReadAdminFlag(System.Threading.Tasks.Task<DataSnapshot> adminTask)
    {
        if (adminTask.IsFaulted || adminTask.IsCanceled)
        {
            Debug.LogWarning("Could not check for admin access, so signing in as a normal player. " +
                             "Check the database rules let players read admins/{their id}. " + DescribeFailure(adminTask), this);
            return false;
        }

        return adminTask.Result.Exists && adminTask.Result.Value is bool isAdmin && isAdmin;
    }

    /// <summary>Switches the profile to the loaded account once all of its data has arrived.</summary>
    private void FinishLoading(FirebaseUser user, DatabaseReference profileRef, DatabaseReference gardenRef,
        DataSnapshot profileSnapshot, DataSnapshot gardenSnapshot, bool isAdmin)
    {
        IsAdmin = isAdmin;
        if (isAdmin)
            Debug.Log("Signed in as an admin: unlimited items and the Speed Up button. Plants still unlock by scanning and growing.", this);

        bool isNewAccount = !profileSnapshot.Exists;
        PlayerProfileData loadedData = isNewAccount
            ? CreateNewAccountData()
            : JsonUtility.FromJson<PlayerProfileData>(profileSnapshot.GetRawJsonValue());

        if (loadedData == null)
            loadedData = CreateNewAccountData();
        loadedData.FillMissingParts();
        // Saves from before pots existed have no pots, so give them the starting amount.
        loadedData.pots = Mathf.Max(loadedData.pots, PlayerDataSettings.Current.StartingPots);
        // Saves from before the wallet limit could hold more coins; trim them so the database accepts the next save.
        loadedData.coins = Mathf.Min(loadedData.coins, PlayerDataSettings.Current.MaxCoins);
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
        else
            SellLeftoverProduce();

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
        IsAdmin = false;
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

    /// <summary>
    /// Adds coins the player earned, such as from selling produce. The wallet holds at most MaxCoins
    /// (9999 by default, see PlayerDataSettings); coins over that are lost and a "Wallet full" toast explains why.
    /// </summary>
    public void EarnCoins(int amount)
    {
        if (amount <= 0)
            return;

        int maxCoins = PlayerDataSettings.Current.MaxCoins;
        int received = Mathf.Clamp(maxCoins - data.coins, 0, amount);

        if (received > 0)
        {
            data.coins += received;
            // Only coins that really reached the wallet count towards the lifetime total.
            data.totalCoinsEarned += received;
            MarkChanged();
            GameSounds.PlayMoney();
        }

        if (received < amount)
            GameToast.Show($"Wallet full! You can hold up to {maxCoins} coins, so {amount - received} coins were lost. Spend some in the shop.");
    }

    /// <summary>Takes coins if the player has enough. Returns false and changes nothing if not.</summary>
    public bool TrySpendCoins(int amount)
    {
        if (amount < 0)
            return false;
        // Admins have unlimited coins, so buying is free and their saved coins never change.
        if (IsAdmin)
            return true;
        if (data.coins < amount)
            return false;

        data.coins -= amount;
        MarkChanged();
        return true;
    }

    // ---------- Seeds ----------

    /// <summary>
    /// True once the player has scanned this plant's seed packet. Admins unlock plants the same way, so a demo
    /// can show the scan; after that their seeds are free and unlimited.
    /// </summary>
    public bool IsSeedUnlocked(PlantSpecies species) => data.unlockedSeeds.Get(species);

    /// <summary>
    /// Seeds of one plant waiting to be planted. Each owned seed appears in front of the camera when the
    /// garden opens, and the shop never sells more seeds than there are empty pots for them.
    /// </summary>
    public int SeedCount(PlantSpecies species) => data.seeds.Get(species);

    /// <summary>All seeds waiting to be planted, of every plant.</summary>
    public int TotalSeedsWaiting
    {
        get
        {
            int total = 0;
            foreach (PlantSpecies species in Enum.GetValues(typeof(PlantSpecies)))
                total += data.seeds.Get(species);
            return total;
        }
    }

    /// <summary>
    /// Called the first time a seed packet is scanned. Unlocks the plant for the shop, and gives one free seed:
    /// on the packet straight away if there is an empty pot for it, otherwise as a free seed waiting in the shop.
    /// Scanning a packet that is already unlocked gives nothing, so packets cannot be rescanned for free seeds.
    /// </summary>
    public PacketScanResult ScanSeedPacket(PlantSpecies species, bool hasEmptyPot)
    {
        // The account's own record is used (not IsAdmin), so admins still get the real first-scan experience.
        if (data.unlockedSeeds.Get(species))
            return PacketScanResult.AlreadyUnlocked;

        data.unlockedSeeds.Set(species, true);
        PacketScanResult result;
        if (hasEmptyPot)
        {
            data.seeds.Add(species, 1);
            result = PacketScanResult.UnlockedWithSeed;
        }
        else
        {
            data.freeSeeds.Set(species, true);
            result = PacketScanResult.UnlockedFreeSeedInShop;
        }

        Debug.Log($"Unlocked {species}: {result}.", this);
        MarkChanged();
        SeedUnlocked?.Invoke(species);
        return result;
    }

    /// <summary>True if the shop owes the player one free seed of this plant (see ScanSeedPacket).</summary>
    public bool HasFreeSeedInShop(PlantSpecies species) => data.freeSeeds.Get(species);

    /// <summary>
    /// Makes the shop hand out one free seed of this plant, for example to rescue a player who has run out
    /// of coins and plants (see SoftLockRescue). The shop shows it as "FREE".
    /// </summary>
    public void GiveFreeSeedInShop(PlantSpecies species)
    {
        if (data.freeSeeds.Get(species))
            return;

        data.freeSeeds.Set(species, true);
        MarkChanged();
    }

    /// <summary>Uses up the free shop seed of this plant, when the shop hands it over.</summary>
    public void UseFreeSeedInShop(PlantSpecies species)
    {
        if (!data.freeSeeds.Get(species))
            return;

        data.freeSeeds.Set(species, false);
        MarkChanged();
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
        // Count the seed down whenever there is one, even for admins, so a planted seed does not
        // appear again the next time the garden opens.
        if (data.seeds.Get(species) > 0)
        {
            data.seeds.Add(species, -1);
            MarkChanged();
            return true;
        }

        return HasUnlimitedItems;
    }

    // ---------- Fertiliser ----------

    public bool HasFertiliser => HasUnlimitedItems || data.fertiliser > 0;

    /// <summary>Adds fertiliser, for example from the shop.</summary>
    public void AddFertiliser(int amount)
    {
        if (amount <= 0)
            return;

        data.fertiliser = Mathf.Min(data.fertiliser + amount, PlayerDataSettings.Current.MaxFertiliser);
        MarkChanged();
    }

    /// <summary>False once the player holds the most fertiliser allowed (see PlayerDataSettings).</summary>
    public bool HasRoomForFertiliser => data.fertiliser < PlayerDataSettings.Current.MaxFertiliser;

    /// <summary>Uses up one fertiliser when it is poured. Returns false if the player has none.</summary>
    public bool TryUseFertiliser()
    {
        if (HasUnlimitedItems)
        {
            Debug.Log("Used fertiliser for free (admin, or testing without signing in).", this);
            return true;
        }
        if (data.fertiliser <= 0)
            return false;

        data.fertiliser--;
        MarkChanged();
        Debug.Log($"Used 1 fertiliser. {data.fertiliser} left.", this);
        return true;
    }

    // ---------- Pots ----------

    /// <summary>Pots the player owns. Admins, and testers signed out, can use every pot.</summary>
    public int PotCount => HasUnlimitedItems ? PlayerDataSettings.Current.MaxPots : data.pots;

    /// <summary>Adds pots, for example from the shop. Never goes past the pot limit.</summary>
    public void AddPots(int amount)
    {
        if (amount <= 0)
            return;

        data.pots = Mathf.Min(data.pots + amount, PlayerDataSettings.Current.MaxPots);
        MarkChanged();
    }

    /// <summary>
    /// Accounts made before pots could be bought may already have more plants than they own pots.
    /// Give them enough pots to hold their garden, so nobody loses a pot they were already using.
    /// </summary>
    public void EnsureOwnsAtLeastPots(int count)
    {
        int needed = Mathf.Min(count, PlayerDataSettings.Current.MaxPots);
        if (data.pots >= needed)
            return;

        data.pots = needed;
        MarkChanged();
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
    /// Counts a fully grown plant, rolls its random produce and sells it straight away for coins.
    /// hadCarefulCare is true when the plant never ran out of water.
    /// </summary>
    public HarvestedProduce RecordHarvest(PlantSpecies species, bool hadCarefulCare)
    {
        // Checked before counting this harvest: the first full grow of a plant opens its Archive page.
        bool isFirstFullGrow = data.fullyGrown.Get(species) == 0;
        data.fullyGrown.Add(species, 1);

        HarvestedProduce produce = HarvestRoller.Roll(species, hadCarefulCare, IsPityDue());
        UpdatePityCounter(produce);
        UpdatePersonalBest(species, produce);
        UpdateBiggestHarvest(produce);

        // Harvests are sold automatically, so the player gets the coins right away. EarnCoins also saves.
        EarnCoins(produce.sellValue);
        Debug.Log($"Harvested and sold {produce.yield} {produce.quality} {produce.species} " +
                  $"({produce.weightGrams} g, size x{produce.sizeMultiplier}) for {produce.sellValue} coins.", this);

        // The harvest result is announced first, then any Archive news, so pop-ups appear in that order.
        HarvestRolled?.Invoke(produce);
        if (isFirstFullGrow)
            UnlockArchivePage(species);

        return produce;
    }

    /// <summary>
    /// Announces a newly opened Archive page and, if it was the last one, marks the Archive as completed.
    /// Completing it is the game's goal, so the time is saved for the website.
    /// </summary>
    private void UnlockArchivePage(PlantSpecies species)
    {
        Debug.Log($"Archive page unlocked: {species} ({PlantArchive.ProgressText}).", this);
        ArchivePageUnlocked?.Invoke(species);

        bool alreadyCompleted = data.archiveCompletedAtUnixMs > 0;
        if (alreadyCompleted || !PlantArchive.IsComplete)
            return;

        data.archiveCompletedAtUnixMs = GameClock.UnixTimeMilliseconds;
        MarkChanged();
        Debug.Log("Archive complete: every plant has been grown. The game's goal is reached!", this);
        ArchiveCompleted?.Invoke();
    }

    /// <summary>True once the player has completed the Archive (grown every plant once).</summary>
    public bool HasCompletedArchive => data.archiveCompletedAtUnixMs > 0;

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
    /// Keeps the player's biggest harvest of any plant, for the website's leaderboard.
    /// "Biggest" means the largest size roll, so every plant has a fair chance: weight would always favour bananas.
    /// </summary>
    private void UpdateBiggestHarvest(HarvestedProduce produce)
    {
        HarvestedProduce currentBiggest = data.biggestHarvest;
        if (currentBiggest != null && produce.sizeMultiplier <= currentBiggest.sizeMultiplier)
            return;

        data.biggestHarvest = produce;
        Debug.Log($"New biggest harvest: {produce.species} at size x{produce.sizeMultiplier}.", this);
    }

    /// <summary>
    /// The archive page for a plant opens after the player has grown that plant to full size once.
    /// This applies to admins too, so a demo can show pages opening and the Archive being completed.
    /// </summary>
    public bool IsArchiveUnlocked(PlantSpecies species) => data.fullyGrown.Get(species) > 0;

    /// <summary>
    /// Older saves could hold harvests that were waiting to be sold in the shop. Harvests now sell
    /// automatically, so turn any of those leftovers into coins once, when the account loads.
    /// </summary>
    private void SellLeftoverProduce()
    {
        if (data.produce.Count == 0)
            return;

        int coins = 0;
        foreach (HarvestedProduce item in data.produce)
            coins += item.sellValue;

        data.produce.Clear();
        EarnCoins(coins);
        Debug.Log($"Sold {coins} coins of harvests left over from an older save.", this);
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

    /// <summary>
    /// Firebase wraps its real error (such as "Permission denied") inside other errors, and the outer one
    /// only says "Internal task faulted". This collects every inner message so the Console shows the real reason.
    /// </summary>
    private static string DescribeError(AggregateException error)
    {
        List<string> messages = new List<string>();
        foreach (Exception inner in error.Flatten().InnerExceptions)
        {
            for (Exception current = inner; current != null; current = current.InnerException)
            {
                if (!messages.Contains(current.Message))
                    messages.Add(current.Message);
            }
        }

        return string.Join(" / ", messages);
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

            string details = task.Exception != null ? DescribeError(task.Exception) : "The request was cancelled.";
            Debug.LogWarning($"Could not save the player's data. Trying again in {SaveRetrySeconds} seconds. {details}\n" +
                             "If this says permission denied, the database rules are rejecting the save: publish the " +
                             "latest FirebaseSetup/database.rules.json in the Firebase console.");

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
            pots = settings.StartingPots,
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
/// <summary>What happened when a seed packet was scanned, so the game can tell the player.</summary>
public enum PacketScanResult
{
    // Scanned before: nothing new is given.
    AlreadyUnlocked,
    // First scan with an empty pot ready: the free seed appears on the packet.
    UnlockedWithSeed,
    // First scan with no empty pot: the free seed waits in the shop instead.
    UnlockedFreeSeedInShop
}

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
