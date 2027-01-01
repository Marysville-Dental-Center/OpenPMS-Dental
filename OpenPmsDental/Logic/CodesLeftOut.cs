// CODES-SEVERAL (docs/specs/choose-several-codes.md): several codes were chosen, and they are entered one after another, some through a window. When one step gets no answer, or the program logs the user off
// behind a window, the codes after it are not entered, and staff are told which.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public sealed class CodesLeftOut {
		///<summary>Of the user who chose the codes.</summary>
		private readonly TypedTextOwner _typedTextOwner=new TypedTextOwner();
		private readonly string _patientName;
		private readonly List<string> _listLeftOut=new List<string>();

		public CodesLeftOut(Patient patient) {
			_patientName=patient.GetNameLF();
		}

		///<summary>Nobody, or somebody else, is signed in now: nothing more is entered under their name.</summary>
		public bool IsUserGone => _typedTextOwner.IsGone;
		public bool IsAny => _listLeftOut.Count>0;

		///<summary>toothNum: "" for a code that is entered once.</summary>
		public void Add(long codeNum,string toothNum="") {
			_listLeftOut.Add(ProcedureCodes.GetStringProcCode(codeNum)+(string.IsNullOrEmpty(toothNum) ? "" : " #"+Tooth.Display(toothNum)));
		}

		///<summary>Says which were not entered: now, or to the same user at their next sign-in here. isPatientNamed: another patient is on the screen by now.</summary>
		public void Tell(IWin32Window owner,bool isPatientNamed=false) {
			if(!IsAny) {
				return;
			}
			string text=Lan.g("CodesLeftOut","These codes were not entered:")+" "+string.Join(", ",_listLeftOut);
			if(IsUserGone) {
				_typedTextOwner.Tell(_patientName+"\r\n"+text);
				return;
			}
			MessageBox.Show(owner,(isPatientNamed ? _patientName+"\r\n" : "")+text);
		}
	}
}
