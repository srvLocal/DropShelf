using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace DropShelf.Setup
{
    internal static class InstallEngine
    {
        public const string PayloadResourceName = "DropShelf.Payload.exe";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\DropShelf";

        public static string GetDefaultInstallDir()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DropShelf");
        }

        public static string GetStartMenuShortcutPath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "DropShelf.lnk");
        }

        public static bool IsAlreadyInstalled(string dir)
        {
            return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, "DropShelf.exe"));
        }

        public static void StopRunningInstances()
        {
            Process[] procs = Process.GetProcessesByName("DropShelf");
            for (int i = 0; i < procs.Length; i++)
            {
                try { procs[i].Kill(); procs[i].WaitForExit(3000); } catch { }
                finally { procs[i].Dispose(); }
            }
            Thread.Sleep(250);
        }

        public static void PerformInstall(string installDir, bool registerSystem, bool createShortcut, bool enableAutoStart, bool launchAfter)
        {
            if (string.IsNullOrWhiteSpace(installDir)) installDir = GetDefaultInstallDir();
            if (registerSystem) StopRunningInstances();
            if (!Directory.Exists(installDir)) Directory.CreateDirectory(installDir);

            string targetExe = Path.Combine(installDir, "DropShelf.exe");
            string tempExe = targetExe + ".tmp";
            using (Stream payload = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResourceName))
            {
                if (payload == null) throw new InvalidOperationException("Missing embedded payload.");
                using (FileStream fs = File.Create(tempExe)) payload.CopyTo(fs);
            }
            if (File.Exists(targetExe)) File.Replace(tempExe, targetExe, null);
            else File.Move(tempExe, targetExe);

            if (registerSystem)
            {
                string setupDest = Path.Combine(installDir, "DropShelf-Setup.exe");
                try
                {
                    string self = Assembly.GetExecutingAssembly().Location;
                    if (!string.Equals(Path.GetFullPath(self), Path.GetFullPath(setupDest), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(self, setupDest, true);
                    }
                }
                catch { }

                if (createShortcut) CreateShortcut(targetExe, installDir, GetStartMenuShortcutPath());
                SetAutoStart(enableAutoStart, targetExe);
                RegisterUninstallEntry(installDir, targetExe, setupDest);
            }

            if (launchAfter && File.Exists(targetExe))
            {
                Process.Start(targetExe);
            }
        }

        public static void PerformUninstall(string installDir, bool registerSystem, bool removeSettings)
        {
            if (string.IsNullOrWhiteSpace(installDir)) installDir = GetDefaultInstallDir();
            if (registerSystem)
            {
                StopRunningInstances();
                try { string sc = GetStartMenuShortcutPath(); if (File.Exists(sc)) File.Delete(sc); } catch { }
                SetAutoStart(false, null);
                try { Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, false); } catch { }
            }

            try
            {
                string exe = Path.Combine(installDir, "DropShelf.exe");
                if (File.Exists(exe)) File.Delete(exe);
                string setup = Path.Combine(installDir, "DropShelf-Setup.exe");
                if (File.Exists(setup) && !string.Equals(Path.GetFullPath(setup), Path.GetFullPath(Assembly.GetExecutingAssembly().Location), StringComparison.OrdinalIgnoreCase))
                {
                    File.Delete(setup);
                }
                if (Directory.Exists(installDir) && Directory.GetFileSystemEntries(installDir).Length == 0)
                {
                    Directory.Delete(installDir, false);
                }
            }
            catch { }

            if (removeSettings)
            {
                try
                {
                    string appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DropShelf");
                    if (Directory.Exists(appData)) Directory.Delete(appData, true);
                }
                catch { }
            }
        }

        private static void CreateShortcut(string targetExe, string workDir, string lnkPath)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(t);
                object sc = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type st = sc.GetType();
                st.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetExe });
                st.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workDir });
                st.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { "DropShelf — Floating file shelf" });
                st.InvokeMember("IconLocation", BindingFlags.SetProperty, null, sc, new object[] { targetExe + ",0" });
                st.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
            }
            catch { }
        }

        private static void SetAutoStart(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable && !string.IsNullOrEmpty(exePath)) key.SetValue("DropShelf", "\"" + exePath + "\"");
                    else key.DeleteValue("DropShelf", false);
                }
            }
            catch { }
        }

        private static void RegisterUninstallEntry(string installDir, string exePath, string setupPath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath))
                {
                    if (key == null) return;
                    key.SetValue("DisplayName", "DropShelf");
                    key.SetValue("DisplayVersion", AppVersion.Display);
                    key.SetValue("Publisher", "SystemFix");
                    key.SetValue("DisplayIcon", exePath);
                    key.SetValue("InstallLocation", installDir);
                    key.SetValue("UninstallString", "\"" + setupPath + "\" --uninstall");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly ThemePalette _theme;
        private readonly string _installDir;
        private readonly bool _isUpdate;
        private readonly ToggleSwitch _tglShortcut;
        private readonly ToggleSwitch _tglAutostart;
        private readonly ToggleSwitch _tglLaunch;

        public SetupForm()
        {
            Localizer.SetLanguage("Auto");
            _theme = ThemePalette.CreateCurrent();
            _installDir = InstallEngine.GetDefaultInstallDir();
            _isUpdate = InstallEngine.IsAlreadyInstalled(_installDir);

            Text = Localizer.T(_isUpdate ? "setup.title_update" : "setup.title_install");
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 290);
            BackColor = _theme.WindowBg;
            ForeColor = _theme.TextPrimary;
            Font = new Font("Segoe UI", 9.0F, FontStyle.Regular);
            Icon = AppIconRenderer.CreateTrayIcon(false);

            Panel badge = new Panel();
            badge.Location = new Point(20, 18);
            badge.Size = new Size(44, 44);
            badge.BackColor = Color.Transparent;
            badge.Paint += delegate(object s, PaintEventArgs pe) { AppIconRenderer.DrawAppBadge(pe.Graphics, new Rectangle(0, 0, 44, 44), _theme); };
            Controls.Add(badge);

            Label title = new Label();
            title.Text = Localizer.T(_isUpdate ? "setup.title_update" : "setup.title_install") + " " + AppVersion.Badge;
            title.Font = new Font("Segoe UI", 14.0F, FontStyle.Bold);
            title.AutoSize = true;
            title.Location = new Point(76, 16);
            Controls.Add(title);

            Label sub = new Label();
            sub.Text = Localizer.T("setup.subtitle");
            sub.ForeColor = _theme.TextSecondary;
            sub.AutoSize = true;
            sub.Location = new Point(77, 44);
            Controls.Add(sub);

            RoundedCardPanel card = new RoundedCardPanel(_theme);
            card.Location = new Point(20, 78);
            card.Size = new Size(420, 148);

            Label lblPath = new Label();
            lblPath.Text = Localizer.T("setup.path_label") + ": " + _installDir;
            lblPath.ForeColor = _theme.TextMuted;
            lblPath.BackColor = _theme.CardBg;
            lblPath.Location = new Point(14, 10);
            lblPath.Size = new Size(392, 18);
            card.Controls.Add(lblPath);

            SettingRowControl r1 = new SettingRowControl(_theme, SettingIconKind.Shortcut, Localizer.T("setup.opt_shortcut"), null, true, 418);
            r1.Location = new Point(1, 30);
            r1.Toggle.SetCheckedSilently(true);
            _tglShortcut = r1.Toggle;
            card.Controls.Add(r1);

            SettingRowControl r2 = new SettingRowControl(_theme, SettingIconKind.Autostart, Localizer.T("setup.opt_autostart"), null, true, 418);
            r2.Location = new Point(1, 68);
            r2.Toggle.SetCheckedSilently(false);
            _tglAutostart = r2.Toggle;
            card.Controls.Add(r2);

            SettingRowControl r3 = new SettingRowControl(_theme, SettingIconKind.Launch, Localizer.T("setup.opt_launch"), null, false, 418);
            r3.Location = new Point(1, 106);
            r3.Toggle.SetCheckedSilently(true);
            _tglLaunch = r3.Toggle;
            card.Controls.Add(r3);
            Controls.Add(card);

            ModernButton btnCancel = new ModernButton(_theme);
            btnCancel.Text = Localizer.T("setup.btn_cancel");
            btnCancel.Location = new Point(348, 240);
            btnCancel.Size = new Size(92, 34);
            btnCancel.Click += delegate { Close(); };
            Controls.Add(btnCancel);

            ModernButton btnInstall = new ModernButton(_theme);
            btnInstall.IsPrimary = true;
            btnInstall.Text = Localizer.T(_isUpdate ? "setup.btn_update" : "setup.btn_install");
            btnInstall.Location = new Point(214, 240);
            btnInstall.Size = new Size(124, 34);
            btnInstall.Click += delegate
            {
                try
                {
                    InstallEngine.PerformInstall(_installDir, true, _tglShortcut.Checked, _tglAutostart.Checked, _tglLaunch.Checked);
                    MessageBox.Show(this, Localizer.T(_isUpdate ? "setup.done_update" : "setup.done_install"), "DropShelf", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, ex.Message, Localizer.T("setup.error_title"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            };
            Controls.Add(btnInstall);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ThemePalette.ApplyWindowChrome(Handle, _theme.IsDark);
        }
    }

    internal static class SetupProgram
    {
        [STAThread]
        private static int Main(string[] args)
        {
            bool silent = false;
            bool uninstall = false;
            bool noStart = false;
            bool noRegister = false;
            string dir = InstallEngine.GetDefaultInstallDir();

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                if (string.Equals(a, "--silent", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (string.Equals(a, "--uninstall", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (string.Equals(a, "--no-start", StringComparison.OrdinalIgnoreCase)) noStart = true;
                else if (string.Equals(a, "--no-register", StringComparison.OrdinalIgnoreCase)) noRegister = true;
                else if (string.Equals(a, "--dir", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length) { dir = args[i + 1]; i++; }
            }

            if (silent)
            {
                if (uninstall) InstallEngine.PerformUninstall(dir, !noRegister, false);
                else InstallEngine.PerformInstall(dir, !noRegister, !noRegister, false, !noStart);
                return 0;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Localizer.SetLanguage("Auto");

            if (uninstall)
            {
                if (MessageBox.Show(Localizer.T("uninstall.confirm"), Localizer.T("uninstall.title"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    InstallEngine.PerformUninstall(dir, !noRegister, false);
                    MessageBox.Show(Localizer.T("uninstall.done"), Localizer.T("uninstall.title"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                return 0;
            }

            using (SetupForm form = new SetupForm()) Application.Run(form);
            return 0;
        }
    }
}
