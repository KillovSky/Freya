using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Freya.Iris;

/// <summary>Sessão autenticada, guiada pelo catálogo settings/endpoints.json.</summary>
public sealed class IrisClient : IDisposable
{
    private sealed record ApiAction(string Method, string Path, string[] Required, string? Permission);

    private readonly Config _config;
    private readonly Dictionary<string, ApiAction> _actions;
    private readonly HttpClient _http;
    private readonly SemaphoreSlim _loginLock = new(1, 1);
    private string? _session;

    public IrisClient(Config config, string catalog)
    {
        _config = config;
        _actions = JsonSerializer.Deserialize<Dictionary<string, ApiAction>>(
            File.ReadAllText(catalog), new JsonSerializerOptions(JsonSerializerDefaults.Web))!;

        var handler = new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false };
        if (!config.Iris.VerifyTls)
        {
            handler.SslOptions.RemoteCertificateValidationCallback = delegate { return true; };
        }

        _http = new HttpClient(handler) { BaseAddress = new Uri(config.Iris.Url), Timeout = TimeSpan.FromMinutes(1) };
    }

    public string? Session => _session;

    /// <summary>Executa uma ação (docs/PARAMETROS.md) e devolve o corpo da resposta.</summary>
    public async Task<byte[]> ApiAsync(string name, JsonObject parameters)
    {
        var (method, path, body) = Prepare(name, parameters);
        var session = _session ?? await LoginAsync(null);
        var response = await SendAsync(method, path, session, body);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            response = await SendAsync(method, path, await LoginAsync(session), body);
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var text = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException(
                    $"{name}: HTTP {(int)response.StatusCode} {text[..Math.Min(text.Length, 300)]}");
            }

            return await response.Content.ReadAsByteArrayAsync();
        }
    }

    public Task ReplyAsync(Message message, string text) => ApiAsync("send", new JsonObject
    {
        ["chatId"] = message.ChatId,
        // Caractere invisível: impede um parceiro de reagir a respostas.
        ["text"] = "\u200B" + text,
        ["quotedMsgKey"] = message.Data["key"]?.DeepClone(),
        ["quotedBody"] = message.Body,
        ["senderParticipant"] = message.SenderId,
    });

    /// <summary>Renova a sessão, a menos que outra tarefa já tenha substituído <paramref name="stale"/>.</summary>
    public async Task<string> LoginAsync(string? stale, CancellationToken cancellation = default)
    {
        await _loginLock.WaitAsync(cancellation);
        try
        {
            if (_session is not null && _session != stale)
            {
                return _session;
            }

            if (_config.Iris.Password.Length == 0)
            {
                throw new AuthException("defina IRIS_PASSWORD ou iris.password");
            }

            var credentials = new { username = _config.Iris.Username, password = _config.Iris.Password };
            using var response = await _http.PostAsJsonAsync("/login", credentials, cancellation);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                throw new AuthException(await response.Content.ReadAsStringAsync(cancellation));
            }

            var body = await response.Content.ReadFromJsonAsync<JsonObject>(cancellation);
            return _session = body?["sessionId"]?.GetValue<string>()
                ?? throw new HttpRequestException($"Resposta de login inválida: HTTP {(int)response.StatusCode}");
        }
        finally
        {
            _loginLock.Release();
        }
    }

    public void Dispose()
    {
        _http.Dispose();
        _loginLock.Dispose();
    }

    private (HttpMethod Method, string Path, JsonObject? Body) Prepare(string name, JsonObject input)
    {
        if (!_actions.TryGetValue(name, out var action))
        {
            throw new ArgumentException($"Ação desconhecida: {name}");
        }

        if (action.Permission is { } permission && !_config.Allows(permission))
        {
            throw new InvalidOperationException($"'{name}' exige permissions.{permission} no config.json");
        }

        var parameters = input.Where(pair => pair.Value is not null)
            .ToDictionary(pair => pair.Key, pair => pair.Value!);
        if (action.Required.FirstOrDefault(key => !parameters.ContainsKey(key)) is { } missing)
        {
            throw new ArgumentException($"'{name}' exige: {missing}");
        }

        var path = action.Path;
        foreach (var key in parameters.Keys.ToArray())
        {
            var mark = $"{{{key}}}";
            if (path.Contains(mark) && parameters.Remove(key, out var value))
            {
                path = path.Replace(mark, Uri.EscapeDataString(value.ToString()));
            }
        }

        var method = new HttpMethod(action.Method);
        if (method != HttpMethod.Get && method != HttpMethod.Delete)
        {
            var body = new JsonObject(parameters.Select(
                pair => KeyValuePair.Create<string, JsonNode?>(pair.Key, pair.Value.DeepClone())));
            return (method, path, body);
        }

        if (parameters.Count > 0)
        {
            path += "?" + string.Join('&', parameters.Select(
                pair => $"{Uri.EscapeDataString(pair.Key)}={Uri.EscapeDataString(pair.Value.ToString())}"));
        }

        return (method, path, null);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, string session, JsonObject? body)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", session);
        if (body is not null)
        {
            request.Content = JsonContent.Create(body);
        }

        return await _http.SendAsync(request);
    }
}
