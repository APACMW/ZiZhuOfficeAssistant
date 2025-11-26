using Microsoft.SemanticKernel;
using System.ComponentModel;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace ZiZhuOfficeAssistant.Bot.Plugins;

/// <summary>
/// Semantic Kernel plugins for date and time.
/// </summary>
public class MedicalServicePlugin
{
    [KernelFunction, Description("Based on the user's medical question, answer with general medical information.")]
    public Task<string> GetMedicalAdvice(string question) => InternalTask(question);

    static async Task<string> InternalTask(string question)
    {   
        var jsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };

        const string baseUrl = "http://10.32.119.32:51818/v1"; // My local LM Studio instance
        string apiKey = "local";

        var request = new ChatRequest
        {
            Model = "medgemma-27b-abliterated-multimodal",
            Temperature = 0.0,
            MaxTokens = 10240,
            Messages =
            [
                new Message
                {
                    Role = "system",
                    Content = "You are an AI assistant that provides ONLY general medical information, NOT medical advice. Always end with: This information is not medical advice. Consult a qualified healthcare professional."
                },
                new Message
                {
                    Role = "user",
                    Content = question
                }
            ]
        };

        using var http = new HttpClient(new HttpClientHandler())
        {
            Timeout = TimeSpan.FromSeconds(600)
        };

        var url = $"{baseUrl}/chat/completions";
        var json = JsonSerializer.Serialize(request, jsonOptions);
        using var content = new StringContent(json, Encoding.UTF8, "application/json");
        content.Headers.ContentType = new MediaTypeHeaderValue("application/json");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = content
        };
        httpRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        try
        {
            using var response = await http.SendAsync(httpRequest).ConfigureAwait(false);
            var responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

            response.EnsureSuccessStatusCode();

            var chatResponse = JsonSerializer.Deserialize<ChatResponse>(responseBody, jsonOptions);
            string reply = chatResponse?.Choices?[0]?.Message?.Content ?? "(no content)";
            Console.WriteLine(reply);
            return reply;
        }
        catch (HttpRequestException ex)
        {
            var msg = $"HTTP error: {ex.Message}";
            Console.WriteLine(msg);
            return msg;
        }
        catch (TaskCanceledException)
        {
            const string msg = "Request timed out.";
            Console.WriteLine(msg);
            return msg;
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
            return ex.ToString();
        }
    }

    // Data contracts with explicit JSON names matching OpenAI/LM Studio style.
    public class ChatRequest
    {
        [JsonPropertyName("model")]
        public string Model { get; set; }

        [JsonPropertyName("messages")]
        public List<Message> Messages { get; set; }

        [JsonPropertyName("temperature")]
        public double Temperature { get; set; }

        [JsonPropertyName("max_tokens")]
        public int MaxTokens { get; set; }
    }

    public class Message
    {
        [JsonPropertyName("role")]
        public string Role { get; set; }

        [JsonPropertyName("content")]
        public string Content { get; set; }
    }

    public class ChatResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice> Choices { get; set; }
    }

    public class Choice
    {
        [JsonPropertyName("index")]
        public int Index { get; set; }

        [JsonPropertyName("message")]
        public Message Message { get; set; }
    }
}
