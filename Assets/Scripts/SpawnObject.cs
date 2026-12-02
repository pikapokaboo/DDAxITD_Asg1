
using UnityEngine;

public class SpawnObject : MonoBehaviour
{
    public GameObject objectToSpawn;
    public Transform arCamera;

    public float spawnDistance = 0.5f;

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
