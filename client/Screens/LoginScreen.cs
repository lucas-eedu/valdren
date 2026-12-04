using System;
using Godot;
using Valdren.Client.Interface;
using Valdren.Shared;
using Valdren.Shared.Audio;
using Valdren.Shared.Messages;

namespace Valdren.Client.Screens;

/// <summary>
/// Tela de entrada: um painel de formulário com três sub-painéis, um visível
/// por vez (Login, Criar conta e Opções), e uma coluna lateral com Criar
/// conta, Opções e Sair. O login tem Usuário, Senha, "Lembrar usuário",
/// Entrar e Sair; a criação valida ao vivo pelas regras de
/// <see cref="AccountRules"/>; Opções guarda o servidor e a porta em
/// <see cref="LoginPreferences"/>. Não conhece a rede: quem conecta é a cena
/// principal, ao receber <see cref="LoginRequested"/>.
/// </summary>
public partial class LoginScreen : HBoxContainer
{
    private enum SubPanel
    {
        Login,
        Create,
        Options,
    }

    private const string LoginPath = "FormPanel/LoginPanel/";
    private const string CreatePath = "FormPanel/CreatePanel/";
    private const string OptionsPath = "FormPanel/OptionsPanel/";

    // Sub-painel de login.
    private Control _loginPanel = null!;
    private LineEdit _usernameEdit = null!;
    private LineEdit _passwordEdit = null!;
    private CheckBox _rememberCheck = null!;
    private Button _enterButton = null!;
    private Button _quitButton = null!;
    private Label _loginNotice = null!;

    // Sub-painel de criação de conta.
    private Control _createPanel = null!;
    private LineEdit _createUsernameEdit = null!;
    private LineEdit _createPasswordEdit = null!;
    private LineEdit _confirmEdit = null!;
    private Label _usernameHint = null!;
    private Label _passwordHint = null!;
    private Label _confirmHint = null!;
    private Button _createButton = null!;
    private Button _createBackButton = null!;
    private Label _createNotice = null!;

    // Sub-painel de opções.
    private Control _optionsPanel = null!;
    private LineEdit _serverEdit = null!;
    private LineEdit _portEdit = null!;
    private Button _optionsBackButton = null!;
    private Label _optionsNotice = null!;

    // Som nas Opções (#273): quatro volumes e o silenciar fora de foco, montados em código.
    private HSlider _masterSlider = null!;
    private HSlider _musicSlider = null!;
    private HSlider _effectsSlider = null!;
    private HSlider _interfaceSlider = null!;
    private CheckBox _muteUnfocusedCheck = null!;
    private SoundSettings _soundSettings = SoundSettings.Default;

    // Coluna lateral.
    private Button _sideCreateButton = null!;
    private Button _sideOptionsButton = null!;
    private Button _sideQuitButton = null!;

    private LoginPreferences _preferences = null!;
    private SubPanel _current = SubPanel.Login;
    private AccountOperation _lastOperation = AccountOperation.Login;
    private bool _busy;

    /// <summary>
    /// Pedido de conexão com os campos já validados: servidor, porta, usuário,
    /// senha (como digitada) e a operação de conta.
    /// </summary>
    public event Action<string, int, string, string, AccountOperation>? LoginRequested;

    /// <summary>Os ajustes de som mudaram nas Opções (aplicados ao vivo por quem escuta).</summary>
    public event Action<SoundSettings>? SoundSettingsChanged;

