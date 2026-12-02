using System;
using Godot;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Tela de login: servidor, porta, usuário, senha (mascarada), Entrar e Criar
/// conta. Valida os campos antes de pedir a conexão; não conhece a rede: quem
/// conecta é a cena principal, ao receber <see cref="LoginRequested"/>.
/// Enter em qualquer campo equivale a Entrar.
/// </summary>
public partial class LoginScreen : VBoxContainer
{
    private LineEdit _serverEdit = null!;
    private LineEdit _portEdit = null!;
    private LineEdit _usernameEdit = null!;
    private LineEdit _passwordEdit = null!;
    private Button _enterButton = null!;
    private Button _createAccountButton = null!;
    private Label _noticeLabel = null!;
    private bool _busy;

    /// <summary>
    /// Pedido de conexão com os campos já validados: servidor, porta, usuário,
    /// senha (como digitada) e a operação de conta.
    /// </summary>
    public event Action<string, int, string, string, AccountOperation>? LoginRequested;

    public override void _Ready()
    {
        _serverEdit = GetNode<LineEdit>("ServerEdit");
        _portEdit = GetNode<LineEdit>("PortEdit");
        _usernameEdit = GetNode<LineEdit>("UsernameEdit");
        _passwordEdit = GetNode<LineEdit>("PasswordEdit");
        _enterButton = GetNode<Button>("EnterButton");
        _createAccountButton = GetNode<Button>("CreateAccountButton");
        _noticeLabel = GetNode<Label>("NoticeLabel");

        _enterButton.Pressed += () => Submit(AccountOperation.Login);
        _createAccountButton.Pressed += () => Submit(AccountOperation.CreateAccount);
        _serverEdit.TextSubmitted += _ => Submit(AccountOperation.Login);
        _portEdit.TextSubmitted += _ => Submit(AccountOperation.Login);
        _usernameEdit.TextSubmitted += _ => Submit(AccountOperation.Login);
        _passwordEdit.TextSubmitted += _ => Submit(AccountOperation.Login);
    }

    /// <summary>Mostra a tela com o aviso, botões liberados e foco no primeiro campo.</summary>
    public void Open(string notice)
    {
        Visible = true;
        SetBusy(false);
        SetNotice(notice);
        _serverEdit.GrabFocus();
    }

    /// <summary>Troca o texto do aviso.</summary>
    public void SetNotice(string notice)
    {
        _noticeLabel.Text = notice;
    }

    /// <summary>Trava ou libera os botões e o envio pelo Enter (um pedido por vez).</summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;
        _enterButton.Disabled = busy;
        _createAccountButton.Disabled = busy;
    }

    /// <summary>Apaga a senha digitada.</summary>
    public void ClearPassword()
    {
        _passwordEdit.Text = string.Empty;
    }

    /// <summary>Valida os campos na ordem e, se tudo passa, pede a conexão.</summary>
    private void Submit(AccountOperation operation)
    {
        if (_busy || !IsVisibleInTree())
        {
            return;
        }

        var host = _serverEdit.Text.Trim();
        if (host.Length == 0)
        {
            SetNotice(PlayerMessages.EmptyServer);
            return;
        }

        if (!int.TryParse(_portEdit.Text.Trim(), out var port) || port < 1 || port > 65535)
        {
            SetNotice(PlayerMessages.InvalidPort);
            return;
        }

        var username = _usernameEdit.Text.Trim();
        if (!AccountRules.IsValidUsername(username))
        {
            SetNotice(PlayerMessages.InvalidUsername);
            return;
        }

        // A senha vai como foi digitada, sem Trim: qualquer caractere vale.
        var password = _passwordEdit.Text;
        if (!AccountRules.IsValidPassword(password))
        {
            SetNotice(PlayerMessages.InvalidPassword);
            return;
        }

        LoginRequested?.Invoke(host, port, username, password, operation);
    }
}
