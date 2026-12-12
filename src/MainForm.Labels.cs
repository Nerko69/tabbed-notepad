using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // Labels on lines: right-click a line number to tag the line with a label (Hosting, GitHub, …).
    internal sealed partial class MainForm
    {
        private void ShowLineMenu(NoteTab tab, int line, Point screen)
        {
            var editor = tab.Editor;
            var menu = new ContextMenuStrip();
            menu.Items.Add(new ToolStripLabel("Line " + (line + 1)) { ForeColor = SystemColors.GrayText });
            var bookmark = new ToolStripMenuItem("Bookmark", null, (s, e) => editor.ToggleBookmark(line)) { Checked = editor.IsBookmarked(line) };
            menu.Items.Add(bookmark);
            menu.Items.Add(new ToolStripSeparator());

            var onLine = editor.LabelsOnLine(line).ToList();
            if (NoteLabels.Items.Count == 0)
                menu.Items.Add(new ToolStripLabel("No labels yet") { ForeColor = SystemColors.GrayText });
            foreach (var label in NoteLabels.Items)
            {
                string word = label.Word;
                var item = new ToolStripMenuItem(word, TabColors.Swatch(label.Color, Dpi.Scale(14)), (s, e) => editor.ToggleLineLabel(line, word))
                {
                    Checked = onLine.Contains(word),
                };
                menu.Items.Add(item);
            }
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("New Label...", null, (s, e) =>
            {
                string word = InputDialog.Ask(this, "New Label", "Label (one word, e.g. Hosting, GitHub, Website):", "");
                word = word?.Trim().Replace(" ", "");
                if (string.IsNullOrEmpty(word)) return;
                if (NoteLabels.Find(word) == null)
                {
                    var labels = NoteLabels.Items.ToList();
                    labels.Add(new NoteLabel { Word = word, Color = TabColors.PickRandom(labels.Select(l => l.Color)) });
                    ApplyLabels(labels);
                }
                if (!editor.LabelsOnLine(line).Contains(word)) editor.ToggleLineLabel(line, word);
            }));
            menu.Items.Add(new ToolStripMenuItem("Manage Labels...", null, (s, e) => ShowLabels()));
            if (onLine.Count > 0)
                menu.Items.Add(new ToolStripMenuItem("Find This Label Everywhere", null, (s, e) => ShowFindInFiles(label: onLine[0])));
            menu.Closed += (s, e) => BeginInvoke((Action)(() => menu.Dispose()));
            menu.Show(screen);
        }
    }
}
