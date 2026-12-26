// Note plug-ins: Quick Paste expansion, SOAP formatting and line endings of note text; the plug-in's error log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness;

namespace NotePlugins
{
    /// <summary>Local-only text helpers. Nothing here sends text anywhere.</summary>
    internal static class DictationText
    {
        /// <summary>Expands "?abbr" quick paste abbreviations for the given note type using the program's
        /// own QuickPasteNotes.Substitute (the same notes ODtextBox expands while typing).</summary>
        public static string ExpandQuickPaste(string text, EnumQuickPasteType type)
        {
            return QuickPasteNotes.Substitute(text, type);
        }

        private static readonly Regex SoapCue = new Regex(
            @"(?im)(?:^|(?<=[.!?]\s+))(subjective|objective|assessment|plan)\s*[:,.\-]\s*",
            RegexOptions.Compiled);

        /// <summary>
        /// Splits dictation into SOAP sections when the speaker says the section names at the start of a
        /// sentence, e.g. "Subjective: pain on 14. Objective: ... Assessment: ... Plan: ...".
        /// Returns the input unchanged when no cue is found.
        /// </summary>
        public static string FormatSoap(string text, out bool changed)
        {
            changed = false;
            MatchCollection matches = SoapCue.Matches(text);
            if (matches.Count == 0)
            {
                return text;
            }
            StringBuilder sb = new StringBuilder();
            string preamble = text.Substring(0, matches[0].Index).Trim();
            if (preamble.Length > 0)
            {
                sb.Append(preamble).Append("\r\n");
            }
            for (int i = 0; i < matches.Count; i++)
            {
                int start = matches[i].Index + matches[i].Length;
                int end = i + 1 < matches.Count ? matches[i + 1].Index : text.Length;
                string heading = matches[i].Groups[1].Value;
                heading = char.ToUpperInvariant(heading[0]) + heading.Substring(1).ToLowerInvariant();
                sb.Append(heading).Append(": ").Append(text.Substring(start, end - start).Trim()).Append("\r\n");
            }
            changed = true;
            return sb.ToString().TrimEnd();
        }

        /// <summary>Normalizes line endings to CRLF, the form the program's notes use.</summary>
        public static string Normalize(string text)
        {
            return Regex.Replace(text ?? "", @"\r\n|\r|\n", "\r\n").Trim();
        }
    }

    /// <summary>The plug-in's error log under %LOCALAPPDATA%\[plug-in name]. Logs exceptions only, never note text.</summary>
    internal static class ErrorLog
    {
        private static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), PluginInfo.Name);

        public static string PathForDisplay => Path.Combine(Dir, "errors.log");

        public static void Write(Exception e)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(PathForDisplay, DateTime.Now.ToString("s") + " " + e + Environment.NewLine + Environment.NewLine);
            }
            catch
            {
                // Logging must never throw back into the program.
            }
        }
    }
}
