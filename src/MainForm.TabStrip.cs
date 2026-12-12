using System;
using System.Drawing;
using System.Windows.Forms;

namespace TabbedNotepad
{
    // With many tabs the rows of tabs take a lot of room. While you work in the text they shrink
    // to thin stripes in the tabs' colors; hovering over them brings the full tabs back.
    internal sealed partial class MainForm
    {
        private ToolStripMenuItem _autoCollapseItem;
        private bool _tabsCollapsed;
        private int _fullTabHeight, _fullItemHeight;
        private Timer _collapseTimer, _expandTimer;

        private int CollapsedTabHeight => Dpi.Scale(7);

        private void SetupTabStripCollapse()
        {
            _collapseTimer = new Timer { Interval = 700 };
            _collapseTimer.Tick += (s, e) =>
            {
                _collapseTimer.Stop();
                if (!MouseOverTabHeaders() && _dragTab == null) CollapseTabs(true);
            };
            _expandTimer = new Timer { Interval = 250 };
            _expandTimer.Tick += (s, e) =>
            {
                _expandTimer.Stop();
                if (MouseOverTabHeaders()) CollapseTabs(false);
            };
            _tabs.MouseMove += (s, e) => { if (_tabsCollapsed && !_expandTimer.Enabled) _expandTimer.Start(); _collapseTimer.Stop(); };
            _tabs.MouseEnter += (s, e) => { if (_tabsCollapsed) _expandTimer.Start(); };
        }

        /// <summary>Called when the mouse or the keyboard is busy in a note.</summary>
        private void WorkingInText()
        {
            if (!_autoCollapseItem.Checked || _tabsCollapsed || _collapseTimer == null) return;
            if (!_collapseTimer.Enabled) _collapseTimer.Start();
        }

        private bool MouseOverTabHeaders()
        {
            if (!_tabs.IsHandleCreated) return false;
            Point p = _tabs.PointToClient(MousePosition);
            if (!_tabs.ClientRectangle.Contains(p)) return false;
            return p.Y < _tabs.DisplayRectangle.Top;
        }

        private void CollapseTabs(bool collapse)
        {
            if (collapse == _tabsCollapsed || _tabs.TabCount == 0) return;
            if (!_tabsCollapsed) _fullTabHeight = _tabs.GetTabRect(0).Height;
            if (collapse && !_autoCollapseItem.Checked) return;
            _tabsCollapsed = collapse;
            // ItemSize only changes the height of the tabs: the tab control isn't rebuilt (that
            // would lose each note's undo history), and every tab keeps its place.
            if (_fullItemHeight == 0) _fullItemHeight = _fullTabHeight;
            _tabs.ItemSize = new Size(0, collapse ? CollapsedTabHeight : _fullItemHeight);
            if (!collapse && _tabs.GetTabRect(0).Height != _fullTabHeight)
            {
                // The tab is drawn a little taller than the size asked for: ask for that much less.
                _fullItemHeight += _fullTabHeight - _tabs.GetTabRect(0).Height;
                _tabs.ItemSize = new Size(0, _fullItemHeight);
            }
            _tabs.Invalidate();
        }

        private void SetAutoCollapse(bool on)
        {
            _autoCollapseItem.Checked = on;
            if (!on) CollapseTabs(false);
            _indexDirty = true;
            ScheduleSave();
        }

        /// <summary>A tab drawn as a thin stripe in its color while the tabs are collapsed.</summary>
        private void DrawCollapsedTab(Graphics g, NoteTab tab, Rectangle r, bool selected, Color color)
        {
            // A little deeper than the tab's own (pale) color, so the stripes are easy to tell apart.
            using (var fill = new SolidBrush(selected ? TabColors.Darker(color, 0.6) : TabColors.Darker(color, 0.88)))
                g.FillRectangle(fill, r.X + 1, r.Y + 1, Math.Max(1, r.Width - 2), Math.Max(1, r.Height - 2));
        }
    }
}
