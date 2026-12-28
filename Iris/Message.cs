using System.Text.Json.Nodes;

namespace Freya.Iris;

/// <summary>Evento da Iris acrescido dos campos de comando.</summary>
public sealed record Message(JsonObject Data, string Prefix, string Command, string Arg, bool IsOwner)
{
    public string Id => Text("id");
    public string ChatId => Text("chatId");
    public string SenderId => Text("senderId");
    public string Body => Text("body");
    public bool IsGroup => Flag("isGroup");
    public bool FromMe => Flag("fromMe");

    public static Message Parse(JsonObject data, CommandSettings settings)
    {
        var body = data["body"]?.GetValue<string>() ?? "";
        var prefix = settings.Prefixes.FirstOrDefault(
            candidate => candidate.Length > 0 && body.StartsWith(candidate, StringComparison.Ordinal)) ?? "";
        var rest = prefix.Length > 0 ? body[prefix.Length..].TrimStart() : "";
        var end = rest.AsSpan().IndexOfAny(" \t\r\n");
        var command = end < 0 ? rest : rest[..end];
        var arg = end < 0 ? "" : rest[end..].TrimStart();

        var sender = Number(data["senderId"]?.GetValue<string>() ?? "");
        var isOwner = settings.Owners.Any(owner => Number(owner) == sender);
        return new Message(data, prefix, command.ToLowerInvariant(), arg, isOwner);
    }

    public JsonObject ToEnv()
    {
        var env = (JsonObject)Data.DeepClone();
        env["isCmd"] = Command.Length > 0;
        env["prefix"] = Prefix;
        env["command"] = Command;
        env["arg"] = Arg;
        env["args"] = new JsonArray([.. Arg.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            .Select(word => (JsonNode?)JsonValue.Create(word))]);
        env["isOwner"] = IsOwner;
        return env;
    }

    private string Text(string key) => Data[key]?.GetValue<string>() ?? "";

    private bool Flag(string key) => Data[key]?.GetValue<bool>() ?? false;

    private static string Number(string jid) => jid.Split('@', ':')[0];
}
