using Valdren.ZoneGen;

namespace Valdren.Tests;

/// <summary>
/// Testes unitários de <see cref="Transitions.RoleOf"/> com máscaras pequenas
/// montadas à mão. Os papéis esperados foram conferidos à mão pelos 8 vizinhos
/// de cada célula (não calculados pelo próprio código). Fora do mapa conta como
/// dentro do terreno, por isso as formas ficam com margem vazia em volta, salvo
/// nos casos que testam justamente a borda do mapa.
/// </summary>
public sealed class ZoneGenTransitionsTests
{
    private static Mask Filled(int width, int height, params (int X0, int Y0, int X1, int Y1)[] rects)
    {
        var mask = new Mask(width, height);
        foreach (var (x0, y0, x1, y1) in rects)
        {
            for (var y = y0; y <= y1; y++)
            {
                for (var x = x0; x <= x1; x++)
                {
                    mask[x, y] = true;
                }
            }
        }

        return mask;
    }

    // Quadrado 4×4 em (2, 2)-(5, 5) numa máscara 8×8.
    [Theory]
    [InlineData(2, 2, TileRole.CornerTopLeft)]
    [InlineData(5, 2, TileRole.CornerTopRight)]
    [InlineData(2, 5, TileRole.CornerBottomLeft)]
    [InlineData(5, 5, TileRole.CornerBottomRight)]
    [InlineData(3, 2, TileRole.EdgeTop)]
    [InlineData(4, 2, TileRole.EdgeTop)]
    [InlineData(3, 5, TileRole.EdgeBottom)]
    [InlineData(2, 3, TileRole.EdgeLeft)]
    [InlineData(5, 3, TileRole.EdgeRight)]
    [InlineData(3, 3, TileRole.Center)]
    [InlineData(4, 4, TileRole.Center)]
    public void Quadrado_4x4_tem_cantos_bordas_e_miolo(int x, int y, TileRole expected)
    {
        var mask = Filled(8, 8, (2, 2, 5, 5));

        Assert.Equal(expected, Transitions.RoleOf(mask, x, y));
    }

    // L numa máscara 8×8: barra vertical em x 1-2, y 1-4; barra horizontal em x 3-6, y 3-4.
    [Theory]
    [InlineData(2, 3, TileRole.InnerMissingTopRight)]
    [InlineData(2, 2, TileRole.EdgeRight)]
    [InlineData(1, 1, TileRole.CornerTopLeft)]
    [InlineData(2, 1, TileRole.CornerTopRight)]
    [InlineData(1, 2, TileRole.EdgeLeft)]
    [InlineData(1, 3, TileRole.EdgeLeft)]
    [InlineData(1, 4, TileRole.CornerBottomLeft)]
    [InlineData(2, 4, TileRole.EdgeBottom)]
    [InlineData(3, 3, TileRole.EdgeTop)]
    [InlineData(4, 3, TileRole.EdgeTop)]
    [InlineData(4, 4, TileRole.EdgeBottom)]
    [InlineData(6, 3, TileRole.CornerTopRight)]
    [InlineData(6, 4, TileRole.CornerBottomRight)]
    public void L_tem_canto_de_dentro_e_bordas(int x, int y, TileRole expected)
    {
        var mask = Filled(8, 8, (1, 1, 2, 4), (3, 3, 6, 4));

        Assert.Equal(expected, Transitions.RoleOf(mask, x, y));
    }

    [Fact]
    public void Faixa_horizontal_de_1_tile_nao_tem_peca()
    {
        var mask = Filled(8, 8, (1, 3, 6, 3));

        for (var x = 1; x <= 6; x++)
        {
            Assert.Equal(TileRole.None, Transitions.RoleOf(mask, x, 3));
        }
    }

    [Fact]
    public void Faixa_vertical_de_1_tile_nao_tem_peca()
    {
        var mask = Filled(8, 8, (3, 1, 3, 6));

        for (var y = 1; y <= 6; y++)
        {
            Assert.Equal(TileRole.None, Transitions.RoleOf(mask, 3, y));
        }
    }

    [Fact]
    public void Mascara_toda_marcada_e_miolo_porque_fora_do_mapa_conta_como_dentro()
    {
        var mask = Filled(4, 4, (0, 0, 3, 3));

        for (var y = 0; y < 4; y++)
        {
            for (var x = 0; x < 4; x++)
            {
                Assert.Equal(TileRole.Center, Transitions.RoleOf(mask, x, y));
            }
        }
    }

    // Faixa encostada no topo do mapa (y 0-2 em toda a largura de uma 6×6):
    // a borda do mapa não vira borda do terreno; só o lado de baixo vira.
    [Theory]
    [InlineData(0, 0, TileRole.Center)]
    [InlineData(5, 0, TileRole.Center)]
    [InlineData(2, 1, TileRole.Center)]
    [InlineData(0, 2, TileRole.EdgeBottom)]
    [InlineData(2, 2, TileRole.EdgeBottom)]
    [InlineData(5, 2, TileRole.EdgeBottom)]
    public void Forma_encostada_na_borda_do_mapa_nao_tem_borda_ali(int x, int y, TileRole expected)
    {
        var mask = Filled(6, 6, (0, 0, 5, 2));

        Assert.Equal(expected, Transitions.RoleOf(mask, x, y));
    }

    // Grama por cima de um piso 2×2 em (2-3, 2-3) numa 6×6 (#225): a regra
    // da Vila (cantos, bordas, depois internos pela diagonal).
    [Theory]
    [InlineData(2, 1, TileRole.EdgeBottom)]
    [InlineData(2, 4, TileRole.EdgeTop)]
    [InlineData(1, 2, TileRole.EdgeRight)]
    [InlineData(4, 3, TileRole.EdgeLeft)]
    [InlineData(1, 1, TileRole.InnerMissingBottomRight)]
    [InlineData(4, 1, TileRole.InnerMissingBottomLeft)]
    [InlineData(1, 4, TileRole.InnerMissingTopRight)]
    [InlineData(4, 4, TileRole.InnerMissingTopLeft)]
    [InlineData(0, 0, TileRole.None)]
    public void Grama_por_cima_de_um_piso_usa_borda_e_interno(int x, int y, TileRole expected)
    {
        var floor = Filled(6, 6, (2, 2, 3, 3));

        Assert.Equal(expected, Transitions.GrassOverRole((px, py) => floor[px, py], x, y));
    }

    // Grama entre dois pisos que se encontram em L: canto.
    [Fact]
    public void Grama_com_piso_ao_norte_e_a_oeste_vira_canto_superior_esquerdo()
    {
        var floor = Filled(6, 6, (0, 0, 5, 0));
        floor[0, 1] = true;

        Assert.Equal(TileRole.CornerTopLeft, Transitions.GrassOverRole((px, py) => floor[px, py], 1, 1));
    }
}