    public override void _Ready()
    {
        _loginPanel = GetNode<Control>("FormPanel/LoginPanel");
        _usernameEdit = GetNode<LineEdit>(LoginPath + "UsernameEdit");
        _passwordEdit = GetNode<LineEdit>(LoginPath + "PasswordEdit");
        _rememberCheck = GetNode<CheckBox>(LoginPath + "RememberCheck");
        _enterButton = GetNode<Button>(LoginPath + "EnterButton");
        _quitButton = GetNode<Button>(LoginPath + "QuitButton");
        _loginNotice = GetNode<Label>(LoginPath + "NoticeLabel");

        _createPanel = GetNode<Control>("FormPanel/CreatePanel");
        _createUsernameEdit = GetNode<LineEdit>(CreatePath + "UsernameEdit");
        _createPasswordEdit = GetNode<LineEdit>(CreatePath + "PasswordEdit");
        _confirmEdit = GetNode<LineEdit>(CreatePath + "ConfirmEdit");
        _usernameHint = GetNode<Label>(CreatePath + "UsernameHint");
        _passwordHint = GetNode<Label>(CreatePath + "PasswordHint");
        _confirmHint = GetNode<Label>(CreatePath + "ConfirmHint");
        _createButton = GetNode<Button>(CreatePath + "CreateButton");
        _createBackButton = GetNode<Button>(CreatePath + "BackButton");
        _createNotice = GetNode<Label>(CreatePath + "NoticeLabel");

        _optionsPanel = GetNode<Control>("FormPanel/OptionsPanel");
        _serverEdit = GetNode<LineEdit>(OptionsPath + "ServerEdit");
        _portEdit = GetNode<LineEdit>(OptionsPath + "PortEdit");
        _optionsBackButton = GetNode<Button>(OptionsPath + "BackButton");
        _optionsNotice = GetNode<Label>(OptionsPath + "NoticeLabel");
        BuildSoundOptions();

        _sideCreateButton = GetNode<Button>("SideColumn/CreateAccountButton");
        _sideOptionsButton = GetNode<Button>("SideColumn/OptionsButton");
        _sideQuitButton = GetNode<Button>("SideColumn/QuitButton");

        // Preferências: usuário lembrado e servidor de Opções.
        _preferences = LoginPreferences.Load();
        _rememberCheck.ButtonPressed = _preferences.Remember;
        _usernameEdit.Text = _preferences.RememberedUsername;
        FillOptionsFields();

        // Login: Enter em qualquer campo equivale a Entrar.
        _enterButton.Pressed += SubmitLogin;
        _usernameEdit.TextSubmitted += _ => SubmitLogin();
        _passwordEdit.TextSubmitted += _ => SubmitLogin();
        _quitButton.Pressed += Quit;

        // Criação: validação ao vivo e Enter equivale a Criar (só se tudo válido).
        _createUsernameEdit.TextChanged += _ => UpdateCreateHints();
        _createPasswordEdit.TextChanged += _ => UpdateCreateHints();
        _confirmEdit.TextChanged += _ => UpdateCreateHints();
        _createUsernameEdit.TextSubmitted += _ => SubmitCreate();
        _createPasswordEdit.TextSubmitted += _ => SubmitCreate();
        _confirmEdit.TextSubmitted += _ => SubmitCreate();
        _createButton.Pressed += SubmitCreate;
        _createBackButton.Pressed += () => ShowPanel(SubPanel.Login, string.Empty);

        // Opções: Voltar (ou Enter num campo) valida e guarda o servidor e a porta.
        _optionsBackButton.Pressed += SaveOptionsAndGoBack;
        _serverEdit.TextSubmitted += _ => SaveOptionsAndGoBack();
        _portEdit.TextSubmitted += _ => SaveOptionsAndGoBack();

        // Coluna lateral.
        _sideCreateButton.Pressed += () => ShowPanel(SubPanel.Create, string.Empty);
        _sideOptionsButton.Pressed += OpenOptions;
        _sideQuitButton.Pressed += Quit;

        UpdateCreateHints();
        ApplyPanelVisibility();
    }

    /// <summary>
    /// Mostra a tela com o aviso e os botões liberados, no painel da última
    /// operação pedida (criação, se a última foi criar conta; senão, login),
    /// com foco no campo Usuário.
    /// </summary>
    public void Open(string notice)
    {
        Visible = true;
        SetBusy(false);
        var panel = _lastOperation == AccountOperation.CreateAccount ? SubPanel.Create : SubPanel.Login;
        ShowPanel(panel, notice);
    }

    /// <summary>
    /// Conta criada: volta ao login com o usuário preenchido, as senhas vazias
    /// e o aviso; o foco vai para a senha, o único campo que falta.
    /// </summary>
    public void ShowAccountCreated(string username)
    {
        Visible = true;
        SetBusy(false);
        _lastOperation = AccountOperation.Login;
        _usernameEdit.Text = username;
        ClearPassword();
        ShowPanel(SubPanel.Login, PlayerMessages.AccountCreated);
        _passwordEdit.GrabFocus();
    }

    /// <summary>Troca o texto do aviso do sub-painel visível.</summary>
    public void SetNotice(string notice)
    {
        _loginNotice.Text = _current == SubPanel.Login ? notice : string.Empty;
        _createNotice.Text = _current == SubPanel.Create ? notice : string.Empty;
        _optionsNotice.Text = _current == SubPanel.Options ? notice : string.Empty;
    }

