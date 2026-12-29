// READS-TP (docs/port-notes/READS-TP.md, 2.3): what Edit Treatment Plan of an active, an inactive or a new plan works with, in one answer of the OpenPMS API (getTreatPlanEdit): the plan with its ETag, and every
// planned procedure of the patient with its appointments and the plans it is on. Asked once more when the window saves, for what is still planned.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using DbAppointment=OpenPmsDentalBusiness.Appointment;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public sealed class TreatPlanCurEditData {
		private static readonly string _operationId=ApiOperations.GetTreatPlanEdit.OperationId;
		///<summary>As it is stored now. Null for a new one.</summary>
		public TreatPlan? TreatPlan { get; }
		public string ETag { get; }="";
		///<summary>0 without one.</summary>
		public long TreatPlanNumUnassigned { get; }
		public bool HasDiscountPlan { get; }
		///<summary>The patient's planned ones, active and inactive, with as much as the window shows and sorts by.</summary>
		public List<DbProcedure> ListProcedures { get; }=new List<DbProcedure>();
		///<summary>Which procedure is on which plan, the one of the unassigned procedures too.</summary>
		public List<TreatPlanAttach> ListTreatPlanAttaches { get; }=new List<TreatPlanAttach>();
		///<summary>With their number and status.</summary>
		public List<DbAppointment> ListAppointments { get; }=new List<DbAppointment>();
		///<summary>The numbers of the procedures whose L is a lingual Class V.</summary>
		public HashSet<long> HashSetLingualClassV { get; }=new HashSet<long>();

		///<summary>treatPlanNum: 0 for a new one. Throws ApiException for an answer that cannot be used.</summary>
		public TreatPlanCurEditData(long patNum,long treatPlanNum,JsonObject jsonObject) {
			TreatPlanEditWindow treatPlanEditWindow=ReadWindow(jsonObject);
			if(treatPlanNum!=0) {
				if(string.IsNullOrEmpty(treatPlanEditWindow.TreatPlanETag) || !(jsonObject[nameof(TreatPlanEditWindow.TreatPlan)] is JsonObject jsonObjectPlan)) {
					throw ApiRowValues.MakeInvalidAnswer(_operationId,nameof(TreatPlanEditWindow.TreatPlan));
				}
				TreatPlan=(TreatPlan)ApiRowValues.FromRead(ApiRowTables.Get<TreatPlan>(),jsonObjectPlan,_operationId);
				ETag=treatPlanEditWindow.TreatPlanETag;
			}
			TreatPlanNumUnassigned=treatPlanEditWindow.TreatPlanNumUnassigned??0;
			HasDiscountPlan=treatPlanEditWindow.HasDiscountPlan;
			treatPlanEditWindow.Procedures.ForEach(x => AddProcedure(patNum,x));
		}

		private static TreatPlanEditWindow ReadWindow(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<TreatPlanEditWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(_operationId,"a part");//the reason could quote a value
			}
		}

		private void AddProcedure(long patNum,TreatPlanEditProcedure treatPlanEditProcedure) {
			DbProcedure procedure=new DbProcedure {
				ProcNum=treatPlanEditProcedure.ProcNum,PatNum=patNum,ProcStatus=ToEnum<ProcStat>(treatPlanEditProcedure.ProcStatus),Priority=treatPlanEditProcedure.Priority??0,CodeNum=treatPlanEditProcedure.CodeNum,
				ToothNum=treatPlanEditProcedure.ToothNum,ToothRange=treatPlanEditProcedure.ToothRange,Surf=treatPlanEditProcedure.Surf,ProcNumLab=treatPlanEditProcedure.ProcNumLab??0,
				ProcDate=treatPlanEditProcedure.ProcDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,AptNum=treatPlanEditProcedure.AptNum??0,PlannedAptNum=treatPlanEditProcedure.PlannedAptNum??0,
			};
			ListProcedures.Add(procedure);
			AddAppointment(procedure.AptNum,treatPlanEditProcedure.AptStatus);
			AddAppointment(procedure.PlannedAptNum,treatPlanEditProcedure.PlannedAptStatus);
			if(treatPlanEditProcedure.IsLingualClassV) {
				HashSetLingualClassV.Add(procedure.ProcNum);
			}
			ListTreatPlanAttaches.AddRange(treatPlanEditProcedure.TreatPlanNums.Select(x => new TreatPlanAttach { TreatPlanNum=x,ProcNum=procedure.ProcNum }));
		}

		///<summary>An appointment that is gone has no status.</summary>
		private void AddAppointment(long aptNum,string? aptStatus) {
			if(aptNum>0 && aptStatus!=null && !ListAppointments.Exists(x => x.AptNum==aptNum)) {
				ListAppointments.Add(new DbAppointment { AptNum=aptNum,AptStatus=ToEnum<ApptStatus>(aptStatus) });
			}
		}

		///<summary>A name that this program does not know is the first member, as in a row.</summary>
		private static T ToEnum<T>(string name) where T:struct,Enum {
			return Enum.TryParse(name,out T value) ? value : default;
		}

		///<summary>treatPlanNum: 0 for a new one. isReread: the window has it open already. Waits. Throws ApiException; its Status is 404 when the plan is gone.</summary>
		public static TreatPlanCurEditData Read(long patNum,long treatPlanNum,bool isReread=false) {
			ApiCall apiCall=new ApiCall(ApiOperations.GetTreatPlanEdit) { PathValues=new Dictionary<string,long> { [nameof(DbProcedure.PatNum)]=patNum },IsReread=isReread };
			if(treatPlanNum!=0) {
				apiCall.Query=new[] { KeyValuePair.Create(nameof(TreatPlanAttach.TreatPlanNum),treatPlanNum.ToString(CultureInfo.InvariantCulture)) };
			}
			return new TreatPlanCurEditData(patNum,treatPlanNum,TreatPlanCalls.GetSession().Send<JsonObject>(apiCall).Value!);
		}
	}
}
