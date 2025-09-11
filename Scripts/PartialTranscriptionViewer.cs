using UnityEngine;
using Oculus.Voice.Dictation;
using UnityEngine.UI;
using TMPro;

public class VoiceCommandHandler : MonoBehaviour
{
    [Header("Componentes de Voz")]
    [Tooltip("A instância do AppDictationExperience na sua cena.")]
    [SerializeField]
    private AppDictationExperience dictationExperience;

    [Header("Saídas de Texto (Opcional)")]
    [Tooltip("Um elemento de Texto da UI para mostrar a transcrição parcial.")]
    [SerializeField]
    //private Text transcriptionDisplayText;
    private TMP_InputField transcriptionDisplayText;


    [Tooltip("O InputField onde a transcrição final deve aparecer.")]
    [SerializeField]
    private InputField finalTranscriptionInputField; 

    public string lastFullTranscription { get; private set; }

    private void OnEnable()
    {
        if (dictationExperience == null)
        {
            dictationExperience = Object.FindFirstObjectByType<AppDictationExperience>();
        }

        if (dictationExperience != null)
        {
            dictationExperience.DictationEvents.OnPartialTranscription.AddListener(HandlePartialTranscription);
            dictationExperience.DictationEvents.OnFullTranscription.AddListener(HandleFullTranscription);
        }
    }

    private void OnDisable()
    {
        if (dictationExperience != null)
        {
            dictationExperience.DictationEvents.OnPartialTranscription.RemoveListener(HandlePartialTranscription);
            dictationExperience.DictationEvents.OnFullTranscription.RemoveListener(HandleFullTranscription);
        }
    }

    private void HandlePartialTranscription(string transcription)
    {
        if (transcriptionDisplayText != null)
        {
            transcriptionDisplayText.text = transcription + "...";
        }
    }

    private void HandleFullTranscription(string transcription)
    {
        Debug.Log($"Texto final : '{transcription}'");

        if (transcriptionDisplayText != null)
        {
            transcriptionDisplayText.text = transcription;
        }

        if (finalTranscriptionInputField != null)
        {
            finalTranscriptionInputField.text = transcription;
        }

        // Guarda a transcrição para outros scripts usarem
        this.lastFullTranscription = transcription;
    }
}