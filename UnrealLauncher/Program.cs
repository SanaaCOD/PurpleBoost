using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace UnrealLauncher;

internal static class Program
{
    private const string MutexName = @"Global\Unreal_Gaming_Optimizer_SingleInstance_v2";
    private const string WindowTitle = "Unreal Gaming Optimizer";

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        bool createdNew;
        using var mutex = new Mutex(true, MutexName, out createdNew);
        if (!createdNew)
        {
            _ = MessageBox.Show(
                "Une instance de Unreal Gaming Optimizer est déjà ouverte.",
                WindowTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);
            return 0;
        }

        var (appRoot, htaPath) = AppPaths.ResolveUnrealHta(args);
        if (htaPath is null)
        {
            _ = MessageBox.Show(
                "Fichier introuvable : Unreal.hta\n\n" +
                "Ne copiez pas l'EXE seul sur le Bureau.\n" +
                "Utilisez le raccourci créé par CreateDesktopShortcut.ps1\n" +
                "ou lancez l'EXE depuis le dossier PurpleBoost / dist.",
                WindowTitle,
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return 2;
        }

        var sysRoot = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        var mshta = Path.Combine(sysRoot, "System32", "mshta.exe");
        if (!File.Exists(mshta))
            mshta = "mshta.exe";

        var extraArgs = AppPaths.BuildExtraArgs(args);
        var mshtaArgs = "\"" + htaPath + "\" --base-dir \"" + appRoot + "\"";
        if (!string.IsNullOrWhiteSpace(extraArgs))
            mshtaArgs += " " + extraArgs;

        try
        {
            using var p = Process.Start(new ProcessStartInfo
            {
                FileName = mshta,
                Arguments = mshtaArgs,
                WorkingDirectory = appRoot,
                UseShellExecute = false,
            });
            p?.WaitForExit();
        }
        catch (Exception ex)
        {
            _ = MessageBox.Show(ex.Message, WindowTitle, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 3;
        }

        return 0;
    }
}

internal static class AppPaths
{
    public static string? ParseBaseDirArg(string[] args)
    {
        if (args is null) return null;
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], "--base-dir", StringComparison.OrdinalIgnoreCase))
                return args[i + 1].Trim().Trim('"');
        }
        return null;
    }

    public static string BuildExtraArgs(string[] args)
    {
        if (args is null || args.Length == 0) return "";
        var parts = new System.Collections.Generic.List<string>();
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--base-dir", StringComparison.OrdinalIgnoreCase))
            {
                i++;
                continue;
            }
            parts.Add(args[i]);
        }
        return string.Join(" ", parts);
    }

    static bool TryResolveFromDir(string dir, out string appRoot, out string? htaPath)
    {
        appRoot = dir;
        htaPath = null;

        var direct = Path.Combine(dir, "Unreal.hta");
        if (File.Exists(direct))
        {
            htaPath = Path.GetFullPath(direct);
            return true;
        }

        var electronApp = Path.Combine(dir, "resources", "app", "Unreal.hta");
        if (File.Exists(electronApp))
        {
            appRoot = Path.GetFullPath(Path.Combine(dir, "resources", "app"));
            htaPath = Path.GetFullPath(electronApp);
            return true;
        }

        return false;
    }

    public static (string appRoot, string? htaPath) ResolveUnrealHta(string[]? args)
    {
        args ??= Array.Empty<string>();

        var baseFromArg = ParseBaseDirArg(args);
        if (!string.IsNullOrWhiteSpace(baseFromArg) && Directory.Exists(baseFromArg))
        {
            if (TryResolveFromDir(baseFromArg, out var rootArg, out var htaArg))
                return (rootArg, htaArg);
        }

        var start = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var dir = start;

        for (var i = 0; i < 14; i++)
        {
            if (TryResolveFromDir(dir, out var root, out var hta))
                return (root, hta);

            var parent = Directory.GetParent(dir);
            if (parent is null)
                break;
            dir = parent.FullName;
        }

        var sibling = Path.GetFullPath(Path.Combine(start, "..", "Unreal.hta"));
        if (File.Exists(sibling))
            return (Path.GetDirectoryName(sibling)!, sibling);

        var siblingApp = Path.GetFullPath(Path.Combine(start, "..", "resources", "app", "Unreal.hta"));
        if (File.Exists(siblingApp))
            return (Path.GetDirectoryName(siblingApp)!, siblingApp);

        return (start, null);
    }
}
