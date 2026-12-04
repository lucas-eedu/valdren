using Valdren.Shared.Messages;

namespace Valdren.Shared.Audio;

/// <summary>
/// Separa o estado inicial de uma entidade que entra na vista de um evento
/// de verdade (#273). O servidor manda, a quem passa a ver um jogador já
/// morto, o <see cref="EntitySpawned"/> dele seguido (depois do
/// <see cref="EntityAppearance"/>, do <see cref="ShopSign"/> e do
/// <see cref="EntityPvpStatus"/> da mesma entidade) de um
/// <see cref="EntityDied"/>. Esse <see cref="EntityDied"/> é estado, não
/// morte, e não deve tocar som. Qualquer outra mensagem no meio encerra o
/// pacote da entrada na vista.
/// </summary>
public sealed class SoundSnapshotTracker
{
    // Entidade do último EntitySpawned cujo pacote de entrada na vista ainda não acabou.
    private int? _spawnedId;

    /// <summary>
    /// Observa a mensagem, na ordem de chegada, e diz se ela é estado inicial
    /// de uma entidade que acabou de entrar na vista.
    /// </summary>
    /// <param name="message">A mensagem do servidor.</param>
    public bool Observe(IServerMessage message)
    {
        switch (message)
        {
            case EntitySpawned spawned:
                _spawnedId = spawned.EntityId;
                return true;
            case EntityAppearance appearance when appearance.EntityId == _spawnedId:
            case ShopSign sign when sign.EntityId == _spawnedId:
            case EntityPvpStatus pvp when pvp.EntityId == _spawnedId:
                return true;
            case EntityDied died when died.EntityId == _spawnedId:
                _spawnedId = null;
                return true;
            default:
                _spawnedId = null;
                return false;
        }
    }
}
