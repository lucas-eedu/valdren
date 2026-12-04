using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Valdren.Launcher;

/// <summary>
/// Moldura 9-slice com uma textura de pixel art: os cantos ficam no tamanho
/// original, as bordas e o miolo esticam, tudo com interpolação nearest
/// (sem borrar). As margens vêm de <c>docs/arte/interface.md</c>.
/// </summary>
public sealed class NineSlice : Decorator
{
    /// <summary>Endereço <c>avares://</c> da textura.</summary>
    public static readonly StyledProperty<string?> TextureProperty =
        AvaloniaProperty.Register<NineSlice, string?>(nameof(Texture));

    /// <summary>Margens do 9-slice, em pixels da textura.</summary>
    public static readonly StyledProperty<Thickness> SliceProperty =
        AvaloniaProperty.Register<NineSlice, Thickness>(nameof(Slice));

    private static readonly Dictionary<string, Bitmap> Cache = new(StringComparer.Ordinal);

    static NineSlice()
    {
        AffectsRender<NineSlice>(TextureProperty, SliceProperty);
    }

    /// <summary>Endereço <c>avares://</c> da textura.</summary>
    public string? Texture
    {
        get => GetValue(TextureProperty);
        set => SetValue(TextureProperty, value);
    }

    /// <summary>Margens do 9-slice, em pixels da textura.</summary>
    public Thickness Slice
    {
        get => GetValue(SliceProperty);
        set => SetValue(SliceProperty, value);
    }

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var texture = Texture;
        if (string.IsNullOrEmpty(texture))
        {
            return;
        }

        var bitmap = Load(texture);
        var size = bitmap.Size;
        var bounds = new Rect(Bounds.Size);
        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        var slice = Slice;
        var left = Math.Min(slice.Left, bounds.Width / 2);
        var right = Math.Min(slice.Right, bounds.Width / 2);
        var top = Math.Min(slice.Top, bounds.Height / 2);
        var bottom = Math.Min(slice.Bottom, bounds.Height / 2);

        double[] sourceX = [0, slice.Left, size.Width - slice.Right, size.Width];
        double[] sourceY = [0, slice.Top, size.Height - slice.Bottom, size.Height];
        double[] targetX = [0, left, bounds.Width - right, bounds.Width];
        double[] targetY = [0, top, bounds.Height - bottom, bounds.Height];

        using (context.PushRenderOptions(new RenderOptions { BitmapInterpolationMode = BitmapInterpolationMode.None }))
        {
            for (var row = 0; row < 3; row++)
            {
                for (var column = 0; column < 3; column++)
                {
                    var source = new Rect(
                        new Point(sourceX[column], sourceY[row]),
                        new Point(sourceX[column + 1], sourceY[row + 1]));
                    var target = new Rect(
                        new Point(targetX[column], targetY[row]),
                        new Point(targetX[column + 1], targetY[row + 1]));
                    if (source.Width > 0 && source.Height > 0 && target.Width > 0 && target.Height > 0)
                    {
                        context.DrawImage(bitmap, source, target);
                    }
                }
            }
        }
    }

    private static Bitmap Load(string texture)
    {
        if (!Cache.TryGetValue(texture, out var bitmap))
        {
            using var stream = AssetLoader.Open(new Uri(texture));
            bitmap = new Bitmap(stream);
            Cache[texture] = bitmap;
        }

        return bitmap;
    }
}
