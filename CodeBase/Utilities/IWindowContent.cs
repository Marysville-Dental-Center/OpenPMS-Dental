// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): what a window without its answer disables.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable

namespace CodeBase {
	///<summary>A window that knows what in it is its content, beside its title bar (OpeningWindow in WpfControlsOD). It stands here because every program and test that uses a window of the program refers to CodeBase.</summary>
	public interface IWindowContent {
		///<summary>Nothing in it takes the mouse or the keyboard any more. The title bar with the X still does.</summary>
		void DisableContent();
	}
}
