// READS-SETUP (docs/port-notes/READS-SETUP.md, "Values that the lists come without"): a box of a setup window whose stored value the OpenPMS API doesn't tell this computer: a password, a key.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>The box is empty then and says that the value is not shown. Blank keeps what is stored; the Delete key in the empty box takes it away when the window is saved. With the value told, as from the
	///database, an ordinary box.</summary>
	public sealed class NotShownBox {
		private readonly TextBox _textBox;
		private readonly ToolTip _toolTip=new ToolTip();

		///<summary>The value was not told to this computer.</summary>
		public bool IsNotShown { get; private set; }
		///<summary>Somebody said that what is stored goes.</summary>
		public bool IsCleared { get; private set; }

		public NotShownBox(TextBox textBox) {
			_textBox=textBox;
			textBox.Disposed+=(sender,e) => _toolTip.Dispose();
			textBox.KeyDown+=(sender,e) => {
				if(!_textBox.ReadOnly && _textBox.Text=="" && (e.KeyCode==Keys.Delete || e.KeyCode==Keys.Back)) {
					Clear();
				}
			};
		}

		///<summary>value: null when it is not told.</summary>
		public void Fill(string? value) {
			IsNotShown=value==null;
			IsCleared=false;
			_textBox.Text=value??"";
			ShowState();
		}

		///<summary>For a Clear button, too.</summary>
		public void Clear() {
			_textBox.Text="";
			IsCleared=IsNotShown;
			ShowState();
		}

		///<summary>Nothing was entered, so what is stored stays.</summary>
		public bool IsKept => IsNotShown && !IsCleared && _textBox.Text=="";

		///<summary>There is a value: one that is typed, or the stored one that stays. For a window that asks whether everything is filled in.</summary>
		public bool IsEntered => IsKept || !string.IsNullOrWhiteSpace(_textBox.Text);

		///<summary>What is stored goes with the save.</summary>
		public bool IsTakenAway => IsNotShown && IsCleared && _textBox.Text=="";

		private void ShowState() {
			_textBox.PlaceholderText=!IsNotShown ? "" : IsCleared ? Lans.g("NotShownBox","(cleared)") : Lans.g("NotShownBox","(not shown)");
			_toolTip.SetToolTip(_textBox,!IsNotShown ? "" : _textBox.ReadOnly ? Lans.g("NotShownBox","What is stored is not shown.")
				: Lans.g("NotShownBox","What is stored is not shown. Blank keeps it; the Delete key in the empty box takes it away when you save."));
		}
	}
}
