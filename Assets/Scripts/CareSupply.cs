using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Lists the two kinds of supplies that can refill a plant.</summary>
public enum CareSupplyType
{
    Water,
    Fertiliser
}

/// <summary>
/// Identifies whether a supply refills water or fertiliser and animates it when used.
/// Add this component to the watering-can and fertiliser prefabs.
/// </summary>
public class CareSupply : MonoBehaviour
{
    private const float MoveToPotDuration = 0.4f;
    private const float TiltDuration = 0.35f;
    private const float PourDuration = 2f;
    private const float ShrinkDuration = 0.4f;
    // Material in Assets/Resources that makes sure the particle shader is included in builds.
    private const string ParticleMaterialResourcePath = "CareSupplyParticle";

    [Header("Supply type")]
    [Tooltip("Choose which plant reserve this supply refills.")]
    [SerializeField] private CareSupplyType supplyType;

    [Header("Pour point")]
    [Tooltip("The child position that should stay centered over the pot while the supply tilts.")]
    [SerializeField] private Transform pourFromPosition;
    [Tooltip("Offset from the plant timer where this supply moves before pouring, as seen from a camera " +
             "facing +Z (like the TestingScene). In AR it turns to match the player's view. " +
             "Raise Y to give the stream more room to fall.")]
    [SerializeField] private Vector3 pourTargetOffset;

    [Header("Water particle settings")]
    [Tooltip("How many water droplets are emitted each second.")]
    [SerializeField, Min(0f)] private float waterEmissionRate = 90f;
    [Tooltip("How wide the water stream spreads from the red arrow on the pour point.")]
    [SerializeField, Range(0f, 90f)] private float waterConeAngle = 18f;
    [Tooltip("Initial speed of each water droplet.")]
    [SerializeField, Min(0f)] private float waterStartSpeed = 1.8f;
    [Tooltip("How long each water droplet lives before it disappears.")]
    [SerializeField, Min(0.01f)] private float waterLifetime = 2.2f;
    [Tooltip("How strongly gravity pulls the water droplets down.")]
    [SerializeField, Min(0f)] private float waterGravity = 1.7f;
    [Tooltip("Scales the water droplet mesh without changing its shape.")]
    [SerializeField, Min(0.01f)] private float waterSizeMultiplier = 1f;

    [Header("Fertilizer particle settings")]
    [Tooltip("How many fertilizer balls are emitted each second.")]
    [SerializeField, Min(0f)] private float fertilizerEmissionRate = 18f;
    [Tooltip("How wide the fertilizer stream spreads from the red arrow on the pour point.")]
    [SerializeField, Range(0f, 90f)] private float fertilizerConeAngle = 12f;
    [Tooltip("Initial speed of each fertilizer ball.")]
    [SerializeField, Min(0f)] private float fertilizerStartSpeed = 0.9f;
    [Tooltip("How long each fertilizer ball lives before it disappears.")]
    [SerializeField, Min(0.01f)] private float fertilizerLifetime = 1.6f;
    [Tooltip("How strongly gravity pulls the fertilizer balls down.")]
    [SerializeField, Min(0f)] private float fertilizerGravity = 2f;
    [Tooltip("Scales the fertilizer ball mesh.")]
    [SerializeField, Min(0.01f)] private float fertilizerSizeMultiplier = 1f;

    private bool useAnimationStarted;
    private ParticleSystem pouringParticles;
    private Transform temporaryPivot;
    private static Mesh waterDropMesh;
    private static Mesh fertiliserBallMesh;
    private static Material waterParticleMaterial;
    private static Material fertiliserParticleMaterial;
    private ParticleSystem.Particle[] particleBuffer = new ParticleSystem.Particle[100];
    private Bounds potBoundsForParticles;

    // How far the spawn button turned this supply to face the player. Objects placed by hand
    // in a scene keep no turn, so they behave exactly as they did in the TestingScene.
    private Quaternion playerFacingTurn = Quaternion.identity;

    public CareSupplyType SupplyType => supplyType;

