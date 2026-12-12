using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TabbedNotepad
{
    /// <summary>A stretch of text marked with a highlighter color (kept in tabs.ini, not in the .txt).</summary>
    internal struct TextHighlight
    {
        public int Start;
        public int Length;
        public Color Color;
        public int End => Start + Length;
    }

    /// <summary>A label (Hosting, GitHub, ...) put on a line from the line numbers.</summary>
    internal struct LineLabel
    {
        public int LineStart;   // offset of the line's first character; moves along with edits
        public string Label;
    }

    // Keeping the note plain and steady (no pasted fonts, no accidental right-to-left or indented
    // paragraphs), spell checking, text highlights and line labels.
    internal sealed partial class NoteEditor
    {
        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_CHAR = 0x0102;
        private const int WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        private const int VK_TAB = 0x09, VK_SHIFT = 0x10, VK_CONTROL = 0x11;
        private const int EM_SETLANGOPTIONS = 0x0478, EM_GETLANGOPTIONS = 0x0479;
        private const int EM_SETEDITSTYLE = 0x04CC;
        private const int EM_SETPARAFORMAT = 0x0447;
        private const int EM_EMPTYUNDOBUFFER = 0x00CD;
        private const int IMF_AUTOKEYBOARD = 0x0001, IMF_AUTOFONT = 0x0002, IMF_AUTOFONTSIZEADJUST = 0x0010, IMF_DUALFONT = 0x0080;
        private const int IMF_SPELLCHECKING = 0x0800;
        private const int SES_USECTF = 0x00010000, SES_CTFALLOWEMBED = 0x00200000, SES_CTFALLOWSMARTTAG = 0x00400000, SES_CTFALLOWPROOFING = 0x00800000;
        private const int SpellStyles = SES_USECTF | SES_CTFALLOWEMBED | SES_CTFALLOWSMARTTAG | SES_CTFALLOWPROOFING;

        /// <summary>Underline misspelled words (Windows 8 and later). Shared by all tabs.</summary>
        public static bool SpellCheck { get; set; } = true;

        /// <summary>Raised when Tab / Shift+Tab is pressed with several lines selected (indent / outdent them).</summary>
        public event EventHandler<bool> IndentRequested;

        private bool _swallowTabChar;

        /// <summary>
        /// Rich edit options: no automatic font switching (a pasted or typed character in another
        /// script would otherwise change the font of what you type next), and spell checking.
        /// </summary>
        public void ApplyControlOptions()
        {
            if (!OnWindows || !IsHandleCreated) return;
            try
            {
                int options = SendMessage(Handle, EM_GETLANGOPTIONS, IntPtr.Zero, IntPtr.Zero).ToInt32();
                options &= ~(IMF_AUTOFONT | IMF_DUALFONT | IMF_AUTOKEYBOARD | IMF_AUTOFONTSIZEADJUST);
                if (HasRichEdit50 && SpellCheck) options |= IMF_SPELLCHECKING;
                else options &= ~IMF_SPELLCHECKING;
                SendMessage(Handle, EM_SETLANGOPTIONS, IntPtr.Zero, (IntPtr)options);
                if (HasRichEdit50)
                    SendMessage(Handle, EM_SETEDITSTYLE, (IntPtr)(SpellCheck ? SpellStyles : 0), (IntPtr)SpellStyles);
            }
            catch (Exception ex) when (ex is EntryPointNotFoundException || ex is DllNotFoundException)
            {
            }
        }

        /// <summary>
        /// Keyboard messages the rich edit control would turn into layout changes the note can't
        /// keep (it's plain text): Ctrl+Shift switches a paragraph to right-to-left (the text jumps
        /// to the right edge), and Tab on a multi-line selection indents paragraphs. Returns true when
        /// the message was handled here.
        /// </summary>
        private bool FilterKeyMessage(ref Message m)
        {
            if (!OnWindows) return false;
            int msg = m.Msg;
            int key = unchecked((int)m.WParam.ToInt64()) & 0xFFFF;
            bool ctrl = (ModifierKeys & Keys.Control) != 0;
            bool shift = (ModifierKeys & Keys.Shift) != 0;

            if (msg == WM_KEYDOWN || msg == WM_KEYUP || msg == WM_SYSKEYDOWN || msg == WM_SYSKEYUP)
            {
                if ((key == VK_SHIFT && ctrl) || (key == VK_CONTROL && shift)) return true;   // no direction switch
            }
            if (msg == WM_KEYDOWN && key == VK_TAB && !ctrl && SelectionLength > 0 && SelectedText.IndexOf('\n') >= 0)
            {
                _swallowTabChar = true;
                IndentRequested?.Invoke(this, !shift);
                return true;
            }
            if (msg == WM_CHAR && key == '\t' && _swallowTabChar)
            {
                _swallowTabChar = false;
                return true;
            }
            return false;
        }

        /// <summary>Makes text that was just pasted look like the rest of the note (font and color).</summary>
        private void KeepPlainFormat(int start, int length)
        {
            if (length <= 0) return;
            int selStart = SelectionStart, selLength = SelectionLength;
            Select(start, length);
            var f = SelectionFont;
            // Compare what you can see (an equal font can still differ in hidden details, and
            // re-applying it would add an invisible step to Undo).
            bool fontDiffers = f == null || f.Name != Font.Name || Math.Abs(f.SizeInPoints - Font.SizeInPoints) > 0.1f || f.Style != Font.Style;
            bool colorDiffers = SelectionColor.ToArgb() != ForeColor.ToArgb();
            if (fontDiffers) SelectionFont = Font;
            if (colorDiffers) SelectionColor = ForeColor;
            Select(selStart, selLength);
        }

        /// <summary>
        /// Puts every paragraph back to plain left-to-right, unindented text, in case a keyboard
        /// shortcut changed it (Format → Fix Text Layout).
        /// </summary>
        public void ResetParagraphs()
        {
            if (!OnWindows || !IsHandleCreated) return;
            int selStart = SelectionStart, selLength = SelectionLength;
            var pf = new PARAFORMAT2
            {
                cbSize = Marshal.SizeOf(typeof(PARAFORMAT2)),
                dwMask = PFM_ALIGNMENT | PFM_STARTINDENT | PFM_RIGHTINDENT | PFM_OFFSET | PFM_RTLPARA | PFM_NUMBERING,
                wAlignment = 1,   // left
            };
            SelectAll();
            SendParaFormat(ref pf);
            Select(selStart, selLength);
        }

        private const int PFM_STARTINDENT = 0x1, PFM_RIGHTINDENT = 0x2, PFM_OFFSET = 0x4, PFM_ALIGNMENT = 0x8;
        private const int PFM_NUMBERING = 0x20, PFM_RTLPARA = 0x10000;

        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        private struct PARAFORMAT2
        {
            public int cbSize;
            public int dwMask;
            public short wNumbering;
            public short wEffects;
            public int dxStartIndent;
            public int dxRightIndent;
            public int dxOffset;
            public short wAlignment;
            public short cTabCount;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public int[] rgxTabs;
            public int dySpaceBefore;
            public int dySpaceAfter;
            public int dyLineSpacing;
            public short sStyle;
            public byte bLineSpacingRule;
            public byte bOutlineLevel;
            public short wShadingWeight;
            public short wShadingStyle;
            public short wNumberingStart;
            public short wNumberingStyle;
            public short wNumberingTab;
            public short wBorderSpace;
            public short wBorderWidth;
            public short wBorders;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessage")]
        private static extern IntPtr SendMessageParaFormat(IntPtr hWnd, int msg, IntPtr wParam, ref PARAFORMAT2 lParam);

        private void SendParaFormat(ref PARAFORMAT2 pf)
        {
            if (pf.rgxTabs == null) pf.rgxTabs = new int[32];
            SendMessageParaFormat(Handle, EM_SETPARAFORMAT, IntPtr.Zero, ref pf);
        }

        // ---------------------------------------------------------------- smooth wheel scrolling

        private const int WM_MOUSEWHEEL = 0x020A;
        private const int EM_GETSCROLLPOS = 0x04DD, EM_SETSCROLLPOS = 0x04DE;

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll", EntryPoint = "SendMessage")]
        private static extern IntPtr SendMessagePoint(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

        /// <summary>Raised whenever the text scrolls (the line numbers follow it).</summary>
        public event EventHandler Scrolled;

        private Timer _wheelTimer;
        private double _wheelTarget, _wheelPos;
        private int _wheelRemainder;

        /// <summary>The note's vertical scroll position in pixels.</summary>
        public int ScrollY
        {
            get
            {
                var p = new POINT();
                SendMessagePoint(Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref p);
                return p.Y;
            }
            set
            {
                var p = new POINT { X = HorizontalScrollPos(), Y = Math.Max(0, value) };
                SendMessagePoint(Handle, EM_SETSCROLLPOS, IntPtr.Zero, ref p);
                Scrolled?.Invoke(this, EventArgs.Empty);
            }
        }

        private int HorizontalScrollPos()
        {
            var p = new POINT();
            SendMessagePoint(Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref p);
            return p.X;
        }

        /// <summary>
        /// The mouse wheel glides the text to its new place in a few quick steps instead of jumping
        /// three lines at once, and a fast spin of the wheel adds up instead of queueing behind
        /// each redraw.
        /// </summary>
        private bool HandleWheel(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL || !OnWindows) return false;
            if ((ModifierKeys & (Keys.Control | Keys.Shift)) != 0) return false;   // zoom, sideways: as usual
            int delta = (short)((unchecked((int)m.WParam.ToInt64()) >> 16) & 0xFFFF);
            int lines = SystemInformation.MouseWheelScrollLines;
            if (lines <= 0) return false;   // "one screen at a time" setting: leave it to the control
            _wheelRemainder += delta;
            int pixels = (int)Math.Round(_wheelRemainder / 120.0 * lines * LineHeight);
            if (pixels == 0) return true;
            _wheelRemainder -= (int)Math.Round(pixels / (double)(lines * LineHeight) * 120.0);
            if (_wheelTimer == null || !_wheelTimer.Enabled) _wheelPos = _wheelTarget = ScrollY;
            _wheelTarget = Math.Max(0, _wheelTarget - pixels);
            int max = Math.Max(0, PositionOf(TextLength).Y + ScrollY + LineHeight - ClientSize.Height);
            _wheelTarget = Math.Min(_wheelTarget, Math.Max(max, _wheelPos));
            if (_wheelTimer == null)
            {
                _wheelTimer = new Timer { Interval = 15 };
                _wheelTimer.Tick += (s, e) =>
                {
                    double step = (_wheelTarget - _wheelPos) * 0.45;
                    if (Math.Abs(_wheelTarget - _wheelPos) < 2 || Math.Abs(step) < 1) { _wheelPos = _wheelTarget; _wheelTimer.Stop(); }
                    else _wheelPos += step;
                    ScrollY = (int)Math.Round(_wheelPos);
                };
            }
            if (!_wheelTimer.Enabled) _wheelTimer.Start();
            return true;
        }

        /// <summary>Scrolls one screenful up or down and puts the cursor on the first line shown.</summary>
        public void PageScroll(bool down)
        {
            if (OnWindows && IsHandleCreated)
            {
                SendMessage(Handle, WM_VSCROLL, (IntPtr)(down ? 3 : 2), IntPtr.Zero);   // SB_PAGEDOWN / SB_PAGEUP
                int top = Math.Max(0, GetFirstCharIndexFromLine(FirstVisibleRow));
                Select(LineStart(LineFromChar(top)), 0);
                return;
            }
            int visible = Math.Max(1, ClientSize.Height / Math.Max(1, LineHeight) - 1);
            int first = LineFromChar(Math.Max(0, GetFirstCharIndexFromLine(FirstVisibleRow)));
            GoToLine(Math.Max(0, Math.Min(LineCount - 1, first + (down ? visible : -visible))));
        }

        // ---------------------------------------------------------------- repainting the marks

        private int _lastSelectionLength;
        private bool _repaintQueued;

        private bool HasMarks =>
            _bookmarks.Count > 0 || _highlightsList.Count > 0 || _lineLabels.Count > 0 ||
            (_highlightTerm != null) || (NoteLabels.Pattern != null && LabelSpans.Count > 0);

        /// <summary>
        /// After an edit, the see-through marks below it may have moved: the rich edit control
        /// redraws only the text it changed, which left stray colored blocks behind. Repaint from
        /// the edited line down.
        /// </summary>
        private void RepaintMarksAfterChange()
        {
            if (!IsHandleCreated || !HasMarks) return;
            int top = Math.Max(0, PositionOf(Math.Min(_lastEditStart, TextLength)).Y - LineHeight);
            if (top < ClientSize.Height) Invalidate(new Rectangle(0, top, ClientSize.Width, ClientSize.Height - top));
        }

        protected override void OnSelectionChanged(EventArgs e)
        {
            base.OnSelectionChanged(e);
            // The selection is drawn straight over the text; when it changes, repaint so the marks
            // under it come back (once, after the mouse or keys have settled).
            bool selectionInvolved = SelectionLength > 0 || _lastSelectionLength > 0;
            _lastSelectionLength = SelectionLength;
            if (!selectionInvolved || !HasMarks || _repaintQueued || !IsHandleCreated) return;
            _repaintQueued = true;
            BeginInvoke((Action)(() =>
            {
                _repaintQueued = false;
                if (!IsDisposed) Invalidate();
            }));
        }

        // ---------------------------------------------------------------- tracking edits

        private int _lastEditStart;

        /// <summary>
        /// Moves the start of something (a highlight, a labeled line) to where it is after an edit:
        /// text typed right before it pushes it along; if the edit swallowed it, the edit's start.
        /// </summary>
        private static int MapStart(int offset, int prefix, int oldEnd, int delta)
        {
            if (offset >= oldEnd) return offset + delta;
            if (offset <= prefix) return offset;
            return prefix;
        }

        /// <summary>Moves the end of a highlight: text typed right after it is not included.</summary>
        private static int MapEnd(int offset, int prefix, int oldEnd, int delta)
        {
            if (offset <= prefix) return offset;
            if (offset >= oldEnd) return offset + delta;
            return oldEnd + delta;
        }

        private void MoveMarksWithEdit(int prefix, int oldEnd, int delta, int newLength)
        {
            _lastEditStart = prefix;
            if (_highlightsList.Count > 0)
            {
                var moved = new List<TextHighlight>();
                foreach (var h in _highlightsList)
                {
                    int start = MapStart(h.Start, prefix, oldEnd, delta);
                    int end = MapEnd(h.End, prefix, oldEnd, delta);
                    start = Math.Max(0, Math.Min(start, newLength));
                    end = Math.Max(start, Math.Min(end, newLength));
                    if (end > start) moved.Add(new TextHighlight { Start = start, Length = end - start, Color = h.Color });
                }
                _highlightsList = moved;
                HighlightsChanged?.Invoke(this, EventArgs.Empty);
            }
            if (_lineLabels.Count > 0)
            {
                var moved = new List<LineLabel>();
                foreach (var l in _lineLabels)
                {
                    int o = Math.Max(0, Math.Min(MapStart(l.LineStart, prefix, oldEnd, delta), newLength));
                    var label = new LineLabel { LineStart = LineStart(LineFromChar(o)), Label = l.Label };
                    if (!moved.Any(x => x.LineStart == label.LineStart && x.Label == label.Label)) moved.Add(label);
                }
                _lineLabels = moved;
                HighlightsChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // ---------------------------------------------------------------- text highlights

        private List<TextHighlight> _highlightsList = new List<TextHighlight>();

        /// <summary>Raised when highlights or line labels change (they are saved with the tab).</summary>
        public event EventHandler HighlightsChanged;

        public IReadOnlyList<TextHighlight> TextHighlights => _highlightsList;

        public void SetTextHighlights(IEnumerable<TextHighlight> highlights)
        {
            int length = TextLength;
            _highlightsList = highlights.Where(h => h.Length > 0 && h.Start >= 0 && h.End <= length).OrderBy(h => h.Start).ToList();
            Invalidate();
        }

        /// <summary>Marks the selected text with a highlighter color (replacing other highlights there).</summary>
        public void HighlightSelection(Color color)
        {
            if (SelectionLength == 0) return;
            int start = SelectionStart, end = SelectionStart + SelectionLength;
            ClearHighlightRange(start, end);
            _highlightsList.Add(new TextHighlight { Start = start, Length = end - start, Color = color });
            _highlightsList = _highlightsList.OrderBy(h => h.Start).ToList();
            HighlightsChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        /// <summary>Removes highlights from the selection (or from the highlight under the cursor).</summary>
        public void ClearHighlightsInSelection()
        {
            int start = SelectionStart, end = SelectionStart + SelectionLength;
            if (end == start)
            {
                var under = _highlightsList.Where(h => h.Start <= start && h.End >= start).ToList();
                if (under.Count == 0) return;
                start = under.Min(h => h.Start);
                end = under.Max(h => h.End);
            }
            ClearHighlightRange(start, end);
            HighlightsChanged?.Invoke(this, EventArgs.Empty);
            Invalidate();
        }

        private void ClearHighlightRange(int start, int end)
        {
            var kept = new List<TextHighlight>();
            foreach (var h in _highlightsList)
            {
                if (h.End <= start || h.Start >= end) { kept.Add(h); continue; }
                if (h.Start < start) kept.Add(new TextHighlight { Start = h.Start, Length = start - h.Start, Color = h.Color });
                if (h.End > end) kept.Add(new TextHighlight { Start = end, Length = h.End - end, Color = h.Color });
            }
            _highlightsList = kept;
        }

        // ---------------------------------------------------------------- line labels

        private List<LineLabel> _lineLabels = new List<LineLabel>();

        /// <summary>(0-based line, label) pairs, in line order.</summary>
        public List<(int Line, string Label)> LineLabels =>
            _lineLabels.Select(l => (LineFromChar(l.LineStart), l.Label)).OrderBy(x => x.Item1).ThenBy(x => x.Item2).ToList();

        public IEnumerable<string> LabelsOnLine(int line)
        {
            int start = LineStart(line);
            return _lineLabels.Where(l => l.LineStart == start).Select(l => l.Label);
        }

        public void SetLineLabels(IEnumerable<(int Line, string Label)> labels)
        {
            int lines = LineCount;
            _lineLabels = labels.Where(l => l.Line >= 0 && l.Line < Math.Max(1, lines) && !string.IsNullOrEmpty(l.Label))
                                .Select(l => new LineLabel { LineStart = LineStart(l.Line), Label = l.Label })
                                .GroupBy(l => (l.LineStart, l.Label)).Select(g => g.First()).ToList();
            Invalidate();
            MarksChanged?.Invoke(this, EventArgs.Empty);
        }

        public void ToggleLineLabel(int line, string label)
        {
            int start = LineStart(line);
            int index = _lineLabels.FindIndex(l => l.LineStart == start && l.Label == label);
            if (index >= 0) _lineLabels.RemoveAt(index);
            else _lineLabels.Add(new LineLabel { LineStart = start, Label = label });
            Invalidate();
            HighlightsChanged?.Invoke(this, EventArgs.Empty);
            MarksChanged?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Renames or removes (newName null) a label on all lines.</summary>
        public bool RenameLineLabel(string oldName, string newName)
        {
            bool changed = false;
            var list = new List<LineLabel>();
            foreach (var l in _lineLabels)
            {
                if (l.Label != oldName) { list.Add(l); continue; }
                changed = true;
                if (newName != null) list.Add(new LineLabel { LineStart = l.LineStart, Label = newName });
            }
            if (changed)
            {
                _lineLabels = list;
                Invalidate();
                MarksChanged?.Invoke(this, EventArgs.Empty);
            }
            return changed;
        }

        /// <summary>Paints text highlights (under everything else) and the label tags at the end of labeled lines.</summary>
        private void PaintHighlightsAndLineLabels(Graphics g, int first, int last)
        {
            foreach (var h in _highlightsList)
            {
                if (h.End < first) continue;
                if (h.Start > last) break;
                using (var fill = new SolidBrush(Color.FromArgb(140, h.Color)))
                    FillRange(g, fill, null, h.Start, h.Length);
            }

            if (_lineLabels.Count == 0) return;
            int firstLine = LineFromChar(first), lastLine = LineFromChar(last);
            using (var font = new Font(SystemFonts.MessageBoxFont.FontFamily, Math.Max(7f, Font.Size * 0.72f), FontStyle.Bold))
            {
                foreach (var group in _lineLabels.GroupBy(l => l.LineStart))
                {
                    int line = LineFromChar(group.Key);
                    if (line < firstLine || line > lastLine) continue;
                    int y = PositionOf(LineStart(line)).Y;
                    // Band down the left edge in the first label's color, tags at the right edge.
                    Color firstColor = NoteLabels.ColorOf(group.First().Label);
                    using (var band = new SolidBrush(Color.FromArgb(50, firstColor)))
                        g.FillRectangle(band, 0, y, ClientSize.Width, LineHeight);
                    int x = ClientSize.Width - Dpi.Scale(4);
                    foreach (var l in group.Reverse())
                    {
                        Size size = TextRenderer.MeasureText(g, l.Label, font, Size.Empty, TextFormatFlags.NoPadding);
                        var chip = new Rectangle(x - size.Width - Dpi.Scale(8), y + Math.Max(0, (LineHeight - size.Height - Dpi.Scale(2)) / 2), size.Width + Dpi.Scale(8), Math.Min(LineHeight, size.Height + Dpi.Scale(2)));
                        Color color = NoteLabels.ColorOf(l.Label);
                        using (var fill = new SolidBrush(color))
                            g.FillRectangle(fill, chip);
                        TextRenderer.DrawText(g, l.Label, font, chip, TabColors.Darker(color, 0.35),
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
                        x = chip.Left - Dpi.Scale(3);
                    }
                }
            }
        }
    }
}
