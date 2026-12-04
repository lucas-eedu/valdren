using System;
using System.Globalization;
using Godot;
using Valdren.Client.Screens;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Data;
using Valdren.Shared.Items;

namespace Valdren.Client;

/// <summary>De onde veio o que foi solto num espaço da barra.</summary>
public enum ActionBarDropSource
{
    /// <summary>Outro espaço da barra (o índice é o espaço de origem).</summary>
    Slot,

    /// <summary>Uma skill do livro de skills (o id é o da skill).</summary>
    Skill,

    /// <summary>Um item do inventário (o id é o do item; só consumível é aceito).</summary>
    Item,
}

/// <summary>
/// Um espaço da barra de ação (ver <c>docs/tecnico/barra-de-acao.md</c>):
/// fundo, ícone (skill pelo <see cref="SkillIconTextures"/>, consumível pelo
/// <see cref="ItemIconTextures"/>), a tecla no canto, a recarga radial com os
/// segundos (<see cref="CooldownSweep"/>), o contador dos consumíveis (ícone
/// esmaecido com 0), o tom vermelho da falta de mana e a moldura dourada do
/// uso automático. Trata o clique esquerdo (usa), o direito (liga ou desliga
/// o automático), a dica e o arrastar e soltar nativo do Godot. Não muda nada
/// por conta própria: avisa o <see cref="ActionBarHud"/> pelos eventos, e a
/// tela só muda com a resposta do servidor. Valores PROVISÓRIOS em
/// <c>docs/design/2026-12-04-valores-provisorios-barra-de-acao.md</c>.
/// </summary>
public partial class ActionBarSlotControl : Control
{
    /// <summary>Chave do arrastar começado num espaço da barra (o valor é o espaço).</summary>
    public const string SlotDragKey = "actionBarSlot";

    /// <summary>Chave do arrastar começado no livro de skills (o valor é o id da skill).</summary>
    public const string SkillDragKey = "skillId";

    /// <summary>Camada da recarga: preto a 60 %. PROVISÓRIO.</summary>
    public static readonly Color CooldownColor = new(0f, 0f, 0f, 0.6f);

    /// <summary>Tom da falta de mana: a cor da vida do HUD a 50 %. PROVISÓRIO.</summary>
    public static readonly Color NoManaColor = new(CombatHud.HpColor, 0.5f);

    /// <summary>Fundo do espaço. PROVISÓRIO: o das barras do HUD.</summary>
    public static readonly Color SlotBackgroundColor = CombatHud.BarBackgroundColor;

    /// <summary>Borda comum do espaço. PROVISÓRIO.</summary>
    public static readonly Color SlotBorderColor = new(0.5f, 0.5f, 0.5f);

    /// <summary>Moldura do uso automático: dourado <c>#e0c050</c>, 2 px. PROVISÓRIO.</summary>
    public static readonly Color AutoUseColor = Color.FromHtml("#e0c050");

    /// <summary>Modulação do ícone do consumível sem estoque. PROVISÓRIO.</summary>
    public static readonly Color EmptyStockModulate = new(1f, 1f, 1f, 0.35f);

    /// <summary>Tamanho da fonte da tecla, em pixels. PROVISÓRIO.</summary>
    public const int KeyFontSize = 10;

    /// <summary>Tamanho da fonte do contador, em pixels. PROVISÓRIO.</summary>
    public const int CountFontSize = 10;

    /// <summary>Tamanho da fonte dos segundos da recarga, em pixels. PROVISÓRIO.</summary>
    public const int CooldownFontSize = 14;

    // Passo da amostragem do setor da recarga, em graus.
    private const float SweepStepDegrees = 4f;

    private bool _dragging;

    /// <summary>Espaço da barra (0 a 23).</summary>
    public int SlotIndex { get; set; }

    /// <summary>Quem fornece o estado (barra, inventário, teclas, mana); <c>null</c> desenha vazio.</summary>
    public ActionBarHud? Hud { get; set; }

    /// <summary>Clique esquerdo: faz o mesmo que a tecla do espaço.</summary>
    public event Action<int>? Pressed;

    /// <summary>Clique direito num espaço ocupado: inverte o uso automático.</summary>
    public event Action<int>? AutoUseToggled;

