using System.ClientModel;
using Logic.Services.Interfaces;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using OpenAI;

namespace Logic.Services;

public class AiPricePredictorService : IAiAssistantService
{
    public readonly IChatClient ChatClient;
    private readonly string _modelName;
    private readonly string _APIkey;
    private readonly string _endpointUri;
    private const string _briefing =
        """
        You will be given various information about some product or service.
        Judging from that information you should give approximate value of the
        product/service in RUB.
        """;

    public AiPricePredictorService(IConfiguration config)
    {
        _modelName = config["EstimiatorAIModel"];
        _APIkey = config["EstimatorApiKey"];
        _endpointUri = config["EstimationModelInfo:EndpointUri"];
        if (_modelName == null || _APIkey == null || _endpointUri == null) 
        {
            throw new KeyNotFoundException(GetNamesOfMissingFields(
                nameof(_modelName), 
                nameof(_APIkey),
                nameof(_endpointUri)
                ));
        }

        ApiKeyCredential credential = new(_APIkey);
        OpenAIClientOptions options = new() { Endpoint = new Uri(_endpointUri) };
        ChatClient = new OpenAIClient(credential, options)
            .GetChatClient(_modelName)
            .AsIChatClient();
    }

    public async Task<decimal> GetPriceRecommendationAsync(
        EstimationRequest lot,
        CancellationToken cancellationToken)
    {
        ICollection<ChatMessage> chatHistory = [new ChatMessage(ChatRole.System, _briefing)];
        chatHistory.Add(new(ChatRole.User, lot.ToString()));
        var chatResponse = await ChatClient.GetResponseAsync<decimal>(chatHistory, cancellationToken: cancellationToken);
        return chatResponse.Result;
    }

    public async Task<string?> Ping(CancellationToken cancellationToken)
    {
        ChatResponse chatResponse = await ChatClient.GetResponseAsync("Ping", cancellationToken: cancellationToken);
        if (cancellationToken.IsCancellationRequested) return null;
        return chatResponse.Text;
    }

    private string GetNamesOfMissingFields(params IEnumerable<string> fieldsToCheck)
    {
        var thisType = typeof(AiPricePredictorService);
        var errMsg = "Following fields were not found in the appsettings.json file: ";
        foreach (var fieldName in fieldsToCheck)
        {
            errMsg += thisType.GetField(fieldName)!.GetValue(this) == null
                ? fieldName + ", "
                : string.Empty;
        }
        return errMsg;
    }
}
