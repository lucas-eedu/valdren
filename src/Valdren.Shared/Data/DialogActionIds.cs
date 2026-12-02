namespace Valdren.Shared.Data;

/// <summary>
/// Ids das ações que uma escolha de diálogo pode disparar (campo
/// <c>action</c> em <c>data/dialogs.json</c>). Fica na biblioteca
/// compartilhada porque o cliente usa o mesmo carregador; o registro do
/// servidor cobre exatamente esta lista. Cada tarefa que cria uma ação
/// (ensinar skill, aceitar missão, curar) acrescenta o id aqui e o
/// manipulador no registro.
/// </summary>
public static class DialogActionIds
{
    /// <summary><c>fechar</c>: encerra o diálogo.</summary>
    public const string Close = "fechar";

    /// <summary>Todas as ações conhecidas.</summary>
    public static IReadOnlyList<string> All { get; } = [Close];
}
