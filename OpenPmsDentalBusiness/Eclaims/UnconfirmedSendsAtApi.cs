// LEGACY-SEND, slice LS-5 (docs/specs/legacy-claims-sending.md, section 8.4): claims of which nobody knows whether they went out (UnconfirmedSends), when they went to the OpenPMS API as the
// connection. It is the clearinghouse staff would have to ask, and it can say by the batch's number whether it has the batch, so it is asked instead of them where it answers, and what it has is marked as sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using ApiClaim=OpenPmsDentalBusiness.Api.Claim;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>What is left to do with claims of which some may have gone out before (ClaimL.ConfirmUnconfirmed).</summary>
	public sealed class UnconfirmedAnswer {
		///<summary>False: staff do not send those that are left.</summary>
		public bool IsConfirmed=true;
		///<summary>Those staff were asked about, who are not asked about them again.</summary>
		public List<long> ListClaimNumsAsked=new List<long>();
		///<summary>Those that had gone out already and are marked as sent now: what follows a send follows here.</summary>
		public List<long> ListClaimNumsSent=new List<long>();
		///<summary>Those that had gone out already and could not be marked: not sent again.</summary>
		public List<long> ListClaimNumsNotMarked=new List<long>();
	}

	///<summary>What the OpenPMS API says of the claims in doubt that went to it. Claims of other connections are in none of the lists.</summary>
	public sealed class UnconfirmedSendsAtApi {
		///<summary>A try this young may still be on its way: that the API does not have the batch yet proves nothing.</summary>
		private static readonly TimeSpan _timeSpanTry=TimeSpan.FromMinutes(5);
		///<summary>How much earlier than the try the batch is looked for. Within 14 days no two batches have one number, so a day more only covers clocks and time zones that differ.</summary>
		private static readonly TimeSpan _timeSpanEarlier=TimeSpan.FromDays(1);
		private readonly List<(ClearinghouseBatch clearinghouseBatch,List<Etrans> listEtrans)> _listTaken=new List<(ClearinghouseBatch,List<Etrans>)>();
		///<summary>The API has the batch and did not reject it: they went, and are not sent again.</summary>
		public List<long> ListClaimNumsTaken { get; }=new List<long>();
		///<summary>The API does not have the batch, or rejected it as a whole: nothing of it went, so there is no question.</summary>
		public List<long> ListClaimNumsNotTaken { get; }=new List<long>();
		///<summary>The API could not say: staff are asked, once.</summary>
		public List<long> ListClaimNumsNotKnown { get; }=new List<long>();
		public const string MessageTaken="These claims went out already: the OpenPMS API has them. They are marked as sent now and were not sent again:";
		public const string MessageNotMarked="These claims went out already: the OpenPMS API has them. They were not sent again, but they could not be marked as sent. Open each claim and set Claim Status to Sent:";

		///<summary>Those of the claims whose newest transaction is a doubt about a batch to the OpenPMS API.</summary>
		public static List<Etrans> GetDoubts(List<Etrans> listHistory,Func<long,EclaimsCommBridge?> funcCommBridge) {
			return listHistory.Where(x => x.ClaimNum>0).GroupBy(x => x.ClaimNum).Select(x => x.OrderBy(y => y.DateTimeTrans).ThenBy(y => y.EtransNum).Last())
				.Where(x => (x.Note??"").StartsWith(UnconfirmedSends.NoteStart,StringComparison.Ordinal) && funcCommBridge(x.ClearingHouseNum)==EclaimsCommBridge.OpenPmsApi).ToList();
		}

		///<summary>Asks for each batch once. Not on the window's thread. Never throws for the API's failures. dateTimeNow: the database's time, as the transactions'.</summary>
		public static UnconfirmedSendsAtApi Read(ClearinghouseApiClient clearinghouseApiClient,List<Etrans> listEtransDoubts,DateTime dateTimeNow) {
			UnconfirmedSendsAtApi unconfirmedSendsAtApi=new UnconfirmedSendsAtApi();
			bool isAnswering=true;
			foreach(IGrouping<(long,int),Etrans> grouping in listEtransDoubts.GroupBy(x => (x.ClearingHouseNum,x.BatchNumber))) {
				Etrans etransFirst=grouping.OrderBy(x => x.DateTimeTrans).First();
				List<long> listClaimNums=grouping.Select(x => x.ClaimNum).ToList();
				bool isNumbered=etransFirst.BatchNumber!=0 && etransFirst.DateTimeTrans.Year>1880;
				ClearinghouseBatch? clearinghouseBatch=null;
				try {
					if(isAnswering && isNumbered) {
						clearinghouseBatch=clearinghouseApiClient.GetBatchTaken(etransFirst.BatchNumber,etransFirst.ClaimNum,PracticeClock.ToApiOrByThisComputer(etransFirst.DateTimeTrans)!.Value-_timeSpanEarlier);
					}
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					ApiLog.Write("LEGACY-SEND: whether the OpenPMS API has a batch in doubt was not read: "+ex.GetType().Name);
					isAnswering=false;
				}
				if(!isAnswering || !isNumbered || (clearinghouseBatch==null && dateTimeNow-grouping.Max(x => x.DateTimeTrans)<_timeSpanTry)) {
					unconfirmedSendsAtApi.ListClaimNumsNotKnown.AddRange(listClaimNums);
				}
				else if(clearinghouseBatch==null || clearinghouseBatch.AckCode=="Rejected") {
					unconfirmedSendsAtApi.ListClaimNumsNotTaken.AddRange(listClaimNums);
				}
				else {
					unconfirmedSendsAtApi.AddTaken(clearinghouseBatch,grouping.ToList());
				}
			}
			return unconfirmedSendsAtApi;
		}

		internal void AddTaken(ClearinghouseBatch clearinghouseBatch,List<Etrans> listEtrans) {
			_listTaken.Add((clearinghouseBatch,listEtrans));
			ListClaimNumsTaken.AddRange(listEtrans.Select(x => x.ClaimNum));
		}

		///<summary>Marks the claims the API has as sent, as their send would have: on the day they went, with their transaction, and the acknowledgment filed (funcGetAck by its report's number, null
		///when it comes another way; actionAckFiled then). Also the other claims of the same batch. isKeptByApi: the API keeps the claims now, and marks them. Returns those that could not be marked.
		///</summary>
		public List<long> MarkSent(bool isKeptByApi,Func<long,string?> funcGetAck,Action<long> actionAckFiled) {
			List<long> listClaimNumsNotMarked=new List<long>();
			foreach((ClearinghouseBatch clearinghouseBatch,List<Etrans> listEtrans) in _listTaken) {
				if(isKeptByApi) {
					listClaimNumsNotMarked.AddRange(listEtrans.Where(x => !MarkSentByApi(x)).Select(x => x.ClaimNum));
					continue;
				}
				long clearinghouseNum=listEtrans[0].ClearingHouseNum;
				List<Etrans> listEtransBatch=GetDoubts(OpenPmsApiClaimDelivery.GetHistoryForClaims(clearinghouseBatch.Claims.Select(x => x.ClaimNum??0).Concat(listEtrans.Select(x => x.ClaimNum)).ToList()),
					x => x==clearinghouseNum ? EclaimsCommBridge.OpenPmsApi : (EclaimsCommBridge?)null).FindAll(x => x.BatchNumber==listEtrans[0].BatchNumber);
				foreach(Etrans etrans in listEtransBatch) {
					Claim? claim=Claims.GetClaim(etrans.ClaimNum);
					if(claim!=null && (claim.ClaimStatus=="W" || claim.ClaimStatus=="P")) {
						Claims.SetClaimSentForApi(claim.ClaimNum,etrans.DateTimeTrans.Date,etrans.DateTimeTrans.Date);
					}
					etrans.Note="";//after the claim: stopped in between, it is asked about again and not simply sent
					Etranss.Update(etrans);
				}
				ApiLog.Write("LEGACY-SEND: batch "+clearinghouseBatch.BatchNum.ToString(CultureInfo.InvariantCulture)+" at the OpenPMS API: "+listEtransBatch.Count.ToString(CultureInfo.InvariantCulture)
					+" claims in doubt are marked as sent.");
				if(clearinghouseBatch.AckReportNum==null || listEtransBatch.All(x => !string.IsNullOrEmpty(x.AckCode))) {
					continue;
				}
				try {
					string? ack=funcGetAck(clearinghouseBatch.AckReportNum.Value);
					if(ack!=null) {
						Etranss.ProcessIncomingReport(DateTime.Now,clearinghouseNum,ack,Security.CurUser.UserNum);
						actionAckFiled(clearinghouseBatch.AckReportNum.Value);
					}
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {//Get Reports brings it
					ApiLog.Write("LEGACY-SEND: the acknowledgment of a batch that was in doubt was not read: "+ex.GetType().Name);
				}
			}
			return listClaimNumsNotMarked;
		}

		///<summary>MarkSent with the OpenPMS API's reports. With ReportImport served the API files the acknowledgment itself.</summary>
		public List<long> MarkSent(ClearinghouseApiClient clearinghouseApiClient,bool isKeptByApi) {
			return MarkSent(isKeptByApi,x => clearinghouseApiClient.IsReportImportServed() ? null : clearinghouseApiClient.GetReportX12(x),x => clearinghouseApiClient.AcknowledgeReport(x,0));
		}

		///<summary>The API may ask about the next insurance's claims, for a claim it then receives as no payment. Nobody is asked here, as nobody is when the API keeps no claims (SetClaimSentForApi
		///asks nothing and changes no other claim): the claims of the next insurance stay as they are, unless the practice's setting forces them to wait to be sent (GetCancelAnswer). Without an
		///answer the claim would not be marked as sent, and it would be sent again.</summary>
		private static bool MarkSentByApi(Etrans etrans) {
			try {
				ApiResponse<ApiClaim> apiResponseClaim=ApiClaims.GetClaimRead(etrans.ClaimNum);
				if(apiResponseClaim.Value?.ClaimStatus!="W" && apiResponseClaim.Value?.ClaimStatus!="P") {
					return true;//somebody marked it as sent, or received it, meanwhile
				}
				string dateSent=etrans.DateTimeTrans.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
				JsonObject jsonObjectClaim=new JsonObject { ["ClaimStatus"]="S",["DateSent"]=dateSent };
				if(apiResponseClaim.Value.DateSentOrig==null) {
					jsonObjectClaim["DateSentOrig"]=dateSent;//its first send
				}
				return ApiClaims.SaveClaimEditAnswered(etrans.ClaimNum,new JsonObject { ["Claim"]=jsonObjectClaim },
					x => ClaimsNextInsurance.IsNextInsuranceQuestion(x) ? ClaimsNextInsurance.GetCancelAnswer(x) : null,eTagRead:apiResponseClaim.ETag)!=null;
			}
			catch(ApiException ex) {
				ApiLog.Write("LEGACY-SEND: claim "+etrans.ClaimNum.ToString(CultureInfo.InvariantCulture)+" that was in doubt was not marked as sent: "+ex.ToLogLine());
				return false;
			}
		}
	}
}
