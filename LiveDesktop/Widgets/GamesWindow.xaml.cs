using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>Panel that shows Steam/Epic games with their cover art and launches them with one click.</summary>
    public partial class GamesWindow : Window
    {
        Point _origin = new Point(0.5, 1);
        bool _closing;
        DateTime _lastClosed;
        List<GameInfo> _games = new List<GameInfo>();

        public GamesWindow()
        {
            InitializeComponent();
            SourceInitialized += (s, e) => Native.PinToDesktop(this);
            Deactivated += (s, e) => ClosePanel();
        }

        public async void OpenNear(Rect area)
        {
            if (IsVisible && !_closing) { ClosePanel(); return; }
            // Clicking the desktop first makes the panel lose focus and start closing; that same click must not reopen it
            if ((DateTime.Now - _lastClosed).TotalMilliseconds < 400) return;
            _closing = false;
            Tag = "free";
            _origin = Animations.PlaceNear(this, area);
            Search.Text = "";
            Show();
            Native.BringToFront(this);
            Search.Focus();
            Animations.PopIn(Panel, _origin);

            // Rescan on every open (newly installed games show up too); disk reads happen in the background
            Info.Text = Lang.T("taranıyor…", "scanning…");
            _games = await Task.Run(() => Games.Find());
            Filter();
        }

        void Filter()
        {
            string q = Search.Text.Trim();
            var visible = _games.Where(o => q.Length == 0 || o.Name.IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0).ToList();
            List.ItemsSource = visible;
            Info.Text = Lang.T(_games.Count + " oyun", _games.Count + (_games.Count == 1 ? " game" : " games"));
            Empty.Visibility = _games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            SearchHint.Visibility = q.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            Animations.Stagger(List);
        }

        void Search_Changed(object s, System.Windows.Controls.TextChangedEventArgs e) { if (IsVisible) Filter(); }

        void Search_KeyDown(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Escape) ClosePanel();
            else if (e.Key == Key.Enter && List.Items.Count > 0) Launch((GameInfo)List.Items[0]); // search + Enter = launch the first match
        }

        void List_Click(object s, MouseButtonEventArgs e)
        {
            var game = (e.OriginalSource as FrameworkElement)?.DataContext as GameInfo;
            if (game != null) Launch(game);
        }

        void Launch(GameInfo game)
        {
            try { game.Launch(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, Lang.T(game.Name + " başlatılamadı", "Could not start " + game.Name)); return; }
            ClosePanel();
        }

        void Close_Click(object s, RoutedEventArgs e) { ClosePanel(); }

        void ClosePanel()
        {
            if (!IsVisible || _closing) return;
            _closing = true;
            _lastClosed = DateTime.Now;
            Native.GiveBackFocus(this);
            Animations.PopOut(Panel, _origin, () =>
            {
                if (!_closing) return;
                _closing = false;
                Tag = null;
                Hide();
            });
        }
    }
}