    /// <summary>Records how far this supply was turned to face the player when it was spawned.</summary>
    public void SetPlayerFacingTurn(Quaternion turn)
    {
        playerFacingTurn = turn;
    }
    public bool IsBeingUsed => useAnimationStarted;

    /// <summary>Returns the prefab name used by the image tracker for this supply.</summary>
    public string TrackedPrefabName => supplyType == CareSupplyType.Water
        ? "WateringCan"
        : "Fertilizer";

    /// <summary>
    /// Moves the pour point over the plant, pours particles, then shrinks the used supply.
    /// </summary>
    public bool BeginUse(Vector3 potTargetPosition, Bounds potBounds, Action onFinished)
    {
        if (useAnimationStarted)
            return false;

        useAnimationStarted = true;
        pourFromPosition = FindPourPoint();
        potBoundsForParticles = potBounds;

        // Disable grabbing and colliders so the player cannot interrupt the animation.
        GrabObject grabObject = GetComponent<GrabObject>();
        if (grabObject != null)
            grabObject.enabled = false;
        foreach (Collider supplyCollider in GetComponentsInChildren<Collider>(true))
            supplyCollider.enabled = false;

        StartCoroutine(AnimateUse(potTargetPosition, onFinished));
        return true;
    }

    /// <summary>Finds the configured pour point, or creates a safe fallback if it is missing.</summary>
    private Transform FindPourPoint()
    {
        if (pourFromPosition != null)
            return pourFromPosition;

        string pointName = supplyType == CareSupplyType.Water
            ? "Watering Can Nozzle Pos"
            : "Fertilizer Pour From Pos";
        pourFromPosition = transform.Find(pointName);

        if (pourFromPosition == null)
        {
            Debug.LogWarning($"{name} has no '{pointName}' child. Using its center as the pour point.", this);
            GameObject fallbackPoint = new GameObject(pointName);
            pourFromPosition = fallbackPoint.transform;
            pourFromPosition.SetParent(transform, false);
        }

        return pourFromPosition;
    }

    /// <summary>Runs the movement, pour, return, and shrink steps in order.</summary>
    private IEnumerator AnimateUse(Vector3 potTargetPosition, Action onFinished)
    {
        Vector3 initialPourPosition = pourFromPosition.position;
        Quaternion initialRotation = transform.rotation;

        // This temporary parent acts as a pivot placed exactly at the pour point.
        GameObject pivotObject = new GameObject("Care Supply Pour Pivot");
        temporaryPivot = pivotObject.transform;
        temporaryPivot.position = initialPourPosition;
        temporaryPivot.rotation = initialRotation;
        transform.SetParent(temporaryPivot, true);

        Vector3 initialScale = transform.localScale;
        pouringParticles = CreatePourParticles();

        // Move the marked pour point to the timer plus this supply's adjustable offset.
        // The offset was tuned in the TestingScene with the camera facing +Z. When spawned in AR,
        // the supply is turned to face the player, so the offset turns by the same amount.
        // The offset is in metres at prefab size, so shrink it to the AR size like the pot and supply.
        Vector3 pourTargetPosition = potTargetPosition
            + playerFacingTurn * (pourTargetOffset * PlayerDataSettings.Current.ArObjectScale);
        yield return MovePivot(initialPourPosition, pourTargetPosition);

        Quaternion tiltedRotation = initialRotation * (supplyType == CareSupplyType.Water
            ? Quaternion.Euler(0f, 0f, -45f)
            : Quaternion.Euler(0f, 45f, 0f));
        yield return RotatePivot(initialRotation, tiltedRotation);

        // Let particles fall toward the soil for two seconds while the supply is tilted.
        pouringParticles.gameObject.SetActive(true);
        pouringParticles.Play();
        // The water or fertiliser sound plays for exactly as long as the particles pour.
        AudioSource pourSound = GameSounds.StartPouring(supplyType, gameObject);
        float pourTime = 0f;
        while (pourTime < PourDuration)
        {
            pourTime += Time.deltaTime;
            RemoveParticlesAtPot();
            yield return null;
        }
        pouringParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        if (pourSound != null)
            Destroy(pourSound);

        // Return the supply upright while keeping its pour point fixed over the pot.
        yield return RotatePivot(tiltedRotation, initialRotation);

        // Shrink toward the pour point after the supply has finished pouring.
        GameSounds.PlayPop();
        float shrinkTime = 0f;
        while (shrinkTime < ShrinkDuration)
        {
            shrinkTime += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(shrinkTime / ShrinkDuration));
            transform.localScale = Vector3.Lerp(initialScale, Vector3.zero, progress);
            yield return null;
        }

