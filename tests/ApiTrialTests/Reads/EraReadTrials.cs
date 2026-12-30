// READS-G10: the ERAs (docs/port-notes/READS-DEPOSITS.md, part 2): the list of them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using Etrans=OpenPmsDentalBusiness.Etrans;
using Etrans835=OpenPmsDentalBusiness.Etrans835;

namespace ApiTrialTests.Reads {
	public static class EraReadTrials {
		public const string LIST="Electronic EOBs - ERA 835s";
		public const string TRANSACTION="Edit Transaction, of a claim";

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(LIST) { Operations=new[] { ApiOperations.GetEraList },Rights=new[] { EnumPermType.InsPayCreate },Cases=GetLists };
			yield return new ReadTrial(TRANSACTION) { Operations=new[] { ApiOperations.GetEtransEdit },Rights=new[] { EnumPermType.ClaimView,EnumPermType.ClaimSend },Cases=GetTransactions };
		}

		///<summary>The newest of each kind that Insurance Claims' history opens: what Edit Transaction shows of it, the messages by their length and hash.</summary>
		private static IEnumerable<ReadCase> GetTransactions(ReadData readData) {
			foreach(EtransType etransType in new[] { EtransType.ClaimSent,EtransType.ClaimPrinted,EtransType.StatusNotify_277,EtransType.TextReport,EtransType.Ack_Interchange }) {
				foreach(long etransNum in readData.GetNums("SELECT EtransNum FROM etrans WHERE Etype="+POut.Int((int)etransType)+" ORDER BY EtransNum DESC LIMIT 10")) {
					yield return new ReadCase(etransType+" "+etransNum,() => ReadTransaction(etransNum),() => {
						EtransEditRead etransEditRead=EtransEditReads.Read(etransNum)??throw EtransEditReads.MakeGone();
						EtransEditClaim? claim=etransEditRead.Claim;
						return ToTable(etransEditRead.Etrans.Row,etransEditRead.Etrans.MessageText,etransEditRead.Ack?.Row,etransEditRead.Ack?.MessageText??"",
							claim==null ? etransEditRead.IsClaimGone ? RecordNameReader.GetClaimWhatGone(etransEditRead.Etrans.Row.ClaimNum) : ""
								: RecordNameReader.GetClaimWhat(claim.ClaimNum,claim.DateService?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,claim.CarrierName),etransEditRead.HasErasNotListed);
					});
				}
			}
		}

