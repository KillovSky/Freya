namespace Freya.Iris;

/// <summary>Credenciais recusadas. Repetir a tentativa faz a Iris bloquear o IP.</summary>
public sealed class AuthException(string reason) : Exception($"Login recusado pela Iris: {reason}");
