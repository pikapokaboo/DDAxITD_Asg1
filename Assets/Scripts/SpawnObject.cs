
using UnityEngine;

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

    /// <summary>
    /// Creates the selected prefab in front of the camera.
    /// </summary>
    public void Spawn()
    {
        Vector3 spawnPosition = arCamera.position
                              + arCamera.forward * spawnDistance;

        Instantiate(
            objectToSpawn,
            spawnPosition,
            Quaternion.identity
        );
    }
}
