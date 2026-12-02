using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Valdren.Server.Persistence;
using Valdren.Shared;
using Valdren.Shared.Data;
using Valdren.Shared.Items;
using Valdren.Shared.Messages;
using Valdren.Shared.Stats;

namespace Valdren.Server.Characters;

/// <summary>
/// Regras dos personagens: listar, criar e carregar para entrar no mundo.
/// Assíncrono e nunca chamado na thread do ciclo.
/// </summary>
/// <remarks>
/// O limite por conta é conferido por contagem antes de inserir. Não há
/// corrida dentro da mesma conta: a conta só tem uma sessão por vez (o
/// <c>HandshakeGate</c> reserva a conta) e a sessão só tem um pedido de
/// personagem em curso. A corrida de nome entre contas diferentes é decidida
/// pelo índice único do banco. Falha do banco vira <see cref="RejectReason.Unknown"/>,
/// com log sem a string de conexão.
/// </remarks>
public sealed class CharacterService
{
    /// <summary>Nível de todo personagem novo.</summary>
    public const int StartLevel = 1;

    /// <summary>Experiência de todo personagem novo.</summary>
    public const long StartExperience = 0;

    private readonly ICharacterRepository _repository;
    private readonly CharacterSaver _saver;
    private readonly GameData _gameData;
    private readonly string _birthZoneId;
    private readonly int _birthX;
    private readonly int _birthY;
    private readonly TextWriter _log;
    private readonly Func<DateTimeOffset> _utcNow;

    /// <summary>Cria o serviço.</summary>
    /// <param name="repository">Repositório dos personagens.</param>
    /// <param name="saver">Gravador do ciclo: a entrada espera as gravações pendentes do personagem.</param>
    /// <param name="gameData">Dados do jogo: as classes aceitas vêm de <c>data/classes.json</c>.</param>
    /// <param name="birthZoneId">Zona em que o personagem novo nasce.</param>
    /// <param name="birthX">Coluna do tile de nascimento (o ponto de entrada da zona).</param>
    /// <param name="birthY">Fileira do tile de nascimento.</param>
    /// <param name="log">Onde registrar falhas do banco.</param>
    /// <param name="utcNow">Relógio de parede; padrão <see cref="DateTimeOffset.UtcNow"/>.</param>
    public CharacterService(
        ICharacterRepository repository,
        CharacterSaver saver,
        GameData gameData,
        string birthZoneId,
        int birthX,
        int birthY,
        TextWriter log,
        Func<DateTimeOffset>? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(saver);
        ArgumentNullException.ThrowIfNull(gameData);
        ArgumentException.ThrowIfNullOrEmpty(birthZoneId);
        ArgumentNullException.ThrowIfNull(log);

        _repository = repository;
        _saver = saver;
        _gameData = gameData;
        _birthZoneId = birthZoneId;
        _birthX = birthX;
        _birthY = birthY;
        _log = log;
        _utcNow = utcNow ?? (() => DateTimeOffset.UtcNow);
    }

