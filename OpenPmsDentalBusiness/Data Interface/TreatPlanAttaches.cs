using CodeBase;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.TreatPlansArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class TreatPlanAttaches{
		#region Update

		///<summary>Sets the priority for the procedures passed in that are associated to the designated treatment plan.</summary>
		public static void SetPriorityForTreatPlanProcs(long priority,long treatPlanNum,List<long> listProcNums) {
			if(listProcNums.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),priority,treatPlanNum,listProcNums);
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.SetPriorityForTreatPlanProcs");
			Db.NonQ($@"UPDATE treatplanattach SET Priority = {POut.Long(priority)}
				WHERE TreatPlanNum = {POut.Long(treatPlanNum)}
				AND ProcNum IN({string.Join(",",listProcNums.Select(x => POut.Long(x)))})");
		}

		///<summary>Writes the priorities of these attaches and nothing else, each on its own plan. The list may be older than the database: a procedure
		///put on one of the plans since then stays on it (Sync would take it off). patNum: whose plans they are.</summary>
		public static void UpdatePriorities(List<TreatPlanAttach> listTreatPlanAttaches,long patNum=0) {
			Meth.NoCheckMiddleTierRole();
			if(TreatPlanCalls.IsRouted()) {//MA-ROUTE-TP: one request for each priority; a click has one
				foreach(IGrouping<long,TreatPlanAttach> grouping in listTreatPlanAttaches.GroupBy(x => x.Priority)) {
					TreatPlanSaves.SetPriorities(patNum,grouping.Key,grouping.GroupBy(x => x.TreatPlanNum).Select(x => (x.Key,x.Select(y => y.ProcNum).ToList())).ToList());
				}
				return;
			}
			foreach(var group in listTreatPlanAttaches.GroupBy(x => new { x.TreatPlanNum,x.Priority })) {
				SetPriorityForTreatPlanProcs(group.Key.Priority,group.Key.TreatPlanNum,group.Select(x => x.ProcNum).ToList());
			}
		}

		#endregion

		///<summary></summary>
		public static long Insert(TreatPlanAttach treatPlanAttach){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				treatPlanAttach.TreatPlanAttachNum=Meth.GetLong(MethodBase.GetCurrentMethod(),treatPlanAttach);
				return treatPlanAttach.TreatPlanAttachNum;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.Insert");
			return Crud.TreatPlanAttachCrud.Insert(treatPlanAttach);
		}

		///<summary></summary>
		public static void Update(TreatPlanAttach treatPlanAttach){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),treatPlanAttach);
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.Update");
			Crud.TreatPlanAttachCrud.Update(treatPlanAttach);
		}

		///<summary></summary>
		public static void Delete(long treatPlanAttachNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),treatPlanAttachNum);
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.Delete");
			Crud.TreatPlanAttachCrud.Delete(treatPlanAttachNum);
		}

		///<summary>Gets one TreatPlanAttach from the db.</summary>
		public static TreatPlanAttach GetOne(long treatPlanAttachNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<TreatPlanAttach>(MethodBase.GetCurrentMethod(),treatPlanAttachNum);
			}
			return Crud.TreatPlanAttachCrud.SelectOne(treatPlanAttachNum);
		}

		///<summary></summary>
		public static List<TreatPlanAttach> GetAllForPatNum(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TreatPlanAttach>>(MethodBase.GetCurrentMethod(),patNum);
			}
			List<TreatPlan> listTreatPlans=TreatPlans.GetAllForPat(patNum);
			if(listTreatPlans.Count==0) {
				return new List<TreatPlanAttach>();
			}
			return GetAllForTPs(listTreatPlans.Select(x => x.TreatPlanNum).Distinct().ToList());
		}

		///<summary>Gets all treatplanattaches with TreatPlanNum in listTpNums.</summary>
		public static List<TreatPlanAttach> GetAllForTPs(List<long> listTreatPlanNums) {
			if(listTreatPlanNums.Count==0) {
				return new List<TreatPlanAttach>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TreatPlanAttach>>(MethodBase.GetCurrentMethod(),listTreatPlanNums);
			}
			string command="SELECT * FROM treatplanattach WHERE TreatPlanNum IN ("+string.Join(",",listTreatPlanNums)+")";
			return Crud.TreatPlanAttachCrud.SelectMany(command);
		}

		///<summary></summary>
		public static List<TreatPlanAttach> GetAllForTreatPlan(long treatPlanNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TreatPlanAttach>>(MethodBase.GetCurrentMethod(),treatPlanNum);
			}
			string command="SELECT * FROM treatplanattach WHERE TreatPlanNum="+POut.Long(treatPlanNum);
			return Crud.TreatPlanAttachCrud.SelectMany(command);
		}

		///<summary></summary>
		public static void DeleteOrphaned() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.DeleteOrphaned");
			//Orphaned TreatPlanAttaches due to missing treatment plans
			string command="DELETE FROM treatplanattach WHERE TreatPlanNum NOT IN (SELECT TreatPlanNum FROM treatplan)";
			Db.NonQ(command);
			//Orphaned TreatPlanAttaches due to missing procedures or procedures that are no longer TP or TPi status.
			command="DELETE FROM treatplanattach WHERE ProcNum NOT IN (SELECT ProcNum FROM procedurelog "+
				"WHERE ProcStatus IN ("+string.Join(",",new[]{(int)ProcStat.TP,(int)ProcStat.TPi})+"))";
			Db.NonQ(command);
		}

		///<summary></summary>
		public static void Sync(List<TreatPlanAttach> listTreatPlanAttachesNew,long treatPlanNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listTreatPlanAttachesNew,treatPlanNum);
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.Sync");
			List<TreatPlanAttach> listTreatPlanAttachesDB=TreatPlanAttaches.GetAllForTreatPlan(treatPlanNum);
			Crud.TreatPlanAttachCrud.Sync(listTreatPlanAttachesNew,listTreatPlanAttachesDB);
		}

		///<summary></summary>
		public static void DeleteMany(List<TreatPlanAttach> listTreatPlanAttaches) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listTreatPlanAttaches);
				return;
			}
			TreatPlanCalls.CheckDirect("TreatPlanAttaches.DeleteMany");
			for(int i=0;i<listTreatPlanAttaches.Count;i++) {
				Crud.TreatPlanAttachCrud.Delete(listTreatPlanAttaches[i].TreatPlanAttachNum);
			}
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<TreatPlanAttach> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TreatPlanAttach>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM treatplanattach WHERE PatNum = "+POut.Long(patNum);
			return Crud.TreatPlanAttachCrud.SelectMany(command);
		}
		
		*/
	}
}