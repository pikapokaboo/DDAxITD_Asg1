using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows one planted pot in the world and keeps it matched to its PlantState.
/// The Garden Manager moves the state forward in time. This component reacts by:
/// - updating the floating label (countdown, care needed, time left before death),
/// - swapping to the next stage or the dead model with an animation,
/// - accepting water (needed to survive) and fertiliser (speeds up growth),
/// - harvesting a fully grown plant, or clearing a dead one back to an empty pot, when tapped.
/// Added automatically when a seed is planted or a saved plant is restored.
/// </summary>
public class PlantGrowth : MonoBehaviour
{
    // Growing: the old plant sinks, then the next stage sprouts.
    private const float OldPlantSinkDuration = 0.25f;
    private const float NewPlantSproutDuration = 0.4f;
    private const float PlantSinkDistance = 0.2f;
    private const float NewPlantStartSize = 0.05f;

    // Dying: the healthy plant sags and leans over, then the dead model settles into place.
    private const float WiltDuration = 1.2f;
    private const float DeadSettleDuration = 0.5f;
    private const float WiltLeanDegrees = 12f;
    private static readonly Vector3 WiltSquash = new Vector3(1.1f, 0.7f, 1.1f);

    // Seconds between label text updates.
    private const float LabelRefreshInterval = 0.25f;

    private static readonly Color NormalLabelColour = Color.white;
    private static readonly Color WarningLabelColour = new Color(1f, 0.45f, 0.4f);

    private PlantState state;
    private PlantCareRules rules;
    // The stage and condition this object's model shows. The state may run ahead of it,
    // for example after time away, and the model then catches up one animation at a time.
    private int shownStage;
    private bool showsDeadModel;
    private bool isChangingModel;
    private TextMesh label;
    private float nextLabelRefreshTime;
    private Camera mainCamera;

    /// <summary>The data this plant object displays.</summary>
    public PlantState State => state;

    private enum ModelChange { Grow, Wilt, ClearToEmptyPot }

    /// <summary>
    /// Turns a stage prefab instance into a live plant that shows the given state.
    /// </summary>
    public static PlantGrowth AttachTo(GameObject plantObject, PlantState plantState,
        int shownStage, bool showsDeadModel)
    {
        // Only growing plants can be dragged. Fully grown and dead plants are tapped instead.
        bool canBeDragged = !showsDeadModel && shownStage < PlantState.FinalStage;
        if (canBeDragged && plantObject.GetComponent<GrabObject>() == null)
            plantObject.AddComponent<GrabObject>();

        // A planted pot slides along the floor and settles back onto it when let go,
        // just like the empty pot, so it never floats in the air.
        GrabObject grabObject = plantObject.GetComponent<GrabObject>();
        if (grabObject != null)
            grabObject.SnapToFloorWhenDropped = true;

        // Keep the pot on the floor as AR fine-tunes where the floor is.
        if (plantObject.GetComponent<StayOnARFloor>() == null)
            plantObject.AddComponent<StayOnARFloor>();

        PlantGrowth plant = plantObject.AddComponent<PlantGrowth>();
        plant.state = plantState;
        plant.rules = GardenManager.Instance.GetRules(plantState.species);
        plant.shownStage = shownStage;
        plant.showsDeadModel = showsDeadModel;
        plant.CreateLabel();
        plant.UpdateLabel();
        return plant;
    }

    private void Update()
    {
        if (state == null || isChangingModel)
            return;

        if (ModelIsBehindState())
        {
            StartNextModelChange();
            return;
        }

        // The countdown shows whole seconds, so a few refreshes a second look the same as every
        // frame but build far fewer strings (which phones must later clean up, causing stutters).
        if (Time.unscaledTime >= nextLabelRefreshTime)
        {
            nextLabelRefreshTime = Time.unscaledTime + LabelRefreshInterval;
            UpdateLabel();
        }

        HandleTap();
    }

    private void LateUpdate()
    {
        if (label == null)
            return;

        if (mainCamera == null)
            mainCamera = Camera.main;
        PlantGrowthTimerVisual.FaceCamera(label.transform, mainCamera);
    }

    // ---------- Care items ----------

