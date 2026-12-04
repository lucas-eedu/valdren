namespace Valdren.Shared.Interface;

/// <summary>Retorno ao vivo do nome na tela de criação de personagem.</summary>
public enum NameFeedback
{
    /// <summary>Nome vazio (ou só espaços).</summary>
    Empty,

    /// <summary>Menos de <see cref="CharacterNameRules.MinLength"/> caracteres.</summary>
    TooShort,

    /// <summary>Mais de <see cref="CharacterNameRules.MaxLength"/> caracteres.</summary>
    TooLong,

    /// <summary>Algum caractere fora de <c>A-Z</c>, <c>a-z</c> e <c>0-9</c>.</summary>
    InvalidCharacters,

    /// <summary>Passa nas regras de <see cref="CharacterNameRules"/>.</summary>
    Valid,
}

/// <summary>
/// Validação ao vivo do nome de personagem, com as regras de
/// <see cref="CharacterNameRules"/>: <c>For(x) == Valid</c> se e só se
/// <c>CharacterNameRules.IsValid(x.Trim())</c>. Função pura, sem Godot.
/// PROVISÓRIO: os textos (ver
/// <c>docs/design/2026-12-03-valores-provisorios-criacao-de-personagem.md</c>).
/// </summary>
public static class CharacterNameFeedback
{
    /// <summary>
    /// PROVISÓRIO: texto do nome vazio. Os limites vêm de
    /// <see cref="CharacterNameRules.MinLength"/> e <see cref="CharacterNameRules.MaxLength"/>.
    /// </summary>
    public static readonly string EmptyText =
        $"Use de {CharacterNameRules.MinLength} a {CharacterNameRules.MaxLength} letras ou números.";

    /// <summary>PROVISÓRIO: texto do nome curto (limite de <see cref="CharacterNameRules.MinLength"/>).</summary>
    public static readonly string TooShortText =
        $"Nome curto demais: use ao menos {CharacterNameRules.MinLength} caracteres.";

    /// <summary>PROVISÓRIO: texto do nome longo (limite de <see cref="CharacterNameRules.MaxLength"/>).</summary>
    public static readonly string TooLongText =
        $"Nome longo demais: use até {CharacterNameRules.MaxLength} caracteres.";

    /// <summary>PROVISÓRIO: texto do caractere inválido.</summary>
    public const string InvalidCharactersText = "Use só letras sem acento e números, sem espaços.";

    /// <summary>PROVISÓRIO: texto do nome válido; não promete que o nome está livre.</summary>
    public const string ValidText = "Nome disponível para tentar.";

    /// <summary>O retorno do texto digitado, já sem espaços nas pontas.</summary>
    public static NameFeedback For(string? text)
    {
        var name = (text ?? string.Empty).Trim();
        if (name.Length == 0)
        {
            return NameFeedback.Empty;
        }

        foreach (var c in name)
        {
            var allowed = c is (>= 'A' and <= 'Z') or (>= 'a' and <= 'z') or (>= '0' and <= '9');
            if (!allowed)
            {
                return NameFeedback.InvalidCharacters;
            }
        }

        if (name.Length < CharacterNameRules.MinLength)
        {
            return NameFeedback.TooShort;
        }

        if (name.Length > CharacterNameRules.MaxLength)
        {
            return NameFeedback.TooLong;
        }

        return NameFeedback.Valid;
    }

    /// <summary>O texto PROVISÓRIO de cada retorno.</summary>
    public static string Text(NameFeedback feedback) => feedback switch
    {
        NameFeedback.Empty => EmptyText,
        NameFeedback.TooShort => TooShortText,
        NameFeedback.TooLong => TooLongText,
        NameFeedback.InvalidCharacters => InvalidCharactersText,
        NameFeedback.Valid => ValidText,
        _ => throw new ArgumentOutOfRangeException(nameof(feedback), feedback, null),
    };
}
