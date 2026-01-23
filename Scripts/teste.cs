using System.Collections;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public class teste : MonoBehaviour
{

    private string assetPath = "Cube";
    private GameObject loadedPrefab;
    void Start()
    {


        GameObject loadedPrefab = Resources.Load<GameObject>(assetPath);

        if (loadedPrefab != null)
        {
            Debug.Log("Prefab loaded in Editor: " + loadedPrefab.name);
            // You can now instantiate or use the loadedPrefab
        }
        else
        {
            Debug.LogError("Failed to load prefab at: " + assetPath);
        }

        Instantiate(loadedPrefab);

    }
    

}