    /// <summary>Checks a supply without refilling the plant before its pour animation.</summary>
    public bool CanApplyCare(GameObject item)
    {
        CareSupply supply = FindCareSupply(item);
        if (supply == null)
            return false;

        // Water is free, but fertiliser has to be bought in the shop first.
        if (supply.SupplyType == CareSupplyType.Fertiliser && !PlayerProfile.Instance.HasFertiliser)
        {
            Debug.Log("No fertiliser left. Buy more in the shop.", this);
            return false;
        }

        return state != null
            && state.IsGrowing
            && !isChangingModel
            && !ModelIsBehindState();
    }

    /// <summary>
    /// Refills the matching reserve after a watering can or fertiliser has finished pouring.
    /// Returns true for a recognised item so the pot can consume it.
    /// </summary>
    public bool ApplyCare(GameObject item)
    {
        CareSupply supply = FindCareSupply(item);
        if (supply == null || state == null || state.isDead)
            return false;

        // Take the fertiliser from the player's inventory only once it has actually been poured.
        bool canRefill = supply.SupplyType != CareSupplyType.Fertiliser
            || PlayerProfile.Instance.TryUseFertiliser();
        if (canRefill)
            state.Refill(supply.SupplyType);
        UpdateLabel();
        // Save straight away so the refill is not lost if the app is closed.
        if (GardenManager.Instance != null)
            GardenManager.Instance.SaveGarden();
        return true;
    }

    /// <summary>Pauses or resumes the plant during a care supply animation.</summary>
    public void SetCareAnimationInProgress(bool isInProgress)
    {
        if (state != null)
            state.isPaused = isInProgress;

        // Keep the label clear of the supply and its particles while they pour.
        SetLabelVisible(!isInProgress);
        if (!isInProgress)
            UpdateLabel();
    }

    /// <summary>Returns the world position used to center a supply above this plant's pot.</summary>
    public Vector3 CarePourTargetPosition => transform.TransformPoint(GardenManager.Instance.TimerLocalPosition);

    /// <summary>Returns the pot mesh bounds so pouring particles can stop at the soil height.</summary>
    public Bounds CarePotBounds
    {
        get
        {
            Collider potCollider = GetComponent<Collider>();
            if (potCollider != null && !potCollider.isTrigger)
                return potCollider.bounds;

            Renderer potRenderer = GetComponent<Renderer>();
            if (potRenderer != null)
                return potRenderer.bounds;

            // No collider or mesh to measure, so guess a pot-sized box at the AR size.
            float arScale = PlayerDataSettings.Current.ArObjectScale;
            return new Bounds(transform.position + Vector3.up * 0.4f * arScale, Vector3.one * 0.8f * arScale);
        }
    }

    /// <summary>Finds the care marker on the supplied object or one of its children.</summary>
    private static CareSupply FindCareSupply(GameObject item)
    {
        if (item == null)
            return null;

        // Read the supply type from its component so renamed and copied objects still work.
        CareSupply supply = item.GetComponentInParent<CareSupply>();
        return supply != null ? supply : item.GetComponentInChildren<CareSupply>();
    }

    // ---------- Label ----------

    private void CreateLabel()
    {
        // The label is a child so it moves with this plant as it is dragged.
        GameObject labelObject = new GameObject("Plant Growth Timer");
        labelObject.transform.SetParent(transform, false);
        labelObject.transform.localPosition = GardenManager.Instance.TimerLocalPosition;
        labelObject.transform.localRotation = GardenManager.Instance.TimerLocalRotation;
        PlantGrowthTimerVisual.KeepWorldScaleIndependentOfParent(labelObject.transform);
        // The pot was shrunk to the AR size, so shrink the text by the same amount to keep it in proportion.
        labelObject.transform.localScale *= PlayerDataSettings.Current.ArObjectScale;

        label = labelObject.AddComponent<TextMesh>();
        PlantGrowthTimerVisual.Configure(label);
    }

    private void UpdateLabel()
    {
        if (label == null)
            return;

        string text = BuildLabelText(out bool isWarning);
        // Only change the text when it differs, because rebuilding text has a small cost.
        if (label.text != text)
            label.text = text;
        label.color = isWarning ? WarningLabelColour : NormalLabelColour;
    }

