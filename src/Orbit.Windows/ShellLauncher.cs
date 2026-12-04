using System.Diagnostics;
using Orbit.Core.Models;
using Orbit.Core.Security;

namespace Orbit.Windows;

public enum LaunchOutcome { Started, NeedsConfirmation, Denied, NotFound, Failed }

public sealed record LaunchResult(LaunchOutcome Outcome, string? Detail = null);

/// <summary>
/// Opens references through the Windows shell. Never concatenates a command line and never runs
/// a shell interpreter: targets and arguments are passed separately to ShellExecute.
/// </summary>
public sealed class ShellLauncher
{
    public LaunchResult Launch(OrbitItem item, bool userConfirmed = false)
    {
        var verdict = LaunchPolicy.Evaluate(item);
        if (verdict.Decision == LaunchDecision.Deny)
        {
            return new(LaunchOutcome.Denied, verdict.Reason);
        }
        if (verdict.Decision == LaunchDecision.RequiresConfirmation && !userConfirmed)
        {
            return new(LaunchOutcome.NeedsConfirmation, verdict.Reason);
        }

        var target = item.Kind == ItemKind.SystemTool ? SystemTools.Map[item.Target] : item.Target.Trim().Trim('"');
        if (item.Kind is ItemKind.Application or ItemKind.File or ItemKind.Shortcut && !File.Exists(target))
        {
            return new(LaunchOutcome.NotFound, target);
        }
        if (item.Kind == ItemKind.Folder && !Directory.Exists(target))
        {
            return new(LaunchOutcome.NotFound, target);
        }

        try
        {
            var psi = new ProcessStartInfo(target) { UseShellExecute = true };
            if (!string.IsNullOrWhiteSpace(item.Arguments))
            {
                psi.Arguments = item.Arguments;
            }
            var wd = item.WorkingDirectory;
            if (!string.IsNullOrWhiteSpace(wd) && Directory.Exists(wd))
            {
                psi.WorkingDirectory = wd;
            }
            else if (item.Kind is ItemKind.Application && Path.GetDirectoryName(target) is { } dir)
            {
                psi.WorkingDirectory = dir;
            }
            using var _ = Process.Start(psi);
            return new(LaunchOutcome.Started);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            // 1223 = the user cancelled a UAC prompt; not an error worth alarming about.
            return new(LaunchOutcome.Failed, ex.NativeErrorCode == 1223 ? "cancelled" : ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            return new(LaunchOutcome.Failed, ex.Message);
        }
    }

    /// <summary>Opens Explorer with the item selected. Arguments are built from a validated, existing path only.</summary>
    public static void RevealInExplorer(string path)
    {
        var p = path.Trim().Trim('"');
        if (!(File.Exists(p) || Directory.Exists(p)) || p.Contains('"'))
        {
            return;
        }
        using var _ = Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"/select,\"{p}\"", UseShellExecute = true });
    }

    /// <summary>Opens an existing folder in Explorer.</summary>
    public static void OpenFolder(string path)
    {
        if (!Directory.Exists(path) || path.Contains('"')) return;
        using var _ = Process.Start(new ProcessStartInfo("explorer.exe") { Arguments = $"\"{path}\"", UseShellExecute = true });
    }

    public static bool IsRunning(string exePath)
    {
        var name = Path.GetFileNameWithoutExtension(exePath);
        if (string.IsNullOrEmpty(name)) return false;
        var procs = Process.GetProcessesByName(name);
        try { return procs.Length > 0; }
        finally { foreach (var p in procs) p.Dispose(); }
    }

    /// <summary>Runs a launch group sequentially with delays. Steps run through the same policy as single items.</summary>
    public async Task<IReadOnlyList<(LaunchStep Step, LaunchResult Result)>> RunGroupAsync(LaunchGroup group, CancellationToken ct = default)
    {
        var results = new List<(LaunchStep, LaunchResult)>();
        foreach (var step in group.Steps)
        {
            ct.ThrowIfCancellationRequested();
            if (step.DelayMs > 0)
            {
                await Task.Delay(step.DelayMs, ct).ConfigureAwait(true);
            }
            var item = ItemFromTarget(step.Target, step.Arguments, step.WorkingDirectory);
            if (group.PreventDuplicates && item.Kind == ItemKind.Application && IsRunning(item.Target))
            {
                results.Add((step, new LaunchResult(LaunchOutcome.Started, "already-running")));
                continue;
            }
            // Group steps are never auto-trusted: scripts are reported, not executed.
            results.Add((step, Launch(item)));
        }
        return results;
    }

    public static OrbitItem ItemFromTarget(string target, string? args = null, string? wd = null)
    {
        var t = target.Trim().Trim('"');
        ItemKind kind;
        Uri? u = null;
        if (SystemTools.IsKnown(t)) kind = ItemKind.SystemTool;
        else if (Uri.TryCreate(t, UriKind.Absolute, out u) && !u.IsFile) kind = ItemKind.Url;
        else if (Directory.Exists(t)) kind = ItemKind.Folder;
        else
        {
            var ext = Path.GetExtension(t).ToLowerInvariant();
            kind = ext switch { ".exe" => ItemKind.Application, ".lnk" or ".url" or ".appref-ms" => ItemKind.Shortcut, _ => ItemKind.File };
        }
        var name = kind switch
        {
            ItemKind.Url => u!.Host,
            ItemKind.SystemTool => t,
            _ => Path.GetFileNameWithoutExtension(t.TrimEnd('\\', '/')) is { Length: > 0 } n ? n : t,
        };
        return new OrbitItem { Kind = kind, Target = t, Arguments = args, WorkingDirectory = wd, DisplayName = name };
    }
}
