using System.Collections.Generic;
using Godot;
using Valdren.Client.Network;
using Valdren.Client.Screens;
using Valdren.Shared;
using Valdren.Shared.Messages;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Cena principal do cliente. Conduz o fluxo entre as três telas
/// (<see cref="LoginScreen"/>, <see cref="CharacterListScreen"/> e
/// <see cref="CharacterCreateScreen"/>, que não conhecem a rede) e o jogo (a
/// zona indicada pelo servidor, com os bonecos, a câmera que segue o próprio
/// boneco dentro das bordas da zona e o minimapa, alternado pela tecla M).
/// Depois do login, a sessão fica selecionando personagem: a lista pede
/// <see cref="ListCharactersRequest"/>, a criação envia
/// <see cref="CreateCharacterRequest"/> e Entrar envia
/// <see cref="EnterWorldRequest"/>, sempre por ação do jogador e um pedido por
/// vez. Falha de criação ou de entrada fica na tela, sem fechar a conexão;
/// queda ou <see cref="ServerReject"/> volta ao login. Na troca de zona
/// (<see cref="ZoneChange"/>), uma tela de carregamento curta cobre a troca
/// do mapa. A rede roda fora da thread principal; aqui os eventos dela são
/// consumidos em <see cref="_Process"/>.
/// </summary>
public partial class Main : Control
{
    /// <summary>
    /// Duração mínima da tela de carregamento na troca de zona, em segundos.
    /// PROVISÓRIO: ajuste de interface, o bastante para a troca ser percebida
    /// sem atrasar o jogador.
    /// </summary>
    private const double MinLoadingSeconds = 0.3;

    /// <summary>
    /// Velocidade de suavização da câmera (<c>PositionSmoothingSpeed</c>).
    /// PROVISÓRIO: ajuste de interface; acompanha o passo de um tile sem
    /// deixar o jogador perto da borda da tela (o padrão do Godot, 5, atrasa demais).
    /// </summary>
    private const float CameraSmoothingSpeed = 8f;

    private readonly Dictionary<int, PlaceholderAvatar> _avatars = new();
    private readonly MovementInput _movement = new();

    private Node2D _world = null!;
    private Node2D _avatarLayer = null!;
    private ZoneView _zoneView = null!;
    private Camera2D? _camera;
    private LoginScreen _loginScreen = null!;
    private CharacterListScreen _listScreen = null!;
    private CharacterCreateScreen _createScreen = null!;
    private ColorRect _loadingScreen = null!;
    private Minimap _minimap = null!;

    private ServerConnection? _connection;

    // Nome pedido na criação em curso; aceito, vira o selecionado na lista refeita.
    private string? _requestedCreateName;

    // Personagem a selecionar quando a próxima lista chegar.
    private string? _selectOnNextList;
    private int? _selfId;
    private bool _inGame;
    private bool _minimapEnabled = true;
    private ulong _loadingHideAtMs;

