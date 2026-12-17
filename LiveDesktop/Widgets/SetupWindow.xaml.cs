using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using LiveDesktop.Core;
using Shape = LiveDesktop.Core.Shape;

namespace LiveDesktop.Widgets
{
    /// <summary>The setup wizard on first launch, used as "Settings" afterwards.</summary>
    public partial class SetupWindow : Window
    {
        internal Config Result { get; private set; }

        /// <summary>The user switched the language: the app reopens the wizard (with the same choices) in the new language.</summary>
        internal bool RestartForLanguage { get; private set; }
        internal Config Draft { get { return _c; } }
        internal int CurrentStep { get { return _step; } }

        readonly Config _c;
        readonly bool _firstRun;
        int _step = 1;
        PasswordBox _vaultPassword1, _vaultPassword2;
        readonly Dictionary<string, Func<Shape>> _areas = new Dictionary<string, Func<Shape>>(); // areas of the enabled features
        bool _ready;

        internal SetupWindow(Config current, bool firstRun, int startStep = 1)
        {
            InitializeComponent();
            _c = current;
            _firstRun = firstRun;
            if (firstRun && startStep == 1 && !Config.IsSetupDone && !_c.Pocket && !_c.SidePanel && !_c.Vault && !_c.Folders && !_c.Games && !_c.Screensaver)
            {   // suggested defaults for a first setup
                _c.Pocket = _c.SidePanel = true;
            }
            PickPocket.IsChecked = _c.Pocket; PickVault.IsChecked = _c.Vault; PickSidePanel.IsChecked = _c.SidePanel;
            PickFolders.IsChecked = _c.Folders; PickGames.IsChecked = _c.Games; PickScreensaver.IsChecked = _c.Screensaver;
            VideoVolumeSlider.Value = _c.VideoVolume;
            WriteVideoVolume();
            PickStartup.IsChecked = _c.StartWithWindows;
            if (!string.IsNullOrEmpty(_c.Video)) { BackgroundVideo.IsChecked = true; VideoText.Text = Lang.T("Video: ", "Video: ") + Path.GetFileName(_c.Video); }
            Title = firstRun ? Lang.T("Canlı Masaüstü - Kurulum", "Live Desktop - Setup") : Lang.T("Canlı Masaüstü - Ayarlar", "Live Desktop - Settings");
            (Lang.Turkish ? LangTurkish : LangEnglish).IsChecked = true;

            // Theme preview: go back to the saved theme if the user cancels
            string oldTheme = Themes.Find(Storage.Get("tema") ?? Themes.Default).Id;
            double oldOpacity = Config.GetNumber("tema.saydamlik", 0.85);
            Closed += (s, e) => { if (DialogResult != true && !RestartForLanguage) Themes.Apply(oldTheme, oldOpacity); };
            OpacitySlider.Value = _c.Opacity;
            BuildThemes();
            ShowStep(startStep, 0);
            _ready = true;
        }

        // ---------- Language ----------

        void Language_Changed(object s, RoutedEventArgs e)
        {
            if (!_ready) return;
            string code = LangTurkish.IsChecked == true ? "tr" : "en";
            if ((code == "tr") == Lang.Turkish) return;
            ReadStep1(); // keep what was chosen so far
            _c.Language = code;
            Lang.Apply(code);
            RestartForLanguage = true;
            DialogResult = false; // the app reopens the wizard in the new language
        }

        // ---------- Page transitions ----------

        void ShowStep(int step, int direction)
        {
            _step = step;
            ErrorText.Text = "";
            var pages = new FrameworkElement[] { Page1, Page2, Page3 };
            for (int i = 0; i < 3; i++) pages[i].Visibility = i == step - 1 ? Visibility.Visible : Visibility.Collapsed;
            var dots = new[] { Dot1, Dot2, Dot3 };
            for (int i = 0; i < 3; i++)
                dots[i].SetResourceReference(Border.BackgroundProperty, i < step ? "Accent" : "SurfaceHi");

            StepText.Text = new[]
            {
                Lang.T("1/3 · Hangi özellikleri istiyorsun?", "1/3 · Which features do you want?"),
                Lang.T("2/3 · Masaüstünde yerlerini seç", "2/3 · Pick their places on the desktop"),
                Lang.T("3/3 · Görünüm ve özet", "3/3 · Look and summary")
            }[step - 1];
            BackButton.Visibility = step == 1 ? Visibility.Hidden : Visibility.Visible;
            NextButton.Content = step == 3 ? (_firstRun ? Lang.T("Kurulumu tamamla ✓", "Finish setup ✓") : Lang.T("Kaydet ✓", "Save ✓")) : Lang.T("İleri →", "Next →");
            if (step == 2) BuildAreas();
            if (step == 3) WriteSummary();

            // Slide-in effect
            var page = pages[step - 1];
            var shift = new TranslateTransform();
            page.RenderTransform = shift;
            if (direction != 0)
            {
                shift.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(60 * direction, 0, TimeSpan.FromMilliseconds(320))
                { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
                page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(260)));
            }
        }

