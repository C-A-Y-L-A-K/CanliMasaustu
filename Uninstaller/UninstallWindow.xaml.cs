using System;
using System.Threading.Tasks;
using System.Windows;

namespace LiveDesktop.Uninstaller
{
    public partial class UninstallWindow : Window
    {
        readonly Uninstaller _u;

        internal UninstallWindow(Uninstaller u)
        {
            InitializeComponent();
            _u = u;

            Title = Text.T("Canlı Masaüstü'nü kaldır", "Uninstall Live Desktop");
            Heading.Text = Title;
            Subtitle.Text = Text.T("Program ve tüm verileri bilgisayarından temizlenecek.", "The program and all of its data will be removed from this PC.");
            WhatTitle.Text = Text.T("Silinecekler", "What will be removed");
            WhatList.Text = Text.T(
                "• Program dosyaları (bu klasördeki Canlı Masaüstü dosyaları)\n• Ayarlar, temalar, gizli alanlar, pinler, notlar ve yapılacaklar\n• YouTube Music giriş bilgileri ve önbellek\n• Gizli cep ve şifreli kasa\n• Windows ile başlama ve Uygulamalar listesi kayıtları",
                "• Program files (the Live Desktop files in this folder)\n• Settings, themes, hidden areas, pins, notes and to-dos\n• YouTube Music sign-in and cache\n• Hidden pocket and encrypted vault\n• Start-with-Windows and Apps list entries");
            UninstallButton.Content = Text.T("Kaldır", "Uninstall");
            CancelButton.Content = Text.T("Vazgeç", "Cancel");
            CloseButton.Content = Text.T("Kapat", "Close");
            SaveNotes.Content = Text.T("Notlarımı ve yapılacaklarımı masaüstüne kaydet", "Save my notes and to-dos to the desktop");
            VaultConfirm.Content = Text.T("Anladım, kasadaki dosyalar kalıcı olarak silinsin", "I understand, delete the vault files permanently");

            int pocket = u.PocketItemCount;
            MovePocket.Content = Text.T("Gizli cepteki " + pocket + " öğeyi masaüstüne taşı (\"" + u.PocketTargetName + "\" klasörü)",
                                        "Move the " + pocket + " hidden pocket item(s) to the desktop (\"" + u.PocketTargetName + "\" folder)");
            MovePocket.Visibility = pocket > 0 ? Visibility.Visible : Visibility.Collapsed;
            SaveNotes.Visibility = u.HasNotes ? Visibility.Visible : Visibility.Collapsed;

            int vault = u.VaultItemCount;
            VaultWarning.Visibility = vault > 0 ? Visibility.Visible : Visibility.Collapsed;
            VaultText.Text = Text.T(
                "⚠ Şifreli kasada " + vault + " öğe var. Kaldırınca bunlar KALICI OLARAK silinir ve geri getirilemez. Saklamak istiyorsan önce Vazgeç'e bas, Canlı Masaüstü'nü açıp kasadan dosyaları \"masaüstüne çıkar\".",
                "⚠ The encrypted vault holds " + vault + " item(s). Uninstalling deletes them PERMANENTLY; they cannot be recovered. To keep them, press Cancel, open Live Desktop and extract them from the vault to the desktop first.");
            UninstallButton.IsEnabled = vault == 0;
        }

        /// <summary>For testing: acts as if the user pressed Uninstall, closes the window when done.</summary>
        internal void AutoUninstall()
        {
            _auto = true;
            Uninstall_Click(null, null);
        }
        bool _auto;

        void VaultConfirm_Changed(object s, RoutedEventArgs e) { UninstallButton.IsEnabled = VaultConfirm.IsChecked == true; }
        void Cancel_Click(object s, RoutedEventArgs e) { Close(); }

        async void Uninstall_Click(object s, RoutedEventArgs e)
        {
            // Read the options BEFORE hiding the section (boxes in a hidden section would count as "not visible")
            bool pocket = MovePocket.Visibility == Visibility.Visible && MovePocket.IsChecked == true;
            bool notes = SaveNotes.Visibility == Visibility.Visible && SaveNotes.IsChecked == true;
            ConfirmArea.Visibility = Visibility.Collapsed;
            ProgressArea.Visibility = Visibility.Visible;
            Subtitle.Text = Text.T("Kaldırılıyor…", "Uninstalling…");
            _u.Progress += m => Dispatcher.Invoke(() => Status.Text = m);

            var left = await Task.Run(() => _u.Run(pocket, notes));

            Bar.IsIndeterminate = false; Bar.Value = 100;
            Subtitle.Text = Text.T("Kaldırma tamamlandı.", "Uninstall complete.");
            if (left.Count == 0)
            {
                Status.Text = Text.T("✓ Canlı Masaüstü ve tüm verileri kaldırıldı.", "✓ Live Desktop and all of its data were removed.");
                Result.Text = (pocket ? Text.T("Gizli cepteki dosyaların masaüstündeki \"" + _u.PocketTargetName + "\" klasöründe. ", "Your hidden pocket files are in the \"" + _u.PocketTargetName + "\" folder on the desktop. ") : "") +
                              (notes ? Text.T("Notların masaüstüne kaydedildi. ", "Your notes were saved to the desktop. ") : "") +
                              Text.T("Bu pencereyi kapatınca kaldırma programı da kendini siler.", "When you close this window the uninstaller deletes itself too.");
            }
            else
            {
                Status.Text = Text.T("Kaldırma bitti, ancak bazı öğeler silinemedi (açık olabilirler):", "Done, but some items could not be deleted (they may be in use):");
                Result.Text = string.Join("\n", left) + Text.T("\n\nBilgisayarı yeniden başlattıktan sonra bunları elle silebilirsin.", "\n\nYou can delete them by hand after restarting the PC.");
            }
            CloseButton.Visibility = Visibility.Visible;
            if (_auto) Close();
        }
    }
}
