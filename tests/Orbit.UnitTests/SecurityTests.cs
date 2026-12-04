using System.IO.Compression;
using Orbit.Core.Models;
using Orbit.Core.Security;

namespace Orbit.UnitTests;

public class SecurityTests
{
    private static readonly string Abs = OperatingSystem.IsWindows() ? @"C:\Tools\" : "/opt/tools/";

    [Fact]
    public void Plain_executable_is_allowed() =>
        Assert.Equal(LaunchDecision.Allow, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.Application, Target = Abs + "app.exe" }).Decision);

    [Theory]
    [InlineData("run.bat")]
    [InlineData("x.ps1")]
    [InlineData("x.vbs")]
    [InlineData("x.hta")]
    public void Scripts_need_confirmation(string file) =>
        Assert.Equal(LaunchDecision.RequiresConfirmation, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.File, Target = Abs + file }).Decision);

    [Fact]
    public void Trusted_script_is_allowed() =>
        Assert.Equal(LaunchDecision.Allow, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.File, Target = Abs + "run.bat", TrustedByUser = true }).Decision);

    [Theory]
    [InlineData("a & del x")]
    [InlineData("a | b")]
    [InlineData("line\nbreak")]
    public void Shell_metacharacters_in_arguments_are_denied(string args) =>
        Assert.Equal(LaunchDecision.Deny, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.Application, Target = Abs + "app.exe", Arguments = args }).Decision);

    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("file:///C:/Windows/System32/cmd.exe")]
    [InlineData("ftp://x")]
    public void Unsafe_url_schemes_denied(string url) =>
        Assert.Equal(LaunchDecision.Deny, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.Url, Target = url }).Decision);

    [Fact]
    public void Https_allowed() =>
        Assert.Equal(LaunchDecision.Allow, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.Url, Target = "https://castrolabs.example" }).Decision);

    [Fact]
    public void Relative_paths_denied() =>
        Assert.Equal(LaunchDecision.Deny, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.Application, Target = "app.exe" }).Decision);

    [Fact]
    public void Unknown_system_tool_denied() =>
        Assert.Equal(LaunchDecision.Deny, LaunchPolicy.Evaluate(new OrbitItem { Kind = ItemKind.SystemTool, Target = "tool:format-c" }).Decision);

    [Theory]
    [InlineData("../evil.txt")]
    [InlineData("a/../../evil.txt")]
    [InlineData("/etc/passwd")]
    [InlineData("C:evil")]
    public void Zip_slip_is_rejected(string entry) => Assert.Null(SafeImport.ResolveInside(Path.GetTempPath(), entry));

    [Fact]
    public void Zip_extract_skips_disallowed_and_rejects_traversal()
    {
        var root = Path.Combine(Path.GetTempPath(), "orbit-zip-" + Guid.NewGuid().ToString("N"));
        var zipPath = root + ".zip";
        Directory.CreateDirectory(root);
        try
        {
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                using (var w = new StreamWriter(z.CreateEntry("theme.json").Open())) w.Write("{}");
                using (var w = new StreamWriter(z.CreateEntry("payload.exe").Open())) w.Write("MZ");
            }
            var written = SafeImport.ExtractZip(zipPath, root, new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".json" });
            Assert.Single(written);
            Assert.False(File.Exists(Path.Combine(root, "payload.exe")));

            File.Delete(zipPath);
            using (var z = ZipFile.Open(zipPath, ZipArchiveMode.Create))
            {
                using var w = new StreamWriter(z.CreateEntry("../escape.json").Open());
                w.Write("{}");
            }
            Assert.Throws<InvalidDataException>(() => SafeImport.ExtractZip(zipPath, root, new HashSet<string> { ".json" }));
        }
        finally
        {
            Directory.Delete(root, true);
            File.Delete(zipPath);
        }
    }

    [Fact]
    public void Wav_validation()
    {
        var wav = BuildWav(16);
        Assert.True(SafeImport.LooksLikePcmWav(wav));
        Assert.False(SafeImport.LooksLikePcmWav(new byte[100]));
        wav[20] = 3; // float format -> rejected
        Assert.False(SafeImport.LooksLikePcmWav(wav));
    }

    internal static byte[] BuildWav(short bits)
    {
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);
        var data = new byte[200];
        bw.Write("RIFF"u8); bw.Write(36 + data.Length); bw.Write("WAVE"u8);
        bw.Write("fmt "u8); bw.Write(16); bw.Write((short)1); bw.Write((short)1); bw.Write(44100); bw.Write(44100 * bits / 8); bw.Write((short)(bits / 8)); bw.Write(bits);
        bw.Write("data"u8); bw.Write(data.Length); bw.Write(data);
        return ms.ToArray();
    }
}
