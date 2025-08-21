using Meta.WitAi.Dictation;
using Meta.WitAi.Dictation.Data;
using Oculus.Voice.Dictation;
using UnityEngine;

public class DictationStatusWatcher : MonoBehaviour
{
    [SerializeField] private AppDictationExperience dictation;
    [SerializeField] private GameObject recordingIndicator;

    void Awake()
    {
        if (dictation == null)
            dictation = GetComponent<AppDictationExperience>();

        dictation.DictationEvents.OnDictationSessionStarted.AddListener(OnSessionStarted);
        dictation.DictationEvents.OnDictationSessionStopped.AddListener(OnSessionStopped);
    }

    void OnSessionStarted(DictationSession _)
    {
        Debug.Log("???  Sessão de ditado iniciada");
        if (recordingIndicator) recordingIndicator.SetActive(true);
    }

    void OnSessionStopped(DictationSession _)
    {
        Debug.Log("??  Sessão de ditado encerrada");
        Debug.Log("??  Sessão de ditado encerrada");
        if (recordingIndicator) recordingIndicator.SetActive(false);
    }
}