    /// <summary>Algo foi solto aqui: o espaço de destino, a origem e o índice ou id dela.</summary>
    public event Action<int, ActionBarDropSource, int, string>? Dropped;

    /// <summary>O conteúdo deste espaço foi arrastado e solto fora da barra.</summary>
    public event Action<int>? DraggedOut;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(ActionBarLayout.SlotSize, ActionBarLayout.SlotSize);
        Size = CustomMinimumSize;
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            // A recarga corre sozinha: redesenha a cada quadro.
            QueueRedraw();
        }
    }

    /// <summary>Atualiza a dica com o conteúdo atual (nome e uso automático).</summary>
    public void RefreshTooltip()
    {
        var entry = Hud?.Model?.SlotAt(SlotIndex);
        var data = Hud?.Data;
        if (entry is null || entry.IsEmpty || data is null)
        {
            TooltipText = string.Empty;
            return;
        }

        var name = entry.Kind switch
        {
            ActionBarSlotKind.Skill when data.TryGetSkill(entry.RefId, out var skill) => skill.Name,
            ActionBarSlotKind.Item when data.TryGetItem(entry.RefId, out var item) => item.Name,
            _ => entry.RefId,
        };
        TooltipText = name + "\n" + ActionBarTexts.AutoUse(entry.AutoUse);
    }

    public override void _Draw()
    {
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, SlotBackgroundColor);

        var font = ThemeDB.FallbackFont;
        var nowMs = (long)Time.GetTicksMsec();
        var hud = Hud;
        var model = hud?.Model;
        var entry = model?.SlotAt(SlotIndex);

        if (model is not null && entry is { IsEmpty: false })
        {
            Texture2D? icon = null;
            var modulate = Colors.White;
            var count = -1;
            if (entry.Kind == ActionBarSlotKind.Skill)
            {
                icon = SkillIconTextures.Get(entry.RefId);
            }
            else if (hud!.Data is { } data && data.TryGetItem(entry.RefId, out var item))
            {
                icon = ItemIconTextures.Get(ItemIcons.KeyFor(item));
                count = hud.Items?.CountOf(item.Id) ?? 0;
                if (count == 0)
                {
                    modulate = EmptyStockModulate;
                }
            }

            if (icon is not null)
            {
                DrawTextureRect(icon, rect, tile: false, modulate);
            }

            if (model.SlotLacksMana(SlotIndex, hud!.CurrentMp))
            {
                DrawRect(rect, NoManaColor);
            }

            var remaining = model.SlotRemainingMs(SlotIndex, nowMs);
            if (remaining > 0)
            {
                DrawSweep(rect, model.SlotCooldownFraction(SlotIndex, nowMs));
                DrawString(
                    font,
                    new Vector2(0, (Size.Y / 2f) + (CooldownFontSize / 3f)),
                    CooldownSweep.Seconds(remaining).ToString(CultureInfo.InvariantCulture),
                    HorizontalAlignment.Center,
                    Size.X,
                    CooldownFontSize);
            }

            if (count >= 0)
            {
                DrawString(
                    font,
                    new Vector2(0, Size.Y - 2),
                    count.ToString(CultureInfo.InvariantCulture),
                    HorizontalAlignment.Right,
                    Size.X - 2,
                    CountFontSize);
            }
        }

        if (entry is { AutoUse: true, IsEmpty: false })
        {
            DrawRect(new Rect2(1, 1, Size.X - 2, Size.Y - 2), AutoUseColor, filled: false, width: 2);
        }
        else
        {
            DrawRect(rect, SlotBorderColor, filled: false);
        }

        if (hud is not null)
        {
            DrawString(
                font,
                new Vector2(2, KeyFontSize),
                ActionBarKeymap.Label(hud.Keymap.KeyAt(SlotIndex)),
                HorizontalAlignment.Left,
                -1,
                KeyFontSize);
        }
    }

    /// <summary>
    /// Setor escuro da recarga: começa no topo e vai no sentido horário; a
    /// parte já vencida fica clara, então o setor encolhe no sentido horário.
    /// </summary>
    private void DrawSweep(Rect2 rect, float fraction)
    {
        if (fraction <= 0f)
        {
            return;
        }

        if (fraction >= 1f)
        {
            DrawRect(rect, CooldownColor);
            return;
        }

        var center = rect.GetCenter();
        var half = rect.Size / 2f;
        var start = 360f * (1f - fraction);
        var points = new System.Collections.Generic.List<Vector2> { center };
        for (var angle = start; angle < 360f; angle += SweepStepDegrees)
        {
            points.Add(OnSquare(center, half, angle));
        }

        points.Add(OnSquare(center, half, 360f));
        if (points.Count >= 3)
        {
            DrawColoredPolygon(points.ToArray(), CooldownColor);
        }
    }

    /// <summary>Ponto da borda do quadrado na direção do ângulo (graus, horário a partir do topo).</summary>
    private static Vector2 OnSquare(Vector2 center, Vector2 half, float degrees)
    {
        var radians = Mathf.DegToRad(degrees);
        var direction = new Vector2(Mathf.Sin(radians), -Mathf.Cos(radians));
        var scale = Mathf.Min(
            Mathf.Abs(direction.X) < 0.0001f ? float.MaxValue : half.X / Mathf.Abs(direction.X),
            Mathf.Abs(direction.Y) < 0.0001f ? float.MaxValue : half.Y / Mathf.Abs(direction.Y));
        return center + (direction * scale);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton { Pressed: true } click)
        {
            return;
        }

        if (click.ButtonIndex == MouseButton.Left && !click.DoubleClick)
        {
            Pressed?.Invoke(SlotIndex);
            AcceptEvent();
        }
        else if (click.ButtonIndex == MouseButton.Right)
        {
            if (Hud?.Model?.SlotAt(SlotIndex) is { IsEmpty: false })
            {
                AutoUseToggled?.Invoke(SlotIndex);
            }

            AcceptEvent();
        }
    }

    public override Variant _GetDragData(Vector2 atPosition)
    {
        if (Hud?.Model?.SlotAt(SlotIndex) is not { IsEmpty: false })
        {
            return default;
        }

        _dragging = true;
        var preview = new ColorRect
        {
            Color = new Color(1f, 1f, 1f, 0.4f),
            Size = new Vector2(ActionBarLayout.SlotSize, ActionBarLayout.SlotSize),
            Position = new Vector2(-ActionBarLayout.SlotSize / 2f, -ActionBarLayout.SlotSize / 2f),
        };
        var holder = new Control();
        holder.AddChild(preview);
        SetDragPreview(holder);

        return new Godot.Collections.Dictionary { [SlotDragKey] = SlotIndex };
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) => TryReadDrop(data, out _, out _, out _);

    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (TryReadDrop(data, out var source, out var index, out var id))
        {
            Dropped?.Invoke(SlotIndex, source, index, id);
        }
    }

    public override void _Notification(int what)
    {
        // Fim de um arrastar começado aqui e não aceito por ninguém: soltou fora da barra.
        if (what == NotificationDragEnd && _dragging)
        {
            _dragging = false;
            if (!GetViewport().GuiIsDragSuccessful())
            {
                DraggedOut?.Invoke(SlotIndex);
            }
        }
    }

    /// <summary>
    /// Lê o que está sendo solto: outro espaço da barra, uma skill do livro
    /// ou um item do inventário que seja consumível (equipamento e item de
    /// missão não entram).
    /// </summary>
    private bool TryReadDrop(Variant data, out ActionBarDropSource source, out int index, out string id)
    {
        source = ActionBarDropSource.Slot;
        index = -1;
        id = string.Empty;
        if (data.VariantType != Variant.Type.Dictionary)
        {
            return false;
        }

        var dictionary = data.AsGodotDictionary();
        if (dictionary.TryGetValue(SlotDragKey, out var slot) && slot.VariantType == Variant.Type.Int)
        {
            index = slot.AsInt32();
            return index != SlotIndex;
        }

        if (dictionary.TryGetValue(SkillDragKey, out var skill) && skill.VariantType == Variant.Type.String)
        {
            source = ActionBarDropSource.Skill;
            id = skill.AsString();
            return id.Length > 0;
        }

        if (ItemSlotControl.TryReadDraggedItemId(data, out var itemId)
            && Hud?.Data is { } gameData
            && gameData.TryGetItem(itemId, out var item)
            && item.Type == ItemType.Consumable)
        {
            source = ActionBarDropSource.Item;
            id = itemId;
            return true;
        }

        return false;
    }
}
