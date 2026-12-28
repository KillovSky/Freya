using Freya.Iris;

namespace Freya.Commands;

public sealed class CommandRegistry
{
    private sealed record Command(Func<Message, Task> Run, bool OwnerOnly = false);

    private static readonly string[] Triggers = ["csharp test 123 +@", "csharptest123+@"];

    private readonly Dictionary<string, Command> _commands = [];
    private readonly IrisClient _client;
    private readonly Config _config;

    public CommandRegistry(IrisClient client, Config config)
    {
        _client = client;
        _config = config;

        var general = new GeneralCommands(client, () => _commands.Keys);
        var owner = new OwnerCommands(client);
        _commands.Add("csmenu", new(general.MenuAsync));
        _commands.Add("csping", new(general.PingAsync));
        _commands.Add("csenv", new(general.ShowEnvAsync));
        _commands.Add("csgrupo", new(general.GroupAsync));
        _commands.Add("csapi", new(owner.ApiAsync, OwnerOnly: true));
    }

    public async Task DispatchAsync(Message message)
    {
        try
        {
            await RouteAsync(message);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine($"Falha ao responder: {error.Message}");
        }
    }

    public static string Truncate(string text) => text.Length <= 3500
        ? text
        : text[..(char.IsHighSurrogate(text[3499]) ? 3499 : 3500)];

    private async Task RouteAsync(Message message)
    {
        if (Triggers.Any(trigger => message.Body.Contains(trigger, StringComparison.OrdinalIgnoreCase)))
        {
            await _client.ReplyAsync(message, "✔️ OK!");
            return;
        }

        if (message.Command.Length == 0)
        {
            return;
        }

        if (!_commands.TryGetValue(message.Command, out var command))
        {
            if (_config.Commands.UnknownReply)
            {
                await _client.ReplyAsync(message, "Esse comando não existe ainda!");
            }

            return;
        }

        if (command.OwnerOnly && !message.IsOwner)
        {
            return;
        }

        try
        {
            await command.Run(message);
        }
        catch (Exception error)
        {
            await _client.ReplyAsync(message, Truncate($"❌ {error.Message}"));
        }
    }
}
