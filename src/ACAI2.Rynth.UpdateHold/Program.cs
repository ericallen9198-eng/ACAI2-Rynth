using System.Diagnostics;

namespace ACAI2.Rynth.UpdateHold;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        using var mutex = new Mutex(true, @"Global\ACAI2.RynthUpdateHold", out bool firstInstance);
        if (!firstInstance)
        {
            MessageBox.Show("Rynth Update Hold is already running. Open it from the notification area.",
                "Rynth Update Hold");
            return;
        }

        using var policy = new UpdatePolicy();
        try
        {
            policy.Restore();
            if (args is ["--restore"])
            {
                MessageBox.Show("Recovery complete. Any saved update setting has been released.",
                    "Rynth Update Hold");
                return;
            }

            using var window = new MonitorWindow(policy);
            Application.Run(window);
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, "Rynth Update Hold", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            try
            {
                policy.Restore();
            }
            catch (Exception exception)
            {
                MessageBox.Show($"The original update setting could not be restored. Run this app again to retry.\n\n{exception.Message}",
                    "Rynth Update Hold", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}

internal sealed class MonitorWindow : Form
{
    private const string DefaultProcesses = "acclient.exe, rynth-headless.exe";
    private readonly TextBox processList = new() { Dock = DockStyle.Fill };
    private readonly Label status = new() { Dock = DockStyle.Fill, AutoEllipsis = true };
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 2000 };
    private readonly ContextMenuStrip menu = new();
    private readonly NotifyIcon tray = new() { Icon = SystemIcons.Shield, Visible = true };
    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ACAI2", "RynthUpdateHold", "processes.txt");
    private readonly UpdatePolicy policy;
    private string[] names = [];
    private bool exiting;

    internal MonitorWindow(UpdatePolicy policy)
    {
        this.policy = policy;
        Text = "Rynth Update Hold";
        ClientSize = new Size(510, 190);
        MinimumSize = new Size(470, 225);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Icon = SystemIcons.Shield;

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        layout.Controls.Add(new Label
        {
            Text = "Client executable names (comma-separated)", AutoSize = true
        }, 0, 0);
        processList.Text = File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : DefaultProcesses;
        layout.Controls.Add(processList, 0, 1);
        layout.Controls.Add(status, 0, 2);
        var buttons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        AddButton(buttons, "Apply and monitor", () => StartMonitoring(save: true));
        AddButton(buttons, "Stop and restore", StopMonitoring);
        AddButton(buttons, "Hide to tray", Hide);
        layout.Controls.Add(buttons, 0, 3);
        Controls.Add(layout);

        menu.Items.Add("Open", null, (_, _) => OpenWindow());
        menu.Items.Add("Stop and restore", null, (_, _) => StopMonitoring());
        menu.Items.Add("Exit", null, (_, _) => { exiting = true; Close(); });
        tray.ContextMenuStrip = menu;
        tray.DoubleClick += (_, _) => OpenWindow();
        timer.Tick += (_, _) => CheckProcesses();
        Shown += (_, _) => StartMonitoring(save: false);
    }

    private static void AddButton(FlowLayoutPanel panel, string text, Action action)
    {
        var button = new Button { Text = text, AutoSize = true, Height = 29 };
        button.Click += (_, _) => action();
        panel.Controls.Add(button);
    }

    private void OpenWindow()
    {
        Show();
        WindowState = FormWindowState.Normal;
        Activate();
    }

    private void StartMonitoring(bool save)
    {
        var entries = processList.Text.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (entries.Length == 0 || entries.Any(entry =>
            entry.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            string.IsNullOrWhiteSpace(RemoveExe(entry)) || entry is "." or ".."))
        {
            MessageBox.Show(this, "Enter executable names without folder paths.", Text);
            return;
        }

        try
        {
            if (save)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
                File.WriteAllText(settingsPath, string.Join(", ", entries));
            }
            if (!timer.Enabled)
                policy.Restore();
            names = entries.Select(RemoveExe).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            timer.Start();
            CheckProcesses();
        }
        catch (Exception exception)
        {
            ReportError(exception);
        }
    }

    private static string RemoveExe(string name) =>
        name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;

    private static bool IsRunning(string name)
    {
        var processes = Process.GetProcessesByName(name);
        foreach (var process in processes)
            process.Dispose();
        return processes.Length != 0;
    }

    private void CheckProcesses()
    {
        try
        {
            string? active = names.FirstOrDefault(IsRunning);
            if (active is null)
            {
                policy.Restore();
                SetStatus("Watching for Rynth clients. Normal update policy is in effect.", "Watching");
                return;
            }

            if (policy.Hold())
                SetStatus($"Detected {active}.exe. Automatic update hold policy is set.", "Hold active");
            else
                SetStatus($"Detected {active}.exe. Automatic updates are already disabled by policy.", "Already disabled");
        }
        catch (Exception exception)
        {
            timer.Stop();
            try
            {
                policy.Restore();
            }
            catch (Exception recoveryError)
            {
                ReportError(new AggregateException(exception.Message, recoveryError));
                return;
            }
            ReportError(exception);
        }
    }

    private void StopMonitoring()
    {
        timer.Stop();
        try
        {
            policy.Restore();
            SetStatus("Monitoring stopped. Normal update policy is in effect.", "Stopped");
        }
        catch (Exception exception)
        {
            ReportError(exception);
        }
    }

    private void ReportError(Exception exception)
    {
        SetStatus(exception.Message, "Error");
        OpenWindow();
        MessageBox.Show(this, exception.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private void SetStatus(string message, string trayStatus)
    {
        status.Text = message;
        tray.Text = $"Rynth Update Hold — {trayStatus}";
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (!exiting && e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        else
        {
            timer.Stop();
            try
            {
                policy.Restore();
            }
            catch (Exception exception)
            {
                if (e.CloseReason != CloseReason.WindowsShutDown)
                {
                    e.Cancel = true;
                    exiting = false;
                    ReportError(exception);
                }
            }
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            timer.Dispose();
            tray.Dispose();
            menu.Dispose();
        }
        base.Dispose(disposing);
    }
}
