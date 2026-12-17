using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// The encrypted vault (opened by clicking the creeper). Locks itself when it closes.
    /// If the password is forgotten, it can be reset by picking the 4 recovery pictures in the right order.
    /// </summary>
    public partial class VaultWindow : Window
    {
        Point _origin = new Point(0.9, 1);
        bool _closing, _busy;

        enum LockMode { Unlock, FirstPassword, NewPassword }
        enum RecoveryMode { Choose, Confirm, Recover }
        LockMode _lockMode;
        RecoveryMode _recoveryMode;
        readonly List<int> _picked = new List<int>();
        List<int> _firstPick;

        class Entry : Item { public VaultEntry Record; }

        /// <summary>The 9 recovery pictures (the order of the picks matters, not their position on the grid).</summary>
        static readonly Tuple<string, Color, string, string>[] Pictures =
        {
            Tuple.Create("", Color.FromRgb(0xFF, 0xC1, 0x07), "güneş", "sun"),
            Tuple.Create("", Color.FromRgb(0x9F, 0xA8, 0xDA), "ay", "moon"),
            Tuple.Create("", Color.FromRgb(0xFF, 0xD5, 0x4F), "yıldız", "star"),
            Tuple.Create("", Color.FromRgb(0xFF, 0x5C, 0x8A), "kalp", "heart"),
            Tuple.Create("", Color.FromRgb(0x7A, 0xA2, 0xF7), "oyun kolu", "gamepad"),
            Tuple.Create("", Color.FromRgb(0xC7, 0x7D, 0xFF), "müzik", "music"),
            Tuple.Create("", Color.FromRgb(0x5F, 0xD0, 0x68), "ev", "house"),
            Tuple.Create("", Color.FromRgb(0x38, 0xD9, 0xC9), "kamera", "camera"),
            Tuple.Create("", Color.FromRgb(0xFF, 0x8A, 0x50), "uçak", "plane"),
        };

        readonly System.Windows.Threading.DispatcherTimer _idleTimer =
            new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };

        void Activity() { if (_idleTimer.IsEnabled) { _idleTimer.Stop(); _idleTimer.Start(); } }

        public VaultWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Native.PinToDesktop(this);
            // Closes on a click elsewhere, but stays OPEN when a file/folder is clicked (to drag it in and encrypt it).
            DesktopClicks.CloseOnOutsideClick(this, () => { if (!_busy) ClosePanel(); }, stayOpenOnFiles: true);
            // For safety: locks and closes itself after 5 minutes without any activity.
            _idleTimer.Tick += (s, e) => { if (!_busy) ClosePanel(); };
            PreviewMouseMove += (s, e) => Activity();
            PreviewKeyDown += (s, e) => Activity();
            DragOver += (s, e) => Activity();
            Drop += Dropped;
            DragOver += (s, e) => { if (!Vault.IsUnlocked || Contents.Visibility != Visibility.Visible) { e.Effects = DragDropEffects.None; e.Handled = true; } };
            KeyDown += (s, e) => { if (e.Key == Key.Escape && !_busy) ClosePanel(); };
        }

        public void OpenNear(Rect area)
        {
            if (IsVisible && !_closing) { ClosePanel(); return; } // second click: close
            _closing = false;
            Tag = "free";
            _origin = Animations.PlaceNear(this, area);
            ShowLock(Vault.IsSetUp ? LockMode.Unlock : LockMode.FirstPassword);
            Show();
            Native.BringToFront(this);
            _idleTimer.Start();
            Animations.PopIn(Panel, _origin);
            Password.Focus();
        }

        void ShowScreen(FrameworkElement screen)
        {
            foreach (var s in new FrameworkElement[] { LockScreen, RecoveryScreen, Contents })
                s.Visibility = s == screen ? Visibility.Visible : Visibility.Collapsed;
            screen.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        }

        // ================= Lock screen =================

        void ShowLock(LockMode mode)
        {
            _lockMode = mode;
            ShowScreen(LockScreen);
            LockScreen.BeginAnimation(OpacityProperty, null);
            LockScreen.Opacity = 1;
            LockIcon.Text = mode == LockMode.NewPassword ? "\uE8D7" : "\uE72E"; // key / lock
            LockScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            LockScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            LockRotate.BeginAnimation(RotateTransform.AngleProperty, null);
            Password.Clear(); Password2.Clear();
            bool twoBoxes = mode != LockMode.Unlock;
            Password2.Visibility = twoBoxes ? Visibility.Visible : Visibility.Collapsed;
            ForgotButton.Visibility = mode == LockMode.Unlock && Vault.HasRecovery ? Visibility.Visible : Visibility.Collapsed;
            UnlockButton.Content = mode == LockMode.Unlock ? Lang.T("Kilidi aç", "Unlock") : Lang.T("Şifreyi belirle", "Set password");
            LockMessage.Text = mode == LockMode.Unlock ? Lang.T("Şifrenizi girin", "Enter your password")
                : mode == LockMode.FirstPassword ? Lang.T("İlk kullanım: bir şifre belirleyin ve tekrar yazın.", "First use: choose a password and type it again.")
                : Lang.T("Resimler doğru! Şimdi yeni bir şifre belirleyin.", "Pictures correct! Now choose a new password.");
            LockMessage.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            Password.Focus();
        }

        void Password_KeyDown(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) Unlock_Click(null, null);
        }

        async void Unlock_Click(object s, RoutedEventArgs e)
        {
            if (_busy) return;
            string password = Password.Password;
            if (_lockMode != LockMode.Unlock)
            {
                if (password.Length < 4) { Error(Lang.T("Şifre en az 4 karakter olmalı", "The password must be at least 4 characters")); return; }
                if (password != Password2.Password) { Error(Lang.T("İki kutuya aynı şifreyi yazmalısın", "Type the same password in both boxes")); return; }
            }

            _busy = true;
            UnlockButton.IsEnabled = false;
            LockMessage.Text = Lang.T("Kontrol ediliyor…", "Checking…");
            // Key derivation is slow on purpose (against brute force); run it in the background so the UI does not freeze
            var mode = _lockMode;
            bool ok;
            try
            {
                ok = await Task.Run(() =>
                {
                    if (mode == LockMode.FirstPassword) { Vault.Setup(password); return true; }
                    if (mode == LockMode.NewPassword) { Vault.ChangePassword(password); return true; }
                    return Vault.Unlock(password);
                });
            }
            catch (Exception ex) { ok = false; MessageBox.Show(ex.Message, Lang.AppName); }
            UnlockButton.IsEnabled = true;
            _busy = false;
            Password.Clear(); Password2.Clear();

            if (!ok) { Error(Lang.T("Yanlış şifre.", "Wrong password.")); Password.Focus(); return; }
            // No recovery pictures yet (new vault or an older version): offer to set them up first
            if (!Vault.HasRecovery) UnlockAnimation(() => ShowRecovery(RecoveryMode.Choose));
            else UnlockAnimation(ShowContents);
        }

        void Error(string message)
        {
            LockMessage.Text = message;
            LockMessage.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x70, 0x70));
            Animations.Shake(PasswordArea);
            Animations.Shake(LockIcon);
        }

        /// <summary>The lock opens, turns, grows and fades; then the next screen floats in.</summary>
        void UnlockAnimation(Action next)
        {
            LockIcon.Text = "\uE785"; // unlocked
            var bounce = new BackEase { Amplitude = 0.6, EasingMode = EasingMode.EaseOut };
            LockRotate.BeginAnimation(RotateTransform.AngleProperty,
                new DoubleAnimation(0, -18, TimeSpan.FromMilliseconds(260)) { EasingFunction = bounce });
            var grow = new DoubleAnimation(1, 1.6, TimeSpan.FromMilliseconds(420)) { BeginTime = TimeSpan.FromMilliseconds(180) };
            LockScale.BeginAnimation(ScaleTransform.ScaleXProperty, grow);
            LockScale.BeginAnimation(ScaleTransform.ScaleYProperty, grow);
            var fade = new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300)) { BeginTime = TimeSpan.FromMilliseconds(260) };
            fade.Completed += (s, e) => next();
            LockScreen.BeginAnimation(OpacityProperty, fade);
        }

        // ================= Recovery pictures =================

        void Forgot_Click(object s, RoutedEventArgs e) { ShowRecovery(RecoveryMode.Recover); }
        void ChangePictures_Click(object s, RoutedEventArgs e) { ShowRecovery(RecoveryMode.Choose); }

        void ShowRecovery(RecoveryMode mode)
        {
            _recoveryMode = mode;
            _picked.Clear();
            if (mode == RecoveryMode.Choose) _firstPick = null;
            ShowScreen(RecoveryScreen);
            RecoveryTitle.Text = mode == RecoveryMode.Recover ? Lang.T("Şifremi unuttum", "Forgot password") : Lang.T("Kurtarma resimleri", "Recovery pictures");
            RecoveryCancel.Content = mode == RecoveryMode.Recover ? Lang.T("← Şifreyle aç", "← Use password")
                                   : Vault.HasRecovery ? Lang.T("Vazgeç", "Cancel") : Lang.T("Şimdi değil", "Not now");
            SetRecoveryMessage(null);
            BuildGrid();
            UpdateDots();
        }

        void SetRecoveryMessage(string error)
        {
            if (error != null)
            {
                RecoveryMessage.Text = error;
                RecoveryMessage.Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x70, 0x70));
                return;
            }
            RecoveryMessage.SetResourceReference(TextBlock.ForegroundProperty, "TextDim");
            if (_recoveryMode == RecoveryMode.Recover)
            {
                var wait = Vault.RecoveryBlockedFor;
                RecoveryMessage.Text = wait > TimeSpan.Zero
                    ? Lang.T("Çok fazla yanlış deneme. " + Math.Ceiling(wait.TotalMinutes) + " dakika sonra tekrar dene.",
                             "Too many wrong attempts. Try again in " + Math.Ceiling(wait.TotalMinutes) + " minute(s).")
                    : Lang.T("Kurtarma resimlerini seçtiğin sırayla tıkla.", "Click your recovery pictures in the order you chose them.");
            }
            else if (_recoveryMode == RecoveryMode.Choose)
                RecoveryMessage.Text = Lang.T("Şifreni unutursan diye 4 resim seç. Sıra önemli; bu sırayı unutma!",
                                              "Pick 4 pictures in case you forget the password. The order matters, so remember it!");
            else
                RecoveryMessage.Text = Lang.T("Onaylamak için aynı 4 resmi aynı sırayla tekrar seç.", "Pick the same 4 pictures in the same order again to confirm.");
        }

        /// <summary>The pictures are shuffled every time, so someone watching cannot learn positions.</summary>
        void BuildGrid()
        {
            PictureGrid.Children.Clear();
            bool blocked = _recoveryMode == RecoveryMode.Recover && Vault.RecoveryBlockedFor > TimeSpan.Zero;
            var rnd = new Random();
            foreach (int id in Enumerable.Range(0, Pictures.Length).OrderBy(_ => rnd.Next()))
            {
                var p = Pictures[id];
                int pictureId = id;
                var glyph = new TextBlock
                {
                    Text = p.Item1, FontSize = 34, Foreground = new SolidColorBrush(p.Item2),
                    FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets")
                };
                var b = new Button { Style = (Style)FindResource("PictureButton"), Content = glyph, IsEnabled = !blocked };
                AutomationNameFor(b, Lang.T(p.Item3, p.Item4));
                b.Click += (s, e) => Pick(pictureId, b);
                PictureGrid.Children.Add(b);
            }
        }

        static void AutomationNameFor(Button b, string name) { System.Windows.Automation.AutomationProperties.SetName(b, name); }

        void UpdateDots()
        {
            RecoveryDots.Children.Clear();
            for (int i = 0; i < Vault.RecoveryLength; i++)
            {
                var dot = new Ellipse { Width = 12, Height = 12, Margin = new Thickness(5, 0, 5, 0) };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, i < _picked.Count ? "Accent" : "SurfaceHi");
                RecoveryDots.Children.Add(dot);
            }
        }

        async void Pick(int id, Button button)
        {
            if (_busy || _picked.Contains(id) || _picked.Count >= Vault.RecoveryLength) return;
            _picked.Add(id);
            button.IsEnabled = false; // a picture can be used only once
            UpdateDots();
            if (_picked.Count < Vault.RecoveryLength) return;

            var sequence = _picked.ToList();
            if (_recoveryMode == RecoveryMode.Choose)
            {
                _firstPick = sequence;
                _recoveryMode = RecoveryMode.Confirm;
                _picked.Clear();
                SetRecoveryMessage(null);
                BuildGrid();
                UpdateDots();
                return;
            }
            if (_recoveryMode == RecoveryMode.Confirm)
            {
                if (!sequence.SequenceEqual(_firstPick))
                {
                    _recoveryMode = RecoveryMode.Choose;
                    _picked.Clear();
                    SetRecoveryMessage(Lang.T("Sıra tutmadı. Baştan 4 resim seç.", "The order did not match. Pick 4 pictures again."));
                    Animations.Shake(PictureGrid);
                    BuildGrid(); UpdateDots();
                    return;
                }
                await RunBusy(Lang.T("Kaydediliyor…", "Saving…"), () => Vault.SetRecovery(sequence));
                ShowContents();
                return;
            }

            // Recover
            bool ok = false;
            await RunBusy(Lang.T("Kontrol ediliyor…", "Checking…"), () => ok = Vault.Recover(sequence));
            if (ok) { ShowLock(LockMode.NewPassword); return; }
            _picked.Clear();
            int left = Vault.RecoveryAttemptsLeft;
            SetRecoveryMessage(Vault.RecoveryBlockedFor > TimeSpan.Zero
                ? Lang.T("Çok fazla yanlış deneme. 5 dakika sonra tekrar dene.", "Too many wrong attempts. Try again in 5 minutes.")
                : Lang.T("Yanlış resimler ya da sıra. Kalan deneme: " + left, "Wrong pictures or order. Attempts left: " + left));
            Animations.Shake(PictureGrid);
            BuildGrid(); UpdateDots();
        }

        async Task RunBusy(string message, Action work)
        {
            _busy = true;
            RecoveryMessage.Text = message;
            PictureGrid.IsEnabled = false;
            try { await Task.Run(work); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.AppName); }
            finally { PictureGrid.IsEnabled = true; _busy = false; }
        }

        void RecoveryClear_Click(object s, RoutedEventArgs e)
        {
            if (_busy) return;
            if (_recoveryMode == RecoveryMode.Confirm) { _recoveryMode = RecoveryMode.Choose; _firstPick = null; }
            _picked.Clear();
            SetRecoveryMessage(null);
            BuildGrid(); UpdateDots();
        }

        void RecoveryCancel_Click(object s, RoutedEventArgs e)
        {
            if (_busy) return;
            if (_recoveryMode == RecoveryMode.Recover) ShowLock(LockMode.Unlock);
            else ShowContents();
        }

        // ================= Contents =================

        void ShowContents()
        {
            if (!Vault.IsUnlocked) { ShowLock(LockMode.Unlock); return; }
            ShowScreen(Contents);
            NoRecoveryBanner.Visibility = Vault.HasRecovery ? Visibility.Collapsed : Visibility.Visible;
            Refresh();
        }

        void Refresh()
        {
            if (!Vault.IsUnlocked) return; // locked meanwhile (e.g. settings changed): do not read the list
            var entries = Vault.List()
                .OrderBy(o => !o.IsFolder).ThenBy(o => o.Name)
                .Select(o => new Entry
                {
                    Record = o, Name = o.Name, FilePath = o.Name,
                    Icon = o.IsFolder ? Native.Icon(Storage.Folder) : Native.Icon(System.IO.Path.Combine(Storage.Folder, "x" + System.IO.Path.GetExtension(o.Name)))
                }).ToList();
            List.ItemsSource = entries;
            Info.Text = entries.Count == 0 ? Lang.T("Boş · dosya sürükleyip bırakın", "Empty · drag and drop files here")
                                           : Lang.T(entries.Count + " şifreli öğe", entries.Count + (entries.Count == 1 ? " encrypted item" : " encrypted items"));
            Animations.Stagger(List);
        }

        async void Dropped(object sender, DragEventArgs e)
        {
            if (!Vault.IsUnlocked || Contents.Visibility != Visibility.Visible) return;
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            _busy = true;
            Info.Text = Lang.T("Şifreleniyor…", "Encrypting…");
            foreach (var path in paths)
            {
                if (System.IO.Path.GetPathRoot(path) == path || Storage.IsInside(path, Storage.Folder)) continue;
                try { await Task.Run(() => Vault.Add(path)); }
                catch (Exception ex) { MessageBox.Show(path + "\n\n" + ex.Message, Lang.T("Şifrelenemedi", "Could not encrypt")); }
            }
            _busy = false;
            Refresh();
        }

        Entry Selected { get { return List.SelectedItem as Entry; } }

        void List_DoubleClick(object s, MouseButtonEventArgs e) { Open_Click(null, null); }

        async void Open_Click(object s, RoutedEventArgs e)
        {
            if (Selected == null || _busy) return;
            var record = Selected.Record;
            _busy = true; // opening the file takes focus away; the vault should not close right away
            Info.Text = Lang.T("Açılıyor…", "Opening…");
            // Decrypting a big file (e.g. a video) takes time: do it in the background so the UI does not freeze
            try { await Task.Run(() => Vault.Open(record)); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.T("Açılamadı", "Could not open")); }
            Refresh();
            _ = Dispatcher.BeginInvoke(new Action(() => _busy = false), System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        }

        async void Extract_Click(object s, RoutedEventArgs e)
        {
            if (Selected == null || _busy) return;
            var record = Selected.Record;
            _busy = true;
            try { await Task.Run(() => Vault.Extract(record, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), true)); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.T("Çıkarılamadı", "Could not extract")); }
            _busy = false;
            Refresh();
        }

        void Delete_Click(object s, RoutedEventArgs e)
        {
            if (Selected == null) return;
            var record = Selected.Record;
            _busy = true;
            var answer = MessageBox.Show(Lang.T("\"" + record.Name + "\" kalıcı olarak silinsin mi? Bu geri alınamaz.",
                                                "Delete \"" + record.Name + "\" permanently? This cannot be undone."),
                Lang.T("Kasadan sil", "Delete from vault"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            _busy = false;
            if (answer != MessageBoxResult.Yes) return;
            try { Vault.Delete(record); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.T("Silinemedi", "Could not delete")); }
            Refresh();
        }

        void Close_Click(object s, RoutedEventArgs e) { ClosePanel(); }

        void ClosePanel()
        {
            if (!IsVisible || _closing) return;
            _closing = true;
            _idleTimer.Stop();
            Vault.Lock();
            Native.GiveBackFocus(this);
            Animations.PopOut(Panel, _origin, () =>
            {
                if (!_closing) return;
                _closing = false;
                Tag = null;
                Hide();
                List.ItemsSource = null;
            });
        }
    }
}
