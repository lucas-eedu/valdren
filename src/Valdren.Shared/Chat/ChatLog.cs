namespace Valdren.Shared.Chat;

/// <summary>
/// Histórico do chat no cliente: as últimas <see cref="Capacity"/> linhas, em
/// ordem de chegada; ao passar do limite, a mais antiga sai primeiro. Sem
/// Godot: a janela lê <see cref="Lines"/> e se refaz quando
/// <see cref="Version"/> muda.
/// </summary>
public sealed class ChatLog
{
    /// <summary>
    /// Máximo de linhas guardadas. PROVISÓRIO: ver
    /// <c>docs/design/2026-12-02-valores-provisorios-interface-de-chat-e-grupo.md</c>.
    /// </summary>
    public const int Capacity = 100;

    private readonly LinkedList<ChatLine> _lines = new();

    /// <summary>Muda a cada <see cref="Add"/> e <see cref="Clear"/>.</summary>
    public int Version { get; private set; }

    /// <summary>Quantidade de linhas guardadas.</summary>
    public int Count => _lines.Count;

    /// <summary>As linhas, da mais antiga para a mais nova (cópia).</summary>
    public IReadOnlyList<ChatLine> Lines => _lines.ToArray();

    /// <summary>Acrescenta a linha no fim; acima de <see cref="Capacity"/>, tira a mais antiga.</summary>
    public void Add(ChatLine line)
    {
        ArgumentNullException.ThrowIfNull(line);

        _lines.AddLast(line);
        while (_lines.Count > Capacity)
        {
            _lines.RemoveFirst();
        }

        Version++;
    }

    /// <summary>Apaga todas as linhas.</summary>
    public void Clear()
    {
        _lines.Clear();
        Version++;
    }
}
