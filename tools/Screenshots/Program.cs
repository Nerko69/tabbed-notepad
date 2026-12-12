using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace TabbedNotepad.Screenshots
{
    /// <summary>
    /// Opens Tabbed Notepad with demo notes, checks the main features work and takes the
    /// screenshots used in docs/user-guide.md. Run on Windows (CI does): Screenshots.exe [outputFolder]
    /// Exit code = number of failed checks.
    /// </summary>
    internal static class Program
    {
        private static int _failures;
        private static string _outDir;

        [STAThread]
        private static int Main(string[] args)
        {
            _outDir = Path.GetFullPath(args.Length > 0 ? args[0] : "screenshots");
            Directory.CreateDirectory(_outDir);
            // On the (throw-away) CI machine use the normal Documents\TabbedNotepad, so the screenshots
            // show the usual path; anywhere else use a temporary folder, never someone's real notes.
            string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            bool ci = Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true";
            string root = ci && !Directory.Exists(Path.Combine(documents, "TabbedNotepad"))
                ? documents
                : Path.Combine(Path.GetTempPath(), "TabbedNotepadDemo-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string notes = Path.Combine(root, "TabbedNotepad");
            string elsewhere = Path.Combine(root, "Shopping");
            CreateDemoNotes(notes, elsewhere);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.ThreadException += (s, e) => Fail("Unhandled exception: " + e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Console.WriteLine("UNHANDLED (background thread): " + e.ExceptionObject);
            System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (s, e) => Console.WriteLine("UNOBSERVED TASK: " + e.Exception);

            // Keep the mouse pointer away from the window so it doesn't hover over anything.
            Cursor.Position = new Point(SystemInformation.VirtualScreen.Right - 5, SystemInformation.VirtualScreen.Bottom - 5);
            var form = new MainForm(new NoteStore(notes));
            // Run the checks inside Application.Run, so the app starts and exits exactly as it does for
            // a user: a crash while shutting down then fails this program too.
            form.Shown += (s, e) => form.BeginInvoke((Action)(() =>
            {
                Pump(1500);
                try
                {
                    RunScenes(form, notes, elsewhere);
                }
                catch (Exception ex)
                {
                    Fail("Scene crashed: " + ex);
                    Shot(form, "zz-crash.png");
                }
                form.Close();
            }));
            Application.Run(form);
            Console.WriteLine(_failures == 0 ? "All checks passed." : _failures + " check(s) failed.");
            Console.WriteLine("Exit code: " + _failures);
            return _failures;
        }

        private static void RunScenes(MainForm form, string notes, string elsewhere)
        {
            // The tabs shrink by themselves when the mouse or keys are busy in a note; keep them
            // full size for the checks and screenshots (scene 17 shrinks them on purpose).
            Call(form, "SetAutoCollapse", false);
            var tabs = Get<TabControl>(form, "_tabs");
            tabs.SelectedIndex = 0;
            var alpha = (NoteTab)tabs.SelectedTab;
            alpha.Editor.Select(0, 0);
            Pump(500);

            // 1. Colored tabs in several rows.
            Check(tabs.TabCount >= 12, "demo tabs loaded (" + tabs.TabCount + ")");
            Check(tabs.Multiline, "tabs in multiple rows by default");
            Check(form.Text.StartsWith("Project Alpha"), "title bar shows the tab name: " + form.Text);
            Check(tabs.TabPages.Cast<NoteTab>().All(t => !t.TabColor.IsEmpty && t.TabColor != SystemColors.Control), "every tab has a color");
            Shot(form, "01-main.png");

            // 2. Undo really works (it used to be wiped by pasting), including for paste and time/date.
            var editor = alpha.Editor;
            string before = editor.PlainText;
            editor.Select(editor.TextLength, 0);
            editor.ReplaceSelection("\nextra line");
            Clipboard.SetText("PASTED TEXT");
            editor.PastePlainText();
            Pump(200);
            Check(editor.PlainText.Contains("PASTED TEXT"), "plain-text paste");
            editor.Undo(); Pump(100);
            string afterOneUndo = editor.PlainText;
            editor.Undo(); Pump(100);
            Check(editor.PlainText == before, "Undo takes back paste and typing" + (editor.PlainText == before ? "" :
                " | after 1 undo ends: " + afterOneUndo.Substring(Math.Max(0, afterOneUndo.Length - 40)).Replace("\n", "\\n") +
                " | after 2: " + editor.PlainText.Substring(Math.Max(0, editor.PlainText.Length - 40)).Replace("\n", "\\n") +
                " | before: " + before.Substring(Math.Max(0, before.Length - 40)).Replace("\n", "\\n")));
            if (!IsMono)   // Mono's own RichTextBox Redo is broken; Windows uses the real control
            {
                editor.Redo(); Pump(100);
                Check(editor.PlainText.Contains("extra line"), "Redo");
                editor.Undo(); Pump(100);
                Check(editor.PlainText == before, "Undo after Redo");
            }

            // 3. Pop-up search (Ctrl+F): "This tab" by default, a count circle on every tab with
            //    matches, markers next to the scroll bar, Enter jumps to the next match.
            var searchBox = Get<ToolStripTextBox>(form, "_searchBox");
            var searchCount = Get<ToolStripLabel>(form, "_searchCount");
            var scope = Get<ToolStripComboBox>(form, "_searchScope");
            Check(scope.SelectedIndex == 0, "search defaults to This tab");
            tabs.SelectedIndex = 0;
            alpha.Editor.Select(0, 0);
            Pump(200);
            Call(form, "ShowFindPopup");
            var popup = Get<FindPopup>(form, "_findPopup");
            popup.SearchTextBox.Text = "client";   // as if typed
            Pump(150);
            Check(searchBox.Text == "client", "pop-up search and search box stay in sync");
            Call(form, "UpdateSearchHighlights");
            Check(searchCount.Text == "2 matches in this tab", "This tab searches only this tab: " + searchCount.Text);
            var badges = Get<Dictionary<NoteTab, int>>(form, "_tabMatchCounts");
            Check(badges.Count == 0 && tabs.TabPages.Cast<NoteTab>().Where(t => t != alpha).All(t => t.Editor.HighlightTerm == null),
                "This tab leaves the other tabs alone");
            Call(form, "FindFromSearchBox", true);
            Call(form, "FindFromSearchBox", true);
            Check(searchCount.Text.StartsWith("2 of 2"), "match number shown: " + searchCount.Text);
            int matchAt = alpha.Editor.SelectionStart;
            popup.SearchTextBox.Focus();
            Call(form, "SearchKeyDown", new KeyEventArgs(Keys.Up));
            Check(alpha.Editor.SelectionStart < matchAt, "Up arrow goes to the previous match");
            Call(form, "SearchKeyDown", new KeyEventArgs(Keys.Down));
            Check(alpha.Editor.SelectionStart == matchAt, "Down arrow goes to the next match");
            scope.SelectedIndex = 1;   // All tabs: counts on the tabs
            Pump(200);
            Check(searchCount.Text.Contains("tabs"), "all tabs count: " + searchCount.Text);
            Check(badges.Count >= 4 && badges[alpha] == 2, "match counts on the tabs: " + string.Join(", ", badges.Select(b => b.Key.Text + "=" + b.Value)));
            Check(popup.CountText == searchCount.Text, "pop-up shows the count too");
            Pump(400);
            Shot(form, "02-search.png");
            scope.SelectedIndex = 0;
            Pump(100);
            Call(form, "CloseFindPopup");
            Check(searchBox.Text == "" && badges.Count == 0, "closing the pop-up clears the search");

            // 4. Find dialog with Select All.
            tabs.SelectedIndex = 0;
            Pump(200);
            Call(form, "ShowFind");
            var find = Get<FindDialog>(form, "_findDialog");
            find.SearchText = "notes";
            find.Location = new Point(form.Right - find.Width - 40, form.Top + form.Height / 2 - 40);
            ClickButton(find, "Select All");
            Pump(500);
            var result = AllControls(find).OfType<Label>().FirstOrDefault(l => l.Text.Contains("match"));
            Check(result != null, "Select All shows a count: " + result?.Text);
            ShotUnion("03-find-select-all.png", form.Bounds, find.Bounds);
            find.Hide();
            Pump(200);

            // 5. Links: hovering shows a copy icon at the end of the link.
            tabs.SelectedIndex = 0;
            alpha.Editor.Select(0, 0);
            Pump(300);
            var link = alpha.Editor.Links.FirstOrDefault();
            Check(link.Url != null && link.Url.StartsWith("https://"), "link detected: " + link.Url);
            if (link.Url != null)
            {
                Point p = alpha.Editor.GetPositionFromCharIndex(link.Start + 4);
                p.Offset(2, alpha.Editor.Font.Height / 2);
                Cursor.Position = alpha.Editor.PointToScreen(p);
                Call(alpha, "UpdateCopyButton", p);
                Pump(400);
                var copyButton = Get<CopyLinkButton>(alpha, "_copyButton");
                Check(copyButton.Visible && copyButton.Url == link.Url, "copy icon shown for the link");
                Shot(form, "04-link-copy.png");
                copyButton.Visible = false;
            }

            // 6. Tab right-click menu with colors.
            var tabMenu = Get<ContextMenuStrip>(form, "_tabMenu");
            Rectangle tabRect = tabs.GetTabRect(tabs.SelectedIndex);
            tabMenu.Show(tabs, new Point(tabRect.Left + tabRect.Width / 2, tabRect.Bottom - 4));
            Pump(300);
            var colorItem = tabMenu.Items.OfType<ToolStripMenuItem>().First(i => i.Text.Contains("Color"));
            colorItem.ShowDropDown();
            Pump(500);
            ShotUnion("05-tab-color.png", form.Bounds, tabMenu.Bounds, colorItem.DropDown.Bounds);
            tabMenu.Close();
            Pump(200);

            // 7. File menu: Open Text File, Open Folder, Save All Tabs As...
            var fileMenu = (ToolStripMenuItem)form.MainMenuStrip.Items[0];
            fileMenu.ShowDropDown();
            Pump(500);
            ShotUnion("06-file-menu.png", form.Bounds, fileMenu.DropDown.Bounds);
            fileMenu.HideDropDown();
            Pump(200);

            // 8. A text file opened from another folder: saved back where it came from.
            string shopping = Path.Combine(elsewhere, "Shopping list.txt");
            Call(form, "OpenTextFile", shopping);
            Pump(500);
            var fileTab = (NoteTab)tabs.SelectedTab;
            Check(fileTab.IsExternal && fileTab.Text == "Shopping list", "text file opened in a tab");
            fileTab.Editor.Select(fileTab.Editor.TextLength, 0);
            fileTab.Editor.ReplaceSelection("\ncoffee");
            Call(form, "SaveAll", true, false);
            Check(File.ReadAllText(shopping).Contains("coffee"), "text file saved back in its own folder");
            Check(!File.Exists(Path.Combine(notes, "Shopping list.txt")), "no copy made in the notes folder");
            Pump(300);
            Shot(form, "07-text-file-tab.png");

            // 9. Everything comes back after a restart.
            var reloaded = new NoteStore(notes).Load();
            Check(reloaded.Count == tabs.TabCount, "all tabs saved (" + reloaded.Count + " of " + tabs.TabCount + ")");
            Check(reloaded.All(n => n.Color.HasValue), "tab colors saved");
            Check(reloaded.Any(n => n.ExternalPath != null), "opened text file remembered");

            // 10. Organizing: date lines, labels, bookmarks, navigator, word count, links.
            tabs.SelectedTab = tabs.TabPages.Cast<NoteTab>().First(t => t.Text == "Domains");
            Pump(300);
            var domains = (NoteTab)tabs.SelectedTab;
            var ed = domains.Editor;
            Check(domains.Text == "Domains", "Domains tab");
            Check(ed.SectionLines.Count == 2, "date lines found: " + ed.SectionLines.Count);
            Check(ed.LabelSpans.Count(l => l.Label?.Word == "AVADOMS") == 3 && ed.LabelSpans.Count(l => l.Label?.Word == "REGISTERED") == 1,
                "labels found: " + string.Join(", ", ed.LabelSpans.Select(l => l.Label?.Word)));
            Check(ed.BookmarkLines.SequenceEqual(new[] { 2, 6 }), "bookmarks loaded: " + string.Join(",", ed.BookmarkLines.Select(l => l + 1)));
            // Typing above a bookmark moves it down with its line.
            ed.Select(0, 0);
            ed.ReplaceSelection("new first line\n");
            Pump(200);
            Check(ed.BookmarkLines.SequenceEqual(new[] { 3, 7 }), "bookmarks move with their lines: " + string.Join(",", ed.BookmarkLines.Select(l => l + 1)));
            ed.Undo();
            Pump(200);
            ed.ToggleBookmark(0);
            Check(ed.IsBookmarked(0), "click-to-bookmark");
            ed.ToggleBookmark(0);
            // Insert date line (Ctrl+D).
            ed.Select(ed.TextLength, 0);
            Call(form, "InsertDateLine");
            Check(ed.SectionLines.Count == 3 && ed.LineText(ed.SectionLines[2]) == new string('-', 99) + DateTime.Now.ToString("yyyy-MM-dd"), "Insert Date Line (99 dashes)");
            ed.Undo();
            Pump(200);
            Check(ed.SectionLines.Count == 2, "Undo of the date line");
            Call(form, "UpdateInfo");
            var stats = Get<ToolStripStatusLabel>(form, "_statsLabel");
            Check(stats.Text.Contains("words") && stats.Text.Contains("characters"), "word counter: " + stats.Text);
            Call(form, "SetNavigator", true);
            ed.Select(0, 0);
            Pump(600);
            Shot(form, "09-organize.png");
            Call(form, "SaveAll", true, false);
            var saved = new NoteStore(notes).Load().First(n => n.Id == "Domains");
            Check(saved.Bookmarks.SequenceEqual(new[] { 2, 6 }), "bookmarks saved: " + string.Join(",", saved.Bookmarks.Select(l => l + 1)));

            // Labels window.
            var labelsDialog = new LabelsDialog(NoteLabels.Items);
            labelsDialog.StartPosition = FormStartPosition.Manual;
            labelsDialog.Location = new Point(form.Left + 120, form.Top + 120);
            labelsDialog.Show(form);
            Pump(500);
            ShotUnion("10-labels.png", form.Bounds, labelsDialog.Bounds);
            CheckButtonsFit(labelsDialog, "Labels");
            labelsDialog.Close();
            var categoriesDialog = new CategoriesDialog(TabCategories.Items, c => 0);
            categoriesDialog.Show(form);
            Pump(300);
            CheckButtonsFit(categoriesDialog, "Tab Categories");
            categoriesDialog.Close();
            Pump(200);

            // All Links window and web page.
            var linkStore = Get<LinkStore>(form, "_links");
            Check(linkStore.All.Count() >= 5, "links remembered: " + linkStore.All.Count());
            Check(File.Exists(Path.Combine(notes, LinkStore.FileName)), "links.tsv written");
            var current = (HashSet<string>)Call(form, "CurrentUrls");
            string page = linkStore.WriteWebPage(notes, current);
            Check(File.ReadAllText(page).Contains("namecheap.com"), "links web page generated");
            var linksDialog = new LinksDialog(linkStore, current, url => false, () => page);
            linksDialog.StartPosition = FormStartPosition.Manual;
            linksDialog.Location = new Point(form.Left + 60, form.Top + 90);
            linksDialog.Show(form);
            Pump(500);
            ShotUnion("11-links.png", form.Bounds, linksDialog.Bounds);
            linksDialog.Close();
            Call(form, "SetNavigator", false);
            Pump(200);

            // 11. New tabs start with the date/time and their file path; Copy File Path; categories.
            var newTab = (NoteTab)Call(form, "CreateTab", "Course ideas", "Course");
            string[] header = newTab.Editor.PlainText.Split('\n');
            Check(header[0].StartsWith("Date/Time\t") && header[1] == "Path\t\t" + Path.Combine(notes, "Course ideas.txt"),
                "new tab header: " + header[0] + " | " + header[1]);
            Check(newTab.Category == "Course", "new tab category");
            Call(form, "RenameTabTo", newTab, "Course plan");
            Check(newTab.Editor.LineText(1) == "Path\t\t" + Path.Combine(notes, "Course plan.txt"), "header path follows a rename: " + newTab.Editor.LineText(1));
            Check(!File.Exists(Path.Combine(notes, "Course ideas.txt")) && File.Exists(Path.Combine(notes, "Course plan.txt")),
                "rename moves the file (no copy left under the old name)");
            var allTabs = Get<List<NoteTab>>(form, "_allTabs");
            Check(!Get<ToolStripMenuItem>(form, "_groupTabsItem").Checked, "grouping tabs is off unless turned on");
            Call(form, "SetGroupTabs", true);
            Check(allTabs.FindIndex(t => t.Category == "CC247") + 1 == allTabs.FindLastIndex(t => t.Category == "CC247")
                  && allTabs.FindIndex(t => t.Category == "WP Plugin") + 1 == allTabs.FindLastIndex(t => t.Category == "WP Plugin"),
                "tabs grouped by category: " + string.Join(", ", allTabs.Select(t => t.Text + (t.Category != null ? "[" + t.Category + "]" : ""))));
            Call(form, "SetTabCategory", newTab, "CC247");
            Check(allTabs.IndexOf(newTab) == allTabs.FindLastIndex(t => t.Category == "CC247") && allTabs.IndexOf(newTab) == allTabs.FindIndex(t => t.Category == "CC247") + 2,
                "a tab put in a category joins its group: " + allTabs.IndexOf(newTab));
            Call(form, "SetTabCategory", newTab, "Course");
            Call(form, "SetGroupTabs", false);
            Call(form, "CopyFilePath", newTab);
            Check(Clipboard.GetText() == Path.Combine(notes, "Course plan.txt"), "Copy File Path: " + Clipboard.GetText());

            int all = tabs.TabCount;
            Call(form, "SetCategoryFilter", "CC247");
            Check(tabs.TabCount == 2 && tabs.TabPages.Cast<NoteTab>().All(t => t.Category == "CC247"), "category filter shows CC247 tabs: " + tabs.TabCount);
            var categoryMenu = Get<ToolStripMenuItem>(form, "_categoryMenu");
            Check(categoryMenu.Text.Contains("CC247"), "category menu shows the filter: " + categoryMenu.Text);
            categoryMenu.ShowDropDown();
            Pump(500);
            ShotUnion("12-categories.png", form.Bounds, categoryMenu.DropDown.Bounds);
            categoryMenu.HideDropDown();
            Call(form, "SaveAll", true, false);
            var savedNotes = new NoteStore(notes).Load();
            Check(savedNotes.Count(n => n.Category == "CC247") == 2 && savedNotes.Count == all, "categories saved and hidden tabs kept");
            Call(form, "SetCategoryFilter", (string)null);
            Check(tabs.TabCount == all, "all tabs shown again");

            var version = System.Diagnostics.FileVersionInfo.GetVersionInfo(typeof(MainForm).Assembly.Location);
            Check(version.ProductName == "Tabbed Notepad application by WebProgress.AI" && version.FileDescription == "Tabbed Notepad for better productivity",
                "file properties: " + version.FileDescription + " / " + version.ProductName + " / " + version.FileVersion);
            tabs.SelectedIndex = 0;
            Pump(300);

            // 12. Quick tab switcher (Ctrl+P).
            Check(QuickSwitcher.Score("prjal", "Project Alpha", null) > 0, "switcher finds letters in order");
            Check(QuickSwitcher.Score("cc2", "Client B", "CC247") > 0, "switcher matches categories");
            Check(QuickSwitcher.Score("xyz", "Client B", "CC247") == 0, "switcher skips non-matches");
            var recent = (List<NoteTab>)Call(form, "TabsByRecentUse");
            Check(recent.Count == tabs.TabCount && recent[0] == tabs.SelectedTab, "recently used tabs first");
            var switcher = new QuickSwitcher(recent);
            switcher.Query = "cli";
            Check(switcher.Results.Count > 0 && switcher.Results[0].Text == "Client B", "switcher: \"cli\" finds Client B first: " + string.Join(", ", switcher.Results.Select(t => t.Text)));
            switcher.Location = new Point(form.Left + (form.Width - switcher.Width) / 2, form.Top + 110);
            switcher.Show(form);
            Pump(500);
            ShotUnion("13-quick-switcher.png", form.Bounds, switcher.Bounds);
            switcher.DialogResult = DialogResult.Cancel;
            switcher.Close();
            Pump(200);

            // 13. Daily backup: made in the background when the app starts.
            string backups = Path.Combine(notes, "Backups");
            string daily = Path.Combine(backups, Backup.DailyFileName(DateTime.Now));
            for (int i = 0; i < 50 && !File.Exists(daily); i++) Pump(100);
            Check(File.Exists(daily), "daily backup made at start: " + daily);
            if (File.Exists(daily))
            {
                using (var zip = System.IO.Compression.ZipFile.OpenRead(daily))
                {
                    var names = zip.Entries.Select(en => en.FullName).ToList();
                    Check(names.Contains("Project Alpha.txt") && names.Contains("tabs.ini") && !names.Any(n => n.StartsWith("Backups/")),
                        "backup holds the notes (" + names.Count + " files)");
                }
            }
            string manual = Backup.Create(notes, backups, new[] { shopping }, DateTime.Now, timestamped: true);
            using (var zip = System.IO.Compression.ZipFile.OpenRead(manual))
                Check(zip.Entries.Any(en => en.FullName == "Other files/Shopping list.txt"), "backup includes text files opened from elsewhere");
            File.WriteAllText(Path.Combine(backups, "TabbedNotepad-2020-01-01.zip"), "old");
            File.WriteAllText(Path.Combine(backups, "TabbedNotepad-2020-01-01-0930.zip"), "old");
            int removed = Backup.Prune(backups, Backup.KeepDays, DateTime.Now);
            Check(removed == 2 && File.Exists(daily) && File.Exists(manual), "backups older than " + Backup.KeepDays + " days removed: " + removed);

            // 15. Date/Time button, pasted tables and pictures, keeping the old file on rename.
            Check(MainForm.DateTimeStamp(new DateTime(2026, 10, 16, 22, 45, 0)) == "10/16/2026-10:45 PM", "Date/Time stamp: " + MainForm.DateTimeStamp(new DateTime(2026, 10, 16, 22, 45, 0)));
            Check(MainForm.CategoryTag("CC247") == "CC2" && MainForm.CategoryTag("WP Plugin") == "WPP", "category tags: " + MainForm.CategoryTag("CC247") + " " + MainForm.CategoryTag("WP Plugin"));
            string table = HtmlTables.ToText("Version:0.9\r\n<html><body><!--StartFragment--><p>Prices</p><table><tr><th>Item</th><th>Price</th></tr>" +
                "<tr><td>Tea &amp; milk</td><td>3.50</td></tr><tr><td>Coffee</td><td>12.00</td></tr></table><!--EndFragment--></body></html>");

            Check(table != null && table.Contains("│ Item       │ Price │") && table.Contains("│ Tea & milk │  3.50 │") && table.StartsWith("Prices\n┌"), "pasted HTML table becomes a text table");
            Check(HtmlTables.ToText("<b>no table</b>") == null, "HTML without a table pastes as plain text");
            alpha = (NoteTab)tabs.TabPages[0];
            tabs.SelectedTab = alpha;
            using (var picture = new Bitmap(40, 30))
            {
                string imageLink = (string)Call(form, "SavePastedImage", picture);
                Check(imageLink != null && imageLink.StartsWith("Image: file:///") && File.Exists(new Uri(imageLink.Substring(7).Trim()).LocalPath), "pasted picture saved: " + imageLink?.Trim());
                Check(NoteEditor.FindLinks(imageLink ?? "").Any(), "picture link is clickable");
            }
            var keepItem = Get<ToolStripMenuItem>(form, "_keepOldFileItem");
            keepItem.Checked = true;
            Call(form, "RenameTabTo", newTab, "Course outline");
            Check(File.Exists(Path.Combine(notes, "Course plan.txt")) && File.Exists(Path.Combine(notes, "Course outline.txt")), "rename with Keep Old File keeps both files");
            keepItem.Checked = false;

            // 16. Image links show a preview; background colors; copyable keyboard shortcuts.
            Check(ImagePreview.IsImageUrl("https://example.com/pics/cat.jpg") && ImagePreview.IsImageUrl("file:///C:/notes/Images/a%20b.png")
                  && !ImagePreview.IsImageUrl("https://example.com/page"), "image links recognised for the preview");
            Call(form, "SetNoteColors", Color.FromArgb(0x1E, 0x1E, 0x1E), Color.FromArgb(0xD8, 0xD8, 0xD8));
            Check(alpha.Editor.BackColor.ToArgb() == Color.FromArgb(0x1E, 0x1E, 0x1E).ToArgb() && alpha.Editor.ForeColor.ToArgb() == Color.FromArgb(0xD8, 0xD8, 0xD8).ToArgb(), "background color applied to the notes");
            Pump(300);
            Shot(form, "14-night-colors.png");
            Call(form, "SaveAll", true, false);
            Check(File.ReadAllText(Path.Combine(notes, "tabs.ini")).Contains("noteback=#1E1E1E"), "background color saved");
            Call(form, "SetNoteColors", Color.White, Color.Black);
            var shortcuts = new TextWindow("Keyboard Shortcuts", "Ctrl+T     New tab");
            shortcuts.Show(form);
            Pump(200);
            Check(shortcuts.Controls.OfType<TextBox>().Any(t => t.ReadOnly && t.Text.Contains("Ctrl+T")), "keyboard shortcuts in a copyable text box");
            CheckButtonsFit(shortcuts, "Keyboard Shortcuts");
            shortcuts.Close();
            tabs.SelectedTab = alpha;
            Pump(200);
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) CheckMouseSelection(alpha.Editor);

            // 17. Toolbar: lists, checkboxes, indenting, highlights; line labels; last edited tabs;
            //     the change log; shrinking tabs; Find in Files.
            var toolbar = Get<ToolStrip>(form, "_toolbar");
            Check(toolbar.Visible && toolbar.Items.Count > 8, "toolbar shown");
            var list = (NoteTab)Call(form, "CreateTab", "Checklist", null);
            var led = list.Editor;
            led.Select(led.TextLength, 0);
            led.ReplaceSelection("milk\nbread");
            Pump(100);
            int bodyStart = led.PlainText.IndexOf("milk");
            led.Select(bodyStart, led.TextLength - bodyStart);
            object Bullet = Enum.Parse(typeof(MainForm).GetNestedType("ListKind", BindingFlags.NonPublic), "Bullet");
            object Number = Enum.Parse(typeof(MainForm).GetNestedType("ListKind", BindingFlags.NonPublic), "Number");
            object Task = Enum.Parse(typeof(MainForm).GetNestedType("ListKind", BindingFlags.NonPublic), "Task");
            Call(form, "ToggleListPrefix", Bullet);
            Check(led.PlainText.EndsWith("• milk\n• bread"), "bulleted list: " + led.PlainText.Substring(bodyStart));
            Call(form, "ToggleListPrefix", Number);
            Check(led.PlainText.EndsWith("1. milk\n2. bread"), "numbered list: " + led.PlainText.Substring(bodyStart));
            Call(form, "ToggleListPrefix", Task);
            Check(led.PlainText.EndsWith("☐ milk\n☐ bread"), "checkboxes: " + led.PlainText.Substring(bodyStart));
            Call(form, "ToggleListPrefix", Task);
            Check(led.PlainText.EndsWith("☑ milk\n☑ bread"), "checkboxes ticked: " + led.PlainText.Substring(bodyStart));
            Call(form, "ToggleListPrefix", Task);
            Check(led.PlainText.EndsWith("milk\nbread"), "checkboxes removed");
            Call(form, "ToggleListPrefix", Bullet);
            led.Select(led.TextLength, 0);
            Check((bool)Call(form, "ContinueList", led) && led.PlainText.EndsWith("• bread\n• "), "Enter continues a list");
            led.ReplaceSelection("eggs");
            led.Select(bodyStart, led.TextLength - bodyStart);
            Call(form, "IndentLines", led, true);
            Check(led.PlainText.EndsWith("\t• milk\n\t• bread\n\t• eggs"), "indent");
            Call(form, "IndentLines", led, false);
            Check(led.PlainText.EndsWith("• milk\n• bread\n• eggs"), "outdent");

            int milk = led.PlainText.IndexOf("milk");
            led.Select(milk, 4);
            Call(form, "HighlightSelection");
            Check(led.TextHighlights.Count == 1 && led.TextHighlights[0].Start == milk, "highlight added");
            led.Select(bodyStart, 0);
            led.ReplaceSelection("Shopping:\n");
            Pump(100);
            Check(led.TextHighlights.Count == 1 && led.PlainText.Substring(led.TextHighlights[0].Start, 4) == "milk", "highlight moves with the text");
            int breadLine = led.LineFromChar(led.PlainText.IndexOf("bread"));
            led.ToggleLineLabel(breadLine, "AVADOMS");
            Check(led.LabelsOnLine(breadLine).Contains("AVADOMS"), "line label added");
            led.Select(led.LineStart(breadLine), 0);
            led.ReplaceSelection("butter\n");
            Pump(100);
            Check(led.LabelsOnLine(breadLine + 1).Contains("AVADOMS"), "line label stays on its line");
            Call(form, "SaveAll", true, false);
            var checklist = new NoteStore(notes).Load().First(n => n.Title == "Checklist");
            Check(checklist.Highlights.Count == 1 && checklist.LineLabels.Any(l => l.Line == breadLine + 1 && l.Label == "AVADOMS"), "highlights and line labels saved");
            Pump(300);
            Shot(form, "15-toolbar-lists.png");

            // Last edited tabs: Checklist was just edited; go to another tab, then Alt+1 brings it back.
            tabs.SelectedTab = alpha;
            Pump(150);
            var lastEdited = (List<NoteTab>)Call(form, "RecentEdits");
            Check(lastEdited.Count > 0 && lastEdited[0] == list, "last edited tab is number 1: " + string.Join(", ", lastEdited.Select(t => t.Text)));
            Call(form, "GoToRecentEdit", 0);
            Check(tabs.SelectedTab == list, "Alt+1 goes to the last edited tab");
            tabs.SelectedTab = alpha;
            Pump(150);

            // Change log
            string logPath = Path.Combine(notes, ChangeLog.FileName);
            Call(form, "FlushChangeLog", (IEnumerable<NoteTab>)null);
            string log = File.Exists(logPath) ? File.ReadAllText(logPath) : "";
            Check(log.Contains("Checklist") && log.Contains("+ butter"), "change log records the changes");
            string entry = ChangeLog.Entry(new DateTime(2026, 12, 1, 9, 30, 0), "Tab", "a\nb\nc", "a\nB\nc");
            Check(entry != null && entry.Contains("+ B") && entry.Contains("- b"), "change log entry: " + entry);

            // Shrinking tabs
            Call(form, "SetAutoCollapse", true);
            int fullHeight = tabs.GetTabRect(0).Height;
            Call(form, "CollapseTabs", true);
            Pump(300);
            Check(tabs.GetTabRect(0).Height < fullHeight / 2, "tabs shrink to stripes: " + tabs.GetTabRect(0).Height + " (was " + fullHeight + ")");
            Shot(form, "16-tabs-shrunk.png");
            Call(form, "CollapseTabs", false);
            Pump(200);
            Check(tabs.GetTabRect(0).Height == fullHeight, "tabs come back: " + tabs.GetTabRect(0).Height);
            Call(form, "SetAutoCollapse", false);

            // Find in Files: text in the notes folder, then a label
            Call(form, "RunSearch", new SearchRequest { Text = "client", Folder = notes, Subfolders = true, FileTypes = "*.txt" });
            var results = Get<SearchResultsPanel>(form, "_results");
            for (int i = 0; i < 50 && (!results.Visible || results.Hits.Count == 0); i++) Pump(100);
            Check(results.Visible && results.Hits.Count >= 4 && results.Hits.Any(h => h.Title == "Client B.txt"), "Find in Files lists the matches: " + results.Hits.Count);
            Pump(300);
            Shot(form, "17-find-in-files.png");
            Call(form, "RunSearch", new SearchRequest { Text = "AVADOMS", IsLabel = true, Folder = notes, Subfolders = true, FileTypes = "*.txt" });
            for (int i = 0; i < 50 && (results.Hits.Count == 0 || results.Hits[0].LineText == null || results.Hits.All(h => !h.Title.StartsWith("Checklist"))); i++) Pump(100);
            Check(results.Hits.Any(h => h.Title.StartsWith("Checklist") && h.LineText.Contains("bread")), "label search finds labeled lines: " + string.Join(" | ", results.Hits.Select(h => h.Title + ":" + (h.Line + 1))));
            Call(form, "OpenHit", results.Hits.First(h => h.Title.StartsWith("Checklist")));
            Check(tabs.SelectedTab == list, "opening a hit shows its tab");
            results.Visible = false;
            Get<Splitter>(form, "_resultsSplitter").Visible = false;
            tabs.SelectedTab = alpha;
            Pump(200);

            if (Environment.OSVersion.Platform == PlatformID.Win32NT)
            {
                int options = SendMessage(alpha.Editor.Handle, 0x0479, IntPtr.Zero, IntPtr.Zero).ToInt32();   // EM_GETLANGOPTIONS
                Check((options & 0x2) == 0 && (options & 0x80) == 0, "no automatic font switching (pasted text keeps the note's font): 0x" + options.ToString("X"));
                MeasureScrolling(form, notes);
            }

            // 14. One row of tabs instead (View > Tabs in Multiple Rows off).
            Call(form, "SetMultiRow", false);
            tabs.SelectedIndex = 0;
            Pump(500);
            Shot(form, "08-single-row.png");
            Call(form, "SetMultiRow", true);
            Pump(200);
        }

        // ---------------------------------------------------------------- demo data

        private static void CreateDemoNotes(string notes, string elsewhere)
        {
            Directory.CreateDirectory(notes);
            Directory.CreateDirectory(elsewhere);
            void Note(string name, string text) => File.WriteAllText(Path.Combine(notes, name + ".txt"), text.Replace("\n", "\r\n"));

            Note("Project Alpha",
                "9:05 AM 10/8/2026\n" +
                "Standup: API is ready for testing, client demo moved to Friday.\n" +
                "Spec: https://github.com/Nerko69/tabbed-notepad\n" +
                "Design board: https://www.figma.com/file/alpha-dashboard\n\n" +
                "2:30 PM 10/8/2026\n" +
                "Call with the client about the login page. They want a \"remember me\" option.\n" +
                "TODO: update notes for the Friday demo\n");
            Note("Domains",
                "-----------------2026-10-07\n" +
                "Names for the new shop\n" +
                "coolshop.com AVADOMS\n" +
                "bestshop.net taken\n" +
                "coolshop.io AVADOMS https://www.namecheap.com/domains/\n" +
                "-----------------2026-10-08\n" +
                "coolshop.com REGISTERED at https://www.namecheap.com\n" +
                "shopcool.net AVADOMS - ask the client\n");
            Note("Client B",
                "Client B - support contract\n" +
                "Portal: https://portal.example.com/client-b\n" +
                "- send invoice for September\n- review client feedback notes\n");
            Note("Website", "Homepage redesign\n- new hero image\n- client logos section\n");
            Note("Marketing", "Newsletter ideas\n- product update\n- meeting notes summary\n");
            Note("Invoices", "September: sent\nOctober: draft\n");
            Note("Ideas", "App ideas\n- tabbed notes for every project\n");
            Note("Travel", "Flights: https://www.example.com/booking/123\nHotel: 3 nights\n");
            Note("Recipes", "Pancakes\n2 eggs, 200 g flour, 300 ml milk\n");
            Note("Reading list", "Books and articles to read\n");
            Note("Meeting notes", "Weekly sync notes\n- client update\n");
            Note("Budget 2026", "Q1: planning\nQ2: hiring\n");
            Note("Hiring", "Interview notes\n- front-end developer\n");
            Note("Taxes", "Documents to collect\n");
            Note("Home", "Fix the kitchen tap\n");

            var colors = new[] { "#A5D8FF", "#FFF09E", "#FFC9C9", "#B2F2BB", "#FFD8A8", "#D0BFFF", "#FFF09E", "#96F2D7", "#FCC2D7", "#BAC8FF", "#D8F5A2", "#99E9F2", "#DEE2E6", "#FFD8A8", "#B2F2BB" };
            var names = new[] { "Project Alpha", "Domains", "Client B", "Website", "Marketing", "Invoices", "Ideas", "Travel", "Recipes", "Reading list", "Meeting notes", "Budget 2026", "Hiring", "Taxes", "Home" };
            var ini = new List<string> { "[settings]", "window=20,20,1000,640,0", "labels=AVADOMS:#B2F2BB;REGISTERED:#FFC9C9", "[tabs]" };
            ini.AddRange(names.Select(n => n + "=" + n));
            ini.Add("[colors]");
            ini.AddRange(names.Select((n, i) => n + "=" + colors[i]));
            ini.Add("[categories]");
            ini.Add("Project Alpha=CC247");
            ini.Add("Client B=CC247");
            ini.Add("Domains=WP Plugin");
            ini.Add("Website=WP Plugin");
            ini.Add("Hiring=OrgSys");
            ini.Add("[bookmarks]");
            ini.Add("Domains=3,7");
            File.WriteAllLines(Path.Combine(notes, "tabs.ini"), ini);

            File.WriteAllText(Path.Combine(elsewhere, "Shopping list.txt"), "Shopping list\r\nmilk\r\nbread\r\n");
        }

        // ---------------------------------------------------------------- helpers

        private static bool IsMono => Type.GetType("Mono.Runtime") != null;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what);
            if (!ok) _failures++;
        }

        private static void Fail(string what)
        {
            Console.WriteLine("FAIL  " + what);
            _failures++;
        }

        private static void Pump(int milliseconds)
        {
            var end = DateTime.UtcNow.AddMilliseconds(milliseconds);
            while (DateTime.UtcNow < end)
            {
                Application.DoEvents();
                Thread.Sleep(15);
            }
        }

        /// <summary>Times scrolling through a long note (for the build log; not a pass/fail check).</summary>
        private static void MeasureScrolling(MainForm form, string notes)
        {
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < 4000; i++)
                text.Append("Line ").Append(i).Append(": AVADOMS notes about https://example.com/page").Append(i).Append(" and the client call\n");
            var tab = (NoteTab)Call(form, "CreateTab", "Long note", null);
            tab.Editor.Text = text.ToString();
            tab.Editor.SetLineLabels(new[] { (10, "AVADOMS"), (20, "REGISTERED") });
            Pump(500);
            double ours = TimeScroll(tab.Editor, () => tab.Editor.ScrollY, y => tab.Editor.ScrollY = y, tab);

            // The quick positions must match where the control really draws the letters.
            var ed = tab.Editor;
            int firstShown = ed.GetCharIndexFromPosition(new Point(5, 5));
            int worst = 0;
            foreach (int offset in new[] { 0, 7, 33, 120, 400, 800 })
            {
                int index = Math.Min(ed.TextLength - 1, firstShown + offset);
                Point quick = ed.PositionOf(index), real = ed.GetPositionFromCharIndex(index);
                worst = Math.Max(worst, Math.Max(Math.Abs(quick.X - real.X), Math.Abs(quick.Y - real.Y)));
            }
            Check(worst <= 2, "quick character positions match the real ones (off by at most " + worst + " px)");
            Call(form, "SetSpellCheck", false);
            Pump(300);
            double noSpell = TimeScroll(tab.Editor, () => tab.Editor.ScrollY, y => tab.Editor.ScrollY = y, tab);
            Call(form, "SetSpellCheck", true);
            Console.WriteLine("PERF  without spell check: " + noSpell.ToString("F1") + " ms per step");
            tab.Editor.DetectUrls = false;
            Pump(300);
            double noUrls = TimeScroll(tab.Editor, () => tab.Editor.ScrollY, y => tab.Editor.ScrollY = y, tab);
            tab.Editor.DetectUrls = true;
            Console.WriteLine("PERF  without link detection: " + noUrls.ToString("F1") + " ms per step");

            // A bare NoteEditor (no line numbers or marks around it), and a bare rich edit 5.0 box.
            var bareForm = new Form { Size = form.Size, StartPosition = FormStartPosition.Manual, Location = form.Location };
            var bare = new NoteEditor { Dock = DockStyle.Fill, Font = tab.Editor.Font, Text = text.ToString() };
            bareForm.Controls.Add(bare);
            bareForm.Show(form);
            Pump(500);
            double bareTime = TimeScroll(bare, () => bare.ScrollY, y => bare.ScrollY = y, bare);
            bareForm.Close();
            Console.WriteLine("PERF  bare NoteEditor: " + bareTime.ToString("F1") + " ms per step");
            var savedLabels = NoteLabels.Items.ToList();
            NoteLabels.Set(new NoteLabel[0]);
            bareForm = new Form { Size = form.Size, StartPosition = FormStartPosition.Manual, Location = form.Location };
            bare = new NoteEditor { Dock = DockStyle.Fill, Font = tab.Editor.Font, Text = text.ToString() };
            bareForm.Controls.Add(bare);
            bareForm.Show(form);
            Pump(500);
            double noMarks = TimeScroll(bare, () => bare.ScrollY, y => bare.ScrollY = y, bare);
            bareForm.Close();
            NoteLabels.Set(savedLabels);
            Console.WriteLine("PERF  bare NoteEditor, no labels to draw: " + noMarks.ToString("F1") + " ms per step");
            // How long the rich edit calls used for drawing take, deep in the note.
            bare = tab.Editor;
            bare.ScrollY = 60000;
            Pump(200);
            int deep = bare.GetCharIndexFromPosition(new Point(5, 5));
            double Time(Action action) { var w = System.Diagnostics.Stopwatch.StartNew(); for (int i = 0; i < 50; i++) action(); return w.Elapsed.TotalMilliseconds / 50; }
            Console.WriteLine("PERF  calls at char " + deep + ": GetPositionFromCharIndex " + Time(() => bare.GetPositionFromCharIndex(deep + 7)).ToString("F2") +
                " ms, GetCharIndexFromPosition " + Time(() => bare.GetCharIndexFromPosition(new Point(50, 50))).ToString("F2") +
                " ms, GetFirstCharIndexFromLine " + Time(() => bare.GetFirstCharIndexFromLine(bare.GetLineFromCharIndex(deep) + 3)).ToString("F2") +
                " ms, GetLineFromCharIndex " + Time(() => bare.GetLineFromCharIndex(deep + 100)).ToString("F2") +
                " ms, LabelSpans " + Time(() => { var x = bare.LabelSpans.Count; }).ToString("F2") +
                " ms, TextLength " + Time(() => { var x = bare.TextLength; }).ToString("F2") + " ms");
            var re50Form = new Form { Size = form.Size, StartPosition = FormStartPosition.Manual, Location = form.Location };
            var re50 = new RichEdit50Box { Dock = DockStyle.Fill, Font = tab.Editor.Font, Text = text.ToString(), ScrollBars = RichTextBoxScrollBars.Vertical };
            re50Form.Controls.Add(re50);
            re50Form.Show(form);
            Pump(500);
            double re50Time = TimeScroll(re50, () => GetScrollY(re50), y => SetScrollY(re50, y), re50);
            re50Form.Close();
            Console.WriteLine("PERF  plain rich edit 5.0 (msftedit) box: " + re50Time.ToString("F1") + " ms per step");

            var plainForm = new Form { Size = form.Size, StartPosition = FormStartPosition.Manual, Location = form.Location };
            var plain = new RichTextBox { Dock = DockStyle.Fill, Font = tab.Editor.Font, Text = text.ToString(), ScrollBars = RichTextBoxScrollBars.Vertical };
            plainForm.Controls.Add(plain);
            plainForm.Show(form);
            Pump(500);
            double baseline = TimeScroll(plain, () => GetScrollY(plain), y => SetScrollY(plain, y), plain);
            plainForm.Close();
            Console.WriteLine("PERF  scrolling a 4000-line note: " + ours.ToString("F1") + " ms per step in Tabbed Notepad, " + baseline.ToString("F1") + " ms in a plain RichTextBox");
            Check(ours < Math.Max(25, baseline * 4), "scrolling is not much slower than a plain text box (" + ours.ToString("F1") + " vs " + baseline.ToString("F1") + " ms)");
            Call(form, "ShowTab", form.GetType().GetField("_allTabs", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(form) is List<NoteTab> all ? all[0] : tab);
        }

        private sealed class RichEdit50Box : RichTextBox
        {
            [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
            private static extern IntPtr LoadLibrary(string name);

            protected override CreateParams CreateParams
            {
                get
                {
                    var cp = base.CreateParams;
                    if (LoadLibrary("msftedit.dll") != IntPtr.Zero) cp.ClassName = "RICHEDIT50W";
                    return cp;
                }
            }
        }

        private static double TimeScroll(Control box, Func<int> get, Action<int> set, Control repaint)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            int steps = 15;
            for (int i = 0; i < steps; i++)
            {
                set(get() + 45);
                repaint.Update();
                box.FindForm()?.Update();
            }
            watch.Stop();
            return watch.Elapsed.TotalMilliseconds / steps;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct POINT { public int X, Y; }

        [DllImport("user32.dll", EntryPoint = "SendMessage")]
        private static extern IntPtr SendMessagePoint(IntPtr hWnd, int msg, IntPtr wParam, ref POINT lParam);

        private static int GetScrollY(Control box) { var p = new POINT(); SendMessagePoint(box.Handle, 0x04DD, IntPtr.Zero, ref p); return p.Y; }
        private static void SetScrollY(Control box, int y) { var p = new POINT { Y = y }; SendMessagePoint(box.Handle, 0x04DE, IntPtr.Zero, ref p); }

        private static void CheckButtonsFit(Control dialog, string name)
        {
            var buttons = new List<Button>();
            void Walk(Control c) { foreach (Control child in c.Controls) { if (child is Button b) buttons.Add(b); Walk(child); } }
            Walk(dialog);
            var small = buttons.Where(b => b.Height < TextRenderer.MeasureText(b.Text, b.Font).Height + 6).Select(b => b.Text + " " + b.Height).ToList();
            Check(buttons.Count > 0 && small.Count == 0, name + " buttons tall enough for their text" + (small.Count > 0 ? ": " + string.Join(", ", small) : ""));
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        /// <summary>Drags across text with (simulated) mouse messages: the selection must start and end exactly at the letters the mouse was on.</summary>
        private static void CheckMouseSelection(NoteEditor editor)
        {
            const int WM_MOUSEMOVE = 0x0200, WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202, MK_LBUTTON = 1;
            editor.Focus();
            editor.Select(0, 0);
            editor.ScrollToCaret();
            Pump(200);
            string text = editor.PlainText;
            int from = text.IndexOf("ready") + 2;   // inside a word
            int to = text.IndexOf("testing") + 3;   // inside another word
            IntPtr At(int index)
            {
                Point p = editor.GetPositionFromCharIndex(index);
                p.Offset(1, editor.LineHeight / 2);   // just right of the gap before the letter
                return (IntPtr)((p.Y << 16) | (p.X & 0xFFFF));
            }
            SendMessage(editor.Handle, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, At(from));
            SendMessage(editor.Handle, WM_MOUSEMOVE, (IntPtr)MK_LBUTTON, At(to));
            SendMessage(editor.Handle, WM_LBUTTONUP, IntPtr.Zero, At(to));
            Pump(100);
            Check(editor.SelectionStart == from && editor.SelectionLength == to - from,
                "mouse selection follows the mouse letter by letter: \"" + editor.SelectedText + "\"");
            // Shift+click extends it to another letter in the middle of a word.
            int further = text.IndexOf("client") + 4;
            const int MK_SHIFT = 4;
            SendMessage(editor.Handle, WM_LBUTTONDOWN, (IntPtr)(MK_LBUTTON | MK_SHIFT), At(further));
            SendMessage(editor.Handle, WM_LBUTTONUP, (IntPtr)MK_SHIFT, At(further));
            Pump(100);
            Check(editor.SelectionStart == from && editor.SelectionLength == further - from,
                "Shift+click extends the selection to the exact letter: \"" + editor.SelectedText + "\"");
            editor.Select(0, 0);
        }

        private static T Get<T>(object target, string field) =>
            (T)target.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(target);

        private static object Call(object target, string method, params object[] args)
        {
            var m = target.GetType().GetMethods(BindingFlags.NonPublic | BindingFlags.Instance)
                .First(x => x.Name == method && x.GetParameters().Length == args.Length);
            object result = m.Invoke(target, args);
            Pump(150);
            return result;
        }

        private static IEnumerable<Control> AllControls(Control parent)
        {
            foreach (Control c in parent.Controls)
            {
                yield return c;
                foreach (var child in AllControls(c)) yield return child;
            }
        }

        private static void ClickButton(Control parent, string text) =>
            AllControls(parent).OfType<Button>().First(b => b.Text == text).PerformClick();

        private static void Shot(Form form, string name) => ShotUnion(name, form.Bounds);

        private static void ShotUnion(string name, params Rectangle[] areas)
        {
            Pump(200);
            Rectangle r = areas.Aggregate(Rectangle.Union);
            r = VisibleFrame(r);
            r.Intersect(SystemInformation.VirtualScreen);
            using (var bmp = new Bitmap(r.Width, r.Height))
            {
                using (var g = Graphics.FromImage(bmp))
                    g.CopyFromScreen(r.Location, Point.Empty, r.Size);
                bmp.Save(Path.Combine(_outDir, name), ImageFormat.Png);
            }
            Console.WriteLine("Saved " + name);
        }

        // Windows 10/11 windows have invisible resize borders (about 7 px) that would show the desktop.
        private static Rectangle VisibleFrame(Rectangle r)
        {
            int border = SystemInformation.FrameBorderSize.Width + SystemInformation.BorderSize.Width;
            return Environment.OSVersion.Version.Major >= 6
                ? new Rectangle(r.X + border, r.Y, r.Width - 2 * border, r.Height - border)
                : r;
        }
    }
}
