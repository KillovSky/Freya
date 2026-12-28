using System.Text.Json;

namespace Freya;

/// <summary>Avisa quando há outra versão publicada.</summary>
public static class UpdateChecker
{
    private const string Remote = "https://raw.githubusercontent.com/KillovSky/Freya/main/package.json";

    private static readonly string[] Keys = ["version", "build_date", "build_name"];

    public static async Task WatchAsync(TimeSpan interval, CancellationToken cancellation)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await CheckAsync(http, cancellation);
            }
            catch (Exception error) when (!cancellation.IsCancellationRequested)
            {
                Console.Error.WriteLine($"Não foi possível verificar a versão: {error.Message}");
            }
        }
        while (await timer.WaitForNextTickAsync(cancellation));
    }

    private static async Task CheckAsync(HttpClient http, CancellationToken cancellation)
    {
        using var local = JsonDocument.Parse(await File.ReadAllTextAsync("package.json", cancellation));
        using var published = JsonDocument.Parse(await http.GetStringAsync(Remote, cancellation));
        if (Keys.Any(key => Field(local, key) != Field(published, key)))
        {
            Console.WriteLine($"Versão publicada: {Field(published, "version")} https://github.com/KillovSky/Freya");
        }
    }

    private static string Field(JsonDocument release, string key) =>
        release.RootElement.TryGetProperty(key, out var value) ? value.ToString() : "";
}
