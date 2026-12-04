using System;
using Godot;
using Valdren.Shared.Data;
using Valdren.Shared.Quests;

namespace Valdren.Client.Screens;

/// <summary>
/// Diário de missões (tecla L): a lista das ativas e, da selecionada, o nome,
/// a categoria, a descrição (o <c>offerText</c> de <c>data/quests.json</c>),
/// os objetivos com o progresso e o botão Abandonar, que pede confirmação.
/// Sem missão, mostra o aviso de diário vazio. Não conhece a rede: o abandono
/// confirmado avisa a cena principal pelo <see cref="AbandonRequested"/>, o
/// duplo clique numa missão da lista avisa pelo <see cref="QuestActivated"/>
/// (caminhada automática até o objetivo), e a lista só muda com
/// <see cref="Refresh"/> (o <c>QuestAbandoned</c> do servidor). Ver
/// <c>docs/tecnico/interface-de-missoes.md</c>.
/// </summary>
public partial class QuestJournal : PanelContainer
{
    private ItemList _list = null!;
    private Label _emptyLabel = null!;
    private Control _body = null!;
    private Label _nameLabel = null!;
    private Label _categoryLabel = null!;
    private Label _descriptionLabel = null!;
    private Label _objectivesLabel = null!;
    private Button _abandonButton = null!;
    private ConfirmationDialog _confirm = null!;

    private ClientQuestState? _state;
    private GameData? _data;
    private string? _selectedId;
    private string? _pendingAbandonId;

    /// <summary>Abandono confirmado: o id da missão.</summary>
    public event Action<string>? AbandonRequested;

    /// <summary>Botão de fechar.</summary>
    public event Action? CloseRequested;

    /// <summary>Duplo clique numa missão da lista (<c>ItemActivated</c>): o id da missão.</summary>
    public event Action<string>? QuestActivated;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        GetNode<Label>("Content/Header/TitleLabel").Text = QuestTexts.JournalTitle;
        GetNode<Button>("Content/Header/CloseButton").Pressed += () => CloseRequested?.Invoke();
        _emptyLabel = GetNode<Label>("Content/EmptyLabel");
        _emptyLabel.Text = QuestTexts.JournalEmpty;
        _body = GetNode<Control>("Content/Body");
        _list = GetNode<ItemList>("Content/Body/List");
        _list.AllowSearch = false;
        _list.ItemSelected += index => Select(_list.GetItemMetadata((int)index).AsString());

        // Duplo clique (ou Enter) num item: caminhada automática até o objetivo.
        _list.ItemActivated += index => QuestActivated?.Invoke(_list.GetItemMetadata((int)index).AsString());
        _nameLabel = GetNode<Label>("Content/Body/Details/NameLabel");
        _categoryLabel = GetNode<Label>("Content/Body/Details/CategoryLabel");
        _descriptionLabel = GetNode<Label>("Content/Body/Details/DescriptionLabel");
        _objectivesLabel = GetNode<Label>("Content/Body/Details/ObjectivesLabel");
        _abandonButton = GetNode<Button>("Content/Body/Details/AbandonButton");
        _abandonButton.Text = QuestTexts.AbandonButton;
        _abandonButton.Pressed += AskAbandon;
        _confirm = GetNode<ConfirmationDialog>("ConfirmAbandon");
        _confirm.Confirmed += ConfirmAbandon;
        _confirm.Canceled += () => _pendingAbandonId = null;
        _confirm.Hide();

        Place();
        Visible = false;
    }

    /// <summary>Refaz a lista e os detalhes com o estado atual (aberto ou não), mantendo a seleção se a missão continua ativa.</summary>
    public void Refresh(ClientQuestState state, GameData? data)
    {
        _state = state;
        _data = data;

        _list.Clear();
        var active = state.Active;
        foreach (var entry in active)
        {
            var index = _list.AddItem(QuestTexts.QuestName(entry.QuestId, data));
            _list.SetItemMetadata(index, entry.QuestId);
        }

        _emptyLabel.Visible = active.Count == 0;
        _body.Visible = active.Count > 0;

        if (_selectedId is null || !state.IsActive(_selectedId))
        {
            _selectedId = active.Count > 0 ? active[0].QuestId : null;
        }

        for (var i = 0; i < active.Count; i++)
        {
            if (string.Equals(active[i].QuestId, _selectedId, StringComparison.Ordinal))
            {
                _list.Select(i);
            }
        }

        ShowDetails();
    }

    /// <summary>Esconde o diário e a confirmação aberta, sem abandonar nada.</summary>
    public void Close()
    {
        _pendingAbandonId = null;
        _confirm.Hide();
        Visible = false;
    }

    private void Select(string questId)
    {
        _selectedId = questId;
        ShowDetails();
    }

    private void ShowDetails()
    {
        if (_state is null
            || _selectedId is null
            || !_state.TryGetProgress(_selectedId, out var progress))
        {
            _nameLabel.Text = string.Empty;
            _categoryLabel.Text = string.Empty;
            _descriptionLabel.Text = string.Empty;
            _objectivesLabel.Text = string.Empty;
            _abandonButton.Visible = false;
            return;
        }

        _nameLabel.Text = QuestTexts.QuestName(_selectedId, _data);
        _abandonButton.Visible = true;
        if (_data is not null && _data.TryGetQuest(_selectedId, out var quest))
        {
            _categoryLabel.Text = QuestTexts.Category(quest.Category);
            _descriptionLabel.Text = quest.OfferText;
            _objectivesLabel.Text = ClientQuestState.AllObjectivesDone(quest, progress)
                ? string.Join("\n", QuestTexts.Objectives(quest, progress, _data)) + "\n" + QuestTexts.ReadyToDeliver(quest, _data)
                : string.Join("\n", QuestTexts.Objectives(quest, progress, _data));
        }
        else
        {
            _categoryLabel.Text = string.Empty;
            _descriptionLabel.Text = string.Empty;
            _objectivesLabel.Text = string.Empty;
        }
    }

    /// <summary>Botão Abandonar: pede confirmação para a missão selecionada.</summary>
    private void AskAbandon()
    {
        if (_selectedId is null)
        {
            return;
        }

        _pendingAbandonId = _selectedId;
        _confirm.DialogText = QuestTexts.AbandonConfirm(QuestTexts.QuestName(_selectedId, _data));
        _confirm.PopupCentered();
    }

    /// <summary>Confirmado: avisa a cena principal, se a missão ainda está ativa. A lista só muda com a resposta do servidor.</summary>
    private void ConfirmAbandon()
    {
        var questId = _pendingAbandonId;
        _pendingAbandonId = null;
        if (questId is not null && _state is not null && _state.IsActive(questId))
        {
            AbandonRequested?.Invoke(questId);
        }
    }

    /// <summary>Centro da tela, com o tamanho mínimo da cena (520×360). PROVISÓRIO.</summary>
    private void Place()
    {
        ResetSize();
        SetAnchorsAndOffsetsPreset(LayoutPreset.Center, LayoutPresetMode.Minsize);
        GrowHorizontal = GrowDirection.Both;
        GrowVertical = GrowDirection.Both;
    }
}
