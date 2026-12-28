using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Freya.Iris;

namespace Freya.Commands;

internal sealed class OwnerCommands(IrisClient client)
{
    /// <summary>!csapi &lt;ação&gt; {json} dá acesso a todo o catálogo.</summary>
    public async Task ApiAsync(Message message)
    {
        var parts = message.Arg.Split(' ', 2);
        var data = await client.ApiAsync(parts[0], ParseObject(parts.Length > 1 ? parts[1] : "{}"));
        var text = parts[0] == "media" ? $"{data.Length} bytes" : Encoding.UTF8.GetString(data);
        await client.ReplyAsync(message, CommandRegistry.Truncate(text));
    }

    private static JsonObject ParseObject(string raw)
    {
        try
        {
            if (JsonNode.Parse(raw) is JsonObject parameters)
            {
                return parameters;
            }
        }
        catch (JsonException)
        {
            // tratado abaixo com uma mensagem legível
        }

        throw new ArgumentException("Parâmetros: esperado um objeto JSON");
    }
}
