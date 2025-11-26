using AzureMapsToolkit;
using AzureMapsToolkit.Search;
using AzureMapsToolkit.Weather;
using Microsoft.Agents.Builder;
using Microsoft.SemanticKernel;
using System.ComponentModel;
using ZiZhuOfficeAssistant.Model;

namespace ZiZhuOfficeAssistant.Bot.Plugins;

public class WeatherForecastPlugin(ITurnContext turnContext)
{
    private readonly string _azureMapsKey = "";

    private AzureMapsServices CreateClient() => new(_azureMapsKey);

    [KernelFunction, Description("Get multi-day daily weather forecast for a location. Returns a list of WeatherForecast objects (one per day).")]
    public async Task<List<WeatherForecast>> GetForecastForDate(
        [Description("Forecast duration in days (allowed: 1,5,10,15,25,45). Defaults to 1 if invalid.")] int durationDays,
        [Description("Location name (city/address).")] string location)
    {
        _ = turnContext.StreamingResponse.QueueInformativeUpdateAsync($"Forecast request: location='{location}', durationDays={durationDays}");

        durationDays = durationDays is 1 or 5 or 10 or 15 or 25 or 45 ? durationDays : 1;
        var list = new List<WeatherForecast>();

        if (string.IsNullOrWhiteSpace(location))
        {
            list.Add(new WeatherForecast { Date = DateTime.UtcNow.ToString("yyyy-MM-dd"), Summary = "No location provided" });
            return list;
        }

        var client = CreateClient();

        // Geocode
        CoordinateAbbreviated? coord;
        try
        {
            var geoReq = new SearchAddressRequest { Query = location, Limit = 1 };
            var geoResp = await client.GetSearchAddress(geoReq).ConfigureAwait(false);
            coord = geoResp.Result.Results.FirstOrDefault()?.Position;
            if (coord == null)
            {
                list.Add(new WeatherForecast { Date = DateTime.UtcNow.ToString("yyyy-MM-dd"), Summary = "Location not found" });
                return list;
            }
        }
        catch (Exception ex)
        {
            _ = turnContext.StreamingResponse.QueueInformativeUpdateAsync($"Geocoding error: {ex.Message}");
            list.Add(new WeatherForecast { Date = DateTime.UtcNow.ToString("yyyy-MM-dd"), Summary = "Geocoding failed" });
            return list;
        }

        // Daily forecast
        try
        {
            var dailyReq = new GetForecastRequest
            {
                Query = $"{coord.Lat},{coord.Lon}",
                Duration = durationDays,
                Unit = Unit.metric,
                Language = "en-US"
            };

            var wResp = await client.GetDailyForecast(dailyReq).ConfigureAwait(false);
            var forecasts = wResp?.Result?.Forecasts;
            if (forecasts == null || forecasts.Count() == 0)
            {
                list.Add(new WeatherForecast { Date = DateTime.UtcNow.ToString("yyyy-MM-dd"), Summary = "No forecast data" });
                return list;
            }

            foreach (var f in forecasts)
            {
                var minC = (int)Math.Round(f.Temperature?.Minimum?.Value ?? 0);
                var maxC = (int)Math.Round(f.Temperature?.Maximum?.Value ?? 0);
                list.Add(new WeatherForecast
                {
                    Date = f.Date,
                    MinTemperatureC = minC,
                    MaxTemperatureC = maxC,
                    Summary = f.Day.LongPhrase ?? "No summary"
                });
            }
            return list;
        }
        catch (Exception ex)
        {
            _ = turnContext.StreamingResponse.QueueInformativeUpdateAsync($"Forecast error: {ex.Message}");
            list.Add(new WeatherForecast { Date = DateTime.UtcNow.ToString("yyyy-MM-dd"), Summary = "Forecast lookup failed" });
            return list;
        }
    }
}