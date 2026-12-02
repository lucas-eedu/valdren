using System.Collections.Generic;
using Godot;
using Valdren.Client.Network;
using Valdren.Shared;
using Valdren.Shared.Messages;

namespace Valdren.Client;

/// <summary>
/// Cena principal do cliente, com dois estados: a tela inicial (servidor,
/// porta, nome e Entrar) e o jogo (a zona indicada pelo servidor, com os
/// bonecos e a câmera provisória no próprio boneco). Na troca de zona
/// (<see cref="ZoneChange"/>), uma tela de carregamento curta cobre a troca
/// do mapa. A rede roda
/// fora da thread principal; aqui os eventos dela são consumidos em
/// <see cref="_Process"/>.
/// </summary>
public partial class Main : Control
{
    /// <summary>
    /// Duração mínima da tela de carregamento na troca de zona, em segundos.
    /// PROVISÓRIO: ajuste de interface, o bastante para a troca ser percebida
    /// sem atrasar o jogador.
    /// </summary>
    private const double MinLoadingSeconds = 0.3;

    private readonly Dictionary<int, PlaceholderAvatar> _avatars = new();
    private readonly MovementInput _movement = new();

    private Node2D _world = null!;
    private Node2D _avatarLayer = null!;
    private ZoneView _zoneView = null!;
    private Camera2D? _camera;
    private Control _startScreen = null!;
    private LineEdit _serverEdit = null!;
    private LineEdit _portEdit = null!;
    private LineEdit _nameEdit = null!;
    private Button _enterButton = null!;
    private Label _noticeLabel = null!;
    private ColorRect _loadingScreen = null!;

    private ServerConnection? _connection;
    private int? _selfId;
    private bool _inGame;
    private ulong _loadingHideAtMs;

    public override void _Ready()
    {
        GetNode<Label>("VersionLabel").Text = $"Versão do protocolo: {Protocol.Version}";

        _world = GetNode<Node2D>("World");
        _avatarLayer = GetNode<Node2D>("World/Avatars");
        _zoneView = GetNode<ZoneView>("World/ZoneView");
        _startScreen = GetNode<Control>("StartScreen");
        _serverEdit = GetNode<LineEdit>("StartScreen/ServerEdit");
        _portEdit = GetNode<LineEdit>("StartScreen/PortEdit");
        _nameEdit = GetNode<LineEdit>("StartScreen/NameEdit");
        _enterButton = GetNode<Button>("StartScreen/EnterButton");
        _noticeLabel = GetNode<Label>("StartScreen/NoticeLabel");

        _enterButton.Pressed += OnEnterPressed;
        _nameEdit.TextSubmitted += _ => OnEnterPressed();

        // A tela de carregamento fica numa camada própria, presa à janela e por
        // cima do mundo: assim a câmera da zona nova não a tira da vista.
        var loadingLayer = new CanvasLayer { Name = "LoadingLayer", Layer = 10 };
        AddChild(loadingLayer);
        _loadingScreen = CreateLoadingScreen();
        loadingLayer.AddChild(_loadingScreen);

        ShowStartScreen(string.Empty);
    }

