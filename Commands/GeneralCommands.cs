using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Freya.Iris;

namespace Freya.Commands;

internal sealed class GeneralCommands(IrisClient client, Func<IEnumerable<string>> names)
{
    private static readonly JsonSerializerOptions Readable = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public Task MenuAsync(Message message) => client.ReplyAsync(
        message, "Comandos Freya:\n" + string.Join('\n', names().Select(name => message.Prefix + name)));

    public async Task PingAsync(Message message)
    {
        await client.ApiAsync("react", new JsonObject
        {
            ["chatId"] = message.ChatId,
            ["msgId"] = message.Id,
            ["emoji"] = "🏓",
            ["remoteJid"] = message.Data["key"]?["remoteJid"]?.DeepClone(),
            ["senderId"] = message.SenderId,
        });
        await client.ReplyAsync(message, "Pong! (C#)");
    }

    public Task ShowEnvAsync(Message message) =>
        client.ReplyAsync(message, CommandRegistry.Truncate(message.ToEnv().ToJsonString(Readable)));

    public async Task GroupAsync(Message message)
    {
        if (!message.IsGroup)
        {
            await client.ReplyAsync(message, "Use em um grupo.");
            return;
        }

        var data = await client.ApiAsync("group", new JsonObject { ["chatId"] = message.ChatId });
        var group = JsonNode.Parse(Encoding.UTF8.GetString(data))?["group"];
        await client.ReplyAsync(
            message, $"{group?["name"]}: {group?["memberCount"]} membros, prefixo {group?["prefix"]}");
    }
}
