namespace Valdren.Shared.ActionBar;

/// <summary>Se uma tecla pode ser de um espaço da barra.</summary>
public enum ActionBarKeyCheck
{
    /// <summary>Pode.</summary>
    Allowed,

    /// <summary>Já tem outra função no cliente (andar, falar, janelas, Esc, Enter, Tab).</summary>
    Reserved,

    /// <summary>Não é uma das teclas aceitas (letra, número, <c>-</c>, <c>=</c> ou F1 a F12).</summary>
    NotAllowed,
}

/// <summary>
/// Mapa de teclas da barra de ação, puro e testável (ver
/// <c>docs/tecnico/barra-de-acao.md</c>): uma tecla física por espaço, pelo
/// nome em texto (<c>"1"</c>, <c>"Minus"</c>, <c>"F7"</c>, <c>"Q"</c>), sem
/// tipos do Godot. Trocar para uma tecla que já é de outro espaço troca as
/// duas. O texto salvo é a lista das 24 teclas separadas por vírgula; texto
/// inválido volta ao padrão.
/// </summary>
public sealed class ActionBarKeymap
{
    /// <summary>
    /// PROVISÓRIO: teclas padrão, na ordem dos espaços: <c>1</c> a <c>6</c>,
    /// <c>F1</c> a <c>F6</c>, <c>7</c>, <c>8</c>, <c>9</c>, <c>0</c>,
    /// <c>-</c>, <c>=</c> e <c>F7</c> a <c>F12</c>.
    /// </summary>
    public static IReadOnlyList<string> DefaultKeys { get; } =
    [
        "1", "2", "3", "4", "5", "6",
        "F1", "F2", "F3", "F4", "F5", "F6",
        "7", "8", "9", "0", "Minus", "Equal",
        "F7", "F8", "F9", "F10", "F11", "F12",
    ];

    /// <summary>
    /// PROVISÓRIO: teclas que já têm função no cliente: W, A, S, D (andar),
    /// F (falar), I, C, L, M, K (janelas), Tab, Esc, Enter e o Enter do
    /// teclado numérico.
    /// </summary>
    public static IReadOnlyList<string> ReservedKeys { get; } =
        ["W", "A", "S", "D", "F", "I", "C", "L", "M", "K", "Tab", "Escape", "Enter", "KpEnter"];

    private readonly string[] _keys = [.. DefaultKeys];

    /// <summary>Tecla de cada espaço, na ordem dos espaços.</summary>
    public IReadOnlyList<string> Keys => _keys;

    /// <summary>Tecla do espaço; <c>""</c> fora da barra.</summary>
    public string KeyAt(int slot) => ActionBar.IsValidSlot(slot) ? _keys[slot] : string.Empty;

    /// <summary>Espaço da tecla; −1 quando a tecla não é de nenhum espaço.</summary>
    public int SlotForKey(string? key) => key is null ? -1 : Array.IndexOf(_keys, key);

    /// <summary>Se a tecla pode ser de um espaço.</summary>
    public static ActionBarKeyCheck Check(string? key)
    {
        if (string.IsNullOrEmpty(key))
        {
            return ActionBarKeyCheck.NotAllowed;
        }

        if (ReservedKeys.Contains(key, StringComparer.Ordinal))
        {
            return ActionBarKeyCheck.Reserved;
        }

        return IsAcceptedName(key) ? ActionBarKeyCheck.Allowed : ActionBarKeyCheck.NotAllowed;
    }

    /// <summary>
    /// Troca a tecla do espaço. Tecla de outro espaço: os dois trocam.
    /// Tecla reservada ou não aceita, ou espaço fora da barra: nada muda.
    /// </summary>
    /// <param name="slot">Espaço.</param>
    /// <param name="key">Nome da tecla.</param>
    /// <param name="swappedSlot">Espaço que ficou com a tecla antiga; −1 sem troca.</param>
    public ActionBarKeyCheck TryAssign(int slot, string? key, out int swappedSlot)
    {
        swappedSlot = -1;
        var check = Check(key);
        if (check != ActionBarKeyCheck.Allowed || !ActionBar.IsValidSlot(slot))
        {
            return check == ActionBarKeyCheck.Allowed ? ActionBarKeyCheck.NotAllowed : check;
        }

        var other = SlotForKey(key);
        if (other >= 0 && other != slot)
        {
            _keys[other] = _keys[slot];
            swappedSlot = other;
        }

        _keys[slot] = key!;
        return ActionBarKeyCheck.Allowed;
    }

    /// <summary>Volta às teclas padrão.</summary>
    public void ResetToDefault()
    {
        for (var i = 0; i < _keys.Length; i++)
        {
            _keys[i] = DefaultKeys[i];
        }
    }

    /// <summary>Texto salvo: as 24 teclas, na ordem dos espaços, separadas por vírgula.</summary>
    public string Serialize() => string.Join(",", _keys);

    /// <summary>
    /// Lê o texto salvo. Texto nulo, com quantidade errada de teclas, com
    /// tecla reservada, não aceita ou repetida: volta ao padrão inteiro.
    /// </summary>
    public static ActionBarKeymap Parse(string? text)
    {
        var map = new ActionBarKeymap();
        if (string.IsNullOrWhiteSpace(text))
        {
            return map;
        }

        var parts = text.Split(',');
        if (parts.Length != ActionBar.SlotCount
            || parts.Any(p => Check(p) != ActionBarKeyCheck.Allowed)
            || parts.Distinct(StringComparer.Ordinal).Count() != parts.Length)
        {
            return map;
        }

        for (var i = 0; i < parts.Length; i++)
        {
            map._keys[i] = parts[i];
        }

        return map;
    }

    /// <summary>Texto curto da tecla no canto do espaço: <c>Minus</c> vira <c>-</c>, <c>Equal</c> vira <c>=</c>.</summary>
    public static string Label(string? key) => key switch
    {
        null => string.Empty,
        "Minus" => "-",
        "Equal" => "=",
        _ => key,
    };

    private static bool IsAcceptedName(string key)
    {
        if (key.Length == 1)
        {
            var c = key[0];
            return c is (>= 'A' and <= 'Z') or (>= '0' and <= '9');
        }

        if (key is "Minus" or "Equal")
        {
            return true;
        }

        return key.Length is 2 or 3
            && key[0] == 'F'
            && int.TryParse(key.AsSpan(1), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n)
            && n is >= 1 and <= 12
            && key[1] != '0';
    }
}
