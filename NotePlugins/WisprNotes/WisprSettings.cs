// WisprNotes: its settings, programproperty rows of its program link.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using NotePlugins;

namespace WisprNotes
{
    /// <summary>WisprNotes' settings: programproperty rows (ClinicNum 0) of its program link, edited in Setup > Program Links.</summary>
    internal sealed class WisprSettings
    {
        public const string DescDefaultCommlogType = "Default commlog type";
        public const string DescExpandQuickPaste = "Expand Quick Paste by default";

        /// <summary>The rows WisprNotes adds to its program link when they are missing, with their defaults.</summary>
        public static IReadOnlyList<PropertyDefault> Defaults { get; } = new[]
        {
            new PropertyDefault(DescDefaultCommlogType, ""),
            new PropertyDefault(DescExpandQuickPaste, "1"),
        };

        /// <summary>The commlog type selected when the window opens, by its name in Definitions, Commlog Types. Blank or unknown: Misc.</summary>
        public string DefaultCommlogType { get; private set; } = "";

        /// <summary>Whether "Expand ?abbreviations (Quick Paste)" starts checked.</summary>
        public bool ExpandQuickPasteByDefault { get; private set; } = true;

        public NoteFormOptions ToNoteFormOptions() => new NoteFormOptions
        {
            DefaultCommlogType = DefaultCommlogType,
            ExpandQuickPaste = ExpandQuickPasteByDefault,
        };

        public static WisprSettings FromValues(IReadOnlyDictionary<string, string> values) => new WisprSettings
        {
            DefaultCommlogType = PluginProgram.GetText(values, DescDefaultCommlogType, "").Trim(),
            ExpandQuickPasteByDefault = PluginProgram.GetBool(values, DescExpandQuickPaste, true),
        };

        /// <summary>The settings of the program link (from the cache), or the defaults when the plug-in has no program link.</summary>
        public static WisprSettings Load()
        {
            OpenPmsDentalBusiness.Program? program = PluginProgram.Find(PluginInfo.Name + ".dll");
            return program == null ? new WisprSettings() : FromValues(PluginProgram.ReadValues(program.ProgramNum));
        }
    }
}
