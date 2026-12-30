// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 2): the alerts of a prescription template that concern a patient, from the database or from the OpenPMS API, listRxAlertMatches, in one call.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public enum RxAlertKind {
		Problem,
		Allergy,
		Medication,
	}

	///<summary>An alert that an active problem or allergy, or a medication that is taken now, calls for.</summary>
	public sealed class RxAlertOfPatient {
		public RxAlertKind Kind { get; }
		///<summary>Of the problem, allergy or medication.</summary>
		public string Name { get; }
		///<summary>The alert's own words; empty when it has none.</summary>
		public string Message { get; }
		public bool IsHighSignificance { get; }

		public RxAlertOfPatient(RxAlertKind rxAlertKind,string name,RxAlert rxAlert):this(rxAlertKind,name,rxAlert.NotificationMsg??"",rxAlert.IsHighSignificance) {
		}

		private RxAlertOfPatient(RxAlertKind rxAlertKind,string name,string message,bool isHighSignificance) {
			Kind=rxAlertKind;
			Name=name;
			Message=message;
			IsHighSignificance=isHighSignificance;
		}

		///<summary>One for each problem, allergy or medication of the patient that an alert names, in the order of the alerts.</summary>
		public static List<RxAlertOfPatient> Get(long patNum,long rxDefNum) {
			if(ApiRouting.IsReadRouted(ApiArea.Clinical)) {
				ApiOperation apiOperation=ApiOperations.ListRxAlertMatches;
				return ClinicalCalls.Read<RxAlertMatches>(apiOperation,ClinicalCalls.Path("RxDefNum",rxDefNum),("PatNum",patNum.ToString(CultureInfo.InvariantCulture))).Value!.Items.ConvertAll(x => {
					if(!Enum.TryParse(x.Kind,out RxAlertKind rxAlertKind)) {
						throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Kind");
					}
					return new RxAlertOfPatient(rxAlertKind,x.Name??(rxAlertKind==RxAlertKind.Allergy ? "" : GetName(rxAlertKind,x.DefNum)),x.NotificationMsg,x.IsHighSignificance);
				});
			}
			List<Disease> listDiseases=Diseases.Refresh(patNum).FindAll(x => x.ProbStatus==ProblemStatus.Active);
			List<Allergy> listAllergies=Allergies.Refresh(patNum).FindAll(x => x.StatusIsActive);
			List<MedicationPat> listMedicationPats=MedicationPats.Refresh(patNum,includeDiscontinued:false);
			List<RxAlert> listRxAlerts=RxAlerts.Refresh(rxDefNum);
			List<AllergyDef> listAllergyDefs=AllergyDefs.GetMultAllergyDefs(listRxAlerts.ConvertAll(x => x.AllergyDefNum));
			return listRxAlerts.SelectMany(x => {//an alert names one of the three
				Medication? medication=Medications.GetMedication(x.MedicationNum);
				return listDiseases.Where(y => x.DiseaseDefNum==y.DiseaseDefNum).Select(_ => new RxAlertOfPatient(RxAlertKind.Problem,GetName(RxAlertKind.Problem,x.DiseaseDefNum),x))
					.Concat(listAllergies.Where(y => x.AllergyDefNum==y.AllergyDefNum).Select(_ => new RxAlertOfPatient(RxAlertKind.Allergy,AllergyDefs.GetDescription(x.AllergyDefNum,listAllergyDefs),x)))
					.Concat(listMedicationPats.Where(y => medication!=null && IsOf(y,medication)).Select(_ => new RxAlertOfPatient(RxAlertKind.Medication,medication!.MedName,x)));
			}).ToList();
		}

		///<summary>One from an electronic prescribing service has no number, and then counts by its code, which neither has to have.</summary>
		private static bool IsOf(MedicationPat medicationPat,Medication medication) {
			return medicationPat.MedicationNum==0 ? medication.RxCui!=0 && medicationPat.RxCui==medication.RxCui : medicationPat.MedicationNum==medication.MedicationNum;
		}

		private static string GetName(RxAlertKind rxAlertKind,long defNum) {
			return rxAlertKind==RxAlertKind.Problem ? DiseaseDefs.GetName(defNum) : Medications.GetMedicationOrDeleted(defNum).MedName;
		}
	}
}
