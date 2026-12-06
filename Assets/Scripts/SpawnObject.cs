using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Spawns a prefab a short distance in front of the AR camera.
/// </summary>
public class SpawnObject : MonoBehaviour
{
    [Header("Object to spawn")]
    [Tooltip("The prefab that will be created when Spawn is called.")]
    public GameObject objectToSpawn;

    [Header("Spawn position")]
    [Tooltip("The camera used to decide where the object appears.")]
    public Transform arCamera;

    [Tooltip("How far in front of the camera the object appears, in metres.")]
    public float spawnDistance = 0.5f;

    [SerializeField] private int maxSpawnedObjects = 3;
    [SerializeField] private bool allowDestroyAndRespawn = true;

    private List<GameObject> spawnedObjects = new List<GameObject>();

    /// <summary>
    /// Creates the selected prefab in front of the camera.
    /// </summary>
    public void Spawn()
    {
        spawnedObjects.RemoveAll(obj => obj == null);

        // If maximum is reached
        if (spawnedObjects.Count >= maxSpawnedObjects)
        {
            // Check whether destroying old objects is allowed
            if (!allowDestroyAndRespawn)
            {
                Debug.Log("Maximum objects reached!");
                return;
            }

            // Destroy the oldest object
            GameObject oldestObject = spawnedObjects[0];

            spawnedObjects.RemoveAt(0);

            Destroy(oldestObject);
        }

        Vector3 spawnPosition = arCamera.position
                            + arCamera.forward * spawnDistance;

        GameObject newObject = Instantiate(
            objectToSpawn,
            spawnPosition,
            Quaternion.identity
        );

        spawnedObjects.Add(newObject);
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
