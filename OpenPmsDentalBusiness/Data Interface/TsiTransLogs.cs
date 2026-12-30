using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using CodeBase;
using OpenPmsDentalStorage;
using OpenPmsDentalStorage.Core;

namespace OpenPmsDentalBusiness{
	///<summary>What the window with the messages to Transworld is asked to show. An empty list is all.</summary>
	public class TsiTransLogFilter {
		public DateTime DateFrom;
		///<summary>Whole.</summary>
		public DateTime DateTo;
		public List<long> ListClinicNums=new List<long>();
		public List<long> ListPatNums=new List<long>();
		public List<string> ListClientIds=new List<string>();
		public List<TsiTransType> ListTsiTransTypes=new List<TsiTransType>();
		///<summary>Active, Suspended, Inactive: how the account is with the agency now.</summary>
		public List<string> ListAccountStatuses=new List<string>();

		///<summary>The places of the rows in listTsiTransLogs. funcGetClinicNum: the row's clinic, else its guarantor's.</summary>
		public List<int> GetIndexes(List<TsiTransLog> listTsiTransLogs,Func<TsiTransLog,long> funcGetClinicNum) {
			HashSet<long> hashSetSuspended=new HashSet<long>();
			HashSet<long> hashSetActive=new HashSet<long>();
			if(ListAccountStatuses.Count>0) {
				hashSetSuspended=TsiTransLogs.GetSuspendedGuarNums().ToHashSet();
				hashSetActive=Patients.GetListCollectionGuarNums().ToHashSet();
			}
			List<int> listIndexes=new List<int>();
			for(int i=0;i<listTsiTransLogs.Count;i++) {
				TsiTransLog tsiTransLog=listTsiTransLogs[i];
				if(tsiTransLog.TransDateTime.Date>DateTo.Date || tsiTransLog.TransDateTime.Date<DateFrom.Date
					|| (ListPatNums.Count>0 && !ListPatNums.Contains(tsiTransLog.PatNum))
					|| (ListClinicNums.Count>0 && !ListClinicNums.Contains(funcGetClinicNum(tsiTransLog)))
					|| (ListClientIds.Count>0 && !ListClientIds.Contains(tsiTransLog.ClientId))
					|| (ListTsiTransTypes.Count>0 && !ListTsiTransTypes.Contains(tsiTransLog.TransType)))
				{
					continue;
				}
				bool isActive=hashSetActive.Contains(tsiTransLog.PatNum);
				bool isSuspended=hashSetSuspended.Contains(tsiTransLog.PatNum);
				if(ListAccountStatuses.Count==0 || (isActive && ListAccountStatuses.Contains("Active")) || (isSuspended && ListAccountStatuses.Contains("Suspended"))
					|| (!isActive && !isSuspended && ListAccountStatuses.Contains("Inactive")))
				{
					listIndexes.Add(i);
				}
			}
			return listIndexes;
		}
	}

	///<summary></summary>
	public class TsiTransLogs{

	#region Get Methods

		///<summary>Returns all tsitranslogs for the patients in listPatNums.  Returns empty list if listPatNums is empty or null.</summary>
		public static List<TsiTransLog> SelectMany(List<long> listPatNums){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TsiTransLog>>(MethodBase.GetCurrentMethod(),listPatNums);
			}
			if(listPatNums==null || listPatNums.Count<1) {
				return new List<TsiTransLog>();
			}
			string command="SELECT * FROM tsitranslog "
				+"WHERE PatNum IN ("+string.Join(",",listPatNums.Select(x => POut.Long(x)))+")";
			return Crud.TsiTransLogCrud.SelectMany(command);
		}

		///<summary>Returns all tsitranslogs for all patients.  Used in FormTsiHistory only.</summary>
		public static List<TsiTransLog> GetAll(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<TsiTransLog>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM tsitranslog ORDER BY TransDateTime DESC,TsiTransLogNum";
			return Crud.TsiTransLogCrud.SelectMany(command);
		}

