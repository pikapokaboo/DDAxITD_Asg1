using System;
using System.Collections.Generic;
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

    private static PlayerProfile instance;

    private PlayerProfileData data = new PlayerProfileData();
    private DatabaseReference userReference;
    private string userId;
    private bool saveQueued;
    private float saveDueTime;

    // ---------- Events for UI (none is connected yet) ----------

    /// <summary>Called after any value changes, so coin counters and inventories can refresh.</summary>
    public static event Action Changed;
    /// <summary>Called when a harvest is rolled, so a reward pop-up can show the result.</summary>
    public static event Action<HarvestedProduce> HarvestRolled;
    /// <summary>Called the first time a seed packet is scanned for a species.</summary>
    public static event Action<PlantSpecies> SeedUnlocked;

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
        try
        {
            reference = GetDatabase().GetReference(UsersPath).Child(user.UserId);
        }
        catch (Exception exception)
        {
            // Usually means the database address is missing. See the PlayerDataSettings asset.
            Debug.LogError("Could not connect to the Firebase Realtime Database: " + exception.Message, this);
            onFinished?.Invoke(false, "Could not connect to the game database. " + exception.Message);
            return;
        }

        reference.GetValueAsync().ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string details = task.Exception != null ? task.Exception.GetBaseException().Message : "The request was cancelled.";
                Debug.LogError("Could not load the player's data: " + details, this);
                onFinished?.Invoke(false, "Could not load your garden data. " + details);
                return;
            }

            DataSnapshot snapshot = task.Result;
            bool isNewAccount = !snapshot.Exists;
            PlayerProfileData loadedData = isNewAccount
                ? CreateNewAccountData()
                : JsonUtility.FromJson<PlayerProfileData>(snapshot.GetRawJsonValue());

            if (loadedData == null)
                loadedData = CreateNewAccountData();
            loadedData.FillMissingParts();
            // Keep the email up to date so the website can show who the account belongs to.
            loadedData.email = user.Email;

            // Only switch to the account once its data has arrived, so empty data is never saved over it.
            data = loadedData;
            userId = user.UserId;
            userReference = reference;

            if (isNewAccount)
                SaveNow();

            Debug.Log($"Loaded player data for {user.Email}: {data.coins} coins.", this);
            Changed?.Invoke();
            onFinished?.Invoke(true, null);
        });
    }

    /// <summary>Saves any waiting changes, then forgets the account. Call this when the player signs out.</summary>
    public void SignOut()
    {
        if (saveQueued)
            SaveNow();

        userReference = null;
        userId = null;
        data = new PlayerProfileData();
        Changed?.Invoke();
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

        HarvestedProduce produce = HarvestRoller.Roll(species, hadCarefulCare);
        data.produce.Add(produce);
        Debug.Log($"Harvested {produce.yield} {produce.quality} {produce.species} " +
                  $"({produce.weightGrams} g), worth {produce.sellValue} coins.", this);

        MarkChanged();
        HarvestRolled?.Invoke(produce);
        return produce;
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

        data.lastSavedAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        string json = JsonUtility.ToJson(data);

        userReference.SetRawJsonValueAsync(json).ContinueWithOnMainThread(task =>
        {
            if (task.IsFaulted || task.IsCanceled)
            {
                string details = task.Exception != null ? task.Exception.GetBaseException().Message : "The request was cancelled.";
                Debug.LogWarning("Could not save the player's data. It will be tried again on the next change. " + details);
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
            createdAtUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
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
