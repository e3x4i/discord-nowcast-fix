using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using Strings = Nowcast.Text;

namespace Nowcast
{
    sealed class MainForm : Form
    {
        readonly Engine engine;
        readonly Timer refresh = new Timer { Interval = 500 };
        readonly Label current = new Label { AutoSize = true, MaximumSize = new Size(760, 0), Margin = new Padding(0, 2, 0, 2) };
        readonly Label feedback = SettingsForm.Note("");
        readonly TextBox title = Field(), artist = Field(), album = Field(), url = Field();
        readonly Theme.CheckBox local = new Theme.CheckBox { Text = L("Взять выбранный файл", "Use selected image file") };
        readonly Label emptyPreview = SettingsForm.Note(L("Включите медиа для предпросмотра.", "Play media to see its Discord preview."));
        readonly StatusPreview preview = new StatusPreview();
        readonly FlowLayoutPanel editor = new WindowPanel();
        readonly Button forgetRule;
        object selection;

        public MainForm(Engine engine, Action settings, Action own, Action exit)
        {
            this.engine = engine;
            Text = "Discord Nowcast";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Back;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Font;
            var area = Screen.PrimaryScreen.WorkingArea;
            ClientSize = new Size(Math.Min(875, area.Width - 36), Math.Min(800, area.Height - 56));
            MinimumSize = new Size(620, 480);


            var content = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(22, 12, 22, 18) };
            var brand = new Label { Text = "Nowcast", AutoSize = true, Font = new Font(Font.FontFamily, 24, FontStyle.Bold), Margin = new Padding(1, 0, 0, 12) };
            content.Controls.Add(brand, 0, 0);
            content.SetColumnSpan(brand, 2);

            var playing = new WindowPanel { Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 0, 12) };
            playing.Controls.Add(WindowTitle(L("Активное медиа", "Now playing")));
            current.Font = new Font(Font.FontFamily, 13, FontStyle.Bold);
            playing.Controls.Add(current);
            content.Controls.Add(playing, 0, 1);
            content.SetColumnSpan(playing, 2);

            editor.Margin = new Padding(0, 0, 12, 0);
            editor.Controls.Add(WindowTitle(L("Редактор медиа", "Media editor")));
            editor.Controls.Add(SettingsForm.Note(L("Правки действуют, пока выбран этот трек.", "Edits apply while this track is selected.")));
            AddField(L("Название", "Title"), title);
            var titleActions = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            titleActions.Controls.Add(Button(L("Запомнить обрезку", "Remember trim"), RememberTrim));
            forgetRule = Button(L("Удалить правило", "Forget rule"), ForgetTrim);
            titleActions.Controls.Add(forgetRule);
            editor.Controls.Add(titleActions);
            AddField(L("Исполнитель", "Artist"), artist);
            AddField(L("Альбом", "Album"), album);
            url.MaxLength = 256;
            AddField(L("Ссылка на обложку (HTTPS)", "Cover image URL (HTTPS)"), url);
            editor.Controls.Add(local);
            var fileHint = SettingsForm.Note(L("Файл общий с запасной картинкой в настройках. Ссылка имеет приоритет.", "The file is shared with the fallback image in Settings. The URL takes priority."));
            editor.Controls.Add(fileHint);
            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            var apply = Button(L("Применить", "Apply"), Apply, true);
            buttons.Controls.Add(apply);
            buttons.Controls.Add(Button(L("Сбросить", "Reset"), ResetEdit));
            editor.Controls.Add(buttons);
            editor.Controls.Add(feedback);
            content.Controls.Add(editor, 0, 2);

            var side = new FlowLayoutPanel
            {
                AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Margin = Padding.Empty,
            };
            var card = new WindowPanel { MinimumSize = new Size(424, 0), Margin = new Padding(0, 0, 0, 12) };
            card.Controls.Add(WindowTitle(L("Предпросмотр Discord", "Discord preview")));
            card.Controls.Add(preview);
            card.Controls.Add(emptyPreview);
            side.Controls.Add(card);

            var cover = new WindowPanel { MinimumSize = new Size(424, 0), Margin = Padding.Empty };
            cover.Controls.Add(WindowTitle(L("Свой файл обложки", "Custom cover file")));
            cover.Controls.Add(new PicturePicker(Settings.FallbackPicturePath, "Fallback picture"));
            side.Controls.Add(cover);
            content.Controls.Add(side, 1, 2);

