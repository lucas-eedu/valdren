namespace Valdren.Shared.Data;

/// <summary>Tipo de um campo dos elementos de uma coleção.</summary>
public enum DataFieldKind
{
    /// <summary>Texto não vazio.</summary>
    Text,

    /// <summary>Número inteiro (32 bits).</summary>
    Integer,

    /// <summary>Texto que precisa ser um dos <see cref="DataFieldSpec.AllowedValues"/>.</summary>
    Choice,

    /// <summary>Texto que precisa ser o id de um elemento de <see cref="DataFieldSpec.ReferencedCollection"/>.</summary>
    Reference,

    /// <summary>
    /// Lista não vazia de objetos. A forma de cada objeto não é conferida aqui:
    /// fica com uma validação própria do arquivo (por exemplo os efeitos de
    /// <c>data/skills.json</c>).
    /// </summary>
    ObjectList,

    /// <summary>Booleano (<c>true</c> ou <c>false</c>).</summary>
    Boolean,

    /// <summary>
    /// Lista não vazia de textos, cada um o id de um elemento de
    /// <see cref="DataFieldSpec.ReferencedCollection"/>, sem repetição. Os
    /// erros de cada elemento saem no campo <c>&lt;nome&gt;[n]</c>.
    /// </summary>
    ReferenceList,

    /// <summary>
    /// Objeto. A forma do objeto não é conferida aqui: fica com uma validação
    /// própria do arquivo (por exemplo os bônus de <c>data/items.json</c>).
    /// </summary>
    Object,
}

/// <summary>
/// Especificação de um campo dos elementos de uma coleção. O campo <c>id</c>
/// não entra aqui: todo elemento tem <c>id</c> obrigatório, na convenção de
/// <see cref="GameDataLoader.IsValidId"/>.
/// </summary>
/// <param name="Name">Nome do campo no JSON (inglês, camelCase).</param>
/// <param name="Kind">Tipo do campo.</param>
/// <param name="Required">Se o campo é obrigatório.</param>
/// <param name="AllowedValues">Valores aceitos, para <see cref="DataFieldKind.Choice"/>.</param>
/// <param name="ReferencedCollection">
/// Coleção alvo (por exemplo <c>classes</c>), para <see cref="DataFieldKind.Reference"/>
/// e <see cref="DataFieldKind.ReferenceList"/>.
/// </param>
/// <param name="MinValue">Menor valor aceito, para <see cref="DataFieldKind.Integer"/>.</param>
/// <param name="AtLeastField">Outro campo inteiro do mesmo elemento que este não pode ser menor que ele.</param>
public sealed record DataFieldSpec(
    string Name,
    DataFieldKind Kind,
    bool Required = true,
    IReadOnlyList<string>? AllowedValues = null,
    string? ReferencedCollection = null,
    int? MinValue = null,
    string? AtLeastField = null);

/// <summary>
/// Especificação de um arquivo de <c>data/</c>: envelope
/// <c>{"provisorio": true, "&lt;coleção&gt;": [...]}</c>, com a chave da
/// coleção igual ao nome do arquivo sem extensão.
/// </summary>
/// <param name="Collection">Nome da coleção (por exemplo <c>classes</c>); o arquivo é <c>&lt;coleção&gt;.json</c>.</param>
/// <param name="Fields">Campos dos elementos, além do <c>id</c>.</param>
public sealed record DataFileSpec(string Collection, IReadOnlyList<DataFieldSpec> Fields)
{
    /// <summary>Nome do arquivo: a coleção com <c>.json</c>.</summary>
    public string FileName => Collection + ".json";
}
