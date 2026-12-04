namespace Valdren.Shared.Shops;

/// <summary>
/// Tipo de loja de jogador (ver <c>docs/tecnico/2026-12-04-lojas-de-jogador.md</c>).
/// </summary>
public enum PlayerShopKind : byte
{
    /// <summary>Tipo não especificado (inválido na abertura; placa desligada).</summary>
    Unknown = 0,

    /// <summary>Loja de venda: o dono oferece itens e recebe ouro.</summary>
    Sell = 1,

    /// <summary>Loja de compra: o dono pede itens e paga em ouro.</summary>
    Buy = 2,
}
