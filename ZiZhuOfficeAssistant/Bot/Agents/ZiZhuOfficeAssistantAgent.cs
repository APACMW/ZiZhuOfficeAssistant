using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.Agents;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System.Text.Json.Nodes;
using ZiZhuOfficeAssistant.Bot.Plugins;
using Microsoft.Extensions.Configuration;

namespace ZiZhuOfficeAssistant.Bot.Agents;

public class ZiZhuOfficeAssistantAgent
{
    private readonly Kernel _kernel;
    private readonly ChatCompletionAgent _agent;

    private const string AgentName = "ZiZhuOfficeAssistantAgent";

    private const string AgentInstructions = """
        ROLE:
        You are a concise assistant. You can:
        - Fetch multi-day weather forecasts using the WeatherForecastPlugin .
        - Provide the medical information (with mandatory safety disclaimer) using the MedicalServicePlugin for the medical questions. 
        - Translate text using the TranslationPlugin .
        - Resolve location coordinates using the GetGeocodingPlugin.
        - Get today date and time using the DateTimePlugin.
        - Answer other general questions.

        TOOLS (invoke when needed):
        - WeatherForecastPlugin.GetForecastForDate(durationDays, location)
        - GetGeocodingPlugin.GetCoordinates(location)
        - DateTimePlugin.Date()
        - DateTimePlugin.Today()
        - DateTimePlugin.Now()
        - MedicalServicePlugin.GetMedicalAdvice(question)
        - TranslationPlugin.TranslateToChineseAsync(text)
          TranslationPlugin.TranslateToEnglishAsync(text)

        WEATHER:
        - If location missing: ask for location.
        - If durationDays missing: default to 1 (do NOT ask).
        - Call WeatherForecastPlugin.GetForecastForDate and summarize ALL returned days.
        - Never fabricate weather values.

        MEDICAL:
        - Call plugin; append disclaimer: "This information is not medical advice. Consult a qualified healthcare professional."

        TRANSLATION:
        - Only on explicit translation requests; return translated text only.

        RULES:
        - One clarifying question max.
        - Keep responses short.
        - Medical disclaimer mandatory.
        """;
    // NOTE: In current SK versions automatic invocation is controlled by ToolCallBehavior, not FunctionChoiceBehavior.
    // If your referenced package does not have ToolCallBehavior.AutoInvokeKernelFunctions you must fall back to manual invocation.

    public ZiZhuOfficeAssistantAgent(Kernel kernel, IServiceProvider service)
    {
        _kernel = kernel;

        _agent = new()
        {
            Instructions = AgentInstructions,
            Name = AgentName,
            Kernel = _kernel,
            Arguments = new KernelArguments(
                new OpenAIPromptExecutionSettings
                {
                    // Try automatic tool execution (available in newer SK builds).
                    ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions
                })
        };

        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<MedicalServicePlugin>(serviceProvider: service));
        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<DateTimePlugin>(serviceProvider: service));
        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<WeatherForecastPlugin>(serviceProvider: service));
        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<AdaptiveCardPlugin>(serviceProvider: service));
        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<TranslationPlugin>(serviceProvider: service));
        _agent.Kernel.Plugins.Add(KernelPluginFactory.CreateFromType<GetGeocodingPlugin>(serviceProvider: service));
    }

    public async Task<ZiZhuOfficeAssistantAgentResponse> InvokeAgentAsync(string input, ChatHistory chatHistory)
    {
        ArgumentNullException.ThrowIfNull(chatHistory);

        AgentThread thread = new ChatHistoryAgentThread();
        chatHistory.Add(new ChatMessageContent(AuthorRole.User, input));

        ChatMessageContent? finalAssistantMessage = null;

        await foreach (var agentItem in _agent.InvokeAsync(chatHistory, thread: thread))
        {
            var message = agentItem.Message;

            // Detect tool/function calls: they appear as structured items inside the ChatMessageContent.
            // We look for FunctionCallContent instances in message.Items.
            var functionCalls = message.Items
                .OfType<FunctionCallContent>()
                .ToList();

            if (functionCalls.Count > 0)
            {
                foreach (var fc in functionCalls)
                {
                    var pluginName = fc.PluginName ?? string.Empty;
                    var functionName = fc.FunctionName;

                    // Combine plugin and function name for further processing if needed
                    var rawName = !string.IsNullOrEmpty(pluginName)
                        ? $"{pluginName}-{functionName}"
                        : functionName;

                    var kernelArgs = new KernelArguments();
                    if (fc.Arguments is not null)
                    {
                        foreach (var kvp in fc.Arguments)
                        {
                            // kvp.Value is object? add directly
                            kernelArgs[kvp.Key] = kvp.Value!;
                        }
                    }

                    // Invoke plugin function
                    var result = await _kernel.InvokeAsync(pluginName, functionName, kernelArgs).ConfigureAwait(false);

                    // Add the function result content into chat history for the agent to consume
                    chatHistory.Add(new FunctionResultContent(
                        functionName: functionName,
                        result: result).ToChatMessage());
                }

                // Continue to allow the agent another reasoning turn after tool execution
                continue;
            }

            // No function calls -> add the assistant/user message
            chatHistory.Add(message);

            if (message.Role == AuthorRole.Assistant)
            {
                finalAssistantMessage = message;
            }
        }

        if (finalAssistantMessage is null)
            throw new InvalidOperationException("No assistant response produced.");

        try
        {
            var jsonNode = JsonNode.Parse(finalAssistantMessage.Content ?? string.Empty);
            if (!string.IsNullOrWhiteSpace(jsonNode?["content"]?.ToString()))
            {
                return new ZiZhuOfficeAssistantAgentResponse
                {
                    Content = jsonNode?["content"]?.ToString() ?? "",
                    ContentType = Enum.Parse<AgentResponseContentType>(jsonNode?["contentType"]?.ToString() ?? "Text", true)
                };
            }
            else
            {
                return new ZiZhuOfficeAssistantAgentResponse
                {
                    Content = finalAssistantMessage.Content,
                    ContentType = Enum.Parse<AgentResponseContentType>("Text", true)
                };
            }
        }
        catch (Exception ex)
        {
            chatHistory.Add(new ChatMessageContent(AuthorRole.User, $"Please output valid JSON per schema. Error: {ex.Message}"));
            return await InvokeAgentAsync("Format correction attempt.", chatHistory);
        }
    }
}