        void ReadStep1()
        {
            _c.Pocket = PickPocket.IsChecked == true; _c.Vault = PickVault.IsChecked == true; _c.SidePanel = PickSidePanel.IsChecked == true;
            _c.Folders = PickFolders.IsChecked == true; _c.Games = PickGames.IsChecked == true; _c.Screensaver = PickScreensaver.IsChecked == true;
            _c.StartWithWindows = PickStartup.IsChecked == true;
            if (BackgroundWindows.IsChecked == true) _c.Video = "";
        }

        void Next_Click(object s, RoutedEventArgs e)
        {
            if (_step == 1)
            {
                bool wantsVideo = BackgroundVideo.IsChecked == true;
                ReadStep1();
                if (wantsVideo && string.IsNullOrEmpty(_c.Video)) { Error(Lang.T("Video duvar kağıdı için önce bir video seç.", "Choose a video first for the video wallpaper.")); return; }
                if (!(_c.Pocket || _c.Vault || _c.SidePanel || _c.Folders || _c.Games || _c.Screensaver)) { Error(Lang.T("En az bir özellik seç.", "Pick at least one feature.")); return; }
                ShowStep(2, 1);
            }
            else if (_step == 2)
            {
                if (_c.Folders && (_c.FolderList.Count == 0 || _c.FoldersArea == null))
                { Error(Lang.T("Klasör kısayolu için en az bir klasör ekle ve alanı seç.", "For the folder shortcut, add at least one folder and pick its area.")); return; }
                // A feature that was switched on again may have an old area that now overlaps another one
                var set = _areas.Where(a => a.Value() != null).ToList();
                for (int i = 0; i < set.Count; i++)
                    for (int j = i + 1; j < set.Count; j++)
                        if (Shape.Overlaps(set[i].Value(), set[j].Value()))
                        {
                            Error(Lang.T("\"" + set[i].Key + "\" ile \"" + set[j].Key + "\" alanları çakışıyor. Birini yeniden seç.",
                                         "The \"" + set[i].Key + "\" and \"" + set[j].Key + "\" areas overlap. Pick one of them again."));
                            return;
                        }
                if (_vaultPassword1 != null)
                {
                    if (_vaultPassword1.Password.Length < 4) { Error(Lang.T("Kasa şifresi en az 4 karakter olmalı.", "The vault password must be at least 4 characters.")); _vaultPassword1.Focus(); return; }
                    if (_vaultPassword1.Password != _vaultPassword2.Password) { Error(Lang.T("Kasa şifreleri birbirini tutmuyor.", "The vault passwords do not match.")); _vaultPassword2.Focus(); return; }
                }
                ShowStep(3, 1);
            }
            else
            {
                if (_c.Vault && _vaultPassword1 != null && !Vault.IsSetUp)
                {
                    Vault.Setup(_vaultPassword1.Password);
                    Vault.Lock();
                }
                _c.Save();
                Result = _c;
                DialogResult = true;
            }
        }

