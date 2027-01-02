// LEGACY-SEND, slice LS-4 (docs/specs/legacy-claims-sending.md, sections 6.1 to 6.5): the OpenPMS API's part of the program's sends in memory, for the tests of every stop: the states and what each takes, the
// key of a begin, the time after which nobody knows, a person's word. Written from the specification (beginLegacyClaimSend, finishLegacyClaimSend, settleLegacyClaimSend) and compared with the service's
// own table. Synthetic numbers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Eclaims;

namespace Shared.Tests {
	///<summary>The program or the computer stops here. Nothing in the program catches it, so nothing after it runs, but for what the system itself does: open files are let go of.</summary>
	public sealed class ProgramStopsException:OutOfMemoryException {
	}

	///<summary>Clocks that only the test moves: the wall clock, and the one that only counts.</summary>
	public sealed class ClockForTests:TimeProvider {
		private DateTimeOffset _dateTimeNow=DateTimeOffset.UtcNow;
		private long _timestamp=1;

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp() {
			return _timestamp;
		}

		///<summary>Moves one of the two alone: somebody set the clock, or one of them stood still while the computer slept.</summary>
		public void Jump(TimeSpan timeSpanWall,TimeSpan timeSpanCounted) {
			_dateTimeNow+=timeSpanWall;
			_timestamp+=timeSpanCounted.Ticks;
		}

		public override DateTimeOffset GetUtcNow() {
			return _dateTimeNow;
		}

		public void Advance(TimeSpan timeSpan) {
			_dateTimeNow+=timeSpan;
			_timestamp+=timeSpan.Ticks;
		}
	}

	public sealed class FakeLegacySendApi:ILegacySendApi {
		public sealed class Send {
			public string Key="";
			public BeginLegacyClaimSendRequest Request=new BeginLegacyClaimSendRequest();
			public LegacyClaimSend Answer=new LegacyClaimSend();
			public List<FinishLegacyClaimSendRequest> ListFinishes=new List<FinishLegacyClaimSendRequest>();
		}

		private readonly TimeProvider _timeProvider;
		public readonly List<Send> ListSends=new List<Send>();
		///<summary>What the claim's status is in the practice's database: S once it went.</summary>
		public readonly HashSet<long> HashSetSent=new HashSet<long>();
		public long UserNum=7;
		public int BatchNumLast=40;
		public TimeSpan TimeSpanExpected=TimeSpan.FromMinutes(15);
		///<summary>Run as a call comes in, before anything is done; and once it is done, before it is answered. Either may throw: a stop, a lost answer, a refusal.</summary>
		public Action<string>? ActionBefore;
		public Action<string>? ActionAfter;
		public List<long> ListNextInsuranceClaimNums=new List<long>();
		public int CountCalls;
		///<summary>It knows Canada's rules (the feature ClaimsCanada): a begin answers the numbers of the message, from SequenceNumberFirst on.</summary>
		public bool IsCanada;
		public const int SequenceNumberFirst=2001;
		///<summary>0: one after the other from SequenceNumberFirst on.</summary>
		public int SequenceNumberNext;
		///<summary>Sees a send's result before it is taken. May throw: a refusal.</summary>
		public Action<FinishLegacyClaimSendRequest>? ActionFinishing;
		///<summary>What is made of an answer of Canada's network.</summary>
		public Func<FinishLegacyClaimSendRequest,CanadianOutcome>? FuncMakeOutcome;
		///<summary>The files that a begin with WithFiles is answered with.</summary>
		public Func<BeginLegacyClaimSendRequest,List<LegacyClaimFile>?>? FuncMakeFiles;

		///<summary>What a begin with WithSignIn is answered with.</summary>
		public LegacySignIn? SignIn;
		public LegacyConnection? Connection;
		///<summary>The text that a request's begin with WithFiles is answered with.</summary>
		public Func<BeginLegacyRequestRequest,string?>? FuncMakeText;

		public FakeLegacySendApi(TimeProvider timeProvider) {
			_timeProvider=timeProvider;
		}

		public static ApiException Refuse(string operationId,int status,string code) {
			return new ApiException(operationId,status,code,"req-1","Synthetic refusal: "+code+".");
		}

		///<summary>It could not be reached at all.</summary>
		public static ApiUnavailableException Away(string operationId) {
			return new ApiUnavailableException(operationId,"The OpenPMS API did not answer.");
		}

