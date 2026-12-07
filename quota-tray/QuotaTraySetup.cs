using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AntigravityQuotaTraySetup
{
    internal static class Program
    {
        private const string AppId = "AntigravityQuotaTray";
        private const string AppName = "Antigravity Quota Tray";
        private const string AppVersion = "1.1.0";
        private const string Publisher = "Antigravity Mods";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + AppId;

        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool uninstall = false;
            bool silent = false;
            foreach (string a in args)
            {
                if (a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase) ||
                    a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase) ||
                    a.Equals("-u", StringComparison.OrdinalIgnoreCase))
                {
                    uninstall = true;
                }
                else if (a.Equals("/silent", StringComparison.OrdinalIgnoreCase) ||
                         a.Equals("/S", StringComparison.OrdinalIgnoreCase) ||
                         a.Equals("--silent", StringComparison.OrdinalIgnoreCase))
                {
                    silent = true;
                }
            }

            try
            {
                if (uninstall)
                {
                    return DoUninstall(silent);
                }
                return DoInstall(silent);
            }
            catch (Exception ex)
            {
                if (!silent)
                {
                    MessageBox.Show(
                        "Ошибка: " + ex.Message,
                        AppName,
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Error);
                }
                return 1;
            }
        }

        private static string GetInstallDir()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Programs",
                AppId);
        }

        private static string GetDesktopShortcut()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                AppName + ".lnk");
        }

        private static string GetStartMenuShortcut()
        {
            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Programs),
                AppName + ".lnk");
        }

        private static void StopRunningTray()
        {
            foreach (Process p in Process.GetProcessesByName("QuotaTray"))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(3000);
                }
                catch { }
            }
            Thread.Sleep(300);
        }

        private static void CreateShortcut(string linkPath, string targetPath, string workDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { linkPath });
            Type scType = sc.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { targetPath + ",0" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
        }

        private static int DoInstall(bool silent)
        {
            string installDir = GetInstallDir();
            if (!silent)
            {
                DialogResult res = MessageBox.Show(
                    "Установить " + AppName + " " + AppVersion + "?\n\n" +
                    "Папка установки:\n" + installDir + "\n\n" +
                    "• Будет добавлен автозапуск с Windows\n" +
                    "• Будут созданы ярлыки в меню «Пуск» и на Рабочем столе\n" +
                    "• Удалить можно в любое время через «Приложения и возможности» Windows",
                    "Установка " + AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes) return 0;
            }

            StopRunningTray();
            Directory.CreateDirectory(installDir);

            string trayExe = Path.Combine(installDir, "QuotaTray.exe");
            string uninstallExe = Path.Combine(installDir, "Uninstall.exe");

            // Извлекаем встроенный QuotaTray.exe из ресурсов сборщика
            Assembly asm = Assembly.GetExecutingAssembly();
            using (Stream src = asm.GetManifestResourceStream("QuotaTray.exe"))
            {
                if (src == null)
                {
                    throw new InvalidOperationException("Внутри установщика отсутствует ресурс QuotaTray.exe.");
                }
                using (FileStream dst = new FileStream(trayExe, FileMode.Create, FileAccess.Write))
                {
                    src.CopyTo(dst);
                }
            }

            // Копируем сам установщик как деинсталлятор
            string selfPath = asm.Location;
            if (!string.Equals(Path.GetFullPath(selfPath), Path.GetFullPath(uninstallExe), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfPath, uninstallExe, true);
            }

            // Ярлыки на Рабочем столе и в меню Пуск
            CreateShortcut(GetDesktopShortcut(), trayExe, installDir, AppName);
            CreateShortcut(GetStartMenuShortcut(), trayExe, installDir, AppName);

            // Автозапуск с Windows
            using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RunKeyPath))
            {
                if (runKey != null)
                {
                    runKey.SetValue(AppId, "\"" + trayExe + "\"");
                }
            }

            // Регистрация в «Приложения и возможности» Windows (для текущего пользователя)
            long sizeKb = (new FileInfo(trayExe).Length + new FileInfo(uninstallExe).Length) / 1024;
            if (sizeKb < 1) sizeKb = 1;
            using (RegistryKey uKey = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
            {
                if (uKey != null)
                {
                    uKey.SetValue("DisplayName", AppName);
                    uKey.SetValue("Publisher", Publisher);
                    uKey.SetValue("DisplayVersion", AppVersion);
                    uKey.SetValue("InstallLocation", installDir);
                    uKey.SetValue("DisplayIcon", trayExe + ",0");
                    uKey.SetValue("UninstallString", "\"" + uninstallExe + "\" /uninstall");
                    uKey.SetValue("QuietUninstallString", "\"" + uninstallExe + "\" /uninstall /silent");
                    uKey.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                    uKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    uKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    uKey.SetValue("EstimatedSize", (int)sizeKb, RegistryValueKind.DWord);
                }
            }

            // Запускаем виджет
            ProcessStartInfo start = new ProcessStartInfo();
            start.FileName = trayExe;
            start.WorkingDirectory = installDir;
            start.UseShellExecute = true;
            Process.Start(start);

            if (!silent)
            {
                MessageBox.Show(
                    AppName + " установлен и запущен в трее.\n\nУдалить можно через «Параметры → Приложения → Установленные приложения».",
                    AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            return 0;
        }

        private static int DoUninstall(bool silent)
        {
            if (!silent)
            {
                DialogResult res = MessageBox.Show(
                    "Удалить " + AppName + " с компьютера?\n\nБудут остановлен виджет, удалены автозапуск, ярлыки и файлы программы.",
                    "Удаление " + AppName,
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question);
                if (res != DialogResult.Yes) return 0;
            }

            StopRunningTray();

            // Убираем автозапуск
            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (runKey != null) runKey.DeleteValue(AppId, false);
                }
            }
            catch { }

            // Убираем ярлыки
            foreach (string sc in new[] { GetDesktopShortcut(), GetStartMenuShortcut() })
            {
                try { if (File.Exists(sc)) File.Delete(sc); } catch { }
            }

            // Убираем запись из «Приложения и возможности»
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false);
            }
            catch { }

            // Отложенное тихое удаление папки установки (включая Uninstall.exe)
            string installDir = GetInstallDir();
            if (Directory.Exists(installDir))
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = "cmd.exe";
                psi.Arguments = "/c ping -n 2 127.0.0.1 >nul & rmdir /s /q \"" + installDir + "\"";
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(psi);
            }

            if (!silent)
            {
                MessageBox.Show(
                    AppName + " удалён.",
                    AppName,
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information);
            }
            return 0;
        }
    }
}