            var dock = new WindowPanel
            {
                FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(8), Anchor = AnchorStyles.None,
                Margin = new Padding(0, 14, 0, 0),
            };
            dock.Controls.Add(Button(Strings.Settings, settings));
            dock.Controls.Add(Button(Strings.OwnStatus, own));
            dock.Controls.Add(Button(Strings.Exit, exit));
            foreach (Control item in dock.Controls) item.Margin = new Padding(3, 0, 3, 0);
            var dockHost = new TableLayoutPanel
            {
                Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 1, Padding = new Padding(0, 0, 0, 12),
            };
            dockHost.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            dockHost.Controls.Add(dock, 0, 0);
            var workspace = new Panel { Dock = DockStyle.Fill, AutoScroll = true };
            workspace.Controls.Add(content);
            Controls.Add(workspace);
            Controls.Add(dockHost);
            AcceptButton = apply;
            Theme.DarkTitleBar(this);

            foreach (var input in new[] { title, artist, album, url })
                input.TextChanged += delegate { if (selection != null) feedback.Text = ""; };
            local.CheckedChanged += delegate { if (selection != null) feedback.Text = ""; };
            refresh.Tick += delegate { RefreshMedia(); };
            refresh.Start();
            RefreshMedia();
        }

        static string L(string ru, string en) { return Strings.Ru ? ru : en; }

        static Label WindowTitle(string title)
        {
            return new Label
            {
                AutoSize = true, Text = title, Font = new Font("Consolas", 10, FontStyle.Bold),
                ForeColor = Theme.Text, Margin = new Padding(0, 0, 0, 12),
            };
        }

        sealed class WindowPanel : FlowLayoutPanel
        {
            public WindowPanel()
            {
                DoubleBuffered = true;
                ResizeRedraw = true;
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                FlowDirection = FlowDirection.TopDown;
                WrapContents = false;
                Anchor = AnchorStyles.Top | AnchorStyles.Left;
                Padding = new Padding(15);
                BackColor = Theme.Surface;
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(Parent == null ? Theme.Back : Parent.BackColor);
                if (Width < 2 || Height < 2) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var outline = Theme.Rounded(new Rectangle(0, 0, Width - 1, Height - 1), 12))
                using (var surface = new SolidBrush(BackColor))
                using (var border = new Pen(Theme.Border))
                {
                    e.Graphics.FillPath(surface, outline);
                    e.Graphics.DrawPath(border, outline);
                }
            }
        }

        static TextBox Field()
        {
            return new TextBox { Width = 315, MaxLength = 128, BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
        }

        static Button Button(string label, Action click, bool primary = false)
        {
            var button = OwnForm.Flat(label, primary);
            button.Margin = new Padding(0, 0, 8, 6);
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.BorderColor = Theme.Border;
            if (primary)
            {
                button.BackColor = Theme.Text;
                button.ForeColor = Theme.Back;
                button.FlatAppearance.MouseOverBackColor = Theme.Muted;
                button.FlatAppearance.MouseDownBackColor = Theme.Muted;
            }
            button.Click += delegate { click(); };
            return button;
        }

        void AddField(string label, TextBox field)
        {
            var caption = SettingsForm.Note(label);
            caption.Margin = new Padding(0, 9, 0, 3);
            editor.Controls.Add(caption);
            field.AccessibleName = label;
            editor.Controls.Add(field);
        }

        void Fill(Track track, MediaEdit edit)
        {
            title.Text = track == null ? "" : track.Title;
            artist.Text = track == null ? "" : track.Artist;
            album.Text = track == null ? "" : track.Album;
            url.Text = edit == null ? "" : edit.PictureUrl ?? "";
            local.Checked = edit != null && edit.UseLocalPicture;
            feedback.Text = "";
        }

        void RefreshMedia()
        {
            var snapshot = engine.Preview;
            var original = snapshot == null ? null : snapshot.Original;
            var next = snapshot == null ? null : snapshot.Selection;
            current.Text = original == null ? engine.Status : Engine.Describe(original);
            editor.Enabled = next != null;
            forgetRule.Visible = original != null && engine.TitleRules.HasMatch(original);
            if (selection != next)
            {
                selection = next;
                Fill(snapshot == null ? null : snapshot.Track, snapshot == null ? null : snapshot.Edit);
            }

            var track = snapshot == null ? null : snapshot.Track;
            var edit = snapshot == null ? null : snapshot.Edit;
            var path = edit != null && edit.UseLocalPicture && edit.PictureUrl == null && File.Exists(Settings.FallbackPicturePath)
                ? Settings.FallbackPicturePath : null;
            var image = snapshot == null ? null : snapshot.Image;
            preview.Visible = track != null;
            emptyPreview.Visible = track == null;
            if (track != null)
                preview.Render(StatusPreviewModel.Music(track, engine.Settings, image != null || path != null, snapshot.Lyric), path, image);
        }

        void Apply()
        {
            var name = title.Text.Trim();
            if (name.Length == 0)
            {
                feedback.Text = L("Укажите название.", "Enter a title.");
                title.Focus();
                return;
            }

            var link = url.Text.Trim();
            Uri picture = null;
            if (link.Length != 0 && (!Uri.TryCreate(link, UriKind.Absolute, out picture) || picture.Scheme != Uri.UriSchemeHttps || picture.AbsoluteUri.Length > 256))
            {
                feedback.Text = L("Введите прямую HTTPS-ссылку на картинку.", "Enter a direct HTTPS image URL.");
                url.Focus();
                return;
            }

            var edit = new MediaEdit(selection, name, artist.Text.Trim(), album.Text.Trim(), picture == null ? null : picture.AbsoluteUri, local.Checked);
            feedback.Text = engine.EditMedia(selection, edit)
                ? L("Изменения применены.", "Edits applied.")
                : L("Трек сменился.", "The track changed.");
        }

        void ResetEdit()
        {
            var snapshot = engine.Preview;
            if (!engine.EditMedia(selection, null)) return;
            Fill(snapshot.Original, null);
            title.Text = engine.TitleRules.Clean(snapshot.Original);
            feedback.Text = L("Исходные данные восстановлены.", "Original metadata restored.");
        }

        void RememberTrim()
        {
            var snapshot = engine.Preview;
            if (snapshot == null || snapshot.Selection != selection || selection == null) return;
            var rule = TitleRule.Learn(snapshot.Original, title.Text.Trim());
            if (rule == null)
            {
                feedback.Text = L("Оставьте часть исходного названия, убрав текст с начала или конца.",
                    "Keep part of the original title by removing text from the start or end.");
                return;
            }
            try
            {
                engine.TitleRules.Add(rule);
                var edit = snapshot.Edit;
                if (edit != null)
                    engine.EditMedia(selection, new MediaEdit(selection, title.Text.Trim(), edit.Artist, edit.Album, edit.PictureUrl, edit.UseLocalPicture));
                else engine.RefreshMedia();
                feedback.Text = L("Правило сохранено для этого приложения.", "Trim saved for this app.");
            }
            catch (IOException e) { ShowRuleError(e); }
            catch (UnauthorizedAccessException e) { ShowRuleError(e); }
        }

        void ForgetTrim()
        {
            var snapshot = engine.Preview;
            if (snapshot == null || snapshot.Selection != selection || selection == null) return;
            try
            {
                if (!engine.TitleRules.RemoveMatch(snapshot.Original)) return;
                var cleaned = engine.TitleRules.Clean(snapshot.Original);
                var edit = snapshot.Edit;
                if (edit != null)
                    engine.EditMedia(selection, new MediaEdit(selection, cleaned, edit.Artist, edit.Album, edit.PictureUrl, edit.UseLocalPicture));
                else engine.RefreshMedia();
                title.Text = cleaned;
                feedback.Text = L("Правило удалено.", "Trim rule removed.");
            }
            catch (IOException e) { ShowRuleError(e); }
            catch (UnauthorizedAccessException e) { ShowRuleError(e); }
        }

        void ShowRuleError(Exception error)
        {
            Log.Write("Title rules could not be saved: " + error.Message);
            feedback.Text = L("Не удалось сохранить правила.", "Could not save title rules.");
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) refresh.Dispose();
            base.Dispose(disposing);
        }
    }
}
