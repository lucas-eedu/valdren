namespace Valdren.Shared.Data;

/// <summary>
/// Um nível da curva de experiência, lido de <c>data/levels.json</c>. Os
/// valores são provisórios (ver
/// <c>docs/design/2026-12-02-valores-provisorios-progressao.md</c>).
/// </summary>
/// <param name="Id">Id fixo, sempre <c>nivel-&lt;Level&gt;</c> (por exemplo <c>nivel-1</c>).</param>
/// <param name="Level">Nível, de 1 a 30.</param>
/// <param name="ExperienceToNext">
/// Experiência para ir deste nível ao seguinte; pelo menos 1 do 1 ao 29 e 0
/// no 30 (teto: a experiência para de subir).
/// </param>
/// <param name="DeathLossPercent">
/// Porcentagem de <paramref name="ExperienceToNext"/> perdida ao morrer neste
/// nível (0 a 100), sem ficar negativa nem cair de nível.
/// </param>
public sealed record LevelData(string Id, int Level, int ExperienceToNext, int DeathLossPercent);