		public bool IsLegacySendingServed=true;

		public bool IsServed() {
			return IsLegacySendingServed;
		}

		private const string BEGIN="beginLegacyClaimSend";
		private const string FINISH="finishLegacyClaimSend";

		private T Do<T>(string operationId,Func<T> func) {
			CountCalls++;
			ActionBefore?.Invoke(operationId);
			PassTime();
			T answer=func();
			ActionAfter?.Invoke(operationId);
			return answer;
		}

		///<summary>Time alone only makes a send not known, never not sent.</summary>
		private void PassTime() {
			foreach(Send send in ListSends.Where(x => x.Answer.DateTimeExpected<=_timeProvider.GetUtcNow())) {
				foreach(LegacyClaimSendClaimsItem item in send.Answer.Claims.Where(x => x.State=="Sending")) {
					item.State="Unknown";
				}
				SetState(send);
			}
		}

		private static void SetState(Send send) {
			send.Answer.State=new[] { "Sending","Unknown","Sent" }.FirstOrDefault(x => send.Answer.Claims.Any(y => y.State==x))??"NotSent";
		}

		public bool IsOpen(long claimNum) {
			PassTime();
			return ListSends.Any(x => x.Answer.Claims.Any(y => y.ClaimNum==claimNum && (y.State=="Sending" || y.State=="Unknown")));
		}

		public LegacyClaimSend Begin(BeginLegacyClaimSendRequest beginLegacyClaimSendRequest,string idempotencyKey) {
			return Do(BEGIN,() => {
				Send? sendEarlier=ListSends.FirstOrDefault(x => x.Key==UserNum+"/"+idempotencyKey);
				if(sendEarlier!=null) {
					return sendEarlier.Answer;
				}
				if(beginLegacyClaimSendRequest.ClaimNums.Any(IsOpen)) {
					throw Refuse(BEGIN,409,"claim_being_sent");
				}
				if(beginLegacyClaimSendRequest.IsResend!=true && beginLegacyClaimSendRequest.ClaimNums.Any(HashSetSent.Contains)) {
					throw Refuse(BEGIN,409,"already_sent");
				}
				Send send=new Send { Key=UserNum+"/"+idempotencyKey,Request=beginLegacyClaimSendRequest };
				send.Answer=new LegacyClaimSend { LegacySendNum=ListSends.Count+1001,State="Sending",BatchNumber=++BatchNumLast,ClearinghouseNum=beginLegacyClaimSendRequest.ClearinghouseNum,
					ComputerName=beginLegacyClaimSendRequest.ComputerName,Context=beginLegacyClaimSendRequest.Context,UserNum=UserNum,DateTimeBegun=_timeProvider.GetUtcNow(),
					DateTimeExpected=_timeProvider.GetUtcNow()+TimeSpanExpected,IsResend=beginLegacyClaimSendRequest.IsResend==true,
					Claims=beginLegacyClaimSendRequest.ClaimNums.Select(x => new LegacyClaimSendClaimsItem { ClaimNum=x,State="Sending" }).ToList(),
					Files=beginLegacyClaimSendRequest.WithFiles==true ? FuncMakeFiles?.Invoke(beginLegacyClaimSendRequest) : null,
					SignIn=beginLegacyClaimSendRequest.WithSignIn==true ? SignIn : null,Connection=beginLegacyClaimSendRequest.WithSignIn==true ? Connection : null };
				if(IsCanada) {
					send.Answer.BatchNumber=0;
					LegacyClaimSendClaimsItem item=send.Answer.Claims.Single();
					item.EtransNum=5000+ListSends.Count;
					item.OfficeSequenceNumber=SequenceNumberNext!=0 ? SequenceNumberNext : SequenceNumberFirst+ListSends.Count;
					item.CarrierTransCounter=ListSends.Count+1;
					item.CarrierTransCounter2=0;
				}
				ListSends.Add(send);
				return send.Answer;
			});
		}

