// READS-SETUP (docs/port-notes/READS-SETUP.md): a box of Edit Clearinghouse whose value the OpenPMS API can keep to itself, saying only that there is one: the box is empty then, and says so.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class FormClearinghouseEdit {
		private readonly ToolTip _toolTipNotTold=new ToolTip();

		private void MakeNotToldBoxes() {
			Disposed+=(sender,e) => _toolTipNotTold.Dispose();
			_boxISA02=new NotToldBox(textISA02,_toolTipNotTold);
			_boxISA04=new NotToldBox(textISA04,_toolTipNotTold);
			_boxLocationID=new NotToldBox(textLocationID,_toolTipNotTold);
		}

		///<summary>With every value told, as from the database, an ordinary box.</summary>
		private sealed class NotToldBox {
			private readonly TextBox _textBox;
			private readonly ToolTip _toolTip;
			///<summary>Something is stored in this very row, and was not told.</summary>
			private bool _isStored;
			private bool _isOfPractice;
			private bool _isCleared;

			public NotToldBox(TextBox textBox,ToolTip toolTip) {
				_textBox=textBox;
				_toolTip=toolTip;
				textBox.KeyDown+=(sender,e) => {
					if(_isStored && !_textBox.ReadOnly && _textBox.Text=="" && (e.KeyCode==Keys.Delete || e.KeyCode==Keys.Back)) {
						IsCleared=true;
					}
				};
			}

			///<summary>What is stored goes when the window is saved.</summary>
			public bool IsCleared {
				get { return _isCleared; }
				set {
					_isCleared=value;
					ShowState();
				}
			}

			///<summary>value: what holds, a clinic's or else the practice's. rowOld, rowShown: the row's own, as it is stored and as it was entered so far; null without a row. practice: the practice's, for a
			///clinic.</summary>
			public void Fill(string? value,string? rowOld,string? rowShown,string? practice=null) {
				_textBox.Text=ClearinghouseCalls.GetPasswordShown(value);
				_isStored=rowOld==ClearinghouseCalls.PasswordNotTold;
				_isOfPractice=practice==ClearinghouseCalls.PasswordNotTold && string.IsNullOrEmpty(rowShown);
				IsCleared=_isStored && rowShown=="";
			}

			public string GetEntered(string? rowOld,string? practice=null,bool isClinic=false) {
				return ClearinghouseCalls.GetPasswordEntered(_textBox.Text,rowOld,practice,isClinic,IsCleared);
			}

			private void ShowState() {
				_textBox.PlaceholderText=_isStored && !_isCleared ? Lans.g("FormClearinghouseEdit","(set)") : _isOfPractice ? Lans.g("FormClearinghouseEdit","(the practice's)")
					: _isStored ? Lans.g("FormClearinghouseEdit","(cleared)") : "";
				_toolTip.SetToolTip(_textBox,_isStored ? Lans.g("FormClearinghouseEdit","What is stored is not shown. Blank keeps it; the Delete key in the empty box takes it away when you save.") : "");
			}
		}
	}
}