    private string BuildLabelText(out bool isWarning)
    {
        isWarning = false;

        if (showsDeadModel)
            return "Dead\nTap to clear pot";

        if (shownStage >= PlantState.FinalStage)
            return "Fully grown\nTap to harvest";

        // Growth is paused without water: show how long until the plant dies.
        if (state.NeedsCare)
        {
            isWarning = true;
            return $"Needs Water\nDies in {FormatTime(state.SecondsUntilDeath(rules))}";
        }

        string countdown = $"Next stage\n{FormatTime(state.SecondsUntilNextStage(rules))}";
        // Let the player see the fertiliser is working; the countdown above already includes the boost.
        return state.IsFertilised
            ? $"{countdown}\nFertilised x{rules.fertiliserGrowthMultiplier:0.#}"
            : countdown;
    }

    private static string FormatTime(float seconds)
    {
        TimeSpan remaining = TimeSpan.FromSeconds(Mathf.CeilToInt(seconds));
        return remaining.TotalDays >= 1
            ? $"{(int)remaining.TotalDays}d {remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}"
            : $"{remaining.Hours:00}:{remaining.Minutes:00}:{remaining.Seconds:00}";
    }

    private void SetLabelVisible(bool isVisible)
    {
        if (label != null)
            label.GetComponent<MeshRenderer>().enabled = isVisible;
    }

    // ---------- Tapping: harvest or clear ----------

    private void HandleTap()
    {
        bool canHarvest = !showsDeadModel && shownStage >= PlantState.FinalStage;
        if (!canHarvest && !showsDeadModel)
            return;

        if (mainCamera == null)
            mainCamera = Camera.main;
        if (mainCamera == null || !PointerInput.PressedThisFrame(out Vector2 screenPosition))
            return;

        // A tap on a UI button must not also harvest or clear the plant behind it.
        if (PointerInput.IsOverUI(screenPosition))
            return;

        // Plant models may not have colliders, so check their visible bounds instead.
        if (!RayHitsPlantModel(mainCamera.ScreenPointToRay(screenPosition)))
            return;

        if (canHarvest)
            Harvest();
        else
            ClearDeadPlant();
    }

    private void Harvest()
    {
        // Counts the full grow on the player's account and rolls the random produce to sell.
        PlayerProfile.Instance.RecordHarvest(state.species, hadCarefulCare: !state.ranOutOfWater);
        if (GardenManager.Instance != null)
            GardenManager.Instance.RemovePlant(state);
        // Harvesting removes the complete pot and plant object.
        Destroy(gameObject);
    }

    /// <summary>Sinks the dead plant into the soil, leaving an empty pot ready for a new seed.</summary>
    private void ClearDeadPlant()
    {
        GameObject emptyPotPrefab = GardenManager.Instance != null ? GardenManager.Instance.BasePotPrefab : null;
        if (emptyPotPrefab == null)
            return;

        ChangeModel(emptyPotPrefab, ModelChange.ClearToEmptyPot, shownStage, false);
    }

    private bool RayHitsPlantModel(Ray ray)
    {
        foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == transform || !renderer.enabled || renderer.GetComponent<TextMesh>() != null)
                continue;

