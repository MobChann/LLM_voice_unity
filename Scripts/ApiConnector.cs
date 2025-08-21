using UnityEngine;
using UnityEngine.Networking;
using System.Collections;

public class ApiConnector : MonoBehaviour
{
    private string apiUrl = "http://192.168.0.227:11434/api/data";

    void Start()
    {
        StartCoroutine(GetDataFromApi());
    }

    IEnumerator GetDataFromApi()
    {
        using (UnityWebRequest webRequest = UnityWebRequest.Get(apiUrl))
        {
            yield return webRequest.SendWebRequest();

            if (webRequest.result == UnityWebRequest.Result.ConnectionError ||
                webRequest.result == UnityWebRequest.Result.ProtocolError)
            {
                Debug.LogError("Error: " + webRequest.error);
            }
            else
            {
                Debug.Log("Received: " + webRequest.downloadHandler.text);
                // Process the received data (e.g., parse JSON for LLM input)
            }
        }
    }
}