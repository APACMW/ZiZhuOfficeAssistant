using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace ZiZhuOfficeAssistant.Bot.Plugins;

/// <summary>
/// Semantic Kernel plugins for date and time.
/// </summary>
public class TranslationPlugin
{
    private static readonly string location = "southeastasia";
    private static readonly string key = "";
    private static readonly string endpoint = "https://api.cognitive.microsofttranslator.com";

    private static string TranslateInternalAsync(string text, string toLanguage, string fromLanguage = "auto")
    {
        string translatedText = "From Azure Translation service and the translated text is:{0}";
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Format(translatedText, string.Empty);
        }
        var route = $"/translate?api-version=3.0&to={toLanguage}";
        if (!string.Equals(fromLanguage, "auto", StringComparison.OrdinalIgnoreCase))
        {
            route += $"&from={fromLanguage}";
        }
        var requestBody = new object[] { new { Text = text } };
        var requestBodyJson = System.Text.Json.JsonSerializer.Serialize(requestBody);
        using var client = new System.Net.Http.HttpClient();
        using var request = new System.Net.Http.HttpRequestMessage();
        {
            request.Method = System.Net.Http.HttpMethod.Post;
            request.RequestUri = new Uri(endpoint + route);
            request.Content = new System.Net.Http.StringContent(requestBodyJson, System.Text.Encoding.UTF8, "application/json");
            request.Headers.Add("Ocp-Apim-Subscription-Key", key);
            request.Headers.Add("Ocp-Apim-Subscription-Region", location);
            var response = client.SendAsync(request).Result;
            var responseBody = response.Content.ReadAsStringAsync().Result;
            var jsonResponse = System.Text.Json.JsonDocument.Parse(responseBody);
            var translations = jsonResponse.RootElement[0].GetProperty("translations");
            if (translations.GetArrayLength() > 0)
            {
                translatedText = string.Format(translatedText, translations[0].GetProperty("text").GetString());
            }
        }
        return translatedText;
    }

    /// <summary>
    /// Translate arbitrary text into a target language (auto-detect source by default).
    /// </summary>
    [KernelFunction, Description("Translate text to Chinese (auto-detects source language by default).")]
    public string TranslateToChineseAsync(
        [Description("The text to translate")] string text) =>
        TranslateInternalAsync(text, "zh-Hans", "auto");

    /// <summary>
    /// Convenience function: translate text to English.
    /// </summary>
    [KernelFunction, Description("Translate text to English (auto-detect source language).")]
    public string TranslateToEnglishAsync(
        [Description("The text to translate")] string text) =>
        TranslateInternalAsync(text, "en", "auto");
}
