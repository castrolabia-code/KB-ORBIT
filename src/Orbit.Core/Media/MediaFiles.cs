namespace Orbit.Core.Media;

/// <summary>File types ORBIT accepts as backgrounds. Video is decoded by Windows (Media Foundation).</summary>
public static class MediaFiles
{
    public static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"];
    public static readonly string[] VideoExtensions = [".mp4", ".m4v", ".wmv", ".avi", ".mov", ".webm"];

    public static bool IsVideo(string? path) =>
        !string.IsNullOrWhiteSpace(path) && VideoExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static bool IsImage(string? path) =>
        !string.IsNullOrWhiteSpace(path) && ImageExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase);

    public static string DialogPattern(IEnumerable<string> extensions) => string.Join(";", extensions.Select(e => "*" + e));
}
