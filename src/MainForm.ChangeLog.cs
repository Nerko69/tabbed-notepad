using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // Writing the change log ("!Change log.txt"): each tab's changes are written when you leave the
    // tab, every couple of minutes while you keep typing, and when the app closes.
    internal sealed partial class MainForm
    {
        /// <summary>Each tab's text as it was when its changes were last written to the log.</summary>
        private readonly Dictionary<NoteTab, string> _loggedText = new Dictionary<NoteTab, string>();
        private Timer _logTimer;
        private NoteTab _lastShownTab;

        private void SetupChangeLog()
        {
            _logTimer = new Timer { Interval = 2 * 60 * 1000 };
            _logTimer.Tick += (s, e) => FlushChangeLog();
            _logTimer.Start();
        }

        private void StartLogging(NoteTab tab) => _loggedText[tab] = tab.Editor.PlainText;

        private void EnsureChangeLog()
        {
            try
            {
                ChangeLog.Ensure(_store.Folder);
            }
            catch (Exception)
            {
                // A read-only folder: no log, nothing else is affected.
            }
        }

        /// <summary>Writes what changed in the given tabs (all tabs when null) since the last time.</summary>
        private void FlushChangeLog(IEnumerable<NoteTab> tabs = null)
        {
            var entries = new System.Text.StringBuilder();
            DateTime now = DateTime.Now;
            foreach (var tab in (tabs ?? AllTabs).ToList())
            {
                if (tab == null || tab.IsDisposed) continue;
                string text = tab.Editor.PlainText;
                if (!_loggedText.TryGetValue(tab, out string before)) { _loggedText[tab] = text; continue; }
                string title = tab.IsExternal ? tab.Text + " [" + tab.ExternalPath + "]" : tab.Text;
                string entry = ChangeLog.Entry(now, title, before, text);
                _loggedText[tab] = text;
                if (entry != null) entries.Append(entry);
            }
            LogText(entries.ToString());
        }

        /// <summary>A one-line event in the log (new tab, rename, closed tab).</summary>
        private void LogEvent(string text) =>
            LogText(DateTime.Now.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture) + "  " + text + Environment.NewLine);

        private void LogText(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                ChangeLog.Append(_store.Folder, text);
            }
            catch (Exception ex)
            {
                SetStatus("Could not write the change log: " + ex.Message);
            }
        }

        /// <summary>When you switch tabs, the tab you left gets its changes logged.</summary>
        private void LogTabLeft()
        {
            var previous = _lastShownTab;
            _lastShownTab = CurrentTab;
            if (previous != null && previous != CurrentTab && !previous.IsDisposed) FlushChangeLog(new[] { previous });
        }
    }
}