    /// <summary>
    /// Trava ou libera todos os botões (formulário, laterais e os dois Sair) e
    /// a edição dos campos (um pedido por vez).
    /// </summary>
    public void SetBusy(bool busy)
    {
        _busy = busy;

        _rememberCheck.Disabled = busy;
        _enterButton.Disabled = busy;
        _quitButton.Disabled = busy;
        _createBackButton.Disabled = busy;
        _optionsBackButton.Disabled = busy;
        _sideCreateButton.Disabled = busy;
        _sideOptionsButton.Disabled = busy;
        _sideQuitButton.Disabled = busy;

        foreach (var edit in new[]
                 {
                     _usernameEdit, _passwordEdit, _createUsernameEdit, _createPasswordEdit, _confirmEdit,
                     _serverEdit, _portEdit,
                 })
        {
            edit.Editable = !busy;
        }

        UpdateCreateButton();
    }

    /// <summary>Apaga as três senhas digitadas (login, criação e confirmação).</summary>
    public void ClearPassword()
    {
        _passwordEdit.Text = string.Empty;
        _createPasswordEdit.Text = string.Empty;
        _confirmEdit.Text = string.Empty;

        // Texto trocado por código não emite TextChanged: as dicas são refeitas aqui.
        UpdateCreateHints();
    }

    /// <summary>
    /// Depois de um login aceito: com "Lembrar usuário" marcado, guarda o
    /// usuário; desmarcado, apaga o guardado. A senha nunca é guardada.
    /// </summary>
    public void SaveRememberedUsername(string username)
    {
        _preferences.SetRememberedUsername(_rememberCheck.ButtonPressed, username);
    }

    /// <summary>Mostra o sub-painel com fade, o aviso e o foco no primeiro campo.</summary>
    private void ShowPanel(SubPanel panel, string notice)
    {
        if (_busy)
        {
            return;
        }

        var changed = panel != _current;
        _current = panel;
        ApplyPanelVisibility();
        SetNotice(notice);

        var shown = CurrentPanelControl();
        if (changed)
        {
            ScreenFade.FadeIn(shown, ScreenFade.FadeSeconds);
        }

        FirstField().GrabFocus();
    }

    private void ApplyPanelVisibility()
    {
        _loginPanel.Visible = _current == SubPanel.Login;
        _createPanel.Visible = _current == SubPanel.Create;
        _optionsPanel.Visible = _current == SubPanel.Options;
    }

    private Control CurrentPanelControl() => _current switch
    {
        SubPanel.Create => _createPanel,
        SubPanel.Options => _optionsPanel,
        _ => _loginPanel,
    };

    private LineEdit FirstField() => _current switch
    {
        SubPanel.Create => _createUsernameEdit,
        SubPanel.Options => _serverEdit,
        _ => _usernameEdit,
    };

    /// <summary>Abre Opções com os valores guardados (edições não salvas são descartadas).</summary>
    private void OpenOptions()
    {
        if (_busy)
        {
            return;
        }

        FillOptionsFields();
        ShowPanel(SubPanel.Options, string.Empty);
    }

    private void FillOptionsFields()
    {
        _serverEdit.Text = _preferences.Host;
        _portEdit.Text = _preferences.Port.ToString();
    }

    /// <summary>
    /// Monta o som nas Opções (#273), em código e sem mexer no <c>.tscn</c>:
    /// quatro sliders de 0 a 100 (passo 5) e a caixa de silenciar fora de
    /// foco, antes do botão Voltar. Muda ao vivo pelo
    /// <see cref="SoundSettingsChanged"/>; grava ao soltar o slider, ao
    /// mudar a caixa e ao voltar das Opções.
    /// </summary>
    private void BuildSoundOptions()
    {
        _soundSettings = AudioPreferences.Load();
        var panel = _optionsBackButton.GetParent();
        var index = _optionsBackButton.GetIndex();

        _masterSlider = AddVolumeRow(panel, ref index, SoundTexts.Master, _soundSettings.MasterPercent);
        _musicSlider = AddVolumeRow(panel, ref index, SoundTexts.Music, _soundSettings.MusicPercent);
        _effectsSlider = AddVolumeRow(panel, ref index, SoundTexts.Effects, _soundSettings.EffectsPercent);
        _interfaceSlider = AddVolumeRow(panel, ref index, SoundTexts.Interface, _soundSettings.InterfacePercent);

        _muteUnfocusedCheck = new CheckBox
        {
            Name = "MuteUnfocusedCheck",
            Text = SoundTexts.MuteWhenUnfocused,
            ButtonPressed = _soundSettings.MuteWhenUnfocused,
        };
        panel.AddChild(_muteUnfocusedCheck);
        panel.MoveChild(_muteUnfocusedCheck, index);
        _muteUnfocusedCheck.Toggled += _ =>
        {
            UpdateSoundSettings();
            AudioPreferences.Save(_soundSettings);
        };
    }

