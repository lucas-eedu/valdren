namespace Valdren.Shared;

/// <summary>
/// Regras do nome de personagem, iguais no cliente e no servidor: de
/// <see cref="MinLength"/> a <see cref="MaxLength"/> caracteres, só letras
/// ASCII (<c>A-Z</c>, <c>a-z</c>) e algarismos (<c>0-9</c>).
/// </summary>
public static class CharacterNameRules
{
    /// <summary>Tamanho mínimo do nome, em caracteres.</summary>
    public const int MinLength = 3;

    /// <summary>Tamanho máximo do nome, em caracteres.</summary>
    public const int MaxLength = 16;

    /// <summary>
    /// Diz se o nome é válido. Nulo, vazio, fora do tamanho ou com qualquer
    /// caractere fora de <c>A-Z</c>, <c>a-z</c> e <c>0-9</c> (espaço, acento,
    /// hífen, sublinhado, letra não latina) é inválido.
    /// </summary>
    public static bool IsValid(string? name)
    {
        if (name is null || name.Length < MinLength || name.Length > MaxLength)
        {
            return false;
        }

        foreach (var c in name)
        {
            var allowed = c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9');
            if (!allowed)
            {
                return false;
            }
        }

        return true;
    }
}
