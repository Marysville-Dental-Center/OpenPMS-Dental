// Whether a person changed a field of a window and the change is not saved, for the question that a patient change asks (docs/specs/fb2d-windows-beside-the-program.md,
// rule 5). UnsavedEditWatch counts every change of a box and every button; Edit Claim fills, calculates and corrects its boxes itself and saves with most of its
// buttons, so that it would ask where nobody typed. Here only what a person did in a field counts, and only while the field differs from what was filled or saved last.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

namespace OpenPmsDental {
	///<summary>Attach once the window is filled. After it filled or saved itself: MarkUnchanged.</summary>
	public sealed class TypedEditWatch {
		private readonly Dictionary<Control,Func<object?>> _dictFuncValues=new Dictionary<Control,Func<object?>>();
		private readonly Dictionary<Control,object?> _dictValuesStored=new Dictionary<Control,object?>();
		private readonly HashSet<Control> _hashSetTouched=new HashSet<Control>();
		private bool _isMarked;

		public bool IsChanged => _isMarked || _hashSetTouched.Any(x => !Equals(_dictFuncValues[x](),_dictValuesStored[x]));

		public static TypedEditWatch Attach(Control root) {
			TypedEditWatch typedEditWatch=new TypedEditWatch();
			typedEditWatch.AttachTree(root);
			typedEditWatch.MarkUnchanged();
			return typedEditWatch;
		}

		///<summary>For what a person chose in a window of its own, or with a button.</summary>
		public void MarkChanged() {
			_isMarked=true;
		}

		///<summary>What the fields show now is what is stored.</summary>
		public void MarkUnchanged() {
			_isMarked=false;
			_hashSetTouched.Clear();
			foreach(KeyValuePair<Control,Func<object?>> pair in _dictFuncValues) {
				_dictValuesStored[pair.Key]=pair.Value();
			}
		}

		private void AttachTree(Control control) {
			foreach(Control controlChild in control.Controls) {
				if(!AttachOne(controlChild)) {
					AttachTree(controlChild);
				}
			}
		}

		///<summary>True for a field. Lists and grids are none: a choice there is no edit, and their windows save by themselves.</summary>
		private bool AttachOne(Control control) {
			void Touch() => _hashSetTouched.Add(control);
			switch(control) {
				case TextBoxBase textBoxBase:
					_dictFuncValues[control]=() => textBoxBase.Text;
					textBoxBase.TextChanged+=(sender,e) => {
						if(!textBoxBase.ReadOnly && (textBoxBase.Focused || textBoxBase is ODtextBox)) {//a note also gets text from Auto Note and the like, whose window has the focus
							Touch();
						}
					};
					return true;
				case UI.CheckBox checkBoxOD:
					_dictFuncValues[control]=() => checkBoxOD.CheckState;
					checkBoxOD.Click+=(sender,e) => Touch();//only a person's
					return true;
				case System.Windows.Forms.CheckBox checkBox:
					_dictFuncValues[control]=() => checkBox.CheckState;
					checkBox.CheckStateChanged+=(sender,e) => TouchIfFocused(control);
					return true;
				case RadioButton radioButton:
					_dictFuncValues[control]=() => radioButton.Checked;
					radioButton.CheckedChanged+=(sender,e) => TouchIfFocused(control);
					return true;
				case UI.ComboBoxClinicPicker comboBoxClinicPicker:
					_dictFuncValues[control]=() => comboBoxClinicPicker.ClinicNumSelected;
					comboBoxClinicPicker.SelectionChangeCommitted+=(sender,e) => Touch();
					return true;
				case UI.ComboBox comboBoxOD:
					_dictFuncValues[control]=() => comboBoxOD.SelectedIndex;
					comboBoxOD.SelectionChangeCommitted+=(sender,e) => Touch();
					return true;
			}
			return false;
		}

		private void TouchIfFocused(Control control) {
			if(control.Focused) {
				_hashSetTouched.Add(control);
			}
		}
	}
}
