using Godot;

namespace STS2Mobile.Launcher.Components;

// Small, consistently weighted interface symbols, rasterized at the device scale.
internal static class LauncherIcons
{
    internal static Texture2D Create(int destination, float scale)
    {
        var path = destination switch
        {
            0 => "<path d='m3 10 9-7 9 7v10H15v-7H9v7H3z'/>",
            1 => "<path d='M7 18H6a4 4 0 0 1-1-8 7 7 0 0 1 13-2 5 5 0 0 1 0 10h-1M12 12v9m-3-3 3 3 3-3'/>",
            2 => "<path d='m3 7 9-4 9 4-9 4zM3 12l9 4 9-4M3 17l9 4 9-4'/>",
            3 => "<rect x='3' y='3' width='7' height='7' rx='2'/><rect x='14' y='3' width='7' height='7' rx='2'/><rect x='3' y='14' width='7' height='7' rx='2'/><path d='M14 17.5h7m-3.5-3.5v7'/>",
            5 => "<path d='M12 2 4 5v6c0 5 4 9 8 11 4-2 8-6 8-11V5z'/><path d='m9 11 2 2 4-5'/>",
            6 => "<path d='M4 4h6a3 3 0 1 1 5 0h5v6a3 3 0 1 1 0 5v5h-6a3 3 0 1 0-5 0H4v-6a3 3 0 1 0 0-5z'/>",
            7 => "<path d='M6 3v18l15-9z' fill='#fff'/>",
            8 => "<path d='M3 10a9 9 0 1 1 2 8M3 4v6h6'/>",
            _ => "<circle cx='12' cy='12' r='9'/><path d='M9 9a3 3 0 0 1 6 0c0 2-3 2-3 5m0 3h.01'/>",
        };
        return Rasterize($"<g fill='none' stroke='#ffffff' stroke-width='1.7' stroke-linecap='round' stroke-linejoin='round'>{path}</g>", 24, scale);
    }

    internal static Texture2D Dropdown(float scale) => Rasterize(
        "<path d='m5 9 7 7 7-7' fill='none' stroke='#bcc9d5' stroke-width='2.5' stroke-linecap='round' stroke-linejoin='round'/>",
        24, scale * 0.8f);

    internal static Texture2D Switch(bool on, float scale)
    {
        var track = on ? "#ffca76" : "#3e4d63";
        var thumb = on ? "#23190d" : "#c6d1df";
        return Rasterize($"<rect width='42' height='24' rx='12' fill='{track}'/><circle cx='{(on ? 30 : 12)}' cy='12' r='8' fill='{thumb}'/>", 42, scale);
    }

    private static Texture2D Rasterize(string content, int width, float scale)
    {
        using var image = new Image();
        image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='{width}' height='24' viewBox='0 0 {width} 24'>{content}</svg>", scale);
        return ImageTexture.CreateFromImage(image);
    }
}
