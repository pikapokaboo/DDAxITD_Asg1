using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>What a ShopBuyButton sells.</summary>
public enum ShopItem
{
    Seeds,
    Fertiliser,
    Pot
}

/// <summary>
/// One item's price tag in the shop (seeds, fertiliser or a pot). It shows the item's price, and buying
/// happens when the button's On Click calls Buy(). The rules themselves live in GameShop.
/// - Buying a seed opens the garden, where the seed waits in front of the camera, ready for a pot.
/// - If buying fails, the shop pop-up explains why (for example no empty pot or not enough coins).
///   Without a pop-up, the tag briefly shows a short message instead.
/// </summary>
public class ShopBuyButton : MonoBehaviour
{
    [Header("Item")]
    [SerializeField] private ShopItem item = ShopItem.Seeds;

    [Tooltip("Only used when Item is Seeds: which plant's seeds this button sells.")]
    [SerializeField] private PlantSpecies seedSpecies = PlantSpecies.Chili;

    [Tooltip("How many are bought with each tap. Pots are always bought one at a time.")]
    [Min(1)]
    [SerializeField] private int amountPerTap = 1;

    [Header("After buying a seed")]
    [Tooltip("The scene that opens after a seed is bought, where the seed appears in front of the camera.")]
    [SerializeField] private string gardenSceneName = "GameScene";

    [Header("Price tag")]
    [Tooltip("Text that shows the price. Leave empty to use the text on this object.")]
    [SerializeField] private TMP_Text priceLabel;

    [Tooltip("The shop's pop-up, used to explain why something could not be bought.")]
    [SerializeField] private ShopPopup popup;

    [Tooltip("Only used without a pop-up: how long a short message stays on the tag before the price returns.")]
    [SerializeField] private float messageSeconds = 1.5f;

    private Coroutine messageRoutine;

    private void Awake()
    {
        if (priceLabel == null)
            priceLabel = GetComponent<TMP_Text>();
    }

    private void OnEnable()
    {
        // Seeds become buyable once their packet is scanned, so redraw the tag when the profile changes.
        PlayerProfile.Changed += ShowPrice;
        ShowPrice();
    }

    private void OnDisable()
    {
        PlayerProfile.Changed -= ShowPrice;
        // Unity stops coroutines on disabled objects, so forget the message or the price would never return.
        messageRoutine = null;
    }

    /// <summary>Called by the button's On Click. Tries to buy the item and explains if it cannot.</summary>
    public void Buy()
    {
        ShopResult result = TryBuy();

        if (result != ShopResult.Success)
        {
            ShowFailure(result);
            return;
        }

        GameSounds.PlayPurchase();

        // The new seed appears in front of the camera when the garden opens, so go there straight away.
        if (item == ShopItem.Seeds)
            OpenGarden();
        // Other items change the profile, so the counters and this tag refresh by themselves.
    }

    private ShopResult TryBuy()
    {
        switch (item)
        {
            case ShopItem.Fertiliser:
                return GameShop.BuyFertiliser(amountPerTap);
            case ShopItem.Pot:
                return GameShop.BuyPot();
            default:
                return GameShop.BuySeeds(seedSpecies, amountPerTap);
        }
    }

    private void OpenGarden()
    {
        if (!Application.CanStreamedLevelBeLoaded(gardenSceneName))
        {
            Debug.LogWarning($"Scene '{gardenSceneName}' is not in Build Profiles, so the garden cannot open.", this);
            return;
        }

        SceneManager.LoadScene(gardenSceneName);
    }

    private void ShowPrice()
    {
        // Do not cover a message that is still showing.
        if (priceLabel == null || messageRoutine != null)
            return;

        if (item == ShopItem.Seeds && !GameShop.CanBuySeed(seedSpecies))
            priceLabel.text = "Locked";
        else if (item == ShopItem.Seeds && GameShop.IsSeedFree(seedSpecies))
            priceLabel.text = "FREE";
        else if (item == ShopItem.Fertiliser && !GameShop.CanBuyFertiliser)
            priceLabel.text = "Full";
        else if (item == ShopItem.Pot && !GameShop.CanBuyPot)
            priceLabel.text = "Max";
        else
            priceLabel.text = PricePerTap().ToString();
    }

    private int PricePerTap()
    {
        switch (item)
        {
            case ShopItem.Fertiliser:
                return GameShop.FertiliserPrice * amountPerTap;
            case ShopItem.Pot:
                // The next pot's price goes up with each pot owned, so it is worked out fresh each time.
                return GameShop.PotPrice;
            default:
                return GameShop.SeedPrice(seedSpecies) * amountPerTap;
        }
    }

    private void ShowFailure(ShopResult result)
    {
        // Buy buttons are skipped by ButtonSounds (they ding on success), so blip here instead.
        GameSounds.PlayButtonTap();

        if (popup != null)
            popup.Show(PopupMessageFor(result));
        else
            ShowTagMessage(TagMessageFor(result));
    }

    /// <summary>A friendly explanation for the pop-up.</summary>
    private static string PopupMessageFor(ShopResult result)
    {
        switch (result)
        {
            case ShopResult.NoFreePot:
                return "No empty pot for this seed!\nEvery seed needs its own pot. Plant the seeds you have, tap a dead plant to clear its pot, buy a pot, or harvest a plant first.";
            case ShopResult.NotEnoughCoins:
                return "Not enough coins!\nHarvest your plants to earn more.";
            case ShopResult.SeedNotUnlocked:
                return "This seed is locked!\nScan its seed packet in the garden to unlock it.";
            case ShopResult.MaxPotsReached:
                return $"Your garden is full!\nYou already own {PlayerDataSettings.Current.MaxPots} pots.";
            case ShopResult.FertiliserFull:
                return $"Your fertiliser bag is full!\nYou can hold up to {PlayerDataSettings.Current.MaxFertiliser}.";
            default:
                return "This can't be bought right now.";
        }
    }

    /// <summary>A few words that fit on the price tag, used when there is no pop-up.</summary>
    private static string TagMessageFor(ShopResult result)
    {
        switch (result)
        {
            case ShopResult.NoFreePot:
                return "No pot";
            case ShopResult.NotEnoughCoins:
                return "Need coins";
            case ShopResult.SeedNotUnlocked:
                return "Scan packet";
            case ShopResult.MaxPotsReached:
                return "Max pots";
            case ShopResult.FertiliserFull:
                return "Full";
            default:
                return "Can't buy";
        }
    }

    private void ShowTagMessage(string message)
    {
        if (priceLabel == null)
            return;

        if (messageRoutine != null)
            StopCoroutine(messageRoutine);
        messageRoutine = StartCoroutine(ShowMessageThenPrice(message));
    }

    private IEnumerator ShowMessageThenPrice(string message)
    {
        priceLabel.text = message;
        yield return new WaitForSeconds(messageSeconds);
        messageRoutine = null;
        ShowPrice();
    }
}
