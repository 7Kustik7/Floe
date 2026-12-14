// «Floe Setup.exe» — то же, что build.bat, только с иконкой и без чёрного окна.
// Собрано под .NET Framework 4 (он уже есть в любой Windows 10/11), поэтому ничего ставить не нужно.
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Установка Floe")]
[assembly: System.Reflection.AssemblyProduct("Floe")]
[assembly: System.Reflection.AssemblyCompany("tomscorp")]
[assembly: System.Reflection.AssemblyVersion("4.40.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("4.40.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("4.40.0")]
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
            MessageBox.Show(
                "Сначала распакуйте архив: правой кнопкой по zip → «Извлечь всё…», " +
                "потом откройте распакованную папку и запустите «Floe Setup» там.\n\n" +
                "Please extract the archive first (right-click the zip → Extract All…).",
                "Floe", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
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
}
