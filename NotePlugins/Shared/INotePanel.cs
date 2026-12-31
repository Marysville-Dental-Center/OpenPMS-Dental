// Note plug-ins: a panel a plug-in adds above the note window's text box.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Windows.Forms;

namespace NotePlugins
{
    /// <summary>A panel a plug-in adds above NoteForm's text box, which fills the text box with a draft (WaveNotes' visit recording).</summary>
    internal interface INotePanel
    {
        /// <summary>The panel's control, docked at the top of the window.</summary>
        Control Control { get; }

        /// <summary>True while the panel is working (recording, sending); NoteForm disables Save meanwhile.</summary>
        bool IsBusy { get; }

        /// <summary>True when closing now would lose work the panel holds (a recording not yet turned into a draft).</summary>
        bool HasUnsavedWork { get; }

        /// <summary>The question NoteForm asks before closing while IsBusy or HasUnsavedWork.</summary>
        string DiscardQuestion { get; }

        /// <summary>Raised with a draft to add to the text box.</summary>
        event Action<string> NoteReady;

        /// <summary>Raised when IsBusy changes.</summary>
        event Action BusyChanged;

        /// <summary>Called once the window is shown (WaveNotes offers an unfinished recording here).</summary>
        void OnShown();

        /// <summary>Called when the user closes the window without a note: drop what the panel holds.</summary>
        void Discard();
    }
}
