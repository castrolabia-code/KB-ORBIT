using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Orbit.Windows;

/// <summary>
/// Shell icons at 48 px (SHIL_EXTRALARGE) or 256 px (SHIL_JUMBO), converted once and cached.
/// Cached BitmapSources are frozen so they are shared across threads and never leak HICONs.
/// </summary>
public static class IconProvider
{
    private const int SHIL_EXTRALARGE = 2;
    private const int SHIL_JUMBO = 4;
    private static Guid IID_IImageList = new("46EB5926-582E-4017-9FDF-E8998DAA0950");
    private static readonly Dictionary<string, ImageSource?> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object Gate = new();
    private const int MaxEntries = 1500;

    public static ImageSource? Get(string path, bool large = false)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        var key = (large ? "L|" : "S|") + path;
        lock (Gate)
        {
            if (Cache.TryGetValue(key, out var hit)) return hit;
        }
        var img = Load(path, large);
        lock (Gate)
        {
            if (Cache.Count > MaxEntries) Cache.Clear();
            Cache[key] = img;
        }
        return img;
    }

    public static void Clear()
    {
        lock (Gate) Cache.Clear();
    }

    private static ImageSource? Load(string path, bool large)
    {
        try
        {
            var ext = Path.GetExtension(path).ToLowerInvariant();
            if (ext is ".png" or ".ico" or ".jpg" && File.Exists(path) && new FileInfo(path).Length < 2_000_000)
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = large ? 128 : 64;
                bmp.UriSource = new Uri(path);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }

            var info = new Native.SHFILEINFO();
            var exists = File.Exists(path) || Directory.Exists(path);
            var flags = Native.SHGFI_SYSICONINDEX | (exists ? 0 : Native.SHGFI_USEFILEATTRIBUTES);
            if (Native.SHGetFileInfo(path, 0x80, ref info, (uint)System.Runtime.InteropServices.Marshal.SizeOf<Native.SHFILEINFO>(), flags) == IntPtr.Zero)
            {
                return null;
            }
            if (Native.SHGetImageList(large ? SHIL_JUMBO : SHIL_EXTRALARGE, ref IID_IImageList, out var himl) != 0 || himl == IntPtr.Zero)
            {
                return null;
            }
            var hIcon = Native.ImageList_GetIcon(himl, info.iIcon, 0x1 /* ILD_TRANSPARENT */);
            if (hIcon == IntPtr.Zero)
            {
                return null;
            }
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            finally
            {
                Native.DestroyIcon(hIcon);
            }
        }
        catch (Exception)
        {
            return null;
        }
    }
}