    public override void _Ready()
    {
        GetNode<Label>("VersionLabel").Text = $"Versão do protocolo: {Protocol.Version}";

        _world = GetNode<Node2D>("World");
        _avatarLayer = GetNode<Node2D>("World/Avatars");
        _zoneView = GetNode<ZoneView>("World/ZoneView");
        _loginScreen = GetNode<LoginScreen>("LoginScreen");
        _listScreen = GetNode<CharacterListScreen>("CharacterListScreen");
        _createScreen = GetNode<CharacterCreateScreen>("CharacterCreateScreen");

        _loginScreen.LoginRequested += StartSession;
        _listScreen.EnterRequested += RequestEnter;
        _listScreen.CreateRequested += OpenCreateScreen;
        _createScreen.CreateRequested += RequestCreate;
        _createScreen.BackRequested += BackToList;

        // A tela de carregamento fica numa camada própria, presa à janela e por
        // cima do mundo: assim a câmera da zona nova não a tira da vista.
        var loadingLayer = new CanvasLayer { Name = "LoadingLayer", Layer = 10 };
        AddChild(loadingLayer);
        _loadingScreen = CreateLoadingScreen();
        loadingLayer.AddChild(_loadingScreen);

        // O minimapa também fica preso à janela, por cima do mundo e abaixo da
        // tela de carregamento.
        var minimapLayer = new CanvasLayer { Name = "MinimapLayer", Layer = 5 };
        AddChild(minimapLayer);
        _minimap = new Minimap { Name = "Minimap", Visible = false };
        minimapLayer.AddChild(_minimap);

        ShowLoginScreen(string.Empty);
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

        UpdateMinimapMarker();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Tecla física M (mesma posição em qualquer layout), só em jogo e sem
        // foco num campo de texto.
        if (@event is not InputEventKey { Pressed: true } key || key.IsEcho() || key.PhysicalKeycode != Key.M)
        {
            return;
        }

        if (!_inGame || GetViewport().GuiGetFocusOwner() is LineEdit)
        {
            return;
        }

        _minimapEnabled = !_minimapEnabled;
        UpdateMinimapVisibility();
        GetViewport().SetInputAsHandled();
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

    /// <summary>
    /// Conecta com os campos já validados pela tela de login, para entrar ou
    /// criar a conta (e entrar em seguida, depois da confirmação do servidor).
    /// </summary>
    private void StartSession(string host, int port, string username, string password, AccountOperation operation)
    {
        if (_connection is not null)
        {
            return;
        }

        _loginScreen.SetNotice(PlayerMessages.Connecting);
        _loginScreen.SetBusy(true);
        _movement.Reset();
        _connection = new ServerConnection(host, port, username, password, operation);
        _connection.Start();
    }

    /// <summary>
    /// Resposta a um pedido de conta: falha encerra a sessão com o texto do
    /// motivo e apaga a senha; a criação aceita segue para o login com os
    /// mesmos dados; o login aceito abre a lista de personagens.
    /// </summary>
    private void HandleAccountResult(AccountResult result)
    {
        if (!result.Success)
        {
            EndSession(RejectReasonTexts.For(result.Reason), clearPassword: true);
            return;
        }

        if (result.Operation == AccountOperation.CreateAccount)
        {
            _connection?.SendLogin();
            return;
        }

        // Login aceito: a senha já saiu da conexão e não fica mais no campo.
        _loginScreen.ClearPassword();
        RequestList(null);
    }

    /// <summary>
    /// Mostra a lista travada, à espera, e pede os personagens da conta; ao
    /// chegar, seleciona <paramref name="selectName"/> (ou o primeiro).
    /// </summary>
    private void RequestList(string? selectName)
    {
        if (_connection is null)
        {
            return;
        }

        _selectOnNextList = selectName;
        ShowOnly(_listScreen);
        _listScreen.SetBusy(true);
        _listScreen.Open(PlayerMessages.Waiting);
        _connection.Send(new ListCharactersRequest());
    }

    /// <summary>Preenche a lista recebida e libera os botões.</summary>
    private void HandleCharacterList(CharacterList list)
    {
        if (_connection is null)
        {
            return;
        }

        _listScreen.SetCharacters(list.Characters ?? [], _selectOnNextList);
        _selectOnNextList = null;
        _listScreen.SetNotice(string.Empty);
        _listScreen.SetBusy(false);
    }

    /// <summary>Entrar escolhido na lista: um pedido por vez, com a lista travada.</summary>
    private void RequestEnter(string name)
    {
        if (_connection is null)
        {
            return;
        }

        _listScreen.SetBusy(true);
        _listScreen.SetNotice(PlayerMessages.Waiting);
        _connection.Send(new EnterWorldRequest(name));
    }

    /// <summary>Abre a criação, sem enviar nada ao servidor.</summary>
    private void OpenCreateScreen()
    {
        if (_connection is null)
        {
            return;
        }

        ShowOnly(_createScreen);
        _createScreen.Open();
    }

    /// <summary>Volta da criação para a lista atual, sem enviar nada.</summary>
    private void BackToList()
    {
        if (_connection is null)
        {
            return;
        }

        ShowOnly(_listScreen);
        _listScreen.SetBusy(false);
        _listScreen.Open(string.Empty);
    }

    /// <summary>Criar escolhido: um pedido por vez, com a criação travada.</summary>
    private void RequestCreate(string name, string classId)
    {
        if (_connection is null)
        {
            return;
        }

        _requestedCreateName = name;
        _createScreen.SetBusy(true);
        _createScreen.SetNotice(PlayerMessages.Waiting);
        _connection.Send(new CreateCharacterRequest(name, classId));
    }

    /// <summary>
    /// Resposta a um pedido de personagem. Criação aceita volta à lista
    /// refeita, com o personagem novo selecionado; criação recusada fica na
    /// criação com o motivo. Entrada recusada fica na lista com o motivo;
    /// aceita, espera o <see cref="ServerWelcome"/>. A conexão continua.
    /// </summary>
    private void HandleCharacterResult(CharacterResult result)
    {
        if (result.Operation == CharacterOperation.Create)
        {
            var createdName = _requestedCreateName;
            _requestedCreateName = null;
            if (result.Success)
            {
                RequestList(createdName);
                return;
            }

            _createScreen.SetNotice(RejectReasonTexts.For(result.Reason));
            _createScreen.SetBusy(false);
            return;
        }

        if (!result.Success)
        {
            _listScreen.SetNotice(RejectReasonTexts.For(result.Reason));
            _listScreen.SetBusy(false);
        }
    }

    /// <summary>Deixa visível só a tela indicada (ou nenhuma, com <c>null</c>).</summary>
    private void ShowOnly(Control? screen)
    {
        _loginScreen.Visible = screen == _loginScreen;
        _listScreen.Visible = screen == _listScreen;
        _createScreen.Visible = screen == _createScreen;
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
                RebuildMinimap();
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
            case AccountResult result:
                HandleAccountResult(result);
                break;
            case CharacterList list:
                HandleCharacterList(list);
                break;
            case CharacterResult characterResult:
                HandleCharacterResult(characterResult);
                break;
            case ServerReject reject:
                // Encerra já a conexão: a queda que o servidor faz logo depois
                // não gera outro evento e não troca este texto.
                EndSession(RejectReasonTexts.For(reject.Reason), clearPassword: true);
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
            CreateCamera(avatar);
        }
    }

