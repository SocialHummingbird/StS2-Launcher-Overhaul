using System.IO;
using Godot;

namespace STS2Mobile.Launcher.Components;

// Draw behind the panel's content so the illustration never consumes layout space.
internal sealed class LauncherBackdrop
{
    private readonly PanelContainer _panel;
    private readonly LauncherLayoutProfile _profile;
    private readonly Texture2D _spire;
    private readonly GradientTexture2D _shade;
    private readonly GradientTexture2D _fade;
    private bool _visible;
    private bool _wide;

    internal LauncherBackdrop(PanelContainer panel, LauncherLayoutProfile profile)
    {
        _panel = panel;
        _profile = profile;
        _wide = !profile.Compact;
        using var stream = typeof(LauncherBackdrop).Assembly.GetManifestResourceStream("Launcher.Spire");
        using var reader = new BinaryReader(stream);
        using var image = new Image();
        var error = image.LoadPngFromBuffer(reader.ReadBytes((int)stream.Length));
        if (error != Error.Ok)
            GD.PushWarning($"Launcher artwork failed to decode ({error}).");
        else
            _spire = ImageTexture.CreateFromImage(image);
        _shade = Scrim(Vector2.Right, [0, 0.4f, 0.85f], [0.87f, 0.56f, 0.06f]);
        _fade = Scrim(Vector2.Down, [0, 0.12f, 0.32f, 0.68f, 1], [1, 0.23f, 0.25f, 0.77f, 1]);
        panel.Draw += Draw;
        panel.Resized += panel.QueueRedraw;
    }

    private static GradientTexture2D Scrim(Vector2 direction, float[] offsets, float[] opacity)
    {
        var colors = System.Array.ConvertAll(opacity, alpha => new Color(LauncherComponentTheme.PanelBackground, alpha));
        return new GradientTexture2D
        {
            Gradient = new Gradient { Offsets = offsets, Colors = colors },
            FillTo = direction,
            Width = direction == Vector2.Right ? 256 : 1,
            Height = direction == Vector2.Down ? 256 : 1,
        };
    }

    internal void SetWide(bool wide)
    {
        _wide = wide;
        _panel.QueueRedraw();
    }

    internal void SetVisible(bool visible)
    {
        if (_visible == visible)
            return;
        _visible = visible;
        _panel.QueueRedraw();
    }

    private void Draw()
    {
        if (!_visible || _spire == null)
            return;
        var width = _panel.Size.X;
        var height = Mathf.Max(width / 1.5f, (!_wide ? 405 : 660) * _profile.Scale);
        var sourceWidth = _spire.GetHeight() * width / height;
        var source = new Rect2((_spire.GetWidth() - sourceWidth) * 0.53f, 0, sourceWidth, _spire.GetHeight());
        var top = (!_wide ? 48 : 62) * _profile.Scale;
        var rect = new Rect2(0, top, width, Mathf.Min(height, _panel.Size.Y - top));
        if (rect.Size.Y <= 0)
            return;
        source.Size = new Vector2(sourceWidth, source.Size.Y * rect.Size.Y / height);
        _panel.DrawTextureRectRegion(_spire, rect, source);
        _panel.DrawTextureRect(_shade, rect, false);
        _panel.DrawTextureRect(_fade, rect, false);
    }
}
