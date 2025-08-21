using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class SmartAgent : MonoBehaviour
{
    [Header("Conexão com o modelo local")]
    private string apiUrl = "http://192.168.0.229:11434/api/chat";

    [Header("Referências da UI")]
    public TMP_InputField inputField;
    public TMP_Text answerText;
    public Button sendButton;

    private Coroutine messageCoroutine;


    //Lembrando do historico da conversao

    private List<ChatMessage> conversationHistory;

    private bool isProcessing = false;
    // Voce deberia consultar as estructuras de prompt comunes
    private readonly string systemPrompt = "You are a helpful assistant that in charge to work only with geometric figures, " +
        "take the principal user request and consider only possible actions related to the listed tools" +
        "you can call the tool the amount of times that the user request." +
        "you can acess the Resources folder and tell what objects there is inside" +
        "If a requested object or tool does not exist or is unavailable, you must explain this to the user directly in natural language." +
        "Always consider the content of the Resources folder when validating object names." +
        "If the user dont specified the position that he wants the objects, you can choose some random position";


    int number_instances = 0;
    int cont = 0;
    void Start()
    {
        if (sendButton != null) sendButton.onClick.AddListener(Talk);
        if (inputField != null) inputField.onSubmit.AddListener((value) => Talk());

        conversationHistory = new List<ChatMessage>
        {
            new ChatMessage{ role = "system" , content = this.systemPrompt }
        };
    }

    public void Talk()
    {
        if (isProcessing) return;
        string userMessage = inputField.text;
        if (string.IsNullOrWhiteSpace(userMessage)) return;
        StartCoroutine(SendRequest(userMessage));
        inputField.text = "";
        Debug.Log("teste");
    }

    public IEnumerator SendRequest(string message)
    {
        isProcessing = true;
        sendButton.interactable = false;
        inputField.interactable = false;
        answerText.text = "Processando...";

        conversationHistory.Add(new ChatMessage { role = "user", content = message });

        var messageList = new List<ChatMessage>
        {
            new ChatMessage { role = "system", content = this.systemPrompt },
            new ChatMessage { role = "user", content = message }
        };

        var toolList = new List<Tool>
        {
            CreateInstantiateTool(),
            CreateGetObjectsTool()
        };

        var requestData = new ChatRequest
        {
            model = "qwen2.5:14b",
            messages = this.conversationHistory,
            tools = toolList,
            stream = false
        };

        string jsonBody = JsonConvert.SerializeObject(requestData, new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });
        Debug.Log("JSON Enviado: " + jsonBody);

        using (UnityWebRequest request = new UnityWebRequest(apiUrl, "POST"))
        {
            byte[] bodyRaw = Encoding.UTF8.GetBytes(jsonBody);
            request.uploadHandler = new UploadHandlerRaw(bodyRaw);
            request.downloadHandler = new DownloadHandlerBuffer();
            request.SetRequestHeader("Content-Type", "application/json");

            try
            {
                yield return request.SendWebRequest();
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Debug.LogError("Erro: " + request.error + " | " + request.downloadHandler.text);
                    answerText.text = "Erro de conexão.";
                }
                else
                {
                    HandleResponse(request.downloadHandler.text);
                }
            }
            finally
            {
                isProcessing = false;
                sendButton.interactable = true;
                inputField.interactable = true;
                inputField.ActivateInputField();
            }
        }
    }

    private void HandleResponse(string responseText)
    {
        Debug.Log("Resposta Bruta da API: " + responseText);
        try
        {
            var apiResponse = JsonConvert.DeserializeObject<ChatResponse>(responseText);

            if (apiResponse != null && apiResponse.message != null)
            {
                conversationHistory.Add(apiResponse.message); 
            }

            if (apiResponse.message.tool_calls != null && apiResponse.message.tool_calls.Count > 0)
            {
                foreach (var toolCall in apiResponse.message.tool_calls)
                {
                    HandleToolCall(toolCall);
                }
            }
            else if (apiResponse.message.content != null)
            {
                answerText.text = apiResponse.message.content;
            }
            else
            {
                answerText.text = "Resposta inválida da API.";
            }
        }
        catch (System.Exception e)
        {
            Debug.LogError("Falha ao processar JSON: " + e.Message);
            answerText.text = "Não entendi a resposta.";
        }
    }

    private void HandleToolCall(ToolCall toolCall)
    {
        string functionName = toolCall.Function.Name;
        var arguments = toolCall.Function.Arguments;

        string responseMessage = "";

        number_instances = Convert.ToInt32(arguments["number_instances"]);

        for (int i = 0; i < number_instances; i++)
        {
            cont += 1;

            if (functionName == "instantiate_object")
            {
                InstantiateObject(arguments);
                responseMessage += $"Instanciei o objeto '{arguments["object_type"]}' número {cont}.\n";
            }
            else if (functionName == "get_objects")
            {
                string singleResponse = GetObjectFromResources(arguments);
                responseMessage += singleResponse + "\n";
            }
        }

        ShowTemporaryMessage(responseMessage.Trim(), 3f); 
    }

    #region Tool Definitions & Implementations

    private Tool CreateInstantiateTool()
    {
        var properties = new Dictionary<string, ParameterProperty>
        {
            { "object_type", new ParameterProperty { Type = "string", Description = "The type of primitive to create.", Enum = new List<string> { "cube", "sphere", "capsule" } } },
            { "number_instances", new ParameterProperty { Type = "number", Description = "The amount of times that you call the tool." }},
            { "position_x", new ParameterProperty { Type = "number", Description = "The X coordinate." } },
            { "position_y", new ParameterProperty { Type = "number", Description = "The Y coordinate." } },
            { "position_z", new ParameterProperty { Type = "number", Description = "The Z coordinate." } }
        };
        var parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "object_type" } };
        var definition = new FunctionDefinition { Name = "instantiate_object", Description = "Creates a 3D primitive objects." +
            "If the user request to instantiate a object that is not a sphere, cube or a capsule, respond that this object is unavailable" 
            , Parameters = parameters };
        return new Tool { Function = definition };
    }

    private Tool CreateGetObjectsTool()
    {
        var properties = new Dictionary<string, ParameterProperty>
        {
            { "resource_name", new ParameterProperty { Type = "string", Description = "Name of the object (Prefab) inside the Resources folder." } },
            { "number_instances", new ParameterProperty { Type = "number", Description = "The amount of times that you call the tool." }}
        };
        var parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "resource_name" } };
        var definition = new FunctionDefinition { Name = "get_objects", Description = "Instantiates an object from the Resources folder." +
            "Instantiates an object from the Resources folder. If the user asks to get an object that exists in the Resources folder, this function should be called." +
            "if the user ask to get or create something with the same name of a object that it is in the Resources folder, this function should be called" +
            "in case the user dont specified the name of the folder, assume that he is talking about the Resorces folder" +
            "the user dont have to specified the type, for example if he ask to get the three, and there is a three inside the Resource foldes, you just call the tool on this gameobject withou having to specified the type of the object with for example three_cube" +
            "In case the user especified the number to get, you call the tool this amount of times, for example : create 20 three, that means that you should call this tool on this gameObject 20 times" +
            "if the user asks to get a [object_name] or create or other things similar to this, you should look in to the Resource folder, if you dont find the [object_name] in the folder, respond that you did not found this object" +
            "In case the user ask to be replaced in random positions, you call the tool and create the game object in two differents random position"
            , Parameters = parameters };
        return new Tool { Function = definition };
    }

    public void InstantiateObject(Dictionary<string, object> arguments)
    {
        if (!arguments.TryGetValue("object_type", out object typeObj)) { answerText.text = "Erro: Tipo de objeto não especificado."; return; }
        string objectType = typeObj.ToString(); 

        int quantidade = (int)(arguments.TryGetValue("number_instances", out object number_) ? System.Convert.ToSingle(number_) : 0);
        float x = arguments.TryGetValue("position_x", out object xVal) ? System.Convert.ToSingle(xVal) : 0f;
        float y = arguments.TryGetValue("position_y", out object yVal) ? System.Convert.ToSingle(yVal) : 0f;
        float z = arguments.TryGetValue("position_z", out object zVal) ? System.Convert.ToSingle(zVal) : 0f;
        Vector3 position = new Vector3(x, y, z);

        GameObject newObject;
        
            switch (objectType.ToLower())
            {
                case "cube": newObject = GameObject.CreatePrimitive(PrimitiveType.Cube); break;
                case "sphere": newObject = GameObject.CreatePrimitive(PrimitiveType.Sphere); break;
                case "capsule": newObject = GameObject.CreatePrimitive(PrimitiveType.Capsule); break;
                default: answerText.text = $"Tipo desconhecido: '{objectType}'."; return;
            }
            newObject.name = $"{objectType}_from_LLM"+cont;
            newObject.transform.position = position;
            answerText.text = $"Criei um '{objectType}' na posição {position}.";
        
    }

    public string GetObjectFromResources(Dictionary<string, object> arguments)
    {
        
        if (!arguments.TryGetValue("resource_name", out object assetNameObj)) {
            return "Falha: O parâmetro obrigatório 'resource_name' não foi fornecido na chamada da ferramenta.";
        }
        string assetPath = assetNameObj.ToString();

        GameObject loadedPrefab = Resources.Load<GameObject>(assetPath);

        if (loadedPrefab != null)
        {
            GameObject instance = Instantiate(loadedPrefab);
            instance.name = $"{loadedPrefab.name}_{cont}";
            return $"Sucesso: O objeto '{assetPath}' foi instanciado.";
        }

        else
        {
            return $"Falha: O objeto '{assetPath}' não foi encontrado. ";
        }


    }

    private void ShowTemporaryMessage(string message, float duration = 3f)
    {
        if (messageCoroutine != null)
            StopCoroutine(messageCoroutine);

        messageCoroutine = StartCoroutine(ClearMessageAfterTime(message, duration));
    }

    private IEnumerator ClearMessageAfterTime(string message, float duration)
    {
        answerText.text = message;
        yield return new WaitForSeconds(duration);
        answerText.text = ""; 
    }

    #endregion
}

