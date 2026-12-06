using System.Text.Json;

namespace RS2Monitor;

internal sealed class SetupForm : Form
{
    readonly TextBox folder = new() { Width = 560 };
    readonly Label status = new() { AutoSize = true, MaximumSize = new Size(600, 0), ForeColor = Color.DarkOrange };
    public SetupForm(string? current, string message, Action<string> save)
    {
        Text = "RS2 · Game folder setup";
        ClientSize = new Size(660, 370);
        MinimumSize = new Size(640, 400);
        Font = new Font("Segoe UI", 11);
        StartPosition = FormStartPosition.CenterScreen;
        var panel = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        panel.Controls.Add(new Label { Text = "GAME FOLDER SETUP", AutoSize = true, Font = new Font(Font, FontStyle.Bold) });
        panel.Controls.Add(new Label { Text = "Choose the Romancing SaGa 2 RotS folder containing Game.", AutoSize = true });
        folder.Text = current ?? "";
        panel.Controls.Add(folder);
        var browse = new Button { Text = "Browse…", AutoSize = true };
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog { Description = "Select the game installation folder", UseDescriptionForTitle = true };
            if (Directory.Exists(folder.Text)) dialog.SelectedPath = folder.Text;
            if (dialog.ShowDialog(this) == DialogResult.OK) folder.Text = dialog.SelectedPath;
        };
        panel.Controls.Add(browse);
        status.Text = message;
        panel.Controls.Add(status);
        var apply = new Button { Text = "Save and open monitor", AutoSize = true, Margin = new Padding(0, 16, 0, 8) };
        apply.Click += (_, _) =>
        {
            if (!Configuration.Validate(folder.Text, out var root, out var error)) { status.Text = error; return; }
            try { save(root); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { status.Text = "Cannot save config.json. Place the monitor in a folder you can write to."; }
        };
        panel.Controls.Add(apply);
        panel.Controls.Add(new CheckBox { Text = "Auto-capture (disabled until setup is complete)", Enabled = false, AutoSize = true });
        Controls.Add(panel);
        AcceptButton = apply;
    }
}
