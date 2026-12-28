using System.Threading.Channels;
using Freya;
using Freya.Commands;
using Freya.Iris;

const int Workers = 4;

var config = Config.Load("settings/config.json");
using var client = new IrisClient(config, "settings/endpoints.json");
var commands = new CommandRegistry(client, config);

using var shutdown = new CancellationTokenSource();
Console.CancelKeyPress += (_, args) =>
{
    args.Cancel = true;
    shutdown.Cancel();
};

if (config.UpdateInterval > TimeSpan.Zero)
{
    _ = UpdateChecker.WatchAsync(config.UpdateInterval, shutdown.Token);
}

var queue = Channel.CreateBounded<Message>(256);
var workers = Enumerable.Range(0, Workers).Select(_ => Task.Run(async () =>
{
    await foreach (var message in queue.Reader.ReadAllAsync())
    {
        await commands.DispatchAsync(message);
    }
})).ToArray();

try
{
    await new EventStream(client, config).ListenAsync(message =>
    {
        var wanted = !message.FromMe || (config.Commands.FromMe && !message.Body.StartsWith('\u200B'));
        if (wanted && !queue.Writer.TryWrite(message))
        {
            Console.Error.WriteLine($"Fila cheia: mensagem {message.Id} descartada.");
        }
    }, shutdown.Token);
}
catch (AuthException error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
catch (OperationCanceledException)
{
    Console.WriteLine("Encerrando.");
}

queue.Writer.Complete();
await Task.WhenAll(workers);
return 0;
