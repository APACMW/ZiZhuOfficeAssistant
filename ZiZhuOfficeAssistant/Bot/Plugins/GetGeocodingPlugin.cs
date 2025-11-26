using AzureMapsToolkit.Search;
using Microsoft.Agents.Builder;
using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace ZiZhuOfficeAssistant.Bot.Plugins
{
    public class GetGeocodingPlugin(ITurnContext turnContext)
    {
        [KernelFunction, Description("Return the longitude and latitude coordinates of the location being searched.")]
        public CoordinateAbbreviated GetCoordinates(string location)
        {
            var azureMapsKey = "";
            var azureMapsServices = new AzureMapsToolkit.AzureMapsServices(azureMapsKey);
            var searchAddressRequest = new SearchAddressRequest
            {
                Query = location,
                Limit = 1
            };
            turnContext.StreamingResponse.QueueInformativeUpdateAsync($"Looking up the geolocation in {location}");
            var resp = azureMapsServices.GetSearchAddress(searchAddressRequest).Result;
            if (resp.Error != null)
            {
                turnContext.StreamingResponse.QueueInformativeUpdateAsync($"Get the error {resp.Error.Error}");
                return new CoordinateAbbreviated
                {
                    Lat = 47.6062,
                    Lon = -122.3321
                };
            }
            return resp.Result.Results.FirstOrDefault()?.Position;
        }
    }
}