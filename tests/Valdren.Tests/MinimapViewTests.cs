using System.Numerics;
using Valdren.Shared.Interface;

namespace Valdren.Tests;

/// <summary>Zoom, deslocamento e conversão entre tile e ponto do minimapa redondo (<see cref="MinimapView"/>, #234).</summary>
public class MinimapViewTests
{
    [Fact]
    public void ZoomLevels_AreOneTwoAndFour_WithTwoAsDefault()
    {
        var view = new MinimapView();

        Assert.Equal(new[] { 1, 2, 4 }, MinimapView.ZoomLevels);
        Assert.Equal(2, view.PixelsPerTile);
        Assert.True(view.CanZoomIn);
        Assert.True(view.CanZoomOut);
    }

    [Fact]
    public void Zoom_StopsAtTheEnds()
    {
        var view = new MinimapView();

        Assert.True(view.ZoomIn());
        Assert.Equal(4, view.PixelsPerTile);
        Assert.False(view.CanZoomIn);
        Assert.False(view.ZoomIn());
        Assert.Equal(4, view.PixelsPerTile);

        Assert.True(view.ZoomOut());
        Assert.True(view.ZoomOut());
        Assert.Equal(1, view.PixelsPerTile);
        Assert.False(view.CanZoomOut);
        Assert.False(view.ZoomOut());
        Assert.Equal(1, view.PixelsPerTile);
    }

    [Fact]
    public void Pan_MovesTheViewAgainstTheMouse_DividedByTheZoom()
    {
        var view = new MinimapView();

        // Zoom 2: arrastar 10 px para a direita mostra 5 tiles à esquerda.
        view.Pan(10f, -4f);

        Assert.Equal(new Vector2(-5f, 2f), view.Offset);
        Assert.Equal(new Vector2(45f, 52f), view.ViewCenter(new Vector2(50f, 50f), 100, 100));
    }

    [Fact]
    public void Center_ResetsTheOffset()
    {
        var view = new MinimapView();
        view.Pan(30f, 30f);

        view.Center();

        Assert.Equal(Vector2.Zero, view.Offset);
        Assert.Equal(new Vector2(10.5f, 20.5f), view.ViewCenter(new Vector2(10.5f, 20.5f), 96, 96));
    }

    [Fact]
    public void ViewCenter_IsClampedToTheZone()
    {
        var view = new MinimapView();
        view.Pan(-1000f, 1000f);

        Assert.Equal(new Vector2(96f, 0f), view.ViewCenter(new Vector2(10f, 10f), 96, 80));
    }

    [Fact]
    public void ClampOffset_KeepsTheDragFromPilingUpPastTheEdge()
    {
        var view = new MinimapView();
        view.Pan(1000f, 0f);

        view.ClampOffset(new Vector2(10f, 10f), 96, 96);

        Assert.Equal(new Vector2(-10f, 0f), view.Offset);
    }

    [Fact]
    public void ToView_UsesTheTileCenterAndTheZoom()
    {
        var view = new MinimapView();
        var center = new Vector2(10f, 10f);

        Assert.Equal(new Vector2(1f, 1f), view.ToView(10, 10, center));
        Assert.Equal(new Vector2(-9f, 5f), view.ToView(5, 12, center));
        Assert.Equal(new Vector2(4f, -2f), view.ToView(new Vector2(12f, 9f), center));
    }

    [Fact]
    public void FromView_ReturnsTheTileUnderThePoint()
    {
        var view = new MinimapView();
        var center = new Vector2(10f, 10f);

        Assert.Equal((10, 10), view.FromView(new Vector2(1f, 1f), center, 64f, 96, 96));
        Assert.Equal((5, 12), view.FromView(new Vector2(-9f, 5f), center, 64f, 96, 96));
    }

    [Fact]
    public void FromView_OutsideTheCircleOrTheZone_IsNull()
    {
        var view = new MinimapView();

        Assert.Null(view.FromView(new Vector2(60f, 30f), new Vector2(50f, 50f), 64f, 96, 96));
        Assert.Null(view.FromView(new Vector2(-30f, 0f), new Vector2(10f, 10f), 64f, 96, 96));
    }

    [Fact]
    public void IsInside_CountsTheEdge()
    {
        Assert.True(MinimapView.IsInside(new Vector2(64f, 0f), 64f));
        Assert.True(MinimapView.IsInside(new Vector2(30f, 30f), 64f));
        Assert.False(MinimapView.IsInside(new Vector2(46f, 46f), 64f));
    }

    [Fact]
    public void ClampToCircle_BringsOutsidePointsToTheEdge()
    {
        Assert.Equal(new Vector2(3f, 4f), MinimapView.ClampToCircle(new Vector2(3f, 4f), 10f));

        var clamped = MinimapView.ClampToCircle(new Vector2(30f, 40f), 10f);

        Assert.Equal(6f, clamped.X, 4);
        Assert.Equal(8f, clamped.Y, 4);
    }

    [Fact]
    public void IsDrag_StartsAtThreePixels()
    {
        Assert.False(MinimapView.IsDrag(new Vector2(2f, 2f)));
        Assert.True(MinimapView.IsDrag(new Vector2(3f, 0f)));
        Assert.True(MinimapView.IsDrag(new Vector2(-2f, -3f)));
    }
}
