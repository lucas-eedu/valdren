using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared;
using Valdren.Shared.Data;

namespace Valdren.Client.Screens;

/// <summary>
/// Criação de personagem: nome e classe (um botão por classe de
/// <c>data/classes.json</c>, na ordem do arquivo, com nome, papel e arma dos
/// dados; a primeira vem marcada). Sem dados válidos, mostra o aviso e deixa
/// Criar desabilitado. Valida o nome com <see cref="CharacterNameRules"/>
/// antes de pedir a criação. Enter no nome equivale a Criar; Esc ou Voltar
/// volta à lista sem enviar nada.
/// </summary>
public partial class CharacterCreateScreen : VBoxContainer
{
    private readonly List<(CheckBox Button, string ClassId)> _classButtons = new();

    private bool _hasGameData;

    private LineEdit _nameEdit = null!;
    private Button _createButton = null!;
    private Button _backButton = null!;
    private Label _noticeLabel = null!;
    private bool _busy;

    /// <summary>Pedido de criação com o nome já validado e o id da classe.</summary>
    public event Action<string, string>? CreateRequested;

    /// <summary>Pedido de voltar à lista, sem criar.</summary>
    public event Action? BackRequested;

    public override void _Ready()
    {
        _nameEdit = GetNode<LineEdit>("NameEdit");
        _createButton = GetNode<Button>("Buttons/CreateButton");
        _backButton = GetNode<Button>("Buttons/BackButton");
        _noticeLabel = GetNode<Label>("NoticeLabel");

        var options = GetNode<VBoxContainer>("ClassOptions");
        var group = new ButtonGroup();
        var gameData = ClientGameData.Data;
        _hasGameData = gameData is not null;
        foreach (var info in gameData?.Classes ?? Array.Empty<ClassData>())
        {
            var button = new CheckBox
            {
                Name = "Class_" + info.Id,
                Text = PlayerMessages.ClassOption(info.Name, info.Role, info.Weapon),
                ToggleMode = true,
                ButtonGroup = group,
            };
            options.AddChild(button);
            _classButtons.Add((button, info.Id));
        }

        SelectFirstClass();
        SetBusy(false);
        if (!_hasGameData)
        {
            SetNotice(PlayerMessages.GameDataUnavailable);
        }

        _nameEdit.TextSubmitted += _ => SubmitCreate();
        _createButton.Pressed += SubmitCreate;
        _backButton.Pressed += SubmitBack;
    }

    public override void _Input(InputEvent @event)
    {
        // Antes do campo de texto, para o Esc voltar mesmo com o foco no nome.
        if (IsVisibleInTree() && @event.IsActionPressed("ui_cancel"))
        {
            SubmitBack();
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>
    /// Abre a tela limpa: nome vazio, primeira classe marcada, sem aviso e com
    /// o foco no nome.
    /// </summary>
    public void Open()
    {
        Visible = true;
        _nameEdit.Text = string.Empty;
        SelectFirstClass();
        SetNotice(_hasGameData ? string.Empty : PlayerMessages.GameDataUnavailable);
        SetBusy(false);
        _nameEdit.GrabFocus();
    }

    /// <summary>Troca o texto do aviso.</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>
    /// Trava ou libera os botões enquanto há pedido em curso. Criar fica
    /// sempre desabilitado sem dados do jogo válidos.
    /// </summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        _createButton.Disabled = busy || !_hasGameData;
        _backButton.Disabled = busy;
    }

    private void SelectFirstClass()
    {
        if (_classButtons.Count > 0)
        {
            _classButtons[0].Button.ButtonPressed = true;
        }
    }

    private string? SelectedClassId()
    {
        foreach (var (button, classId) in _classButtons)
        {
            if (button.ButtonPressed)
            {
                return classId;
            }
        }

        return null;
    }

    private void SubmitCreate()
    {
        if (_busy || !_hasGameData || !IsVisibleInTree())
        {
            return;
        }

        var name = _nameEdit.Text.Trim();
        if (!CharacterNameRules.IsValid(name))
        {
            SetNotice(PlayerMessages.InvalidCharacterName);
            return;
        }

        if (SelectedClassId() is not { } classId)
        {
            SelectFirstClass();
            return;
        }

        CreateRequested?.Invoke(name, classId);
    }

    private void SubmitBack()
    {
        if (_busy || !IsVisibleInTree())
        {
            return;
        }

        BackRequested?.Invoke();
    }
}