		private static DataTable ReadTransaction(long etransNum) {
			Etrans etrans=Etranss.GetEtrans(etransNum);
			string messageText=EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum);
			Etrans? etransAck=etrans.AckEtransNum>0 ? Etranss.GetEtrans(etrans.AckEtransNum) : null;
			return ToTable(etrans,messageText,etransAck,etransAck==null ? "" : EtransMessageTexts.GetMessageText(etransAck.EtransMessageTextNum),
				etrans.ClaimNum==0 ? "" : RecordNameReader.ReadClaimWhat(etrans.ClaimNum)??"",Etranss.HasErasNotListed(etrans,messageText));
		}

		private static DataTable ToTable(Etrans etrans,string messageText,Etrans? etransAck,string messageTextAck,string textClaim,bool hasErasNotListed) {
			string ToHash(string text) => text.Length+" "+Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
			DataTable table=new DataTable();
			table.Columns.Add("What");
			table.Columns.Add("Value");
			foreach((string name,Etrans? row,string text) in new[] { ("",etrans,messageText),("Ack ",etransAck,messageTextAck) }) {
				if(row==null) {
					continue;
				}
				table.Rows.Add(name+"EtransNum",row.EtransNum);
				table.Rows.Add(name+"DateTimeTrans",ReadResult.ToText(row.DateTimeTrans));
				table.Rows.Add(name+"Etype",row.Etype);
				table.Rows.Add(name+"Numbers",row.BatchNumber+" "+row.TransSetNum+" "+row.AckEtransNum);
				table.Rows.Add(name+"AckCode",row.AckCode);
				table.Rows.Add(name+"Note",row.Note);
				table.Rows.Add(name+"Message",ToHash(text));
			}
			table.Rows.Add("Claim",textClaim);
			table.Rows.Add("HasErasNotListed",hasErasNotListed);
			return table;
		}

		private static IEnumerable<ReadCase> GetLists(ReadData readData) {
			(string name,EraListFilter filter)[] arrayFilters={
				("a week",new EraListFilter { DateFrom=DateTime.Today.AddDays(-7) }),
				("a year, not finalized",new EraListFilter { DateFrom=DateTime.Today.AddYears(-1),ListStatuses={ X835Status.Unprocessed,X835Status.Partial,X835Status.NotFinalized } }),
				("a year, finalized",new EraListFilter { DateFrom=DateTime.Today.AddYears(-1),
					ListStatuses={ X835Status.Finalized,X835Status.FinalizedAllDetached,X835Status.FinalizedSomeDetached } }),
				("a year, 100.00 to 500.00",new EraListFilter { DateFrom=DateTime.Today.AddYears(-1),AmountFrom=100,AmountTo=500 }),
				("a year, dental carriers",new EraListFilter { DateFrom=DateTime.Today.AddYears(-1),CarrierName="dental" }),
				("a year, posted automatically",new EraListFilter { DateFrom=DateTime.Today.AddYears(-1),IsAutomatableOnly=true }) };
			foreach(long clinicNum in readData.GetClinicNums().Prepend(-1).Distinct()) {//-1: all
				foreach((string name,EraListFilter filter) in arrayFilters) {
					filter.DateTo=DateTime.Today;
					List<long>? listClinicNums=clinicNum==-1 ? null : new List<long> { clinicNum };
					yield return new ReadCase(name+(clinicNum==-1 ? "" : ", ClinicNum "+clinicNum),() => ToTable(ReadDirect(filter,listClinicNums)),() => {
						filter.ListClinicNums=listClinicNums;
						return ToTable(ReadAll(EraListQuestion.Of(filter,isReport:false)));
					}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="EtransNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//the program's own has none
				}
			}
		}

		private static EraData ReadDirect(EraListFilter filter,List<long>? listClinicNums) {
			return EtransL.GetEraDataFiltered(true,filter.ListStatuses,listClinicNums??new List<long>(),filter.AmountFrom?.ToString()??"",filter.AmountTo?.ToString()??"",filter.DateFrom,filter.DateTo,
				filter.CarrierName,filter.TransRefNum,filter.ControlId,filter.IsAutomatableOnly,listClinicNums==null);
		}

		private static EraData ReadAll(EraListQuestion question) {
			EraListRows Send(EraListQuestion questionNow) => new EraListRows(questionNow,SetupListCalls.Send<JsonObject>(questionNow.MakeCall()).Value!);
			EraListRows eraListRows=Send(question);
			while(eraListRows.IsOlderLeft) {
				EraListQuestion questionOlder=eraListRows.MakeQuestionForOlder();
				eraListRows.AddOlder(questionOlder,SetupListCalls.Send<JsonObject>(questionOlder.MakeCall()).Value!);
			}
			return eraListRows.Data;
		}

		///<summary>What the window shows of them.</summary>
		private static DataTable ToTable(EraData eraData) {
			DataTable table=new DataTable();
			foreach(string column in new[] { "EtransNum","DateTimeTrans","PatientName","PayerName","Status","InsPaid","ClinicNums","PaymentMethodCode","ControlId","TransRefNum","Note" }) {
				table.Columns.Add(column);
			}
			for(int i=0;i<eraData.ListEtrans.Count;i++) {
				Etrans etrans=eraData.ListEtrans[i];
				Etrans835 etrans835=eraData.ListEtrans835s[i];
				table.Rows.Add(etrans.EtransNum,ReadResult.ToText(etrans.DateTimeTrans),etrans835.PatientName,etrans835.PayerName,etrans835.Status,ReadResult.ToText(etrans835.InsPaid),
					string.Join(",",eraData.ListAttached.Where(x => x.EtransNum==etrans.EtransNum).Select(x => x.ClinicNum).Distinct().OrderBy(x => x)),etrans835.PaymentMethodCode,etrans835.ControlId,
					etrans835.TransRefNum,etrans.Note);
			}
			return table;
		}
	}
}
