using System.Text.Json;

namespace Freya;

public sealed record ServerSettings(string Url, string Username, string Password, bool VerifyTls);

public sealed record CommandSettings(string[] Prefixes, string[] Owners, bool UnknownReply, bool FromMe = false);

public sealed record UpdateSettings(int IntervalSeconds);

/// <summary>Conteúdo de settings/config.json, com as variáveis IRIS_* aplicadas.</summary>
public sealed record Config(ServerSettings Iris, CommandSettings Commands, Dictionary<string, bool> Permissions, UpdateSettings? Updates = null)
{
    public TimeSpan UpdateInterval => TimeSpan.FromSeconds(Updates?.IntervalSeconds ?? 3600);

    public static Config Load(string path)
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        var config = JsonSerializer.Deserialize<Config>(File.ReadAllText(path), options)
            ?? throw new InvalidDataException($"{path} está vazio.");

        var iris = config.Iris;
        return config with
        {
            Iris = iris with
            {
                Url = Setting("IRIS_URL", iris.Url).TrimEnd('/'),
                Username = Setting("IRIS_USERNAME", iris.Username),
                Password = Setting("IRIS_PASSWORD", iris.Password),
            },
        };
    }

    public bool Allows(string permission) => Permissions.GetValueOrDefault(permission);

    private static string Setting(string variable, string fallback) =>
        Environment.GetEnvironmentVariable(variable) is { Length: > 0 } value ? value : fallback;
}
