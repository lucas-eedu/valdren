namespace Valdren.Shared.World;

/// <summary>
/// Resultado da leitura de uma zona do Tiled: a grade com os tiles bloqueados,
/// as saídas para outras zonas, os pontos marcados no mapa e o que o cliente
/// desenha (camadas de tiles e os tilesets usados).
/// </summary>
/// <remarks>
/// A ordem de desenho segue o nome da camada, não a posição no arquivo:
/// <c>chao</c>, <c>chao_2</c>, <c>decoracao</c>, <c>objetos</c> (com
/// ordenação por profundidade junto dos personagens) e <c>acima</c> (sobre os
/// personagens). As três do meio e a última são opcionais.
/// </remarks>
/// <param name="Grid">
/// Grade da zona. O <see cref="TmjZoneReader"/> a preenche só com a camada
/// <c>colisao</c>; <see cref="ZoneCollision.Apply"/> soma os tiles com
/// <c>colide</c> dos tilesets.
/// </param>
/// <param name="Exits">Saídas da camada <c>saidas</c>, na ordem do arquivo.</param>
/// <param name="Points">Pontos da camada <c>pontos</c>, na ordem do arquivo.</param>
/// <param name="Ground">GIDs da camada <c>chao</c>.</param>
/// <param name="Decoration">GIDs da camada <c>decoracao</c>.</param>
/// <param name="Tilesets">Tilesets externos da lista <c>tilesets</c>, na ordem do arquivo; vazia quando o mapa não tem.</param>
/// <param name="IsSafe">
/// Propriedade <c>segura</c> do mapa (tipo <c>bool</c> no Tiled): zona segura,
/// sem combate. Ausente é <c>false</c>.
/// </param>
/// <param name="Ground2">GIDs da camada opcional <c>chao_2</c>; <c>null</c> se o mapa não a tem.</param>
/// <param name="Objects">GIDs da camada opcional <c>objetos</c>; <c>null</c> se o mapa não a tem.</param>
/// <param name="Above">GIDs da camada opcional <c>acima</c>; <c>null</c> se o mapa não a tem.</param>
/// <param name="AmbientLight">
/// Propriedade <c>luz_ambiente</c> do mapa (tipo <c>color</c> no Tiled): a cor
/// que multiplica o mundo no cliente. <c>null</c> quando ausente ou vazia: luz
/// de dia, sem escurecimento. O servidor não a usa.
/// </param>
/// <param name="Lights">
/// Pontos <c>tipo = luz</c> da camada <c>pontos</c>, na ordem do arquivo;
/// <c>null</c> é lista vazia (ver <see cref="LightPoints"/>). Esses pontos não
/// entram em <see cref="Points"/>. As luzes dos tiles com <c>luz</c> ficam de
/// fora: quem as junta é <see cref="ZoneLights.Collect"/>.
/// </param>
/// <param name="PartyBonus">
/// Bônus de grupo da zona (propriedades <c>bonus_grupo_xp</c> e
/// <c>bonus_grupo_loot</c> do mapa, tipo <c>int</c>, de 0 a 500); ausentes
/// são 0. Só vale com 2 ou mais elegíveis no abate (ver <c>docs/tecnico/grupo.md</c>).
/// </param>
public sealed record ZoneMap(
    ZoneGrid Grid,
    IReadOnlyList<ZoneExit> Exits,
    IReadOnlyList<ZonePoint> Points,
    ZoneTileLayer Ground,
    ZoneTileLayer Decoration,
    IReadOnlyList<ZoneTilesetRef> Tilesets,
    bool IsSafe = false,
    ZoneTileLayer? Ground2 = null,
    ZoneTileLayer? Objects = null,
    ZoneTileLayer? Above = null,
    ZoneColor? AmbientLight = null,
    IReadOnlyList<ZoneLight>? Lights = null,
    ZonePartyBonus PartyBonus = default)
{
    private static readonly IReadOnlyList<ZoneLight> NoLights = Array.Empty<ZoneLight>();

    /// <summary>Pontos <c>tipo = luz</c> do mapa (<see cref="Lights"/>), vazia em vez de <c>null</c>.</summary>
    public IReadOnlyList<ZoneLight> LightPoints => Lights ?? NoLights;

    /// <summary>
    /// Camadas de desenho presentes, com o nome, na ordem de desenho
    /// (<c>chao</c>, <c>chao_2</c>, <c>decoracao</c>, <c>objetos</c>, <c>acima</c>).
    /// </summary>
    public IEnumerable<(string Name, ZoneTileLayer Layer)> DrawLayers()
    {
        yield return (TmjZoneReader.GroundLayer, Ground);
        if (Ground2 is not null)
        {
            yield return (TmjZoneReader.Ground2Layer, Ground2);
        }

        yield return (TmjZoneReader.DecorationLayer, Decoration);
        if (Objects is not null)
        {
            yield return (TmjZoneReader.ObjectsLayer, Objects);
        }

        if (Above is not null)
        {
            yield return (TmjZoneReader.AboveLayer, Above);
        }
    }
}

/// <summary>
/// Bônus de grupo de uma zona, em pontos percentuais (ver
/// <c>docs/tecnico/grupo.md</c>). Só vale com 2 ou mais elegíveis no abate;
/// o padrão (<c>default</c>) é sem bônus.
/// </summary>
/// <param name="ExperiencePercent">
/// Pontos percentuais somados ao bônus por membro na experiência total do
/// abate em grupo (propriedade <c>bonus_grupo_xp</c>).
/// </param>
/// <param name="LootPercent">
/// Aumento percentual da chance de cada <c>drops</c> do monstro em grupo
/// (propriedade <c>bonus_grupo_loot</c>).
/// </param>
public readonly record struct ZonePartyBonus(int ExperiencePercent, int LootPercent)
{
    /// <summary>Menor valor aceito em cada bônus.</summary>
    public const int MinPercent = 0;

    /// <summary>Maior valor aceito em cada bônus (limite contra erro de digitação).</summary>
    public const int MaxPercent = 500;
}