		///<summary>Returns a list of PatNums for guars who have a TsiTransLog with type SS (suspend) less than 50 days ago who don't have a TsiTransLog
		///with type CN (cancel), PF (paid in full), PT (paid in full, thank you), or PL (placement) with a more recent date, since this would change the
		///account status from suspended to either closed/canceled or if the more recent message had type PL (placement) back to active.</summary>
		public static List<long> GetSuspendedGuarNums() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<long>>(MethodBase.GetCurrentMethod());
			}
			List<int> listStatusTransTypes=new List<int>();
			listStatusTransTypes.Add((int)TsiTransType.SS);
			listStatusTransTypes.Add((int)TsiTransType.CN);
			listStatusTransTypes.Add((int)TsiTransType.RI);
			listStatusTransTypes.Add((int)TsiTransType.PF);
			listStatusTransTypes.Add((int)TsiTransType.PT);
			listStatusTransTypes.Add((int)TsiTransType.PL);
			string command="SELECT DISTINCT tsitranslog.PatNum "
				+"FROM tsitranslog "
				+"INNER JOIN ("
					+"SELECT PatNum,MAX(TransDateTime) transDateTime "
					+"FROM tsitranslog "
					+"WHERE TransType IN("+string.Join(",",listStatusTransTypes)+") "
					+"AND TransDateTime>"+POut.DateT(DateTime.Now.AddDays(-50))+" "
					+"GROUP BY PatNum"
				+") mostRecentTrans ON tsitranslog.PatNum=mostRecentTrans.PatNum "
					+"AND tsitranslog.TransDateTime=mostRecentTrans.transDateTime "
				+"WHERE tsitranslog.TransType="+(int)TsiTransType.SS;
			return Db.GetListLong(command);
		}

		public static bool IsGuarSuspended(long guarNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),guarNum);
			}
			List<int> listStatusTransTypes=new List<int>();
			listStatusTransTypes.Add((int)TsiTransType.SS);
			listStatusTransTypes.Add((int)TsiTransType.CN);
			listStatusTransTypes.Add((int)TsiTransType.RI);
			listStatusTransTypes.Add((int)TsiTransType.PF);
			listStatusTransTypes.Add((int)TsiTransType.PT);
			listStatusTransTypes.Add((int)TsiTransType.PL);
			string command="SELECT (CASE WHEN tsitranslog.TransType="+(int)TsiTransType.SS+" THEN 1 ELSE 0 END) isGuarSuspended "
				+"FROM tsitranslog "
				+"INNER JOIN ("
					+"SELECT PatNum,MAX(TransDateTime) transDateTime "
					+"FROM tsitranslog "
					+"WHERE PatNum="+POut.Long(guarNum)+" " 
					+"AND TransType IN("+string.Join(",",listStatusTransTypes)+") "
					+"AND TransDateTime>"+POut.DateT(DateTime.Now.AddDays(-50))+" "
					+"GROUP BY PatNum"
				+") mostRecentLog ON tsitranslog.PatNum=mostRecentLog.PatNum AND tsitranslog.TransDateTime=mostRecentLog.transDateTime";
			return PIn.Bool(Db.GetScalar(command));
		}

		#endregion Get Methods

		#region Insert

		public static long Insert(TsiTransLog tsiTransLog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				tsiTransLog.TsiTransLogNum=Meth.GetLong(MethodBase.GetCurrentMethod(),tsiTransLog);
				return tsiTransLog.TsiTransLogNum;
			}
			return Crud.TsiTransLogCrud.Insert(tsiTransLog);
		}

		public static void InsertMany(List<TsiTransLog> listTsiTransLogs) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listTsiTransLogs);
				return;
			}
			Crud.TsiTransLogCrud.InsertMany(listTsiTransLogs);
		}

		private static void InsertTsiLogsForAdjustment(long patGuar,Adjustment adjustment,string msgText,TsiTransType tsiTransType) {
			Meth.NoCheckMiddleTierRole();
			//insert tsitranslog for this transaction so the ODService won't send it to Transworld.  _isTsiAdj means Transworld received a payment on
			//behalf of this guar and took a percentage and send the rest to the office for the account.  This will result in a payment being entered
			//into the account, having been received from Transworld, and an adjustment to account for Transorld's cut.
			PatAging patAging=Patients.GetAgingListFromGuarNums(new List<long>() { patGuar }).FirstOrDefault();//should only ever be 1
			if(patAging==null) {
				return;
			}
			double offsetAmt=adjustment.AdjAmt-patAging.ListTsiLogs.FindAll(x => x.FKeyType==TsiFKeyType.Adjustment && x.FKey==adjustment.AdjNum).Sum(x => x.TransAmt);
			if(CompareDouble.IsZero(offsetAmt)) {
				return;
			}
			double balFromMsgs=GetBalFromMsgs(patAging);
			if(CompareDouble.IsZero(balFromMsgs)) {
				return;
			}
			TsiTransLog tsiTransLog=new TsiTransLog();
			tsiTransLog.PatNum=patAging.PatNum;
			tsiTransLog.UserNum=Security.CurUser.UserNum;
			tsiTransLog.TransType=tsiTransType;
			//tsiTransLog.TransDateTime=DateTime.Now;//set on insert, not editable by user
			//tsiTransLog.ServiceType=TsiServiceType.Accelerator;//only valid for placement msgs
			//tsiTransLog.ServiceCode=TsiServiceCode.Diplomatic;//only valid for placement msgs
			tsiTransLog.ClientId=patAging.ListTsiLogs.FirstOrDefault()?.ClientId??"";//can be blank, not used since this isn't really sent to Transworld
			tsiTransLog.TransAmt=offsetAmt;
			tsiTransLog.AccountBalance=balFromMsgs+offsetAmt;
			if(tsiTransType==TsiTransType.Excluded) {
				tsiTransLog.AccountBalance=balFromMsgs;
			}
			tsiTransLog.FKeyType=TsiFKeyType.Adjustment;
			tsiTransLog.FKey=adjustment.AdjNum;
			tsiTransLog.RawMsgText=msgText;
			//tsi.Translog.TransJson="";//only valid for placement msgs
			tsiTransLog.ClinicNum=0;
			if(PrefC.HasClinicsEnabled) {
				tsiTransLog.ClinicNum=patAging.ClinicNum;
			}
			Insert(tsiTransLog);
		}

		/// <summary>Inserts a TsiTransLog for the adjustment if necessary.</summary>
		public static void CheckAndInsertLogsIfAdjTypeExcluded(Adjustment adjustment,bool isFromTsi=false) {
			Meth.NoCheckMiddleTierRole();
			Program program=Programs.GetCur(ProgramName.Transworld);
			if(program==null || !program.Enabled) {
				return;
			}
			Patient patientGuar=Patients.GetGuarForPat(adjustment.PatNum);
			if(patientGuar==null || !IsTransworldEnabled(patientGuar.ClinicNum) || !Patients.IsGuarCollections(patientGuar.PatNum)) {
				return;
			}
			string msgText=GetTextNotSent(TsiTransType.None,TsiFKeyType.Adjustment);
			TsiTransType tsiTransType=TsiTransType.None;
			List<ProgramProperty> listProgramProperties=ProgramProperties
				.GetWhere(x => x.ProgramNum==program.ProgramNum 
					&& (x.PropertyDesc==ProgramProperties.PropertyDescs.TransWorld.SyncExcludePosAdjType
						|| x.PropertyDesc==ProgramProperties.PropertyDescs.TransWorld.SyncExcludeNegAdjType));
			//use guar's clinic if clinics are enabled and props for that clinic exist, otherwise use ClinicNum 0
			List<ProgramProperty> listProgramPropertiesForClinic=listProgramProperties.FindAll(x=>x.ClinicNum==patientGuar.ClinicNum);
			long clinicNum=0;
			if(PrefC.HasClinicsEnabled && listProgramPropertiesForClinic.Count>0){
				clinicNum=patientGuar.ClinicNum;
			}
			else{
				listProgramPropertiesForClinic=listProgramProperties.FindAll(x=>x.ClinicNum==0);
			}
			if(listProgramPropertiesForClinic.Count!=0//should always be props for ClinicNum 0
				 && listProgramPropertiesForClinic.Any(x => PIn.Long(x.PropertyValue,false)==adjustment.AdjType))
			{
				//If this adjustment is an excluded type, mark it excluded regardless of if the adjustment is from TSI.
				//This means if an adjustment is created for a Collections patient using the "No - this adjustment is the result
				//of a payment received from TSI" option and the adjustment is marked as an excluded type then the previous
				//decision will be effectively overridden to to behave as though the adjustment was applied by the office.
				msgText=GetTextNotSent(TsiTransType.Excluded,TsiFKeyType.Adjustment);
				tsiTransType=TsiTransType.Excluded;
			}
			else if(!isFromTsi) {
				return;//if this adjustment is not an excluded type and not from TSI, return
			}
			InsertTsiLogsForAdjustment(patientGuar.PatNum,adjustment,msgText,tsiTransType);
		}
		
		#endregion Insert

		#region Update

		///<summary></summary>
		public static void Update(TsiTransLog tsiTransLog,TsiTransLog tsiTransLogOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),tsiTransLog,tsiTransLogOld);
				return;
			}
			Crud.TsiTransLogCrud.Update(tsiTransLog,tsiTransLogOld);
		}

		#endregion Update

		#region Delete

		///<summary>Used by the OpenDentalService for aggregate logs that are pre-inserted to get a primary key so that messages aggregated will have
		///a FK pointing to the agg message and sending to TSI fails.  We need to delete the agg log so that we can try again later.</summary>
		public static void DeleteMany(List<long> listLogNums) {
			if(listLogNums.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listLogNums);
				return;
			}
			string command="DELETE FROM tsitranslog WHERE TsiTransLogNum IN("+string.Join(",",listLogNums)+")";
			Db.NonQ(command);
		}
		
		#endregion Delete

		#region Misc Methods
		///<summary>What stands in place of the message of a row that was kept from being sent.</summary>
		public static string GetTextNotSent(TsiTransType tsiTransType,TsiFKeyType tsiFKeyType) {
			Meth.NoCheckMiddleTierRole();
			if(tsiTransType==TsiTransType.Excluded) {
				return "Adjustment type is set to excluded type from transworld program properties.";
			}
			if(tsiTransType!=TsiTransType.None) {
				return "";
			}
			string text="This was not a message sent to Transworld.";
			if(tsiFKeyType==TsiFKeyType.Adjustment) {
				return text+"  This adjustment was entered due to a payment received from Transworld.";
			}
			return tsiFKeyType==TsiFKeyType.PaySplit ? text+"  This paysplit was entered due to a payment received from Transworld." : text;
		}

		
		/// <summary>Getting the balance from the messages from the patAging object using logs.</summary>
		public static double GetBalFromMsgs(PatAging patAging) {
			Meth.NoCheckMiddleTierRole();
			TsiTransLog tsiTransLog=patAging.ListTsiLogs.FirstOrDefault(x => x.TransType==TsiTransType.PL);
			if(tsiTransLog==null) {
				return 0;//should never happen, this is a collection guarantor so there must be a placement log
			}
			double balFromMsgs=tsiTransLog.AccountBalance
				+patAging.ListTsiLogs
					.Where(x => x.TransDateTime>tsiTransLog.TransDateTime
						&& !x.TransType.In(TsiTransType.PL,TsiTransType.RI,TsiTransType.SS,TsiTransType.CN,TsiTransType.Agg,TsiTransType.Excluded))
					.Sum(x => x.TransAmt);
			return balFromMsgs;
		}

		///<summary>Returns true if the guarantor has been sent to TSI and has not been canceled or paid in full.</summary>
		public static bool HasGuarBeenSentToTSI(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(patient==null || !IsTransworldEnabled(patient.ClinicNum)) {
				return false;
			}
			List<TsiTransType> listTsiTransTypes=new List<TsiTransType>();
			listTsiTransTypes.Add(TsiTransType.SS);
			listTsiTransTypes.Add(TsiTransType.CN);
			listTsiTransTypes.Add(TsiTransType.RI);
			listTsiTransTypes.Add(TsiTransType.PF);
			listTsiTransTypes.Add(TsiTransType.PT);
			listTsiTransTypes.Add(TsiTransType.PL);
			TsiTransLog tsiTransLogRecent=SelectMany(new List<long>(){ patient.Guarantor }).FindAll(x => listTsiTransTypes.Contains(x.TransType))
				.OrderBy(x => x.TransDateTime).LastOrDefault();
			if(tsiTransLogRecent==null) {
				return false;//Not being managed by TSI
			}
			//Check if the most recent log is of type SS, PL, or RI. 
			return tsiTransLogRecent.TransType.In(new[] { TsiTransType.SS,TsiTransType.PL,TsiTransType.RI });
		}

		///<summary>True when the clinic's Transworld program link has an SFTP address, a username and at least one service. OS-VENDOR
		///(docs/specs/od-service-jobs-api.md, section 5): the password is the OpenPMS API's credential and the connection test is the API's
		///(testSystemProgramLink), so neither is checked here.</summary>
		public static bool ValidateClinicSftpDetails(List<ProgramProperty> listProgramProperties) {
			Meth.NoCheckMiddleTierRole();
			if(listProgramProperties==null || listProgramProperties.Count==0) {
				return false;
			}
			string sftpAddress=listProgramProperties.Find(x => x.PropertyDesc=="SftpServerAddress")?.PropertyValue;
			string userName=listProgramProperties.Find(x => x.PropertyDesc=="SftpUsername")?.PropertyValue;
			if(string.IsNullOrWhiteSpace(sftpAddress) || string.IsNullOrWhiteSpace(userName)) {
				return false;
			}
			string[] stringArraySelectedServices=listProgramProperties.FirstOrDefault(x => x.PropertyDesc=="SelectedServices")
				?.PropertyValue
				?.Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries);
			if(stringArraySelectedServices.IsNullOrEmpty()) {//must have at least one service selected, i.e. Accelerator, Profit Recovery, and/or Collection
				return false;
			}
			return true;
		}

		public static bool IsTransworldEnabled(long clinicNum) {
			Meth.NoCheckMiddleTierRole();
			Program program=Programs.GetCur(ProgramName.Transworld);
			if(program==null || !program.Enabled) {
				return false;
			}
			List<ProgramProperty> listProgramProperties=ProgramProperties.GetForProgram(program.ProgramNum);
			if(listProgramProperties.Count==0) {
				return false;
			}
			List<ProgramProperty> listProgramPropertiesForClinic=listProgramProperties.FindAll(x=>x.ClinicNum==clinicNum);
			if(PrefC.HasClinicsEnabled && listProgramPropertiesForClinic.Count>0) {
				return TsiTransLogs.ValidateClinicSftpDetails(listProgramPropertiesForClinic);
			}
			listProgramPropertiesForClinic=listProgramProperties.FindAll(x=>x.ClinicNum==0);
			if(listProgramPropertiesForClinic.Count>0) {
				return TsiTransLogs.ValidateClinicSftpDetails(listProgramPropertiesForClinic);
			}
			return false;
		}

		//OS-VENDOR: SuspendGuar (the Account module's suspend message for a payment plan) moved to the OpenPMS API: updateTransworldAccountStatus, SS,
		//Source AccountModule.

		#endregion Misc Methods
	}

}