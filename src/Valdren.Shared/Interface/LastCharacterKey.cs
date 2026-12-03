using System.Text;

namespace Valdren.Shared.Interface;

/// <summary>
/// Chave da conta no arquivo de preferências do cliente, para lembrar o
/// último personagem usado por servidor, porta e usuário. PROVISÓRIO (ver
/// <c>docs/design/2026-12-03-valores-provisorios-selecao-de-personagem.md</c>).
/// </summary>
public static class LastCharacterKey
{
    /// <summary>
    /// Junta o host, a porta e o usuário normalizado
    /// (<see cref="AccountRules.NormalizeUsername"/>) com <c>_</c>, passa tudo
    /// para minúsculas e troca todo caractere fora de <c>[a-z0-9_]</c> por
    /// <c>_</c>. Exemplo: <c>127.0.0.1</c>, <c>7700</c>, <c>Lucas</c> dá
    /// <c>127_0_0_1_7700_lucas</c>. Host vazio ou usuário inválido devolvem
    /// <c>null</c> (nada é gravado).
    /// </summary>
    public static string? For(string? host, int port, string? username)
    {
        if (string.IsNullOrWhiteSpace(host) || !AccountRules.IsValidUsername(username))
        {
            return null;
        }

        var raw = $"{host.Trim()}_{port}_{AccountRules.NormalizeUsername(username!)}".ToLowerInvariant();
        var key = new StringBuilder(raw.Length);
        foreach (var c in raw)
        {
            key.Append(c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_' ? c : '_');
        }

        return key.ToString();
    }
}