// --- CLASSES DE DADOS PARA A API ---

[System.Serializable]
public class ChatRequest
{
    [JsonProperty("model")] public string model;
    [JsonProperty("messages")] public List<ChatMessage> messages;
    [JsonProperty("tools")] public List<Tool> tools;
    [JsonProperty("stream")] public bool stream;
}

[System.Serializable]
public class ChatResponse
{
    [JsonProperty("message")] public ChatMessage message;
}

[System.Serializable]
public class ChatMessage
{
    [JsonProperty("role")] public string role;
    [JsonProperty("content")] public string content;
    [JsonProperty("tool_calls")] public List<ToolCall> tool_calls;
}

[System.Serializable]
public class Tool
{
    [JsonProperty("type")] public string Type = "function";
    [JsonProperty("function")] public FunctionDefinition Function;
}

[System.Serializable]
public class FunctionDefinition
{
    [JsonProperty("name")] public string Name;
    [JsonProperty("description")] public string Description;
    [JsonProperty("parameters")] public FunctionParameters Parameters;
}

[System.Serializable]
public class FunctionParameters
{
    [JsonProperty("type")] public string Type = "object";
    [JsonProperty("properties")] public Dictionary<string, ParameterProperty> Properties;
    [JsonProperty("required")] public List<string> Required;
}

[System.Serializable]
public class ParameterProperty
{
    [JsonProperty("type")] public string Type;
    [JsonProperty("description")] public string Description;
    [JsonProperty("enum", NullValueHandling = NullValueHandling.Ignore)]
    public List<string> Enum;
}

[System.Serializable]
public class ToolCall
{
    [JsonProperty("function")] public FunctionCall Function;
}

[System.Serializable]
public class FunctionCall
{
    [JsonProperty("name")] public string Name;
    [JsonProperty("arguments")] public Dictionary<string, object> Arguments;

}
