using CommunityToolkit.Mvvm.Input;
using GitExtensions.Desktop.Services;

namespace GitExtensions.Desktop.ViewModels;

// The optional DiffWeave extension (see DiffWeaveExtension): its entry of the Plugins menu.
public sealed partial class MainWindowViewModel
{
    /// <summary>Whether the DiffWeave extension is installed and loaded.</summary>
    public bool IsDiffWeaveAvailable => DiffWeaveExtension.IsAvailable;

    public string? DiffWeaveVersion => DiffWeaveExtension.Version;

    /// <summary>Opens an empty DiffWeave window, to pick the files or folders to compare there.</summary>
    [RelayCommand]
    private void OpenDiffWeave()
    {
        try
        {
            // Not awaited: the task only completes when the DiffWeave window is closed.
            _ = DiffWeaveExtension.RunAsync();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Could not open DiffWeave: {ex.Message}";
        }
    }
}
