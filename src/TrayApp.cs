using System;
using System.Drawing;
using System.Windows.Forms;

namespace Nowcast
{
    // The icon by the clock and its menu. Seen only on this computer.
    class TrayApp : ApplicationContext
    {
        readonly Engine engine = new Engine();
        readonly NotifyIcon icon = new NotifyIcon();
        readonly ContextMenuStrip menu = new ContextMenuStrip();
        // A window-less control to get back to the UI thread from the engine.
        readonly Control ui = new Control();

        readonly ToolStripMenuItem statusItem = new ToolStripMenuItem { Enabled = false };
        readonly ToolStripMenuItem hideItem = new ToolStripMenuItem(Text.HideHour);
        readonly ToolStripMenuItem sourcesItem = new ToolStripMenuItem(Text.Sources);
        readonly ToolStripMenuItem sessionsItem = new ToolStripMenuItem(Text.WhatWindowsSees);
        readonly ToolStripMenuItem autostartItem = new ToolStripMenuItem(Text.Autostart) { CheckOnClick = true };
        readonly ToolStripMenuItem ownItem = new ToolStripMenuItem(Text.OwnStatus);
        MainForm mainForm;
        SettingsForm settingsForm;
        OwnForm ownForm;

        public TrayApp(bool windowsStartup)
        {
            ui.CreateControl();
            // Dark, like Discord: the menu and every submenu.
            ToolStripManager.Renderer = new Theme.MenuRenderer();

            hideItem.Click += delegate
            {
                if (DateTime.Now < engine.HiddenUntil) engine.Show();
                else engine.Hide(TimeSpan.FromHours(1));
            };
            autostartItem.Click += delegate
            {
                if (autostartItem.Checked) Startup.Enable();
                else Startup.Disable();
            };
            ownItem.Click += delegate { ShowOwn(); };
            sessionsItem.DropDownItems.Add(new ToolStripMenuItem(Text.NoSessions) { Enabled = false });

            menu.Items.Add(Text.OpenMain, null, delegate { ShowMain(); });
            menu.Items.Add(statusItem);
            menu.Items.Add(hideItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(sourcesItem);
            menu.Items.Add(sessionsItem);
            menu.Items.Add(autostartItem);
            menu.Items.Add(ownItem);
            menu.Items.Add(Text.Settings, null, delegate { ShowSettings(); });
            menu.Items.Add(Text.OpenLog, null, delegate { Program.Open("notepad.exe", Log.FilePath); });
            menu.Items.Add(Text.CopyDiagnostics, null, delegate { CopyDiagnostics(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Text.GitHub, null, delegate { Program.Open("https://github.com/" + Program.Repo, null); });
            menu.Items.Add(Text.Exit, null, delegate { ExitThread(); });
            menu.Opening += delegate { RefreshMenu(); };
            menu.ShowItemToolTips = true;
            sessionsItem.DropDown.ShowItemToolTips = true;

            icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            icon.Text = "discord-nowcast";
            icon.ContextMenuStrip = menu;
            icon.MouseUp += (sender, e) =>
            {
                if (e.Button != MouseButtons.Left) return;
                ShowMain();
            };
            icon.Visible = true;

            engine.Changed += delegate
            {
                if (ui.IsHandleCreated) ui.BeginInvoke(new Action(RefreshStatus));
            };

            if (!windowsStartup && Startup.IsNewInstall) icon.ShowBalloonTip(8000, "discord-nowcast", Text.Running, ToolTipIcon.Info);
            Startup.Install(windowsStartup);

            engine.Start();
            if (Startup.ShowMainWindow(windowsStartup, engine.Settings)) ShowMain();
        }

        void ShowMain()
        {
            if (mainForm == null || mainForm.IsDisposed)
                mainForm = new MainForm(engine, ShowSettings, ShowOwn, ExitThread);
            mainForm.Show();
            if (mainForm.WindowState == FormWindowState.Minimized) mainForm.WindowState = FormWindowState.Normal;
            mainForm.Activate();
        }

        void RefreshStatus()
        {
            statusItem.Text = engine.Status;
            // The tooltip holds at most 63 characters.
            var tip = "discord-nowcast\n" + engine.Status;
            icon.Text = tip.Length > 63 ? tip.Substring(0, 62) + "…" : tip;
        }

        void RefreshMenu()
        {
            RefreshStatus();
            hideItem.Text = DateTime.Now < engine.HiddenUntil ? Text.ShowAgain : Text.HideHour;
            autostartItem.Checked = Startup.IsEnabled;
            ownItem.Checked = engine.Settings.Own;

            RefreshSources();

            sessionsItem.DropDownItems.Clear();
            foreach (var track in engine.Sessions)
            {
                var line = Engine.Describe(track) + " (" + (track.IsPlaying ? Text.Playing : Text.Paused) + ")";
                // A click copies the app ID, which a "player not recognized" report needs.
                var app = track.App;
                sessionsItem.DropDownItems.Add(new ToolStripMenuItem(line, null, delegate { Clipboard.SetText(app); }) { ToolTipText = app });
            }
            if (sessionsItem.DropDownItems.Count == 0)
            {
                sessionsItem.DropDownItems.Add(new ToolStripMenuItem(Text.NoSessions) { Enabled = false });
            }
        }

        // One window at a time: a second click brings the open one forward.
        void ShowSettings()
        {
            if (settingsForm == null || settingsForm.IsDisposed) settingsForm = new SettingsForm(engine);
            settingsForm.ShowAgain();
        }

        void ShowOwn()
        {
            if (ownForm == null || ownForm.IsDisposed) ownForm = new OwnForm();
            ownForm.ShowAgain();
        }

        // A checkbox per source: a cleared box keeps that app out of the status.
        void RefreshSources()
        {
            sourcesItem.DropDownItems.Clear();
            foreach (var choice in engine.Settings.SourceChoices(engine.Sessions))
            {
                AddSource(choice.Name, choice.App, choice.IsShown);
            }
            if (sourcesItem.DropDownItems.Count == 0)
            {
                sourcesItem.DropDownItems.Add(new ToolStripMenuItem(Text.NoSessions) { Enabled = false });
            }
        }

        void AddSource(string name, string app, bool isShown)
        {
            var item = new ToolStripMenuItem(name) { Checked = isShown, CheckOnClick = true };
            item.Click += delegate
            {
                // From the file as it is now, so edits made by hand are kept.
                var settings = Settings.Load();
                settings.SetHidden(app, name, !item.Checked);
                settings.Save();
            };
            sourcesItem.DropDownItems.Add(item);
        }

        // One text with all a support question needs, for the help forum.
        void CopyDiagnostics()
        {
            try
            {
                Clipboard.SetText(Diagnostics.Build(engine));
                Say(Text.DiagnosticsCopied);
            }
            catch (Exception e)
            {
                Log.Write("Diagnostics not copied: " + e.Message);
                Say(string.Format(Text.UpdateFailed, e.Message));
            }
        }

        void Say(string text)
        {
            icon.ShowBalloonTip(6000, "discord-nowcast", text, ToolTipIcon.Info);
        }

        protected override void ExitThreadCore()
        {
            icon.Visible = false;
            if (mainForm != null) mainForm.Dispose();
            engine.Stop();
            icon.Dispose();
            base.ExitThreadCore();
        }
    }
}