        // Remove the temporary pivot before the caller updates the plant and destroys the item.
        transform.SetParent(null, true);
        Destroy(temporaryPivot.gameObject);
        onFinished?.Invoke();
    }

    /// <summary>Smoothly moves the pivot while keeping the supply attached to it.</summary>
    private IEnumerator MovePivot(Vector3 startPosition, Vector3 endPosition)
    {
        float elapsed = 0f;
        while (elapsed < MoveToPotDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / MoveToPotDuration));
            temporaryPivot.position = Vector3.Lerp(startPosition, endPosition, progress);
            yield return null;
        }

        temporaryPivot.position = endPosition;
    }

    /// <summary>Smoothly tilts the supply around its fixed pour point.</summary>
    private IEnumerator RotatePivot(Quaternion startRotation, Quaternion endRotation)
    {
        float elapsed = 0f;
        while (elapsed < TiltDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / TiltDuration));
            temporaryPivot.rotation = Quaternion.Slerp(startRotation, endRotation, progress);
            yield return null;
        }

        temporaryPivot.rotation = endRotation;
    }

    /// <summary>Creates falling droplets or fertiliser balls at the prefab's pour point.</summary>
    private ParticleSystem CreatePourParticles()
    {
        GameObject particleObject = new GameObject(supplyType == CareSupplyType.Water
            ? "Water Pour Particles"
            : "Fertiliser Pour Particles");
        particleObject.transform.SetParent(pourFromPosition, false);
        particleObject.transform.localPosition = Vector3.zero;

        // Empty marker objects can have different scales, so keep both particle shapes round.
        Vector3 markerScale = pourFromPosition.lossyScale;
        particleObject.transform.localScale = new Vector3(
            InverseScale(markerScale.x),
            InverseScale(markerScale.y),
            InverseScale(markerScale.z));

        // Aim particles from the nozzle toward the ground; gravity carries them into the soil.
        // The marker's red local axis points out of the nozzle; gravity bends the stream afterward.
        particleObject.transform.localRotation = Quaternion.FromToRotation(Vector3.up, Vector3.right);

        ParticleSystem particles = particleObject.AddComponent<ParticleSystem>();
        // A new Particle System starts playing straight away, and Unity refuses to change its
        // duration while it plays. Stop it first so the settings below can be applied.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        // Particle settings are in metres at prefab size. Shrinking size, speed and gravity by the same
        // amount makes the stream follow the same path, just smaller, so it still lands in the smaller pot.
        float arScale = PlayerDataSettings.Current.ArObjectScale;

        ParticleSystem.MainModule main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = PourDuration;
        main.startLifetime = supplyType == CareSupplyType.Water ? waterLifetime : fertilizerLifetime;
        main.startSpeed = (supplyType == CareSupplyType.Water ? waterStartSpeed : fertilizerStartSpeed) * arScale;
        main.startSize3D = true;
        float sizeMultiplier = (supplyType == CareSupplyType.Water ? waterSizeMultiplier : fertilizerSizeMultiplier) * arScale;
        main.startSizeX = (supplyType == CareSupplyType.Water ? 0.022f : 0.055f) * sizeMultiplier;
        main.startSizeY = (supplyType == CareSupplyType.Water ? 0.042f : 0.055f) * sizeMultiplier;
        main.startSizeZ = (supplyType == CareSupplyType.Water ? 0.022f : 0.055f) * sizeMultiplier;
        main.startColor = supplyType == CareSupplyType.Water
            ? new Color(0.45f, 0.78f, 1f, 0.9f)
            : new Color(0.42f, 0.22f, 0.08f, 1f);
        main.gravityModifier = (supplyType == CareSupplyType.Water ? waterGravity : fertilizerGravity) * arScale;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 100;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = supplyType == CareSupplyType.Water ? waterEmissionRate : fertilizerEmissionRate;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = supplyType == CareSupplyType.Water ? waterConeAngle : fertilizerConeAngle;
        shape.radius = (supplyType == CareSupplyType.Water ? 0.012f : 0.008f) * arScale;
        shape.radiusThickness = 1f;

        // Kill particles on contact with the pot mesh so they do not fall through the scene.
        ParticleSystem.CollisionModule collision = particles.collision;
        collision.enabled = true;
        collision.type = ParticleSystemCollisionType.World;
        collision.mode = ParticleSystemCollisionMode.Collision3D;
        // Medium is accurate enough for small drops and much cheaper on phones than High.
        collision.quality = ParticleSystemCollisionQuality.Medium;
        collision.bounce = 0f;
        collision.dampen = 1f;
        collision.lifetimeLoss = 1f;
        collision.collidesWith = Physics.DefaultRaycastLayers;
        collision.enableDynamicColliders = true;
        collision.maxCollisionShapes = 16;

        ParticleSystemRenderer particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Mesh;
        particleRenderer.mesh = supplyType == CareSupplyType.Water
            ? GetWaterDropMesh()
            : GetFertiliserBallMesh();
        particleRenderer.sharedMaterial = GetParticleMaterial();
        particleRenderer.shadowCastingMode = ShadowCastingMode.Off;
        particleRenderer.receiveShadows = false;

        // A new Particle System can start emitting as soon as it is added, so clear and
        // deactivate it until the supply has completed its tilt animation.
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        particleObject.SetActive(false);

        return particles;
    }

    /// <summary>Removes droplets and pellets when they reach the top of the pot.</summary>
    private void RemoveParticlesAtPot()
    {
        int particleCount = pouringParticles.GetParticles(particleBuffer);
        float soilHeight = potBoundsForParticles.max.y;
        Vector3 potCenter = potBoundsForParticles.center;
        Vector3 potExtents = potBoundsForParticles.extents;
        // Particles that miss the pot are removed a little above the soil, scaled to the AR size.
        float missedPotMargin = 0.15f * PlayerDataSettings.Current.ArObjectScale;

        for (int i = 0; i < particleCount; i++)
        {
            Vector3 particlePosition = particleBuffer[i].position;
            bool insidePotFootprint = Mathf.Abs(particlePosition.x - potCenter.x) <= potExtents.x
                && Mathf.Abs(particlePosition.z - potCenter.z) <= potExtents.z;
            bool touchedSoilHeight = particlePosition.y <= soilHeight;
            bool fellOutsidePot = !insidePotFootprint && particlePosition.y <= soilHeight + missedPotMargin;

            if (touchedSoilHeight || fellOutsidePot)
            {
                // Remove the particle from this frame's list instead of letting it fall below the pot.
                particleBuffer[i] = particleBuffer[particleCount - 1];
                particleCount--;
                i--;
            }
        }

        pouringParticles.SetParticles(particleBuffer, particleCount);
    }

    /// <summary>Uses the URP particle shader so droplets and pellets render with their real colors.</summary>
    private Material GetParticleMaterial()
    {
        Material cachedMaterial = supplyType == CareSupplyType.Water
            ? waterParticleMaterial
            : fertiliserParticleMaterial;
        if (cachedMaterial != null)
            return cachedMaterial;

        // Copy the material in Assets/Resources. Because that asset uses the URP particle shader,
        // Unity includes the shader in phone builds. Shader.Find alone only works in the Editor,
        // since builds leave out shaders that no material uses.
        Material template = Resources.Load<Material>(ParticleMaterialResourcePath);
        Shader particleShader = template != null
            ? template.shader
            : Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (particleShader == null)
        {
            Debug.LogError($"The URP Particles/Unlit shader could not be found. Make sure " +
                           $"Assets/Resources/{ParticleMaterialResourcePath}.mat exists.", this);
            return null;
        }

        cachedMaterial = new Material(particleShader)
        {
            name = supplyType == CareSupplyType.Water
                ? "Water Droplet Particle Material"
                : "Fertiliser Pellet Particle Material",
            hideFlags = HideFlags.HideAndDontSave,
            renderQueue = (int)RenderQueue.Transparent
        };
        cachedMaterial.SetFloat("_Surface", 1f);
        cachedMaterial.SetFloat("_Blend", 0f);
        cachedMaterial.SetFloat("_ZWrite", 0f);
        cachedMaterial.SetColor("_BaseColor", Color.white);
        cachedMaterial.SetColor("_Color", Color.white);
        cachedMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");

        if (supplyType == CareSupplyType.Water)
            waterParticleMaterial = cachedMaterial;
        else
            fertiliserParticleMaterial = cachedMaterial;

        return cachedMaterial;
    }

    /// <summary>Returns a safe inverse scale so a zero-scale marker cannot break particles.</summary>
    private static float InverseScale(float scale)
    {
        return 1f / Mathf.Max(0.0001f, Mathf.Abs(scale));
    }

    /// <summary>Builds a small rounded teardrop mesh for the water particles.</summary>
    private static Mesh GetWaterDropMesh()
    {
        if (waterDropMesh == null)
            waterDropMesh = CreateParticleMesh(
                new[] { -0.5f, -0.4f, -0.2f, 0f, 0.2f, 0.4f, 0.5f },
                new[] { 0f, 0.25f, 0.4f, 0.43f, 0.34f, 0.18f, 0f },
                "Water Droplet Mesh");

        return waterDropMesh;
    }

    /// <summary>Builds a round mesh for the brown fertiliser particles.</summary>
    private static Mesh GetFertiliserBallMesh()
    {
        if (fertiliserBallMesh == null)
            fertiliserBallMesh = CreateParticleMesh(
                new[] { -0.5f, -0.35f, 0f, 0.35f, 0.5f },
                new[] { 0f, 0.36f, 0.5f, 0.36f, 0f },
                "Fertiliser Ball Mesh");

        return fertiliserBallMesh;
    }

    /// <summary>Builds a simple smooth mesh by connecting rings around its vertical axis.</summary>
    private static Mesh CreateParticleMesh(float[] heights, float[] radii, string meshName)
    {
        const int segmentsPerRing = 12;
        Vector3[] vertices = new Vector3[heights.Length * segmentsPerRing];
        int[] triangles = new int[(heights.Length - 1) * segmentsPerRing * 6];
        int vertexIndex = 0;
        int triangleIndex = 0;

        for (int ring = 0; ring < heights.Length; ring++)
        {
            for (int segment = 0; segment < segmentsPerRing; segment++)
            {
                float angle = segment * Mathf.PI * 2f / segmentsPerRing;
                vertices[vertexIndex++] = new Vector3(
                    Mathf.Cos(angle) * radii[ring], heights[ring], Mathf.Sin(angle) * radii[ring]);
            }
        }

        for (int ring = 0; ring < heights.Length - 1; ring++)
        {
            for (int segment = 0; segment < segmentsPerRing; segment++)
            {
                int nextSegment = (segment + 1) % segmentsPerRing;
                int first = ring * segmentsPerRing + segment;
                int next = ring * segmentsPerRing + nextSegment;
                int above = first + segmentsPerRing;
                int aboveNext = next + segmentsPerRing;

                triangles[triangleIndex++] = first;
                triangles[triangleIndex++] = above;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = next;
                triangles[triangleIndex++] = above;
                triangles[triangleIndex++] = aboveNext;
            }
        }

        Mesh mesh = new Mesh { name = meshName, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}
