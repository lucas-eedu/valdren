namespace Valdren.Shared.World;

/// <summary>
/// Cores de reserva do minimapa, em RGBA empacotado (<c>0xRRGGBBAA</c>), e o
/// fator de escurecimento dos tiles bloqueados (ver <see cref="MinimapTerrain"/>).
/// </summary>
/// <param name="Free">Tile livre sem cor de camada.</param>
/// <param name="Blocked">Tile bloqueado sem cor de camada.</param>
/// <param name="Exit">Tile de saída (vence tudo).</param>
/// <param name="BlockedShade">Fator (0 a 1) que multiplica R, G e B de um tile bloqueado com cor de camada.</param>
public readonly record struct MinimapPalette(uint Free, uint Blocked, uint Exit, float BlockedShade);
