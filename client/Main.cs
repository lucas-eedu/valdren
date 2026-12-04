using System;
using System.Collections.Generic;
using Godot;
using Valdren.Client.Audio;
using Valdren.Client.Interface;
using Valdren.Client.Network;
using Valdren.Client.Screens;
using Valdren.Shared;
using Valdren.Shared.ActionBar;
using Valdren.Shared.Audio;
using Valdren.Shared.Chat;
using Valdren.Shared.Combat;
using Valdren.Shared.Data;
using Valdren.Shared.Dialogs;
using Valdren.Shared.Hunting;
using Valdren.Shared.Interface;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Navigation;
using Valdren.Shared.Parties;
using Valdren.Shared.Pvp;
using Valdren.Shared.Quests;
using Valdren.Shared.Shops;
using Valdren.Shared.Skills;
using Valdren.Shared.Trade;
using Valdren.Shared.World;

namespace Valdren.Client;

/// <summary>
/// Cena principal do cliente. Conduz o fluxo entre as três telas
/// (<see cref="LoginScreen"/>, <see cref="CharacterListScreen"/> e
/// <see cref="CharacterCreateScreen"/>, que não conhecem a rede) e o jogo. As
/// três telas ficam na camada de entrada (<c>EntryLayer</c>, presa à janela e
/// abaixo do HUD), sobre o fundo animado (<see cref="EntryBackground"/>): o
/// login tem painel próprio com coluna lateral, centralizado logo abaixo do
/// logo; a lista de personagens (com os cartões, o boneco no foco de luz e a
/// confirmação de apagar) e a criação de personagem (com a classe, o boneco
/// girando, a aparência e o nome) ocupam a camada de entrada em tela cheia, e
/// só o login usa a coluna com o logo. O logo
/// aparece só no login, com o fade de entrada (<see cref="ScreenFade"/>) a
/// cada troca e o rodapé com a versão do cliente e do protocolo
/// (<see cref="ClientVersionText"/>); em jogo, a camada some. O último
/// personagem usado em cada conta fica em <see cref="SelectionPreferences"/>. O
/// jogo mostra a zona indicada pelo servidor, com os bonecos, a câmera que
/// segue o próprio boneco dentro das bordas da zona e o minimapa, alternado
/// pela tecla M. A iluminação da zona (luz ambiente, fontes de luz e a luz do
/// jogador no escuro) fica no <see cref="ZoneLighting"/>, filho de <c>World</c>.
/// Depois do login, a sessão fica selecionando personagem: a lista pede
/// <see cref="ListCharactersRequest"/>, a criação envia
/// <see cref="CreateCharacterRequest"/>, Apagar envia
/// <see cref="DeleteCharacterRequest"/> e Entrar envia
/// <see cref="EnterWorldRequest"/>, sempre por ação do jogador e um pedido por
/// vez. Falha de criação, de apagar ou de entrada fica na tela, sem fechar a conexão;
/// queda ou <see cref="ServerReject"/> volta ao login. Na troca de zona
/// (<see cref="ZoneChange"/>), uma tela de carregamento curta cobre a troca
/// do mapa. Em jogo, o alvo é escolhido com o clique esquerdo ou com Tab
/// (<see cref="SelectTarget"/>) e limpo com Esc (<see cref="ClearTarget"/>);
/// o <see cref="CombatHud"/> mostra as barras e o quadro do alvo e a
/// <see cref="DeathScreen"/> envia o <see cref="RespawnRequest"/> (ver
/// <c>docs/tecnico/interface-de-combate.md</c>). Os jogadores são bonecos em
/// camadas refeitos a cada <see cref="EntityAppearance"/>, com animação de
/// ataque, skill (<see cref="SkillUsed"/>), dano e morte (ver
/// <c>docs/tecnico/boneco-em-camadas.md</c>). As teclas I e C alternam as
/// janelas de inventário e equipamento, espelhos do estado enviado pelo
/// servidor; todo gesto nelas vira pedido (<see cref="ItemActions"/>) e Esc
/// as fecha antes de limpar o alvo (ver <c>docs/tecnico/telas-de-itens.md</c>).
/// As teclas do mapa (<see cref="ActionBarKeymap"/>, salvo pelo
/// <see cref="KeymapPreferences"/>) e o clique esquerdo usam os 24 espaços da
/// barra de ação (<see cref="ActionBarHud"/>, com o estado no
/// <see cref="ClientActionBar"/>): skill com a mira de área
/// (<see cref="AreaAimIndicator"/>) para as de chão, consumível com
/// <see cref="UseItem"/>. A tecla K abre o livro de skills
/// (<see cref="SkillBookWindow"/>), de onde as skills aprendidas são
/// arrastadas para a barra; os consumíveis vêm do inventário (ver
/// <c>docs/tecnico/barra-de-acao.md</c>). O primeiro clique num
/// NPC só o escolhe como alvo; o segundo clique nele abre a conversa
/// (<see cref="InteractWithEntity"/>, que também pega o item de coleta). A
/// tecla F (<see cref="InteractKey"/>) conversa com o alvo, quando é NPC ou
/// item de coleta ao alcance, ou senão com o NPC mais próximo ao alcance
/// (<see cref="NpcInteraction"/>); sem NPC por perto, não faz nada. Com um NPC
/// ao alcance aparece a dica "F — Falar". O duplo clique numa missão (no
/// <see cref="QuestTracker"/>, o painel da missão atual, ou no <see cref="QuestJournal"/>),
/// o clique no chão vazio e o clique sem arrasto no minimapa fazem o personagem caminhar sozinho até o objetivo ou o tile
/// (<see cref="AutoWalker"/>, por passos normais de <see cref="MoveIntent"/>);
/// ao chegar a um NPC, a conversa abre pelo mesmo pedido da tecla F. Tecla de
/// movimento, novo clique no chão, diálogo aberto, dano dado ou recebido e
/// morte cancelam a caminhada (ver <c>docs/tecnico/caminhada-automatica.md</c>).
/// O macro de caça (<see cref="HuntMacro"/>, ligado por <c>/cacar</c> ou pelo
/// painel da tecla <c>`</c>, <see cref="AutoHuntWindow"/>) caça sozinho em
/// volta do ponto de partida com as marcas de uso automático da barra, pelos
/// mesmos pedidos das teclas; tecla de movimento, clique no chão, clique no
/// minimapa e duplo clique de missão o param (ver <c>docs/tecnico/macro-de-caca.md</c>).
/// A conversa é mostrada na
/// <see cref="DialogWindow"/>, onde F escolhe a primeira opção e as teclas 1 a
/// 9 escolhem pelo número, com precedência sobre a barra; uma escolha por vez
/// até a resposta do servidor (<see cref="DialogReplyGate"/>). As missões ativas vêm do
/// servidor para o <see cref="ClientQuestState"/> e aparecem no
/// <see cref="QuestTracker"/> (só a missão atual, embaixo do minimapa) e no
/// <see cref="QuestJournal"/> (tecla L, com o abandono confirmado); os
/// marcadores "!" e "?" são sempre os do último <see cref="NpcQuestMarker"/>,
/// acima do NPC e no minimapa redondo do canto inferior direito, que também
/// mostra os NPCs, os pontos <c>local</c> dos objetivos <c>ir_ate</c> ativos e
/// o objetivo da missão atual (ver <c>docs/tecnico/interface-de-missoes.md</c>
/// e <c>docs/tecnico/minimapa.md</c>). Esc esconde o diálogo (e só
/// isso, quando ele está aberto), senão sai da mira, depois fecha o diário,
/// depois o livro de skills, depois o painel da caça, depois as janelas de itens e por último limpa o
/// alvo. Recusas, o aprendizado e os avisos de missão aparecem
/// como aviso curto acima da fileira de buffs. O chat (<see cref="ChatWindow"/>, com o
/// histórico em <see cref="ChatLog"/>) abre com Enter: enquanto digita, Enter
/// envia, Esc cancela, WASD não move e nenhum atalho age; a linha passa pelo
/// <see cref="ChatCommandParser"/> (texto local, <c>/g</c>, <c>/convidar</c>,
/// <c>/sair</c>) e as mensagens, recusas e avisos de chat e grupo viram linhas
/// do histórico. O grupo vem do servidor para o <see cref="ClientPartyState"/>
/// e aparece no <see cref="PartyFrame"/> (sair, expulsar, passar a liderança e
/// clique que escolhe o membro como alvo) e no minimapa; o convite recebido
/// aparece no <see cref="PartyInviteDialog"/>; o botão direito em outro
/// jogador oferece o convite (ver <c>docs/tecnico/interface-de-chat-e-grupo.md</c>).
/// Alt+Enter alterna tela cheia e janela em qualquer tela
/// (<see cref="DisplayModeToggle"/>; ver
/// <c>docs/tecnico/2026-12-03-resolucao-e-tela-cheia.md</c>). A rede roda fora
/// da thread principal; aqui os eventos dela são consumidos em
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

    /// <summary>
    /// Velocidade de suavização da câmera (<c>PositionSmoothingSpeed</c>).
    /// PROVISÓRIO: ajuste de interface; acompanha o passo de um tile sem
    /// deixar o jogador perto da borda da tela (o padrão do Godot, 5, atrasa demais).
    /// </summary>
    private const float CameraSmoothingSpeed = 8f;

    /// <summary>
    /// Alcance do Tab, em tiles (Chebyshev). PROVISÓRIO: ajuste de interface;
    /// cabe na tela padrão e não escolhe monstro fora da vista.
    /// </summary>
    private const int TabRangeTiles = 12;

    /// <summary>
    /// Meia largura da caixa do clique em volta do centro do boneco, em
    /// pixels. PROVISÓRIO: meio tile.
    /// </summary>
    private const float ClickHalfSize = ZoneView.TileSize / 2f;

    /// <summary>
    /// Tempo dos avisos curtos (recusas e aprendizado), em segundos.
    /// PROVISÓRIO: igual ao aviso de subida de nível.
    /// </summary>
    private const double NoticeSeconds = CombatHud.LevelUpSeconds;

    /// <summary>
    /// <c>ZIndex</c> da mira de área: por cima da camada <c>acima</c>
    /// (<see cref="ZoneView.AboveZIndex"/>) e abaixo dos nomes
    /// (<see cref="EntityAvatar.NameZIndex"/>). PROVISÓRIO.
    /// </summary>
    private const int AimZIndex = 6;

    // Teclas físicas das escolhas do diálogo (1 a 9), com precedência sobre a barra
    // enquanto a janela está visível. PROVISÓRIO.
    private static readonly Key[] DialogChoiceKeys =
        [Key.Key1, Key.Key2, Key.Key3, Key.Key4, Key.Key5, Key.Key6, Key.Key7, Key.Key8, Key.Key9];

    // Ids dos itens do menu do botão direito num jogador.
    private const int InviteMenuId = 1;
    private const int TradeMenuId = 2;
    private const int ShopMenuId = 3;
    private const int AttackMenuId = 4;

    // Último karma recebido do servidor (KarmaChanged); nulo antes do primeiro,
    // para a entrada sem karma não virar linha no chat. Limpo na volta ao login.
    private int? _selfKarma;

    // Troca aberta do próprio jogador, como o servidor a enviou.
    private readonly ClientTradeState _trade = new();

    // Lojas de jogador: a montagem da própria, a loja vista e as placas (#237).
    private readonly ClientShopState _shop = new();

    // Missões ativas e marcadores dos NPCs, como o servidor os enviou.
    private readonly ClientQuestState _quests = new();

    // Histórico do chat e grupo do próprio jogador (com o convite pendente), como o servidor os enviou.
    private readonly ChatLog _chatLog = new();
    private readonly ClientPartyState _party = new();

    // Membros do grupo a passar ao minimapa, refeito a cada quadro.
    private readonly List<(int EntityId, Vector2 Tile)> _partyMinimapPoints = new();

    private readonly Dictionary<int, EntityAvatar> _avatars = new();

    /// <summary>Escolhe o projétil de cada dano pela última skill de quem atacou (#229).</summary>
    private readonly ProjectileSelector _projectiles = new();

    // Última aparência recebida de cada jogador (equipamento e Look); aplicada também ao boneco criado depois dela.
    private readonly Dictionary<int, (string[] Slots, CharacterLook? Look)> _appearances = new();
    private readonly MovementInput _movement = new();

    // Inventário e equipamento do próprio personagem, como o servidor os enviou.
    private readonly ClientItemState _items = new();

    // Personagens da última lista, para achar a classe de quem entrou.
    private readonly List<CharacterSummary> _lastCharacters = new();

    // Caminhos da camada de entrada na cena.
    private const string EntryColumnPath = "EntryLayer/EntryCenter/EntryColumn";

    private CanvasLayer _entryLayer = null!;
    private EntryBackground _entryBackground = null!;
    private Control _entryColumn = null!;
    private Control _logo = null!;

    // Usuário do pedido de conta em curso, para o login voltar preenchido
    // depois da criação e para o "Lembrar usuário".
    private string _sessionUsername = string.Empty;

    // Servidor e porta da sessão, para a chave do último personagem usado.
    private string _sessionHost = string.Empty;
    private int _sessionPort;

    // Tela de entrada visível agora; nula em jogo (para saber quando fazer o fade).
    private Control? _shownScreen;

    private Node2D _world = null!;
    private Node2D _avatarLayer = null!;
    private ZoneView _zoneView = null!;
    private ZoneLighting _zoneLighting = null!;
    private Camera2D? _camera;
    private LoginScreen _loginScreen = null!;
    private CharacterListScreen _listScreen = null!;
    private CharacterCreateScreen _createScreen = null!;
    private ColorRect _loadingScreen = null!;
    private Minimap _minimap = null!;
    private CombatHud _hud = null!;
    private DeathScreen _deathScreen = null!;
    private InventoryWindow _inventoryWindow = null!;
    private EquipmentWindow _equipmentWindow = null!;
    private DialogWindow _dialogWindow = null!;
    private QuestTracker _questTracker = null!;
    private QuestJournal _questJournal = null!;
    private ActionBarHud _actionBarHud = null!;
    private SkillBookWindow _skillBook = null!;
    private AreaAimIndicator _areaAim = null!;
    private Label _noticeLabel = null!;
    private ulong _noticeHideAtMs;

    // Dica "F — Falar", visível com um NPC ao alcance e o diálogo escondido.
    private Label _talkHintLabel = null!;

    // Uma escolha de diálogo por vez, até a resposta do servidor (ou o prazo).
    private readonly DialogReplyGate _replyGate = new();

    // Caminhada automática (#228): criada no primeiro uso, com as saídas de todas as zonas embutidas.
    private AutoWalker? _autoWalker;

    // Contorno do destino da caminhada no mundo.
    private AutoWalkMarker _walkMarker = null!;

    // A caminhada atravessou uma saída: espera o próprio boneco na zona nova e o fim do carregamento.
    private bool _walkAwaitingZone;

    // Macro de caça (#232): a máquina, o painel, o contorno da área e os ajustes da máquina.
    private readonly HuntMacro _hunt = new();
    private AutoHuntWindow _huntWindow = null!;
    private AutoWalkMarker _huntMarker = null!;
    private HuntSettings _huntSettings = HuntSettings.Default;
    private ChatWindow _chatWindow = null!;
    private PartyFrame _partyFrame = null!;
    private PartyInviteDialog _inviteDialog = null!;
    private TradeWindow _tradeWindow = null!;
    private TradeRequestDialog _tradeRequestDialog = null!;
    private ShopSetupWindow _shopSetupWindow = null!;
    private ShopWindow _shopWindow = null!;
    private PopupMenu _playerMenu = null!;

    // Jogador do menu do botão direito aberto.
    private int _playerMenuTargetId;
    private string _playerMenuTargetName = string.Empty;

    // Estado da barra de ação do personagem em jogo; nulo fora do jogo ou sem dados.
    private ClientActionBar? _skills;

    // Buffs e debuffs da própria entidade, para a fileira acima da barra.
    private readonly ActiveEffectsView _effects = new();

    // Teclas da barra, lidas das preferências da máquina.
    private ActionBarKeymap _keymap = new();

    // Skill de área em mira; nula fora da mira.
    private SkillData? _aimingSkill;

    private ServerConnection? _connection;

    // Classe e nível do personagem em jogo e o último PlayerStatus, para as janelas de itens.
    private string _selfClassId = string.Empty;
    private int _selfLevel;
    private PlayerStatus? _lastStatus;

    // Alvo escolhido localmente (o servidor guarda o dele).
    private int? _targetId;

    // O próprio jogador morreu e ainda não renasceu.
    private bool _selfDead;

    // Nome pedido na criação em curso; aceito, vira o selecionado na lista refeita.
    private string? _requestedCreateName;

    // Personagem a selecionar quando a próxima lista chegar.
    private string? _selectOnNextList;

    // Aviso a mostrar quando a próxima lista chegar (o "apagado"); nulo = sem aviso.
    private string? _noticeOnNextList;

    // Nome do pedido de entrada em curso; vira o último usado quando o ServerWelcome chega.
    private string? _pendingEnterName;

    // Nome do pedido de apagar em curso, para o aviso de apagado.
    private string? _pendingDeleteName;
    private int? _selfId;

    // Ainda não se mexeu desde a entrada no mundo: ligado no ServerWelcome e
    // desligado no primeiro EntityMoved do próprio personagem. Enquanto ligado,
    // o próprio boneco se vira para o NPC vizinho (SpriteFacingRules.TowardAdjacent).
    private bool _faceNpcUntilMoved;

    // Último centro do próprio boneco passado ao esmaecer da camada acima; sem
    // boneco, o círculo fica aqui enquanto só a força desce.
    private Vector2 _lastAboveCenter = Vector2.Zero;
    private bool _inGame;

    // Recolher automático do loot: espelho do servidor, ligado a cada entrada
    // no mundo e atualizado pelo AutoLootState.
    private bool _autoLoot = true;
    private bool _minimapEnabled = true;
    private ulong _loadingHideAtMs;

    /// <summary>
    /// Intervalo da conferência do chefe perto (música de chefe), em
    /// milissegundos. PROVISÓRIO: 500.
    /// </summary>
    private const ulong MusicCheckIntervalMs = 500;

    // Som do jogo (#273): barramentos, música por zona e efeitos.
    private AudioDirector _audio = null!;
    private ulong _musicCheckAtMs;
    private readonly SoundSnapshotTracker _soundSnapshot = new();

    public override void _Ready()
    {
        // Som primeiro: os botões criados a seguir já ganham o clique.
        _audio = new AudioDirector { Name = "AudioDirector" };
        AddChild(_audio);

        // O Main cobre a tela inteira: sem isto, ele pegaria o clique no mundo.
        MouseFilter = MouseFilterEnum.Ignore;

        _world = GetNode<Node2D>("World");
        _audio.AttachWorld(_world);
        _avatarLayer = GetNode<Node2D>("World/Avatars");
        _zoneView = GetNode<ZoneView>("World/ZoneView");

        // Iluminação da zona: luz ambiente e fontes de luz, só no mundo.
        _zoneLighting = new ZoneLighting { Name = "ZoneLighting" };
        _world.AddChild(_zoneLighting);

        // Camada de entrada: fundo animado, logo com o login, seleção e criação em tela cheia e rodapé.
        _entryLayer = GetNode<CanvasLayer>("EntryLayer");
        _entryBackground = GetNode<EntryBackground>("EntryLayer/EntryBackground");
        _entryColumn = GetNode<Control>(EntryColumnPath);
        _logo = GetNode<Control>(EntryColumnPath + "/Logo");

        // O login tem painel próprio (formulário e coluna lateral) logo abaixo do logo.
        _loginScreen = GetNode<LoginScreen>(EntryColumnPath + "/LoginScreen");
        _listScreen = GetNode<CharacterListScreen>("EntryLayer/CharacterListScreen");
        _createScreen = GetNode<CharacterCreateScreen>("EntryLayer/CharacterCreateScreen");
        GetNode<Label>("EntryLayer/Footer").Text = ClientVersionText.Format(
            ProjectSettings.GetSetting("application/config/version").AsString(), Protocol.Version);

        _loginScreen.LoginRequested += StartSession;
        _listScreen.EnterRequested += RequestEnter;
        _listScreen.CreateRequested += OpenCreateScreen;
        _listScreen.DeleteRequested += RequestDelete;
        _listScreen.BackRequested += BackToLogin;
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
        _minimap.TileClicked += HandleMinimapClick;

        // O painel da missão atual fica na camada do minimapa, logo abaixo do
        // círculo, e continua visível com o minimapa desligado (#234).
        _questTracker = GD.Load<PackedScene>("res://Screens/QuestTracker.tscn").Instantiate<QuestTracker>();
        minimapLayer.AddChild(_questTracker);

        // O HUD de combate fica abaixo do minimapa; a tela de morte, por cima
        // dos dois e abaixo da tela de carregamento.
        var hudLayer = new CanvasLayer { Name = "HudLayer", Layer = 4 };
        AddChild(hudLayer);
        _hud = new CombatHud { Name = "CombatHud", Visible = false };
        hudLayer.AddChild(_hud);

        // A barra de ação e a linha dos avisos curtos ficam na camada do HUD.
        _keymap = KeymapPreferences.Load();
        _actionBarHud = new ActionBarHud { Name = "ActionBarHud", Visible = false };
        hudLayer.AddChild(_actionBarHud);
        _actionBarHud.Keymap = _keymap;
        _actionBarHud.Items = _items;
        _actionBarHud.Effects = _effects;
        _actionBarHud.SlotPressed += PressSlot;
        _actionBarHud.AutoUseToggled += ToggleAutoUse;
        _actionBarHud.SlotDropped += HandleActionBarDrop;
        _actionBarHud.SlotDraggedOut += slot => SendActionBar(new SetActionBarSlot(slot, ActionBarSlotKind.Empty, string.Empty, false));
        _noticeLabel = CreateNoticeLabel();
        hudLayer.AddChild(_noticeLabel);
        _talkHintLabel = CreateTalkHintLabel();
        hudLayer.AddChild(_talkHintLabel);

        // O chat e o quadro do grupo também ficam na camada do HUD.
        _chatWindow = GD.Load<PackedScene>("res://Screens/ChatWindow.tscn").Instantiate<ChatWindow>();
        hudLayer.AddChild(_chatWindow);
        _chatWindow.LineSubmitted += HandleChatLine;
        _partyFrame = GD.Load<PackedScene>("res://Screens/PartyFrame.tscn").Instantiate<PartyFrame>();
        hudLayer.AddChild(_partyFrame);
        _partyFrame.MemberClicked += HandlePartyMemberClick;
        _partyFrame.PromoteRequested += id => SendPartyRequest(new PartyPromote(id));
        _partyFrame.KickRequested += id => SendPartyRequest(new PartyKick(id));
        _partyFrame.LeaveRequested += () => SendPartyRequest(new PartyLeave());

        // Menu do botão direito num jogador no mundo.
        _playerMenu = new PopupMenu { Name = "PlayerMenu" };
        _playerMenu.AddItem(ChatClientTexts.InviteToParty, InviteMenuId);
        _playerMenu.AddItem(TradeTexts.ProposeTrade, TradeMenuId);
        _playerMenu.AddItem(ShopTexts.ViewShop, ShopMenuId);
        _playerMenu.AddItem(PvpTexts.AttackMenu, AttackMenuId);
        _playerMenu.IdPressed += HandlePlayerMenu;
        AddChild(_playerMenu);

        // A mira de área fica no mundo, por cima dos bonecos e da camada 'acima'.
        _areaAim = new AreaAimIndicator { Name = "AreaAim", Visible = false, ZIndex = AimZIndex };
        _world.AddChild(_areaAim);

        // O destino da caminhada automática fica na mesma altura da mira.
        _walkMarker = new AutoWalkMarker { Name = "AutoWalkMarker", Visible = false, ZIndex = AimZIndex };
        _world.AddChild(_walkMarker);

        // O contorno da área de caça, enquanto o macro está ligado, também.
        _huntMarker = new AutoWalkMarker { Name = "HuntAreaMarker", Visible = false, ZIndex = AimZIndex };
        _world.AddChild(_huntMarker);

        var deathLayer = new CanvasLayer { Name = "DeathLayer", Layer = 8 };
        AddChild(deathLayer);
        _deathScreen = new DeathScreen { Name = "DeathScreen" };
        deathLayer.AddChild(_deathScreen);
        _deathScreen.RespawnRequested += RequestRespawn;

        // As janelas de itens ficam acima do HUD e do minimapa e abaixo da
        // tela de morte e da de carregamento.
        var windowsLayer = new CanvasLayer { Name = "WindowsLayer", Layer = 6 };
        AddChild(windowsLayer);
        _inventoryWindow = GD.Load<PackedScene>("res://Screens/InventoryWindow.tscn").Instantiate<InventoryWindow>();
        windowsLayer.AddChild(_inventoryWindow);
        _equipmentWindow = GD.Load<PackedScene>("res://Screens/EquipmentWindow.tscn").Instantiate<EquipmentWindow>();
        windowsLayer.AddChild(_equipmentWindow);
        _inventoryWindow.SlotDoubleClicked += HandleSlotDoubleClick;
        _inventoryWindow.ItemDropped += HandleItemDrop;
        _inventoryWindow.CloseRequested += _inventoryWindow.Close;
        _equipmentWindow.SlotDoubleClicked += HandleSlotDoubleClick;
        _equipmentWindow.ItemDropped += HandleItemDrop;
        _equipmentWindow.CloseRequested += _equipmentWindow.Close;
        _dialogWindow = GD.Load<PackedScene>("res://Screens/DialogWindow.tscn").Instantiate<DialogWindow>();
        windowsLayer.AddChild(_dialogWindow);
        _dialogWindow.ChoiceSelected += RequestDialogChoice;
        _questJournal = GD.Load<PackedScene>("res://Screens/QuestJournal.tscn").Instantiate<QuestJournal>();
        windowsLayer.AddChild(_questJournal);
        _questJournal.AbandonRequested += RequestAbandonQuest;
        _questJournal.CloseRequested += _questJournal.Close;

        // Livro de skills (tecla K), na camada das janelas.
        _skillBook = new SkillBookWindow { Name = "SkillBook" };
        windowsLayer.AddChild(_skillBook);
        _skillBook.KeymapChanged += keymap =>
        {
            _keymap = keymap;
            _actionBarHud.Keymap = keymap;
        };

        // Painel do macro de caça (tecla `), na camada das janelas.
        _huntSettings = HuntPreferences.Load();
        _huntWindow = new AutoHuntWindow { Name = "AutoHunt" };
        windowsLayer.AddChild(_huntWindow);
        _huntWindow.ToggleRequested += ToggleHunt;
        _huntWindow.SettingsChanged += ChangeHuntSettings;
        RefreshHuntWindow();

        // Duplo clique numa missão (diário ou painel da missão atual): caminhada automática até o objetivo.
        _questJournal.QuestActivated += StartQuestWalk;
        _questTracker.QuestActivated += StartQuestWalk;

        // O convite de grupo fica na camada das janelas.
        _inviteDialog = GD.Load<PackedScene>("res://Screens/PartyInviteDialog.tscn").Instantiate<PartyInviteDialog>();
        windowsLayer.AddChild(_inviteDialog);
        _inviteDialog.Answered += AnswerInvite;
        _inviteDialog.TimedOut += _party.ClearInvite;

        // A janela da troca e o pedido de troca recebido também (#236).
        _tradeWindow = new TradeWindow { Name = "TradeWindow" };
        windowsLayer.AddChild(_tradeWindow);
        _tradeWindow.ItemDropped += OfferDroppedItem;
        _tradeWindow.EntryClicked += RemoveOfferedItem;
        _tradeWindow.ConfirmRequested += ConfirmTrade;
        _tradeWindow.CancelRequested += CancelTrade;
        _tradeRequestDialog = new TradeRequestDialog { Name = "TradeRequestDialog" };
        windowsLayer.AddChild(_tradeRequestDialog);
        _tradeRequestDialog.Answered += accept => SendPartyRequest(new TradeRequestResponse(accept));

        // A montagem da própria loja e a janela da loja vista (#237).
        _shopSetupWindow = new ShopSetupWindow { Name = "ShopSetupWindow" };
        windowsLayer.AddChild(_shopSetupWindow);
        _shopSetupWindow.ItemDropped += AddDroppedShopItem;
        _shopSetupWindow.KindChanged += kind => _shop.SetKind(kind);
        _shopSetupWindow.TitleChanged += title => _shop.SetTitle(title);
        _shopSetupWindow.QuantityChanged += (index, quantity) => _shop.SetQuantity(index, quantity);
        _shopSetupWindow.PriceChanged += (index, price) => _shop.SetPrice(index, price);
        _shopSetupWindow.RemoveRequested += RemoveShopEntry;
        _shopSetupWindow.OpenRequested += RequestOpenShop;
        _shopSetupWindow.CloseRequested += _shopSetupWindow.Close;
        _shopWindow = new ShopWindow { Name = "ShopWindow" };
        windowsLayer.AddChild(_shopWindow);
        _shopWindow.DealRequested += RequestShopDeal;
        _shopWindow.CloseShopRequested += () => SendPartyRequest(new ShopClose());
        _shopWindow.CloseRequested += CloseShopWindow;

        // Alt+Enter alterna tela cheia e janela, em qualquer tela (#220). Fica
        // como o último filho de propósito: no Godot o _Input corre na ordem
        // inversa da árvore, então ele recebe a tecla antes do ChatWindow, do
        // CharacterListScreen e dos LineEdit, e o Alt+Enter não envia o chat,
        // não entra no mundo nem confirma o login.
        var displayModeToggle = new DisplayModeToggle { Name = "DisplayModeToggle" };
        AddChild(displayModeToggle);

        // Som de abrir e fechar as janelas do jogador e volumes das Opções (#273).
        foreach (CanvasItem window in new CanvasItem[]
                 {
                     _inventoryWindow, _equipmentWindow, _questJournal, _skillBook, _huntWindow,
                     _tradeWindow, _shopSetupWindow, _shopWindow,
                 })
        {
            window.VisibilityChanged += () => PlayWindowSound(window);
        }

        _loginScreen.SoundSettingsChanged += _audio.ApplySettings;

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
        // Enquanto digita no chat, a direção tratada é None: quem andava para.
        if (_inGame && !_loadingScreen.Visible && _connection is not null
            && _movement.TryGetChange(_chatWindow.IsTyping, out var direction))
        {
            // Tecla de movimento mudou: a caminhada automática para e vale a
            // direção das teclas, sem repetir a que a caminhada já mandou. O
            // macro de caça também para, do mesmo jeito.
            if (_hunt.IsActive)
            {
                ApplyHuntUpdate(_hunt.Stop(direction));
            }
            else if (_autoWalker is { IsActive: true } walker)
            {
                _walkAwaitingZone = false;
                SendWalkDirection(walker.Stop(direction));
                RefreshWalkMarkers();
            }
            else
            {
                // Só envia quando a direção muda, inclusive None ao soltar as teclas.
                _connection.Send(new MoveIntent(direction));
            }
        }

        UpdateAutoWalk();
        UpdateHunt();
        UpdateMinimapMarker();
        UpdateAboveFade(delta);
        UpdateLighting(delta);
        UpdateMusic();

        if (_noticeLabel.Text.Length > 0 && Time.GetTicksMsec() >= _noticeHideAtMs)
        {
            _noticeLabel.Text = string.Empty;
        }

        UpdateTalkHint();

        if (_aimingSkill is not null && _selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _areaAim.Refresh(self.TileX, self.TileY);
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        // Clique esquerdo no mundo: o que nenhum controle pegou chega aqui. Na
        // mira de área, o clique no chão lança a skill.
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            if (_inGame)
            {
                if (_aimingSkill is not null)
                {
                    ConfirmAim();
                }
                else
                {
                    HandleWorldClick();
                }

                GetViewport().SetInputAsHandled();
            }

            return;
        }

        // Botão direito no mundo: em outro jogador, o menu de convite.
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Right })
        {
            if (_inGame)
            {
                OpenPlayerMenu();
                GetViewport().SetInputAsHandled();
            }

            return;
        }

        // Teclas físicas (mesma posição em qualquer layout), só em jogo, sem
        // foco num campo de texto e fora da digitação do chat.
        if (@event is not InputEventKey { Pressed: true } key || key.IsEcho())
        {
            return;
        }

        if (!_inGame || _chatWindow.IsTyping || GetViewport().GuiGetFocusOwner() is LineEdit)
        {
            return;
        }

        // Enter (ou o do teclado numérico) abre a digitação do chat.
        if (key.PhysicalKeycode is Key.Enter or Key.KpEnter)
        {
            if (!_loadingScreen.Visible)
            {
                _chatWindow.OpenInput();
            }

            GetViewport().SetInputAsHandled();
            return;
        }

        // Com o diálogo visível, 1 a 9 escolhem a opção e nunca usam skill
        // (sem a opção daquele número, a tecla não faz nada).
        if (_dialogWindow.Visible)
        {
            var choice = Array.IndexOf(DialogChoiceKeys, key.PhysicalKeycode);
            if (choice >= 0)
            {
                _dialogWindow.TryChooseByNumber(choice + 1);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        switch (key.PhysicalKeycode)
        {
            case Key.M:
                _minimapEnabled = !_minimapEnabled;
                UpdateMinimapVisibility();
                break;
            case Key.Tab:
                CycleTarget();
                break;
            case Key.I:
                ToggleWindow(_inventoryWindow);
                break;
            case Key.C:
                ToggleWindow(_equipmentWindow);
                break;
            case Key.F:
                PressInteractKey();
                break;
            case Key.L:
                ToggleJournal();
                break;
            case Key.K:
                ToggleSkillBook();
                break;
            case Key.Quoteleft:
                ToggleHuntWindow();
                break;
            case Key.Escape:
                // Esc: com o diálogo visível, só o esconde (sem escolha e sem
                // mexer em outra janela); senão, com a janela de troca visível,
                // cancela a troca; senão fecha as janelas de loja (a loja
                // continua aberta); senão sai da mira; senão fecha o
                // diário; senão fecha o livro de skills; senão fecha o painel
                // da caça; senão fecha as janelas de itens; sem nada disso,
                // limpa o alvo.
                if (_dialogWindow.Visible)
                {
                    CloseDialog();
                }
                else if (_tradeWindow.Visible)
                {
                    CancelTrade();
                }
                else if (_shopWindow.Visible || _shopSetupWindow.Visible)
                {
                    CloseShopWindow();
                    _shopSetupWindow.Close();
                }
                else if (_aimingSkill is not null)
                {
                    CancelAim();
                }
                else if (_questJournal.Visible)
                {
                    _questJournal.Close();
                }
                else if (_skillBook.Visible)
                {
                    _skillBook.Close();
                }
                else if (_huntWindow.Visible)
                {
                    _huntWindow.Close();
                }
                else if (!CloseItemWindows())
                {
                    RequestClearTarget();
                }

                break;
            default:
                // Teclas da barra: sem modificador, pela tecla física do mapa.
                if (key.CtrlPressed || key.AltPressed || key.MetaPressed)
                {
                    return;
                }

                var slot = _keymap.SlotForKey(ActionBarHud.KeyName(key.PhysicalKeycode));
                if (slot < 0)
                {
                    return;
                }

                PressSlot(slot);
                break;
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// I ou C: abre a janela com o estado atual ou a fecha. Nada acontece com
    /// a tela de carregamento visível.
    /// </summary>
    private void ToggleWindow(Control window)
    {
        if (_loadingScreen.Visible)
        {
            return;
        }

        if (window.Visible)
        {
            CloseWindow(window);
            return;
        }

        RefreshItemWindows();
        window.Visible = true;
    }

    private void CloseWindow(Control window)
    {
        if (window == _inventoryWindow)
        {
            _inventoryWindow.Close();
        }
        else if (window == _equipmentWindow)
        {
            _equipmentWindow.Close();
        }
    }

    /// <summary>Fecha as janelas de itens abertas; devolve se havia alguma.</summary>
    private bool CloseItemWindows()
    {
        var anyOpen = _inventoryWindow.Visible || _equipmentWindow.Visible;
        _inventoryWindow.Close();
        _equipmentWindow.Close();
        return anyOpen;
    }

    /// <summary>Atualiza as duas janelas com o estado espelhado (abertas ou não).</summary>
    private void RefreshItemWindows()
    {
        var data = ClientGameData.Data;
        _inventoryWindow.Refresh(_items, _selfClassId, _selfLevel, data);
        _equipmentWindow.Refresh(_items, _selfClassId, _selfLevel, _lastStatus, data);
    }

    /// <summary>Clique duplo num espaço: envia o pedido de <see cref="ItemActions"/>, se houver.</summary>
    private void HandleSlotDoubleClick(ItemSlotRef at)
    {
        var message = at.Area switch
        {
            ItemArea.Inventory => ItemActions.InventoryDoubleClick(_items, at.Index, ClientGameData.Data),
            ItemArea.Equipment => ItemActions.EquipmentDoubleClick(_items, (Valdren.Shared.Data.EquipmentSlot)at.Index),
            _ => null,
        };
        SendItemAction(message);
    }

    /// <summary>Soltar um item arrastado: envia o pedido de <see cref="ItemActions"/>, se houver.</summary>
    private void HandleItemDrop(ItemSlotRef from, ItemSlotRef to)
    {
        SendItemAction(ItemActions.Drop(from, to));
    }

    /// <summary>
    /// Envia o pedido de item, só em jogo, conectado e sem a tela de
    /// carregamento. A tela não muda aqui: só com a resposta do servidor.
    /// </summary>
    private void SendItemAction(IClientMessage? message)
    {
        if (message is null || !_inGame || _loadingScreen.Visible || _connection is null)
        {
            return;
        }

        _connection.Send(message);
    }

    /// <summary>Mostra a recusa nas janelas de itens abertas.</summary>
    private void ShowEquipmentRejected(EquipmentRejected rejected)
    {
        var text = ItemTexts.ForReject(rejected.Reason);
        if (_inventoryWindow.Visible)
        {
            _inventoryWindow.ShowNotice(text);
        }

        if (_equipmentWindow.Visible)
        {
            _equipmentWindow.ShowNotice(text);
        }
    }

    /// <summary>
    /// Se o jogador pode escolher ou limpar alvo agora: em jogo, conectado,
    /// vivo e sem a tela de carregamento.
    /// </summary>
    private bool CanTarget() =>
        _inGame && !_selfDead && !_loadingScreen.Visible && _connection is not null;

    /// <summary>
    /// Clique esquerdo em jogo: escolhe a entidade sob o ponto (qualquer uma,
    /// menos o próprio boneco). Clique no NPC ou item de coleta que já é o
    /// alvo pede a interação. O ponto vem do mundo, já com a câmera aplicada.
    /// Clique no chão vazio faz o personagem caminhar sozinho até o tile
    /// (<see cref="WalkToTile"/>); clique em entidade não mexe na caminhada.
    /// </summary>
    private void HandleWorldClick()
    {
        if (!CanTarget())
        {
            return;
        }

        var point = _world.GetGlobalMousePosition();
        var picked = PickAt(point);
        if (OS.IsDebugBuild())
        {
            var tileX = EntityPicking.WorldToTile(point.X, ZoneView.TileSize);
            var tileY = EntityPicking.WorldToTile(point.Y, ZoneView.TileSize);
            GD.Print($"Clique no tile ({tileX}, {tileY}): entidade {picked?.ToString() ?? "nenhuma"}");
        }

        if (picked is not { } id)
        {
            // O clique no chão para o macro de caça antes de caminhar.
            StopHunt();
            WalkToTile(
                EntityPicking.WorldToTile(point.X, ZoneView.TileSize),
                EntityPicking.WorldToTile(point.Y, ZoneView.TileSize));
            return;
        }

        // O primeiro clique só escolhe o alvo; o segundo, no NPC (ou item de
        // coleta) já escolhido, abre a conversa (ou pega o item).
        if (id == _targetId && IsInteractable(id))
        {
            RequestInteract(id);
        }
        else
        {
            RequestSelectTarget(id);
        }
    }

    /// <summary>
    /// Entidade sob o ponto do mundo (qualquer uma, menos o próprio boneco),
    /// pelo <see cref="EntityPicking.PickAt"/>; <c>null</c> no chão vazio.
    /// </summary>
    private int? PickAt(Vector2 point)
    {
        var candidates = new List<PickCandidate>();
        foreach (var avatar in _avatars.Values)
        {
            if (!avatar.IsSelf)
            {
                candidates.Add(new PickCandidate(avatar.EntityId, avatar.GlobalPosition.X, avatar.GlobalPosition.Y));
            }
        }

        return EntityPicking.PickAt(point.X, point.Y, candidates, ClickHalfSize);
    }

    /// <summary>
    /// Botão direito em jogo: sobre outro jogador, abre o menu "Convidar para
    /// o grupo", "Propor troca", "Ver loja" (ativo só com placa de loja) e
    /// "Atacar" (sempre ativo; o servidor ignora o pedido inválido, ver
    /// <c>docs/tecnico/pvp.md</c>); em monstro, NPC, item de coleta, no próprio boneco ou no
    /// chão, nada.
    /// </summary>
    private void OpenPlayerMenu()
    {
        if (_loadingScreen.Visible || _connection is null)
        {
            return;
        }

        if (PickAt(_world.GetGlobalMousePosition()) is not { } id
            || !_avatars.TryGetValue(id, out var avatar)
            || avatar.Kind != EntityKind.Player
            || avatar.IsSelf)
        {
            return;
        }

        _playerMenuTargetId = id;
        _playerMenuTargetName = avatar.DisplayName;

        // "Ver loja" só fica ativo sobre quem tem placa de loja.
        _playerMenu.SetItemDisabled(_playerMenu.GetItemIndex(ShopMenuId), !_shop.HasSign(id));
        _playerMenu.Position = (Vector2I)GetViewport().GetMousePosition();
        _playerMenu.ResetSize();
        _playerMenu.Popup();
    }

    /// <summary>
    /// Item do menu do jogador: manda o convite de grupo ou o pedido de troca
    /// pelo id da entidade e avisa no chat, pede a loja ou, em "Atacar", manda
    /// o <see cref="ForceAttack"/> e marca o alvo local.
    /// </summary>
    private void HandlePlayerMenu(long id)
    {
        switch (id)
        {
            case InviteMenuId:
                if (SendPartyRequest(new PartyInvite(_playerMenuTargetId, null)))
                {
                    AddChatLine(ChatLine.Notice(ChatClientTexts.InviteSent(_playerMenuTargetName)));
                }

                break;
            case TradeMenuId:
                if (SendPartyRequest(new TradeRequest(_playerMenuTargetId, null)))
                {
                    AddChatLine(ChatLine.Notice(TradeTexts.RequestSent(_playerMenuTargetName)));
                }

                break;
            case ShopMenuId:
                SendPartyRequest(new ShopView(_playerMenuTargetId));
                break;
            case AttackMenuId:
                if (_connection is not null)
                {
                    SetLocalTarget(_playerMenuTargetId);
                    _connection.Send(new ForceAttack(_playerMenuTargetId));
                }

                break;
        }
    }

    /// <summary>
    /// Linha enviada no chat: texto local, <c>/g</c>, <c>/convidar</c>,
    /// <c>/sair</c>, <c>/recolher</c> e <c>/trocar</c> viram pedidos; <c>/loja</c> abre a
    /// montagem da loja (ou a janela da própria loja aberta); comando desconhecido, sem argumento ou
    /// texto longo demais só viram aviso no chat, sem enviar nada.
    /// </summary>
    private void HandleChatLine(string line)
    {
        var command = ChatCommandParser.Parse(line);
        switch (command.Kind)
        {
            case ChatCommandKind.Say:
                SendPartyRequest(new SendChatMessage(ChatChannel.Local, command.Argument));
                break;
            case ChatCommandKind.Party:
                SendPartyRequest(new SendChatMessage(ChatChannel.Party, command.Argument));
                break;
            case ChatCommandKind.Invite:
                if (SendPartyRequest(new PartyInvite(0, command.Argument)))
                {
                    AddChatLine(ChatLine.Notice(ChatClientTexts.InviteSent(command.Argument)));
                }

                break;
            case ChatCommandKind.Leave:
                SendPartyRequest(new PartyLeave());
                break;
            case ChatCommandKind.MissingArgument:
                AddChatLine(ChatLine.Notice(ChatClientTexts.MissingArgument(command.Argument)));
                break;
            case ChatCommandKind.Unknown:
                AddChatLine(ChatLine.Notice(ChatClientTexts.UnknownCommand(command.Argument)));
                break;
            case ChatCommandKind.TooLong:
                AddChatLine(ChatLine.Notice(ChatClientTexts.MessageTooLong));
                break;
            case ChatCommandKind.ToggleAutoLoot:
                // A linha de aviso vem com o AutoLootState do servidor.
                SendPartyRequest(new SetAutoLoot(!_autoLoot));
                break;
            case ChatCommandKind.ToggleHunt:
                ToggleHunt();
                break;
            case ChatCommandKind.Trade:
                if (SendPartyRequest(new TradeRequest(0, command.Argument)))
                {
                    AddChatLine(ChatLine.Notice(TradeTexts.RequestSent(command.Argument)));
                }

                break;
            case ChatCommandKind.Shop:
                OpenShopCommand();
                break;
        }
    }

    /// <summary>
    /// <c>/loja</c>: com a própria loja aberta (placa na própria entidade), pede
    /// o conteúdo dela e a janela do dono abre com a resposta; senão abre a montagem.
    /// </summary>
    private void OpenShopCommand()
    {
        if (!_inGame || _connection is null)
        {
            return;
        }

        if (_selfId is { } selfId && _shop.HasSign(selfId))
        {
            SendPartyRequest(new ShopView(selfId));
            return;
        }

        _shopSetupWindow.Refresh(_shop, ClientGameData.Data);
        _shopSetupWindow.Open();
    }

    /// <summary>Item do inventário solto na montagem: entra com a quantidade inteira do espaço.</summary>
    private void AddDroppedShopItem(ItemSlotRef from)
    {
        if (from.Area != ItemArea.Inventory || from.Index < 0 || from.Index >= _items.SlotCount)
        {
            return;
        }

        var content = _items.SlotAt(from.Index);
        if (!content.IsEmpty && _shop.AddItem(content.ItemId, content.Quantity, _items.CountOf(content.ItemId)))
        {
            _shopSetupWindow.Refresh(_shop, ClientGameData.Data);
        }
    }

    /// <summary>Botão de tirar uma entrada da montagem.</summary>
    private void RemoveShopEntry(int index)
    {
        if (_shop.RemoveAt(index))
        {
            _shopSetupWindow.Refresh(_shop, ClientGameData.Data);
        }
    }

    /// <summary>Botão "Abrir loja": manda o pedido; a janela fecha quando o conteúdo da própria loja chega.</summary>
    private void RequestOpenShop()
    {
        if (_shop.BuildOpen() is { } open)
        {
            SendPartyRequest(open);
        }
    }

    /// <summary>Botão de negócio na janela da loja vista.</summary>
    private void RequestShopDeal(int index, int quantity)
    {
        if (_shop.BuildDeal(index, quantity) is { } deal)
        {
            SendPartyRequest(deal);
        }
    }

    /// <summary>Fecha a janela da loja vista (a loja continua aberta).</summary>
    private void CloseShopWindow()
    {
        _shop.CloseViewed();
        _shopWindow.Close();
    }

    /// <summary>
    /// Conteúdo de uma loja: guarda e mostra a janela. Da própria loja, a
    /// montagem fecha e a montagem é esquecida (a loja está aberta).
    /// </summary>
    private void HandleShopContents(ShopContents contents)
    {
        _shop.ApplyContents(contents);
        var isOwner = _selfId is { } selfId && contents.OwnerEntityId == selfId;
        if (isOwner && _shopSetupWindow.Visible)
        {
            _shopSetupWindow.Close();
            _shop.ClearSetup();
        }

        _shopWindow.Refresh(contents, isOwner, ClientGameData.Data);
        _shopWindow.Open();
    }

    /// <summary>
    /// Placa de loja de uma entidade: o rótulo sobre a cabeça muda; placa
    /// vazia da loja vista fecha a janela, com a linha no chat (a própria
    /// loja já avisa pelo <see cref="ShopClosed"/>). O boneco do dono senta
    /// com a placa e levanta quando ela sai.
    /// </summary>
    private void HandleShopSign(ShopSign sign)
    {
        var viewedClosed = _shop.ApplySign(sign);
        if (_avatars.TryGetValue(sign.EntityId, out var avatar))
        {
            SetShopSignLabel(avatar, sign.Kind, sign.Title ?? string.Empty);
        }

        // O dono senta com a placa e levanta quando ela sai (#272).
        if (avatar is not null)
        {
            avatar.SetSeated(!string.IsNullOrEmpty(sign.Title));
        }

        if (viewedClosed)
        {
            _shopWindow.Close();
            if (sign.EntityId != _selfId)
            {
                AddChatLine(ChatLine.Notice(ShopTexts.ViewedShopClosed));
            }
        }
    }

    /// <summary>A própria loja fechou: a linha no chat e a janela do dono some.</summary>
    private void HandleShopClosed(ShopClosed closed)
    {
        AddChatLine(ChatLine.Notice(ShopTexts.Closed(closed.Reason)));
        if (_selfId is { } selfId && _shopWindow.OwnerEntityId == selfId)
        {
            CloseShopWindow();
        }
    }

    /// <summary>Negócio feito: a linha no chat, com o tipo da loja guardado.</summary>
    private void HandleShopDealCompleted(ShopDealCompleted deal)
    {
        var kind = _shop.Viewed is { } viewed && viewed.OwnerEntityId == deal.OwnerEntityId
            ? viewed.Kind
            : _shop.SignOf(deal.OwnerEntityId)?.Kind ?? PlayerShopKind.Sell;
        ItemData? item = null;
        ClientGameData.Data?.TryGetItem(deal.ItemId, out item);
        AddChatLine(ChatLine.Notice(ShopTexts.DealCompleted(kind, deal, item?.Name ?? deal.ItemId)));
    }

    /// <summary>
    /// Karma do próprio personagem (ver <c>docs/tecnico/pvp.md</c>): vira linha
    /// no chat quando muda. O primeiro da sessão (na entrada) só aparece com
    /// karma maior que 0.
    /// </summary>
    private void HandleKarmaChanged(int karma)
    {
        var previous = _selfKarma;
        _selfKarma = karma;
        if (previous is null ? karma > 0 : previous != karma)
        {
            AddChatLine(ChatLine.Notice(PvpTexts.KarmaNow(karma)));
        }
    }

    /// <summary>Esquece as lojas e esconde as janelas, sem mandar nada.</summary>
    private void CloseShopViews()
    {
        _shop.Clear();
        _shopWindow.Close();
        _shopSetupWindow.Close();
    }

    /// <summary>Nome do rótulo da placa de loja, filho do boneco.</summary>
    private const string ShopSignLabelName = "ShopSignLabel";

    /// <summary>Cor do título da loja de venda sobre a cabeça. PROVISÓRIO.</summary>
    private static readonly Color ShopSellSignColor = Color.FromHtml("#f0c040");

    /// <summary>Cor do título da loja de compra sobre a cabeça. PROVISÓRIO.</summary>
    private static readonly Color ShopBuySignColor = Color.FromHtml("#60c0f0");

    /// <summary>Altura do título da loja acima do alto do desenho, em pixels (acima do nome). PROVISÓRIO.</summary>
    private const float ShopSignAboveTop = 52f;

    /// <summary>
    /// Placa sobre a cabeça: um rótulo com o título acima do nome, uma cor
    /// por tipo; título vazio tira o rótulo.
    /// </summary>
    private static void SetShopSignLabel(EntityAvatar avatar, PlayerShopKind kind, string title)
    {
        var label = avatar.GetNodeOrNull<Label>(ShopSignLabelName);
        if (title.Length == 0)
        {
            if (label is not null)
            {
                label.Visible = false;
            }

            return;
        }

        if (label is null)
        {
            label = new Label
            {
                Name = ShopSignLabelName,
                HorizontalAlignment = HorizontalAlignment.Center,
                Size = new Vector2(ZoneView.TileSize * 8, 0),
                MouseFilter = Control.MouseFilterEnum.Ignore,
                ZIndex = EntityAvatar.NameZIndex,
            };
            label.Position = new Vector2(-label.Size.X / 2f, -avatar.TopHeight - ShopSignAboveTop);
            avatar.AddChild(label);
        }

        label.Text = title;
        label.Visible = true;
        label.AddThemeColorOverride("font_color", kind == PlayerShopKind.Buy ? ShopBuySignColor : ShopSellSignColor);
    }

    /// <summary>Pedido de troca recebido: mostra o painel e a linha de sistema no chat.</summary>
    private void ShowTradeRequest(TradeRequestReceived request)
    {
        var name = request.RequesterName ?? string.Empty;
        _tradeRequestDialog.ShowRequest(name, request.ExpiresInSeconds);
        AddChatLine(ChatLine.System(TradeTexts.RequestReceived(name)));
    }

    /// <summary>A troca abriu: o painel do pedido some, o espelho começa e a janela abre.</summary>
    private void OpenTrade(TradeOpened opened)
    {
        _tradeRequestDialog.Close();
        _trade.Open(opened);
        _tradeWindow.Refresh(_trade, ClientGameData.Data);
        _tradeWindow.Open();
    }

    /// <summary>Estado da troca vindo do servidor: a janela só muda aqui.</summary>
    private void ApplyTradeState(TradeState state)
    {
        _trade.Apply(state);
        if (_trade.IsOpen)
        {
            _tradeWindow.Refresh(_trade, ClientGameData.Data);
        }
    }

    /// <summary>A troca (ou o pedido) terminou: a linha no chat, a janela e o painel somem.</summary>
    private void HandleTradeClosed(TradeClosed closed)
    {
        AddChatLine(ChatLine.Notice(TradeTexts.Closed(closed.PartnerName ?? string.Empty, closed.Reason)));
        CloseTradeViews();
    }

    /// <summary>Recusa de pedido de troca: só a linha no chat; o painel do pedido some na falta dele.</summary>
    private void HandleTradeRejected(TradeRejected rejected)
    {
        AddChatLine(ChatLine.Notice(TradeTexts.Rejected(rejected.Reason)));
        if (rejected.Reason == TradeRejectReason.NoRequest)
        {
            _tradeRequestDialog.Close();
        }
    }

    /// <summary>
    /// Item do inventário solto na própria oferta: oferece a quantidade inteira
    /// do espaço (somada ao que já está oferecido, até o total do inventário).
    /// </summary>
    private void OfferDroppedItem(ItemSlotRef from)
    {
        if (from.Area != ItemArea.Inventory || from.Index < 0 || from.Index >= _items.SlotCount)
        {
            return;
        }

        var content = _items.SlotAt(from.Index);
        if (content.IsEmpty
            || _trade.WithItemAdded(content.ItemId, content.Quantity, _items.CountOf(content.ItemId)) is not { } offer)
        {
            return;
        }

        SendPartyRequest(offer);
    }

    /// <summary>Clique numa entrada da própria oferta: pede a oferta sem ela.</summary>
    private void RemoveOfferedItem(string itemId)
    {
        if (_trade.WithItemRemoved(itemId) is { } offer)
        {
            SendPartyRequest(offer);
        }
    }

    /// <summary>Botão "Confirmar": confirma a revisão atual.</summary>
    private void ConfirmTrade()
    {
        if (_trade.Confirm() is { } confirm)
        {
            SendPartyRequest(confirm);
        }
    }

    /// <summary>Botão "Cancelar" ou Esc: manda o cancelamento e fecha a janela já.</summary>
    private void CancelTrade()
    {
        if (_trade.IsOpen)
        {
            SendPartyRequest(new TradeCancel());
        }

        _trade.Clear();
        _tradeWindow.Close();
    }

    /// <summary>Esquece a troca e esconde a janela e o painel do pedido, sem mandar nada.</summary>
    private void CloseTradeViews()
    {
        _trade.Clear();
        _tradeWindow.Close();
        _tradeRequestDialog.Close();
    }

    /// <summary>Envia um pedido de chat ou de grupo, só em jogo e conectado; devolve se enviou.</summary>
    private bool SendPartyRequest(IClientMessage message)
    {
        if (!_inGame || _connection is null)
        {
            return false;
        }

        _connection.Send(message);
        return true;
    }

    /// <summary>Acrescenta a linha ao histórico e refaz a janela de chat.</summary>
    private void AddChatLine(ChatLine line)
    {
        _chatLog.Add(line);
        _chatWindow.Refresh(_chatLog);
    }

    /// <summary>
    /// Clique num membro no quadro: outro membro com boneco na zona atual vira
    /// o alvo; sem boneco, só o aviso de que está longe; o próprio é ignorado.
    /// </summary>
    private void HandlePartyMemberClick(int entityId)
    {
        if (entityId == _selfId || !CanTarget())
        {
            return;
        }

        if (_avatars.ContainsKey(entityId))
        {
            RequestSelectTarget(entityId);
        }
        else
        {
            AddChatLine(ChatLine.Notice(ChatClientTexts.MemberTooFar));
        }
    }

    /// <summary>Aceitar ou Recusar no painel do convite: manda a resposta e esquece o convite.</summary>
    private void AnswerInvite(bool accept)
    {
        _party.ClearInvite();
        SendPartyRequest(new PartyInviteResponse(accept));
    }

    /// <summary>Convite recebido: guarda, mostra o painel e a linha de sistema no chat.</summary>
    private void ShowPartyInvite(PartyInviteReceived invite)
    {
        _party.Apply(invite);
        var name = invite.InviterName ?? string.Empty;
        _inviteDialog.ShowInvite(name, invite.ExpiresInSeconds);
        AddChatLine(ChatLine.System(ChatClientTexts.InviteReceived(name)));
    }

    /// <summary>
    /// Convite terminado sem virar grupo: a linha no chat; se era o convite
    /// pendente do próprio jogador (mesmo nome de quem convidou), o painel some.
    /// </summary>
    private void HandleInviteAnswered(PartyInviteAnswered answered)
    {
        var name = answered.Name ?? string.Empty;
        AddChatLine(ChatLine.Notice(ChatClientTexts.InviteAnswered(name, answered.Outcome)));
        if (_party.PendingInvite is { } pending
            && string.Equals(pending.InviterName, name, StringComparison.OrdinalIgnoreCase))
        {
            CloseInvite();
        }
    }

    /// <summary>
    /// Recusa de pedido de grupo: a linha no chat; recusas que só vêm da
    /// resposta ao convite (sem convite, quem convidou indisponível) fecham o painel.
    /// </summary>
    private void HandlePartyRejected(PartyRejected rejected)
    {
        AddChatLine(ChatLine.Notice(ChatClientTexts.PartyRejected(rejected.Reason)));
        if (rejected.Reason is PartyRejectReason.NoInvite or PartyRejectReason.InviterUnavailable)
        {
            CloseInvite();
        }
    }

    /// <summary>Estado do grupo: aplica; com o próprio dentro, o convite some; refaz o quadro e o minimapa.</summary>
    private void ApplyPartyState(PartyState state)
    {
        _party.Apply(state);
        if (_selfId is { } selfId && _party.IsMember(selfId))
        {
            CloseInvite();
        }

        RefreshPartyViews();
    }

    /// <summary>O próprio jogador deixou o grupo: limpa, avisa no chat e esconde o quadro.</summary>
    private void ApplyPartyLeft(PartyLeft left)
    {
        _party.Apply(left);
        AddChatLine(ChatLine.Notice(ChatClientTexts.PartyLeft(left.Reason)));
        RefreshPartyViews();
    }

    /// <summary>Esquece o convite pendente e esconde o painel.</summary>
    private void CloseInvite()
    {
        _party.ClearInvite();
        _inviteDialog.Close();
    }

    /// <summary>Refaz o quadro do grupo e os membros no minimapa.</summary>
    private void RefreshPartyViews()
    {
        _partyFrame.Refresh(_party, _selfId, _zoneView.ZoneId);
        RefreshMinimapParty();
    }

    /// <summary>
    /// Passa ao minimapa os outros membros na zona atual: na posição do
    /// boneco, quando ele está na área de interesse, senão no tile do último
    /// <see cref="PartyState"/>.
    /// </summary>
    private void RefreshMinimapParty()
    {
        _partyMinimapPoints.Clear();
        foreach (var point in PartyMapPoints.MembersToShow(_party, _zoneView.ZoneId, _selfId))
        {
            var tile = _avatars.TryGetValue(point.EntityId, out var avatar)
                ? avatar.Position / ZoneView.TileSize
                : new Vector2(point.X + 0.5f, point.Y + 0.5f);
            _partyMinimapPoints.Add((point.EntityId, tile));
        }

        _minimap.SetPartyMembers(_partyMinimapPoints);
    }

    /// <summary>Se a entidade é NPC ou item de coleta (o que o <see cref="InteractWithEntity"/> aceita).</summary>
    private bool IsInteractable(int entityId) =>
        _avatars.TryGetValue(entityId, out var avatar)
        && avatar.Kind is EntityKind.Npc or EntityKind.Gatherable;

    /// <summary>
    /// Tecla F (<see cref="InteractKey.Resolve"/>): com o diálogo visível,
    /// escolhe a primeira opção, pelo mesmo caminho do clique; sem diálogo,
    /// pede a interação com o alvo (NPC ou item de coleta ao alcance) ou, sem
    /// ele, com o NPC mais próximo ao alcance. Sem nada disso, não faz nada.
    /// </summary>
    private void PressInteractKey()
    {
        var now = Time.GetTicksMsec();
        var hasSelf = _selfId is { } selfId && _avatars.TryGetValue(selfId, out _);
        var context = new InteractKeyContext(
            InGame: _inGame && _connection is not null && hasSelf,
            Typing: _chatWindow.IsTyping || GetViewport().GuiGetFocusOwner() is LineEdit,
            Loading: _loadingScreen.Visible,
            Alive: !_selfDead,
            DialogVisible: _dialogWindow.Visible,
            VisibleChoices: _dialogWindow.ChoiceCount,
            AwaitingReply: _replyGate.IsWaiting(now),
            TargetInRange: TargetInTalkRange(),
            NearestNpc: NearestNpcInRange());

        var result = InteractKey.Resolve(context);
        switch (result.Action)
        {
            case InteractKeyAction.ChooseFirst:
                _dialogWindow.TryChooseFirst();
                break;
            case InteractKeyAction.Interact:
                RequestInteract(result.EntityId);
                break;
        }
    }

    /// <summary>
    /// Pede a interação com a entidade (<see cref="InteractWithEntity"/>):
    /// o único caminho da tecla F, do segundo clique no NPC ou item de coleta
    /// e da chegada da caminhada automática a um NPC.
    /// </summary>
    private void RequestInteract(int entityId)
    {
        _connection?.Send(new InteractWithEntity(entityId));
    }

    /// <summary>
    /// Duplo clique numa missão (painel da missão atual ou diário): caminha até o
    /// objetivo atual dela (<see cref="QuestDestinations"/>). Sem ponto no
    /// mapa ou sem caminho, só o aviso.
    /// </summary>
    private void StartQuestWalk(string questId)
    {
        if (!CanTarget() || ClientGameData.Data is not { } data || !_quests.TryGetProgress(questId, out var progress))
        {
            return;
        }

        // O duplo clique de missão para o macro de caça antes de caminhar.
        StopHunt();

        if (QuestDestinations.For(questId, progress, data, ZoneCatalog.Zones) is not { } destination)
        {
            StopAutoWalk();
            ShowNotice(AutoWalkTexts.NoDestination);
            return;
        }

        BeginAutoWalk(destination, announce: true);
    }

    /// <summary>
    /// Clique sem arrasto no minimapa (#234): como o clique no chão, para o
    /// macro de caça e caminha até o tile.
    /// </summary>
    private void HandleMinimapClick(Vector2I tile)
    {
        if (!CanTarget())
        {
            return;
        }

        // O clique no minimapa também para o macro de caça antes de caminhar.
        StopHunt();
        WalkToTile(tile.X, tile.Y);
    }

    /// <summary>
    /// Clique no chão vazio ou no minimapa: caminha até o tile, sem aviso de
    /// início (troca a caminhada em curso). Tile bloqueado ou sem caminho: o aviso.
    /// </summary>
    private void WalkToTile(int tileX, int tileY)
    {
        if (_zoneView.Map is not { } map || _zoneView.ZoneId is not { } zoneId)
        {
            return;
        }

        if (map.Grid.IsBlocked(tileX, tileY))
        {
            StopAutoWalk();
            ShowNotice(AutoWalkTexts.NoPath);
            return;
        }

        BeginAutoWalk(WalkDestination.ToTile(zoneId, tileX, tileY), announce: false);
    }

    /// <summary>
    /// Começa (ou troca) a caminhada automática a partir do tile do próprio
    /// boneco, só em jogo, vivo, conectado e sem a tela de carregamento.
    /// </summary>
    private void BeginAutoWalk(WalkDestination destination, bool announce)
    {
        if (!CanTarget() || _zoneView.Map is not { } map || _zoneView.ZoneId is not { } zoneId
            || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
        {
            return;
        }

        // A caminhada anterior para; a intenção de devolver às teclas só sai
        // se a nova não começar (começando, a primeira direção dela é mandada).
        _walkAwaitingZone = false;
        _autoWalker ??= new AutoWalker(ZoneCatalog.Exits);
        var handBack = _autoWalker.Stop(_movement.LastSent);
        var start = _autoWalker.Start(
            destination, zoneId, map.Grid, map.Exits, self.TileX, self.TileY, (long)Time.GetTicksMsec());
        switch (start.Result)
        {
            case AutoWalkStartResult.Started:
                SendWalkDirection(start.Send);
                if (announce)
                {
                    ShowNotice(AutoWalkTexts.Walking(destination.DisplayName));
                }

                break;
            case AutoWalkStartResult.AlreadyThere:
                SendWalkDirection(handBack);
                HandleWalkArrival();
                break;
            default:
                SendWalkDirection(handBack);
                ShowNotice(AutoWalkTexts.NoPath);
                break;
        }

        RefreshWalkMarkers();
    }

    /// <summary>
    /// Para a caminhada automática, se ativa (dano, morte, diálogo, destino
    /// inválido), e devolve o controle às teclas: manda a direção delas
    /// (<see cref="Direction.None"/> sem tecla segurada) se difere da última
    /// que a caminhada mandou (<see cref="AutoWalker.Stop"/>).
    /// </summary>
    private void StopAutoWalk()
    {
        _walkAwaitingZone = false;
        if (_autoWalker is not null)
        {
            SendWalkDirection(_autoWalker.Stop(_movement.LastSent));
        }

        RefreshWalkMarkers();
    }

    /// <summary>Manda a direção da caminhada, se houver, só em jogo, conectado e sem a tela de carregamento.</summary>
    private void SendWalkDirection(Direction? direction)
    {
        if (direction is { } send && _inGame && !_loadingScreen.Visible && _connection is not null)
        {
            _connection.Send(new MoveIntent(send));
        }
    }

    /// <summary>Passo (ou reaparição) do próprio boneco: o próximo passo da caminhada.</summary>
    private void OnSelfTile(int x, int y, int stepDurationMs)
    {
        if (_autoWalker is not { IsActive: true } walker || _walkAwaitingZone || _loadingScreen.Visible)
        {
            return;
        }

        ApplyWalkUpdate(walker.OnSelfTile(x, y, (long)Time.GetTicksMsec(), stepDurationMs, _movement.LastSent));
    }

    /// <summary>
    /// A cada quadro: depois da troca de zona feita pela caminhada, recomeça
    /// na zona nova quando o próprio boneco já está nela e o carregamento
    /// sumiu; senão, o relógio do travamento.
    /// </summary>
    private void UpdateAutoWalk()
    {
        if (_autoWalker is not { IsActive: true } walker || !_inGame || _loadingScreen.Visible || _connection is null)
        {
            return;
        }

        var now = (long)Time.GetTicksMsec();
        if (_walkAwaitingZone)
        {
            if (_zoneView.Map is not { } map || _zoneView.ZoneId is not { } zoneId
                || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
            {
                return;
            }

            _walkAwaitingZone = false;
            ApplyWalkUpdate(walker.OnZoneEntered(zoneId, map.Grid, map.Exits, self.TileX, self.TileY, now, _movement.LastSent));
            return;
        }

        ApplyWalkUpdate(walker.Tick(now, _movement.LastSent));
    }

    /// <summary>Manda a direção devolvida pela caminhada e trata a chegada, o travamento e a falta de caminho.</summary>
    private void ApplyWalkUpdate(AutoWalkUpdate update)
    {
        SendWalkDirection(update.Send);
        switch (update.Event)
        {
            case AutoWalkEvent.Arrived:
                HandleWalkArrival();
                break;
            case AutoWalkEvent.Stuck:
                ShowNotice(AutoWalkTexts.Interrupted);
                break;
            case AutoWalkEvent.NoPath:
                ShowNotice(AutoWalkTexts.NoPath);
                break;
        }

        if (update.Send is not null || update.Event != AutoWalkEvent.None)
        {
            RefreshWalkMarkers();
        }
    }

    /// <summary>
    /// Chegada da caminhada: num destino de NPC, escolhe o boneco do NPC
    /// (<see cref="AutoWalkArrival.PickNpc"/>) como alvo e abre a conversa
    /// pelo mesmo pedido da tecla F (<see cref="RequestInteract"/>), se o
    /// diálogo não está aberto; sem o NPC à vista ou ao alcance, só o aviso.
    /// Na área de monstros, de coleta ou no tile clicado, só para.
    /// </summary>
    private void HandleWalkArrival()
    {
        if (_autoWalker?.ArrivalNpcTile is not { } npcTile || _dialogWindow.Visible)
        {
            return;
        }

        if (_selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            var candidates = new List<TargetCandidate>();
            foreach (var avatar in _avatars.Values)
            {
                if (avatar.Kind == EntityKind.Npc)
                {
                    candidates.Add(new TargetCandidate(avatar.EntityId, avatar.TileX, avatar.TileY));
                }
            }

            if (AutoWalkArrival.PickNpc(npcTile.X, npcTile.Y, self.TileX, self.TileY, candidates) is { } npcId)
            {
                RequestSelectTarget(npcId);
                RequestInteract(npcId);
                return;
            }
        }

        ShowNotice(AutoWalkTexts.Arrived);
    }

    /// <summary>
    /// Destino da caminhada no mundo (as áreas finais, quando estão na zona
    /// atual) e no minimapa (as áreas da etapa atual); escondidos sem
    /// caminhada ativa ou com ela esperando a troca de zona.
    /// </summary>
    private void RefreshWalkMarkers()
    {
        if (_autoWalker is { IsActive: true } walker && !_walkAwaitingZone
            && string.Equals(walker.ZoneId, _zoneView.ZoneId, StringComparison.Ordinal))
        {
            _walkMarker.SetAreas(walker.FinalAreasHere);
            _minimap.SetWalkDestination(walker.StageAreas);
            return;
        }

        _walkMarker.HideMarker();
        _minimap.SetWalkDestination(null);
    }

    /// <summary>Tecla `: abre ou fecha o painel do macro de caça (nada com a tela de carregamento visível).</summary>
    private void ToggleHuntWindow()
    {
        if (_loadingScreen.Visible)
        {
            return;
        }

        RefreshHuntWindow();
        _huntWindow.Toggle();
    }

    /// <summary>Mostra no painel os ajustes da máquina e o estado do macro.</summary>
    private void RefreshHuntWindow()
    {
        _huntWindow.Refresh(_huntSettings, _hunt.IsActive, _hunt.Settings.RadiusTiles);
    }

    /// <summary>Ajuste mudado no painel: grava e passa ao macro (o raio vale ao ligar de novo).</summary>
    private void ChangeHuntSettings(HuntSettings settings)
    {
        _huntSettings = settings.Clamp();
        HuntPreferences.Save(_huntSettings);
        _hunt.ChangeSettings(_huntSettings);
        RefreshHuntWindow();
    }

    /// <summary><c>/cacar</c> ou o botão do painel: liga o macro de caça, ou o desliga se já está ligado.</summary>
    private void ToggleHunt()
    {
        if (_hunt.IsActive)
        {
            StopHunt();
        }
        else
        {
            StartHunt();
        }
    }

    /// <summary>
    /// Liga o macro no tile atual, só em jogo, conectado e sem a tela de
    /// carregamento. Recusado (morto, zona segura), só o aviso; ligado, a
    /// caminhada automática para e o contorno da área aparece.
    /// </summary>
    private void StartHunt()
    {
        if (!_inGame || _connection is null || _loadingScreen.Visible)
        {
            return;
        }

        if (BuildHuntInput() is not { } input)
        {
            ShowNotice(HuntTexts.NotReady);
            return;
        }

        var refusal = HuntTexts.ForStart(_hunt.Start(_huntSettings, input));
        if (refusal is not null)
        {
            ShowNotice(refusal);
            RefreshHuntWindow();
            return;
        }

        StopAutoWalk();
        ShowNotice(HuntTexts.Started(_hunt.Settings.RadiusTiles));
        _huntMarker.SetAreas([_hunt.Area]);
        RefreshHuntWindow();
    }

    /// <summary>
    /// Para o macro pela mão do jogador (clique no chão, duplo clique de
    /// missão, <c>/cacar</c>, painel) e devolve o controle às teclas.
    /// </summary>
    private void StopHunt()
    {
        if (_hunt.IsActive)
        {
            ApplyHuntUpdate(_hunt.Stop(_movement.LastSent));
        }
    }

    /// <summary>A cada quadro, com o macro ligado: o retrato do momento vai ao <see cref="HuntMacro.Tick"/>.</summary>
    private void UpdateHunt()
    {
        if (!_hunt.IsActive || BuildHuntInput() is not { } input)
        {
            return;
        }

        ApplyHuntUpdate(_hunt.Tick(input, _movement.LastSent));
    }

    /// <summary>
    /// Retrato do momento para o macro: o próprio boneco, a zona, o último
    /// <see cref="PlayerStatus"/>, o alvo, os monstros vivos, a barra, os
    /// buffs e o inventário. <c>null</c> fora do jogo, sem o próprio boneco
    /// ou antes do primeiro <see cref="PlayerStatus"/>.
    /// </summary>
    private HuntInput? BuildHuntInput()
    {
        if (!_inGame || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self)
            || _lastStatus is not { } status)
        {
            return null;
        }

        var monsters = new List<HuntMonster>();
        foreach (var avatar in _avatars.Values)
        {
            if (avatar.Kind == EntityKind.Monster && avatar.HpPermille > 0 && !avatar.IsDead)
            {
                monsters.Add(new HuntMonster(avatar.EntityId, avatar.TileX, avatar.TileY));
            }
        }

        var map = _zoneView.Map;
        return new HuntInput(
            selfId,
            self.TileX,
            self.TileY,
            !_selfDead,
            _zoneView.ZoneId,
            map?.IsSafe ?? false,
            map?.Grid,
            map?.Exits ?? [],
            status.CurrentHp,
            status.MaxHp,
            status.CurrentMp,
            status.MaxMp,
            status.AttackRangeTiles,
            _targetId,
            monsters,
            _skills,
            _effects,
            _items.CountOf,
            _dialogWindow.Visible || _loadingScreen.Visible,
            (long)Time.GetTicksMsec());
    }

    /// <summary>Manda os pedidos do macro e, se ele parou, mostra o motivo e esconde o contorno.</summary>
    private void ApplyHuntUpdate(HuntUpdate update)
    {
        foreach (var command in update.Commands)
        {
            SendHuntCommand(command);
        }

        if (update.Stopped is { } reason)
        {
            ShowNotice(HuntTexts.ForStop(reason));
            _huntMarker.HideMarker();
            RefreshHuntWindow();
        }
    }

    /// <summary>
    /// Um pedido do macro, pelos mesmos caminhos das teclas e cliques; só em
    /// jogo, conectado e sem a tela de carregamento. Com o diálogo aberto o
    /// envio segue valendo: é por aqui que sai o <c>MoveIntent(None)</c> que
    /// o macro manda ao entrar na pausa (a troca de zona, que mostra o
    /// carregamento, já para o macro antes).
    /// </summary>
    private void SendHuntCommand(HuntCommand command)
    {
        if (!_inGame || _loadingScreen.Visible || _connection is null)
        {
            return;
        }

        switch (command.Kind)
        {
            case HuntCommandKind.Move:
                _connection.Send(new MoveIntent(command.Direction));
                break;
            case HuntCommandKind.SelectTarget:
                RequestSelectTarget(command.EntityId);
                break;
            case HuntCommandKind.ClearTarget:
                RequestClearTarget();
                break;
            case HuntCommandKind.UseSkill when command.SkillId is { } skillId:
                _connection.Send(new UseSkill(skillId, command.EntityId));
                break;
            case HuntCommandKind.UseSkillAtPoint when command.SkillId is { } areaSkillId:
                _connection.Send(new UseSkillAtPoint(areaSkillId, command.X, command.Y));
                break;
            case HuntCommandKind.UseItem when command.ItemId is { } itemId:
                _connection.Send(new UseItem(itemId));
                break;
        }
    }

    /// <summary>
    /// O alvo atual, se é NPC ou item de coleta a até
    /// <see cref="NpcInteraction.RangeTiles"/> do próprio boneco; senão <c>null</c>.
    /// </summary>
    private int? TargetInTalkRange()
    {
        if (_targetId is not { } targetId || !IsInteractable(targetId)
            || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self)
            || !_avatars.TryGetValue(targetId, out var target))
        {
            return null;
        }

        return NpcInteraction.InRange(self.TileX, self.TileY, target.TileX, target.TileY, NpcInteraction.RangeTiles)
            ? targetId
            : null;
    }

    /// <summary>
    /// O NPC mais próximo do próprio boneco a até
    /// <see cref="NpcInteraction.RangeTiles"/> (<see cref="NpcInteraction.Nearest"/>); <c>null</c> sem NPC.
    /// </summary>
    private int? NearestNpcInRange()
    {
        if (_selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
        {
            return null;
        }

        var candidates = new List<TargetCandidate>();
        foreach (var avatar in _avatars.Values)
        {
            if (avatar.Kind == EntityKind.Npc)
            {
                candidates.Add(new TargetCandidate(avatar.EntityId, avatar.TileX, avatar.TileY));
            }
        }

        return NpcInteraction.Nearest(self.TileX, self.TileY, candidates, NpcInteraction.RangeTiles);
    }

    /// <summary>
    /// Mostra a dica "F — Falar" só em jogo, vivo, sem carregamento, sem
    /// digitar no chat, com o diálogo escondido e um NPC ao alcance.
    /// </summary>
    private void UpdateTalkHint()
    {
        var show = _inGame && !_selfDead && !_loadingScreen.Visible && !_chatWindow.IsTyping
            && !_dialogWindow.Visible && NearestNpcInRange() is not null;
        if (_talkHintLabel.Visible != show)
        {
            _talkHintLabel.Visible = show;
        }
    }

    /// <summary>
    /// Esconde o diálogo no cliente e libera o portão de resposta (Esc, fim do
    /// diálogo, morte, troca de zona e volta ao login).
    /// </summary>
    private void CloseDialog()
    {
        _dialogWindow.Close();
        _replyGate.Release();
    }

    /// <summary>Tecla L: abre o diário com o estado atual ou o fecha. Nada com a tela de carregamento visível.</summary>
    private void ToggleJournal()
    {
        if (_loadingScreen.Visible)
        {
            return;
        }

        if (_questJournal.Visible)
        {
            _questJournal.Close();
            return;
        }

        _questJournal.Refresh(_quests, ClientGameData.Data);
        _questJournal.Visible = true;
    }

    /// <summary>Abandono confirmado no diário: manda o pedido; a lista só muda com o <see cref="QuestAbandoned"/>.</summary>
    private void RequestAbandonQuest(string questId)
    {
        if (_inGame && !_loadingScreen.Visible)
        {
            _connection?.Send(new AbandonQuest(questId));
        }
    }

    /// <summary>Refaz o painel da missão atual, o diário e a camada de missões do minimapa com o estado atual.</summary>
    private void RefreshQuestViews()
    {
        var data = ClientGameData.Data;
        _questTracker.Refresh(_quests, data);
        UpdateQuestTrackerPlacement();
        _questJournal.Refresh(_quests, data);
        RefreshMinimapQuests();
    }

    /// <summary>
    /// Painel da missão atual visível só em jogo e com missão ativa, mesmo com
    /// o minimapa desligado; a posição é fixa, embaixo do círculo (#234).
    /// </summary>
    private void UpdateQuestTrackerPlacement()
    {
        _questTracker.Visible = _inGame && _questTracker.HasQuests;
    }

    /// <summary>
    /// Passa ao minimapa os marcadores recebidos (na posição do boneco do NPC),
    /// os pontos <c>local</c> dos objetivos <c>ir_ate</c> ativos da zona atual
    /// e as áreas do objetivo da missão atual na zona atual.
    /// </summary>
    private void RefreshMinimapQuests()
    {
        _minimap.SetQuestObjective(CurrentQuestAreasHere());

        var markers = new List<(Vector2I Tile, QuestMarker Marker)>();
        foreach (var (entityId, marker) in _quests.Markers)
        {
            if (_avatars.TryGetValue(entityId, out var npc))
            {
                markers.Add((new Vector2I(npc.TileX, npc.TileY), marker));
            }
        }

        var locals = _zoneView.Map is { } map
            ? QuestMapPoints.LocalsToShow(map.Points, _quests.ActiveGoToLocalIds(ClientGameData.Data))
            : [];
        _minimap.SetQuestOverlay(markers, locals);
    }

    /// <summary>
    /// Áreas do objetivo atual da missão atual (<see cref="ClientQuestState.Current"/>)
    /// na zona desenhada, por <see cref="QuestDestinations"/>; vazia sem missão,
    /// sem dados, sem zona ou sem ponto nesta zona.
    /// </summary>
    private IReadOnlyList<TileBounds> CurrentQuestAreasHere()
    {
        if (_quests.Current is not { } current || ClientGameData.Data is not { } data || _zoneView.ZoneId is not { } zoneId)
        {
            return [];
        }

        return QuestDestinations.For(current.QuestId, current.Progress, data, ZoneCatalog.Zones)?.AreasIn(zoneId) ?? [];
    }

    /// <summary>Marcador de missão de um NPC: guarda, troca no boneco (se existe) e no minimapa.</summary>
    private void ApplyQuestMarker(NpcQuestMarker message)
    {
        _quests.Apply(message);
        if (_avatars.TryGetValue(message.NpcEntityId, out var avatar))
        {
            avatar.SetQuestMarker(_quests.MarkerFor(message.NpcEntityId));
        }

        RefreshMinimapQuests();
    }

    /// <summary>Progresso de objetivo: aplica, avisa quando o objetivo foi cumprido agora e refaz as telas.</summary>
    private void ApplyQuestProgress(QuestProgress progress)
    {
        var data = ClientGameData.Data;
        var completes = _quests.CompletesObjective(progress, data);
        if (!_quests.Apply(progress))
        {
            return;
        }

        if (completes)
        {
            ShowNotice(QuestTexts.ObjectiveDone(QuestTexts.QuestName(progress.QuestId, data)));
        }

        RefreshQuestViews();
    }

    /// <summary>
    /// Tecla (ou clique esquerdo) de um espaço da barra
    /// (<see cref="ClientActionBar.Press"/>): pede a skill com alvo, entra na
    /// mira de área, pede o consumível ou mostra a recusa local. Com a mira
    /// ligada, apertar a tecla da mesma skill cancela a mira e a de outra
    /// troca. Espaço vazio não faz nada.
    /// </summary>
    private void PressSlot(int slot)
    {
        if (!CanTarget() || _skills is null || _selfId is not { } selfId)
        {
            return;
        }

        var slotSkill = _skills.SkillAt(slot);
        if (_aimingSkill is { } aiming)
        {
            var same = slotSkill is not null && string.Equals(slotSkill.Id, aiming.Id, StringComparison.Ordinal);
            CancelAim();
            if (same)
            {
                return;
            }
        }

        EntityKind? targetKind = _targetId is { } targetId && _avatars.TryGetValue(targetId, out var target)
            ? target.Kind
            : null;
        var itemCount = _skills.ItemAt(slot) is { } item ? _items.CountOf(item.Id) : 0;
        var action = _skills.Press(slot, selfId, _targetId, targetKind, itemCount);
        switch (action.Kind)
        {
            case ActionBarActionKind.UseOnEntity:
                _connection?.Send(new UseSkill(action.Skill!.Id, action.TargetEntityId));
                break;
            case ActionBarActionKind.StartAreaAim:
                BeginAim(action.Skill!);
                break;
            case ActionBarActionKind.RejectNoTarget:
                ShowNotice(SkillTexts.NoTarget);
                break;
            case ActionBarActionKind.UseItem:
                _connection?.Send(new UseItem(action.ItemId!));
                break;
            case ActionBarActionKind.RejectNoItem:
                ShowNotice(ActionBarTexts.NoItem);
                break;
        }
    }

    /// <summary>
    /// Clique direito num espaço ocupado: pede o mesmo conteúdo com o uso
    /// automático invertido. A marca só muda com a resposta do servidor.
    /// </summary>
    private void ToggleAutoUse(int slot)
    {
        if (_skills?.SlotAt(slot) is not { IsEmpty: false } entry)
        {
            return;
        }

        SendActionBar(new SetActionBarSlot(slot, entry.Kind, entry.RefId, !entry.AutoUse));
    }

    /// <summary>
    /// Algo solto num espaço da barra: de outro espaço vira
    /// <see cref="MoveActionBarSlot"/>; skill do livro ou consumível do
    /// inventário vira <see cref="SetActionBarSlot"/> (sem uso automático).
    /// </summary>
    private void HandleActionBarDrop(int toSlot, ActionBarDropSource source, int fromSlot, string refId)
    {
        IClientMessage message = source switch
        {
            ActionBarDropSource.Slot => new MoveActionBarSlot(fromSlot, toSlot),
            ActionBarDropSource.Skill => new SetActionBarSlot(toSlot, ActionBarSlotKind.Skill, refId, false),
            _ => new SetActionBarSlot(toSlot, ActionBarSlotKind.Item, refId, false),
        };
        SendActionBar(message);
    }

    /// <summary>Envia um pedido da barra, só em jogo, conectado e sem a tela de carregamento.</summary>
    private void SendActionBar(IClientMessage message)
    {
        if (!_inGame || _loadingScreen.Visible || _connection is null)
        {
            return;
        }

        _connection.Send(message);
    }

    /// <summary>Refaz o livro de skills com as aprendidas atuais (aberto ou não).</summary>
    private void RefreshSkillBook()
    {
        _skillBook.Refresh(ClientGameData.Data, _selfClassId, _skills, _keymap);
    }

    /// <summary>K: abre ou fecha o livro de skills (nada com a tela de carregamento visível).</summary>
    private void ToggleSkillBook()
    {
        if (_loadingScreen.Visible)
        {
            return;
        }

        _skillBook.Refresh(ClientGameData.Data, _selfClassId, _skills, _keymap);
        _skillBook.Toggle();
    }

    /// <summary>Liga a mira de área da skill e mostra a dica.</summary>
    private void BeginAim(SkillData skill)
    {
        _aimingSkill = skill;
        _areaAim.Begin(skill.AreaRadiusTiles, skill.RangeTiles);
        if (_selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _areaAim.Refresh(self.TileX, self.TileY);
        }

        ShowNotice(SkillTexts.AimHint);
    }

    /// <summary>Clique no chão com a mira: pede a skill no tile do cursor e sai da mira.</summary>
    private void ConfirmAim()
    {
        if (_aimingSkill is not { } skill)
        {
            return;
        }

        if (CanTarget() && _selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _areaAim.Refresh(self.TileX, self.TileY);
            var (x, y) = _areaAim.Tile;
            _connection?.Send(new UseSkillAtPoint(skill.Id, x, y));
        }

        CancelAim();
    }

    /// <summary>Sai da mira de área, sem enviar nada.</summary>
    private void CancelAim()
    {
        _aimingSkill = null;
        _areaAim.End();
    }

    /// <summary>
    /// Escolha do diálogo (clique, número ou F): manda o índice ao servidor,
    /// uma por vez até a resposta (<see cref="DialogReplyGate"/>).
    /// </summary>
    private void RequestDialogChoice(int index)
    {
        if (_inGame && !_loadingScreen.Visible && _connection is not null
            && _replyGate.TryBegin(Time.GetTicksMsec()))
        {
            _connection.Send(new ChooseDialogOption(index));
        }
    }

    /// <summary>Skill pelo id nos dados do cliente; <c>null</c> sem dados ou id desconhecido.</summary>
    private static SkillData? FindSkill(string? skillId) =>
        ClientGameData.Data is { } data && data.TryGetSkill(skillId, out var skill) ? skill : null;

    /// <summary>Nome de exibição da skill; o próprio id quando o cliente não a conhece.</summary>
    private static string SkillName(string? skillId) => FindSkill(skillId)?.Name ?? skillId ?? string.Empty;

    /// <summary>Mostra um aviso curto acima da barra por <see cref="NoticeSeconds"/>.</summary>
    private void ShowNotice(string text)
    {
        _noticeLabel.Text = text;
        _noticeHideAtMs = Time.GetTicksMsec() + (ulong)(NoticeSeconds * 1000);
    }

    /// <summary>
    /// Linha dos avisos curtos, acima da fileira de buffs e fora do chat
    /// (x 400..712, y 384..406 em 960×540; ver <see cref="ActionBarLayout.Notice1"/>). PROVISÓRIO.
    /// </summary>
    private static Label CreateNoticeLabel()
    {
        var label = new Label
        {
            Name = "NoticeLabel",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        ActionBarHud.AnchorToCenterBottom(
            label, ActionBarLayout.For(ActionBarHud.BaseWidth, ActionBarHud.BaseHeight).Notice1);
        return label;
    }

    /// <summary>
    /// Dica "F — Falar", na segunda linha dos avisos, logo acima da linha dos
    /// avisos curtos (y 360..382 em 960×540; ver <see cref="ActionBarLayout.Notice2"/>).
    /// Começa escondida. PROVISÓRIO.
    /// </summary>
    private static Label CreateTalkHintLabel()
    {
        var label = new Label
        {
            Name = "TalkHintLabel",
            Text = DialogKeyTexts.TalkHint,
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
            Visible = false,
        };
        ActionBarHud.AnchorToCenterBottom(
            label, ActionBarLayout.For(ActionBarHud.BaseWidth, ActionBarHud.BaseHeight).Notice2);
        return label;
    }

    /// <summary>
    /// Tab: o próximo monstro vivo por distância ao próprio boneco, em ciclo
    /// (<see cref="TabTargeting"/>). A lista é refeita a cada Tab.
    /// </summary>
    private void CycleTarget()
    {
        if (!CanTarget() || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
        {
            return;
        }

        var candidates = new List<TargetCandidate>();
        foreach (var avatar in _avatars.Values)
        {
            if (avatar.Kind == EntityKind.Monster && avatar.HpPermille > 0 && !avatar.IsDead)
            {
                candidates.Add(new TargetCandidate(avatar.EntityId, avatar.TileX, avatar.TileY));
            }
        }

        if (TabTargeting.Next(self.TileX, self.TileY, candidates, _targetId, TabRangeTiles) is { } next)
        {
            RequestSelectTarget(next);
        }
    }

    /// <summary>Marca o alvo local e pede ao servidor.</summary>
    private void RequestSelectTarget(int entityId)
    {
        SetLocalTarget(entityId);
        _connection?.Send(new SelectTarget(entityId));
    }

    /// <summary>Esc: limpa o alvo local e pede ao servidor.</summary>
    private void RequestClearTarget()
    {
        if (!CanTarget())
        {
            return;
        }

        ClearLocalTarget();
        _connection?.Send(new ClearTarget());
    }

    /// <summary>Botão da tela de morte: pede para renascer na cidade.</summary>
    private void RequestRespawn()
    {
        if (_inGame && _selfDead)
        {
            _connection?.Send(new RespawnRequest());
        }
    }

    /// <summary>Troca o marcador para o alvo novo e mostra o quadro.</summary>
    private void SetLocalTarget(int entityId)
    {
        if (_targetId is { } previous && previous != entityId && _avatars.TryGetValue(previous, out var old))
        {
            old.SetTargeted(false);
        }

        _targetId = entityId;
        if (_avatars.TryGetValue(entityId, out var avatar))
        {
            avatar.SetTargeted(true);
        }

        UpdateTargetFrame();
    }

    /// <summary>Tira o marcador e o quadro do alvo, sem enviar nada.</summary>
    private void ClearLocalTarget()
    {
        if (_targetId is { } previous && _avatars.TryGetValue(previous, out var old))
        {
            old.SetTargeted(false);
        }

        _targetId = null;
        _hud.HideTarget();
    }

    /// <summary>Mostra o quadro do alvo com o último estado conhecido; sem alvo, esconde.</summary>
    private void UpdateTargetFrame()
    {
        if (_targetId is { } id && _avatars.TryGetValue(id, out var avatar))
        {
            _hud.ShowTarget(avatar.DisplayName, avatar.Level, avatar.HpPermille);
        }
        else
        {
            _hud.HideTarget();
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

    /// <summary>
    /// Conecta com os campos já validados pela tela de login, para entrar ou
    /// criar a conta (a criação aceita fecha a conexão e volta ao login).
    /// </summary>
    private void StartSession(string host, int port, string username, string password, AccountOperation operation)
    {
        if (_connection is not null)
        {
            return;
        }

        _sessionUsername = username;
        _sessionHost = host;
        _sessionPort = port;
        _loginScreen.SetNotice(PlayerMessages.Connecting);
        _loginScreen.SetBusy(true);
        _movement.Reset();
        _connection = new ServerConnection(host, port, username, password, operation);
        _connection.Start();
    }

    /// <summary>
    /// Resposta a um pedido de conta: falha encerra a sessão com o texto do
    /// motivo e apaga a senha; a criação aceita fecha a conexão e volta ao
    /// login com o usuário preenchido e a senha vazia (nenhum login é enviado
    /// sozinho); o login aceito guarda ou apaga o usuário lembrado e abre a
    /// lista de personagens.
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
            // O servidor aceita a conexão ser fechada depois de criar a conta.
            CloseConnection();
            ShowOnly(_loginScreen);
            _loginScreen.ShowAccountCreated(_sessionUsername);
            return;
        }

        // Login aceito: a senha já saiu da conexão e não fica mais no campo.
        _loginScreen.SaveRememberedUsername(_sessionUsername);
        _loginScreen.ClearPassword();
        RequestList(null);
    }

    /// <summary>
    /// Mostra a seleção no estado de carregando, travada, e pede os
    /// personagens da conta; ao chegar, seleciona <paramref name="selectName"/>
    /// (senão o último usado, senão o primeiro).
    /// </summary>
    private void RequestList(string? selectName)
    {
        if (_connection is null)
        {
            return;
        }

        _selectOnNextList = selectName;
        ShowOnly(_listScreen);
        _listScreen.Open(string.Empty);
        _listScreen.ShowLoading();
        _connection.Send(new ListCharactersRequest());
    }

    /// <summary>
    /// Preenche a seleção com a lista recebida (a pedida ou a que o servidor
    /// manda depois de apagar) e libera a tela.
    /// </summary>
    private void HandleCharacterList(CharacterList list)
    {
        if (_connection is null)
        {
            return;
        }

        _lastCharacters.Clear();
        _lastCharacters.AddRange(list.Characters ?? []);
        var lastUsed = SelectionPreferences.LoadLastCharacter(_sessionHost, _sessionPort, _sessionUsername);
        _listScreen.SetCharacters(list.Characters ?? [], _selectOnNextList, lastUsed);
        _selectOnNextList = null;
        _listScreen.SetNotice(_noticeOnNextList ?? string.Empty);
        _noticeOnNextList = null;
        _listScreen.SetBusy(false);
    }

    /// <summary>Apagar confirmado na seleção: um pedido por vez, com a tela travada.</summary>
    private void RequestDelete(string name, string confirm)
    {
        if (_connection is null)
        {
            return;
        }

        _pendingDeleteName = name;
        _listScreen.SetBusy(true);
        _listScreen.SetNotice(PlayerMessages.Waiting);
        _connection.Send(new DeleteCharacterRequest(name, confirm));
    }

    /// <summary>"Voltar ao login": fecha a conexão e abre o login sem aviso (a senha já saiu no login aceito).</summary>
    private void BackToLogin()
    {
        if (_connection is null)
        {
            return;
        }

        EndSession(string.Empty);
    }

    /// <summary>Entrar escolhido na lista: um pedido por vez, com a lista travada.</summary>
    private void RequestEnter(string name)
    {
        if (_connection is null)
        {
            return;
        }

        _pendingEnterName = name;

        // A classe e o nível de quem entra vêm da lista (o PlayerStatus traz o nível, não a classe).
        _selfClassId = string.Empty;
        _selfLevel = 0;
        foreach (var character in _lastCharacters)
        {
            if (character is not null && string.Equals(character.Name, name, StringComparison.Ordinal))
            {
                _selfClassId = character.ClassId ?? string.Empty;
                _selfLevel = character.Level;
                break;
            }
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
    private void RequestCreate(string name, string classId, CharacterLook look)
    {
        if (_connection is null)
        {
            return;
        }

        _requestedCreateName = name;
        _createScreen.SetBusy(true);
        _createScreen.SetNotice(PlayerMessages.Waiting);
        _connection.Send(new CreateCharacterRequest(name, classId, look));
    }

    /// <summary>
    /// Resposta a um pedido de personagem. Criação aceita volta à lista
    /// refeita, com o personagem novo selecionado; criação recusada fica na
    /// criação com o motivo: nome em uso ou inválido junto do campo do nome,
    /// os outros motivos no aviso geral. Apagar recusado mostra o motivo no diálogo, que
    /// continua aberto; aceito, fecha o diálogo, mostra o aviso e espera o
    /// <see cref="CharacterList"/> que o servidor manda em seguida, com a tela
    /// travada. Entrada recusada fica na lista com o motivo; aceita, espera o
    /// <see cref="ServerWelcome"/>. A conexão continua.
    /// </summary>
    private void HandleCharacterResult(CharacterResult result)
    {
        if (result.Operation == CharacterOperation.Delete)
        {
            var deletedName = _pendingDeleteName ?? string.Empty;
            _pendingDeleteName = null;
            if (!result.Success)
            {
                _listScreen.SetNotice(string.Empty);
                _listScreen.ShowDeleteError(RejectReasonTexts.For(result.Reason));
                _listScreen.SetBusy(false);
                return;
            }

            // A tela continua travada até o CharacterList seguinte, que traz o aviso.
            var deletedNotice = PlayerMessages.CharacterDeleted(deletedName);
            _listScreen.CloseDeleteDialog();
            _listScreen.SetNotice(deletedNotice);
            _noticeOnNextList = deletedNotice;
            return;
        }

        if (result.Operation == CharacterOperation.Create)
        {
            var createdName = _requestedCreateName;
            _requestedCreateName = null;
            if (result.Success)
            {
                RequestList(createdName);
                return;
            }

            if (result.Reason is RejectReason.NameInUse or RejectReason.InvalidName)
            {
                _createScreen.SetNotice(string.Empty);
                _createScreen.ShowNameRejected(RejectReasonTexts.For(result.Reason));
            }
            else
            {
                _createScreen.SetNotice(RejectReasonTexts.For(result.Reason));
            }

            _createScreen.SetBusy(false);
            return;
        }

        if (!result.Success)
        {
            _pendingEnterName = null;
            _listScreen.SetNotice(RejectReasonTexts.For(result.Reason));
            _listScreen.SetBusy(false);
        }
    }

    /// <summary>
    /// Deixa visível só a tela indicada (ou nenhuma, com <c>null</c>, e então
    /// a camada de entrada some). Só o login usa a coluna com o logo e o
    /// próprio painel; a lista e a criação ocupam a tela cheia, sem a coluna.
    /// O fundo é o da entrada no login e o da seleção na lista e na criação. A
    /// tela que acabou de aparecer entra com fade; a coluna também, quando
    /// volta a aparecer (a camada estava oculta, no início ou ao sair do jogo,
    /// ou a tela anterior era a lista ou a criação).
    /// </summary>
    private void ShowOnly(Control? screen)
    {
        var layerWasVisible = _entryLayer.Visible && _shownScreen is not null;
        var columnWasVisible = layerWasVisible && _shownScreen == _loginScreen;

        _loginScreen.Visible = screen == _loginScreen;
        _listScreen.Visible = screen == _listScreen;
        _createScreen.Visible = screen == _createScreen;

        _entryLayer.Visible = screen is not null;
        _entryColumn.Visible = screen == _loginScreen;
        _logo.Visible = screen == _loginScreen;
        _entryBackground.SetScene(screen == _loginScreen ? EntryScene.Entrance : EntryScene.Selection);

        if (screen is not null && screen != _shownScreen)
        {
            ScreenFade.FadeIn(screen, ScreenFade.FadeSeconds);
            if (_entryColumn.Visible && !columnWasVisible)
            {
                ScreenFade.FadeIn(_entryColumn, ScreenFade.FadeSeconds);
            }
        }

        _shownScreen = screen;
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
                // Falha de login ou de criação apaga as senhas digitadas.
                EndSession(PlayerMessages.ConnectFailed, clearPassword: true);
                break;
            case ConnectionClosed closed:
                GD.Print($"Conexão encerrada: {closed.Detail}");
                // A queda pode vir antes do AccountResult; depois do login
                // aceito a senha já está vazia, então apagar é sempre seguro.
                EndSession(PlayerMessages.ConnectionLost, clearPassword: true);
                break;
        }
    }

    private void HandleMessage(IMessage message)
    {
        // Sons das mensagens (#273); os de dano e de skill saem no ShowDamage e no NoteSkillProjectile.
        // O EntityDied que acompanha a entrada na vista de um jogador já morto é estado, não morte.
        if (message is IServerMessage serverMessage)
        {
            var fromSnapshot = _soundSnapshot.Observe(serverMessage);
            PlayCues(SoundCueRules.ForMessage(serverMessage, _selfId, fromSnapshot));
        }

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

                _audio.SetZone(welcome.ZoneId);

                // Entrada aceita e zona carregada: o personagem vira o último usado da conta.
                if (_pendingEnterName is { } enteredName)
                {
                    SelectionPreferences.SaveLastCharacter(_sessionHost, _sessionPort, _sessionUsername, enteredName);
                    _pendingEnterName = null;
                }

                ApplyZoneLighting();
                _selfId = welcome.EntityId;
                _faceNpcUntilMoved = true;
                EnterGame();
                RebuildMinimap();
                RefreshQuestViews();
                break;
            case ZoneChange change:
                ChangeZone(change);
                break;
            case EntitySpawned spawned:
                SpawnOrPlace(spawned);
                FaceNpcOnEntry();
                if (spawned.EntityId == _selfId)
                {
                    OnSelfTile(spawned.X, spawned.Y, 0);
                }

                break;
            case EntityMoved moved:
                if (moved.EntityId == _selfId)
                {
                    _faceNpcUntilMoved = false;
                }

                if (_avatars.TryGetValue(moved.EntityId, out var mover))
                {
                    mover.MoveTo(moved.X, moved.Y, moved.StepDurationMs);
                }

                // O EntityMoved sai no início do passo: já dá a direção do seguinte.
                if (moved.EntityId == _selfId)
                {
                    OnSelfTile(moved.X, moved.Y, moved.StepDurationMs);
                }

                break;
            case EntityDespawned despawned:
                Despawn(despawned.EntityId);

                // A placa volta com o ShopSign se a entidade reaparecer com loja.
                _shop.ForgetEntity(despawned.EntityId);
                break;
            case PlayerStatus status:
                _hud.SetPlayerStatus(status.Level, status.Experience, ClientGameData.Data);
                _actionBarHud.SetStatus(status);
                _lastStatus = status;
                _selfLevel = status.Level;
                RefreshItemWindows();
                break;
            case LearnedSkills learned:
                _skills?.SetLearned(learned.SkillIds ?? []);
                RefreshSkillBook();
                break;
            case SkillLearned skillLearned:
                _replyGate.Release();
                _skills?.AddLearned(skillLearned.SkillId ?? string.Empty);
                ShowNotice(SkillTexts.Learned(SkillName(skillLearned.SkillId)));
                RefreshSkillBook();
                break;
            case ActionBarState barState:
                _skills?.Apply(barState);
                _actionBarHud.RefreshSlots();
                break;
            case ActionBarSlotChanged barSlot:
                _skills?.Apply(barSlot);
                _actionBarHud.RefreshSlots();
                break;
            case ItemUsed itemUsed:
                _skills?.OnItemUsed(itemUsed, (long)Time.GetTicksMsec());
                break;
            case ItemUseRejected itemRejected:
                ShowNotice(ActionBarTexts.ItemUseRejected(
                    itemRejected.Reason,
                    ClientGameData.Data is { } itemData && itemData.TryGetItem(itemRejected.ItemId, out var rejectedItem)
                        ? rejectedItem
                        : null));
                break;
            case EffectApplied effectApplied:
                if (_selfId is { } effectOwner)
                {
                    _effects.Apply(effectApplied, effectOwner, (long)Time.GetTicksMsec());
                }

                break;
            case EffectRemoved effectRemoved:
                if (_selfId is { } removedOwner)
                {
                    _effects.Apply(effectRemoved, removedOwner);
                }

                break;
            case SkillLearnRejected learnRejected:
                _replyGate.Release();
                ShowNotice(SkillTexts.LearnRejected(
                    learnRejected.Reason, FindSkill(learnRejected.SkillId), learnRejected.SkillId));
                break;
            case SkillRejected skillRejected:
                ShowNotice(SkillTexts.Rejected(skillRejected.Reason));
                break;
            case DialogShown shown:
                _replyGate.Release();

                // A mira de área sai, para Esc e F não disputarem com o diálogo.
                if (_aimingSkill is not null)
                {
                    CancelAim();
                }

                // Diálogo aberto com a caminhada ainda andando (tecla F no
                // meio do caminho, por exemplo) a cancela; o da chegada não
                // cancela nada, porque ela já parou.
                if (_autoWalker is { IsActive: true })
                {
                    StopAutoWalk();
                }

                _dialogWindow.ShowDialog(shown);
                break;
            case DialogClosed:
                CloseDialog();
                break;
            case DialogRejected dialogRejected:
                _replyGate.Release();
                ShowNotice(SkillTexts.DialogRejected(dialogRejected.Reason));
                break;
            case ActiveQuests activeQuests:
                _quests.Apply(activeQuests);
                RefreshQuestViews();
                break;
            case QuestAccepted accepted:
                _replyGate.Release();
                _quests.Apply(accepted);
                ShowNotice(QuestTexts.Accepted(QuestTexts.QuestName(accepted.QuestId, ClientGameData.Data)));
                RefreshQuestViews();
                break;
            case QuestProgress progress:
                ApplyQuestProgress(progress);
                break;
            case QuestCompleted completed:
                _replyGate.Release();
                _quests.Apply(completed);
                ShowNotice(QuestTexts.Completed(QuestTexts.QuestName(completed.QuestId, ClientGameData.Data)));
                RefreshQuestViews();
                break;
            case QuestRewarded rewarded:
                // Chega logo depois do QuestCompleted: troca o aviso pelo combinado.
                // A barra de experiência muda com o PlayerStatus seguinte.
                ShowNotice(QuestTexts.Rewarded(rewarded, ClientGameData.Data));
                break;
            case QuestAbandoned abandoned:
                _quests.Apply(abandoned);
                ShowNotice(QuestTexts.Abandoned(QuestTexts.QuestName(abandoned.QuestId, ClientGameData.Data)));
                RefreshQuestViews();
                break;
            case QuestRejected questRejected:
                _replyGate.Release();
                ShowNotice(QuestTexts.Rejected(questRejected.Reason));
                break;
            case NpcQuestMarker questMarker:
                ApplyQuestMarker(questMarker);
                break;
            case GatherRejected gatherRejected:
                ShowNotice(QuestTexts.GatherRejected(gatherRejected.Reason));
                break;
            case InventoryState inventory:
                _items.Apply(inventory);
                RefreshItemWindows();
                break;
            case InventorySlotChanged slotChanged:
                _items.Apply(slotChanged);
                RefreshItemWindows();
                break;
            case EntityDamaged damaged:
                // Dano dado ou recebido pelo próprio jogador cancela a caminhada automática.
                if (_selfId is { } walkerId && (damaged.AttackerId == walkerId || damaged.TargetId == walkerId))
                {
                    StopAutoWalk();
                }

                // Quem bate no próprio jogador ganha prioridade como alvo do macro de caça.
                if (_selfId is { } huntSelf && damaged.TargetId == huntSelf && damaged.AttackerId != huntSelf)
                {
                    _hunt.NoteAttacker(damaged.AttackerId, (long)Time.GetTicksMsec());
                }

                ShowDamage(damaged);
                break;
            case EntityAppearance appearance:
                ApplyAppearance(appearance);
                break;
            case SkillUsed skillUsed:
                ShowSkill(skillUsed);
                NoteSkillProjectile(skillUsed);
                if (_selfId is { } ownId)
                {
                    _skills?.OnSkillUsed(skillUsed, ownId, (long)Time.GetTicksMsec());
                }

                break;
            case EquipmentRejected rejected:
                // Nada mudou no servidor: só o aviso nas janelas abertas.
                ShowEquipmentRejected(rejected);
                break;
            case EntityDied died:
                HandleDeath(died.EntityId);
                break;
            case EntityLevelUp levelUp:
                HandleLevelUp(levelUp);
                break;
            case ExperienceLost lost:
                _deathScreen.SetExperienceLost(lost.Amount);
                break;
            case ExperienceGained:
                // Sem efeito visual próprio: o PlayerStatus seguinte atualiza a barra.
                break;
            case ChatMessageReceived chat:
                AddChatLine(ChatLine.FromMessage(chat));
                break;
            case ChatRejected chatRejected:
                AddChatLine(ChatLine.Notice(ChatClientTexts.ChatRejected(chatRejected.Reason)));
                break;
            case AutoLootState autoLootState:
                _autoLoot = autoLootState.Enabled;
                AddChatLine(ChatLine.Notice(LootTexts.AutoLootState(autoLootState.Enabled)));
                break;
            case ItemLooted looted:
                AddChatLine(ChatLine.Notice(LootTexts.Looted(looted, ClientGameData.Data)));
                break;
            case PartyInviteReceived invite:
                ShowPartyInvite(invite);
                break;
            case PartyInviteAnswered inviteAnswered:
                HandleInviteAnswered(inviteAnswered);
                break;
            case PartyRejected partyRejected:
                HandlePartyRejected(partyRejected);
                break;
            case PartyState partyState:
                ApplyPartyState(partyState);
                break;
            case PartyLeft partyLeft:
                ApplyPartyLeft(partyLeft);
                break;
            case TradeRequestReceived tradeRequest:
                ShowTradeRequest(tradeRequest);
                break;
            case TradeOpened tradeOpened:
                OpenTrade(tradeOpened);
                break;
            case TradeState tradeState:
                ApplyTradeState(tradeState);
                break;
            case TradeClosed tradeClosed:
                HandleTradeClosed(tradeClosed);
                break;
            case TradeRejected tradeRejected:
                HandleTradeRejected(tradeRejected);
                break;
            case ShopSign shopSign:
                HandleShopSign(shopSign);
                break;
            case ShopContents shopContents:
                HandleShopContents(shopContents);
                break;
            case ShopClosed shopClosed:
                HandleShopClosed(shopClosed);
                break;
            case ShopRejected shopRejected:
                AddChatLine(ChatLine.Notice(ShopTexts.Rejected(shopRejected.Reason)));
                break;
            case ShopDealCompleted shopDeal:
                HandleShopDealCompleted(shopDeal);
                break;
            case EntityPvpStatus pvpStatus:
                // Cor do nome: branco, roxo (marcado) ou vermelho (karma); ver docs/tecnico/pvp.md.
                if (_avatars.TryGetValue(pvpStatus.EntityId, out var pvpAvatar))
                {
                    pvpAvatar.SetPvpStatus(pvpStatus.Status);
                }

                break;
            case KarmaChanged karmaChanged:
                HandleKarmaChanged(karmaChanged.Karma);
                break;
            case ItemDroppedOnDeath dropped:
            {
                var droppedName = ClientGameData.Data is { } droppedData && droppedData.TryGetItem(dropped.ItemId, out var droppedItem)
                    ? droppedItem.Name
                    : dropped.ItemId ?? string.Empty;
                AddChatLine(ChatLine.Notice(PvpTexts.ItemDropped(droppedName, dropped.Quantity)));
                break;
            }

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

    /// <summary>
    /// Enquanto o próprio personagem não se mexeu desde a entrada no mundo,
    /// vira o boneco dele para um NPC num dos 4 tiles ortogonais vizinhos
    /// (<see cref="Valdren.Shared.Appearance.SpriteFacingRules.TowardAdjacent"/>); sem NPC vizinho, nada muda.
    /// </summary>
    private void FaceNpcOnEntry()
    {
        if (!_faceNpcUntilMoved || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
        {
            return;
        }

        var npcTiles = new List<(int X, int Y)>();
        foreach (var avatar in _avatars.Values)
        {
            if (avatar.Kind == EntityKind.Npc)
            {
                npcTiles.Add((avatar.TileX, avatar.TileY));
            }
        }

        self.Face(Valdren.Shared.Appearance.SpriteFacingRules.TowardAdjacent(
            self.TileX, self.TileY, npcTiles, self.Facing));
    }

    private void SpawnOrPlace(EntitySpawned spawned)
    {
        if (_avatars.TryGetValue(spawned.EntityId, out var existing))
        {
            existing.PlaceAt(spawned.X, spawned.Y);
            existing.SetLevel(spawned.Level);
            return;
        }

        // O EntitySpawned só traz o nome; o monstro (para a aparência e a cor do
        // círculo) vem dos dados.
        MonsterData? monster = null;
        if (spawned.Kind == EntityKind.Monster
            && ClientGameData.Data is { } data
            && data.TryGetMonsterByName(spawned.Name, out var foundMonster))
        {
            monster = foundMonster;
        }

        // O NPC (para a aparência: boneco, placa ou círculo) também vem pelo nome.
        NpcData? npc = null;
        if (spawned.Kind == EntityKind.Npc
            && ClientGameData.Data is { } npcData
            && npcData.TryGetNpcByName(spawned.Name, out var foundNpc))
        {
            npc = foundNpc;
        }

        var avatar = new EntityAvatar();
        avatar.Setup(
            spawned.EntityId, spawned.Name, spawned.EntityId == _selfId, spawned.X, spawned.Y,
            spawned.Kind, spawned.Level, monster, npc);
        avatar.SetTextModulate(_zoneLighting.TextCompensation);
        if (_appearances.TryGetValue(spawned.EntityId, out var known))
        {
            avatar.SetAppearance(known.Slots, known.Look);
        }

        // Placa de loja que chegou antes do avatar: o dono já nasce sentado (#272).
        if (_shop.HasSign(spawned.EntityId))
        {
            avatar.SetSeated(true);
        }

        _avatars.Add(spawned.EntityId, avatar);
        _avatarLayer.AddChild(avatar);

        // NPC com marcador já recebido: mostra acima dele e no minimapa.
        if (spawned.Kind == EntityKind.Npc && _quests.MarkerFor(spawned.EntityId) != QuestMarker.None)
        {
            avatar.SetQuestMarker(_quests.MarkerFor(spawned.EntityId));
            RefreshMinimapQuests();
        }

        if (avatar.IsSelf && _camera is null)
        {
            CreateCamera(avatar);
        }
    }

    /// <summary>
    /// Entidade saiu da vista. Monstro morto (vida 0) some esmaecendo; o resto
    /// sai na hora. Se era o alvo, o alvo local é limpo.
    /// </summary>
    private void Despawn(int entityId)
    {
        if (entityId == _targetId)
        {
            ClearLocalTarget();
        }

        // Quem volta à vista recebe outro EntityAppearance logo depois do EntitySpawned
        // (e o NPC, outro NpcQuestMarker).
        _appearances.Remove(entityId);
        _projectiles.Forget(entityId);
        if (_quests.MarkerFor(entityId) != QuestMarker.None)
        {
            _quests.ForgetEntity(entityId);
            RefreshMinimapQuests();
        }

        if (!_avatars.Remove(entityId, out var gone))
        {
            return;
        }

        if (gone.Kind == EntityKind.Monster && gone.HpPermille <= 0)
        {
            gone.FadeOutAndFree();
        }
        else
        {
            gone.QueueFree();
        }
    }

    /// <summary>
    /// Aparência de um jogador (inclusive o próprio): guarda a última, com o
    /// equipamento e o Look, e refaz o boneco, se ele já existe (senão, ela é
    /// aplicada quando o boneco for criado).
    /// </summary>
    private void ApplyAppearance(EntityAppearance appearance)
    {
        var slots = appearance.Slots ?? [];
        var look = appearance.Look;
        _appearances[appearance.EntityId] = (slots, look);
        if (_avatars.TryGetValue(appearance.EntityId, out var avatar))
        {
            avatar.SetAppearance(slots, look);
        }

        // A aparência da própria entidade é o estado do equipamento dela.
        if (appearance.EntityId == _selfId)
        {
            _items.SetEquipment(slots);
            RefreshItemWindows();
        }
    }

    /// <summary>
    /// Skill usada: quem usou vira para o alvo (ou para o ponto, na skill de
    /// área) e toca a animação de skill da arma.
    /// </summary>
    private void ShowSkill(SkillUsed used)
    {
        if (!_avatars.TryGetValue(used.CasterId, out var caster))
        {
            return;
        }

        var point = used.TargetId != 0 && _avatars.TryGetValue(used.TargetId, out var target)
            ? target.Position
            : new Vector2(
                (used.X * ZoneView.TileSize) + (ZoneView.TileSize / 2f),
                (used.Y * ZoneView.TileSize) + (ZoneView.TileSize / 2f));
        caster.PlaySkill(used.TargetId == used.CasterId ? Vector2.Zero : point - caster.Position);
    }

    /// <summary>
    /// Dano: atualiza a vida conhecida do alvo, mostra o número, faz quem
    /// levou reagir (piscar; o jogador também recua) e o atacante atacar na
    /// direção dele (animação da arma no jogador, avanço no círculo).
    /// </summary>
    private void ShowDamage(EntityDamaged damaged)
    {
        if (!_avatars.TryGetValue(damaged.TargetId, out var target))
        {
            return;
        }

        target.HpPermille = damaged.TargetHpPermille;
        target.PlayHurt();

        var number = new FloatingNumber();
        number.Setup(damaged.Damage, target.Position, target.IsSelf, target.TopHeight);

        // Legível na zona escura: desfaz a luz ambiente e fica fora das luzes.
        number.SelfModulate = _zoneLighting.TextCompensation;
        number.LightMask = 0;
        _avatarLayer.AddChild(number);

        if (damaged.AttackerId != damaged.TargetId && _avatars.TryGetValue(damaged.AttackerId, out var attacker))
        {
            attacker.PlayBasicAttack(target.Position - attacker.Position);

            // Som do golpe (#273): o tipo do projétil escolhido; sem projétil, o básico do atacante.
            var kind = ShowProjectile(damaged, attacker, target) ?? attacker.BasicProjectile;
            PlayCues(SoundCueRules.ForDamage(
                kind,
                damaged.AttackerId,
                damaged.TargetId,
                _selfId,
                target.Kind == EntityKind.Monster,
                damaged.TargetHpPermille));
        }

        if (damaged.TargetId == _targetId)
        {
            // Monstro com vida 0 morreu: o alvo sai (o boneco some no EntityDespawned).
            if (target.Kind == EntityKind.Monster && target.HpPermille <= 0)
            {
                ClearLocalTarget();
            }
            else
            {
                UpdateTargetFrame();
            }
        }
    }

    /// <summary>
    /// Anota o projétil da skill usada (#229), para o dano que vem logo depois
    /// do mesmo lançador: tipo pela skill dos dados do cliente e pela arma do
    /// lançador. Skill desconhecida não anota nada (o dano usa o básico).
    /// </summary>
    private void NoteSkillProjectile(SkillUsed used)
    {
        if (FindSkill(used.SkillId) is not { } skill)
        {
            return;
        }

        var weapon = _avatars.TryGetValue(used.CasterId, out var caster) ? caster.Weapon : null;
        var kind = ProjectileRules.ForSkill(skill, weapon);
        _projectiles.NoteSkill(used.CasterId, kind, (long)Time.GetTicksMsec());

        // Som de lançar a skill (#273), na posição de quem lançou.
        PlayCues(SoundCueRules.ForSkillUsed(skill, kind, used.CasterId, _selfId));
    }

    /// <summary>
    /// Golpe que viaja do atacante ao alvo (#229), desenhado em código. O tipo
    /// vem do <see cref="ProjectileSelector"/>: a skill anotada há pouco ou o
    /// básico pela arma. Monstro perto não ganha projétil. O número de dano e
    /// a reação não esperam o projétil. Devolve o tipo escolhido (nulo sem
    /// projétil), para o som do golpe (#273).
    /// </summary>
    private ProjectileKind? ShowProjectile(EntityDamaged damaged, EntityAvatar attacker, EntityAvatar target)
    {
        var distance = Math.Max(Math.Abs(target.TileX - attacker.TileX), Math.Abs(target.TileY - attacker.TileY));
        var kind = _projectiles.ForDamage(
            damaged.AttackerId,
            damaged.TargetId,
            attacker.Kind == EntityKind.Player,
            attacker.BasicProjectile,
            distance,
            (long)Time.GetTicksMsec());
        if (kind is not { } projectileKind)
        {
            return null;
        }

        var projectile = new ProjectileEffect();
        projectile.Setup(projectileKind, attacker.Position, target.Position, _zoneLighting.TextCompensation);
        _avatarLayer.AddChild(projectile);
        return projectileKind;
    }

    /// <summary>
    /// Toca os sons (#273). Som com entidade de origem sai na posição do
    /// boneco; se o boneco não existe, não toca.
    /// </summary>
    private void PlayCues(IReadOnlyList<SoundCue> cues)
    {
        foreach (var cue in cues)
        {
            if (cue.SourceEntityId is { } sourceId)
            {
                if (_avatars.TryGetValue(sourceId, out var source))
                {
                    _audio.Play(cue.EventId, cue.Channel, source.GlobalPosition);
                }

                continue;
            }

            _audio.Play(cue.EventId, cue.Channel, null);
        }
    }

    /// <summary>Som de abrir ou fechar uma janela do jogador, só em jogo e sem a tela de carregamento (#273).</summary>
    private void PlayWindowSound(CanvasItem window)
    {
        if (!_inGame || _loadingScreen.Visible)
        {
            return;
        }

        _audio.Play(window.Visible ? SoundEvents.WindowOpen : SoundEvents.WindowClose, SoundChannel.Interface, null);
    }

    /// <summary>
    /// A cada <see cref="MusicCheckIntervalMs"/>, confere se há um chefe vivo
    /// a até <see cref="SoundMusicSelector.BossRadiusTiles"/> tiles do próprio
    /// jogador, para a música de chefe (#273).
    /// </summary>
    private void UpdateMusic()
    {
        var now = Time.GetTicksMsec();
        if (now < _musicCheckAtMs)
        {
            return;
        }

        _musicCheckAtMs = now + MusicCheckIntervalMs;
        if (!_inGame || _selfId is not { } selfId || !_avatars.TryGetValue(selfId, out var self))
        {
            return;
        }

        var bosses = new List<(int X, int Y)>();
        foreach (var avatar in _avatars.Values)
        {
            if (avatar.Kind == EntityKind.Monster
                && avatar.HpPermille > 0
                && ClientGameData.Data is { } data
                && data.TryGetMonsterByName(avatar.DisplayName, out var monster)
                && monster.Boss)
            {
                bosses.Add((avatar.TileX, avatar.TileY));
            }
        }

        _audio.SetBossNearby(
            SoundMusicSelector.IsBossNearby(self.TileX, self.TileY, bosses, SoundMusicSelector.BossRadiusTiles));
    }

    /// <summary>
    /// Morte de jogador: esmaece o boneco; se era o alvo, o alvo sai. Do
    /// próprio jogador, abre a tela de morte e limpa o alvo local.
    /// </summary>
    private void HandleDeath(int entityId)
    {
        if (_avatars.TryGetValue(entityId, out var avatar))
        {
            avatar.MarkDead();
        }

        if (entityId == _selfId)
        {
            StopAutoWalk();
            ApplyHuntUpdate(_hunt.OnSelfDied(_movement.LastSent));
            _selfDead = true;
            ClearLocalTarget();
            CancelAim();
            CloseDialog();
            _questJournal.Close();
            _deathScreen.Open();
        }
        else if (entityId == _targetId)
        {
            ClearLocalTarget();
        }
    }

    /// <summary>Subida de nível: troca o nível do boneco; do próprio jogador, mostra o aviso.</summary>
    private void HandleLevelUp(EntityLevelUp levelUp)
    {
        if (_avatars.TryGetValue(levelUp.EntityId, out var avatar))
        {
            avatar.SetLevel(levelUp.Level);
        }

        if (levelUp.EntityId == _selfId)
        {
            _hud.ShowLevelUp(levelUp.Level);
        }

        if (levelUp.EntityId == _targetId)
        {
            UpdateTargetFrame();
        }
    }

    /// <summary>
    /// Cria a câmera presa ao próprio boneco: segue com suavização e para nas
    /// bordas da zona. Começa já sobre o boneco, sem deslizar da posição antiga.
    /// </summary>
    private void CreateCamera(EntityAvatar avatar)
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
            _minimap.SetZone(map, _zoneView.MinimapImage, _zoneView.ZoneId ?? string.Empty);
        }
        else
        {
            _minimap.Clear();
        }

        UpdateMinimapVisibility();
    }

    /// <summary>
    /// O minimapa só aparece em jogo, com zona montada e ligado pela tecla M;
    /// o painel da missão atual não depende dele (#234).
    /// </summary>
    private void UpdateMinimapVisibility()
    {
        _minimap.Visible = _inGame && _minimapEnabled && _zoneView.Map is not null;
        UpdateQuestTrackerPlacement();
    }

    /// <summary>
    /// Põe o marcador do minimapa na posição (interpolada) do próprio boneco
    /// e os membros do grupo na posição atual deles.
    /// </summary>
    private void UpdateMinimapMarker()
    {
        if (_selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _minimap.SetPlayerTile(self.Position / ZoneView.TileSize, self.Facing);
        }
        else
        {
            _minimap.HidePlayer();
        }

        RefreshMinimapParty();
    }

    /// <summary>
    /// Deixa a camada <c>acima</c> semitransparente em volta do próprio boneco
    /// quando ele está embaixo dela (<see cref="ZoneDepth.IsUnderAbove"/>); sem
    /// boneco próprio ou sem zona, volta a ficar opaca, com o círculo parado no
    /// último centro conhecido do boneco (só a força desce, sem pular para 0, 0).
    /// </summary>
    private void UpdateAboveFade(double delta)
    {
        if (_zoneView.Map is { } map && _selfId is { } selfId && _avatars.TryGetValue(selfId, out var self))
        {
            _lastAboveCenter = self.Position;
            _zoneView.SetAboveFade(self.Position, ZoneDepth.IsUnderAbove(map.Above, self.TileX, self.TileY), delta);
        }
        else
        {
            _zoneView.SetAboveFade(_lastAboveCenter, false, delta);
        }
    }

    /// <summary>
    /// Passa a luz ambiente e as luzes da zona recém-montada ao
    /// <see cref="ZoneLighting"/> e compensa a mira de área, para ela continuar
    /// visível no escuro. Os bonecos e os números de dano recebem a
    /// compensação ao serem criados.
    /// </summary>
    private void ApplyZoneLighting()
    {
        _zoneLighting.SetZone(_zoneView.AmbientLight, _zoneView.Lights);
        _areaAim.SelfModulate = _zoneLighting.TextCompensation;
        _areaAim.LightMask = 0;
        _walkMarker.SelfModulate = _zoneLighting.TextCompensation;
        _walkMarker.LightMask = 0;
        _huntMarker.SelfModulate = _zoneLighting.TextCompensation;
        _huntMarker.LightMask = 0;
    }

    /// <summary>
    /// Acende as luzes da zona que entram na câmera e põe a luz do jogador
    /// sobre o próprio boneco (só em zona escura; ver <see cref="ZoneLighting"/>).
    /// </summary>
    private void UpdateLighting(double delta)
    {
        if (_zoneView.Map is null)
        {
            return;
        }

        var viewport = GetViewport();
        var view = viewport.CanvasTransform.AffineInverse() * viewport.GetVisibleRect();
        Vector2? player = _selfId is { } selfId && _avatars.TryGetValue(selfId, out var self) ? self.Position : null;
        _zoneLighting.UpdateFrame(view, player, delta);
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
        _autoLoot = true;
        _loginScreen.SetNotice(string.Empty);
        _listScreen.SetNotice(string.Empty);

        // Dentro do jogo, a senha não fica mais no campo.
        _loginScreen.ClearPassword();
        GetViewport().GuiReleaseFocus();
        ShowOnly(null);
        _world.Visible = true;
        _hud.Visible = true;

        // Barra vazia até o ActionBarState, que chega logo depois do InventoryState.
        _skills = ClientGameData.Data is { } data ? new ClientActionBar(data) : null;
        _effects.Clear();
        _actionBarHud.Data = ClientGameData.Data;
        _actionBarHud.Model = _skills;
        _actionBarHud.Clear();
        _actionBarHud.Visible = true;

        // O chat aparece em jogo; o quadro do grupo, com o primeiro PartyState.
        _chatWindow.Refresh(_chatLog);
        _chatWindow.Visible = true;
    }

    /// <summary>
    /// Fecha a conexão, limpa os bonecos e volta ao login com o aviso; na
    /// falha de conta ou de conexão, apaga também as senhas digitadas.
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

        // Caminhada automática: o renascimento (jogador morto) a cancela; a
        // saída atravessada por ela a mantém, e ela recomeça na zona nova
        // quando o próprio boneco aparece e o carregamento some.
        if (_selfDead)
        {
            StopAutoWalk();
        }
        else if (_autoWalker is { IsActive: true })
        {
            _walkAwaitingZone = true;
        }

        // O macro de caça não troca de zona: para (nada sai com o carregamento visível).
        ApplyHuntUpdate(_hunt.OnZoneChanged(_movement.LastSent));

        // Renascimento (ou saída): a tela de morte fecha e o alvo local sai;
        // o servidor já limpa o dele.
        _selfDead = false;
        _deathScreen.Close();
        ClearLocalTarget();
        ClearAvatars();

        // O servidor descarta o diálogo na troca de zona, sem mensagem; a mira também sai.
        CloseDialog();
        CancelAim();

        // A troca de zona cancela a troca no servidor (o TradeClosed vem a seguir); a janela e o pedido somem já.
        CloseTradeViews();

        // A loja fecha no servidor ao sair da zona (o ShopClosed vem a seguir); as placas voltam na zona nova.
        CloseShopViews();

        // Os buffs voltam com os EffectApplied da chegada.
        _effects.Clear();

        // A direção segurada volta a ser enviada depois da troca.
        _movement.Reset();

        // Segurança da zona que fica para trás, para o aviso de zona segura.
        var previousSafe = _zoneView.Map?.IsSafe;

        // O TryLoad confere o id antes de virar nome de recurso.
        if (!_zoneView.TryLoad(change.ZoneId, out var zoneError))
        {
            GD.Print($"Falha ao carregar a zona: {zoneError}");
            EndSession(PlayerMessages.ZoneLoadFailed);
            return;
        }

        _audio.SetZone(change.ZoneId);
        ApplyZoneLighting();

        // Entrou numa zona segura ou saiu dela (docs/tecnico/pvp.md); sem mudança, nada.
        if (PvpTexts.SafeZoneNotice(previousSafe, _zoneView.Map?.IsSafe ?? false) is { } notice)
        {
            AddChatLine(ChatLine.Notice(notice));
        }

        // Os marcadores eram dos NPCs da zona antiga; as missões ficam (o
        // servidor não reenvia o ActiveQuests na troca).
        _quests.ClearMarkers();
        RebuildMinimap();
        RefreshMinimapQuests();
        RefreshWalkMarkers();

        // O histórico e o grupo ficam; o quadro (zona de cada membro) e o minimapa são refeitos.
        RefreshPartyViews();
    }

    /// <summary>Apaga todos os bonecos, as aparências guardadas e a câmera.</summary>
    private void ClearAvatars()
    {
        foreach (var avatar in _avatars.Values)
        {
            avatar.QueueFree();
        }

        _avatars.Clear();
        _appearances.Clear();
        _projectiles.Clear();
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
        // Volta ao login (ou queda): a caminhada automática para, sem mandar nada.
        _autoWalker?.Cancel();
        _walkAwaitingZone = false;
        _walkMarker.HideMarker();
        _walkMarker.SelfModulate = Colors.White;

        // O macro de caça também desliga sem mandar nada, e o painel fecha.
        _hunt.Cancel();
        _huntMarker.HideMarker();
        _huntMarker.SelfModulate = Colors.White;
        _huntWindow.Close();
        RefreshHuntWindow();
        ClearLocalTarget();
        _selfDead = false;
        _deathScreen.Close();
        _hud.Clear();
        _hud.Visible = false;
        ClearAvatars();
        _loadingScreen.Visible = false;
        _zoneView.Clear();
        _zoneLighting.ClearZone();
        _areaAim.SelfModulate = Colors.White;
        _selfId = null;
        _faceNpcUntilMoved = false;
        _inGame = false;
        _movement.Reset();

        // Música das telas de entrada (#273): a mesma no login, na lista e na criação.
        _audio.SetZone(SoundMusicSelector.LoginZone);

        // Inventário, equipamento e janelas começam do zero na próxima entrada;
        // a troca de zona não passa por aqui (o inventário não é reenviado nela).
        _items.Clear();
        _lastStatus = null;
        _selfClassId = string.Empty;
        _selfLevel = 0;
        _lastCharacters.Clear();
        CloseItemWindows();
        RefreshItemWindows();

        // Barra, mira, diálogo, missões e avisos também recomeçam do zero.
        CancelAim();
        CloseDialog();
        _quests.Clear();
        _questJournal.Close();
        _questJournal.Refresh(_quests, ClientGameData.Data);
        _questTracker.Refresh(_quests, ClientGameData.Data);
        _questTracker.Visible = false;
        _skills = null;
        _effects.Clear();
        _actionBarHud.Model = null;
        _actionBarHud.Clear();
        _actionBarHud.Visible = false;
        _skillBook.Close();
        _noticeLabel.Text = string.Empty;

        // Chat, grupo e convite também recomeçam do zero.
        _chatWindow.CancelInput();
        _chatLog.Clear();
        _chatWindow.Refresh(_chatLog);
        _chatWindow.Visible = false;
        _party.Clear();
        _partyFrame.Clear();
        _inviteDialog.Close();
        _playerMenu.Hide();

        // A troca e o pedido de troca também.
        CloseTradeViews();

        // E as lojas.
        CloseShopViews();

        // E o estado de PvP (as cores dos nomes saem com os bonecos).
        _selfKarma = null;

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
        _noticeOnNextList = null;
        _pendingEnterName = null;
        _pendingDeleteName = null;
    }
}
