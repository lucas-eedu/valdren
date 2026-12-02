using System;
using System.Collections.Generic;
using Godot;
using Valdren.Shared;

namespace Valdren.Client.Screens;

/// <summary>
/// Criação de personagem: nome e classe (um botão por classe de
/// <see cref="CharacterClasses.All"/>, com nome, papel e arma de
/// <see cref="CharacterClassInfo"/>; a primeira vem marcada). Valida o nome
/// com <see cref="CharacterNameRules"/> antes de pedir a criação. Enter no
/// nome equivale a Criar; Esc ou Voltar volta à lista sem enviar nada.
/// </summary>
public partial class CharacterCreateScreen : VBoxContainer
{
    private readonly List<(CheckBox Button, string ClassId)> _classButtons = new();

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
        foreach (var classId in CharacterClasses.All)
        {
            var text = CharacterClassInfo.TryGet(classId, out var info)
                ? PlayerMessages.ClassOption(info.DisplayName, info.Role, info.Weapon)
                : classId;
            var button = new CheckBox
            {
                Name = "Class_" + classId,
                Text = text,
                ToggleMode = true,
                ButtonGroup = group,
            };
            options.AddChild(button);
            _classButtons.Add((button, classId));
        }

        SelectFirstClass();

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
        SetNotice(string.Empty);
        SetBusy(false);
        _nameEdit.GrabFocus();
    }

    /// <summary>Troca o texto do aviso.</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>Trava ou libera os botões enquanto há pedido em curso.</summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        _createButton.Disabled = busy;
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
        if (_busy || !IsVisibleInTree())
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
