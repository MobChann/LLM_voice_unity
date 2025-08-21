using UnityEngine;
using Oculus.Voice.Dictation;

public class MicLevelWatcher : MonoBehaviour
{
    [SerializeField] private AppDictationExperience dictation;
    [SerializeField] private UnityEngine.UI.Image vuBar;   // uma barra UI opcional

    void Awake()
    {
        if (dictation == null)
            dictation = FindObjectOfType<AppDictationExperience>();

        // Callback a cada ~50?ms com valor de 0?1
        dictation.DictationEvents.OnMicAudioLevelChanged.AddListener(OnLevel);
    }

    void OnLevel(float level)
    {
        // Log (em dB aproximados)
        float dB = 20f * Mathf.Log10(Mathf.Max(level, 1e-6f));
        //Debug.Log($"???  MicLevel ? {dB:F1} dB");

        // Atualiza barra UI (se existir)
        if (vuBar) vuBar.fillAmount = level;  // level já é normalizado 0?1
    }
}
