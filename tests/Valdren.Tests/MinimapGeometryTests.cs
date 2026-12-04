using System.Numerics;
using Valdren.Shared.Appearance;
using Valdren.Shared.Interface;
using Valdren.Shared.World;

namespace Valdren.Tests;

/// <summary>Seta do jogador, pontos do círculo e objetivo mais próximo do minimapa (<see cref="MinimapGeometry"/>, #234).</summary>
public class MinimapGeometryTests
{
    [Theory]
    [InlineData(SpriteFacing.Up, 0f, -3.5f)]
    [InlineData(SpriteFacing.Down, 0f, 3.5f)]
    [InlineData(SpriteFacing.Left, -3.5f, 0f)]
    [InlineData(SpriteFacing.Right, 3.5f, 0f)]
    public void Arrow_TipPointsToTheFacing(SpriteFacing facing, float tipX, float tipY)
    {
        var arrow = MinimapGeometry.Arrow(facing, 7f);

        Assert.Equal(3, arrow.Length);
        Assert.Equal(new Vector2(tipX, tipY), arrow[0]);

        // A base fica do outro lado do centro, na mesma linha.
        var baseMid = (arrow[1] + arrow[2]) / 2f;
        Assert.Equal(-arrow[0], baseMid);
    }

    [Fact]
    public void Arrow_Up_HasTheProvisionalVertices()
    {
        Assert.Equal(
            new[] { new Vector2(0f, -3.5f), new Vector2(3.5f, 3.5f), new Vector2(-3.5f, 3.5f) },
            MinimapGeometry.Arrow(SpriteFacing.Up, 7f));
    }

    [Theory]
    [InlineData(0, 70f, 0f)]
    [InlineData(90, 0f, -70f)]
    [InlineData(180, -70f, 0f)]
    [InlineData(270, 0f, 70f)]
    public void PointOnCircle_CountsCounterClockwiseFromEast_WithYDown(double angle, float x, float y)
    {
        var point = MinimapGeometry.PointOnCircle(angle, 70f);

        Assert.Equal(x, point.X, 3);
        Assert.Equal(y, point.Y, 3);
    }

    [Fact]
    public void PointOnCircle_150And210_AreLeftAboveAndLeftBelow()
    {
        var above = MinimapGeometry.PointOnCircle(150, 70f);
        var below = MinimapGeometry.PointOnCircle(210, 70f);

        Assert.True(above.X < 0 && above.Y < 0);
        Assert.True(below.X < 0 && below.Y > 0);
        Assert.Equal(above.X, below.X, 3);
        Assert.Equal(-above.Y, below.Y, 3);
    }

    [Fact]
    public void NearestAreaCenter_PicksTheClosest()
    {
        TileBounds[] areas = [new(0, 0, 2, 2), new(20, 20, 20, 20), new(9, 9, 11, 11)];

        Assert.Equal(new Vector2(10.5f, 10.5f), MinimapGeometry.NearestAreaCenter(areas, new Vector2(12f, 12f)));
        Assert.Equal(new Vector2(1.5f, 1.5f), MinimapGeometry.NearestAreaCenter(areas, new Vector2(0f, 0f)));
        Assert.Equal(new Vector2(20.5f, 20.5f), MinimapGeometry.NearestAreaCenter(areas, new Vector2(19f, 22f)));
    }

    [Fact]
    public void NearestAreaCenter_TieKeepsTheFirst()
    {
        TileBounds[] areas = [new(10, 0, 10, 0), new(0, 0, 0, 0)];

        Assert.Equal(new Vector2(10.5f, 0.5f), MinimapGeometry.NearestAreaCenter(areas, new Vector2(5.5f, 0.5f)));
    }

    [Fact]
    public void NearestAreaCenter_WithoutAreas_IsNull()
    {
        Assert.Null(MinimapGeometry.NearestAreaCenter([], new Vector2(1f, 1f)));
    }
}
