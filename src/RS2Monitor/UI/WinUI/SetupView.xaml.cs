using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.Windows.Storage.Pickers;
using Windows.System;

namespace RS2Monitor;

public sealed partial class SetupView : UserControl
{
    readonly WindowId owner;
    readonly Action<string> save;

    internal SetupView(WindowId owner, string? current, string message, Action<string> save)
    {
        this.owner = owner;
        this.save = save;
        InitializeComponent();
        FolderBox.Text = current ?? "";
        StatusText.Text = message;
    }

    async void BrowseClicked(object sender, RoutedEventArgs args)
    {
        var button = (Button)sender;
        button.IsEnabled = false;
        try
        {
            var picker = new FolderPicker(owner) { Title = "Select the game installation folder" };
            if (Directory.Exists(FolderBox.Text)) picker.SuggestedFolder = Path.GetFullPath(FolderBox.Text);
            var selection = await picker.PickSingleFolderAsync();
            if (selection is not null) FolderBox.Text = selection.Path;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Runtime.InteropServices.COMException)
        { StatusText.Text = "Could not open the folder picker. Enter the game folder path."; }
        finally { button.IsEnabled = true; }
    }

    void FolderKeyDown(object sender, KeyRoutedEventArgs args)
    {
        if (args.Key != VirtualKey.Enter) return;
        args.Handled = true;
        SaveFolder();
    }

    void SaveClicked(object sender, RoutedEventArgs args) => SaveFolder();

    void SaveFolder()
    {
        if (!Configuration.Validate(FolderBox.Text, out var root, out var error))
        {
            StatusText.Text = error;
            return;
        }
        try { save(root); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        { StatusText.Text = "Cannot save config.json. Place the monitor in a folder you can write to."; }
    }
}
