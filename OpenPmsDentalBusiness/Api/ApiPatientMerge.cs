// SP-STMT, last part (the owner, 2026-12-12: "Merge through the API (Recommended)"): Merge Patients through the OpenPMS API (mergePatients,
// feature PatientMerge on /patients; specification OpenPMS-Dental-API 1d7ec5c, the service's design docs/patient-merge.md). The API is the one writer
// of every table the merge changes, statements and recalls among them, so the program's own merge (Patients.MergeTwoPatients) is gone. The window's
// checks and questions stay the program's; the answer to the per-field question is PatFieldsFromMerged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using DbPatField=OpenPmsDentalBusiness.PatField;

namespace OpenPmsDentalBusiness.Api {
	///<summary>A custom patient field both patients have with different values: the window asks which to keep.</summary>
	public class PatFieldConflict {
		public string FieldName { get; set; }="";
		public string ValueInto { get; set; }="";
		public string ValueFrom { get; set; }="";
	}

	public static class ApiPatientMerge {
		public const string ResourcePath="/patients";
		public const string FeaturePatientMerge="PatientMerge";
		///<summary>The most field names one merge names (the specification's maxItems).</summary>
		public const int MaxPatFieldsFromMerged=500;

		public static string[] OperationIds { get; }=new[] { "mergePatients" };

		///<summary>Tests only: the session the calls go through (one to the fake API). Null in the program, which uses ApiConnection's.</summary>
		public static Func<ApiSession>? FuncGetSessionOverride { get; set; }

		private static ApiSession GetSession() {
			return FuncGetSessionOverride!=null ? FuncGetSessionOverride() : ApiConnection.GetSession();
		}

		///<summary>The fields both patients have with different values, in the merged patient's order, as Patients.MergeTwoPatients asked about them
		///one by one. A field only the merged patient has moves without a question; one with the same value stays.</summary>
		public static List<PatFieldConflict> GetPatFieldConflicts(IEnumerable<DbPatField> listPatFieldsInto,IEnumerable<DbPatField> listPatFieldsFrom) {
			List<PatFieldConflict> listPatFieldConflicts=new List<PatFieldConflict>();
			List<DbPatField> listInto=listPatFieldsInto.ToList();
			foreach(DbPatField patFieldFrom in listPatFieldsFrom) {
				foreach(DbPatField patFieldInto in listInto.Where(x => x.FieldName==patFieldFrom.FieldName)) {
					if(patFieldFrom.FieldValue!=patFieldInto.FieldValue) {
						listPatFieldConflicts.Add(new PatFieldConflict { FieldName=patFieldFrom.FieldName??"",ValueInto=patFieldInto.FieldValue??"",
							ValueFrom=patFieldFrom.FieldValue??"" });
					}
				}
			}
			return listPatFieldConflicts;
		}

		///<summary>The question for one field, word for word as the program's merge asked it.</summary>
		public static string GetPatFieldQuestion(PatFieldConflict patFieldConflict) {
			return "The two patients being merged have different values set for the patient field:\r\n\""+patFieldConflict.FieldName+"\"\r\n\r\n"
				+"The merge into patient has the value: \""+patFieldConflict.ValueInto+"\"\r\n"
				+"The merge from patient has the value: \""+patFieldConflict.ValueFrom+"\"\r\n\r\n"
				+"Would you like to overwrite the merge into value with the merge from value?\r\n(Cancel will abort the merge)";
		}

		///<summary>PARITY-WEB: the carriers of the coverages that came with the merged chart, which stand behind the patient's own (PatientMerged.CoveragesToOrder), in their order. Throws ApiException.</summary>
		public static List<string> GetCarriersToOrder(long patNumInto,IReadOnlyList<long>? listPatPlanNums) {
			if(listPatPlanNums==null || listPatPlanNums.Count==0) {
				return new List<string>();//none, or a server that doesn't say it
			}
			List<PatPlan> listPatPlans=PatPlans.Refresh(patNumInto).Where(x => listPatPlanNums.Contains(x.PatPlanNum)).OrderBy(x => x.Ordinal).ToList();
			List<InsSub> listInsSubs=InsSubs.GetMany(listPatPlans.Select(x => x.InsSubNum).ToList());
			List<InsPlan> listInsPlans=InsPlans.GetPlans(listInsSubs.Select(x => x.PlanNum).Distinct().ToList());
			return listPatPlans.Select(x => listInsSubs.Find(y => y.InsSubNum==x.InsSubNum)).Select(x => listInsPlans.Find(y => y.PlanNum==x?.PlanNum)).Where(x => x!=null)
				.Select(x => Carriers.GetName(x!.CarrierNum)).Where(x => !string.IsNullOrEmpty(x)).Distinct().ToList();
		}

		///<summary>Asked after the merge, with Yes for the way to the patient in the Family module. Without the carriers' names when they could not be read.</summary>
		public static string GetOrderQuestion(string patientName,IReadOnlyList<string> listCarriers) {
			string text=Lans.g("FormPatientMerge","Patients merged successfully.")+"\r\n\r\n"+Lans.g("FormPatientMerge","Look at the order of the insurances of")+" "+patientName+": ";
			text+=listCarriers.Count==0 ? Lans.g("FormPatientMerge","insurance came with the merged chart.") : string.Join(", ",listCarriers)+" "+Lans.g("FormPatientMerge","came with the merged chart.");
			return text+"\r\n\r\n"+Lans.g("FormPatientMerge","Go to this patient in the Family module now?");
		}

		///<summary>The idempotency key of one merge (opms-merge{From}-{Into}-{attempt}): a retry after a dropped connection replays the first answer, and
		///each click of Merge is a new attempt.</summary>
		public static string MakeKey(long patNumFrom,long patNumInto,Guid guidAttempt) {
			return "opms-merge"+patNumFrom.ToString(CultureInfo.InvariantCulture)+"-"+patNumInto.ToString(CultureInfo.InvariantCulture)+"-"
				+guidAttempt.ToString("N",CultureInfo.InvariantCulture);
		}

		///<summary>mergePatients: the merged chart's records move to the kept one, its image files with them, and the families' aging is computed
		///again; one transaction, then the files. Returns the kept patient, with the number of files that stayed behind (null from a server that does not count them). Throws ApiException (422 same_patient or insurance_and_discount_plan, 409
		///image_storage_unsupported, and the like); listPatFieldsFromMerged names the fields whose merged value is kept (the window's Yes).</summary>
		public static PatientMerged Merge(long patNumFrom,long patNumInto,IReadOnlyList<string> listPatFieldsFromMerged,Guid guidAttempt) {
			if(listPatFieldsFromMerged.Count>MaxPatFieldsFromMerged) {
				throw new ArgumentException("At most "+MaxPatFieldsFromMerged+" patient fields are named.",nameof(listPatFieldsFromMerged));
			}
			MergePatientsRequest mergePatientsRequest=new MergePatientsRequest {
				PatNumFrom=patNumFrom,
				PatNumInto=patNumInto,
				PatFieldsFromMerged=listPatFieldsFromMerged.Distinct(StringComparer.Ordinal).ToList(),
				ETags=Rows.ShownRecords.GetETags<OpenPmsDentalBusiness.Patient>(ApiOperations.MergePatients,"patient",new[] { patNumFrom,patNumInto }),
			};
			return GetSession().Send<PatientMerged>(new ApiCall(ApiOperations.MergePatients) { Body=mergePatientsRequest,
				IdempotencyKey=MakeKey(patNumFrom,patNumInto,guidAttempt),Timeout=TimeSpan.FromMinutes(10) }).Value!;
		}
	}
}
