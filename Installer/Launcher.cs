// «Floe Setup.exe» — то же, что build.bat, только с иконкой и без чёрного окна.
// Лежит в распакованном архиве — ставит оттуда. Скачан отдельно — сам скачивает последний Floe.zip с GitHub.
// Собрано под .NET Framework 4 (он уже есть в любой Windows 10/11), поэтому ничего ставить не нужно.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Установка Floe")]
[assembly: System.Reflection.AssemblyProduct("Floe")]
[assembly: System.Reflection.AssemblyCompany("tomscorp")]
[assembly: System.Reflection.AssemblyVersion("4.45.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("4.45.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("4.45.0")]
[assembly: System.Reflection.AssemblyCopyright("© 2026 tomscorp, MIT")]

static class Launcher
{
    [STAThread]
    static int Main()
    {
        string dir = AppDomain.CurrentDomain.BaseDirectory;
        string script = Path.Combine(dir, "installer.ps1");
        if (!File.Exists(script))
        {
            // одиночный «Floe Setup.exe» — скачиваем архив последнего релиза и ставим из него
            dir = Download();
            if (dir == null) return 1;
            script = Path.Combine(dir, "installer.ps1");
            if (!File.Exists(script))
            {
                MessageBox.Show("В архиве нет установщика. Скачайте Floe.zip вручную: github.com/7Kustik7/Floe/releases\n\nThe archive has no installer — download Floe.zip from GitHub Releases.", "Floe", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
        try
        {
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = dir
            };
            Process.Start(psi);
            return 0;
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не получилось запустить установку: " + ex.Message, "Floe", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 2;
        }
    }

    const string ZipUrl = "https://github.com/7Kustik7/Floe/releases/latest/download/Floe.zip";

    /// <summary>Скачивает Floe.zip в %TEMP% и распаковывает. Окно с полоской загрузки; возвращает папку или null.</summary>
    static string Download()
    {
        // архив — во временную папку, сама программа — в постоянную (%LOCALAPPDATA%\Programs\Floe), чтобы не пропала при очистке TEMP
        string root = Path.Combine(Path.GetTempPath(), "FloeSetup");
        string zip = Path.Combine(root, "Floe.zip");
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Floe");
        string result = null;
        Application.EnableVisualStyles();
        var form = new Form
        {
            Text = "Floe", Width = 420, Height = 150, FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterScreen, MaximizeBox = false, MinimizeBox = false
        };
        var label = new Label { Left = 20, Top = 18, Width = 370, Height = 22, Text = "Скачиваю Floe… / Downloading Floe…" };
        var bar = new ProgressBar { Left = 20, Top = 48, Width = 365, Height = 20 };
        form.Controls.Add(label); form.Controls.Add(bar);
        var wc = new WebClient();
        form.Shown += (s, e) =>
        {
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;   // TLS 1.2 для GitHub
                Directory.CreateDirectory(root);
                wc.DownloadProgressChanged += (s2, e2) => { bar.Value = Math.Max(0, Math.Min(100, e2.ProgressPercentage)); label.Text = "Скачиваю Floe… " + (e2.BytesReceived / 1048576) + " МБ"; };
                wc.DownloadFileCompleted += (s2, e2) =>
                {
                    if (e2.Error != null)
                    {
                        MessageBox.Show(form, "Не получилось скачать Floe: " + e2.Error.Message + "\n\nCould not download Floe. Check the internet connection or download Floe.zip from github.com/7Kustik7/Floe/releases", "Floe", MessageBoxButtons.OK, MessageBoxIcon.Error);
                        form.Close(); return;
                    }
                    try
                    {
                        label.Text = "Распаковываю… / Extracting…";
                        Directory.CreateDirectory(dir);
                        using (var arc = ZipFile.OpenRead(zip))
                            foreach (var en in arc.Entries)
                            {
                                string to = Path.GetFullPath(Path.Combine(dir, en.FullName));
                                if (!to.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) continue;   // защита от «../» в архиве
                                if (en.Name.Length == 0) { Directory.CreateDirectory(to); continue; }
                                Directory.CreateDirectory(Path.GetDirectoryName(to));
                                en.ExtractToFile(to, true);
                            }
                        try { File.Delete(zip); } catch { }
                        result = dir;
                    }
                    catch (Exception ex) { MessageBox.Show(form, "Не получилось распаковать: " + ex.Message, "Floe", MessageBoxButtons.OK, MessageBoxIcon.Error); }
                    form.Close();
                };
                wc.DownloadFileAsync(new Uri(ZipUrl), zip);
            }
            catch (Exception ex) { MessageBox.Show(form, ex.Message, "Floe", MessageBoxButtons.OK, MessageBoxIcon.Error); form.Close(); }
        };
        form.FormClosing += (s, e) => { if (result == null) try { wc.CancelAsync(); } catch { } };
        Application.Run(form);
        return result;
    }
}
