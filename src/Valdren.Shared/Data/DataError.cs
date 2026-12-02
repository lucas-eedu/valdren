namespace Valdren.Shared.Data;

/// <summary>
/// Um erro encontrado na carga dos dados. O texto (<see cref="ToString"/>)
/// junta as partes presentes com <c>": "</c>, por exemplo
/// <c>monsters.json: saqueador: behavior: valor 'bravo' não é passivo, defensivo nem agressivo</c>.
/// </summary>
/// <param name="File">Nome do arquivo (por exemplo <c>monsters.json</c>).</param>
/// <param name="Item">Id do elemento, ou a posição <c>[n]</c> quando o id falta ou é inválido; <c>null</c> para erro do arquivo ou do envelope.</param>
/// <param name="Field">Campo com problema; <c>null</c> para erro do arquivo ou do elemento inteiro.</param>
/// <param name="Message">Descrição do problema, em português.</param>
public sealed record DataError(string File, string? Item, string? Field, string Message)
{
    /// <inheritdoc/>
    public override string ToString()
    {
        var parts = new List<string> { File };
        if (Item is not null)
        {
            parts.Add(Item);
        }

        if (Field is not null)
        {
            parts.Add(Field);
        }

        parts.Add(Message);
        return string.Join(": ", parts);
    }
}
