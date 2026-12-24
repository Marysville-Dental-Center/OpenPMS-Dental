// The allergies and problems a patient answers Yes to on a medical history sheet, when they are not in the patient's list by that name yet (docs/specs/api-chart-clinical.md, section 9, bug 62).
// The practice's definition is found by its name in any case, also a hidden one, since prescription alerts are kept by definition; one the list has no longer is added, as an eForm's import adds
// it. A Yes is never left out without a word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class SheetImportHealth {
		public static void AddAllergy(long patNum,string name) {
			AllergyDef? allergyDef=AllergyDefs.GetForName(name);
			if(allergyDef==null) {
				allergyDef=new AllergyDef { Description=name };
				AllergyDefs.Insert(allergyDef);
			}
			List<Allergy> listAllergies=Allergies.GetAll(patNum,showInactive:true).FindAll(x => x.AllergyDefNum==allergyDef.AllergyDefNum);
			if(listAllergies.Count==0) {
				Allergies.Insert(new Allergy { PatNum=patNum,AllergyDefNum=allergyDef.AllergyDefNum,StatusIsActive=true });
				return;
			}
			if(!listAllergies.Exists(x => x.StatusIsActive)) {
				listAllergies[0].StatusIsActive=true;
				Allergies.Update(listAllergies[0]);
			}
		}

		public static void AddProblem(long patNum,string name) {
			DiseaseDef? diseaseDef=DiseaseDefs.GetForName(name);
			if(diseaseDef==null) {
				diseaseDef=new DiseaseDef { DiseaseName=name,ItemOrder=ListOrder.GetNext(DiseaseDefs.GetDeepCopy().ConvertAll(x => x.ItemOrder)) };
				DiseaseDefs.Insert(diseaseDef);
				DataValid.SetInvalid(InvalidType.Diseases);
			}
			List<Disease> listDiseases=Diseases.Refresh(patNum,showActiveOnly:false).FindAll(x => x.DiseaseDefNum==diseaseDef.DiseaseDefNum);
			if(listDiseases.Count==0) {
				Diseases.Insert(new Disease { PatNum=patNum,DiseaseDefNum=diseaseDef.DiseaseDefNum,ProbStatus=ProblemStatus.Active });
				return;
			}
			if(!listDiseases.Exists(x => x.ProbStatus==ProblemStatus.Active)) {
				listDiseases[0].ProbStatus=ProblemStatus.Active;
				Diseases.Update(listDiseases[0]);
			}
		}
	}
}
