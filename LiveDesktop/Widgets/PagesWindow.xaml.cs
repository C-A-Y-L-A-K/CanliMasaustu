using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using LiveDesktop.Core;

namespace LiveDesktop.Widgets
{
    /// <summary>The side strip's pages: pins, to-do and notes. Attached to the strip: always opens next to it.</summary>
    public partial class PagesWindow : PopupPanel
    {
        public enum Page { Pins, Todo, Notes }

        public event Action Dismissed;
        Page _page;

        readonly ObservableCollection<Item> _pins = new ObservableCollection<Item>();
        readonly ObservableCollection<TodoItem> _todos = new ObservableCollection<TodoItem>();
        readonly DispatcherTimer _notesTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };

        public PagesWindow() : base(stayOpenOnFiles: true)
        {
            InitializeComponent();
            Drop += Dropped;

            foreach (var path in Storage.LoadPins()) _pins.Add(Item.Create(path));
            PinList.ItemsSource = _pins;
            _pins.CollectionChanged += (s, e) => { Storage.SavePins(_pins.Select(p => p.FilePath)); UpdatePinsEmpty(); };
            UpdatePinsEmpty();

            foreach (var t in Notes.LoadTodos()) AddTodo(t);
            TodoList.ItemsSource = _todos;
            _todos.CollectionChanged += (s, e) => SaveTodos();
            UpdateTodoCount();

            NotesBox.Text = Notes.Text;
            _notesTimer.Tick += (s, e) =>
            {
                _notesTimer.Stop();
                if (Notes.Save(NotesBox.Text)) NotesStatus.Text = Lang.T("✓ Kaydedildi", "✓ Saved");
                else { NotesStatus.Text = Lang.T("⚠ Kaydedilemedi, tekrar denenecek", "⚠ Not saved, retrying"); _notesTimer.Start(); }
            };

            Closed += (s, e) => { if (_notesTimer.IsEnabled) { _notesTimer.Stop(); Notes.Save(NotesBox.Text); } };
        }

        /// <summary>Shows a page: at the given place (next to the strip).</summary>
        public void ShowPage(Page page, string icon, Rect place)
        {
            _page = page;
            PanelIcon.Text = icon;
            PanelTitle.Text = page == Page.Todo ? Lang.T("Yapılacaklar", "To-do") : page == Page.Notes ? Lang.T("Notlar", "Notes") : Lang.T("Pinler", "Pins");
            PinsPage.Visibility = page == Page.Pins ? Visibility.Visible : Visibility.Collapsed;
            TodoPage.Visibility = page == Page.Todo ? Visibility.Visible : Visibility.Collapsed;
            NotesPage.Visibility = page == Page.Notes ? Visibility.Visible : Visibility.Collapsed;
            Pages.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)));

            if (IsOpen) { Native.BringToFront(this); OnOpened(); return; }
            Left = place.Left; Top = place.Top; Width = place.Width; Height = place.Height;
            Open();
        }

        protected override bool CanDrag { get { return false; } } // it belongs to the strip

        protected override void OnOpened()
        {
            if (_page == Page.Pins) Animations.Stagger(PinList);
            else if (_page == Page.Notes) NotesBox.Focus();
            else NewTodo.Focus();
        }

        protected override void OnDismissed() { if (Dismissed != null) Dismissed(); }
        protected override void AnimateIn() { Animations.Fade(Body, true, 200); }
        protected override void AnimateOut(Action done) { Animations.Fade(Body, false, 160, done); }

        // ======================= Pins =======================

        void UpdatePinsEmpty() { PinsEmpty.Visibility = _pins.Count == 0 ? Visibility.Visible : Visibility.Collapsed; }

        void Dropped(object sender, DragEventArgs e) { AddPins(e); }

        /// <summary>Pins the dropped files (they can be dropped on the page or on the strip).</summary>
        public void AddPins(DragEventArgs e)
        {
            var paths = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (paths == null) return;
            foreach (var path in paths)
                if (!_pins.Any(p => string.Equals(p.FilePath, path, StringComparison.OrdinalIgnoreCase)))
                    _pins.Add(Item.Create(path));
        }

        Item SelectedPin { get { return PinList.SelectedItem as Item; } }

        void Pin_Click(object s, MouseButtonEventArgs e)
        {
            var item = (e.OriginalSource as FrameworkElement)?.DataContext as Item;
            if (item != null) item.Open();
        }

        void PinOpen_Click(object s, RoutedEventArgs e) { if (SelectedPin != null) SelectedPin.Open(); }
        void PinRemove_Click(object s, RoutedEventArgs e) { if (SelectedPin != null) _pins.Remove(SelectedPin); }
        void PinLeft_Click(object s, RoutedEventArgs e) { MovePin(-1); }
        void PinRight_Click(object s, RoutedEventArgs e) { MovePin(1); }

        void PinLocation_Click(object s, RoutedEventArgs e)
        {
            if (SelectedPin != null && (File.Exists(SelectedPin.FilePath) || Directory.Exists(SelectedPin.FilePath)))
                System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + SelectedPin.FilePath + "\"");
        }

        void MovePin(int direction)
        {
            if (SelectedPin == null) return;
            int i = _pins.IndexOf(SelectedPin), j = i + direction;
            if (j >= 0 && j < _pins.Count) _pins.Move(i, j);
        }

        // ======================= To-do =======================

        void AddTodo(TodoItem t)
        {
            t.PropertyChanged += (s, e) => SaveTodos();
            _todos.Add(t);
        }

        void SaveTodos() { Notes.SaveTodos(_todos); UpdateTodoCount(); }

        void UpdateTodoCount()
        {
            int done = _todos.Count(g => g.Done);
            TodoCount.Text = _todos.Count == 0 ? Lang.T("Liste boş", "The list is empty")
                                               : Lang.T(done + " / " + _todos.Count + " tamamlandı", done + " / " + _todos.Count + " done");
            TodoProgress.BeginAnimation(System.Windows.Controls.Primitives.RangeBase.ValueProperty,
                new DoubleAnimation(_todos.Count == 0 ? 0 : (double)done / _todos.Count, TimeSpan.FromMilliseconds(300)));
            ClearDoneButton.Visibility = done > 0 ? Visibility.Visible : Visibility.Collapsed;
            NewTodoHint.Visibility = string.IsNullOrEmpty(NewTodo.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        void NewTodo_KeyDown(object s, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TodoAdd_Click(null, null);
            NewTodoHint.Visibility = Visibility.Collapsed;
        }

        void TodoAdd_Click(object s, RoutedEventArgs e)
        {
            var text = NewTodo.Text.Trim();
            if (text.Length == 0) return;
            AddTodo(new TodoItem { Text = text });
            NewTodo.Clear();
            NewTodo.Focus();
            UpdateTodoCount();
        }

        void TodoDelete_Click(object s, RoutedEventArgs e)
        {
            var t = (s as FrameworkElement)?.DataContext as TodoItem;
            if (t != null) _todos.Remove(t);
        }

        void ClearDone_Click(object s, RoutedEventArgs e)
        {
            foreach (var t in _todos.Where(x => x.Done).ToList()) _todos.Remove(t);
        }

        // ======================= Notes =======================

        void Notes_Changed(object s, TextChangedEventArgs e)
        {
            if (!IsLoaded) return;
            NotesStatus.Text = Lang.T("Yazılıyor…", "Typing…");
            _notesTimer.Stop();
            _notesTimer.Start(); // save once typing stops
        }
    }
}