		public LegacyClaimSend Finish(long legacySendNum,FinishLegacyClaimSendRequest finishLegacyClaimSendRequest) {
			return Do(FINISH,() => {
				Send send=ListSends.FirstOrDefault(x => x.Answer.LegacySendNum==legacySendNum)??throw Refuse(FINISH,404,"not_found");
				ActionFinishing?.Invoke(finishLegacyClaimSendRequest);
				string Want(LegacyClaimSendClaimsItem item) => finishLegacyClaimSendRequest.ClaimResults?.FirstOrDefault(x => x.ClaimNum==item.ClaimNum)?.Result??finishLegacyClaimSendRequest.Result;
				foreach(LegacyClaimSendClaimsItem item in send.Answer.Claims) {
					string want=Want(item);
					bool isTaken=item.State=="Sending" || item.State==want || (item.State=="Unknown" && want!="Unknown") || (item.State=="NotSent" && want=="Sent" && item.SettledBy=="Person");
					if(!isTaken) {
						throw Refuse(FINISH,409,"send_settled");
					}
				}
				send.ListFinishes.Add(finishLegacyClaimSendRequest);
				foreach(LegacyClaimSendClaimsItem item in send.Answer.Claims.Where(x => x.State!=Want(x))) {
					item.State=Want(item);
					item.SettledBy="Result";
					if(item.State=="Sent") {
						HashSetSent.Add(item.ClaimNum);
					}
				}
				SetState(send);
				if(IsCanada && finishLegacyClaimSendRequest.CanadianAnswer!=null) {
					send.Answer.Claims.Single().AckEtransNum=6000+ListSends.IndexOf(send);
					send.Answer.Canada=FuncMakeOutcome?.Invoke(finishLegacyClaimSendRequest)??new CanadianOutcome { ClaimNum=send.Answer.Claims.Single().ClaimNum,Eob="None" };
				}
				send.Answer.NextInsuranceClaimNums=send.Answer.State=="Sent" ? ListNextInsuranceClaimNums : null;
				return send.Answer;
			});
		}

		///<summary>What is asked before claims are settled as sent; and each word that was given (the send, whether they went, the claims).</summary>
		public ApiQuestion? QuestionSettle;
		public readonly List<string> ListSettled=new List<string>();

		///<summary>settleLegacyClaimSend: one still being sent only for its own user on its own computer, and nothing that is known already another way.</summary>
		public LegacyClaimSend? Settle(long legacySendNum,bool isSent,string computerName,Func<ApiQuestion,string?> funcAsk,List<long> listClaimNums) {
			return Do("settleLegacyClaimSend",() => {
				string want=isSent ? "Sent" : "NotSent";
				Send send=ListSends.FirstOrDefault(x => x.Answer.LegacySendNum==legacySendNum)??throw Refuse("settleLegacyClaimSend",404,"not_found");
				List<LegacyClaimSendClaimsItem> listItems=send.Answer.Claims.FindAll(x => listClaimNums.Contains(x.ClaimNum));
				if(listItems.Any(x => x.State!="Sending" && x.State!="Unknown" && x.State!=want)) {
					throw Refuse("settleLegacyClaimSend",409,"send_settled");
				}
				if(listItems.Any(x => x.State=="Sending") && (send.Answer.UserNum!=UserNum || send.Answer.ComputerName!=computerName)) {
					throw Refuse("settleLegacyClaimSend",409,"send_running");
				}
				if(isSent && QuestionSettle!=null && !QuestionSettle.Choices.Any(x => x.value==funcAsk(QuestionSettle))) {
					return null;
				}
				ListSettled.Add(legacySendNum+" "+want+" "+string.Join(",",listClaimNums));
				foreach(LegacyClaimSendClaimsItem item in listItems) {
					item.State=want;
					item.SettledBy="Person";
					if(isSent) {
						HashSetSent.Add(item.ClaimNum);
					}
				}
				SetState(send);
				return send.Answer;
			});
		}

		///<summary>A person's word, on a send that is not known.</summary>
		public void Settle(long claimNum,bool isSent) {
			PassTime();
			Send send=ListSends.Last(x => x.Answer.Claims.Any(y => y.ClaimNum==claimNum));
			foreach(LegacyClaimSendClaimsItem item in send.Answer.Claims.Where(x => x.State=="Unknown")) {
				item.State=isSent ? "Sent" : "NotSent";
				item.SettledBy="Person";
				if(isSent) {
					HashSetSent.Add(item.ClaimNum);
				}
			}
			SetState(send);
		}

		public sealed class Request {
			public BeginLegacyRequestRequest Begin=new BeginLegacyRequestRequest();
			public FinishLegacyRequestRequest? Finish;
		}