    /// <summary>
    /// Cria a câmera presa ao próprio boneco: segue com suavização e para nas
    /// bordas da zona. Começa já sobre o boneco, sem deslizar da posição antiga.
    /// </summary>
    private void CreateCamera(PlaceholderAvatar avatar)
    {
        _camera = new Camera2D
        {
            Name = "Camera",
            PositionSmoothingEnabled = true,
            PositionSmoothingSpeed = CameraSmoothingSpeed,
            LimitSmoothed = true,
        };

        if (_zoneView.Map is { } map)
        {
            var bounds = CameraBounds.ForZone(map.Grid);
            _camera.LimitLeft = bounds.Left;
            _camera.LimitTop = bounds.Top;
            _camera.LimitRight = bounds.Right;
            _camera.LimitBottom = bounds.Bottom;
        }

        avatar.AddChild(_camera);
        _camera.MakeCurrent();
        _camera.ResetSmoothing();
        _camera.ForceUpdateScroll();
    }

    /// <summary>Refaz o minimapa com a zona montada pelo <see cref="ZoneView"/>.</summary>
    private void RebuildMinimap()
    {
        if (_zoneView.Map is { } map)
        {
            _minimap.SetZone(map);
        }
        else
        {
            _minimap.Clear();
        }

        UpdateMinimapVisibility();
    }

    /// <summary>O minimapa só aparece em jogo, com zona montada e ligado pela tecla M.</summary>
    private void UpdateMinimapVisibility()
    {
        _minimap.Visible = _inGame && _minimapEnabled && _zoneView.Map is not null;
    }

    /// <summary>Põe o marcador do minimapa na posição (interpolada) do próprio boneco.</summary>
    private void UpdateMinimapMarker()
    {
        if (_selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _minimap.SetPlayerTile(self.Position / ZoneView.TileSize);
        }
        else
        {
            _minimap.HidePlayer();
        }
    }

    /// <summary>Tira a câmera e volta a vista para a origem.</summary>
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
        _loginScreen.SetNotice(string.Empty);
        _listScreen.SetNotice(string.Empty);

        // Dentro do jogo, a senha não fica mais no campo.
        _loginScreen.ClearPassword();
        GetViewport().GuiReleaseFocus();
        ShowOnly(null);
        _world.Visible = true;
    }

    /// <summary>
    /// Fecha a conexão, limpa os bonecos e volta ao login com o aviso; na
    /// falha de conta, apaga também a senha digitada.
    /// </summary>
    private void EndSession(string notice, bool clearPassword = false)
    {
        CloseConnection();
        if (clearPassword)
        {
            _loginScreen.ClearPassword();
        }

        ShowLoginScreen(notice);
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
            return;
        }

        RebuildMinimap();
    }

    /// <summary>Apaga todos os bonecos e a câmera.</summary>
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

    private void ShowLoginScreen(string notice)
    {
        ClearAvatars();
        _loadingScreen.Visible = false;
        _zoneView.Clear();
        _selfId = null;
        _inGame = false;
        _movement.Reset();

        // A escolha da tecla M vale só para a sessão; a próxima começa com o minimapa ligado.
        _minimapEnabled = true;
        _minimap.Clear();
        UpdateMinimapVisibility();

        _world.Visible = false;
        ShowOnly(_loginScreen);
        _loginScreen.Open(notice);
    }

    private void CloseConnection()
    {
        _connection?.Dispose();
        _connection = null;
        _requestedCreateName = null;
        _selectOnNextList = null;
    }
}
