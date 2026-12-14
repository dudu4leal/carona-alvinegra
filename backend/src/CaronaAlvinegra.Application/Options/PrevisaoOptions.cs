namespace CaronaAlvinegra.Application.Options;

public sealed class PrevisaoOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public int TimeoutSeconds { get; set; } = 10;
}
