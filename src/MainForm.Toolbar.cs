using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // The toolbar under the menus: lists, checkboxes, indenting, the highlighter, and the five tabs
    // edited most recently (Alt+1 … Alt+5).
    internal sealed partial class MainForm
    {
        private ToolStrip _toolbar;
        private ToolStripMenuItem _toolbarItem;
        private Color _highlightColor = HighlightColors[0].Color;
        private ToolStripSplitButton _highlightButton;
        private readonly ToolStripButton[] _recentButtons = new ToolStripButton[5];
        private ToolStripLabel _recentLabel;

        private static readonly (string Name, Color Color)[] HighlightColors =
        {
            ("Yellow", Color.FromArgb(0xFF, 0xEB, 0x3B)),
            ("Green", Color.FromArgb(0x8B, 0xE0, 0x8B)),
            ("Blue", Color.FromArgb(0x90, 0xCA, 0xF9)),
            ("Pink", Color.FromArgb(0xF8, 0xA5, 0xC2)),
            ("Orange", Color.FromArgb(0xFF, 0xB7, 0x4D)),
        };

        private ToolStrip BuildToolbar()
        {
            _toolbar = new ToolStrip
            {
                GripStyle = ToolStripGripStyle.Hidden,
                Padding = new Padding(Dpi.Scale(4), Dpi.Scale(1), Dpi.Scale(4), Dpi.Scale(1)),
                RenderMode = ToolStripRenderMode.System,
                CanOverflow = true,
                ImageScalingSize = new Size(Dpi.Scale(16), Dpi.Scale(16)),
            };
            ToolStripButton Button(string text, string tip, Action action)
            {
                var b = new ToolStripButton(text) { ToolTipText = tip, DisplayStyle = ToolStripItemDisplayStyle.Text };
                b.Click += (s, e) => { action(); CurrentEditor?.Focus(); };
                return b;
            }
            _toolbar.Items.Add(Button("• List", "Bulleted list: add or remove \"• \" on the selected lines", () => ToggleListPrefix(ListKind.Bullet)));
            _toolbar.Items.Add(Button("1. List", "Numbered list: add or remove 1. 2. 3. on the selected lines", () => ToggleListPrefix(ListKind.Number)));
            _toolbar.Items.Add(Button("☐ Task", "Checkbox: ☐ → ☑ → none on the selected lines (Ctrl+Shift+X)", () => ToggleListPrefix(ListKind.Task)));
            _toolbar.Items.Add(Button("⇥ Indent", "Indent the selected lines (Tab with several lines selected)", () => IndentLines(CurrentEditor, true)));
            _toolbar.Items.Add(Button("⇤ Outdent", "Outdent the selected lines (Shift+Tab with several lines selected)", () => IndentLines(CurrentEditor, false)));
            _toolbar.Items.Add(new ToolStripSeparator());

            _highlightButton = new ToolStripSplitButton("Highlight")
            {
                ToolTipText = "Highlight the selected text (Ctrl+Shift+H). The arrow picks the color.",
                Image = HighlightSwatch(_highlightColor),
                ImageScaling = ToolStripItemImageScaling.None,
            };
            _highlightButton.ButtonClick += (s, e) => { HighlightSelection(); CurrentEditor?.Focus(); };
            foreach (var (name, color) in HighlightColors)
            {
                var c = color;
                _highlightButton.DropDownItems.Add(new ToolStripMenuItem(name, HighlightSwatch(c), (s, e) =>
                {
                    _highlightColor = c;
                    _highlightButton.Image = HighlightSwatch(c);
                    HighlightSelection();
                    CurrentEditor?.Focus();
                }));
            }
            _toolbar.Items.Add(_highlightButton);
            _toolbar.Items.Add(Button("Clear Highlight", "Remove the highlight from the selected text", () => CurrentEditor?.ClearHighlightsInSelection()));
            _toolbar.Items.Add(new ToolStripSeparator());

            _recentLabel = new ToolStripLabel("Last edited:") { ForeColor = SystemColors.GrayText, ToolTipText = "The tabs you changed most recently (Alt+1 … Alt+5). Just looking at a tab doesn't move it." };
            _toolbar.Items.Add(_recentLabel);
            for (int i = 0; i < _recentButtons.Length; i++)
            {
                int slot = i;
                var b = new ToolStripButton((i + 1).ToString()) { Visible = false, AutoToolTip = false };
                b.Click += (s, e) => GoToRecentEdit(slot);
                _recentButtons[i] = b;
                _toolbar.Items.Add(b);
            }

            // Page up / down: one screenful at a time, for reading through a long note.
            var pageDown = new ToolStripButton("▼ Page") { Alignment = ToolStripItemAlignment.Right, ToolTipText = "Show the next screenful of the note (Page Down)" };
            pageDown.Click += (s, e) => CurrentTab?.PageScroll(down: true);
            var pageUp = new ToolStripButton("▲ Page") { Alignment = ToolStripItemAlignment.Right, ToolTipText = "Show the previous screenful of the note (Page Up)" };
            pageUp.Click += (s, e) => CurrentTab?.PageScroll(down: false);
            _toolbar.Items.Add(pageDown);
            _toolbar.Items.Add(pageUp);
            return _toolbar;
        }

        private static Bitmap HighlightSwatch(Color color)
        {
            int size = Dpi.Scale(16);
            var bmp = new Bitmap(size, size);
            using (var g = Graphics.FromImage(bmp))
            using (var fill = new SolidBrush(color))
            using (var pen = new Pen(Color.FromArgb(60, 60, 60)))
            using (var font = new Font("Segoe UI", size * 0.55f, FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.FillRectangle(fill, 1, size / 2, size - 2, size / 2 - 1);
                TextRenderer.DrawText(g, "ab", font, new Rectangle(0, 0, size, size), Color.Black,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.NoPadding);
            }
            return bmp;
        }

        private ToolStripMenuItem _spellCheckItem;

        private void SetSpellCheck(bool on)
        {
            _spellCheckItem.Checked = on;
            NoteEditor.SpellCheck = on;
            foreach (var tab in AllTabs) tab.Editor.ApplyControlOptions();
            _indexDirty = true;
            ScheduleSave();
        }

        private void SetToolbarVisible(bool visible)
        {
            _toolbarItem.Checked = visible;
            _toolbar.Visible = visible;
            _indexDirty = true;
            ScheduleSave();
        }

        private void HighlightSelection()
        {
            var editor = CurrentEditor;
            if (editor == null) return;
            if (editor.SelectionLength == 0)
            {
                SetStatus("Select some text first, then click Highlight");
                return;
            }
            editor.HighlightSelection(_highlightColor);
        }

        // ---------------------------------------------------------------- lists and indenting

        private enum ListKind { Bullet, Number, Task }

        private static readonly Regex ListPrefix = new Regex(@"^(\s*)(•\s|\d+[.)]\s|☐\s|☑\s)?", RegexOptions.Compiled);

        /// <summary>The whole lines the selection touches, selected, and their text.</summary>
        private static List<string> SelectWholeLines(NoteEditor editor, out int start)
        {
            int first = editor.LineFromChar(editor.SelectionStart);
            int endIndex = editor.SelectionStart + editor.SelectionLength;
            int last = editor.LineFromChar(editor.SelectionLength > 0 ? Math.Max(editor.SelectionStart, endIndex - 1) : endIndex);
            start = editor.LineStart(first);
            int end = editor.LineEnd(last);
            editor.Select(start, end - start);
            return editor.PlainText.Substring(start, end - start).Split('\n').ToList();
        }

        private void ToggleListPrefix(ListKind kind)
        {
            var editor = CurrentEditor;
            if (editor == null) return;
            var lines = SelectWholeLines(editor, out int start);
            var content = lines.Where(l => l.Trim().Length > 0).ToList();
            bool Has(string line, ListKind k)
            {
                string p = ListPrefix.Match(line).Groups[2].Value;
                return k == ListKind.Bullet ? p.StartsWith("•") : k == ListKind.Number ? p.Length > 0 && char.IsDigit(p[0]) : p.StartsWith("☐") || p.StartsWith("☑");
            }
            bool allHave = content.Count > 0 && content.All(l => Has(l, kind));
            bool allChecked = kind == ListKind.Task && allHave && content.All(l => ListPrefix.Match(l).Groups[2].Value.StartsWith("☑"));
            bool allUnchecked = kind == ListKind.Task && allHave && content.All(l => ListPrefix.Match(l).Groups[2].Value.StartsWith("☐"));
            int number = 1;
            var result = lines.Select(line =>
            {
                if (line.Trim().Length == 0 && lines.Count > 1) return line;
                var m = ListPrefix.Match(line);
                string indent = m.Groups[1].Value, rest = line.Substring(m.Length);
                string prefix;
                if (kind == ListKind.Task)
                    prefix = allUnchecked ? "☑ " : allChecked ? "" : "☐ ";   // none → ☐ → ☑ → none
                else
                    prefix = allHave ? "" : kind == ListKind.Bullet ? "• " : (number++) + ". ";
                return indent + prefix + rest;
            }).ToList();
            string text = string.Join("\n", result);
            editor.ReplaceSelection(text);
            editor.Select(start, text.Length);
        }

        private void IndentLines(NoteEditor editor, bool indent)
        {
            if (editor == null) return;
            var lines = SelectWholeLines(editor, out int start);
            var result = lines.Select(line =>
            {
                if (indent) return line.Length > 0 ? "\t" + line : line;
                if (line.StartsWith("\t")) return line.Substring(1);
                int spaces = 0;
                while (spaces < 4 && spaces < line.Length && line[spaces] == ' ') spaces++;
                return line.Substring(spaces);
            });
            string text = string.Join("\n", result);
            editor.ReplaceSelection(text);
            editor.Select(start, text.Length);
        }

        /// <summary>
        /// Enter at the end of a list line starts the next item ("• ", "3. ", "☐ "); Enter on an
        /// empty item ends the list. Returns true when it handled the key.
        /// </summary>
        private bool ContinueList(NoteEditor editor)
        {
            if (editor.SelectionLength > 0) return false;
            int caret = editor.SelectionStart;
            int line = editor.LineFromChar(caret);
            int lineStart = editor.LineStart(line);
            string text = editor.PlainText.Substring(lineStart, editor.LineEnd(line) - lineStart);
            if (caret - lineStart < text.Length) return false;   // only at the end of the line
            var m = ListPrefix.Match(text);
            string prefix = m.Groups[2].Value;
            if (prefix.Length == 0) return false;
            if (text.Substring(m.Length).Trim().Length == 0)
            {
                // Empty item: remove it and end the list.
                editor.Select(lineStart, text.Length);
                editor.ReplaceSelection(m.Groups[1].Value);
                return true;
            }
            string next = prefix;
            var number = Regex.Match(prefix, @"^(\d+)([.)])");
            if (number.Success) next = (int.Parse(number.Groups[1].Value) + 1) + number.Groups[2].Value + " ";
            if (prefix.StartsWith("☑")) next = "☐ ";
            editor.ReplaceSelection("\n" + m.Groups[1].Value + next);
            return true;
        }

        // ---------------------------------------------------------------- last edited tabs

        /// <summary>Tabs in the order they were last changed (most recent first).</summary>
        private readonly List<NoteTab> _editedTabs = new List<NoteTab>();

        private void RememberEdit(NoteTab tab)
        {
            if (_editedTabs.Count > 0 && _editedTabs[0] == tab) return;
            _editedTabs.Remove(tab);
            _editedTabs.Insert(0, tab);
            _indexDirty = true;
            UpdateRecentButtons();
        }

        /// <summary>The five most recently changed tabs, other than the one you're in.</summary>
        private List<NoteTab> RecentEdits() =>
            _editedTabs.Where(t => t != CurrentTab && _allTabs.Contains(t)).Take(_recentButtons.Length).ToList();

        private void UpdateRecentButtons()
        {
            if (_toolbar == null) return;
            var recent = RecentEdits();
            _recentLabel.Visible = recent.Count > 0;
            for (int i = 0; i < _recentButtons.Length; i++)
            {
                var b = _recentButtons[i];
                if (i >= recent.Count)
                {
                    if (b.Visible) b.Visible = false;
                    continue;
                }
                string name = recent[i].Text.Length > 16 ? recent[i].Text.Substring(0, 15) + "…" : recent[i].Text;
                string text = (i + 1) + " " + name;
                if (b.Text != text) b.Text = text;
                b.ToolTipText = "Alt+" + (i + 1) + ": " + recent[i].Text;
                if (!b.Visible) b.Visible = true;
            }
        }

        private void GoToRecentEdit(int slot)
        {
            var recent = RecentEdits();
            if (slot >= recent.Count) return;
            ShowTab(recent[slot]);
            recent[slot].Editor.Focus();
        }

        private string RecentEditsSetting() => string.Join("|", _editedTabs.Where(_allTabs.Contains).Take(20).Select(t => t.Id));

        private void LoadRecentEdits(string setting)
        {
            _editedTabs.Clear();
            if (string.IsNullOrEmpty(setting)) return;
            foreach (string id in setting.Split('|'))
            {
                var tab = _allTabs.FirstOrDefault(t => t.Id == id);
                if (tab != null && !_editedTabs.Contains(tab)) _editedTabs.Add(tab);
            }
        }
    }
}
