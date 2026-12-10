using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Spawns a prefab on the floor in front of the AR camera, such as the pot, watering can or fertiliser.
/// The object is turned to face the same way as the camera and lowered so its base rests on the floor.
/// </summary>
public class SpawnObject : MonoBehaviour
{
    [Header("Object to spawn")]
    [Tooltip("The prefab that will be created when Spawn is called.")]
    public GameObject objectToSpawn;

    [Header("Spawn position")]
    [Tooltip("The camera used to decide where the object appears.")]
    public Transform arCamera;

    [Tooltip("If the camera is not aimed at the floor, the object appears this far in front of the camera, in metres.")]
    public float spawnDistance = 0.5f;

    [Tooltip("Furthest spot on the floor the player can aim at to spawn the object, in metres.")]
    [SerializeField, Min(0.1f)] private float maxAimDistance = 3f;

    [Tooltip("Used only before AR has found the floor: the floor is assumed to be this far below the camera, in metres.")]
    [SerializeField, Min(0f)] private float fallbackFloorBelowCamera = 1.2f;

    [Header("Spawn limit")]
    [Tooltip("How many objects from this button can exist at once.")]
    [SerializeField] private int maxSpawnedObjects = 3;
    [Tooltip("When the limit is reached, remove the oldest object to make room for a new one.")]
    [SerializeField] private bool allowDestroyAndRespawn = true;

    private List<GameObject> spawnedObjects = new List<GameObject>();

    private void Start()
    {
        // Start looking for the floor straight away so it is ready by the first button press.
        ARFloorFinder.EnsurePlaneDetection();
    }

    /// <summary>
    /// Creates the selected prefab on the floor in front of the camera.
    /// </summary>
    public void Spawn()
    {
        spawnedObjects.RemoveAll(obj => obj == null);

        // Watering cans are free, but fertiliser must be bought first. It is only taken from the
        // inventory once poured, so spawning one to look at costs nothing.
        CareSupply prefabSupply = objectToSpawn.GetComponent<CareSupply>();
        if (prefabSupply != null && prefabSupply.SupplyType == CareSupplyType.Fertiliser
            && !PlayerProfile.Instance.HasFertiliser)
        {
            GameToast.Show("No fertiliser left. Buy more in the shop.");
            return;
        }

        // Pots come from the player's own pots: each one placed or planted uses one up until it is harvested.
        bool isPot = objectToSpawn.GetComponent<BasePotSeedPlanter>() != null;
        if (isPot && GardenPots.Available <= 0)
        {
            GameToast.Show("No pots left to place. Buy one in the shop, or harvest a plant to free its pot.");
            return;
        }

        if (spawnedObjects.Count >= maxSpawnedObjects && !MakeRoomForNewObject())
            return;

        Transform cameraTransform = FindMovingCamera();
        Vector3 floorPoint = ARFloorFinder.FindFloorPointInFront(
            cameraTransform, maxAimDistance, spawnDistance, fallbackFloorBelowCamera);

        // Keep the prefab's own rotation (for example the fertiliser is stood upright by its
        // prefab rotation), then turn it to face the way the camera faces. This shows the object
        // to the player exactly as the Editor camera (facing +Z) shows it in the TestingScene.
        Quaternion cameraTurn = ARFloorFinder.FacingSameWayAsCamera(cameraTransform);
        GameObject newObject = Instantiate(
            objectToSpawn,
            floorPoint,
            cameraTurn * objectToSpawn.transform.rotation
        );
        // Shrink it to the AR size before resting it on the floor, so the smaller model touches the floor.
        newObject.transform.localScale = objectToSpawn.transform.localScale * PlayerDataSettings.Current.ArObjectScale;
        ARFloorFinder.RestOnFloor(newObject, floorPoint.y);

        // Tell watering cans and fertiliser how far they were turned, so their pour lines up too.
        CareSupply supply = newObject.GetComponent<CareSupply>();
        if (supply != null)
            supply.SetPlayerFacingTurn(cameraTurn);

        spawnedObjects.Add(newObject);
        GameSounds.PlayPop();

        if (isPot)
            GardenPots.NotifyChanged();
    }

    /// <summary>
    /// Returns the camera that actually moves with the phone. The AR Camera Offset object looks like
    /// a camera in the Hierarchy but never moves or turns, so use the real camera underneath it.
    /// </summary>
    private Transform FindMovingCamera()
    {
        if (arCamera != null)
        {
            Camera cameraComponent = arCamera.GetComponentInChildren<Camera>();
            if (cameraComponent != null)
                return cameraComponent.transform;
        }

        return Camera.main.transform;
    }

    /// <summary>
    /// Removes the oldest object if allowed. Returns false when there is no room for another object.
    /// </summary>
    private bool MakeRoomForNewObject()
    {
        if (!allowDestroyAndRespawn)
        {
            GameToast.Show("That's as many as you can place at once.");
            return false;
        }

        GameObject oldestObject = spawnedObjects[0];

        // Never remove a watering can or fertiliser while it is pouring: the plant waits for the
        // pour to finish, and would stay paused forever if the item vanished part-way through.
        CareSupply supply = oldestObject.GetComponent<CareSupply>();
        if (supply != null && supply.IsBeingUsed)
        {
            GameToast.Show("Still pouring! Try again when it has finished.");
            return false;
        }

        spawnedObjects.RemoveAt(0);
        Destroy(oldestObject);
        return true;
    }

    public void DestroySpawnedObject(GameObject obj)
    {
        if (!allowDestroyAndRespawn)
            return;

        if (spawnedObjects.Contains(obj))
        {
            spawnedObjects.Remove(obj);
            Destroy(obj);
        }
    }
}
