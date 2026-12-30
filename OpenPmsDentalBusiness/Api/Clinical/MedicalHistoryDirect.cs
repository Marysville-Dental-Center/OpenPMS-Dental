// READS-CLINICAL (docs/port-notes/READS-CLINICAL.md, section 1): what the window Medical shows of tobacco use and of the documented medications, from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class MedicalHistoryDirect {
		///<summary>The codes to choose from, and the names of the smoking statuses. The value sets are those of the quality measures, without the codes whose list the practice has not imported. Without a code for an
		///assessment the tab is off, and the rest is not read.</summary>
		public static MedicalTobacco GetTobaccoCodes() {
			static List<EhrCode> GetCodes(string valueSetOID) => EhrCodes.GetForValueSetOIDs(new List<string> { valueSetOID },true);
			static List<EhrCode> GetCodesByName(string valueSetOID) => GetCodes(valueSetOID).OrderBy(x => x.Description).ToList();
			MedicalTobacco medicalTobacco=new MedicalTobacco { ListCodesAssessment=GetCodes(CqmCatalog.OID_TOBACCO_SCREENING),
				DictSmokingStatuses=Enum.GetNames(typeof(SmokingSnoMed)).Select(x => x.Substring(1)).ToDictionary(x => x,x => Snomeds.GetByCode(x)?.Description) };
			if(medicalTobacco.ListCodesAssessment.Count==0) {
				return medicalTobacco;
			}
			medicalTobacco.ListCodesUser=GetCodesByName(CqmCatalog.OID_TOBACCO_USER);
			medicalTobacco.ListCodesNonUser=GetCodesByName(CqmCatalog.OID_TOBACCO_NON_USER);
			medicalTobacco.ListCodesStatusUsed=EhrCodes.GetForEventTypeByUse(EhrMeasureEventType.TobaccoUseAssessed);
			medicalTobacco.ListCodesCounseling=GetCodesByName(CqmCatalog.OID_TOBACCO_COUNSELING);
			medicalTobacco.ListCodesMedication=GetCodesByName(CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY);
			medicalTobacco.ListCodesInterventionUsed=EhrCodes.GetForIntervAndMedByUse(InterventionCodeSet.TobaccoCessation,new List<string> { CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY });
			return medicalTobacco;
		}

		public static List<CodedRow<EhrMeasureEvent>> GetAssessments(long patNum) {
			return EhrMeasureEvents.RefreshByType(patNum,EhrMeasureEventType.TobaccoUseAssessed)
				.ConvertAll(x => new CodedRow<EhrMeasureEvent>(x,Loincs.GetByCode(x.CodeValueEvent)?.NameLongCommon,Snomeds.GetByCode(x.CodeValueResult)?.Description));
		}

		public static List<CodedRow<Intervention>> GetInterventions(long patNum) {
			return CodedRows.AddNames(Interventions.Refresh(patNum,InterventionCodeSet.TobaccoCessation),x => x.CodeSystem,x => x.CodeValue);
		}

		///<summary>The patient's medications to stop, also those that were ended.</summary>
		public static List<CodedRow<MedicationPat>> GetCessationMedicationPats(long patNum) {
			HashSet<string> hashSetRxCuis=EhrCodes.GetForValueSetOIDs(new List<string> { CqmCatalog.OID_TOBACCO_PHARMACOTHERAPY },true).Select(x => x.CodeValue).ToHashSet();
			return CodedRows.AddNames(MedicationPats.Refresh(patNum,true).FindAll(x => hashSetRxCuis.Contains(x.RxCui.ToString())),_ => "RXNORM",x => x.RxCui.ToString());
		}

		///<summary>Today's event for current medications documented, null for none, and the number of today's reason why they were not, 0 for none.</summary>
		public static (EhrMeasureEvent? ehrMeasureEvent,long ehrNotPerformedNum) GetDocumentedToday(long patNum) {
			EhrMeasureEvent? ehrMeasureEvent=EhrMeasureEvents.RefreshByType(patNum,EhrMeasureEventType.CurrentMedsDocumented).Find(x => x.DateTEvent.Date==DateTime.Today);
			//The only allowed code for Current Meds Documented procedure: CMS68's direct reference code from the office's import (EHR-7), or none.
			EhrCode? ehrCode=CqmDataEntry.GetDirectCode(CqmCatalog.ROLE_CMS68_MEDS_DOCUMENTED);
			return (ehrMeasureEvent,EhrNotPerformeds.Refresh(patNum)
				.Find(x => ehrCode!=null && x.CodeValue==ehrCode.CodeValue && x.CodeSystem==ehrCode.CodeSystem && x.DateEntry.Date==DateTime.Today)?.EhrNotPerformedNum??0);
		}
	}
}
