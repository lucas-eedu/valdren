using System.Diagnostics.CodeAnalysis;
using Valdren.Server.Characters;
using Valdren.Server.Trades;
using Valdren.Shared.Shops;

namespace Valdren.Server.Shops;

/// <summary>
/// A consulta do <see cref="PlayerShopManager"/> ao mundo (ver
/// <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>): o jogador em jogo da
/// sessão (o mesmo <see cref="TraderInfo"/> da troca: nome, entidade,
/// personagem, inventário, zona, tile, morto e em combate), se a zona da
/// sessão é segura, a cópia de salvamento e a placa da loja sobre o
/// personagem. A loja é achada pelo id da entidade do dono, que é único no
/// servidor, então a consulta não precisa achar jogador por entidade.
/// </summary>
/// <remarks>Uso exclusivo da thread do ciclo.</remarks>
public interface IShopDirectory
{
    /// <summary>Lê o jogador em jogo da sessão.</summary>
    /// <returns><c>false</c> se a sessão não tem personagem em jogo numa zona.</returns>
    bool TryGetPlayer(long sessionId, [NotNullWhen(true)] out TraderInfo? info);

    /// <summary>Diz se a zona em que a sessão está é segura (sem ataques).</summary>
    bool IsInSafeZone(long sessionId);

    /// <summary>
    /// Tira a cópia de salvamento da sessão, a mesma do salvamento comum.
    /// </summary>
    /// <returns><c>null</c> se a sessão não tem personagem em jogo numa zona.</returns>
    CharacterSnapshot? Snapshot(long sessionId);

    /// <summary>
    /// Liga (título não vazio) ou desliga (título vazio) a placa de loja sobre
    /// o personagem da sessão; quem vê o tile recebe o <c>ShopSign</c>.
    /// </summary>
    void SetShopSign(long sessionId, PlayerShopKind kind, string title);
}
