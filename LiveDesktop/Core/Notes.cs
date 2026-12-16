using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text;

namespace LiveDesktop.Core
{
    class TodoItem : INotifyPropertyChanged
    {
        string _text; bool _done;
        public string Text { get { return _text; } set { _text = value; Notify("Text"); } }
        public bool Done { get { return _done; } set { _done = value; Notify("Done"); } }
        public event PropertyChangedEventHandler PropertyChanged;
        void Notify(string name) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(name)); }
    }

    /// <summary>The side panel's to-do list and notepad (plain text files in AppData).</summary>
    static class Notes
    {
        static readonly string TodoFile = Path.Combine(Storage.Folder, "yapilacaklar.txt");
        static readonly string NotesFile = Path.Combine(Storage.Folder, "notlar.txt");

        public static List<TodoItem> LoadTodos()
        {
            if (!File.Exists(TodoFile)) return new List<TodoItem>();
            return File.ReadAllLines(TodoFile, Encoding.UTF8).Where(l => l.Length > 2)
                .Select(l => new TodoItem { Done = l[0] == '1', Text = l.Substring(2) }).ToList();
        }

        public static void SaveTodos(IEnumerable<TodoItem> items)
        {
            var lines = items.Select(x => (x.Done ? "1" : "0") + "\t" + (x.Text ?? "").Replace("\r", " ").Replace("\n", " "));
            try { Storage.WriteAtomic(TodoFile, string.Join("\r\n", lines) + "\r\n"); }
            catch (System.Exception) { /* busy: written on the next change */ }
        }

        public static string Text { get { return File.Exists(NotesFile) ? File.ReadAllText(NotesFile, Encoding.UTF8) : ""; } }

        /// <summary>Saves the note safely. Returns false if it could not be written (the panel shows "not saved").</summary>
        public static bool Save(string text)
        {
            try { Storage.WriteAtomic(NotesFile, text ?? ""); return true; }
            catch (System.Exception) { return false; }
        }
    }
}
