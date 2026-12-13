// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the clearinghouse's part of the OpenPMS API's event stream. On the computer that
// retrieves claim reports, clearinghouse.report.available starts Get Reports for the OpenPMS API clearinghouse (one at a time, one more queued), with
// a catch-up on every connect and reset, and the claim report timer skips that clearinghouse while the stream is connected (it stays the fallback).
// Claims to Send and Clearinghouse Payers read again on their events, quietly: a failure is logged and the window keeps what it shows (its Refresh
// says why). Kept out of the windows so it is testable without one; the log gets types and numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	public static class OpenPmsApiClearinghouseEvents {
		public const string TypeReportAvailable="clearinghouse.report.available";
		public const string PatternDeliveries="clearinghouse.delivery.*";
		public const string PatternMailings="clearinghouse.mailing.*";
		public const string TypePayerUpdated="clearinghouse.payer.updated";

		///<summary>The claim report timer skips a clearinghouse only when it is the OpenPMS API's and the stream does its retrieval (connected, or a
		///retrieval it started still running); every other clearinghouse, and the API's while the stream is not connected, runs as before.</summary>
		public static bool IsSkippedByTimer(EclaimsCommBridge eclaimsCommBridge,bool isStreamConnected,bool isRetrievalBusy) {
			return eclaimsCommBridge==EclaimsCommBridge.OpenPmsApi && (isStreamConnected || isRetrievalBusy);
		}

		///<summary>The OpenPMS API clearinghouse the stream's retrievals use: the default dental clearinghouse when it is the API's, else the first
		///API one by number; null when none is set up. The API lists every report once, so one retrieval picks them all up.</summary>
		public static Clearinghouse? GetApiClearinghouse(List<Clearinghouse> listClearinghousesHq,long clearinghouseNumDefault) {
			return listClearinghousesHq.Where(x => x.CommBridge==EclaimsCommBridge.OpenPmsApi)
				.OrderBy(x => x.ClearinghouseNum==clearinghouseNumDefault ? 0 : 1)
				.ThenBy(x => x.ClearinghouseNum)
				.FirstOrDefault();
		}

		///<summary>The retrieval the stream starts: Get Reports for the OpenPMS API clearinghouse of clinicNum (its clinic's fields), as the timer runs
		///it but without the timer's interval. Returns "" or what failed (counts only), for the log.</summary>
		public static string RetrieveReports(long clinicNum,long userNum) {
			Clearinghouse? clearinghouseHq=GetApiClearinghouse(Clearinghouses.GetDeepCopy(),PrefC.GetLong(PrefName.ClearinghouseDefaultDent));
			if(clearinghouseHq==null) {
				return "";
			}
			Clearinghouse clearinghouseClin=Clearinghouses.OverrideFields(clearinghouseHq,clinicNum);
			return OpenPmsApiClearinghouse.RetrieveReports(OpenPmsApiClearinghouse.CreateClient(),clearinghouseClin,userNum);
		}

		///<summary>The retrieval's single flight: funcRetrieve (RetrieveReports in the program) runs on the thread pool, one at a time, one more queued
		///after it however many events come; what it returns goes to the log when it is not "".</summary>
		public static ApiEventRefresh<long,string> MakeRetrieval(Func<string> funcRetrieve,Action<string>? actionLog=null) {
			Action<string> actionLogUsed=actionLog??ApiLog.Write;
			return new ApiEventRefresh<long,string>("the report retrieval",x => funcRetrieve(),(x,message) => {
				if(message!="") {
					actionLogUsed("API-EVENTS: the report retrieval: "+message);
				}
			},null,actionLogUsed);
		}

		///<summary>Subscribes the retrieval: started by each clearinghouse.report.available, and once on every connect and reset (the catch-up).
		///</summary>
		public static ApiEventSubscription SubscribeRetrieval(ApiEventStream apiEventStream,ApiEventRefresh<long,string> apiEventRefresh) {
			return apiEventStream.Subscribe(TypeReportAvailable,x => apiEventRefresh.Request(0),() => apiEventRefresh.Request(0),null,isRereadOnConnect:true);
		}

		///<summary>Claims to Send's Held or Failed read again: null when the API failed (logged).</summary>
		public static List<HeldClaimRow>? ReadHeldRows(ClearinghouseApiClient clearinghouseApiClient,bool isFailed,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,string>> funcCarrierNames)
		{
			string state=isFailed ? ClearinghouseApiClient.StateFailed : ClearinghouseApiClient.StateHeld;
			List<ClearinghouseDelivery> listDeliveries;
			try {
				listDeliveries=clearinghouseApiClient.ListDeliveries(state);
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Claims to Send could not read the deliveries again: "+ex.GetType().Name);
				return null;
			}
			List<ClearinghousePayer>? listPayers=null;
			if(listDeliveries.Count>0) {//Held: Send by Fax; Failed: Retry by Fax (CH-RETRY)
				try {
					listPayers=clearinghouseApiClient.ListPayers();
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					ApiLog.Write("API-EVENTS: the payers could not be read; no claim offers fax: "+ex.GetType().Name);
				}
			}
			List<HeldClaimRow> listRows=OpenPmsApiClaimsToSend.GetRows(listDeliveries,funcPatientNames,funcCarrierNames);
			OpenPmsApiClaimsToSend.SetFax(listRows,listPayers);
			if(isFailed) {
				OpenPmsApiClaimDelivery.ReadSentAgain(clearinghouseApiClient,listRows);//CH-DELIVERY: a claim sent again since
			}
			return listRows;
		}

		///<summary>Claims to Send's To mail read again: null when the API failed (logged).</summary>
		public static List<MailingRow>? ReadMailingRows(ClearinghouseApiClient clearinghouseApiClient,long? clinicNum,
			Func<List<long>,Dictionary<long,string>> funcPatientNames,Func<List<long>,Dictionary<long,string>> funcCarrierNames)
		{
			List<ClearinghouseMailing> listMailings;
			try {
				listMailings=clearinghouseApiClient.ListMailings(clinicNum);
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Claims to Send could not read the mailings again: "+ex.GetType().Name);
				return null;
			}
			return OpenPmsApiClaimsToSend.GetMailingRows(listMailings,funcPatientNames,funcCarrierNames);
		}

		///<summary>Clearinghouse Payers read again: null when the API failed (logged).</summary>
		public static List<ClearinghousePayerRow>? ReadPayerRows(ClearinghouseApiClient clearinghouseApiClient,Func<long,string> funcCarrierName) {
			return ReadPayerRows(clearinghouseApiClient,funcCarrierName,null);
		}

		///<summary>Clearinghouse Payers read again with the window's search (PAYERS-ONE; q null: every payer): null when the API failed (logged).
		///</summary>
		public static List<ClearinghousePayerRow>? ReadPayerRows(ClearinghouseApiClient clearinghouseApiClient,Func<long,string> funcCarrierName,string? q) {
			List<ClearinghousePayer> listPayers;
			try {
				listPayers=clearinghouseApiClient.ListPayers(q,null);
			}
			catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
				ApiLog.Write("API-EVENTS: Clearinghouse Payers could not read the payers again: "+ex.GetType().Name);
				return null;
			}
			return OpenPmsApiClaimsToSend.GetPayerRows(listPayers,funcCarrierName);
		}

		///<summary>The rows to select again after a read: those whose key was selected before, by position in the new rows.</summary>
		public static List<int> GetIndicesToSelect<T>(List<T> listRows,ICollection<long> listKeysSelected,Func<T,long> funcKey) {
			List<int> listIndices=new List<int>();
			for(int i=0;i<listRows.Count;i++) {
				if(listKeysSelected.Contains(funcKey(listRows[i]))) {
					listIndices.Add(i);
				}
			}
			return listIndices;
		}
	}
}
