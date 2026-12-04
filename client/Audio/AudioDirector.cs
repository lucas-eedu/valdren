using System;
using System.Collections.Generic;
using Godot;
using Valdren.Client.Interface;
using Valdren.Shared.Audio;

namespace Valdren.Client.Audio;

/// <summary>
/// O som do cliente (#273; ver <c>docs/tecnico/som.md</c>). Cria os
/// barramentos <c>Musica</c>, <c>Efeitos</c> e <c>Interface</c> (mandando para
/// o <c>Master</c>, o canal Geral), lê <c>data/sons.json</c>, toca a música e o
/// ambiente da zona com troca suave, toca os efeitos (com sorteio da variação,
/// tom variando e limite de cópias) e aplica os volumes. As regras ficam em
/// <c>Valdren.Shared.Audio</c>; aqui só são aplicadas. Com os dados inválidos,
/// avisa e o jogo segue sem som.
/// </summary>
public partial class AudioDirector : Node
{
    /// <summary>Barramento da música e do ambiente.</summary>
    public const string MusicBus = "Musica";

    /// <summary>Barramento dos efeitos.</summary>
    public const string EffectsBus = "Efeitos";

    /// <summary>Barramento da interface.</summary>
    public const string InterfaceBus = "Interface";

    /// <summary>
    /// Alcance do som posicional, em pixels: 12 tiles de 32 px. PROVISÓRIO
    /// (os "cerca de 12 tiles" da issue).
    /// </summary>
    public const float PositionalMaxDistance = 12 * 32f;

    /// <summary>Atenuação do som posicional. PROVISÓRIO: 1 (linear).</summary>
    public const float PositionalAttenuation = 1f;

    private const string MasterBus = "Master";
    private const string DataFile = "data/sons.json";

    // Abaixo disto o ganho linear vira o volume mínimo (evita -inf dB).
    private const float MinGain = 0.0001f;

    private readonly Dictionary<string, AudioStream?> _streams = new(StringComparer.Ordinal);
    private readonly SoundVoiceLimiter _limiter = new();
    private readonly HashSet<ulong> _hookedButtons = new();

    private SoundData? _data;
    private SoundSettings _settings = SoundSettings.Default;
    private bool _unfocused;

    private Lane _music = null!;
    private Lane _ambient = null!;
    private Node2D? _positionalParent;

    private string? _zoneId;
    private bool _bossNearby;

    public override void _Ready()
    {
        EnsureBus(MusicBus);
        EnsureBus(EffectsBus);
        EnsureBus(InterfaceBus);

        _music = new Lane(this, "Music", 0);
        _ambient = new Lane(this, "Ambient", (float)SoundSettings.AmbientOffsetDb);

        LoadData();
        ApplySettings(AudioPreferences.Load());

        // Clique em todo botão: os que já existem e os que entram depois.
        HookButtons(GetTree().Root);
        GetTree().NodeAdded += HookButton;
    }

    public override void _ExitTree()
    {
        GetTree().NodeAdded -= HookButton;
    }

