// WaveNotes: the names the shared note code shows and logs under.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
namespace NotePlugins
{
    /// <summary>The names the shared note code (NotePlugins\Shared) shows and logs under, for this plug-in.</summary>
    internal static class PluginInfo
    {
        public const string Name = "WaveNotes";
        public const string WindowTitle = "Record visit";
        public const string NoteKind = "note drafted by Wave from a recorded visit";
        public const string Hint = "Press Record visit (or Use audio file...), then Stop and write note. Wave writes a SOAP draft into the box. "
            + "Check and edit every line, then save. Nothing is saved by itself; the note is saved unsigned.";
    }
}
