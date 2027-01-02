using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class RxPats {
		///<summary>Returns a list of RxPats containing the passed in PatNum.</summary>
		public static List<RxPat> GetAllForPat(long patNum,RxTypes rxTypes=RxTypes.Rx) {
			Meth.NoCheckMiddleTierRole();
			return GetAllTypesForPat(patNum).FindAll(x => x.RxType==rxTypes);
		}

		///<summary>PARITY-WEB: the patient's prescriptions and the records of the looks into the monitoring service (RxType), in one question.</summary>
		public static List<RxPat> GetAllTypesForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxPat>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return ApiRows.List(new RxPatFilter { PatNum=patNum });
			}
			return Crud.RxPatCrud.SelectMany("SELECT * FROM rxpat WHERE PatNum="+POut.Long(patNum));
		}

		///<summary>Who looked last into the state's monitoring service, and when. listRxPats: GetAllTypesForPat.</summary>
		public static string GetLastLookText(List<RxPat> listRxPats) {
			Meth.NoCheckMiddleTierRole();
			RxPat rxPat=listRxPats.Where(x => x.RxType!=RxTypes.Rx).OrderByDescending(x => x.RxDate).ThenByDescending(x => x.RxNum).FirstOrDefault();
			if(rxPat==null) {
				return Lans.g("FormRxManage","Monitoring service: nobody has looked this patient up yet.");
			}
			string text=Lans.g("FormRxManage","Monitoring service: last looked up")+" "+rxPat.RxDate.ToShortDateString();
			string userName=rxPat.UserNum==0 ? "" : Userods.GetName(rxPat.UserNum);
			return text+(string.IsNullOrEmpty(userName) ? "" : " "+Lans.g("FormRxManage","by")+" "+userName)+".";
		}

		///<summary>Used in Ehr.  Excludes controlled substances.</summary>
		public static List<RxPat> GetPermissableForDateRange(long patNum,DateTime dateStart,DateTime dateStop) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxPat>>(MethodBase.GetCurrentMethod(),patNum,dateStart,dateStop);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-EHR, part 8
				return GetAllForPat(patNum).FindAll(x => !x.IsControlled && x.RxDate.Date>=dateStart.Date && x.RxDate.Date<=dateStop.Date);
			}
			string command="SELECT * FROM rxpat WHERE PatNum="+POut.Long(patNum)+" "
				+"AND RxDate >= "+POut.Date(dateStart)+" "
				+"AND RxDate <= "+POut.Date(dateStop)+" "
				+"AND IsControlled = 0 "
				+"AND RxType="+POut.Enum(RxTypes.Rx);
			return Crud.RxPatCrud.SelectMany(command);
		}

		///<summary></summary>
		public static RxPat GetRx(long rxNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RxPat>(MethodBase.GetCurrentMethod(),rxNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-CLINICAL
				return ApiRows.Get<RxPat>(rxNum);
			}
			return Crud.RxPatCrud.SelectOne(rxNum);
		}

		///<summary></summary>
		public static void Update(RxPat rxPat) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),rxPat);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				ApiRows.Update(rxPat);
				return;
			}
			Crud.RxPatCrud.Update(rxPat);
		}

		public static bool Update(RxPat rxPat,RxPat rxPatOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),rxPat,rxPatOld);
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				return ApiRows.Update(rxPat,rxPatOld);
			}
			return Crud.RxPatCrud.Update(rxPat,rxPatOld);
		}

		///<summary></summary>
		public static long Insert(RxPat rxPat) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				rxPat.RxNum=Meth.GetLong(MethodBase.GetCurrentMethod(),rxPat);
				return rxPat.RxNum;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				PrescriptionSaves.Insert(rxPat,rxDefNum:0);
				return rxPat.RxNum;
			}
			return Crud.RxPatCrud.Insert(rxPat);
		}

		///<summary></summary>
		public static void Delete(long rxNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),rxNum);
				return;
			}
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				HealthSaves.DeleteRow<RxPat>(rxNum);
				return;
			}
			Crud.RxPatCrud.Delete(rxNum);
		}

		public static List<long> GetChangedSinceRxNums(DateTime dateTChangedSince) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod(),dateTChangedSince);
			}
			string command="SELECT RxNum FROM rxpat WHERE DateTStamp > "+POut.DateT(dateTChangedSince)+" AND RxType="+POut.Enum(RxTypes.Rx);
			DataTable tableRxNums=Db.GetTable(command);
			List<long> listRxNums = new List<long>(tableRxNums.Rows.Count);
			for(int i=0;i<tableRxNums.Rows.Count;i++) {
				listRxNums.Add(PIn.Long(tableRxNums.Rows[i]["RxNum"].ToString()));
			}
			return listRxNums;
		}

		///<summary>Used along with GetChangedSinceRxNums</summary>
		public static List<RxPat> GetMultRxPats(List<long> listRxNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxPat>>(MethodBase.GetCurrentMethod(),listRxNums);
			}
			if(listRxNums.Count==0) {
				return new List<RxPat>();
			}
			string command="SELECT * FROM rxpat WHERE ";
			for(int i=0;i<listRxNums.Count;i++) {
				if(i>0) {
					command+="OR ";
				}
				command+="RxNum='"+listRxNums[i].ToString()+"' ";
			}
			return Crud.RxPatCrud.SelectMany(command);
		}

		///<summary>Used in FormRxSend to fill electronic queue.</summary>
		public static List<RxPat> GetQueue() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxPat>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM rxpat WHERE SendStatus=1 AND RxType="+POut.Enum(RxTypes.Rx);
			return Crud.RxPatCrud.SelectMany(command);
		}

		///<summary></summary>
		public static RxPat GetErxByIdForPat(string erxGuid,long patNum=0) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RxPat>(MethodBase.GetCurrentMethod(),erxGuid,patNum);
			}
			string command="SELECT * FROM rxpat WHERE ErxGuid='"+POut.String(erxGuid)+"' AND RxType="+POut.Enum(RxTypes.Rx);
			if(patNum!=0) {
				command+=" AND PatNum="+POut.Long(patNum);
			}
			List<RxPat> listRxPats=Crud.RxPatCrud.SelectMany(command);
			if(listRxPats.Count==0) {
				return null;
			}
			return listRxPats[0];
		}

		///<summary>Gets a list of rxpats optionally filtered for the API. Returns an empty list if not found.</summary>
		public static List<RxPat> GetRxPatsForApi(int limit,int offset,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxPat>>(MethodBase.GetCurrentMethod(),limit,offset,patNum);
			}
			string command="SELECT * FROM rxpat WHERE TRUE ";//so the rest can be AND. No date: a row of an earlier version can hold a zero date, which is before 0001-01-01
			if(patNum>0) {
				command+="AND PatNum="+POut.Long(patNum)+" ";
			}
			command+="ORDER BY RxNum "//Ensure order for limit and offset.
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.RxPatCrud.SelectMany(command);
		}

		///<summary>Zeros securitylog FKey column for rows that are using the matching rxNum as FKey and are related to RxPat.
		///Permtypes are generated from the AuditPerms property of the CrudTableAttribute within the RxPat table type.</summary>
		public static void ClearFkey(long rxNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),rxNum);
				return;
			}
			Crud.RxPatCrud.ClearFkey(rxNum);
		}

		///<summary>Zeros securitylog FKey column for rows that are using the matching rxNums as FKey and are related to RxPat.
		///Permtypes are generated from the AuditPerms property of the CrudTableAttribute within the RxPat table type.</summary>
		public static void ClearFkey(List<long> listRxNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listRxNums);
				return;
			}
			Crud.RxPatCrud.ClearFkey(listRxNums);
		}

		///<summary>Creates an RxPat when pdmp bridge is used and inserts it into RxPat</summary>
		public static void CreatePdmpAccessLog(Patient patient,Userod userod,Program program) {
			if(ClinicalCalls.IsRouted()) {//MA-ROUTE-CHART
				PrescriptionSaves.RecordPdmpAccess(patient.PatNum,program.ProgName==ProgramName.PDMP.ToString() ? RxTypes.LogicoyAccess : RxTypes.BambooAccess);
				return;
			}
			RxPat rxPat=new RxPat();
			rxPat.PatNum=patient.PatNum;
			rxPat.UserNum=userod.UserNum;
			rxPat.ProvNum=userod.ProvNum;
			rxPat.ClinicNum=0;
			if (PrefC.HasClinicsEnabled) {
				rxPat.ClinicNum=patient.ClinicNum;
			}
			rxPat.RxDate=DateTime.Today;
			if(program.ProgName==ProgramName.PDMP.ToString()) {
				rxPat.RxType=RxTypes.LogicoyAccess;
			}
			else {
				rxPat.RxType=RxTypes.BambooAccess;
			}
			Insert(rxPat);
		}

		///<summary>The program's own line about a new prescription. None through the OpenPMS API, whose save has one.</summary>
		public static void LogCreated(long patNum) {
			Meth.NoCheckMiddleTierRole();
			if(!Api.Clinical.ClinicalCalls.IsOn()) {
				SecurityLogs.MakeLogEntry(EnumPermType.RxCreate,patNum,"Created prescription.");
			}
		}

		///<summary>Returns true if RxPatNew differs from RxPatOld</summary>
		public static bool UpdateComparison(RxPat rxPatNew, RxPat rxPatOld) {
			Meth.NoCheckMiddleTierRole();
			if(rxPatNew==null && rxPatOld==null) {
				return false;
			}
			if(rxPatNew!=null && rxPatOld==null) {
				return true;
			}
			if(rxPatNew==null && rxPatOld!=null) {
				return true;
			}
			return Crud.RxPatCrud.UpdateComparison(rxPatNew,rxPatOld);
		}
	}

}