    public override void _Process(double delta)
    {
        if (_data is null)
        {
            return;
        }

        _music.Step(delta, _data.CrossfadeSeconds);
        _ambient.Step(delta, _data.CrossfadeSeconds);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut)
        {
            _unfocused = true;
            ApplyMasterMute();
        }
        else if (what == NotificationApplicationFocusIn)
        {
            _unfocused = false;
            ApplyMasterMute();
        }
    }

    /// <summary>Onde ficam os sons posicionais (um <c>Node2D</c> dentro do mundo).</summary>
    public void AttachWorld(Node2D world)
    {
        _positionalParent = new Node2D { Name = "PositionalSounds" };
        world.AddChild(_positionalParent);
    }

    /// <summary>Aplica os volumes aos barramentos e a opção de silenciar fora de foco.</summary>
    public void ApplySettings(SoundSettings settings)
    {
        _settings = settings.Clamp();
        SetBusVolume(MusicBus, _settings.MusicPercent);
        SetBusVolume(EffectsBus, _settings.EffectsPercent);
        SetBusVolume(InterfaceBus, _settings.InterfacePercent);
        ApplyMasterMute();
    }

    /// <summary>A zona mudou (ou a tela de entrada abriu): troca a música e o ambiente, sem chefe.</summary>
    public void SetZone(string zoneId)
    {
        _zoneId = zoneId;
        _bossNearby = false;
        RefreshMusic();
    }

    /// <summary>Liga ou desliga a música de chefe (o ambiente continua o da zona).</summary>
    public void SetBossNearby(bool bossNearby)
    {
        if (bossNearby == _bossNearby)
        {
            return;
        }

        _bossNearby = bossNearby;
        RefreshMusic();
    }

    /// <summary>
    /// Toca um som. Com <paramref name="globalPosition"/>, posicional (alcance
    /// de <see cref="PositionalMaxDistance"/>); sem, toca igual em qualquer lugar.
    /// </summary>
    public void Play(string eventId, SoundChannel channel, Vector2? globalPosition)
    {
        if (_data?.FileFor(eventId, (int)(GD.Randi() % 1024)) is not { } file
            || LoadStream(_data.PathOf(file), loop: false) is not { } stream
            || !_limiter.TryStart(eventId))
        {
            return;
        }

        var bus = channel switch
        {
            SoundChannel.Interface => InterfaceBus,
            SoundChannel.Music => MusicBus,
            _ => EffectsBus,
        };
        var pitch = (float)SoundPitch.FromUnit(GD.Randf());

        if (globalPosition is { } position && _positionalParent is not null)
        {
            var player2D = new AudioStreamPlayer2D
            {
                Stream = stream,
                Bus = bus,
                PitchScale = pitch,
                MaxDistance = PositionalMaxDistance,
                Attenuation = PositionalAttenuation,
            };
            _positionalParent.AddChild(player2D);
            player2D.GlobalPosition = position;
            player2D.Finished += () => Release(player2D, eventId);
            player2D.Play();
            return;
        }

        var player = new AudioStreamPlayer { Stream = stream, Bus = bus, PitchScale = pitch };
        AddChild(player);
        player.Finished += () => Release(player, eventId);
        player.Play();
    }

    private void Release(Node player, string eventId)
    {
        _limiter.Finished(eventId);
        player.QueueFree();
    }

    private void RefreshMusic()
    {
        if (_data is null || _zoneId is null)
        {
            return;
        }

        var chosen = SoundMusicSelector.Choose(_data, _zoneId, _bossNearby);
        var musicPath = _data.Music.TryGetValue(chosen.Music, out var musicFile) ? _data.PathOf(musicFile) : null;
        var ambientPath = chosen.Ambient is { } ambientId && _data.Ambients.TryGetValue(ambientId, out var ambientFile)
            ? _data.PathOf(ambientFile)
            : null;

        _music.Change(musicPath, musicPath is null ? null : LoadStream(musicPath, loop: true));
        _ambient.Change(ambientPath, ambientPath is null ? null : LoadStream(ambientPath, loop: true));
    }

    private void LoadData()
    {
        string text;
        try
        {
            text = ZoneResources.ReadText(DataFile);
        }
        catch (System.IO.FileNotFoundException ex)
        {
            GD.PushError($"Som desligado: {ex.Message}");
            return;
        }

        var result = SoundDataParser.Parse(text);
        if (!result.Success)
        {
            GD.PushError("Som desligado; erros em sons.json: " + string.Join(" | ", result.Errors));
            return;
        }

        _data = result.Data;
    }

    /// <summary>
    /// Carrega (uma vez) um stream. Nas músicas e nos ambientes o loop é
    /// ligado aqui, porque os <c>.import</c> vêm com loop desligado e não são
    /// editados à mão.
    /// </summary>
    private AudioStream? LoadStream(string path, bool loop)
    {
        if (!_streams.TryGetValue(path, out var stream))
        {
            stream = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
            if (stream is null)
            {
                GD.PushError($"Som não encontrado: {path}");
            }

            _streams[path] = stream;
        }

        if (loop)
        {
            if (stream is AudioStreamOggVorbis ogg)
            {
                ogg.Loop = true;
            }
        }

        return stream;
    }

    private static void EnsureBus(string name)
    {
        if (AudioServer.GetBusIndex(name) >= 0)
        {
            return;
        }

        AudioServer.AddBus();
        var index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, MasterBus);
    }

    private static void SetBusVolume(string name, int percent)
    {
        var index = AudioServer.GetBusIndex(name);
        if (index < 0)
        {
            return;
        }

        AudioServer.SetBusVolumeDb(index, (float)SoundSettings.ToDb(percent));
        AudioServer.SetBusMute(index, percent <= 0);
    }

    private void ApplyMasterMute()
    {
        var index = AudioServer.GetBusIndex(MasterBus);
        if (index < 0)
        {
            return;
        }

        AudioServer.SetBusVolumeDb(index, (float)SoundSettings.ToDb(_settings.MasterPercent));
        AudioServer.SetBusMute(index, _settings.MasterPercent <= 0 || (_unfocused && _settings.MuteWhenUnfocused));
    }

    private void HookButtons(Node node)
    {
        HookButton(node);
        foreach (var child in node.GetChildren())
        {
            HookButtons(child);
        }
    }

    private void HookButton(Node node)
    {
        if (node is not BaseButton button || !_hookedButtons.Add(button.GetInstanceId()))
        {
            return;
        }

        button.Pressed += () => Play(SoundEvents.Click, SoundChannel.Interface, null);
    }

    private static float GainToDb(double gain) =>
        gain <= MinGain ? (float)SoundSettings.SilentDb : Mathf.LinearToDb((float)gain);

    /// <summary>
    /// Uma faixa (música ou ambiente) em dois tocadores, com a troca suave
    /// de <see cref="SoundCrossfade"/> entre o que sai e o que entra.
    /// </summary>
    private sealed class Lane
    {
        private readonly AudioStreamPlayer[] _players = new AudioStreamPlayer[2];
        private readonly float _offsetDb;
        private int _active;
        private string? _currentPath;
        private double _elapsed;
        private double _outgoingStart;
        private double _incomingGain;
        private bool _fading;

        public Lane(Node owner, string name, float offsetDb)
        {
            _offsetDb = offsetDb;
            for (var i = 0; i < _players.Length; i++)
            {
                _players[i] = new AudioStreamPlayer { Name = name + i, Bus = MusicBus };
                owner.AddChild(_players[i]);
            }

            _players[0].VolumeDb = GainToDb(0);
            _players[1].VolumeDb = GainToDb(0);
        }

        /// <summary>Troca para o arquivo (nulo = silêncio), com troca suave; o mesmo arquivo não recomeça.</summary>
        public void Change(string? path, AudioStream? stream)
        {
            if (string.Equals(path, _currentPath, StringComparison.Ordinal))
            {
                return;
            }

            // O que tocava (no ganho em que estava) sai; o outro tocador, parado
            // (ou ainda saindo de uma troca anterior), recebe a faixa nova.
            _outgoingStart = _fading ? _incomingGain : (_currentPath is null ? 0 : 1);
            _active = 1 - _active;
            _currentPath = path;
            _elapsed = 0;
            _fading = true;
            _incomingGain = 0;

            var incoming = _players[_active];
            incoming.Stop();
            incoming.Stream = stream;
            incoming.VolumeDb = GainToDb(0) + _offsetDb;
            if (stream is not null)
            {
                incoming.Play();
            }
        }

        /// <summary>Avança a troca suave.</summary>
        public void Step(double delta, double durationSeconds)
        {
            if (!_fading)
            {
                return;
            }

            _elapsed += delta;
            var (outGain, inGain) = SoundCrossfade.Gains(_elapsed, durationSeconds);
            _incomingGain = inGain;
            var outgoing = _players[1 - _active];
            var incoming = _players[_active];
            outgoing.VolumeDb = GainToDb(_outgoingStart * outGain) + _offsetDb;
            incoming.VolumeDb = GainToDb(inGain) + _offsetDb;

            if (inGain >= 1)
            {
                _fading = false;
                outgoing.Stop();
                outgoing.Stream = null;
            }
        }
    }
}
