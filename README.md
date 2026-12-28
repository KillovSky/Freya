# Freya

Plugin em C# para a [Iris](https://github.com/KillovSky/Iris) 2.0. Roda em um processo separado, recebe as mensagens por Socket.IO e usa os recursos da Iris pela API REST.

## Requisitos

- SDK do .NET 11. Não há pacotes NuGet.
- Iris 2.0 em execução, com o plugin `iris/terminal` ativo (porta HTTP 3000 por padrão).

## Uso

1. Em `settings/config.json`, preencha `commands.owners` com o seu número (DDI e DDD, só dígitos).
2. Informe a `secretKey` da Iris em `IRIS_PASSWORD`. Se o usuário não for `User`, defina `IRIS_USERNAME`.
3. Dentro desta pasta:

```bash
export IRIS_PASSWORD='sua-senha'
dotnet run -c Release
```

Envie `!csping` em um chat para testar.

## Comandos

| Comando | O que faz |
|---|---|
| `!csmenu` | Lista os comandos |
| `!csping` | Reage e responde |
| `!csenv` | Mostra os dados da mensagem |
| `!csgrupo` | Resumo do grupo |
| `!csapi <ação> {json}` | Qualquer ação do catálogo (somente donos) |

## Criando um comando

```csharp
// Commands/GeneralCommands.cs
public Task HelloAsync(Message message) =>
    client.ReplyAsync(message, $"Olá, {message.Data["senderName"]}!");

// no construtor de CommandRegistry
_commands.Add("ola", new(general.HelloAsync));
```

Os recursos da Iris são chamadas do catálogo:

```csharp
await client.ApiAsync("presence", new JsonObject { ["chatId"] = message.ChatId, ["presence"] = "composing" });
```

Ações, parâmetros e configuração: [docs/PARAMETROS.md](docs/PARAMETROS.md). Conexão: [docs/PROTOCOLO.md](docs/PROTOCOLO.md).

## Estrutura

```
Program.cs       fila e ciclo de vida
Config.cs        configuração
UpdateChecker.cs verificação de versão
Iris/            cliente REST, eventos Socket.IO e mensagem
Commands/        registro e comandos
settings/   configuração e catálogo de ações
docs/       referência
```

## Segurança

Ações administrativas exigem `permissions.admin`; o shell no servidor da Iris exige `permissions.exec`. Ambas vêm desligadas. Fora de `localhost`, use HTTPS.

## Licença

MIT. Veja [LICENSE](LICENSE).
