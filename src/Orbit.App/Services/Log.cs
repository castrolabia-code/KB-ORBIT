using System.Text;

namespace Orbit.App.Services;

/// <summary>Small local log (rotated at 512 KB). Contains no file names from the user's content beyond launch errors.</summary>
public static class Log
{
    private static string? _file;
    private static readonly object Gate = new();

    public static void Init(string dir)
    {
        Directory.CreateDirectory(dir);
        _file = Path.Combine(dir, "orbit.log");
        try
        {
            if (File.Exists(_file) && new FileInfo(_file).Length > 512 * 1024)
            {
                File.Move(_file, _file + ".1", overwrite: true);
            }
        }
        catch (IOException) { }
    }

    public static void Info(string msg) => Write("INFO", msg);
    public static void Warn(string msg) => Write("WARN", msg);
    public static void Error(string msg, Exception? ex = null) => Write("ERROR", ex is null ? msg : $"{msg} :: {ex.GetType().Name}: {ex.Message}\n{ex.StackTrace}");

    public static IReadOnlyList<string> Tail(int lines)
    {
        if (_file is null) return [];
        lock (Gate)
        {
            try
            {
                if (!File.Exists(_file)) return [];
                var all = File.ReadAllLines(_file);
                return all.Skip(Math.Max(0, all.Length - lines)).ToArray();
            }
            catch (IOException) { return []; }
        }
    }

    private static void Write(string level, string msg)
    {
        if (_file is null) return;
        lock (Gate)
        {
            try
            {
                File.AppendAllText(_file, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {msg}{Environment.NewLine}", Encoding.UTF8);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
