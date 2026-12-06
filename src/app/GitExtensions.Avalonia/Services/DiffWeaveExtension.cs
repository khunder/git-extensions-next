using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using Avalonia.Threading;

namespace GitExtensions.Desktop.Services;

/// <summary>
///  The optional DiffWeave extension: a diff and three-way merge tool that is loaded into this process when its
///  library build (<c>diffweave.dll</c> with <c>DiffWeave.Core.dll</c> and <c>DiffWeave.Extensibility.dll</c>) is found
///  in <c>extensions/DiffWeave</c> under the application folder, or in the application folder itself. Without it the
///  application works as before and offers no DiffWeave commands.
/// </summary>
/// <remarks>
///  There is no compile-time reference: DiffWeave is found by reflection through its embedding entry point,
///  <c>DiffWeave.App.Embedding.DiffWeaveHost.RunAsync(string[])</c>, which takes DiffWeave's command line.
/// </remarks>
public static class DiffWeaveExtension
{
    public const string AssemblyFileName = "diffweave.dll";

    private const string HostTypeName = "DiffWeave.App.Embedding.DiffWeaveHost";

    private static Func<string[], Task<int>>? _run;
    private static string? _directory;
    private static bool _resolverInstalled;

    /// <summary>Whether DiffWeave was found and loaded.</summary>
    public static bool IsAvailable => _run is not null;

    /// <summary>The version text of the loaded DiffWeave ("diffweave x.y.z"), if it reports one.</summary>
    public static string? Version { get; private set; }

    /// <summary>Why a DiffWeave that was found could not be loaded; null when it loaded or is not installed.</summary>
    public static string? LoadError { get; private set; }

    /// <summary>Where DiffWeave is looked for, in order.</summary>
    public static IReadOnlyList<string> CandidatePaths(string appDirectory) =>
    [
        Path.Combine(appDirectory, "extensions", "DiffWeave", AssemblyFileName),
        Path.Combine(appDirectory, AssemblyFileName),
    ];

    /// <summary>Loads DiffWeave when it is installed. Never throws: a failure is kept in <see cref="LoadError"/>.</summary>
    public static bool TryLoad(string? appDirectory = null)
    {
        if (IsAvailable)
        {
            return true;
        }

        string? path = CandidatePaths(appDirectory ?? AppContext.BaseDirectory).FirstOrDefault(File.Exists);
        if (path is null)
        {
            return false;
        }

        try
        {
            // DiffWeave's own assemblies are not in this application's dependency list: resolve them next to diffweave.dll.
            // Avalonia and the other shared packages come from this application.
            _directory = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!_resolverInstalled)
            {
                AssemblyLoadContext.Default.Resolving += ResolveNextToDiffWeave;
                _resolverInstalled = true;
            }

            Assembly assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));
            Type host = assembly.GetType(HostTypeName, throwOnError: false)
                ?? throw new InvalidOperationException($"{AssemblyFileName} has no {HostTypeName}: it was not built with the embedding entry point.");
            MethodInfo run = host.GetMethod("RunAsync", BindingFlags.Public | BindingFlags.Static, [typeof(string[])])
                ?? throw new InvalidOperationException($"{HostTypeName}.RunAsync(string[]) was not found.");
            Version = host.GetProperty("Version", BindingFlags.Public | BindingFlags.Static)?.GetValue(null) as string;
            _run = run.CreateDelegate<Func<string[], Task<int>>>();
            LoadError = null;
            return true;
        }
        catch (Exception ex)
        {
            LoadError = $"Could not load the DiffWeave extension from {path}: {ex.Message}";
            Trace.TraceWarning(LoadError);
            return false;
        }
    }

    /// <summary>
    ///  Runs DiffWeave with the arguments of its command line (files to compare, <c>-m … -o FILE</c> to merge, none
    ///  for an empty window). The task completes when its window is closed, with DiffWeave's exit code: 0 when a merge
    ///  was resolved and saved (or a comparison was closed), 1 when a merge was left unresolved or not saved.
    /// </summary>
    public static Task<int> RunAsync(params string[] args)
    {
        Func<string[], Task<int>> run = _run ?? throw new InvalidOperationException("The DiffWeave extension is not installed.");

        // DiffWeave creates a window: that has to happen on the UI thread.
        return Dispatcher.UIThread.CheckAccess() ? run(args) : Dispatcher.UIThread.InvokeAsync(() => run(args));
    }

    private static Assembly? ResolveNextToDiffWeave(AssemblyLoadContext context, AssemblyName name)
    {
        if (_directory is null || name.Name is null)
        {
            return null;
        }

        string candidate = Path.Combine(_directory, name.Name + ".dll");
        return File.Exists(candidate) ? context.LoadFromAssemblyPath(candidate) : null;
    }
}
