using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace TabbedNotepad
{
    /// <summary>
    /// "!Change log.txt" in the notes folder: what was added and removed in every tab, and when,
    /// so you can find something again after losing track among many tabs. The "!" keeps it at the
    /// top of the folder's file list.
    /// </summary>
    internal static class ChangeLog
    {
        public const string FileName = "!Change log.txt";
        private const int MaxLinesPerSide = 25;
        private const int MaxLineLength = 300;

        public static string PathIn(string folder) => Path.Combine(folder, FileName);

        /// <summary>Creates the log in a notes folder if it isn't there yet.</summary>
        public static void Ensure(string folder)
        {
            string path = PathIn(folder);
            if (File.Exists(path)) return;
            Directory.CreateDirectory(folder);
            File.WriteAllText(path,
                "Tabbed Notepad change log" + Environment.NewLine +
                "Every change to the notes in this folder: date and time, the tab, then lines added (+) and removed (-)." + Environment.NewLine +
                "Search it (Ctrl+Shift+G, Find in Files) to find something you wrote somewhere." + Environment.NewLine + Environment.NewLine,
                new UTF8Encoding(true));
        }

        /// <summary>The log entry for one tab's changes, or null if nothing changed.</summary>
        public static string Entry(DateTime when, string title, string before, string after)
        {
            if (before == after) return null;
            var oldLines = Lines(before);
            var newLines = Lines(after);
            int prefix = 0;
            while (prefix < oldLines.Length && prefix < newLines.Length && oldLines[prefix] == newLines[prefix]) prefix++;
            int suffix = 0;
            while (suffix < oldLines.Length - prefix && suffix < newLines.Length - prefix &&
                   oldLines[oldLines.Length - 1 - suffix] == newLines[newLines.Length - 1 - suffix]) suffix++;
            var removed = oldLines.Skip(prefix).Take(oldLines.Length - prefix - suffix).ToList();
            var added = newLines.Skip(prefix).Take(newLines.Length - prefix - suffix).ToList();
            // Lines that only moved within the changed block are not news.
            var removedOnly = removed.Where(l => !added.Contains(l)).ToList();
            var addedOnly = added.Where(l => !removed.Contains(l)).ToList();
            if (removedOnly.Count == 0 && addedOnly.Count == 0) return null;

            var sb = new StringBuilder();
            sb.Append(when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append("  ").Append(title)
              .Append("  (line ").Append(prefix + 1).AppendLine(")");
            Side(sb, "+ ", addedOnly);
            Side(sb, "- ", removedOnly);
            return sb.ToString();
        }

        private static void Side(StringBuilder sb, string mark, List<string> lines)
        {
            foreach (string line in lines.Where(l => l.Trim().Length > 0).Take(MaxLinesPerSide))
                sb.Append("    ").Append(mark).AppendLine(line.Length > MaxLineLength ? line.Substring(0, MaxLineLength) + "…" : line);
            int more = lines.Count(l => l.Trim().Length > 0) - MaxLinesPerSide;
            if (more > 0) sb.Append("    ").Append(mark).Append("… and ").Append(more).AppendLine(" more lines");
        }

        private static string[] Lines(string text) => (text ?? "").Replace("\r\n", "\n").Split('\n');

        public static void Append(string folder, string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            Ensure(folder);
            File.AppendAllText(PathIn(folder), text, new UTF8Encoding(false));
        }
    }
}
