using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>Quick-access panel with several folders, opened by clicking the folder shortcut hotspot.</summary>
    public partial class FoldersWindow : PopupPanel
    {
        readonly List<string> _folders;

        internal FoldersWindow(List<string> folders) : base(stayOpenOnFiles: true)
        {
            InitializeComponent();
            _folders = folders;
            Drop += Dropped;
        }

        protected override bool CanClose { get { return !_picking; } }
        protected override void OnOpening() { Refresh(); }

        void Refresh()
        {
            List.ItemsSource = _folders.Select(Item.Create).ToList();
            Info.Text = Lang.T(_folders.Count + " klasör", _folders.Count + (_folders.Count == 1 ? " folder" : " folders"));
            Animations.Stagger(List);
        }

        void Save() { Storage.Set("klasorler", string.Join("|", _folders)); }

        static void OpenFolder(string path)
        {
            if (Directory.Exists(path)) System.Diagnostics.Process.Start("explorer.exe", "\"" + path + "\"");
            else MessageBox.Show(path + "\n\n" + Lang.T("Bu klasör artık yok. Ayarlardan ya da sağ tık menüsünden listeden kaldırabilirsin.",
                                                       "This folder no longer exists. You can remove it from the list in Settings or with the right-click menu."),
                                 Lang.T("Klasör bulunamadı", "Folder not found"));
        }

        void Dropped(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths != null) AddFolders(paths.Where(Directory.Exists));
        }

        void AddFolders(IEnumerable<string> paths)
        {
            foreach (var path in paths)
                if (!_folders.Any(k => string.Equals(k, path, StringComparison.OrdinalIgnoreCase))) _folders.Add(path);
            Save();
            Refresh();
        }

        bool _picking;

        /// <summary>"Add folder": the Windows folder picker (several folders can be chosen at once).</summary>
        void Add_Click(object s, RoutedEventArgs e)
        {
            if (_picking) return;
            _picking = true;
            try
            {
                AddFolders(FolderPicker.Pick(new System.Windows.Interop.WindowInteropHelper(this).Handle,
                    Lang.T("Panele eklenecek klasörleri seç", "Choose folders to add to the panel"), true));
            }
            finally { _picking = false; }
            Native.BringToFront(this);
        }

        Item Selected { get { return List.SelectedItem as Item; } }

        void List_Click(object s, MouseButtonEventArgs e)
        {
            var item = (e.OriginalSource as FrameworkElement)?.DataContext as Item;
            if (item == null) return;
            OpenFolder(item.FilePath);
            Dismiss();
        }

        void Open_Click(object s, RoutedEventArgs e) { if (Selected != null) OpenFolder(Selected.FilePath); }

        void Remove_Click(object s, RoutedEventArgs e)
        {
            if (Selected == null) return;
            _folders.Remove(Selected.FilePath);
            Save();
            Refresh();
        }
    }
}
