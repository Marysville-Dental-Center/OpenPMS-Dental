// READS-G10: the two lists of Insurance Claims (docs/port-notes/READS-RD6.md, part 2): the claims that wait to be sent, and what was sent and received.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace ApiTrialTests.Reads {
	public static class ClaimListReadTrials {
		private static readonly EtransType[] _arrayEtransTypes=new[] { EtransType.ClaimSent,EtransType.ClaimPrinted,EtransType.Claim_Ren,EtransType.StatusNotify_277,EtransType.TextReport,EtransType.ERA_835,
			EtransType.Ack_Interchange };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial("Insurance Claims") { Covers=new[] { "Claims.GetQueueList" },Operations=new[] { ApiOperations.GetClaimsToSend },Rights=new[] { EnumPermType.ClaimSend },
				Cases=x => new[] { new ReadCase("all",() => ToTable(Claims.GetQueueList(0,0,0).Where(OfUser<ClaimSendQueueItem>(x,y => y.ClaimNum))),() => ToTable(ClaimListReads.ReadToSend().ListItems)) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="ClaimNum" } } } } };
			yield return new ReadTrial("Insurance Claims' history") { Covers=new[] { "Etranss.RefreshHistory" },Operations=new[] { ApiOperations.GetClaimHistory },Rights=new[] { EnumPermType.ClaimSend },
				Cases=x => new[] { 7,365 }.Select(days => new ReadCase(days+" days",() => Cut(x,Etranss.RefreshHistory(DateTime.Today.AddDays(-days),DateTime.Today,_arrayEtransTypes.ToList())),
					() => ReadHistory(DateTime.Today.AddDays(-days),DateTime.Today)) {
					//Both sort by the time alone, and two transactions can have the same
					Rules=new ReadRules { Keys={ [ReadResult.NAME]="EtransNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } }) };
		}

		///<summary>As decided for the API (owner, 2026-12-27: "All" is the clinics that the user may use, and what has no clinic is everybody's): the direct answer has every clinic's.</summary>
		private static Func<T,bool> OfUser<T>(ReadData readData,Func<T,long> funcGetClaimNum) {
			List<long> listClinicNums=Clinics.GetClinicNumsOfAll(readData.User);
			if(listClinicNums.Count==0) {
				return x => true;
			}
			HashSet<long> hashSetClaimNumsOther=new HashSet<long>(readData.GetNums("SELECT ClaimNum FROM claim WHERE NOT "+Clinics.GetInClinics("claim.ClinicNum",listClinicNums)));
			return x => !hashSetClaimNumsOther.Contains(funcGetClaimNum(x));
		}

		private static DataTable Cut(ReadData readData,DataTable table) {
			Func<DataRow,bool> func=OfUser<DataRow>(readData,x => PIn.Long(x["ClaimNum"].ToString()));
			DataTable tableCut=table.Clone();
			foreach(DataRow row in table.Rows.Cast<DataRow>().Where(func)) {
				tableCut.ImportRow(row);
			}
			return tableCut;
		}

		///<summary>With all the older ones, as Show Older brings them.</summary>
		private static DataTable ReadHistory(DateTime dateFrom,DateTime dateTo) {
			ClaimHistoryList claimHistoryList=new ClaimHistoryList();
			claimHistoryList.Take(ClaimListReads.ReadHistory(new ClaimHistoryQuestion(dateFrom,dateTo,_arrayEtransTypes)));
			for(ClaimHistoryQuestion? question=claimHistoryList.GetQuestionOlder();question!=null;question=claimHistoryList.GetQuestionOlder()) {
				claimHistoryList.TakeOlder(ClaimListReads.ReadHistory(question));
			}
			return ClaimHistoryData.MakeTable(claimHistoryList.GetItems());
		}

		///<summary>Every member of the rows.</summary>
		private static DataTable ToTable(IEnumerable<ClaimSendQueueItem> listItems) {
			FieldInfo[] arrayFields=typeof(ClaimSendQueueItem).GetFields(BindingFlags.Instance|BindingFlags.Public);
			DataTable table=new DataTable();
			foreach(FieldInfo fieldInfo in arrayFields) {
				table.Columns.Add(fieldInfo.Name);
			}
			foreach(ClaimSendQueueItem claimSendQueueItem in listItems) {
				table.Rows.Add(arrayFields.Select(x => (object?)ReadResult.ToText(x.GetValue(claimSendQueueItem))).ToArray());
			}
			return table;
		}
	}
}
