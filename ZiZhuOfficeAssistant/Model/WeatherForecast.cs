namespace ZiZhuOfficeAssistant.Model;

public class WeatherForecast
{
    /// <summary>
    /// A date for the weather forecast
    /// </summary>
    public string Date { get; set; }

    /// <summary>
    /// The min temperature in Celsius
    /// </summary>
    public int MinTemperatureC { get; set; }

    /// <summary>
    /// The max temperature in Celsius
    /// </summary>
    public int MaxTemperatureC { get; set; }
    /// <summary>
    /// The temperature in Fahrenheit
    /// </summary>
    public int MinTemperatureF => 32 + (int)(MinTemperatureC / 0.5556);

    public int MaxTemperatureF => 32 + (int)(MaxTemperatureC / 0.5556);

    public string Summary { get; set; }    
}
