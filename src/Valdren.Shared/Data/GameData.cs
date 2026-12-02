using System.Diagnostics.CodeAnalysis;

namespace Valdren.Shared.Data;

/// <summary>
/// Dados do jogo já validados (classes e monstros), na ordem dos arquivos e
/// indexados por id com comparação exata (ordinal). Imutável: pode ser lido de
/// qualquer thread. Montado por <see cref="GameDataLoader"/>.
/// </summary>
public sealed class GameData
{
    private readonly Dictionary<string, ClassData> _classes = new(StringComparer.Ordinal);
    private readonly Dictionary<string, MonsterData> _monsters = new(StringComparer.Ordinal);

    /// <summary>Monta o conjunto. Ids repetidos numa coleção são recusados.</summary>
    /// <exception cref="ArgumentException">Id repetido.</exception>
    public GameData(IEnumerable<ClassData> classes, IEnumerable<MonsterData> monsters)
    {
        ArgumentNullException.ThrowIfNull(classes);
        ArgumentNullException.ThrowIfNull(monsters);

        var classList = classes.ToArray();
        foreach (var item in classList)
        {
            _classes.Add(item.Id, item);
        }

        var monsterList = monsters.ToArray();
        foreach (var item in monsterList)
        {
            _monsters.Add(item.Id, item);
        }

        Classes = classList;
        Monsters = monsterList;
    }

    /// <summary>Classes, na ordem de <c>data/classes.json</c>.</summary>
    public IReadOnlyList<ClassData> Classes { get; }

    /// <summary>Monstros, na ordem de <c>data/monsters.json</c>.</summary>
    public IReadOnlyList<MonsterData> Monsters { get; }

    /// <summary>Classe pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetClass(string? id, [NotNullWhen(true)] out ClassData? found)
    {
        if (id is not null && _classes.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }

    /// <summary>
    /// Diz se o texto é o id de uma classe, com comparação exata (ordinal):
    /// <c>DK</c>, nulo ou vazio são inválidos.
    /// </summary>
    public bool IsClass(string? id) => TryGetClass(id, out _);

    /// <summary>Nome de exibição da classe; o próprio id quando a classe não existe.</summary>
    public string ClassDisplayName(string id) => TryGetClass(id, out var item) ? item.Name : id;

    /// <summary>Monstro pelo id, com comparação exata; <c>false</c> para id desconhecido ou nulo.</summary>
    public bool TryGetMonster(string? id, [NotNullWhen(true)] out MonsterData? found)
    {
        if (id is not null && _monsters.TryGetValue(id, out var item))
        {
            found = item;
            return true;
        }

        found = null;
        return false;
    }
}
