// Whether the note of a problem under "Other" is what the patient wrote, or a note of the staff, which is for nobody else: both are kept in disease.PatNote, and nothing there tells them apart.
// Asked before the note goes onto a letter, a form that the patient fills in, or a document for another practice (docs/port-notes/READS-FORMS.md, section 2).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness {
	///<summary>It is the patient's when it is exactly what one of the patient's own eForms or sheets says: a problem that was typed or answered with Yes, or a text of a sheet. A form that still waits for the patient says nothing yet:
	///it only holds what it was filled with. The forms are read when the first note is asked about, the newest first, and no further than needed. What asks throws ApiException.</summary>
	public sealed class PatientsOwnWords {
		private const string LINK_PROBLEM="problem:";
		private readonly long _patNum;
		private readonly HashSet<string> _hashSetNames=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		private IEnumerator<IEnumerable<string>>? _enumeratorForms;

		public PatientsOwnWords(long patNum) {
			_patNum=patNum;
		}

		///<summary>False for a blank one.</summary>
		public bool IsProblem(string? note) {
			string text=ToText(note);
			if(text=="") {
				return false;
			}
			_enumeratorForms??=ReadForms().GetEnumerator();
			while(!_hashSetNames.Contains(text)) {
				try {
					if(!_enumeratorForms.MoveNext()) {
						return false;
					}
				}
				catch {
					_enumeratorForms=null;//not read to its end: the next question begins anew, and never takes a part for the whole
					throw;
				}
				_hashSetNames.UnionWith(_enumeratorForms.Current.Select(ToText).Where(x => x!=""));
			}
			return true;
		}

		///<summary>The name of the problem for a paper or a document: of an "Other" with its note, when that is the patient's.</summary>
		public string GetProblemName(string name,string? note) {
			return OtherEntryConverts.IsOtherName(name) && IsProblem(note) ? OtherEntryConverts.GetNameWithWords(name,note) : name;
		}

		private static string ToText(string? text) {
			return (text??"").Replace("\r\n","\n").Trim();
		}

		private IEnumerable<IEnumerable<string>> ReadForms() {
			return ApiRouting.IsReadRouted(ApiArea.Images) ? ReadFormsOfApi() : ReadFormsOfDatabase();
		}

		private IEnumerable<IEnumerable<string>> ReadFormsOfApi() {
			List<PatientFormRow> listForms=SetupListCalls.Send<PatientForms>(PatientFormsReads.Ask(_patNum).MakeCall()).Value!.Forms;
			foreach(PatientFormRow patientFormRow in listForms.OrderByDescending(x => x.DateTime)) {
				if(patientFormRow.EFormNum>0 && patientFormRow.Status!=nameof(EnumEFormStatus.ShowInEClipboard)) {
					yield return GetNames(FormReads.GetEForm(patientFormRow.EFormNum.Value)?.ListEFormFields);
				}
				else if(patientFormRow.SheetNum>0 && (patientFormRow.SheetType==nameof(SheetTypeEnum.PatientForm) || patientFormRow.SheetType==nameof(SheetTypeEnum.MedicalHistory))) {
					yield return GetNames(FormReads.GetSheet(patientFormRow.SheetNum.Value)?.SheetFields);
				}
			}
		}

		private IEnumerable<IEnumerable<string>> ReadFormsOfDatabase() {
			foreach(EForm eForm in EForms.GetForPatient(_patNum).Where(x => x.Status!=EnumEFormStatus.ShowInEClipboard).OrderByDescending(x => x.DateTimeShown)) {
				yield return GetNames(eForm.ListEFormFields);
			}
			foreach(Sheet sheet in Sheets.GetForPatient(_patNum).Where(x => x.SheetType==SheetTypeEnum.PatientForm || x.SheetType==SheetTypeEnum.MedicalHistory).OrderByDescending(x => x.DateTimeSheet)) {
				yield return GetNames(SheetFields.GetListForSheet(sheet.SheetNum));
			}
		}

		///<summary>Null, for a form that was deleted meanwhile, says nothing.</summary>
		private static List<string> GetNames(List<EFormField>? listEFormFields) {
			return listEFormFields==null ? new List<string>() : HealthImportMatch.GetNamed(listEFormFields,"problemsNone",isHiddenToo:true);
		}

		private static List<string> GetNames(List<SheetField>? listSheetFields) {
			return (listSheetFields??new List<SheetField>()).Where(x => x.FieldType==SheetFieldType.InputField
					|| (x.FieldType==SheetFieldType.CheckBox && x.FieldName.StartsWith(LINK_PROBLEM,StringComparison.Ordinal) && x.FieldValue=="X" && x.RadioButtonValue!="N"))
				.Select(x => x.FieldType==SheetFieldType.InputField ? x.FieldValue??"" : x.FieldName.Substring(LINK_PROBLEM.Length)).ToList();
		}
	}
}