        void Back_Click(object s, RoutedEventArgs e) { if (_step > 1) ShowStep(_step - 1, -1); }
        void Cancel_Click(object s, RoutedEventArgs e) { DialogResult = false; }
        void Header_MouseDown(object s, MouseButtonEventArgs e) { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); }

        void Error(string message)
        {
            ErrorText.Text = message;
            Animations.Shake(ErrorText);
        }

        void VideoVolume_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_c == null) return; // during InitializeComponent
            _c.VideoVolume = Math.Round(e.NewValue, 2);
            WriteVideoVolume();
        }

        void WriteVideoVolume() { VideoVolumeText.Text = _c.VideoVolume <= 0 ? Lang.T("Sessiz", "Muted") : "%" + Math.Round(_c.VideoVolume * 100); }

        void ChooseVideo_Click(object s, RoutedEventArgs e)
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = Lang.T("Duvar kağıdı videosu seç", "Choose a wallpaper video"), Filter = Lang.T("Videolar", "Videos") + "|*.mp4;*.wmv;*.avi;*.mov;*.mkv" };
            if (dlg.ShowDialog(this) != true) return;
            _c.Video = dlg.FileName;
            VideoText.Text = "Video: " + Path.GetFileName(dlg.FileName);
            BackgroundVideo.IsChecked = true;
        }

        // ---------- Step 2: area cards ----------

        void BuildAreas()
        {
            AreaList.Children.Clear();
            _areas.Clear();
            if (!_c.Vault) _vaultPassword1 = _vaultPassword2 = null;
            string trayOnly = Lang.T("Seçmezsen sadece saatin yanındaki simgeden açılır.", "If you skip it, it opens only from the icon next to the clock.");
            if (_c.Pocket) AreaCard(Lang.T("🔒 Gizli dosya cebi", "🔒 Hidden file pocket"), trayOnly,
                () => _c.PocketArea, r => _c.PocketArea = r, null);
            if (_c.Vault) AreaCard(Lang.T("🛡️ Şifreli kasa", "🛡️ Encrypted vault"), trayOnly,
                () => _c.VaultArea, r => _c.VaultArea = r, VaultPasswordRow());
            if (_c.Folders) AreaCard(Lang.T("📁 Klasör kısayolu", "📁 Folder shortcut"),
                Lang.T("Klasörlerini ekle ve tıklanacak alanı seç. Alana tıklayınca hepsi bir panelde listelenir.", "Add your folders and pick the area to click. Clicking it lists them all in a panel."),
                () => _c.FoldersArea, r => _c.FoldersArea = r, FolderRows());
            if (_c.Games) AreaCard(Lang.T("🎮 Oyun başlatıcı", "🎮 Game launcher"), trayOnly,
                () => _c.GamesArea, r => _c.GamesArea = r, null);
            if (_c.SidePanel) InfoCard(Lang.T("🗂️ Yan panel", "🗂️ Side panel"),
                Lang.T("Alan seçmen gerekmez: ekranın kenarında ince bir tutamak durur. Fareyi üstüne götürünce simge şeridi açılır. Şeridin başındaki tutamaktan sürükleyerek kenar boyunca kaydırabilir ya da sol / sağ / üst kenara taşıyabilirsin.",
                       "No area needed: a thin handle sits on the screen edge. Hover it to open the icon strip. Drag the grip at the top of the strip to slide it along the edge or move it to the left / right / top edge."), null);
            if (_c.Screensaver) InfoCard(Lang.T("🌙 Ekran koruyucu", "🌙 Screensaver"),
                Lang.T("Alan seçmen gerekmez. Ne kadar süre boşta kalınca açılsın?", "No area needed. After how long idle should it start?"), ScreensaverRow());
        }

        void InfoCard(string title, string text, FrameworkElement extra)
        {
            var b = CardBox();
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("CardTitle") });
            sp.Children.Add(new TextBlock { Text = text, Style = (Style)FindResource("CardText") });
            if (extra != null) sp.Children.Add(extra);
            b.Child = sp;
            AreaList.Children.Add(b);
        }

        FrameworkElement ScreensaverRow()
        {
            var sp = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (int minutes in new[] { 1, 3, 5, 10, 15, 30, 60 })
            {
                int m = minutes;
                var r = new RadioButton { Content = Lang.T(m + " dk", m + " min"), GroupName = "Screensaver", Margin = new Thickness(0, 0, 14, 4), IsChecked = _c.ScreensaverMinutes == m, Cursor = Cursors.Hand };
                r.SetResourceReference(Control.ForegroundProperty, "Text");
                r.Checked += (s, e) => _c.ScreensaverMinutes = m;
                sp.Children.Add(r);
            }
            return sp;
        }

        /// <summary>Binds an element created in code to a theme color (updates when the theme changes).</summary>
        static T Themed<T>(T e, DependencyProperty property, string resource) where T : FrameworkElement
        {
            e.SetResourceReference(property, resource);
            return e;
        }

        static Border CardBox()
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(10), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 8),
                BorderThickness = new Thickness(1)
            };
            b.SetResourceReference(Border.BackgroundProperty, "Surface");
            b.SetResourceReference(Border.BorderBrushProperty, "SurfaceHi");
            return b;
        }

        void AreaCard(string title, string text, Func<Shape> read, Action<Shape> write, FrameworkElement extra)
        {
            _areas[title] = read;
            var box = CardBox();
            var dp = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(buttons, Dock.Right);
            var pick = new Button { Style = (Style)FindResource("PrimaryButton"), Padding = new Thickness(12, 6, 12, 6) };
            var clear = new Button { Content = Lang.T("Kaldır", "Remove"), Style = (Style)FindResource("SecondaryButton"), Margin = new Thickness(6, 0, 0, 0) };
            buttons.Children.Add(pick); buttons.Children.Add(clear);
            dp.Children.Add(buttons);

            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, Style = (Style)FindResource("CardTitle") });
            sp.Children.Add(new TextBlock { Text = text, Style = (Style)FindResource("CardText") });
            var status = new TextBlock { FontSize = 12, Margin = new Thickness(0, 4, 0, 0) };
            sp.Children.Add(status);
            if (extra != null) sp.Children.Add(extra);
            dp.Children.Add(sp);
            box.Child = dp;

            Action refresh = () =>
            {
                var shape = read();
                bool has = shape != null;
                string kind = !has ? "" : shape.Kind == ShapeKind.Ellipse ? Lang.T("daire/elips", "circle/ellipse")
                                           : shape.Kind == ShapeKind.Polygon ? Lang.T("özel şekil", "custom shape") : Lang.T("dikdörtgen", "rectangle");
                status.Text = !has ? Lang.T("Alan seçilmedi", "No area picked") : Lang.T("✓ Alan seçildi (" + kind + ")", "✓ Area picked (" + kind + ")");
                if (has) status.Foreground = new SolidColorBrush(Color.FromRgb(0x4C, 0xC2, 0x5E));
                else status.SetResourceReference(TextBlock.ForegroundProperty, "TextFaint");
                pick.Content = has ? Lang.T("Yeniden seç", "Pick again") : Lang.T("Alanı seç", "Pick area");
                clear.Visibility = has ? Visibility.Visible : Visibility.Collapsed;
            };
            pick.Click += (s, e) =>
            {
                var r = PickArea(title, read());
                if (r != null) { write(r); refresh(); }
            };
            clear.Click += (s, e) => { write(null); refresh(); };
            refresh();
            AreaList.Children.Add(box);
        }

        /// <summary>A password row if the vault is set up for the first time; an info line if it already exists.</summary>
        FrameworkElement VaultPasswordRow()
        {
            if (Vault.IsSetUp)
            {
                _vaultPassword1 = _vaultPassword2 = null;
                return new TextBlock
                {
                    Text = Lang.T("🔑 Kasa şifresi daha önce belirlenmiş. Kasayı açarken o şifreyi kullan.", "🔑 The vault password is already set. Use it to open the vault."),
                    Foreground = new SolidColorBrush(Color.FromRgb(0x7E, 0xE0, 0x8A)), FontSize = 12, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap
                };
            }
            var sp = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            sp.Children.Add(Themed(new TextBlock { Text = Lang.T("🔑 Kasa şifresini belirle (en az 4 karakter):", "🔑 Choose the vault password (at least 4 characters):"), FontSize = 12 }, TextBlock.ForegroundProperty, "Text"));
            Func<PasswordBox> box = () =>
            {
                var pb = new PasswordBox
                {
                    Height = 30, FontSize = 13, Padding = new Thickness(8, 4, 8, 4), Margin = new Thickness(0, 6, 0, 0), Width = 260,
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                pb.SetResourceReference(Control.BackgroundProperty, "SurfaceHi");
                pb.SetResourceReference(Control.ForegroundProperty, "Text");
                pb.SetResourceReference(PasswordBox.CaretBrushProperty, "Text");
                pb.SetResourceReference(Control.BorderBrushProperty, "Outline");
                return pb;
            };
            // The cards are rebuilt on every visit; keep the typed password
            string old1 = _vaultPassword1 != null ? _vaultPassword1.Password : "", old2 = _vaultPassword2 != null ? _vaultPassword2.Password : "";
            _vaultPassword1 = box(); _vaultPassword2 = box();
            _vaultPassword1.Password = old1; _vaultPassword2.Password = old2;
            sp.Children.Add(_vaultPassword1);
            sp.Children.Add(Themed(new TextBlock { Text = Lang.T("Tekrar:", "Again:"), FontSize = 11, Margin = new Thickness(0, 4, 0, 0) }, TextBlock.ForegroundProperty, "TextDim"));
            sp.Children.Add(_vaultPassword2);
            if (Vault.HasOrphanFiles)
                sp.Children.Add(new TextBlock
                {
                    Text = Lang.T("⚠ Kasa klasöründe eski şifreli dosyalar var ama bilgi dosyaları silinmiş. Bu dosyalar yeni şifreyle açılamaz; silinmezler, \"eski_...\" klasörüne taşınırlar.",
                                  "⚠ The vault folder has old encrypted files but their info file was deleted. They cannot be opened with a new password; they are not deleted but moved to an \"eski_...\" folder."),
                    Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x80, 0x80)), FontSize = 11, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap
                });
            sp.Children.Add(new TextBlock
            {
                Text = Lang.T("💡 Kasayı ilk açtığında 4 kurtarma resmi seçeceksin; şifreyi unutursan onlarla yenisini belirlersin.",
                              "💡 When you first open the vault you will pick 4 recovery pictures; if you forget the password, they let you set a new one."),
                Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0xC0, 0x60)), FontSize = 11, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap
            });
            return sp;
        }

        /// <summary>Several folders: a list + add/remove.</summary>
        FrameworkElement FolderRows()
        {
            var root = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
            var list = new StackPanel();
            var add = new Button { Content = Lang.T("＋ Klasör ekle…", "＋ Add folder…"), Style = (Style)FindResource("SecondaryButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 0) };
            Action refresh = null;
            refresh = () =>
            {
                list.Children.Clear();
                if (_c.FolderList.Count == 0)
                    list.Children.Add(Themed(new TextBlock { Text = Lang.T("Henüz klasör eklenmedi", "No folders added yet"), FontSize = 12 }, TextBlock.ForegroundProperty, "TextFaint"));
                foreach (var f in _c.FolderList.ToList())
                {
                    var path = f;
                    var row = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
                    var remove = new Button { Content = "✕", Style = (Style)FindResource("SecondaryButton"), Padding = new Thickness(8, 2, 8, 2) };
                    remove.Click += (s, e) => { _c.FolderList.Remove(path); refresh(); };
                    DockPanel.SetDock(remove, Dock.Right);
                    row.Children.Add(remove);
                    row.Children.Add(Themed(new TextBlock { Text = "📁 " + path, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 8, 0) }, TextBlock.ForegroundProperty, "Text"));
                    list.Children.Add(row);
                }
            };
            add.Click += (s, e) =>
            {
                var picked = FolderPicker.Pick(new System.Windows.Interop.WindowInteropHelper(this).Handle,
                    Lang.T("Kısayol paneline eklenecek klasörleri seç", "Choose folders for the shortcut panel"), true);
                foreach (var path in picked)
                    if (!_c.FolderList.Contains(path, StringComparer.OrdinalIgnoreCase)) _c.FolderList.Add(path);
                if (picked.Count > 0) refresh();
            };
            refresh();
            root.Children.Add(list);
            root.Children.Add(add);
            return root;
        }

        /// <summary>Makes the wizard invisible, lets the user draw a shape on the desktop, returns it relative to the screen.</summary>
        Shape PickArea(string title, Shape previous)
        {
            // Note: Hide() cannot be used. WPF treats hiding a window opened with ShowDialog as "cancelled" and closes
            // it (on first setup that used to close the whole program). So it is only made invisible.
            Opacity = 0;
            IsHitTestVisible = false;
            try
            {
                // The other shortcuts' areas: the picker does not allow overlapping them
                var others = _areas
                    .Where(a => a.Key != title && a.Value() != null)
                    .Select(a => new KeyValuePair<string, Shape>(a.Key, Config.ToScreen(a.Value())))
                    .ToList();
                var picker = new AreaPicker(Lang.T(title + " için alanı çiz", "Draw the area for " + title), previous != null ? Config.ToScreen(previous) : null, others);
                if (picker.ShowDialog() == true) return Config.ToRatio(picker.Selection);
                return null;
            }
            finally { Opacity = 1; IsHitTestVisible = true; Activate(); }
        }

        // ---------- Step 3: themes ----------

        void BuildThemes()
        {
            ThemeList.Children.Clear();
            foreach (var t in Themes.All)
            {
                var theme = t;
                bool selected = theme.Id == _c.Theme;
                // Small preview card: theme background, accent bar, name in the text color
                var card = new Border
                {
                    Width = 140, Height = 64, Margin = new Thickness(0, 0, 8, 8), CornerRadius = new CornerRadius(10), Cursor = Cursors.Hand,
                    Background = new SolidColorBrush(theme.Background),
                    BorderBrush = new SolidColorBrush(selected ? theme.Accent : Color.FromArgb(0x55, 0x80, 0x80, 0x80)),
                    BorderThickness = new Thickness(selected ? 3 : 1)
                };
                var inner = new StackPanel { Margin = new Thickness(10, 8, 10, 8) };
                inner.Children.Add(new Border { Height = 6, Width = 46, CornerRadius = new CornerRadius(3), Background = new SolidColorBrush(theme.Accent), HorizontalAlignment = HorizontalAlignment.Left });
                inner.Children.Add(new TextBlock { Text = (selected ? "✓ " : "") + theme.Name, Foreground = new SolidColorBrush(theme.Text), FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 8, 0, 0) });
                inner.Children.Add(new TextBlock { Text = theme.IsLight ? Lang.T("Açık", "Light") : Lang.T("Koyu", "Dark"), Foreground = new SolidColorBrush(Color.FromArgb(0x99, theme.Text.R, theme.Text.G, theme.Text.B)), FontSize = 10 });
                card.Child = inner;
                card.MouseLeftButtonUp += (s, e) =>
                {
                    _c.Theme = theme.Id;
                    Themes.Apply(_c.Theme, _c.Opacity);
                    BuildThemes();
                    WriteSummary();
                };
                ThemeList.Children.Add(card);
            }
        }

        void Opacity_Changed(object s, RoutedPropertyChangedEventArgs<double> e)
        {
            if (_c == null) return; // during InitializeComponent
            _c.Opacity = Math.Round(e.NewValue, 2);
            OpacityText.Text = "%" + Math.Round(_c.Opacity * 100);
            Themes.Apply(_c.Theme, _c.Opacity);
        }

        void WriteSummary()
        {
            var lines = new List<string>();
            string atArea = Lang.T("seçtiğin alanda", "at the area you picked"), fromTray = Lang.T("tepsi menüsünden", "from the tray menu");
            if (_c.Pocket) lines.Add(Lang.T("🔒 Gizli cep", "🔒 Hidden pocket") + "  —  " + (_c.PocketArea != null ? atArea : fromTray));
            if (_c.Vault) lines.Add(Lang.T("🛡️ Şifreli kasa", "🛡️ Encrypted vault") + "  —  " + (_c.VaultArea != null ? atArea : fromTray) + (Vault.IsSetUp ? "" : Lang.T(" · şifre belirlendi", " · password set")));
            if (_c.SidePanel) lines.Add(Lang.T("🗂️ Yan şerit  —  pinler, yapılacaklar, notlar, müzik", "🗂️ Side strip  —  pins, to-do, notes, music"));
            if (_c.Folders) lines.Add(Lang.T("📁 Klasör kısayolu  —  " + _c.FolderList.Count + " klasör", "📁 Folder shortcut  —  " + _c.FolderList.Count + (_c.FolderList.Count == 1 ? " folder" : " folders")));
            if (_c.Games) lines.Add(Lang.T("🎮 Oyun başlatıcı", "🎮 Game launcher") + "  —  " + (_c.GamesArea != null ? atArea : fromTray));
            if (_c.Screensaver) lines.Add(Lang.T("🌙 Ekran koruyucu  —  " + _c.ScreensaverMinutes + " dk boşta kalınca", "🌙 Screensaver  —  after " + _c.ScreensaverMinutes + " min idle"));
            lines.Add(string.IsNullOrEmpty(_c.Video) ? Lang.T("🖼️ Windows duvar kağıdı", "🖼️ Windows wallpaper")
                : "🎬 Video: " + Path.GetFileName(_c.Video) + (_c.VideoVolume > 0 ? Lang.T(" · ses %", " · sound %") + Math.Round(_c.VideoVolume * 100) : Lang.T(" · sessiz", " · muted")));
            if (_c.StartWithWindows) lines.Add(Lang.T("🚀 Windows ile başlar", "🚀 Starts with Windows"));
            lines.Add(Lang.T("🎨 Tema: ", "🎨 Theme: ") + Themes.Find(_c.Theme).Name);
            lines.Add(Lang.T("🌐 Dil: Türkçe", "🌐 Language: English"));
            Summary.Text = string.Join("\n", lines);
        }
    }
}
