using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDentalBusiness {
	public class RpOutstandingIns {

		///<summary>Called from FormRpOutstandingIns. Gets outstanding insurance claims. Requires all fields. provNumList may be empty (but will return null if isAllProv is false).  listClinicNums may be empty.  dateMin and dateMax will not be used if they are set to DateTime.MinValue() (01/01/0001).</summary>
		public static List<OutstandingInsClaim> GetOutInsClaims(List<long> listProvNums,DateTime dateFrom,DateTime dateTo,
			PreauthOptions preauthOption,List<long> listClinicNums,string carrierName,List<long> listUserNums, DateFilterBy dateFilterBy)
		{ 
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) { 
				return Meth.GetObject<List<OutstandingInsClaim>>(MethodBase.GetCurrentMethod(),listProvNums,dateFrom,
					dateTo,preauthOption,listClinicNums,carrierName,listUserNums,dateFilterBy);
			} 
			string command = @"
				SELECT carrier.CarrierName, 
				carrier.Phone carrierPhone, 
				claim.ClaimType, 
				claim.DateService, 
				claim.DateSent, 
				claim.DateSentOrig DateOrigSent, 
				claim.ClaimFee, 
				claim.ClaimNum, 
				claim.ClinicNum,
				insplan.GroupNum, 
				insplan.GroupName,
				inssub.SubscriberID SubID,"
				+DbHelper.NameLF("sub")+@" SubName, 
				sub.Birthdate SubDOB,				
				patient.FName PatFName, 
				patient.LName PatLName, 
				patient.MiddleI PatMiddleI, 
				claim.PatNum,
				patient.Birthdate PatDOB,
				definition.ItemValue DaysSuppressed,"
				+DbHelper.DtimeToDate("statusHistory.DateTimeEntry")+$@" DateLog,
				definition.DefNum CustomTrackingDefNum, 
				statusHistory.TrackingErrorDefNum ErrorCodeDefNum,
				COALESCE(
					(SELECT claimtracking.UserNum
					FROM claimtracking
					WHERE claimtracking.TrackingType='{POut.String(ClaimTrackingType.ClaimUser.ToString())}'
					AND claimtracking.ClaimNum=claim.ClaimNum
					AND claimtracking.DateTimeEntry=(
						SELECT MAX(cuser.DateTimeEntry) DateTimeEntry
						FROM claimtracking cuser
						WHERE cuser.ClaimNum=claim.ClaimNum
						AND cuser.TrackingType='{POut.String(ClaimTrackingType.ClaimUser.ToString())}'
					)
					GROUP BY claimtracking.ClaimNum
				),0) UserNum
				FROM claim
				LEFT JOIN insplan ON insplan.PlanNum=claim.PlanNum
				LEFT JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				//LEFT JOIN: a claim whose plan, subscription or patient is gone stays, with its money and without the name.
				+"LEFT JOIN definition ON definition.DefNum=claim.CustomTracking "
				+"LEFT JOIN claimtracking statusHistory ON statusHistory.ClaimNum=claim.ClaimNum "
					+"AND statusHistory.TrackingDefNum=definition.DefNum "
					+"AND statusHistory.DateTimeEntry=(SELECT MAX(ct.DateTimeEntry) FROM claimtracking ct WHERE ct.ClaimNum=claim.ClaimNum AND ct.TrackingDefNum!=0) "
					+"AND statusHistory.TrackingType='"+POut.String(ClaimTrackingType.StatusHistory.ToString())+"' "
				+"LEFT JOIN patient ON patient.PatNum=claim.PatNum "
				+"LEFT JOIN inssub ON claim.InsSubNum = inssub.InsSubNum "
				+"LEFT JOIN patient sub ON inssub.Subscriber = sub.PatNum "
				+"WHERE claim.ClaimStatus='S' ";
			if(dateFrom!=DateTime.MinValue) {
				if(dateFilterBy==DateFilterBy.DateSentOrig) {
					command+="AND claim.DateSentOrig >= "+POut.Date(dateFrom)+" ";
				}
				else if(dateFilterBy==DateFilterBy.DateSent) {
					command+="AND claim.DateSent >= "+POut.Date(dateFrom)+" ";
				}
				else {
					command+="AND claim.DateService >= "+POut.Date(dateFrom)+" ";
				}
			}
			if(dateTo!=DateTime.MinValue) {
				if(dateFilterBy==DateFilterBy.DateSentOrig) {
					command+="AND claim.DateSentOrig <= "+POut.Date(dateTo)+" ";
				}
				else if(dateFilterBy==DateFilterBy.DateSent) {
					command+="AND claim.DateSent <= "+POut.Date(dateTo)+" ";
				}
				else {
					command+="AND claim.DateService <= "+POut.Date(dateTo)+" ";
				}
			}
			if(listProvNums.Count>0) {
				command+="AND claim.ProvTreat IN ("+String.Join(",",listProvNums)+") ";
			}
			if(listClinicNums.Count>0) {
				command+=Clinics.GetAndInClinics("claim.ClinicNum",listClinicNums);
			}
			//Excluding Preauths Option
			if(preauthOption == PreauthOptions.ExcludingPreauths) {
				command+="AND claim.ClaimType!='Preauth' ";
			}
			//Only Preauths Option
			else if(preauthOption == PreauthOptions.OnlyPreauths) {
				command+="AND claim.ClaimType='Preauth' ";
			}
			if(carrierName.Trim()!="") {//without a text also the claims that have no carrier
				command+="AND carrier.CarrierName LIKE '%"+POut.String(carrierName.Trim())+"%' ";
			}
			if(listUserNums.Count>0) {
				command+="HAVING (UserNum IN ("+String.Join(",",listUserNums)+") ";
				if(listUserNums.Contains(0)) {
					//Selected users includes 'Unassigned' so we want to allow claims without associated claimTracking rows to show.
					command+=" OR UserNum IS NULL";
				}
				command+=") ";
			}
			command+="ORDER BY carrier.CarrierName,claim.DateService,patient.LName,patient.FName,claim.ClaimType";
			object[] parameters={command};
			Plugins.HookAddCode(null,"Claims.GetOutInsClaims_beforequeryrun",parameters);//Moved entire method from Claims.cs
			command=(string)parameters[0];
			DataTable table=Db.GetTable(command);
			List<OutstandingInsClaim> listOutstandingInsClaims = table.Rows.OfType<DataRow>().Select(x => new OutstandingInsClaim(x)).ToList();
			return listOutstandingInsClaims;
		}

		///<summary>RD-8: the list after claims of these patients were saved: each stays in its place with what it says now, and is gone when it isn't outstanding any more. One that is new stands
		///where the report would have it, by carrier and date of service.</summary>
		public static List<OutstandingInsClaim> ReplaceClaims(List<OutstandingInsClaim> listOutstandingInsClaims,List<long> listPatNums,List<OutstandingInsClaim> listOutstandingInsClaimsNow) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<long,OutstandingInsClaim> dictClaimsNow=listOutstandingInsClaimsNow.ToDictionary(x => x.ClaimNum);
			List<OutstandingInsClaim> listOutstandingInsClaimsNew=new List<OutstandingInsClaim>();
			foreach(OutstandingInsClaim outstandingInsClaim in listOutstandingInsClaims) {
				if(!listPatNums.Contains(outstandingInsClaim.PatNum)) {
					listOutstandingInsClaimsNew.Add(outstandingInsClaim);
				}
				else if(dictClaimsNow.Remove(outstandingInsClaim.ClaimNum,out OutstandingInsClaim outstandingInsClaimNow)) {
					listOutstandingInsClaimsNew.Add(outstandingInsClaimNow);
				}
			}
			foreach(OutstandingInsClaim outstandingInsClaim in listOutstandingInsClaimsNow.FindAll(x => dictClaimsNow.ContainsKey(x.ClaimNum))) {
				int index=listOutstandingInsClaimsNew.FindIndex(x => {
					int compare=string.Compare(x.CarrierName,outstandingInsClaim.CarrierName,StringComparison.OrdinalIgnoreCase);
					return compare>0 || compare==0 && x.DateService>outstandingInsClaim.DateService;
				});
				listOutstandingInsClaimsNew.Insert(index==-1 ? listOutstandingInsClaimsNew.Count : index,outstandingInsClaim);
			}
			return listOutstandingInsClaimsNew;
		}

		///<summary>Called from FormRpOutstandingIns. Calls RpOutstandingIns.ZeroClaim() on list of claims. 
		///Also recalculates all related secondary claims' estimates if ClaimPrimaryReceivedRecalcSecondary pref is on.</summary>
		public static void ZeroClaims(List<Claim> listClaims) {
			//CLAIMS-MOVE-3 (docs/specs/claims-move-program.md, section 4.7): with the claims area served by the OpenPMS API, zeroOutClaims does all of it.
			if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {
				OpenPmsDentalBusiness.Api.ApiClaims.ZeroOutClaims(listClaims.FindAll(x => x!=null).Select(x => x.ClaimNum).ToList());
				return;
			}
			for(int i=0;i<listClaims.Count;i++) {
				ZeroClaim(listClaims[i]);
			}
			if(!PrefC.GetBool(PrefName.ClaimPrimaryReceivedRecalcSecondary)) {
				return;
			}
			listClaims=listClaims.FindAll(x=>x.ClaimType!="PreAuth");//Open Dental 26.1: the next insurance after a claim of any ordinal
			Claims.CalculateAndUpdateSecondariesFromPrimaries(listClaims);
		}

		/// <summary>Only to be called in RpOutstandingIns.ZeroClaims(). Sets the claim as received today. For all claim procs associated with the claim, if they are 'Not Received' or 'Preauth' and they do not have a claim payment attached marks them as received. Also zeros the inspayamt,inspayest,and writeoff for those claimprocs.</summary>
		public static void ZeroClaim(Claim claim) {
			if(claim==null) {
				return;
			}
			//Invoke RefreshForClaims() instead of RefreshForClaim() so that Canadian labs are included.
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(new List<long>() { claim.ClaimNum });
			for(int i=0;i<listClaimProcs.Count;i++) {
				if(!listClaimProcs[i].Status.In(ClaimProcStatus.NotReceived,ClaimProcStatus.Preauth) || listClaimProcs[i].ClaimPaymentNum>0 || listClaimProcs[i].IsOverpay) {
					continue;
				}
				listClaimProcs[i].Status=ClaimProcStatus.Received;
				listClaimProcs[i].InsPayAmt=0;
				listClaimProcs[i].InsPayEst=0;
				listClaimProcs[i].WriteOff=0;
			}
			claim.ClaimStatus="R";
			claim.DateReceived=DateTime_.Today;
			//Synchronize the columns on the claim object that represent the totals of the claimproc columns we manipulated above.
			claim.InsPayAmt=listClaimProcs.Sum(x => x.InsPayAmt);
			claim.InsPayEst=listClaimProcs.Sum(x => x.InsPayEst);
			claim.WriteOff=listClaimProcs.Sum(x => x.WriteOff);
			Claims.Update(claim);
			ClaimProcs.UpdateMany(listClaimProcs);
			string logText=$"Claim on Date Entry: {claim.SecDateEntry.ToShortDateString()} and Date of Service: {claim.DateService.ToShortDateString()} has been zeroed out.";
			SecurityLogs.MakeLogEntry(EnumPermType.ClaimSentEdit,claim.PatNum,logText,claim.ClaimNum,claim.SecDateTEdit);
		}

		[Serializable]
		public class OutstandingInsClaim {
			public string CarrierName;
			public string CarrierPhone;
			public string ClaimType;
			public string PatFName;
			public string PatLName;
			public string PatMiddleI;
			public long PatNum;
			public DateTime DateService;
			public DateTime DateSent;
			public DateTime DateOrigSent;
			public decimal ClaimFee;
			public long ClaimNum;
			public long ClinicNum;
			public int DaysSuppressed;
			public DateTime DateLog;
			public long ErrorCodeDefNum;
			public long UserNum;
			public string GroupNum;
			public string GroupName;
			public string SubName;
			public DateTime SubDOB;
			public string SubID;
			public DateTime PatDOB; 
			public long CustomTrackingDefNum;
			public long CustomTrackingAssignedUser;
			///<summary>RD-8: the patient's name as a report's answer has it, in one piece; null when the claim was read from the database.</summary>
			public string PatName;
			///<summary>RD-8: the answer doesn't tell the birth date to this user. False when it was read from the database.</summary>
			public bool IsPatDOBMasked;
			///<summary>The same for the subscriber's.</summary>
			public bool IsSubDOBMasked;

			public OutstandingInsClaim() {//Required for serialization
			}

			///<summary>RD-8 (docs/port-notes/READS-REPORTS.md): a row of the report's answer. The service has left out what a tracking status hides, unless it was asked not to.</summary>
			public OutstandingInsClaim(ReportAnswerTable reportAnswerTable,ReportAnswerRow reportAnswerRow) {
				CarrierName=reportAnswerRow.GetText("Carrier");
				CarrierPhone=reportAnswerRow.GetText("CarrierPhone");
				ClaimType=reportAnswerRow.GetText("ClaimType");
				PatName=reportAnswerRow.GetText("Patient");
				PatNum=reportAnswerRow.GetNum("PatNum");
				PatDOB=reportAnswerRow.GetDate("PatientBirthdate");
				IsPatDOBMasked=reportAnswerTable.GetColumn("PatientBirthdate").IsMasked;
				DateService=reportAnswerRow.GetDate("DateService");
				DateSent=reportAnswerRow.GetDate("DateSent");
				DateOrigSent=reportAnswerRow.GetDate("DateSentOrig");
				ClaimFee=reportAnswerRow.GetMoney("Amount");
				ClaimNum=reportAnswerRow.GetNum("ClaimNum");
				ClinicNum=reportAnswerTable.HasColumn("ClinicNum") ? reportAnswerRow.GetNum("ClinicNum") : 0;
				DateLog=reportAnswerRow.GetDate("TrackingDate");
				ErrorCodeDefNum=reportAnswerRow.GetNum("TrackingErrorDefNum");
				GroupNum=reportAnswerRow.GetText("GroupNum");
				GroupName=reportAnswerRow.GetText("GroupName");
				SubName=reportAnswerRow.GetText("Subscriber");
				SubDOB=reportAnswerRow.GetDate("SubscriberBirthdate");
				IsSubDOBMasked=reportAnswerTable.GetColumn("SubscriberBirthdate").IsMasked;
				SubID=reportAnswerRow.GetText("SubscriberID");
				CustomTrackingDefNum=reportAnswerRow.GetNum("TrackingDefNum");
				UserNum=reportAnswerRow.GetNum("UserNum");
			}

			///<summary>Last name, first name and middle initial. Blank when the claim's patient is gone.</summary>
			public string GetPatName() {
				if(PatName==null && string.IsNullOrEmpty(PatLName+PatFName+PatMiddleI)) {
					return "";
				}
				return PatName??PatLName+", "+PatFName+" "+PatMiddleI;
			}

			public OutstandingInsClaim(DataRow rowCur) {
				CarrierName=rowCur["CarrierName"].ToString();
				CarrierPhone=rowCur["CarrierPhone"].ToString();
				ClaimType=rowCur["ClaimType"].ToString();
				PatFName=rowCur["PatFName"].ToString();
				PatLName=rowCur["PatLName"].ToString();
				PatMiddleI=rowCur["PatMiddleI"].ToString();
				PatNum=PIn.Long(rowCur["PatNum"].ToString());
				PatDOB=PIn.DateT(rowCur["PatDOB"].ToString());
				DateService=PIn.DateT(rowCur["DateService"].ToString());
				DateSent=PIn.DateT(rowCur["DateSent"].ToString());
				DateOrigSent=PIn.DateT(rowCur["DateOrigSent"].ToString());
				ClaimFee=PIn.Decimal(rowCur["ClaimFee"].ToString());
				ClaimNum=PIn.Long(rowCur["ClaimNum"].ToString());
				ClinicNum=PIn.Long(rowCur["ClinicNum"].ToString());
				DaysSuppressed=PIn.Int(rowCur["DaysSuppressed"].ToString());
				DateLog=PIn.DateT(rowCur["DateLog"].ToString());
				ErrorCodeDefNum=PIn.Long(rowCur["ErrorCodeDefNum"].ToString());
				GroupNum=PIn.String(rowCur["GroupNum"].ToString());
				GroupName=PIn.String(rowCur["GroupName"].ToString());
				SubName=PIn.String(rowCur["SubName"].ToString());
				SubDOB=PIn.DateT(rowCur["SubDOB"].ToString());
				SubID=PIn.String(rowCur["SubID"].ToString());
				CustomTrackingDefNum=PIn.Long(rowCur["CustomTrackingDefNum"].ToString());
				UserNum=PIn.Long(rowCur["UserNum"].ToString());
			}
		}

		public enum DateFilterBy {
			[Description("Date Sent")]
			DateSent,
			[Description("Date Sent Orig")]
			DateSentOrig,
			[Description("Date of Service")]
			DateService
		}

		public enum DateFilterTab {
			[Description("Days Old")]
			DaysOld,
			[Description("Date Range")]
			DateRange
		}

		public enum PreauthOptions {
			///<summary>0 - This will show preauths and normal claims</summary>
			[Description("Including Preauths")]
			IncludingPreauths,
			///<summary>1 - This will show normal claims only</summary>
			[Description("Excluding Preauths")]
			ExcludingPreauths,
			///<summary>2 - This will show preauths only</summary>
			[Description("Only Show Preauths")]
			OnlyPreauths,
		}

	}
}
