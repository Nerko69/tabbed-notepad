using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace TabbedNotepad
{
    /// <summary>One line found by Find in Files.</summary>
    internal sealed class SearchHit
    {
        public string Path;        // file on disk
        public string Title;       // tab or file name shown in the results
        public int Line;           // 0-based
        public int Column;         // where the match starts in the line (-1: whole line, e.g. a line label)
        public int Length;
        public string LineText;
    }

    /// <summary>What to look for and where (from the Find in Files window).</summary>
    internal sealed class SearchRequest
    {
        public string Text;            // text to find, or the label
        public bool IsLabel;
        public bool MatchCase;
        public bool OpenTabs;          // search the open tabs (true) or a folder (false)
        public string Folder;
        public bool Subfolders;
        public string FileTypes = "*.txt";

        public string Describe() =>
            (IsLabel ? "label " + Text : "\"" + Text + "\"") + " in " +
            (OpenTabs ? "open tabs" : Folder + (Subfolders ? " and subfolders" : ""));
    }

    /// <summary>Searching text and labels in open tabs or in the text files of a folder (like Notepad++'s Find in Files).</summary>
    internal static class FileSearch
    {
        public const int MaxHits = 5000;
        private const long MaxFileBytes = 20 * 1024 * 1024;

        /// <summary>Lines of one text: those containing the text (or the label word), and those labeled with the label.</summary>
        public static IEnumerable<SearchHit> SearchText(string path, string title, string text, SearchRequest request, ICollection<int> labeledLines)
        {
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            Regex word = request.IsLabel ? new Regex(@"(?<![\w])" + Regex.Escape(request.Text) + @"(?![\w])", request.MatchCase ? RegexOptions.None : RegexOptions.IgnoreCase) : null;
            var comparison = request.MatchCase ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase;
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i];
                int column = -1, length = 0;
                if (word != null)
                {
                    var m = word.Match(line);
                    if (m.Success) { column = m.Index; length = m.Length; }
                }
                else if (request.Text.Length > 0)
                {
                    column = line.IndexOf(request.Text, comparison);
                    length = request.Text.Length;
                }
                bool labeled = labeledLines != null && labeledLines.Contains(i);
                if (column < 0 && !labeled) continue;
                yield return new SearchHit { Path = path, Title = title, Line = i, Column = column, Length = column >= 0 ? length : 0, LineText = line };
            }
        }

        /// <summary>Text files of a folder (and subfolders), skipping backups and closed tabs.</summary>
        public static IEnumerable<string> Files(SearchRequest request)
        {
            var patterns = (request.FileTypes ?? "*.txt").Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (patterns.Length == 0) patterns = new[] { "*.txt" };
            var folders = new Stack<string>();
            folders.Push(request.Folder);
            while (folders.Count > 0)
            {
                string folder = folders.Pop();
                var found = new List<string>();
                try
                {
                    foreach (string pattern in patterns) found.AddRange(Directory.GetFiles(folder, pattern));
                    if (request.Subfolders)
                        foreach (string sub in Directory.GetDirectories(folder).OrderByDescending(d => d))
                        {
                            string name = Path.GetFileName(sub);
                            if (name.StartsWith(".") || string.Equals(name, "Backups", StringComparison.OrdinalIgnoreCase)) continue;
                            folders.Push(sub);
                        }
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    continue;
                }
                foreach (string file in found.Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
                    yield return file;
            }
        }

        /// <summary>Line labels saved in a notes folder's tabs.ini: file path → labeled lines (0-based) for one label.</summary>
        public static Dictionary<string, HashSet<int>> LabeledLinesInFolder(string folder, string label)
        {
            var result = new Dictionary<string, HashSet<int>>(StringComparer.OrdinalIgnoreCase);
            string ini = Path.Combine(folder, NoteStore.IndexFileName);
            if (!File.Exists(ini)) return result;
            var external = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var labeled = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string section = "";
            try
            {
                foreach (string raw in File.ReadAllLines(ini, Encoding.UTF8))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("[") && line.EndsWith("]")) { section = line.Trim('[', ']').ToLowerInvariant(); continue; }
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string key = line.Substring(0, eq).Trim(), value = line.Substring(eq + 1).Trim();
                    if (section == "files") external[key] = value;
                    else if (section == "linelabels") labeled[key] = value;
                }
            }
            catch (IOException)
            {
                return result;
            }
            foreach (var pair in labeled)
            {
                var lines = new HashSet<int>();
                foreach (string item in pair.Value.Split('|'))
                {
                    int colon = item.IndexOf(':');
                    if (colon <= 0) continue;
                    if (int.TryParse(item.Substring(0, colon).Trim(), out int n) &&
                        string.Equals(item.Substring(colon + 1).Trim(), label, StringComparison.OrdinalIgnoreCase))
                        lines.Add(n - 1);
                }
                if (lines.Count == 0) continue;
                string path = external.TryGetValue(pair.Key, out string ext) ? ext : Path.Combine(folder, pair.Key + ".txt");
                result[Path.GetFullPath(path)] = lines;
            }
            return result;
        }

        /// <summary>Searches the files of a folder (not the open tabs). Runs on a background thread.</summary>
        public static List<SearchHit> SearchFolder(SearchRequest request, Func<string, (string Text, ICollection<int> Labeled)?> openTab)
        {
            var hits = new List<SearchHit>();
            var labelCache = new Dictionary<string, Dictionary<string, HashSet<int>>>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Files(request))
            {
                if (hits.Count >= MaxHits) break;
                string full = Path.GetFullPath(file);
                if (Path.GetFileName(full).Equals(NoteStore.IndexFileName, StringComparison.OrdinalIgnoreCase)) continue;
                string text;
                ICollection<int> labeled = null;
                var open = openTab(full);
                if (open.HasValue)
                {
                    text = open.Value.Text;
                    if (request.IsLabel) labeled = open.Value.Labeled;
                }
                else
                {
                    try
                    {
                        if (new FileInfo(full).Length > MaxFileBytes) continue;
                        text = NoteStore.ReadTextFile(full, out _);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        continue;
                    }
                    if (text.IndexOf('\0') >= 0) continue;   // not a text file
                    if (request.IsLabel)
                    {
                        string dir = Path.GetDirectoryName(full);
                        if (!labelCache.TryGetValue(dir, out var map)) labelCache[dir] = map = LabeledLinesInFolder(dir, request.Text);
                        if (map.TryGetValue(full, out var lines)) labeled = lines;
                    }
                }
                hits.AddRange(SearchText(full, Path.GetFileName(full), text, request, labeled).Take(MaxHits - hits.Count));
            }
            return hits;
        }
    }

    /// <summary>Find in Files: text or a label, in the open tabs or in a folder (and its subfolders).</summary>
    internal sealed class FindInFilesDialog : Form
    {
        private readonly ComboBox _text;
        private readonly RadioButton _byText, _byLabel, _inTabs, _inFolder;
        private readonly ComboBox _label;
        private readonly TextBox _folder, _types;
        private readonly CheckBox _subfolders, _matchCase;

        public SearchRequest Request { get; private set; }

        public FindInFilesDialog(SearchRequest last, IEnumerable<string> labels, string defaultFolder, IEnumerable<string> history)
        {
            Text = "Find in Files";
            Font = SystemFonts.MessageBoxFont;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(Dpi.Scale(10));

            var grid = new TableLayoutPanel { AutoSize = true, ColumnCount = 3, Dock = DockStyle.Fill };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            _byText = new RadioButton { Text = "Text:", AutoSize = true, Checked = !(last?.IsLabel ?? false) };
            _text = new ComboBox { Width = Dpi.Scale(320), DropDownStyle = ComboBoxStyle.DropDown };
            _text.Items.AddRange(history.Distinct().Take(15).ToArray<object>());
            _text.Text = last != null && !last.IsLabel ? last.Text : "";
            _byLabel = new RadioButton { Text = "Label:", AutoSize = true, Checked = last?.IsLabel ?? false };
            _label = new ComboBox { Width = Dpi.Scale(200), DropDownStyle = ComboBoxStyle.DropDownList };
            _label.Items.AddRange(labels.ToArray<object>());
            if (last != null && last.IsLabel && _label.Items.Contains(last.Text)) _label.SelectedItem = last.Text;
            else if (_label.Items.Count > 0) _label.SelectedIndex = 0;

            _inTabs = new RadioButton { Text = "Open tabs", AutoSize = true, Checked = last?.OpenTabs ?? false };
            _inFolder = new RadioButton { Text = "Folder:", AutoSize = true, Checked = !(last?.OpenTabs ?? false) };
            _folder = new TextBox { Width = Dpi.Scale(320), Text = last?.Folder ?? defaultFolder };
            var browse = new Button { Text = "Browse...", AutoSize = true };
            _subfolders = new CheckBox { Text = "Include subfolders", AutoSize = true, Checked = last?.Subfolders ?? true };
            _types = new TextBox { Width = Dpi.Scale(120), Text = last?.FileTypes ?? "*.txt" };
            _matchCase = new CheckBox { Text = "Match case", AutoSize = true, Checked = last?.MatchCase ?? false };

            var whereBox = new Panel { AutoSize = true };
            var typesRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            typesRow.Controls.Add(_subfolders);
            typesRow.Controls.Add(new Label { Text = "   File types:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 6, 0, 0) });
            typesRow.Controls.Add(_types);

            var findButton = new Button { Text = "Find All", AutoSize = true, MinimumSize = new Size(Dpi.Scale(90), 0) };
            var cancel = new Button { Text = "Cancel", AutoSize = true, MinimumSize = new Size(Dpi.Scale(90), 0), DialogResult = DialogResult.Cancel };
            var buttons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, Margin = new Padding(0, Dpi.Scale(10), 0, 0) };
            buttons.Controls.Add(cancel);
            buttons.Controls.Add(findButton);

            int row = 0;
            grid.Controls.Add(new Label { Text = "Find", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, 0, 3, 4) }, 0, row++);
            grid.Controls.Add(_byText, 0, row); grid.Controls.Add(_text, 1, row++);
            grid.Controls.Add(_byLabel, 0, row); grid.Controls.Add(_label, 1, row++);
            grid.Controls.Add(_matchCase, 1, row++);
            grid.Controls.Add(new Label { Text = "Where", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(3, Dpi.Scale(10), 3, 4) }, 0, row++);
            grid.Controls.Add(_inFolder, 0, row); grid.Controls.Add(_folder, 1, row); grid.Controls.Add(browse, 2, row++);
            grid.Controls.Add(typesRow, 1, row++);
            grid.Controls.Add(_inTabs, 0, row++);
            grid.Controls.Add(buttons, 0, row);
            grid.SetColumnSpan(buttons, 3);
            Controls.Add(grid);
            AcceptButton = findButton;
            CancelButton = cancel;

            _text.TextChanged += (s, e) => { if (_text.Focused) _byText.Checked = true; };
            _label.SelectedIndexChanged += (s, e) => { if (_label.Focused) _byLabel.Checked = true; };
            _folder.TextChanged += (s, e) => { if (_folder.Focused) _inFolder.Checked = true; };
            browse.Click += (s, e) =>
            {
                string picked = FolderPicker.Pick(this, "Search in this folder", "Search here", _folder.Text);
                if (picked != null) { _folder.Text = picked; _inFolder.Checked = true; }
            };
            findButton.Click += (s, e) =>
            {
                var request = new SearchRequest
                {
                    IsLabel = _byLabel.Checked,
                    Text = _byLabel.Checked ? _label.SelectedItem as string : _text.Text,
                    MatchCase = _matchCase.Checked,
                    OpenTabs = _inTabs.Checked,
                    Folder = _folder.Text.Trim(),
                    Subfolders = _subfolders.Checked,
                    FileTypes = _types.Text.Trim(),
                };
                if (string.IsNullOrEmpty(request.Text))
                {
                    MessageBox.Show(this, request.IsLabel ? "There are no labels yet (Tools → Labels)." : "Type what to find.", Text);
                    return;
                }
                if (!request.OpenTabs && !Directory.Exists(request.Folder))
                {
                    MessageBox.Show(this, "That folder doesn't exist:\n" + request.Folder, Text);
                    return;
                }
                Request = request;
                DialogResult = DialogResult.OK;
            };
            Shown += (s, e) => { if (_byText.Checked) { _text.Focus(); _text.SelectAll(); } };
        }

        /// <summary>Starts with a label chosen (from the line menu's "Find This Label Everywhere").</summary>
        public void ChooseLabel(string label)
        {
            if (_label.Items.Contains(label)) _label.SelectedItem = label;
            _byLabel.Checked = true;
        }
    }

    /// <summary>The list of Find in Files results at the bottom of the window. Double-click, Enter or the arrow keys open a hit.</summary>
    internal sealed class SearchResultsPanel : Panel
    {
        private readonly ListView _list;
        private readonly Label _title;
        private List<SearchHit> _hits = new List<SearchHit>();

        public event EventHandler<SearchHit> HitChosen;
        public event EventHandler CloseClicked;

        public SearchResultsPanel()
        {
            Height = Dpi.Scale(200);
            Dock = DockStyle.Bottom;
            var header = new Panel { Dock = DockStyle.Top, Height = Dpi.Scale(26), BackColor = Color.FromArgb(240, 240, 240) };
            _title = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(Dpi.Scale(6), 0, 0, 0), Font = new Font(SystemFonts.MessageBoxFont, FontStyle.Bold), AutoEllipsis = true };
            var close = new Button { Text = "✕", Dock = DockStyle.Right, Width = Dpi.Scale(28), FlatStyle = FlatStyle.Flat, TabStop = false, Font = new Font("Segoe UI Symbol", 8f) };
            close.FlatAppearance.BorderSize = 0;
            close.Click += (s, e) => CloseClicked?.Invoke(this, EventArgs.Empty);
            header.Controls.Add(_title);
            header.Controls.Add(close);

            _list = new ListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                HideSelection = false,
                MultiSelect = false,
                BorderStyle = BorderStyle.None,
                Font = SystemFonts.MessageBoxFont,
            };
            _list.Columns.Add("File", Dpi.Scale(200));
            _list.Columns.Add("Line", Dpi.Scale(60), HorizontalAlignment.Right);
            _list.Columns.Add("Text", Dpi.Scale(700));
            _list.DoubleClick += (s, e) => Choose();
            _list.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Choose(); }
            };
            // Arrow keys move through the hits and show each one (focus stays in the list).
            _list.SelectedIndexChanged += (s, e) => { if (_list.Focused && _keyboardMove) Choose(keepFocus: true); };
            _list.PreviewKeyDown += (s, e) => _keyboardMove = e.KeyCode == Keys.Up || e.KeyCode == Keys.Down || e.KeyCode == Keys.PageUp || e.KeyCode == Keys.PageDown || e.KeyCode == Keys.Home || e.KeyCode == Keys.End;
            _list.MouseDown += (s, e) => _keyboardMove = false;

            Controls.Add(_list);
            Controls.Add(header);
        }

        private bool _keyboardMove;

        public IReadOnlyList<SearchHit> Hits => _hits;

        public void ShowHits(string description, List<SearchHit> hits)
        {
            _hits = hits;
            int files = hits.Select(h => h.Path).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            _title.Text = hits.Count + (hits.Count == 1 ? " match" : " matches") + " in " + files + (files == 1 ? " file" : " files") + " · " + description +
                          (hits.Count >= FileSearch.MaxHits ? " (first " + FileSearch.MaxHits + " shown)" : "") + " · double-click or ↑↓ to open";
            _list.BeginUpdate();
            _list.Items.Clear();
            foreach (var hit in hits)
            {
                string text = hit.LineText.Replace('\t', ' ');
                if (text.Length > 300) text = text.Substring(0, 300) + "…";
                _list.Items.Add(new ListViewItem(new[] { hit.Title, (hit.Line + 1).ToString(), text }) { Tag = hit, ToolTipText = hit.Path });
            }
            _list.EndUpdate();
            if (_list.Items.Count > 0)
            {
                _list.Items[0].Selected = true;
                _list.Items[0].Focused = true;
            }
        }

        public void FocusList() => _list.Focus();

        private void Choose(bool keepFocus = false)
        {
            if (_list.SelectedItems.Count == 0) return;
            HitChosen?.Invoke(this, (SearchHit)_list.SelectedItems[0].Tag);
            if (keepFocus) _list.Focus();
        }
    }
}
