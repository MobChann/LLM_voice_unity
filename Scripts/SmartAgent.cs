
using Newtonsoft.Json;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class SmartAgent : MonoBehaviour
{
    [Header("Conexão com o modelo local")]
    [SerializeField] private string apiUrl = "http://192.168.0.229:11434/api/chat";
    [SerializeField] private string modelName = "qwen2.5:14b"; // Modelo mantido conforme solicitado.

    [Header("Referências da UI")]
    public TMP_InputField inputField;
    public TMP_Text answerText;
    public Button sendButton;

    private Coroutine messageCoroutine;
    private List<GameObject> manipulatableObjects = new List<GameObject>();
    private List<ChatMessage> conversationHistory;
    private bool isProcessing = false;

    private readonly string systemPrompt =
        "You are a helpful assistant in a Unity scene. Your only way to respond is by using the available tools. " +
        "You must interpret numbers from the user's request literally for the tool parameters. If for example the user asks for 4 objects, you must generate tool calls to create exactly this number of objects. " +
        "You can list available objects from the Resources folder. " +
        "if the user ask you to create, get, instantiate a object that his name is the same of one that is inside the Resource folder, you call the get CreateGetObjectsTool for this object  " +
        "If a requested object or tool is unavailable, explain this to the user in natural language (without calling a tool). " +
        "To know which objects are available to be instantiated from the Resources folder, you MUST use the 'list_available_resources' tool first. Only call 'get_objects' with a name that you know exists. " +
        "Always validate object names against available resources or primitive types before calling a tool. " +
        "If the user does not specify a position for an object, you are allowed to choose a random position. " +
        "For requests involving structured formations (like grids, lines, walls, circles), you MUST use the 'create_object_layout' tool. Do not try to simulate these patterns by calling 'instantiate_object' multiple times. " +
        "Layout shape interpretations:" +

        "- 'plane': A flat grid of objects on the X/Z axes." +
        "- 'line': A sequence of objects along the X axis." +
        "- 'circle': Objects arranged in a circular pattern on the X/Z plane." +
        "- 'wall': A vertical grid of objects on the X/Y axes." +
        "If the user asks to create a layout but does not specify the object type or counts, you MUST default to creating a 10x10 layout using 'cube' objects. " +
        "When asked to create a 'room' or 'scenario with walls' around a 'plane', you must use the 'create_object_layout' tool for the floor (plane) and then for each of the four walls, by default, you create 4 walls with the same size. " +
        "For the walls, consider the size of the plane. For a 'wall' layout, the 'count_x' parameter controls the width of the wall and 'count_y' controls its height. " +
        "You need to intelligently set the 'position_x', 'position_y', 'position_z', and 'rotation_y' parameters for each wall to correctly enclose the plane. " +
        "Example for a 10x10 plane with spacing 1.0 (total 10x10 units): " +

        "   - Wall 1 (front): at position_z 5.0, with rotation_y 0. " +
        "   - Wall 2 (back): at position_z -5.0, with rotation_y 0. " +
        "   - Wall 3 (right): at position_x 5.0, with rotation_y 90. " +
        "   - Wall 4 (left): at position_x -5.0, with rotation_y 90. " +

        "Remember to adjust the 'count_x' of each wall to match the plane's dimensions for proper length. " +
        "Always provide a reasonable 'count_y' for wall height (e.g., 10 units).";

    private int objectIdCounter = 0;

    void Start()
    {
        if (sendButton != null) sendButton.onClick.AddListener(Talk);
        if (inputField != null) inputField.onSubmit.AddListener((value) => Talk());
        conversationHistory = new List<ChatMessage> { new ChatMessage { role = "system", content = this.systemPrompt } };
    }

    public void Talk()
    {
        if (isProcessing) return;
        string userMessage = inputField.text;
        if (string.IsNullOrWhiteSpace(userMessage)) return;
        StartCoroutine(SendRequest(userMessage));
        inputField.text = "";
    }

    public IEnumerator SendRequest(string message)
    {
        isProcessing = true;
        sendButton.interactable = false;
        inputField.interactable = false;
        answerText.text = "Processando...";
        conversationHistory.Add(new ChatMessage { role = "user", content = message });

        var toolList = new List<Tool>
        {
            CreateInstantiateTool(),
            CreateGetObjectsTool(),
            RemoveTool(),
            CreateObjectLayoutTool()
            
        };

        var requestData = new ChatRequest
        {
            model = modelName,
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

            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                Debug.LogError("Erro: " + request.error + " | " + request.downloadHandler.text);
                answerText.text = "Erro de conexão com o modelo.";
            }
            else
            {
                HandleResponse(request.downloadHandler.text);
            }

            isProcessing = false;
            sendButton.interactable = true;
            inputField.interactable = true;
            inputField.ActivateInputField();
        }
    }

    private void HandleResponse(string responseText)
    {
        Debug.Log("Resposta Bruta da API: " + responseText);

        try
        {
            var apiResponse = JsonConvert.DeserializeObject<ChatResponse>(responseText);

            if (apiResponse?.message == null)
            {
                answerText.text = "Resposta inválida da API.";
                return;
            }

            conversationHistory.Add(apiResponse.message);

            List<ToolCall> toolCallsToProcess = new List<ToolCall>();

            if (apiResponse.message.tool_calls != null && apiResponse.message.tool_calls.Count > 0)
            {
                toolCallsToProcess.AddRange(apiResponse.message.tool_calls);
            }

            else if (!string.IsNullOrEmpty(apiResponse.message.content) && apiResponse.message.content.Trim().StartsWith("["))
            {
                try
                {
                    var callsFromString = JsonConvert.DeserializeObject<List<FunctionCall>>(apiResponse.message.content);
                    foreach (var funcCall in callsFromString)
                    {
                        toolCallsToProcess.Add(new ToolCall { Function = funcCall });
                    }
                }
                catch { answerText.text = apiResponse.message.content; }
            }
            else if (!string.IsNullOrEmpty(apiResponse.message.content))
            {
                answerText.text = apiResponse.message.content;
            }
            if (toolCallsToProcess.Count > 0)
            {
                foreach (var toolCall in toolCallsToProcess)
                {
                    HandleToolCall(toolCall);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogError("Falha ao processar JSON: " + e.Message);
            answerText.text = "Não foi possível interpretar a resposta do modelo.";
        }
    }

    private void HandleToolCall(ToolCall toolCall)
    {
        string functionName = toolCall.Function.Name;
        var arguments = toolCall.Function.Arguments;
        string feedbackMessage; // Resposta da llm aos toolCalls

        if (functionName == "instantiate_object" || functionName == "get_objects")
        {
            if (!arguments.TryGetValue("number_instances", out object numInstancesObj) || !int.TryParse(numInstancesObj.ToString(), out int number_instances))
            {
                number_instances = 1;
            }

            string cumulativeResponse = "";

            for (int i = 0; i < number_instances; i++)
            {
                if (functionName == "instantiate_object") cumulativeResponse += InstantiateObject(arguments) + "\n";
                else if (functionName == "get_objects") cumulativeResponse += GetObjectFromResources(arguments) + "\n";
            }

            feedbackMessage = cumulativeResponse.Trim(); //limpa a string para nao ter espaçoes estranhos e nada do tipo

        }

        else if (functionName == "remove_object")
        {
            feedbackMessage = RemoveObject(arguments);
        }
        else if (functionName == "create_object_layout")
        {
            feedbackMessage = CreateObjectLayout(arguments);
        }

        else if (functionName == "list_available_resources")
        {
            feedbackMessage = ListAvailableResources();
        }

        else
        {
            Debug.LogWarning($"Função desconhecida chamada: {functionName}");
            feedbackMessage = $"Função desconhecida: {functionName}";
        }

        ShowTemporaryMessage(feedbackMessage, 4f);
    }

    #region Tool Definitions & Implementations

    private Tool CreateListResourcesTool()
    {
        return new Tool
        {
            Function = new FunctionDefinition
            {
                Name = "list_available_resources",
                Description = "Lists all available GameObjects from the Resources folder that can be instantiated.",
                Parameters = new FunctionParameters { Type = "object", Properties = new Dictionary<string, ParameterProperty>() } // No parameters
            }
        };
    }

    private Tool CreateObjectLayoutTool()
    {
        var properties = new Dictionary<string, ParameterProperty> {
            { "object_type", new ParameterProperty { Type = "string", Description = "The primitive type of object to create (e.g., 'cube', 'sphere')."}},
            { "layout_shape", new ParameterProperty { Type = "string", Description = "The geometric shape of the layout.", Enum = new List<string> { "plane", "line", "circle", "wall" }}},
            { "count_x", new ParameterProperty { Type = "integer", Description = "Number of objects along the X axis. Defaults to 10." }},
            { "count_y", new ParameterProperty { Type = "integer", Description = "Number of objects along the Y axis (for 'wall'). Defaults to 10." }},
            { "count_z", new ParameterProperty { Type = "integer", Description = "Number of objects along the Z axis (for 'plane'). Defaults to 10." }},
            { "spacing", new ParameterProperty { Type = "number", Description = "Distance between objects. Defaults to 1.0." }},
            { "position_x", new ParameterProperty { Type = "number", Description = "The starting X coordinate for the layout's origin." } },
            { "position_y", new ParameterProperty { Type = "number", Description = "The starting Y coordinate for the layout's origin." } },
            { "position_z", new ParameterProperty { Type = "number", Description = "The starting Z coordinate for the layout's origin." } },
            { "rotation_y", new ParameterProperty { Type = "number", Description = "The rotation in degrees around the Y (vertical) axis. Defaults to 0." } }
        };
        return new Tool
        {
            Function = new FunctionDefinition
            {
                Name = "create_object_layout",
                Description = "Creates many objects in a specific geometric pattern (wall, plane, etc.) at a specific origin and rotation.",
                Parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "layout_shape", "object_type" } }
            }
        };
    }

    private Tool CreateInstantiateTool()
    {
        var properties = new Dictionary<string, ParameterProperty> {
            { "object_type", new ParameterProperty { Type = "string", Description = "The type of primitive to create.", Enum = new List<string> { "cube", "sphere", "capsule" }}},
            { "number_instances", new ParameterProperty { Type = "integer", Description = "Number of objects to create. Defaults to 1." }},
            { "position_x", new ParameterProperty { Type = "number", Description = "The X coordinate." } },
            { "position_y", new ParameterProperty { Type = "number", Description = "The Y coordinate." } },
            { "rotation_y", new ParameterProperty { Type = "number", Description = "The rotation in degrees around the Y (vertical) axis. Defaults to 0." } },
            { "position_z", new ParameterProperty { Type = "number", Description = "The Z coordinate." } }
        };

        return new Tool
        {
            Function = new FunctionDefinition
            {
                Name = "instantiate_object",
                Description = "Creates one or more primitive 3D objects at a specific origin and rotation.",
                Parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "object_type" } }
            }
        };

    }

    private Tool CreateGetObjectsTool()
    {
        var properties = new Dictionary<string, ParameterProperty> {

            { "resource_name", new ParameterProperty { Type = "string", Description = "Name of the prefab object inside the Resources folder." } },
            { "position_x", new ParameterProperty { Type = "number", Description = "The X coordinate." } },
            { "position_y", new ParameterProperty { Type = "number", Description = "The Y coordinate." } },
            { "rotation_y", new ParameterProperty { Type = "number", Description = "The rotation in degrees around the Y (vertical) axis. Defaults to 0." } },
            { "position_z", new ParameterProperty { Type = "number", Description = "The Z coordinate." } },
            { "number_instances", new ParameterProperty { Type = "integer", Description = "Number of objects to get from Resources. Defaults to 1." }}

        };
        return new Tool
        {
            Function = new FunctionDefinition
            {
                Name = "get_objects",
                Description = "Creates an object from a prefab. If a name is given, it creates that object. If no name is given, it lists available objects.",
                Parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "resource_name" } }
            }
        };
    }

    //TEM QUE MELHORAR ESSE REMOVER PQ AS VEZES ELE NÃO EXCLUI TUDO, POR EXEMPLO SE EU CRIO UM ROOM E PEÇO PARA ELE EXCLUIR ROOM, ELE SO EXCLUI UMA DAS PAREDES 
    private Tool RemoveTool()
    {
        var properties = new Dictionary<string, ParameterProperty> {
            { "object_type", new ParameterProperty { Type = "string", Description = "The type of object to remove (e.g., 'cube', 'sphere' , plane, room, wall)."}},
            { "quantity", new ParameterProperty { Type = "integer", Description = "The number of objects to remove. Defaults to 1."}}
        };
        return new Tool
        {
            Function = new FunctionDefinition
            {
                Name = "remove_object",
                Description = "Removes a specified quantity of the most recently created objects of a specific type.",
                Parameters = new FunctionParameters { Type = "object", Properties = properties, Required = new List<string> { "object_type" } }
            }
        };
    }

    public string CreateObjectLayout(Dictionary<string, object> arguments)
    {
        if (!arguments.TryGetValue("object_type", out object typeObj)) return "Erro: 'object_type' não fornecido.";
        string objectType = typeObj.ToString();

        if (!arguments.TryGetValue("layout_shape", out object shapeObj)) return "Erro: 'layout_shape' não fornecido.";
        string layoutShape = shapeObj.ToString();

        if (!Enum.TryParse<PrimitiveType>(objectType, true, out PrimitiveType primitive))
            return $"Erro: Tipo de objeto desconhecido '{objectType}'.";

        int countX = arguments.TryGetValue("count_x", out object cX) ? Convert.ToInt32(cX) : 10;
        int countY = arguments.TryGetValue("count_y", out object cY) ? Convert.ToInt32(cY) : 10;
        int countZ = arguments.TryGetValue("count_z", out object cZ) ? Convert.ToInt32(cZ) : 10;

        float spacing = arguments.TryGetValue("spacing", out object sp) ? Convert.ToSingle(sp) : 1.0f;

        float posX = arguments.TryGetValue("position_x", out object pX) ? Convert.ToSingle(pX) : 0f;
        float posY = arguments.TryGetValue("position_y", out object pY) ? Convert.ToSingle(pY) : 0f;
        float posZ = arguments.TryGetValue("position_z", out object pZ) ? Convert.ToSingle(pZ) : 0f;

        Vector3 startPosition = new Vector3(posX, posY, posZ);

        float rotationY = arguments.TryGetValue("rotation_y", out object rY) ? Convert.ToSingle(rY) : 0f;

        int objectsCreated = 0;

        GameObject layoutParent = new GameObject($"{layoutShape}_{objectType}_Parent_{objectIdCounter}");

        layoutParent.transform.position = startPosition;
        layoutParent.transform.eulerAngles = new Vector3(0, rotationY, 0);

        switch (layoutShape.ToLower())
        {
            case "plane":
                Vector3 planeOffset = new Vector3(-countX * spacing / 2.0f, 0, -countZ * spacing / 2.0f);
                for (int x = 0; x < countX; x++) for (int z = 0; z < countZ; z++)
                    {
                        CreatePrimitiveAt(primitive, planeOffset + new Vector3(x * spacing, 0, z * spacing), $"{objectType}", layoutParent.transform);
                        objectsCreated++;
                    }
                break;

            case "wall":
                Vector3 wallOffset = new Vector3(-countX * spacing / 2.0f, 0, 0);
                for (int x = 0; x < countX; x++) for (int y = 0; y < countY; y++)
                    {
                        CreatePrimitiveAt(primitive, wallOffset + new Vector3(x * spacing, y * spacing, 0), $"{objectType}", layoutParent.transform);
                        objectsCreated++;
                    }
                break;

            default:
                Destroy(layoutParent);
                return $"Layout desconhecido: '{layoutShape}'.";
        }

        return $"Criei {objectsCreated} objetos '{objectType}' no layout '{layoutShape}' em {startPosition} com rotação {rotationY}º.";

    }

    public string ListAvailableResources()
    {
        // Scans the root of the Resources folder for all GameObject prefabs
        var prefabs = Resources.LoadAll<GameObject>("");

        if (prefabs.Length == 0)
        {
            return "No objects found in the Resources folder.";
        }

        // Extracts the name of each prefab and joins them into a single string
        var prefabNames = prefabs.Select(p => p.name);
        return $"Available objects: {string.Join(", ", prefabNames)}.";
    }

    private void CreatePrimitiveAt(PrimitiveType primitive, Vector3 localPosition, string namePrefix, Transform parent = null)
    {
        GameObject newObj = GameObject.CreatePrimitive(primitive);
        newObj.name = $"{namePrefix}_{objectIdCounter++}";
        manipulatableObjects.Add(newObj);

        if (parent != null)
        {
            newObj.transform.SetParent(parent);
            newObj.transform.localPosition = localPosition;
        }
        else
        {
            newObj.transform.position = localPosition;
        }
    }

    public string InstantiateObject(Dictionary<string, object> arguments)
    {
        if (!arguments.TryGetValue("object_type", out object typeObj)) return "Erro: Tipo de objeto não especificado.";
        string objectType = typeObj.ToString();

        float x = arguments.TryGetValue("position_x", out object xVal) ? Convert.ToSingle(xVal) : UnityEngine.Random.Range(-10f, 10f);
        float y = arguments.TryGetValue("position_y", out object yVal) ? Convert.ToSingle(yVal) : 0f;
        float z = arguments.TryGetValue("position_z", out object zVal) ? Convert.ToSingle(zVal) : UnityEngine.Random.Range(-10f, 10f);

        float rotY = arguments.TryGetValue("rotation_y", out object rY) ? Convert.ToSingle(rY) : 0f;

        if (Enum.TryParse<PrimitiveType>(objectType, true, out PrimitiveType primitive))
        {
            //CreatePrimitiveAt(primitive, new Vector3(x, y, z), $"{objectType}_single");

            GameObject newObj = GameObject.CreatePrimitive(primitive);
            newObj.transform.localPosition = new Vector3(x,y, z);
            newObj.transform.eulerAngles = new Vector3(0f,rotY, 0f);

            return $"Criei um '{objectType}' em ({x}, {y}, {z}).";
        }
        return $"Tipo desconhecido: '{objectType}'.";
    }

    public string GetObjectFromResources(Dictionary<string, object> arguments)
    {
        if (!arguments.TryGetValue("resource_name", out object assetNameObj) || string.IsNullOrEmpty(assetNameObj.ToString()))
        {
            
            var prefabs = Resources.LoadAll<GameObject>("");

            if (prefabs.Length == 0)
            {
                return "No objects found in the Resources folder.";
            }

            var prefabNames = prefabs.Select(p => p.name);

            return $"Available objects: {string.Join(", ", prefabNames)}.";
        }

        string assetPath = assetNameObj.ToString();

        GameObject loadedPrefab = Resources.Load<GameObject>(assetPath);

        if (loadedPrefab != null)
        {
            float x = arguments.TryGetValue("position_x", out object xVal) ? Convert.ToSingle(xVal) : UnityEngine.Random.Range(-10f, 10f);
            float y = arguments.TryGetValue("position_y", out object yVal) ? Convert.ToSingle(yVal) : 0f;
            float z = arguments.TryGetValue("position_z", out object zVal) ? Convert.ToSingle(zVal) : UnityEngine.Random.Range(-10f, 10f);
            float rotY = arguments.TryGetValue("rotation_y", out object rY) ? Convert.ToSingle(rY) : 0f;

            GameObject instance = Instantiate(loadedPrefab, new Vector3(x, y, z), Quaternion.Euler(0, rotY, 0));
            instance.name = $"{loadedPrefab.name}_{objectIdCounter++}";
            manipulatableObjects.Add(instance);
            return $"Objeto '{assetPath}' instanciado dos Resources.";
        }

        return $"Falha: Objeto '{assetPath}' não encontrado nos Resources.";
    }

    public string RemoveObject(Dictionary<string, object> arguments)
    {
        if (!arguments.TryGetValue("object_type", out object typeObj)) return "Erro: Tipo de objeto não especificado.";
        string objectType = typeObj.ToString().ToLower();

        if (!arguments.TryGetValue("quantity", out object quantityObj) || !int.TryParse(quantityObj.ToString(), out int quantityToRemove))
            quantityToRemove = 1;

        int removedCount = 0;
        for (int i = 0; i < quantityToRemove; i++)
        {
            GameObject objectToRemove = manipulatableObjects.FindLast(obj => {
                if (obj == null) return false;
                // Busca por nome do pai OU do próprio objeto, para cobrir todos os casos
                if (obj.transform.parent != null && obj.transform.parent.name.ToLower().Contains(objectType)) return true;
                return obj.name.ToLower().StartsWith(objectType);
            });

            if (objectToRemove != null)
            {
                GameObject rootToRemove = objectToRemove.transform.parent != null ? objectToRemove.transform.parent.gameObject : objectToRemove;

                List<GameObject> allObjectsInLayout = new List<GameObject>();
                if (rootToRemove.transform.childCount > 0)
                {
                    foreach (Transform child in rootToRemove.transform)
                    {
                        allObjectsInLayout.Add(child.gameObject);
                    }
                }
                allObjectsInLayout.Add(rootToRemove);

                foreach (var objInLayout in allObjectsInLayout)
                {
                    manipulatableObjects.Remove(objInLayout);
                }

                Destroy(rootToRemove);
                removedCount++;
            }
            else break;
        }
        return removedCount > 0 ? $"Removi {removedCount} objeto(s) ou layout(s) '{objectType}'." : $"Nenhum '{objectType}' encontrado.";
    }

    private void ShowTemporaryMessage(string message, float duration = 3f)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        if (messageCoroutine != null) StopCoroutine(messageCoroutine);
        messageCoroutine = StartCoroutine(ClearMessageAfterTime(message, duration));
    }

    private IEnumerator ClearMessageAfterTime(string message, float duration)
    {
        answerText.text = $"<i>{message}</i>";
        yield return new WaitForSeconds(duration);
        if (answerText.text.Contains(message))
        {
            answerText.text = "";
        }
    }
    #endregion
}

#region Data Transfer Classes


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
#endregion