using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace Freya.Iris;

/// <summary>Eventos da Iris via Socket.IO (Engine.IO v4) sobre WebSocket.</summary>
public sealed class EventStream(IrisClient client, Config config)
{
    /// <summary>Entrega cada mensagem, reconectando com espera exponencial.</summary>
    public async Task ListenAsync(Action<Message> handle, CancellationToken cancellation)
    {
        var delay = TimeSpan.FromSeconds(1);
        while (true)
        {
            try
            {
                await ConsumeAsync(message =>
                {
                    delay = TimeSpan.FromSeconds(1);
                    handle(message);
                }, cancellation);
            }
            catch (Exception error) when (error is not AuthException && !cancellation.IsCancellationRequested)
            {
                Console.Error.WriteLine($"Sem conexão ({error.Message}). Nova tentativa em {delay.TotalSeconds}s.");
            }

            await Task.Delay(delay, cancellation);
            delay = TimeSpan.FromSeconds(Math.Min(delay.TotalSeconds * 2, 60));
        }
    }

    private async Task ConsumeAsync(Action<Message> handle, CancellationToken cancellation)
    {
        // A Iris pode ter reiniciado desde a última conexão, então a sessão é renovada.
        var session = await client.LoginAsync(client.Session, cancellation);
        using var socket = new ClientWebSocket();
        socket.Options.SetRequestHeader("Cookie", $"terminal_sid={session}");
        if (!config.Iris.VerifyTls)
        {
            socket.Options.RemoteCertificateValidationCallback = delegate { return true; };
        }

        var address = new Uri($"ws{config.Iris.Url[4..]}/socket.io/?EIO=4&transport=websocket");
        await socket.ConnectAsync(address, cancellation);

        while (true)
        {
            var frame = await ReceiveAsync(socket, cancellation);
            switch (frame)
            {
                case "2":
                    await SendAsync(socket, "3", cancellation);
                    break;
                case ['0', ..]:
                    await SendAsync(socket, "40", cancellation);
                    break;
                case ['4', '0', ..]:
                    Console.WriteLine("Conectado à Iris.");
                    break;
                case ['4', '1' or '4', ..]:
                    throw new WebSocketException("conexão encerrada pela Iris");
                case ['4', '2', ..]:
                    Deliver(frame[2..], handle);
                    break;
            }
        }
    }

    private void Deliver(string payload, Action<Message> handle)
    {
        if (JsonNode.Parse(payload) is not JsonArray { Count: > 0 } packet)
        {
            return;
        }

        switch (packet[0]?.GetValue<string>())
        {
            case "error":
                throw new WebSocketException("sessão recusada");
            case "whatsapp:message" when packet.Count > 1 && packet[1] is JsonObject data:
                handle(Message.Parse(data, config.Commands));
                break;
        }
    }

    private static async Task<string> ReceiveAsync(ClientWebSocket socket, CancellationToken cancellation)
    {
        // A Iris envia um ping a cada 25 s; 90 s de silêncio significam conexão perdida.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        timeout.CancelAfter(TimeSpan.FromSeconds(90));

        using var frame = new MemoryStream();
        var buffer = new byte[8192];
        ValueWebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer.AsMemory(), timeout.Token);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("conexão encerrada pelo servidor");
            }

            frame.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(frame.GetBuffer(), 0, (int)frame.Length);
    }

    private static ValueTask SendAsync(ClientWebSocket socket, string frame, CancellationToken cancellation) =>
        socket.SendAsync(Encoding.UTF8.GetBytes(frame).AsMemory(), WebSocketMessageType.Text, true, cancellation);
}
