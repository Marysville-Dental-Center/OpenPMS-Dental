// WisprNotes: the names the shared note code shows and logs under.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
namespace NotePlugins
{
    /// <summary>The names the shared note code (NotePlugins\Shared) shows and logs under, for this plug-in.</summary>
    internal static class PluginInfo
    {
        public const string Name = "WisprNotes";
        public const string WindowTitle = "Dictate note";
        public const string NoteKind = "dictated note";
        public const string Hint = "Click in the box, hold your Wispr Flow hotkey and speak. You can edit before saving. "
            + "Say \"Subjective: ... Objective: ... Assessment: ... Plan: ...\" and press Format as SOAP to add sections. "
            + "Wispr Flow is your own dictation app; it processes audio with its own service.";
    }
}
