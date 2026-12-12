using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // Find in Files (Ctrl+Shift+G): text or a label in the open tabs or in a folder and its
    // subfolders, with the matches listed at the bottom of the window.
    internal sealed partial class MainForm
    {
        private SearchResultsPanel _results;
        private Splitter _resultsSplitter;
        private SearchRequest _lastSearch;
        private readonly List<string> _searchHistory = new List<string>();
        private bool _searchRunning;

        private void ShowFindInFiles(string label = null)
        {
            var editor = CurrentEditor;
            if (label == null && editor != null && editor.SelectionLength > 0 && editor.SelectionLength < 100 && editor.SelectedText.IndexOf('\n') < 0)
            {
                _lastSearch = _lastSearch ?? new SearchRequest { Folder = _store.Folder, Subfolders = true };
                _lastSearch.Text = editor.SelectedText;
                _lastSearch.IsLabel = false;
            }
            using (var dialog = new FindInFilesDialog(_lastSearch, NoteLabels.Items.Select(l => l.Word), _store.Folder, _searchHistory))
            {
                if (label != null) dialog.ChooseLabel(label);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                RunSearch(dialog.Request);
            }
        }

        private string FilePathOfTab(NoteTab tab) => tab.IsExternal ? tab.ExternalPath : _store.NotePath(tab.Id);

        private void RunSearch(SearchRequest request)
        {
            if (_searchRunning) return;
            _lastSearch = request;
            if (!request.IsLabel)
            {
                _searchHistory.Remove(request.Text);
                _searchHistory.Insert(0, request.Text);
            }

            // What the open tabs hold right now (they may not be saved yet), taken on this thread.
            var open = new Dictionary<string, (string Text, ICollection<int> Labeled)>(StringComparer.OrdinalIgnoreCase);
            foreach (var tab in AllTabs)
            {
                ICollection<int> labeled = request.IsLabel
                    ? new HashSet<int>(tab.Editor.LineLabels.Where(l => string.Equals(l.Label, request.Text, StringComparison.OrdinalIgnoreCase)).Select(l => l.Line))
                    : null;
                try { open[Path.GetFullPath(FilePathOfTab(tab))] = (tab.Editor.PlainText, labeled); } catch (Exception) { }
            }

            if (request.OpenTabs)
            {
                var hits = new List<SearchHit>();
                foreach (var tab in AllTabs)
                {
                    var o = open.TryGetValue(Path.GetFullPath(FilePathOfTab(tab)), out var v) ? v : (tab.Editor.PlainText, null);
                    hits.AddRange(FileSearch.SearchText(FilePathOfTab(tab), tab.Text, o.Item1, request, o.Item2));
                    if (hits.Count >= FileSearch.MaxHits) break;
                }
                ShowResults(request, hits.Take(FileSearch.MaxHits).ToList());
                return;
            }

            _searchRunning = true;
            Cursor = Cursors.AppStarting;
            SetStatus("Searching " + request.Folder + "…");
            Task.Run(() => FileSearch.SearchFolder(request, path => open.TryGetValue(path, out var v) ? v : ((string, ICollection<int>)?)null))
                .ContinueWith(t =>
                {
                    _searchRunning = false;
                    Cursor = Cursors.Default;
                    if (IsDisposed) return;
                    if (t.Exception != null)
                    {
                        SetStatus("Search failed: " + t.Exception.GetBaseException().Message);
                        return;
                    }
                    ShowResults(request, t.Result);
                }, TaskScheduler.FromCurrentSynchronizationContext());
        }

        private void ShowResults(SearchRequest request, List<SearchHit> hits)
        {
            _resultsSplitter.Visible = true;
            _results.Visible = true;
            _results.ShowHits(request.Describe(), hits);
            SetStatus(hits.Count == 0 ? "No matches for " + request.Describe() : hits.Count + " matches for " + request.Describe());
            if (hits.Count > 0)
            {
                OpenHit(hits[0]);
                _results.FocusList();
            }
        }

        /// <summary>Shows a search hit: its tab (opening the file if needed), its line, and the match selected.</summary>
        private void OpenHit(SearchHit hit)
        {
            string full;
            try { full = Path.GetFullPath(hit.Path); } catch (Exception) { return; }
            var tab = AllTabs.FirstOrDefault(t =>
            {
                try { return string.Equals(Path.GetFullPath(FilePathOfTab(t)), full, StringComparison.OrdinalIgnoreCase); }
                catch (Exception) { return false; }
            });
            if (tab == null)
            {
                if (!File.Exists(full)) { SetStatus("File not found: " + full); return; }
                tab = OpenTextFile(full);
                if (tab == null) return;
            }
            ShowTab(tab);
            var editor = tab.Editor;
            int line = Math.Min(hit.Line, editor.LineCount - 1);
            editor.GoToLine(line);
            int start = editor.LineStart(line);
            if (hit.Column >= 0 && start + hit.Column + hit.Length <= editor.TextLength)
                editor.Select(start + hit.Column, hit.Length);
            SetStatus((hit.Title ?? Path.GetFileName(full)) + ", line " + (line + 1));
        }
    }
}
