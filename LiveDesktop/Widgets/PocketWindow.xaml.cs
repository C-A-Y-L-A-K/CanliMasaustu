using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>
    /// Hidden pocket: opens when the hidden hotspot on the desktop is clicked. Files/folders dropped into it are
    /// moved to a hidden folder and disappear from the desktop.
    /// Closes on a click elsewhere (but stays OPEN when a file/folder is clicked, so it can be dragged in),
    /// with ✕, Esc, or by clicking the hotspot again.
    /// </summary>
    public partial class PocketWindow : Window
    {
        Point _downPoint;
        bool _dragging, _closing;
        Point _origin = new Point(0.5, 1);

        public PocketWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Native.PinToDesktop(this);
            KeyDown += (s, e) => { if (e.Key == Key.Escape) ClosePanel(); };
            Drop += Dropped;
            DesktopClicks.CloseOnOutsideClick(this, () => { if (!_dragging) ClosePanel(); }, stayOpenOnFiles: true);
        }

        bool IsOpen { get { return IsVisible && !_closing; } }

        /// <summary>Opens next to the area; closes it if already open.</summary>
        public void OpenNear(Rect area)
        {
            if (IsOpen) { ClosePanel(); return; }
            _closing = false;
            Tag = "free"; // while open it behaves like a normal window (not locked to the desktop layer)
            _origin = Animations.PlaceNear(this, area);
            Refresh();
            Show();
            Native.BringToFront(this);
            Animations.PopIn(Panel, _origin);
        }

        void ClosePanel()
        {
            if (!IsOpen) return;
            _closing = true;
            Native.GiveBackFocus(this);
            Animations.PopOut(Panel, _origin, () =>
            {
                if (!_closing) return; // reopened while closing
                _closing = false;
                Tag = null;
                Hide();
            });
        }

        void Refresh()
        {
            var items = new DirectoryInfo(Storage.PocketFolder).EnumerateFileSystemInfos()
                .OrderBy(f => f is FileInfo).ThenBy(f => f.Name)
                .Select(f => Item.Create(f.FullName)).ToList();
            List.ItemsSource = items;
            Info.Text = items.Count == 0 ? Lang.T("Boş", "Empty") : Lang.T(items.Count + " öğe saklanıyor", items.Count + (items.Count == 1 ? " item hidden" : " items hidden"));
            Animations.Stagger(List);
        }

        void Dropped(object sender, DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            foreach (var path in paths)
            {
                if (Storage.IsInside(path, Storage.PocketFolder) || Path.GetPathRoot(path) == path) continue;
                try { Storage.Move(path, Storage.PocketFolder); }
                catch (Exception ex) { MessageBox.Show(path + "\n\n" + ex.Message, Lang.T("Cebe taşınamadı", "Could not move into the pocket")); }
            }
            Refresh();
        }

        Item Selected { get { return List.SelectedItem as Item; } }

        void List_DoubleClick(object s, MouseButtonEventArgs e) { if (Selected != null) Selected.Open(); }
        void Open_Click(object s, RoutedEventArgs e) { if (Selected != null) Selected.Open(); }

        void MoveBack_Click(object s, RoutedEventArgs e)
        {
            if (Selected == null) return;
            try { Storage.Move(Selected.FilePath, Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.T("Geri çıkarılamadı", "Could not move it back")); }
            Refresh();
        }

        // Dragging out of the pocket (to the desktop or a folder) takes the item back
        void List_MouseDown(object s, MouseButtonEventArgs e) { _downPoint = e.GetPosition(null); }

        void List_MouseMove(object s, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || Selected == null || _dragging) return;
            var delta = e.GetPosition(null) - _downPoint;
            if (Math.Abs(delta.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;

            _dragging = true;
            AllowDrop = false;
            try
            {
                var data = new DataObject(DataFormats.FileDrop, new[] { Selected.FilePath });
                DragDrop.DoDragDrop(List, data, DragDropEffects.Move | DragDropEffects.Copy);
            }
            finally { _dragging = false; AllowDrop = true; }
            Refresh();
        }

        void OpenFolder_Click(object s, RoutedEventArgs e) { new Item { FilePath = Storage.PocketFolder }.Open(); }
        void Close_Click(object s, RoutedEventArgs e) { ClosePanel(); }
    }
}
