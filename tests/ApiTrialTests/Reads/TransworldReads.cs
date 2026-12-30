// READS-G10: the messages to the collection agency Transworld (docs/port-notes/READS-RECALLS.md, section 8): the window's list by each filter, and a message of each kind.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.PatientLists;
using DbPatient=OpenPmsDentalBusiness.Patient;

namespace ApiTrialTests.Reads {
	public static class TransworldReads {
		private static readonly EnumPermType[] _arrayRights={ EnumPermType.Billing };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Messages to the collection agency") { Operations=new[] { ApiOperations.ListTransworldHistory },Rights=_arrayRights,Cases=GetCases };
			yield return new ReadTrial("A message to the collection agency") { Operations=new[] { ApiOperations.GetTransworldMessage },Rights=_arrayRights,
				Cases=x => x.GetNums("SELECT MIN(TsiTransLogNum) FROM tsitranslog"+(x.User.ClinicIsRestricted ? " WHERE ClinicNum IN ("+string.Join(",",x.GetClinicNums().Append(0).Distinct())+")" : "")
					+" GROUP BY TransType ORDER BY TransType").DefaultIfEmpty(0).Where(y => y>0).Select(y => new ReadCase("TsiTransLogNum "+y,
					() => HideAll(MessageTextShown.GetPlacementShown(GetLogs().Find(z => z.TsiTransLogNum==y)!.RawMsgText)),() => HideAll(TransworldHistoryReads.GetMessage(GetLogs().Find(z => z.TsiTransLogNum==y)!)))) };
		}

		private static List<TsiTransLog> GetLogs() => TsiTransLogs.GetAll();

		///<summary>The API's mask doesn't tell the last four digits, the program's does.</summary>
		private static string HideAll(string message) {
			return string.Join("|",message.Split('|').Select(x => x.StartsWith("xxxx",StringComparison.Ordinal) ? "x" : x));
		}

		private static IEnumerable<ReadCase> GetCases(ReadData readData) {
			DateTime dateTo=readData.Now.Date;
			DateTime dateFrom=readData.GetDates("SELECT MIN(TransDateTime) FROM tsitranslog HAVING MIN(TransDateTime) IS NOT NULL").DefaultIfEmpty(dateTo).First().Date;
			List<long>? listClinicNumsAll=PrefC.HasClinicsEnabled && readData.User.ClinicIsRestricted ? Clinics.GetClinicNumsOfAll(readData.User) : null;
			ReadCase Make(string name,DateTime? dateFirst=null,List<long>? listClinicNums=null,long patNumFamily=0,string clientId="",TsiTransType? tsiTransType=null,string accountStatus="") {
				List<long>? listClinicNumsShown=listClinicNums??listClinicNumsAll;
				List<string> listClientIds=clientId=="" ? new List<string>() : new List<string> { clientId };
				List<TsiTransType> listTsiTransTypes=tsiTransType==null ? new List<TsiTransType>() : new List<TsiTransType> { tsiTransType.Value };
				List<string> listAccountStatuses=accountStatus=="" ? new List<string>() : new List<string> { accountStatus };
				return new ReadCase(name,() => {
					List<TsiTransLog> listTsiTransLogs=GetLogs();
					List<DbPatient> listPatients=Patients.GetLimForPats(listTsiTransLogs.Select(x => x.PatNum).Distinct().ToList(),doIncludeClinicNum:true);
					long GetClinicNum(TsiTransLog tsiTransLog) => tsiTransLog.ClinicNum>0 || !PrefC.HasClinicsEnabled ? tsiTransLog.ClinicNum : listPatients.Find(x => x.PatNum==tsiTransLog.PatNum)?.ClinicNum??0;
					TsiTransLogFilter tsiTransLogFilter=new TsiTransLogFilter { DateFrom=dateFirst??dateFrom,DateTo=dateTo,ListClinicNums=listClinicNumsShown??new List<long>(),ListClientIds=listClientIds,
						ListTsiTransTypes=listTsiTransTypes,ListAccountStatuses=listAccountStatuses,
						ListPatNums=patNumFamily==0 ? new List<long>() : Patients.GetFamily(patNumFamily).ListPats.Select(x => x.PatNum).ToList() };
					return Show(tsiTransLogFilter.GetIndexes(listTsiTransLogs,GetClinicNum).Select(x => listTsiTransLogs[x]),x => listPatients.Find(y => y.PatNum==x)?.GetNameLF()??"",GetClinicNum);
				},() => {
					TransworldHistoryData transworldHistoryData=new TransworldHistoryData(InsuranceLists.ReadNow(TransworldHistoryReads.Ask(dateFirst??dateFrom,dateTo,listClinicNumsShown,patNumFamily,listClientIds,
						listTsiTransTypes,listAccountStatuses)));
					return Show(transworldHistoryData.ListTsiTransLogs,transworldHistoryData.GetName,x => x.ClinicNum);
				}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="TsiTransLogNum" },OrderColumns={ [ReadResult.NAME]="TransDateTime" } } };
			}
			yield return Make("all, from "+dateFrom.ToString("yyyy-MM-dd"));
			yield return Make("the last 30 days",dateFirst:dateTo.AddDays(-30));
			foreach(string accountStatus in new[] { "Active","Suspended","Inactive" }) {
				yield return Make(accountStatus,accountStatus:accountStatus);
			}
			foreach(long tsiTransType in readData.GetNums("SELECT TransType FROM tsitranslog GROUP BY TransType ORDER BY TransType")) {
				yield return Make(((TsiTransType)tsiTransType).ToString(),tsiTransType:(TsiTransType)tsiTransType);
			}
			foreach(long patNum in readData.GetNums("SELECT PatNum FROM tsitranslog WHERE PatNum IN(SELECT PatNum FROM patient) GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2")) {
				yield return Make("the family of PatNum "+patNum,patNumFamily:patNum);
			}
			if(PrefC.HasClinicsEnabled) {
				foreach(long clinicNum in readData.GetClinicNums().Where(x => x!=0).Take(2).Append(0)) {
					yield return Make("ClinicNum "+clinicNum,listClinicNums:new List<long> { clinicNum });
				}
			}
		}

		private static DataTable Show(IEnumerable<TsiTransLog> enumerableTsiTransLogs,Func<long,string> funcGetName,Func<TsiTransLog,long> funcGetClinicNum) {
			DataTable table=new DataTable();
			foreach(string name in new[] { "TsiTransLogNum","PatNum","Name","ClinicNum","UserNum","TransType","TransDateTime","ServiceType","ServiceCode","ClientId","TransAmt","AccountBalance","FKeyType","AggTransLogNum" }) {
				table.Columns.Add(name);
			}
			foreach(TsiTransLog tsiTransLog in enumerableTsiTransLogs) {
				table.Rows.Add(tsiTransLog.TsiTransLogNum,tsiTransLog.PatNum,funcGetName(tsiTransLog.PatNum),funcGetClinicNum(tsiTransLog),tsiTransLog.UserNum,tsiTransLog.TransType,tsiTransLog.TransDateTime,tsiTransLog.ServiceType,
					tsiTransLog.ServiceCode,tsiTransLog.ClientId,tsiTransLog.TransAmt.ToString("n2"),tsiTransLog.AccountBalance.ToString("n2"),tsiTransLog.FKeyType,tsiTransLog.AggTransLogNum);
			}
			return table;
		}
	}
}