    public override void _Process(double delta)
    {
        while (_connection is not null && _connection.Events.TryDequeue(out var networkEvent))
        {
            HandleEvent(networkEvent);
        }

        if (_loadingScreen.Visible && Time.GetTicksMsec() >= _loadingHideAtMs)
        {
            _loadingScreen.Visible = false;
        }

        // Com a tela de carregamento visível, nada de MoveIntent: a direção
        // segurada é enviada quando ela some (o movimento foi zerado na troca).
        if (_inGame && !_loadingScreen.Visible && _connection is not null && _movement.TryGetChange(out var direction))
        {
            // Só envia quando a direção muda, inclusive None ao soltar as teclas.
            _connection.Send(new MoveIntent(direction));
        }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest)
        {
            CloseConnection();
        }
    }

    public override void _ExitTree()
    {
        CloseConnection();
    }

    private void OnEnterPressed()
    {
        if (_connection is not null)
        {
            return;
        }

        var host = _serverEdit.Text.Trim();
        if (host.Length == 0)
        {
            _noticeLabel.Text = PlayerMessages.EmptyServer;
            return;
        }

        if (!int.TryParse(_portEdit.Text.Trim(), out var port) || port < 1 || port > 65535)
        {
            _noticeLabel.Text = PlayerMessages.InvalidPort;
            return;
        }

        var name = _nameEdit.Text.Trim();
        if (!CharacterNameRules.IsValid(name))
        {
            _noticeLabel.Text = PlayerMessages.InvalidName;
            return;
        }

        _noticeLabel.Text = PlayerMessages.Connecting;
        _enterButton.Disabled = true;
        _movement.Reset();
        _connection = new ServerConnection(host, port, name);
        _connection.Start();
    }

    private void HandleEvent(ConnectionEvent networkEvent)
    {
        switch (networkEvent)
        {
            case MessageReceived received:
                HandleMessage(received.Message);
                break;
            case ConnectFailed failed:
                GD.Print($"Falha ao conectar: {failed.Detail}");
                EndSession(PlayerMessages.ConnectFailed);
                break;
            case ConnectionClosed closed:
                GD.Print($"Conexão encerrada: {closed.Detail}");
                EndSession(PlayerMessages.ConnectionLost);
                break;
        }
    }

    private void HandleMessage(IMessage message)
    {
        switch (message)
        {
            case ServerWelcome welcome:
                // A zona é montada antes de mostrar o mundo; falha volta à tela inicial.
                if (!_zoneView.TryLoad(welcome.ZoneId, out var zoneError))
                {
                    GD.Print($"Falha ao carregar a zona: {zoneError}");
                    EndSession(PlayerMessages.ZoneLoadFailed);
                    break;
                }

                _selfId = welcome.EntityId;
                EnterGame();
                break;
            case ZoneChange change:
                ChangeZone(change);
                break;
            case EntitySpawned spawned:
                SpawnOrPlace(spawned);
                break;
            case EntityMoved moved:
                if (_avatars.TryGetValue(moved.EntityId, out var mover))
                {
                    mover.MoveTo(moved.X, moved.Y, moved.StepDurationMs);
                }

                break;
            case EntityDespawned despawned:
                if (_avatars.Remove(despawned.EntityId, out var gone))
                {
                    gone.QueueFree();
                }

                break;
            case ServerReject reject:
                // Encerra já a conexão: a queda que o servidor faz logo depois
                // não gera outro evento e não troca este texto.
                EndSession(PlayerMessages.ForReject(reject.Reason));
                break;
        }
    }

    private void SpawnOrPlace(EntitySpawned spawned)
    {
        if (_avatars.TryGetValue(spawned.EntityId, out var existing))
        {
            existing.PlaceAt(spawned.X, spawned.Y);
            return;
        }

        var avatar = new PlaceholderAvatar();
        avatar.Setup(spawned.EntityId, spawned.Name, spawned.EntityId == _selfId, spawned.X, spawned.Y);
        _avatars.Add(spawned.EntityId, avatar);
        _avatarLayer.AddChild(avatar);

        if (avatar.IsSelf && _camera is null)
        {
            // Câmera PROVISÓRIA: presa ao próprio boneco, sem limites, suavização
            // nem zoom. A câmera de verdade é a tarefa 1.5 (#30).
            _camera = new Camera2D { Name = "CameraProvisoria" };
            avatar.AddChild(_camera);
            _camera.MakeCurrent();
        }
    }

    /// <summary>Tira a câmera provisória e volta a vista para a origem.</summary>
    private void RemoveCamera()
    {
        if (_camera is not null)
        {
            _camera.GetParent()?.RemoveChild(_camera);
            _camera.QueueFree();
            _camera = null;
        }

        // A câmera deixa o deslocamento aplicado na vista; a tela inicial volta ao lugar.
        GetViewport().CanvasTransform = Transform2D.Identity;
    }

    private void EnterGame()
    {
        _inGame = true;
        _noticeLabel.Text = string.Empty;
        GetViewport().GuiReleaseFocus();
        _startScreen.Visible = false;
        _world.Visible = true;
    }

    /// <summary>Fecha a conexão, limpa os bonecos e volta à tela inicial com o aviso.</summary>
    private void EndSession(string notice)
    {
        CloseConnection();
        ShowStartScreen(notice);
    }

    /// <summary>
    /// Troca de zona pela saída: mostra a tela de carregamento, apaga todos os
    /// bonecos (inclusive o próprio, com a câmera; o <see cref="EntitySpawned"/>
    /// seguinte o recria) e monta a nova zona. O id da entidade não muda.
    /// Falha ao carregar volta à tela inicial.
    /// </summary>
    private void ChangeZone(ZoneChange change)
    {
        if (!_inGame)
        {
            return;
        }

        _loadingScreen.Visible = true;
        _loadingHideAtMs = Time.GetTicksMsec() + (ulong)(MinLoadingSeconds * 1000);

        ClearAvatars();

        // A direção segurada volta a ser enviada depois da troca.
        _movement.Reset();

        // O TryLoad confere o id antes de virar nome de recurso.
        if (!_zoneView.TryLoad(change.ZoneId, out var zoneError))
        {
            GD.Print($"Falha ao carregar a zona: {zoneError}");
            EndSession(PlayerMessages.ZoneLoadFailed);
        }
    }

    /// <summary>Apaga todos os bonecos e a câmera provisória.</summary>
    private void ClearAvatars()
    {
        foreach (var avatar in _avatars.Values)
        {
            avatar.QueueFree();
        }

        _avatars.Clear();
        RemoveCamera();
    }

    /// <summary>
    /// Tela de carregamento da troca de zona, criada em código: um retângulo
    /// escuro cobrindo a tela, com o aviso no meio. Começa escondida.
    /// </summary>
    private static ColorRect CreateLoadingScreen()
    {
        var screen = new ColorRect
        {
            Name = "LoadingScreen",
            Color = Colors.Black,
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop,
        };
        screen.SetAnchorsPreset(LayoutPreset.FullRect);

        var label = new Label
        {
            Text = PlayerMessages.LoadingZone,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.SetAnchorsPreset(LayoutPreset.FullRect);
        screen.AddChild(label);

        return screen;
    }

    private void ShowStartScreen(string notice)
    {
        ClearAvatars();
        _loadingScreen.Visible = false;
        _zoneView.Clear();
        _selfId = null;
        _inGame = false;
        _movement.Reset();

        _world.Visible = false;
        _startScreen.Visible = true;
        _enterButton.Disabled = false;
        _noticeLabel.Text = notice;
    }

    private void CloseConnection()
    {
        _connection?.Dispose();
        _connection = null;
    }
}