		public readonly List<Request> ListRequests=new List<Request>();

		///<summary>The reports as the API took them, with their keys; and what the next one is answered with (a test may throw).</summary>
		public readonly List<(ImportLegacyReportRequest request,string key)> ListReports=new List<(ImportLegacyReportRequest,string)>();
		public Func<ImportLegacyReportRequest,ImportLegacyReportResponse>? FuncReport;
		///<summary>What a request's finish answers with beside its number and result.</summary>
		public Action<LegacyRequest>? ActionFinished;
		///<summary>With IsCanada: what is made of a request's answer; and the number of the message that a reversal is for.</summary>
		public Func<BeginLegacyRequestRequest,FinishLegacyRequestRequest,CanadianOutcome>? FuncMakeRequestOutcome;
		public int SequenceNumberReversed;
		///<summary>May refuse what is told of a request.</summary>
		public Action<FinishLegacyRequestRequest>? ActionFinishingRequest;

		public ImportLegacyReportResponse ImportReport(ImportLegacyReportRequest importLegacyReportRequest,string idempotencyKey) {
			return Do("importLegacyReport",() => {
				ImportLegacyReportResponse importLegacyReportResponse=FuncReport?.Invoke(importLegacyReportRequest)??new ImportLegacyReportResponse { Etype="TextReport",EtransNums=new List<long> { 1 } };
				ListReports.Add((importLegacyReportRequest,idempotencyKey));
				return importLegacyReportResponse;
			});
		}

		public LegacyRequest BeginRequest(BeginLegacyRequestRequest beginLegacyRequestRequest) {
			return Do("beginLegacyRequest",() => {
				ListRequests.Add(new Request { Begin=beginLegacyRequestRequest });
				string? text=beginLegacyRequestRequest.WithFiles==true ? FuncMakeText?.Invoke(beginLegacyRequestRequest) : null;
				return new LegacyRequest { LegacyRequestNum=ListRequests.Count,Kind=beginLegacyRequestRequest.Kind,State="Waiting",
					SignIn=beginLegacyRequestRequest.WithSignIn==true ? SignIn : null,Connection=beginLegacyRequestRequest.WithSignIn==true ? Connection : null,
					Files=text==null ? null : new List<LegacyClaimFile> { new LegacyClaimFile { ClaimNum=beginLegacyRequestRequest.ClaimNum,Text=text } },
					OfficeSequenceNumber=!IsCanada ? (int?)null : beginLegacyRequestRequest.Kind=="ClaimReversal" ? SequenceNumberReversed : SequenceNumberFirst+ListRequests.Count,
					CarrierTransCounter=IsCanada ? ListRequests.Count : (int?)null,
					BatchNumber=IsCanada || beginLegacyRequestRequest.NeedsBatchNumber==false ? (int?)null : ++BatchNumLast };
			});
		}

		public LegacyRequest FinishRequest(long legacyRequestNum,FinishLegacyRequestRequest finishLegacyRequestRequest) {
			return Do("finishLegacyRequest",() => {
				ActionFinishingRequest?.Invoke(finishLegacyRequestRequest);
				Request request=ListRequests[(int)legacyRequestNum-1];
				request.Finish=finishLegacyRequestRequest;
				LegacyRequest legacyRequest=new LegacyRequest { LegacyRequestNum=legacyRequestNum,State=finishLegacyRequestRequest.Result,
					Canada=IsCanada && finishLegacyRequestRequest.Result=="Answered" ? FuncMakeRequestOutcome?.Invoke(request.Begin,finishLegacyRequestRequest) : null };
				ActionFinished?.Invoke(legacyRequest);
				return legacyRequest;
			});
		}

		public LegacyClaimSend Get(long legacySendNum) {
			return Do("getLegacyClaimSend",() => (ListSends.FirstOrDefault(x => x.Answer.LegacySendNum==legacySendNum)??throw Refuse("getLegacyClaimSend",404,"not_found")).Answer);
		}

		public List<LegacyClaimSend> ListOpen(long claimNum) {
			return Do("listLegacyClaimSends",() => ListSends.Select(x => x.Answer).Where(x => (x.State=="Sending" || x.State=="Unknown") && (claimNum==0 || x.Claims.Any(y => y.ClaimNum==claimNum)))
				.OrderByDescending(x => x.LegacySendNum).ToList());
		}
	}
}
