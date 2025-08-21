using UnityEngine;
using Oculus.Voice.Dictation;
using UnityEngine.UI;/// só para ter autocomplete, não é obrigatório

public class DictationHotkey : MonoBehaviour
{
    public AppDictationExperience dictation;
    // arraste no Inspector
    [SerializeField] Button botao;

    [SerializeField] Image image;
    void Update()
    {
        // ESPAÇO ativa / desativa
        if (Input.GetKeyDown(KeyCode.K) || (OVRInput.GetDown(OVRInput.Button.PrimaryIndexTrigger)) )
        {
            image.color = Color.green;

            if (!dictation.Active)
            {
                dictation.Activate();
                Debug.Log("???  Ditado iniciado (Space)");
            }
            else
            {
                dictation.Deactivate();
                Debug.Log("??  Ditado encerrado (Space)");
                image.color = Color.red;
            }
        }

        if (OVRInput.GetDown(OVRInput.Button.One))
        {
            botao.onClick.Invoke();
        }

      
    }
}
