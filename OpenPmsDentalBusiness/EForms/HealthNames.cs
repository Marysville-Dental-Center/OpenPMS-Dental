// The names that an allergy, problem or medication is compared with before it is added to a patient (docs/specs/api-chart-clinical.md, 4.18): what the patient has, what was stopped, and what
// the practice's list offers. For the import of a form and the Reconcile windows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>Read once, when a window or an import begins.</summary>
	public class HealthNames {
		private readonly List<string> _listNamesPat;
		private readonly List<string> _listNamesInactive;
		private readonly List<string> _listNamesList;
		private readonly bool _isMedication;
		///<summary>A window fills its lists again with every click.</summary>
		private readonly Dictionary<(string name,bool isListToo),string> _dictionaryHints=new Dictionary<(string,bool),string>();

		private HealthNames(List<string> listNamesPat,List<string> listNamesInactive,List<string> listNamesList,bool isMedication) {
			_listNamesPat=listNamesPat;
			_listNamesInactive=listNamesInactive;
			_listNamesList=listNamesList;
			_isMedication=isMedication;
		}

		public static HealthNames ForAllergies(long patNum) {
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetAll(includeHidden:true);
			List<Allergy> listAllergies=Allergies.GetAll(patNum,showInactive:true);
			return new HealthNames(NameLikeness.GetNames(listAllergies.FindAll(x => x.StatusIsActive),listAllergyDefs),NameLikeness.GetNames(listAllergies.FindAll(x => !x.StatusIsActive),listAllergyDefs),
				NameLikeness.GetListNames(listAllergyDefs),isMedication:false);
		}

		public static HealthNames ForProblems(long patNum) {
			List<Disease> listDiseases=Diseases.Refresh(patNum,showActiveOnly:false);
			return new HealthNames(NameLikeness.GetNames(listDiseases.FindAll(x => x.ProbStatus==ProblemStatus.Active)),NameLikeness.GetNames(listDiseases.FindAll(x => x.ProbStatus!=ProblemStatus.Active)),
				NameLikeness.GetListNamesProblems(),isMedication:false);
		}

		public static HealthNames ForMedications(long patNum) {
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patNum,includeDiscontinued:true);
			return new HealthNames(NameLikeness.GetNames(listMedicationPats.FindAll(x => MedicationPats.IsMedActive(x))),NameLikeness.GetNames(listMedicationPats.FindAll(x => !MedicationPats.IsMedActive(x))),
				NameLikeness.GetListNamesMeds(),isMedication:true);
		}

		///<summary>What to point out of a name that is added; blank when there is nothing. isListToo: false when the practice's list has the entry under another name, found by its code.</summary>
		public string GetHint(string? name,bool isListToo=true) {
			if(string.IsNullOrWhiteSpace(name)) {
				return "";
			}
			if(!_dictionaryHints.TryGetValue((name!,isListToo),out string? hint)) {
				hint=NameLikeness.GetHint(name,_listNamesPat,_listNamesInactive,isListToo ? _listNamesList : new List<string>(),_isMedication);
				_dictionaryHints.Add((name!,isListToo),hint);
			}
			return hint;
		}
	}
}