    /// <summary>Lista os personagens da conta (só dela), na ordem de criação.</summary>
    public async Task<CharacterOutcome> ListAsync(long accountId, CancellationToken cancellationToken = default)
    {
        try
        {
            var characters = await _repository.ListByAccountAsync(accountId, cancellationToken);
            return CharacterOutcome.Listed(
                characters.Select(c => new CharacterSummary(c.Name, c.ClassId, c.Level, c.ZoneId)).ToArray());
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("listar personagens", ex);
            return CharacterOutcome.Failed(CharacterRequestKind.List, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Cria o personagem na conta, com nível 1 e experiência 0, no ponto de
    /// nascimento. Recusas: <see cref="RejectReason.InvalidName"/>,
    /// <see cref="RejectReason.InvalidClass"/>,
    /// <see cref="RejectReason.CharacterLimitReached"/> e
    /// <see cref="RejectReason.NameInUse"/> (nome de qualquer conta, sem
    /// diferença de caixa).
    /// </summary>
    public async Task<CharacterOutcome> CreateAsync(
        long accountId, string? name, string? classId, CancellationToken cancellationToken = default)
    {
        const CharacterRequestKind kind = CharacterRequestKind.Create;

        if (!CharacterNameRules.IsValid(name))
        {
            return CharacterOutcome.Failed(kind, RejectReason.InvalidName);
        }

        // Só ids de data/classes.json, com comparação exata: DK, vazio e nulo são inválidos.
        if (!_gameData.TryGetClass(classId, out var cls))
        {
            return CharacterOutcome.Failed(kind, RejectReason.InvalidClass);
        }

        try
        {
            if (await _repository.CountByAccountAsync(accountId, cancellationToken) >= CharacterNameRules.MaxCharactersPerAccount)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterLimitReached);
            }

            // Nasce cheio: vida e mana máximas do nível 1 da classe, gravadas explicitamente.
            var stats = StatCalculator.Compute(cls, StartLevel);

            var now = _utcNow();
            var character = new Character
            {
                AccountId = accountId,
                Name = name!,
                NormalizedName = CharacterNameRules.Normalize(name!),
                ClassId = classId!,
                Level = StartLevel,
                Experience = StartExperience,
                ZoneId = _birthZoneId,
                X = _birthX,
                Y = _birthY,
                CurrentHp = stats.MaxHp,
                CurrentMp = stats.MaxMp,
                CreatedAt = now,
                LastSeenAt = now,
            };

            return await _repository.TryAddAsync(character, cancellationToken)
                ? CharacterOutcome.Created()
                : CharacterOutcome.Failed(kind, RejectReason.NameInUse);
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("criar personagem", ex);
            return CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }
    }

    /// <summary>
    /// Carrega o personagem da conta para entrar no mundo. Antes de ler a
    /// posição e o inventário, espera as gravações pendentes dele (sair e
    /// entrar logo em seguida nunca lê estado velho) e marca o último acesso.
    /// Nome fora das regras, inexistente ou de outra conta:
    /// <see cref="RejectReason.CharacterNotFound"/>. Classe, nível ou
    /// inventário salvo inválidos: <see cref="RejectReason.Unknown"/>, com log.
    /// </summary>
    public async Task<CharacterOutcome> EnterAsync(long accountId, string? name, CancellationToken cancellationToken = default)
    {
        const CharacterRequestKind kind = CharacterRequestKind.Enter;

        if (!CharacterNameRules.IsValid(name))
        {
            return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
        }

        var normalized = CharacterNameRules.Normalize(name!);
        try
        {
            var found = await _repository.FindByAccountAndNormalizedNameAsync(accountId, normalized, cancellationToken);
            if (found is null)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            await _saver.WaitForAsync(found.Id, cancellationToken);

            var fresh = await _repository.FindByAccountAndNormalizedNameAsync(accountId, normalized, cancellationToken);
            if (fresh is null)
            {
                return CharacterOutcome.Failed(kind, RejectReason.CharacterNotFound);
            }

            // Sem a classe em data/ ou com nível fora da base, os atributos não
            // têm como ser calculados: recusa sem motivo novo, com log.
            if (!_gameData.IsClass(fresh.ClassId) || !StatCalculator.IsValidLevel(fresh.Level))
            {
                await _log.WriteLineAsync(
                    $"Entrada recusada do personagem {fresh.Id}: classe '{fresh.ClassId}' ou nível {fresh.Level} inválidos.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            // Inventário lido depois das gravações pendentes, como a posição.
            // Entrada inválida recusa a entrada: descartar o item em silêncio
            // faria a próxima gravação apagá-lo do banco.
            var inventory = await _repository.LoadInventoryAsync(fresh.Id, cancellationToken);
            if (!Inventory.TryFromEntries(inventory, _gameData, out _, out var problem))
            {
                await _log.WriteLineAsync($"Entrada recusada do personagem {fresh.Id}: inventário inválido: {problem}.");
                return CharacterOutcome.Failed(kind, RejectReason.Unknown);
            }

            await _repository.MarkLastSeenAsync(fresh.Id, _utcNow(), cancellationToken);

            return CharacterOutcome.Entered(new LoadedCharacter(
                fresh.Id,
                fresh.Name,
                fresh.ClassId,
                fresh.Level,
                fresh.Experience,
                fresh.ZoneId,
                fresh.X,
                fresh.Y,
                fresh.CurrentHp,
                fresh.CurrentMp,
                inventory.ToArray()));
        }
        catch (Exception ex) when (IsDatabaseFailure(ex))
        {
            await LogFailureAsync("carregar personagem", ex);
            return CharacterOutcome.Failed(kind, RejectReason.Unknown);
        }
    }

    private static bool IsDatabaseFailure(Exception ex) =>
        ex is DbException or DbUpdateException or InvalidOperationException or TimeoutException;

    private Task LogFailureAsync(string action, Exception ex) =>
        // Tipo e mensagem do erro: as do Npgsql e do EF Core não trazem a senha da conexão.
        _log.WriteLineAsync($"Falha no banco ao {action}: {ex.GetType().Name}: {ex.Message}");
}
