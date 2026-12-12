using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // Where characters are on screen, worked out quickly.
    //
    // Asking the rich edit control where a character is (EM_POSFROMCHAR) or which character is at a
    // point (EM_CHARFROMPOS) takes several milliseconds deep in a long note, and drawing the marks,
    // the line numbers and the link under the mouse needed hundreds of those calls each time the
    // note scrolled: about a second per scroll step in a 4000-line note. Instead the screen is
    // worked out from the first visible row (one call), the row height (the same for every row of
    // plain text in one font) and the width of the letters.
    internal sealed partial class NoteEditor
    {
        private const int EM_GETFIRSTVISIBLELINE = 0x00CE;

        /// <summary>The visible rows of the note: the first one, where it is on screen, and the row height.</summary>
        internal struct RowLayout
        {
            public int FirstRow;     // first (partly) visible row (wrapped lines count as several rows)
            public int Top;          // y of that row
            public int Left;         // x where rows start
            public int RowHeight;
        }

        private bool FastLayout => OnWindows && IsHandleCreated;

        private RowLayout _layout;
        private (int Row, int ScrollX, int ScrollY, string Text, int Width) _layoutKey;
        private int _rowHeight;
        private readonly Dictionary<char, double> _charWidths = new Dictionary<char, double>();
        private double _tabWidth;

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            _rowHeight = 0;
            _widthScale = 0;
            _charWidths.Clear();
            _layoutKey = default;
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            _layoutKey = default;
        }

        /// <summary>The visible rows (computed once per scroll position).</summary>
        internal RowLayout Layout()
        {
            int first = SendMessage(Handle, EM_GETFIRSTVISIBLELINE, IntPtr.Zero, IntPtr.Zero).ToInt32();
            var scroll = new POINT();
            SendMessagePoint(Handle, EM_GETSCROLLPOS, IntPtr.Zero, ref scroll);
            var key = (first, scroll.X, scroll.Y, PlainText, ClientSize.Width);
            if (_layoutKey.Text != null && _layoutKey.Equals(key)) return _layout;

            int start = Math.Max(0, GetFirstCharIndexFromLine(first));
            int length = TextLength;
            Point p;
            if (length == 0) p = GetPositionFromCharIndex(0);
            else if (start < length) p = GetPositionFromCharIndex(start);
            else p = new Point(GetPositionFromCharIndex(Math.Max(0, length - 1)).X, GetPositionFromCharIndex(length - 1).Y + RowHeight);
            if (length > 0 && start >= length) p.X = LeftMargin();
            _layout = new RowLayout { FirstRow = first, Top = p.Y, Left = p.X, RowHeight = RowHeight };
            _layoutKey = key;
            return _layout;
        }

        private int LeftMargin() => TextLength == 0 ? 1 : GetPositionFromCharIndex(GetFirstCharIndexFromLine(GetLineFromCharIndex(0))).X;

        /// <summary>Height of one row of text, as the control draws it.</summary>
        internal int RowHeight
        {
            get
            {
                if (_rowHeight > 0) return _rowHeight;
                if (!FastLayout) return Font.Height;
                int second = GetFirstCharIndexFromLine(1);
                if (second > 0 && second < TextLength)
                {
                    int h = GetPositionFromCharIndex(second).Y - GetPositionFromCharIndex(0).Y;
                    if (h > 0) return _rowHeight = h;
                }
                return Font.Height;   // one row only: measure again later
            }
        }

        private double CharWidthF(char c)
        {
            if (_charWidths.TryGetValue(c, out double w)) return w;
            // Ten in a row, so the width doesn't suffer from rounding; then scaled to how wide the
            // control really draws letters (it lays text out a little differently from GDI).
            w = TextRenderer.MeasureText(new string(c, 10), Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width / 10.0;
            w *= WidthScale;
            _charWidths[c] = w;
            return w;
        }

        private double _widthScale;

        /// <summary>
        /// Real width of the note's letters compared with measuring them: found once per font from
        /// the longest of the first lines (two position calls).
        /// </summary>
        private double WidthScale
        {
            get
            {
                if (_widthScale > 0) return _widthScale;
                if (!FastLayout) return 1;
                string text = PlainText;
                int bestStart = -1, bestLength = 0;
                for (int row = 0, start = 0; row < 40 && start >= 0 && start < text.Length; row++)
                {
                    int next = GetFirstCharIndexFromLine(row + 1);
                    int end = next > start ? next : text.Length;
                    int length = end - start;
                    while (length > 0 && (text[start + length - 1] == '\n' || text[start + length - 1] == ' ')) length--;
                    string piece = text.Substring(start, length);
                    if (length > bestLength && piece.IndexOf('\t') < 0) { bestStart = start; bestLength = length; }
                    if (next <= start) break;
                    start = next;
                }
                if (bestLength < 8) return 1;   // not enough text to tell yet
                int a = GetPositionFromCharIndex(bestStart).X, b = GetPositionFromCharIndex(bestStart + bestLength - 1).X;
                double measured = 0;
                for (int i = bestStart; i < bestStart + bestLength - 1; i++)
                    measured += TextRenderer.MeasureText(new string(text[i], 10), Font, Size.Empty, TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width / 10.0;
                if (measured <= 0 || b <= a) return 1;
                _widthScale = (b - a) / measured;
                _charWidths.Clear();
                return _widthScale;
            }
        }

        /// <summary>Width of the text from the start of a row up to (not including) <paramref name="index"/>.</summary>
        private void EnsureTabWidth()
        {
            if (_tabWidth > 0) return;
            using (var g = CreateGraphics()) _tabWidth = g.DpiX / 2;   // the control's default tab stops: every half inch
        }

        private double RowTextWidth(int rowStart, int index)
        {
            EnsureTabWidth();
            string text = PlainText;
            double x = 0;
            for (int i = rowStart; i < index && i < text.Length; i++)
            {
                char c = text[i];
                if (c == '\n') break;
                if (c == '\t') x = (Math.Floor(x / _tabWidth + 1e-6) + 1) * _tabWidth;
                else if (char.IsHighSurrogate(c) && i + 1 < text.Length) { x += TextRenderer.MeasureText(text.Substring(i, 2), Font, Size.Empty, TextFormatFlags.NoPadding).Width; i++; }
                else x += CharWidthF(c);
            }
            return x;
        }

        /// <summary>Screen position of a character, from the row layout.</summary>
        private Point FastPosition(int index)
        {
            var layout = Layout();
            int length = TextLength;
            index = Math.Max(0, Math.Min(index, length));
            int row = GetLineFromCharIndex(index);
            int rowStart = Math.Max(0, GetFirstCharIndexFromLine(row));
            if (index == length && length > 0 && PlainText[length - 1] == '\n')
            {
                // After a final line break: the start of the empty last row.
                row = GetLineFromCharIndex(length - 1) + 1;
                return new Point(layout.Left, layout.Top + (row - layout.FirstRow) * layout.RowHeight);
            }
            int x = layout.Left + (int)Math.Round(RowTextWidth(rowStart, index));
            return new Point(x, layout.Top + (row - layout.FirstRow) * layout.RowHeight);
        }

        /// <summary>The y of a row on screen.</summary>
        internal int RowTop(int row)
        {
            if (!FastLayout) return PositionOf(Math.Max(0, GetFirstCharIndexFromLine(row))).Y;
            var layout = Layout();
            return layout.Top + (row - layout.FirstRow) * layout.RowHeight;
        }

        internal int FirstVisibleRow =>
            FastLayout ? Layout().FirstRow : GetLineFromCharIndex(GetCharIndexFromPosition(new Point(1, 1)));

        /// <summary>
        /// The character at a point: with <paramref name="nearestGap"/> the gap between letters
        /// nearest to it (for the caret), otherwise the letter under it.
        /// </summary>
        private int FastHitTest(Point p, bool nearestGap)
        {
            int length = TextLength;
            if (length == 0) return 0;
            var layout = Layout();
            int lastRow = GetLineFromCharIndex(length);
            int row = layout.FirstRow + (int)Math.Floor((p.Y - layout.Top) / (double)layout.RowHeight);
            if (row > lastRow) return length;
            row = Math.Max(0, row);
            int rowStart = Math.Max(0, GetFirstCharIndexFromLine(row));
            int next = GetFirstCharIndexFromLine(row + 1);
            int rowEnd = next < 0 || next <= rowStart ? length : next;
            string text = PlainText;
            EnsureTabWidth();
            if (rowEnd > rowStart && text[rowEnd - 1] == '\n') rowEnd--;   // the line break is not a letter to click on
            double target = p.X - layout.Left, x = 0;
            for (int i = rowStart; i < rowEnd; i++)
            {
                double w = text[i] == '\t' ? (Math.Floor(x / Math.Max(1, _tabWidth) + 1e-6) + 1) * Math.Max(1, _tabWidth) - x : CharWidthF(text[i]);
                if (target < x + (nearestGap ? w / 2 : w)) return i;
                x += w;
            }
            return nearestGap ? rowEnd : Math.Max(rowStart, rowEnd - (rowEnd > rowStart ? 1 : 0));
        }
    }
}
