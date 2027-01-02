// The warning above the address, or the emergency contact, when only a part of it would be taken over (FormImportMix). It stands there as long as it is so, and is asked about once more at Import. Nothing is refused.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormSheetImport {
		///<summary>Puts a row with the warning above the first row of each group that is mixed, in place of those there were.</summary>
		private void SetRowsOfMix() {
			_listImportRows.RemoveAll(x => x.IsMixNote);
			foreach((string nameFirst,string text) in GetMixes()) {
				_listImportRows.Insert(_listImportRows.FindIndex(x => x.FieldName==nameFirst),new ImportRow { FieldName="",OldValDisplay="",NewValDisplay=text,IsNewValRed=true,
					ImpValDisplay=Lan.g(this,"(tick those too, or check it with the patient)"),IsImportRed=true,IsNote=true,IsMixNote=true });
			}
		}

		///<summary>The first field of each mixed group, and what to say of it.</summary>
		private List<(string nameFirst,string text)> GetMixes() {
			List<(string,string)> listMixes=new List<(string,string)>();
			foreach((IReadOnlyList<string> names,string text) in new[] { (FormImportMix.Address,Lan.g(this,"New street beside the old")),(FormImportMix.Contact,Lan.g(this,"New emergency contact beside the old")) }) {
				List<string> listOldParts=FormImportMix.GetOldParts(names.Select(x => MakeMixField(x)).ToList());
				if(listOldParts.Count>0) {
					listMixes.Add((names[0],text+" "+string.Join(", ",listOldParts)));
				}
			}
			return listMixes;
		}

		private FormImportMixField MakeMixField(string name) {
			ImportRow importRow=_listImportRows.Find(x => x.FieldName==name)??(name=="State" ? _listImportRows.Find(x => x.FieldName=="StateNoValidation") : null);
			return new FormImportMixField { Name=name,Chart=GetChartValue(name),Import=importRow?.ImpValDisplay,IsTicked=importRow?.DoImport??false };
		}

		private string GetChartValue(string name) {
			switch(name) {
				case "Address":
					return _patientOld.Address;
				case "City":
					return _patientOld.City;
				case "State":
					return _patientOld.State;
				case "Zip":
					return _patientOld.Zip;
				case "ICEName":
					return _patientNoteOld.ICEName;
				default:
					return _patientNoteOld.ICEPhone;
			}
		}

		///<summary>False when staff want to look at it again.</summary>
		private bool IsMixWanted() {
			List<(string nameFirst,string text)> listMixes=GetMixes();
			return listMixes.Count==0 || MsgBox.Show(MsgBoxButtons.YesNo,string.Join("\r\n",listMixes.Select(x => x.text))+".\r\n\r\n"+Lan.g(this,"Import it like this?"));
		}
	}
}
