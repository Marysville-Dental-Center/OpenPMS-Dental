using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class RefAttaches{
		#region Get Methods
		///<summary>For one patient</summary>
		public static List<RefAttach> Refresh(long patNum) {
			Meth.NoCheckMiddleTierRole();
			return RefreshFiltered(patNum,true,0);
		}

		///<summary></summary>
		public static List<RefAttach> GetPatientData(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),patNum);
			}
			if(PatientRows.IsOn()) {//PLAIN-READS
				return patNum<=0 ? new List<RefAttach>() : Api.Rows.ApiRows.List(new Api.Rows.RefAttachFilter { PatNum=patNum }).OrderBy(x => x.ItemOrder).ThenBy(x => x.RefAttachNum).ToList();
			}
			string command="SELECT * FROM refattach "
				+"WHERE PatNum = "+POut.Long(patNum)+" "
				+"ORDER BY ItemOrder";
			return Crud.RefAttachCrud.SelectMany(command);
		}

		///<summary>Gets all RefAttaches and orders them by RefAttachNum.</summary>
		public static List<RefAttach> GetRefAttachesForApi(int limit,int offset,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),limit,offset,patNum);
			}
			string command="SELECT * FROM refattach ";
			if(patNum>0) {
				command+="WHERE PatNum="+POut.Long(patNum)+" ";
			}
			command+="ORDER BY RefAttachNum "
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.RefAttachCrud.SelectMany(command);
		}

		///<summary>For the ReferralsPatient window.  showAll is only used for the referred procs view.</summary>
		public static List<RefAttach> RefreshFiltered(long patNum,bool showAll,long procNum) {
			if(PatientRows.IsOn()) {//PLAIN-READS
				return patNum<=0 ? new List<RefAttach>() : Api.Rows.ApiRows.List(new Api.Rows.RefAttachFilter { PatNum=patNum })
					.FindAll(x => Referrals.GetFirstOrDefault(y => y.ReferralNum==x.ReferralNum)!=null && (procNum==0 || showAll || x.ProcNum==procNum)).OrderBy(x => x.ItemOrder).ThenBy(x => x.RefAttachNum).ToList();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),patNum,showAll,procNum);
			}
			//Inner join with referral table on ReferralNum to ignore invalid RefAttaches.  DBM removes these invalid rows anyway.
			string command="SELECT refattach.* FROM refattach "
				+"INNER JOIN referral ON refattach.ReferralNum=referral.ReferralNum "
				+"WHERE refattach.PatNum = "+POut.Long(patNum)+" ";
			if(procNum!=0) {//for procedure
				if(!showAll) {//hide regular referrals
					command+="AND refattach.ProcNum="+POut.Long(procNum)+" ";
				}
			}
			command+="ORDER BY refattach.ItemOrder";
			return Crud.RefAttachCrud.SelectMany(command);
		}
		
		///<summary>For FormReferralProckTrack.</summary>
		public static List<RefAttach> RefreshForReferralProcTrack(DateTime dateFrom,DateTime dateTo,bool complete,List<long> listClinicNums=null) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),dateFrom,dateTo,complete,listClinicNums);
			}
			//Inner join with referral table on ReferralNum to ignore invalid RefAttaches.  DBM removes these invalid rows anyway.
			string command="SELECT refattach.* FROM refattach "
				+"INNER JOIN referral ON refattach.ReferralNum=referral.ReferralNum "
				+"INNER JOIN procedurelog ON refattach.ProcNum=procedurelog.ProcNum "
				+"LEFT JOIN patient ON patient.PatNum=procedurelog.PatNum "
				+"WHERE refattach.RefDate>="+POut.Date(dateFrom)+" "
				+"AND refattach.RefDate<="+POut.Date(dateTo)+" "+Clinics.GetAndInClinics("patient.ClinicNum",listClinicNums);
			if(!complete) {
				command+="AND "+DbHelper.IsDateEmpty("refattach.DateProcComplete")+" ";
			}
			command+="ORDER BY refattach.RefDate,refattach.RefAttachNum";//the order of Procedures.GetReferred
			return Crud.RefAttachCrud.SelectMany(command);
		}

		///<summary>GetPats for both boxes of Edit Referral: patients referred to and from, a patient's name as often as they were. Through the OpenPMS API by name.</summary>
		public static (List<string> listTo,List<string> listFrom) GetPatsToAndFrom(long refNum) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				Dictionary<string,Api.RecordUsesUsesItem> dictUses=RecordUseReads.GetAll("Referral",refNum);
				return (RecordUseReads.ToNamesEachTime(RecordUseReads.GetPatients(dictUses,"ReferredTo")),RecordUseReads.ToNamesEachTime(RecordUseReads.GetPatients(dictUses,"ReferredFrom")));
			}
			return (GetPats(refNum,ReferralType.RefTo),GetPats(refNum,ReferralType.RefFrom));
		}

		///<summary>Returns a list of patient names that are attached to this referral. Used to display in the referral edit window.</summary>
		public static List<string> GetPats(long refNum,ReferralType refType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<string>>(MethodBase.GetCurrentMethod(),refNum,refType);
			}
			string command="SELECT "+DbHelper.NameLF("patient")+" "
				+"FROM patient,refattach,referral " 
				+"WHERE patient.PatNum=refattach.PatNum "
				+"AND refattach.ReferralNum=referral.ReferralNum "
				+"AND refattach.RefType="+POut.Int((int)refType)+" "
				+"AND referral.ReferralNum="+POut.Long(refNum);
			DataTable table=Db.GetTable(command);
			List<string> listStrings=new List<string>();
			for(int i=0;i<table.Rows.Count;i++){
				listStrings.Add(table.Rows[i][0].ToString());	
			}
			return listStrings;
		}

		/// <summary>Gets the referral number for this patient.  If multiple, it returns the first one.  If none, it returns 0.  Does not consider referred To.</summary>
		public static long GetReferralNum(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),patNum);
			}
			if(PatientRows.IsOn()) {//PLAIN-READS
				return patNum<=0 ? 0 : Api.Rows.ApiRows.List(new Api.Rows.RefAttachFilter { PatNum=patNum })
					.FindAll(x => x.RefType==ReferralType.RefFrom).OrderBy(x => x.ItemOrder).ThenBy(x => x.RefAttachNum).FirstOrDefault()?.ReferralNum??0;
			}
			string command="SELECT ReferralNum "
				+"FROM refattach " 
				+"WHERE refattach.PatNum ="+POut.Long(patNum)+" "
				+"AND refattach.RefType="+POut.Int((int)ReferralType.RefFrom)+" "
				+"ORDER BY ItemOrder ";
			command=DbHelper.LimitOrderBy(command,1);
			return PIn.Long(Db.GetScalar(command));
		}

		///<summary>Gets all RefAttaches for the patients in the list of PatNums.  Returns an empty list if no matches.</summary>
		public static List<RefAttach> GetRefAttaches(List<long> listPatNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),listPatNums);
			}
			if(listPatNums.Count==0) {
				return new List<RefAttach>();
			}
			//MySQL can handle duplicate values within the IN criteria more efficiently than removing them in a loop.
			List<long> uniqueNums=new List<long>();
			string command="SELECT * FROM refattach "
				+"WHERE refattach.PatNum IN ("+String.Join<long>(",",listPatNums)+")";
			return Crud.RefAttachCrud.SelectMany(command);
		}

		///<summary>Gets all the possible RefAttaches, for the patient, that are in the denominator of the summary of care measure.</summary>
		public static List<RefAttach> GetRefAttachesForSummaryOfCareForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RefAttach>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM refattach "
				+"WHERE PatNum = "+POut.Long(patNum)+" "
				+"AND RefType="+POut.Int((int)ReferralType.RefTo)+" "
				+"AND IsTransitionOfCare=1 AND ProvNum!=0 "
				+"ORDER BY ItemOrder";
			return Crud.RefAttachCrud.SelectMany(command);
		}

		///<summary>Gets one RefAttach from the database using the primary key. Returns null if not found.</summary>
		public static RefAttach GetOne(long refAttachNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<RefAttach>(MethodBase.GetCurrentMethod(),refAttachNum);
			}
			return Crud.RefAttachCrud.SelectOne(refAttachNum);
		}

		#endregion
	
		#region Insert
		///<summary></summary>
		public static long Insert(RefAttach attach) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				attach.RefAttachNum=Meth.GetLong(MethodBase.GetCurrentMethod(),attach);
				return attach.RefAttachNum;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: last on the patient's list, with its line in the Audit Trail
				return Api.PatientsArea.PatientCalls.Rows<RefAttach>().Insert(attach);
			}
			return Crud.RefAttachCrud.Insert(attach);
		}
		#endregion

		#region Update
		///<summary>Writes only the columns that differ from attachOld. False when none does.</summary>
		public static bool Update(RefAttach attach,RefAttach attachOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),attach,attachOld);
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return Api.PatientsArea.PatientCalls.Rows<RefAttach>().Update(attach,attachOld);
			}
			return Crud.RefAttachCrud.Update(attach,attachOld);
		}

		///<summary>The Audit Trail line of a referral added to a patient ("Referred To "); once the OpenPMS API adds it, the API writes the line.</summary>
		public static void MakeAddLogEntry(long patNum,string logText) {
			Meth.NoCheckMiddleTierRole();
			if(Api.PatientsArea.PatientCalls.IsDirect()) {
				SecurityLogs.MakeLogEntry(EnumPermType.RefAttachAdd,patNum,logText);
			}
		}

		///<summary>RULES-A: a user's change of a patient's referral, which needs Referral, Add to Patient, as adding one does, with its Audit Trail line.
		///False, with nothing written, without the permission. A save that changes nothing writes no line.</summary>
		public static bool UpdateAsUser(RefAttach attach,RefAttach attachOld) {
			Meth.NoCheckMiddleTierRole();
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd,suppressMessage:true)) {
				return false;
			}
			if(!Update(attach,attachOld) || !Api.PatientsArea.PatientCalls.IsDirect()) {//MA-ROUTE-PAT: the API writes the line
				return true;
			}
			string logText="Referral attachment edited for referral #"+attach.ReferralNum.ToString(CultureInfo.InvariantCulture);
			if(attach.ReferralNum!=attachOld.ReferralNum) {
				logText="Referral attachment changed from: '"+Referrals.GetNameFL(attachOld.ReferralNum)+"' to: '"+Referrals.GetNameFL(attach.ReferralNum)+"'";
			}
			SecurityLogs.MakeLogEntry(EnumPermType.RefAttachAdd,attach.PatNum,logText);
			return true;
		}

		///<summary>Up and Down in the list of a patient's referrals: the two trade places. Needs the permission of UpdateAsUser. Only the order is
		///written, with no Audit Trail line. procNumShown: the procedure whose referrals alone the list shows, 0 when it shows all of the patient's.</summary>
		public static bool SwapOrder(RefAttach attach,RefAttach attachOther,long procNumShown=0) {
			Meth.NoCheckMiddleTierRole();
			if(!Security.IsAuthorized(EnumPermType.RefAttachAdd,suppressMessage:true)) {
				return false;
			}
			RefAttach attachOld=attach.Copy();
			RefAttach attachOtherOld=attachOther.Copy();
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: one call for the two
				Api.PatientsArea.ReferralSaves.MoveAttach(attach.RefAttachNum,isUp:attachOther.ItemOrder<attach.ItemOrder,procNumShown);
				attach.ItemOrder=attachOtherOld.ItemOrder;
				attachOther.ItemOrder=attachOld.ItemOrder;
				return true;
			}
			attach.ItemOrder=attachOtherOld.ItemOrder;
			Update(attach,attachOld);
			attachOther.ItemOrder=attachOld.ItemOrder;
			Update(attachOther,attachOtherOld);
			return true;
		}
		#endregion

		#region Delete
		///<summary></summary>
		public static void Delete(RefAttach attach){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),attach);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: those after it move up one
				Api.PatientsArea.PatientCalls.Rows<RefAttach>().Delete(attach);
				return;
			}
			string command="UPDATE refattach SET ItemOrder=ItemOrder-1 WHERE PatNum="+POut.Long(attach.PatNum)
				+" AND ItemOrder > "+POut.Int(attach.ItemOrder);
			Db.NonQ(command);
			command= "DELETE FROM refattach "
				+"WHERE refattachnum = "+POut.Long(attach.RefAttachNum);
			Db.NonQ(command);
		}
		#endregion

		#region Misc Methods
		///<summary>The provider of a referral attachment: the one selected for Refer To, 0 for the other types (they have none) and when none is
		///selected. Never -1.</summary>
		public static long GetProvNumToStore(ReferralType referralType,long provNumSelected) {
			Meth.NoCheckMiddleTierRole();
			if(referralType!=ReferralType.RefTo || provNumSelected<0) {
				return 0;
			}
			return provNumSelected;
		}

		///<summary></summary>
		public static bool IsReferralAttached(long referralNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),referralNum);
			}
			string command="SELECT COUNT(*) FROM refattach WHERE ReferralNum = '"+POut.Long(referralNum)+"'";
			return (Db.GetCount(command)!="0");
		}
		#endregion
	}
}