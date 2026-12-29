// READS-G10: the small clinical windows (docs/port-notes/READS-CLINICAL.md): a patient's problems, allergies, medications, prescriptions, interventions, encounters and family health, the pop-ups of a family, and the
// radiology orders of the user.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace ApiTrialTests.Reads {
	public static class ClinicalReads {
		private const string NAME="Clinical, ";

		public static IEnumerable<ReadTrial> Get() {
			yield return MakeOfPatient<Allergy>("allergies","allergy",new[] { "Allergies.Refresh","Allergies.GetAll" },("all",x => Allergies.Refresh(x)),("with the inactive",x => Allergies.GetAll(x,showInactive:true)),
				("active",x => Allergies.GetAll(x,showInactive:false)));
			yield return MakeOfPatient<Disease>("problems","disease",new[] { "Diseases.Refresh","Diseases.GetPatientDiseases" },("all",x => Diseases.Refresh(x)),("active",x => Diseases.Refresh(x,showActiveOnly:true)),
				("as Medical shows them",x => Diseases.GetPatientDiseases(x,includeInactive:false)),("as Medical shows all",x => Diseases.GetPatientDiseases(x,includeInactive:true)));
			yield return MakeOfPatient<MedicationPat>("medications","medicationpat",new[] { "MedicationPats.Refresh","MedicationPats.GetMedPatsForReconcile" },("all",x => MedicationPats.Refresh(x,includeDiscontinued:true)),
				("taken now",x => MedicationPats.Refresh(x,includeDiscontinued:false)),("to reconcile",x => MedicationPats.GetMedPatsForReconcile(x)));
			yield return MakeOfPatient<RxPat>("prescriptions","rxpat",new[] { "RxPats.GetAllForPat" },("prescriptions",x => RxPats.GetAllForPat(x)));
			yield return MakeOfPatient<Intervention>("interventions","intervention",new[] { "Interventions.Refresh" },("all",x => Interventions.Refresh(x)),("tobacco",x => Interventions.Refresh(x,InterventionCodeSet.TobaccoCessation)));
			yield return MakeOfPatient<Encounter>("encounters","encounter",new[] { "Encounters.Refresh" },("all",x => Encounters.Refresh(x)));
			yield return MakeOfPatient<FamilyHealth>("family health","familyhealth",new[] { "FamilyHealths.GetFamilyHealthForPat" },("all",x => FamilyHealths.GetFamilyHealthForPat(x)));
			yield return new ReadTrial(NAME+"pop-ups of a family") { Covers=new[] { "FamilyPopupList.Get" },Operations=new[] { ApiOperations.ListFamilyPopups },
				Cases=x => GetPatNumsOfPopups(x).SelectMany(patNum => new[] { false,true }.Select(withArchived => new ReadCase("PatNum "+patNum+(withArchived ? ", deleted ones too" : ""),
					() => ShowPopups(FamilyPopupList.Get(Patients.GetPat(patNum),withArchived))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="PopupNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } })) };//the window sorts them
			yield return new ReadTrial(NAME+"radiology orders of the user") { Covers=new[] { "RadiologyOrderList.Get" },Operations=new[] { ApiOperations.ListRadiologyOrders },
				Cases=_ => new[] { new ReadCase("the user's",() => ShowOrders(RadiologyOrderList.Get(Security.CurUser.ProvNum))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="ProcNum" },
					OrderColumns={ [ReadResult.NAME]="AptDateTime" } } } } };
		}

		///<summary>The three patients with the most of them, and one without any. The question names no order but that of the encounters.</summary>
		private static ReadTrial MakeOfPatient<T>(string name,string table,string[] arrayCovers,params (string name,Func<long,List<T>> func)[] arrayQuestions) where T:TableBase {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			return new ReadTrial(NAME+name) { Covers=arrayCovers,Operations=new[] { apiRowTable.List! },
				Rights=(apiRowTable.List!.Permission??"").Split(new[] { ',','|',' ' },StringSplitOptions.RemoveEmptyEntries).Select(x => Enum.Parse<EnumPermType>(x)).ToArray(),
				Cases=x => x.GetNums("SELECT PatNum FROM "+table+" WHERE PatNum>0 GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3")
					.Concat(x.GetNums("SELECT PatNum FROM patient WHERE NOT EXISTS(SELECT 1 FROM "+table+" WHERE "+table+".PatNum=patient.PatNum) ORDER BY PatNum LIMIT 1"))
					.SelectMany(patNum => arrayQuestions.Select(y => new ReadCase(y.name+", PatNum "+patNum,() => y.func(patNum)) { Rules=new ReadRules { ColumnsLeftOut=apiRowTable.NotServed.Keys.ToList(),
						TablesWithoutOrder=typeof(T)==typeof(Encounter) ? Array.Empty<string>() : new[] { ReadResult.NAME },
						OrderColumns={ [ReadResult.NAME]=typeof(T)==typeof(Encounter) ? nameof(Encounter.DateEncounter) : "" } } })) };
		}

		private static List<long> GetPatNumsOfPopups(ReadData readData) {
			return readData.GetNums("SELECT popup.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum GROUP BY popup.PatNum ORDER BY COUNT(*) DESC,popup.PatNum LIMIT 3")
				.Concat(readData.GetNums("SELECT other.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum INNER JOIN patient other ON other.Guarantor=patient.Guarantor AND other.PatNum!=patient.PatNum ORDER BY other.PatNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT other.PatNum FROM popup INNER JOIN patient ON patient.PatNum=popup.PatNum AND patient.SuperFamily>0 INNER JOIN patient other ON other.SuperFamily=patient.SuperFamily "
					+"AND other.Guarantor!=patient.Guarantor ORDER BY other.PatNum LIMIT 2"))
				.Concat(readData.GetNums("SELECT PatNum FROM patient WHERE PatStatus=0 ORDER BY PatNum LIMIT 1")).Distinct().ToList();
		}

		private static DataTable ShowPopups(FamilyPopupList familyPopupList) {
			DataTable table=new DataTable { Columns={ "PopupNum","PatNum","Patient","PopupLevel","IsForPatient","DateTimeEntry","DateTimeDisabled","IsArchived","Description","UserNum" } };
			foreach(Popup popup in familyPopupList.ListPopups) {
				table.Rows.Add(popup.PopupNum,popup.PatNum,familyPopupList.GetName(popup.PatNum),popup.PopupLevel,familyPopupList.PopupNumsForPatient.Contains(popup.PopupNum),ReadResult.ToText(popup.DateTimeEntry),
					ReadResult.ToText(popup.DateTimeDisabled),popup.IsArchived,popup.Description,popup.UserNum);
			}
			return table;
		}

		private static DataTable ShowOrders(List<RadiologyOrderRow> listRadiologyOrderRows) {
			DataTable table=new DataTable { Columns={ "ProcNum","PatNum","CodeNum","AptDateTime","Patient" } };
			listRadiologyOrderRows.ForEach(x => table.Rows.Add(x.Procedure.ProcNum,x.Procedure.PatNum,x.Procedure.CodeNum,ReadResult.ToText(x.AptDateTime),x.PatientName));
			return table;
		}
	}
}
