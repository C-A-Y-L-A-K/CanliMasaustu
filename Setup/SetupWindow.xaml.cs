using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;

namespace LiveDesktop.Setup
{
    public partial class SetupWindow : Window
    {
        readonly Installer _i;
        bool Updating { get { return _i.ExistingFolder != null; } }

        internal SetupWindow(Installer installer)
        {
            InitializeComponent();
            _i = installer;
            string version = Installer.NewVersionText;

            Title = Text.T("Canlı Masaüstü Kurulumu", "Live Desktop Setup");
            Heading.Text = Text.T("Canlı Masaüstü ", "Live Desktop ") + version;
            FolderLabel.Text = Text.T("Kurulum klasörü", "Install folder");
            BrowseButton.Content = Text.T("Değiştir…", "Browse…");
            StartMenuShortcut.Content = Text.T("Başlat menüsüne ekle", "Add to the Start menu");
            DesktopShortcut.Content = Text.T("Masaüstüne kısayol oluştur", "Create a desktop shortcut");
            LaunchAfter.Content = Text.T("Bitince Canlı Masaüstü'nü başlat", "Start Live Desktop when finished");
            CancelButton.Content = Text.T("Vazgeç", "Cancel");
            CloseButton.Content = Text.T("Kapat", "Close");

            if (Updating)
            {
                // Update in place: same folder, the user's data stays where it is
                Folder.Text = _i.ExistingFolder;
                Folder.IsReadOnly = true;
                BrowseButton.Visibility = Visibility.Collapsed;
                DesktopShortcut.IsChecked = _i.HasDesktopShortcut;
                string from = _i.ExistingVersion ?? "?";
                Subtitle.Text = Text.T("Yüklü sürüm bulundu: " + from + " → " + version, "Installed version found: " + from + " → " + version);
                UpdateText.Text = _i.ExistingIsNewer
                    ? Text.T("Bilgisayarında daha yeni bir sürüm (" + from + ") yüklü. Devam edersen " + version + " sürümüne geri dönülür.",
                             "A newer version (" + from + ") is installed. Continuing goes back to " + version + ".")
                    : Text.T("Program aynı klasörde güncellenecek. Çalışıyorsa önce kapatılır. Ayarların, gizli alanların, cebin, kasan ve notların olduğu gibi kalır.",
                             "The program will be updated in the same folder. If it is running it is closed first. Your settings, hidden areas, pocket, vault and notes stay as they are.");
                InstallButton.Content = Text.T("Güncelle", "Update");
            }
            else
            {
                Folder.Text = Installer.DefaultFolder;
                Subtitle.Text = Text.T("Bilgisayarına kurulacak. Yönetici izni gerekmez.", "Will be installed for your user account. No admin rights needed.");
                UpdateNote.Visibility = Visibility.Collapsed;
                InstallButton.Content = Text.T("Kur", "Install");
            }
        }

        void Browse_Click(object s, RoutedEventArgs e)
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { SelectedPath = Folder.Text, ShowNewFolderButton = true })
            {
                if (d.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                string chosen = d.SelectedPath;
                // A folder that already holds other things (e.g. Documents) gets its own subfolder
                bool empty = !Directory.Exists(chosen) || !Directory.EnumerateFileSystemEntries(chosen).Any();
                bool ours = File.Exists(Path.Combine(chosen, Installer.ExeName));
                Folder.Text = empty || ours ? chosen : Path.Combine(chosen, "Live Desktop");
            }
        }

        void Cancel_Click(object s, RoutedEventArgs e) { Close(); }

        async void Install_Click(object s, RoutedEventArgs e)
        {
            string folder = Folder.Text.Trim();
            bool desktop = DesktopShortcut.IsChecked == true, startMenu = StartMenuShortcut.IsChecked == true, launch = LaunchAfter.IsChecked == true;
            try { folder = Path.GetFullPath(folder); }
            catch { MessageBox.Show(Text.T("Geçerli bir klasör seç.", "Choose a valid folder."), Title); return; }

            OptionsArea.Visibility = Visibility.Collapsed;
            ProgressArea.Visibility = Visibility.Visible;
            _i.Progress += m => Dispatcher.Invoke(() => Status.Text = m);

            string error = null;
            try { await Task.Run(() => _i.Install(folder, desktop, startMenu)); }
            catch (Exception ex) { error = ex.Message; }

            Bar.IsIndeterminate = false; Bar.Value = 100;
            CloseButton.Visibility = Visibility.Visible;
            if (error != null)
            {
                Subtitle.Text = Text.T("Kurulum tamamlanamadı.", "Setup could not finish.");
                Status.Text = "⚠ " + error;
                Result.Text = Text.T("Canlı Masaüstü açıksa sistem tepsisinden kapatıp kurulumu tekrar çalıştır.", "If Live Desktop is open, exit it from the system tray and run setup again.");
                return;
            }

            Subtitle.Text = Updating ? Text.T("Güncelleme tamamlandı.", "Update complete.") : Text.T("Kurulum tamamlandı.", "Setup complete.");
            Status.Text = Updating ? Text.T("✓ Canlı Masaüstü " + Installer.NewVersionText + " sürümüne güncellendi.", "✓ Live Desktop was updated to " + Installer.NewVersionText + ".")
                                   : Text.T("✓ Canlı Masaüstü kuruldu.", "✓ Live Desktop is installed.");
            Result.Text = Text.T("Konum: ", "Location: ") + folder + "\n" +
                          Text.T("Kaldırmak için: Windows Ayarlar → Uygulamalar → Canlı Masaüstü → Kaldır.", "To uninstall: Windows Settings → Apps → Live Desktop → Uninstall.");
            if (launch)
                try { Process.Start(new ProcessStartInfo(Path.Combine(folder, Installer.ExeName)) { UseShellExecute = true, WorkingDirectory = folder }); } catch { }
        }
    }
}
