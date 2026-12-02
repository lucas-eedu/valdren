using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Lista de personagens da conta: uma linha por personagem com nome, classe,
/// nível e zona, e os botões Entrar e Criar personagem. Enter ou duplo clique
/// num item equivale a Entrar. Não conhece a rede: avisa a cena principal por
/// <see cref="EnterRequested"/> e <see cref="CreateRequested"/>.
/// </summary>
public partial class CharacterListScreen : VBoxContainer
{
    private readonly List<string> _names = new();

    private ItemList _list = null!;
    private Label _infoLabel = null!;
    private Button _enterButton = null!;
    private Button _createButton = null!;
    private Label _noticeLabel = null!;
    private bool _busy;

    /// <summary>Pedido de entrada no mundo com o personagem escolhido.</summary>
    public event Action<string>? EnterRequested;

    /// <summary>Pedido de abrir a tela de criação.</summary>
    public event Action? CreateRequested;

    public override void _Ready()
    {
        _list = GetNode<ItemList>("CharacterList");
        _infoLabel = GetNode<Label>("InfoLabel");
        _enterButton = GetNode<Button>("Buttons/EnterButton");
        _createButton = GetNode<Button>("Buttons/CreateButton");
        _noticeLabel = GetNode<Label>("NoticeLabel");

        _list.ItemSelected += _ => UpdateButtons();
        _list.EmptyClicked += (_, _) => UpdateButtons();
        _list.ItemActivated += _ => SubmitEnter();
        _enterButton.Pressed += SubmitEnter;
        _createButton.Pressed += () =>
        {
            if (!_busy && _names.Count < CharacterNameRules.MaxCharactersPerAccount)
            {
                CreateRequested?.Invoke();
            }
        };
    }

    /// <summary>Mostra a tela com o aviso e o foco na lista.</summary>
    public void Open(string notice)
    {
        Visible = true;
        SetNotice(notice);
        UpdateButtons();
        _list.GrabFocus();
    }

    /// <summary>Troca o texto do aviso (resposta do servidor ou espera).</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>Trava ou libera os botões enquanto há pedido em curso.</summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateButtons();
    }

    /// <summary>
    /// Preenche a lista e seleciona o personagem de nome
    /// <paramref name="selectName"/> (sem diferença de caixa) ou, sem ele, o primeiro.
    /// </summary>
    public void SetCharacters(IReadOnlyList<CharacterSummary> characters, string? selectName)
    {
        _list.Clear();
        _names.Clear();

        var selectIndex = 0;
        foreach (var character in characters)
        {
            if (selectName is not null && string.Equals(character.Name, selectName, StringComparison.OrdinalIgnoreCase))
            {
                selectIndex = _names.Count;
            }

            _names.Add(character.Name);
            _list.AddItem(PlayerMessages.CharacterLine(
                character.Name,
                CharacterClassInfo.DisplayNameOf(character.ClassId),
                character.Level,
                ZoneDisplayNames.For(character.ZoneId)));
        }

        if (_names.Count > 0)
        {
            _list.Select(selectIndex);
            _list.EnsureCurrentIsVisible();
        }

        if (_names.Count == 0)
        {
            _infoLabel.Text = PlayerMessages.NoCharacters;
        }
        else if (_names.Count >= CharacterNameRules.MaxCharactersPerAccount)
        {
            _infoLabel.Text = PlayerMessages.CharacterLimitInList;
        }
        else
        {
            _infoLabel.Text = string.Empty;
        }

        UpdateButtons();
        if (IsVisibleInTree())
        {
            _list.GrabFocus();
        }
    }

    private void UpdateButtons()
    {
        _enterButton.Disabled = _busy || SelectedName() is null;
        _createButton.Disabled = _busy || _names.Count >= CharacterNameRules.MaxCharactersPerAccount;
    }

    private string? SelectedName()
    {
        var selected = _list.GetSelectedItems();
        if (selected.Length == 0 || selected[0] < 0 || selected[0] >= _names.Count)
        {
            return null;
        }

        return _names[selected[0]];
    }

    private void SubmitEnter()
    {
        if (_busy || !IsVisibleInTree() || SelectedName() is not { } name)
        {
            return;
        }

        EnterRequested?.Invoke(name);
    }
}