    /// <summary>Uma linha "rótulo + slider" antes de <paramref name="index"/>, que avança.</summary>
    private HSlider AddVolumeRow(Node panel, ref int index, string text, int percent)
    {
        var row = new HBoxContainer { Name = "SoundRow" + index };
        var label = new Label { Text = text, CustomMinimumSize = new Vector2(120, 0) };
        var slider = new HSlider
        {
            MinValue = 0,
            MaxValue = SoundSettings.MaxPercent,
            Step = 5,
            Value = percent,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        row.AddChild(label);
        row.AddChild(slider);
        panel.AddChild(row);
        panel.MoveChild(row, index);
        index++;

        slider.ValueChanged += _ => UpdateSoundSettings();
        slider.DragEnded += _ => AudioPreferences.Save(_soundSettings);
        return slider;
    }

    /// <summary>Lê os controles, guarda os ajustes e avisa quem aplica o som.</summary>
    private void UpdateSoundSettings()
    {
        _soundSettings = new SoundSettings(
            (int)Math.Round(_masterSlider.Value),
            (int)Math.Round(_musicSlider.Value),
            (int)Math.Round(_effectsSlider.Value),
            (int)Math.Round(_interfaceSlider.Value),
            _muteUnfocusedCheck.ButtonPressed).Clamp();
        SoundSettingsChanged?.Invoke(_soundSettings);
    }

    /// <summary>Valida o servidor e a porta como antes; válidos, guarda e volta ao login.</summary>
    private void SaveOptionsAndGoBack()
    {
        if (_busy || !IsVisibleInTree() || _current != SubPanel.Options)
        {
            return;
        }

        // O som também é gravado aqui: o slider mudado pelo teclado não emite DragEnded.
        AudioPreferences.Save(_soundSettings);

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

        _preferences.SetServer(host, port);
        ShowPanel(SubPanel.Login, string.Empty);
    }

    /// <summary>Refaz as três dicas da criação e o estado do botão Criar.</summary>
    private void UpdateCreateHints()
    {
        var password = _createPasswordEdit.Text;
        _usernameHint.Text = AccountFormTexts.For(AccountFormValidation.CheckUsername(_createUsernameEdit.Text));
        _passwordHint.Text = AccountFormTexts.For(AccountFormValidation.CheckPassword(password));
        _confirmHint.Text = AccountFormTexts.For(AccountFormValidation.CheckConfirmation(password, _confirmEdit.Text));
        UpdateCreateButton();
    }

    private void UpdateCreateButton()
    {
        _createButton.Disabled = _busy || !CanCreate();
    }

    private bool CanCreate() =>
        AccountFormValidation.CanCreate(_createUsernameEdit.Text, _createPasswordEdit.Text, _confirmEdit.Text);

    /// <summary>Valida o usuário e a senha do login e, se passam, pede a conexão.</summary>
    private void SubmitLogin()
    {
        if (_busy || !IsVisibleInTree() || _current != SubPanel.Login)
        {
            return;
        }

        var username = _usernameEdit.Text.Trim();
        if (!AccountRules.IsValidUsername(username))
        {
            SetNotice(PlayerMessages.InvalidUsername);
            return;
        }

        // A senha vai como foi digitada, sem Trim: qualquer caractere vale.
        var secret = _passwordEdit.Text;
        if (!AccountRules.IsValidPassword(secret))
        {
            SetNotice(PlayerMessages.InvalidPassword);
            return;
        }

        _lastOperation = AccountOperation.Login;
        LoginRequested?.Invoke(_preferences.Host, _preferences.Port, username, secret, AccountOperation.Login);
    }

    /// <summary>Pede a criação da conta, só com os três campos válidos.</summary>
    private void SubmitCreate()
    {
        if (_busy || !IsVisibleInTree() || _current != SubPanel.Create || !CanCreate())
        {
            return;
        }

        _lastOperation = AccountOperation.CreateAccount;
        LoginRequested?.Invoke(
            _preferences.Host,
            _preferences.Port,
            _createUsernameEdit.Text,
            _createPasswordEdit.Text,
            AccountOperation.CreateAccount);
    }

    private void Quit()
    {
        if (_busy)
        {
            return;
        }

        GetTree().Quit();
    }
}
