// FB-2d-2 (docs/specs/fb2d-windows-beside-the-program.md, section 7): whether a large window has edits not yet saved, for the question a patient
// change asks. Insurance Plan and Edit Patient hold dozens of fields and edit lists in memory through other windows, so instead of comparing every
// field, the watch notes the user's first edit after the window loaded: typing in a text box, a check box or option, a choice in a list, or a
// button or grid that opens another window (which may change what the window will save). Erring to "changed" only asks a question that was not
// needed; it never closes a window with edits.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>Notes the first edit in a window after Attach. Attach at the end of the window's Load, so the values Load fills are not edits.</summary>
	public sealed class UnsavedEditWatch {
		///<summary>True once the user edited a field or used a button or grid that may change what the window saves.</summary>
		public bool IsChanged { get; private set; }

		///<summary>Watches every input control under root. arrayNamesIgnored: buttons that change nothing (Save, Cancel and the like).</summary>
		public static UnsavedEditWatch Attach(Control root,params string[] arrayNamesIgnored) {
			UnsavedEditWatch unsavedEditWatch=new UnsavedEditWatch();
			unsavedEditWatch.AttachTree(root,arrayNamesIgnored);
			return unsavedEditWatch;
		}

		///<summary>For a window that knows of an edit the watch cannot see.</summary>
		public void MarkChanged() {
			IsChanged=true;
		}

		///<summary>For a window that filled itself again: nothing of it was the user's.</summary>
		public void MarkUnchanged() {
			IsChanged=false;
		}

		private void AttachTree(Control control,string[] arrayNamesIgnored) {
			foreach(Control controlChild in control.Controls) {
				AttachOne(controlChild,arrayNamesIgnored);
				AttachTree(controlChild,arrayNamesIgnored);
			}
		}

		private void AttachOne(Control control,string[] arrayNamesIgnored) {
			EventHandler eventHandler=(sender,e) => IsChanged=true;
			switch(control) {
				case TextBoxBase textBoxBase:
					textBoxBase.TextChanged+=eventHandler;
					break;
				case System.Windows.Forms.CheckBox checkBox:
					checkBox.CheckedChanged+=eventHandler;
					break;
				case RadioButton radioButton:
					radioButton.CheckedChanged+=eventHandler;
					break;
				case UI.CheckBox checkBoxOD:
					checkBoxOD.CheckedChanged+=eventHandler;
					break;
				case UI.ComboBox comboBoxOD:
					comboBoxOD.SelectionChangeCommitted+=eventHandler;
					break;
				case UI.ListBox listBoxOD:
					listBoxOD.SelectionChangeCommitted+=eventHandler;
					break;
				case System.Windows.Forms.ComboBox comboBox:
					comboBox.SelectionChangeCommitted+=eventHandler;
					break;
				case DateTimePicker dateTimePicker:
					dateTimePicker.ValueChanged+=eventHandler;
					break;
				case UI.GridOD gridOD:
					gridOD.CellDoubleClick+=(sender,e) => IsChanged=true;
					break;
				case UI.Button buttonOD when !arrayNamesIgnored.Contains(control.Name):
					buttonOD.Click+=eventHandler;
					break;
				case System.Windows.Forms.Button button when !arrayNamesIgnored.Contains(control.Name):
					button.Click+=eventHandler;
					break;
			}
		}
	}
}
