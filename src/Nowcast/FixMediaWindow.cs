using System;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Nowcast
{
    internal sealed class FixMediaWindow : Window
    {
        readonly Engine engine;
        readonly TextBox title = Field(128), artist = Field(128), album = Field(128), url = Field(256);
        readonly CheckBox local = new CheckBox { Content = "Использовать выбранный файл обложки" };
        readonly TextBlock status = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 14, 0, 0) };
        readonly TextBlock source = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 16) };
        readonly StackPanel editor = new StackPanel();
        readonly DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        object selection;

        internal FixMediaWindow(Shell owner, Engine engine)
        {
UiLanguage.Observe(this);
            this.engine = engine;
            Owner = owner;
            Title = UiLanguage.T("Редактор медиа · Nowcast Fix");
            Width = 550;
            Height = 715;
            MinWidth = 440;
            MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Resources.MergedDictionaries.Add(owner.Resources);
            Background = (Brush)owner.Resources["Workspace"];
            Foreground = (Brush)owner.Resources["Ink"];
            FontFamily = new FontFamily("Segoe UI");
            FontSize = 14;
            var body = new StackPanel { Margin = new Thickness(24) };
            body.Children.Add(new TextBlock { Text = "Редактор текущего медиа", FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 12) });
            body.Children.Add(source);
            body.Children.Add(editor);
            AddField("Название", title);
            var rules = new WrapPanel();
            rules.Children.Add(Action("Запомнить обрезку", Remember));
            rules.Children.Add(Action("Удалить правило", Forget));
            editor.Children.Add(rules);
            AddField("Исполнитель", artist);
            AddField("Альбом", album);
            AddField("Прямая HTTPS-ссылка на обложку", url);
            local.Margin = new Thickness(0, 14, 0, 6);
            editor.Children.Add(local);
            editor.Children.Add(Action("Выбрать файл обложки…", PickPicture));
            editor.Children.Add(new TextBlock { Text = "Файл общий с запасной обложкой в настройках. Ссылка имеет приоритет.", TextWrapping = TextWrapping.Wrap, Opacity = .65, Margin = new Thickness(0, 6, 0, 12) });
            var actions = new WrapPanel();
            actions.Children.Add(Action("Применить", Apply));
            actions.Children.Add(Action("Сбросить", Reset));
            editor.Children.Add(actions);
            body.Children.Add(status);
            Content = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            timer.Tick += delegate { Refresh(); };
            Closed += delegate { timer.Stop(); };
            timer.Start();
            Refresh();
        }

        static TextBox Field(int max)
        {
            return new TextBox { MaxLength = max, MinHeight = 32, VerticalContentAlignment = VerticalAlignment.Center };
        }

        void AddField(string label, TextBox field)
        {
            editor.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 12, 0, 6), Opacity = .75 });
            AutomationProperties.SetName(field, label);
            editor.Children.Add(field);
        }

        Button Action(string label, Action action)
        {
            var button = new Button { Content = label, Margin = new Thickness(0, 6, 8, 0), Padding = new Thickness(12, 7, 12, 7) };
            button.Click += delegate { action(); };
            return button;
        }

        void Refresh()
        {
            var snapshot = engine.Preview;
            var next = snapshot == null ? null : snapshot.Selection;
            editor.IsEnabled = next != null;
            source.Text = next == null ? "Включите музыку или видео и выберите медиа-активность." : snapshot.Track.Source.Name + " · " + snapshot.Track.Title;
            if (selection == next) return;
            selection = next;
            Fill(snapshot == null ? null : snapshot.Track, snapshot == null ? null : snapshot.Edit);
        }

        void Fill(Track track, MediaEdit edit)
        {
            title.Text = track == null ? "" : track.Title;
            artist.Text = track == null ? "" : track.Artist;
            album.Text = track == null ? "" : track.Album;
            url.Text = edit == null ? "" : edit.PictureUrl ?? "";
            local.IsChecked = edit != null && edit.UseLocalPicture;
            status.Text = "";
        }

        void Apply()
        {
            if (title.Text.Trim().Length == 0) { status.Text = "Укажите название."; return; }
            var link = url.Text.Trim();
            Uri image;
            if (link != "" && (!Uri.TryCreate(link, UriKind.Absolute, out image) || image.Scheme != "https" || image.AbsoluteUri.Length > 256))
            { status.Text = "Введите прямую HTTPS-ссылку на изображение."; return; }
            var edit = new MediaEdit(selection, title.Text.Trim(), artist.Text.Trim(), album.Text.Trim(), link == "" ? null : link, local.IsChecked == true);
            status.Text = engine.EditMedia(selection, edit) ? "Изменения применены к текущему треку." : "Трек уже сменился.";
        }

        void Reset()
        {
            var snapshot = engine.Preview;
            if (!engine.EditMedia(selection, null)) return;
            var raw = snapshot.Original;
            Fill(raw.WithMetadata(engine.TitleRules.Clean(raw), raw.Artist, raw.Album), null);
            status.Text = "Данные восстановлены.";
        }

        void Remember()
        {
            var snapshot = engine.Preview;
            if (snapshot == null || snapshot.Selection != selection || selection == null) return;
            var rule = TitleRule.Learn(snapshot.Original, title.Text.Trim());
            if (rule == null) { status.Text = "Оставьте часть исходного названия, убрав текст с начала или конца."; return; }
            try { engine.TitleRules.Add(rule); Apply(); status.Text = "Правило сохранено для будущих названий этого приложения."; }
            catch (Exception error) { Error(error); }
        }

        void Forget()
        {
            var snapshot = engine.Preview;
            if (snapshot == null || snapshot.Selection != selection || selection == null) return;
            try
            {
                if (!engine.TitleRules.RemoveMatch(snapshot.Original)) { status.Text = "Для этого названия нет сохранённого правила."; return; }
                title.Text = engine.TitleRules.Clean(snapshot.Original);
                Apply();
                status.Text = "Правило удалено.";
            }
            catch (Exception error) { Error(error); }
        }

        void PickPicture()
        {
            var picker = new OpenFileDialog { Filter = UiLanguage.T("Изображения|*.png;*.jpg;*.jpeg;*.gif;*.bmp;*.webp") };
            if (picker.ShowDialog(this) != true) return;
            try
            {
                var bytes = CoverImage.FromFile(picker.FileName);
                Directory.CreateDirectory(Log.Folder);
                File.WriteAllBytes(Settings.FallbackPicturePath, bytes);
                local.IsChecked = true;
                url.Text = "";
                status.Text = "Файл выбран. Нажмите «Применить».";
            }
            catch (Exception error) { Error(error); }
        }

        void Error(Exception error)
        {
            Log.Write("Media editor: " + error.GetType().Name);
            status.Text = "Не удалось сохранить изменения. Проверьте доступ к файлам.";
        }
    }
}