            if (renderer.bounds.IntersectRay(ray))
                return true;
        }

        return false;
    }

    // ---------- Changing models ----------

    /// <summary>True when the state has moved on and the model needs to catch up.</summary>
    private bool ModelIsBehindState()
    {
        return shownStage < state.stage || (state.isDead && !showsDeadModel);
    }

    /// <summary>
    /// Plays the next single step towards the state: grow one stage, or wilt if it has died.
    /// After time away a plant may need several steps; each new model starts the next one.
    /// </summary>
    private void StartNextModelChange()
    {
        GardenManager garden = GardenManager.Instance;
        if (garden == null)
            return;

        if (shownStage < state.stage)
        {
            int nextStage = shownStage + 1;
            GameObject nextPrefab = garden.GetStagePrefab(state.species, nextStage, false);
            if (nextPrefab != null)
                ChangeModel(nextPrefab, ModelChange.Grow, nextStage, false);
            else
                SkipMissingModel(nextStage, false);
            return;
        }

        GameObject deadPrefab = garden.GetStagePrefab(state.species, shownStage, true);
        if (deadPrefab != null)
            ChangeModel(deadPrefab, ModelChange.Wilt, shownStage, true);
        else
            SkipMissingModel(shownStage, true);
    }

    /// <summary>Keeps the current model when a prefab slot is empty, so the game does not get stuck.</summary>
    private void SkipMissingModel(int stage, bool dead)
    {
        Debug.LogWarning($"No {(dead ? "dead " : "")}prefab is assigned for {state.species} stage {stage} " +
                         "on the Base_Pot prefab. Keeping the current model.", this);
        shownStage = stage;
        showsDeadModel = dead;
        UpdateLabel();
    }

    /// <summary>
    /// Creates the replacement model in the same place, animates between the two,
    /// then removes this one.
    /// </summary>
    private void ChangeModel(GameObject nextPrefab, ModelChange change, int nextShownStage, bool nextShowsDead)
    {
        isChangingModel = true;

        // Replace this model in the same place and keep the pot's current scale.
        Transform current = transform;
        GameObject next = Instantiate(nextPrefab, current.parent, false);
        next.transform.localPosition = current.localPosition;
        next.transform.localRotation = current.localRotation;
        next.transform.localScale = current.localScale;
        next.transform.SetSiblingIndex(current.GetSiblingIndex());

        // Clearing a dead plant: the new empty pot already exists, so stop counting the dead plant now.
        // Otherwise the same pot would count twice during the animation. Its state is not needed for the animation.
        if (change == ModelChange.ClearToEmptyPot && GardenManager.Instance != null)
            GardenManager.Instance.RemovePlant(state);

        VisualRootPose[] oldVisuals = FindPlantVisualRoots(current);
        VisualRootPose[] newVisuals = FindPlantVisualRoots(next.transform);
        HideOldPotAndInteractions();

        IEnumerator animation;
        if (change == ModelChange.Wilt)
            animation = AnimateWilt(oldVisuals, newVisuals);
        else
            animation = AnimateSinkAndSprout(oldVisuals, newVisuals);

        if (change == ModelChange.Grow)
            GameSounds.PlayLevelUp();

        StartCoroutine(PlayThenFinish(animation, next, change, nextShownStage, nextShowsDead));
    }

    private IEnumerator PlayThenFinish(IEnumerator animation, GameObject next,
        ModelChange change, int nextShownStage, bool nextShowsDead)
    {
        yield return animation;

        // A cleared pot was already removed from the garden in ChangeModel. The new empty pot has its
        // own Base Pot Seed Planter, so it is ready for a seed.
        if (change != ModelChange.ClearToEmptyPot)
            AttachTo(next, state, nextShownStage, nextShowsDead);

        Destroy(gameObject);
    }

    /// <summary>
    /// Finds the top-level plant model objects directly under a pot, leaving out the pot itself,
    /// its seed trigger and the label. Shared with BasePotSeedPlanter, which animates the first sprout.
    /// </summary>
    public static List<Transform> FindModelRoots(Transform potRoot)
    {
        List<Transform> modelRoots = new List<Transform>();
        foreach (Renderer renderer in potRoot.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.transform == potRoot || renderer.GetComponent<TextMesh>() != null)
                continue;

            // Climb up to the child that sits directly under the pot.
            Transform modelRoot = renderer.transform;
            while (modelRoot.parent != null && modelRoot.parent != potRoot)
                modelRoot = modelRoot.parent;

            if (modelRoot.parent != potRoot
                || modelRoot.GetComponentInChildren<PotObjectDetector>(true) != null
                || modelRoot.GetComponentInChildren<TextMesh>(true) != null
                || modelRoots.Contains(modelRoot))
                continue;

            modelRoots.Add(modelRoot);
        }

        return modelRoots;
    }

    /// <summary>Records where each plant model starts, so the swap animation can move it from there.</summary>
    private static VisualRootPose[] FindPlantVisualRoots(Transform stageRoot)
    {
        List<Transform> visualRoots = FindModelRoots(stageRoot);
        VisualRootPose[] poses = new VisualRootPose[visualRoots.Count];
        for (int i = 0; i < visualRoots.Count; i++)
            poses[i] = new VisualRootPose(visualRoots[i]);

        return poses;
    }

    /// <summary>
    /// Hides the old pot's duplicate mesh and stops its colliders during the swap.
    /// </summary>
    private void HideOldPotAndInteractions()
    {
        foreach (Renderer renderer in GetComponents<Renderer>())
            renderer.enabled = false;

        foreach (Collider collider in GetComponentsInChildren<Collider>(true))
            collider.enabled = false;

        foreach (PotObjectDetector detector in GetComponentsInChildren<PotObjectDetector>(true))
            detector.enabled = false;

        GrabObject grabObject = GetComponent<GrabObject>();
        if (grabObject != null)
            grabObject.enabled = false;

        SetLabelVisible(false);
    }

    /// <summary>
    /// Sinks the old plant first, then grows the next model from the soil.
    /// Used for growing a stage and for clearing a dead plant (the empty pot has no new model).
    /// </summary>
    private IEnumerator AnimateSinkAndSprout(VisualRootPose[] oldVisuals, VisualRootPose[] newVisuals)
    {
        // Start the new model small and below the soil so it is hidden on the first frame.
        foreach (VisualRootPose visual in newVisuals)
        {
            visual.transform.localPosition = visual.localPosition + Vector3.down * PlantSinkDistance;
            visual.transform.localScale = visual.localScale * NewPlantStartSize;
        }

        float animationTime = 0f;
        float totalDuration = OldPlantSinkDuration + (newVisuals.Length > 0 ? NewPlantSproutDuration : 0f);

        while (animationTime < totalDuration)
        {
            animationTime += Time.deltaTime;

            float sinkProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01(animationTime / OldPlantSinkDuration));
            foreach (VisualRootPose visual in oldVisuals)
            {
                visual.transform.localPosition = visual.localPosition
                    + Vector3.down * PlantSinkDistance * sinkProgress;
                visual.transform.localScale = Vector3.Lerp(visual.localScale, Vector3.zero, sinkProgress);
            }

            float sproutProgress = Mathf.SmoothStep(0f, 1f,
                Mathf.Clamp01((animationTime - OldPlantSinkDuration) / NewPlantSproutDuration));
            foreach (VisualRootPose visual in newVisuals)
            {
                visual.transform.localPosition = visual.localPosition
                    + Vector3.down * PlantSinkDistance * (1f - sproutProgress);
                visual.transform.localScale = visual.localScale * (NewPlantStartSize
                    + (1f - NewPlantStartSize) * sproutProgress);
            }

            yield return null;
        }

        foreach (VisualRootPose visual in newVisuals)
            visual.ResetToStartPose();
    }

    /// <summary>
    /// The healthy plant sags and leans over, then the dead model takes its place
    /// in the same sagging pose and settles into its own shape.
    /// </summary>
    private IEnumerator AnimateWilt(VisualRootPose[] healthyVisuals, VisualRootPose[] deadVisuals)
    {
        // Keep the dead model hidden until the healthy plant has finished sagging.
        foreach (VisualRootPose visual in deadVisuals)
            visual.transform.localScale = Vector3.zero;

        float elapsed = 0f;
        while (elapsed < WiltDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / WiltDuration));
            foreach (VisualRootPose visual in healthyVisuals)
                visual.ApplyWilt(progress);
            yield return null;
        }

        // Swap: hide the healthy plant and show the dead one in the same sagged pose.
        foreach (VisualRootPose visual in healthyVisuals)
            visual.transform.localScale = Vector3.zero;

        elapsed = 0f;
        while (elapsed < DeadSettleDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / DeadSettleDuration));
            foreach (VisualRootPose visual in deadVisuals)
                visual.ApplyWilt(1f - progress);
            yield return null;
        }

        foreach (VisualRootPose visual in deadVisuals)
            visual.ResetToStartPose();
    }

    /// <summary>Stores a plant model's original pose so animations can return to it.</summary>
    private readonly struct VisualRootPose
    {
        public readonly Transform transform;
        public readonly Vector3 localPosition;
        public readonly Quaternion localRotation;
        public readonly Vector3 localScale;

        public VisualRootPose(Transform visualTransform)
        {
            transform = visualTransform;
            localPosition = visualTransform.localPosition;
            localRotation = visualTransform.localRotation;
            localScale = visualTransform.localScale;
        }

        /// <summary>Squashes and leans the model. 0 = normal pose, 1 = fully sagged.</summary>
        public void ApplyWilt(float amount)
        {
            transform.localScale = Vector3.Scale(localScale, Vector3.Lerp(Vector3.one, WiltSquash, amount));
            transform.localRotation = localRotation * Quaternion.Euler(WiltLeanDegrees * amount, 0f, 0f);
        }

        public void ResetToStartPose()
        {
            transform.localPosition = localPosition;
            transform.localRotation = localRotation;
            transform.localScale = localScale;
        }
    }
}
