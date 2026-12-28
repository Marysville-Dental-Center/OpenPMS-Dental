// CRM-3b: the calls this workstation's softphone places and answers, reported to comm/placedcalls (docs/specs/crm.md, sections 13.5 and 13.8):
// one record per call, created with an Idempotency-Key made from the softphone's ClientCallKey, updated with If-Match (a 412 reads it again and
// sends once more; a 409 is final). The answered and ended times are the server's clock: the record's DateTimeStart plus the time elapsed on the
// workstation's monotonic clock since the create's answer, never the workstation's wall clock. An update the API did not take (down) is kept
// (at most 20, for at most 15 minutes) and sent again, oldest first. Logs carry IDs, statuses and request IDs only: never a number, a dial
// string or a name.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDentalBusiness.Api.Comm {
	//OpenPmsDentalBusiness.Task is the task list's table: Task here is the .NET one.
	using Task=System.Threading.Tasks.Task;

	public enum PlacedCallReportState {
		None,
		Starting,
		Open,
		Answered,
		Ended,
		///<summary>Not reported, or no longer: the create failed, the record was ended by the API (409), the update was dropped at its limits.</summary>
		GivenUp,
	}

	///<summary>One call's record in the API: its state, number, ETag and the server's start, and the times on the server's clock.</summary>
	public sealed class PlacedCallReport {
		private readonly TimeProvider _timeProvider;
		private long _timestampCreated;

		public PlacedCallReport(Guid clientCallKey,TimeProvider timeProvider) {
			ClientCallKey=clientCallKey;
			_timeProvider=timeProvider;
		}

		public Guid ClientCallKey { get; }
		public PlacedCallReportState State { get; set; }=PlacedCallReportState.None;
		public long PlacedCallNum { get; private set; }
		public long ContactNum { get; private set; }
		public string ETag { get; set; }="";
		///<summary>The record's DateTimeStart: the server's time of the create.</summary>
		public DateTimeOffset DateTimeStartServer { get; private set; }
		///<summary>The create's Idempotency-Key: the same for every try of the same call's create, so it never makes two records.</summary>
		public string IdempotencyKey => MakeIdempotencyKey(ClientCallKey);

		public static string MakeIdempotencyKey(Guid clientCallKey) {
			return "placedcall-"+clientCallKey.ToString("N");
		}

		///<summary>The create answered: the record, its ETag, and the moment (monotonic) its answer came.</summary>
		public void Created(CommVersioned<CommPlacedCall> commVersioned) {
			PlacedCallNum=commVersioned.Value.PlacedCallNum;
			ContactNum=commVersioned.Value.ContactNum;
			ETag=commVersioned.ETag;
			DateTimeStartServer=commVersioned.Value.DateTimeStart;
			_timestampCreated=_timeProvider.GetTimestamp();
			State=PlacedCallReportState.Open;
		}

		///<summary>Now by the server's clock: its start plus the time elapsed on this workstation since the create's answer.</summary>
		public DateTimeOffset GetServerNow() {
			return DateTimeStartServer+_timeProvider.GetElapsedTime(_timestampCreated);
		}

		public CommPlacedCallUpdate MakeAnswered() {
			return new CommPlacedCallUpdate { DateTimeAnswered=GetServerNow() };
		}

		public CommPlacedCallUpdate MakeEnded(PlacedCallEndReason placedCallEndReason) {
			return new CommPlacedCallUpdate { DateTimeEnded=GetServerNow(),EndReason=placedCallEndReason.ToString() };
		}

		public string ToLogText() {
			return "call "+ClientCallKey.ToString("N")+" record "+PlacedCallNum.ToString(CultureInfo.InvariantCulture)+" contact "
				+ContactNum.ToString(CultureInfo.InvariantCulture);
		}
	}

	///<summary>An update the API did not take, kept to be sent again.</summary>
	public sealed class PlacedCallPendingUpdate {
		public PlacedCallPendingUpdate(PlacedCallReport placedCallReport,CommPlacedCallUpdate commPlacedCallUpdate,long timestampKept,bool isEnd) {
			Report=placedCallReport;
			Update=commPlacedCallUpdate;
			TimestampKept=timestampKept;
			IsEnd=isEnd;
		}

		public PlacedCallReport Report { get; }
		public CommPlacedCallUpdate Update { get; }
		public long TimestampKept { get; }
		public bool IsEnd { get; }
	}

	///<summary>The reports of one sign-in (13.5). Every operation runs on the thread pool, one at a time, and never throws for the API's failures.
	///</summary>
	public sealed class ApiPlacedCallReporter:IPlacedCallReporter {
		public const int MaxPending=20;
		public static readonly TimeSpan MaxPendingAge=TimeSpan.FromMinutes(15);
		///<summary>Each request's own limit: the call is never held longer than the softphone's 2 seconds for its start anyway.</summary>
		public static readonly TimeSpan RequestTimeout=TimeSpan.FromSeconds(5);
		private readonly CrmSession _crmSession;
		private readonly Func<long> _funcComputerNum;
		private readonly Action<string> _actionLog;
		private readonly TimeProvider _timeProvider;
		private readonly SemaphoreSlim _semaphoreSlim=new SemaphoreSlim(1,1);
		private readonly object _lock=new object();
		private readonly Dictionary<Guid,PlacedCallReport> _dictReports=new Dictionary<Guid,PlacedCallReport>();
		private readonly List<PlacedCallPendingUpdate> _listPending=new List<PlacedCallPendingUpdate>();
		private bool _isFailing;

		///<param name="funcComputerNum">This workstation (Computers.GetCur().ComputerNum); 0 when unknown.</param>
		public ApiPlacedCallReporter(CrmSession crmSession,Func<long> funcComputerNum,Action<string>? actionLog,TimeProvider? timeProvider=null) {
			_crmSession=crmSession;
			_funcComputerNum=funcComputerNum;
			_actionLog=actionLog??(x => { });
			_timeProvider=timeProvider??TimeProvider.System;
		}

		///<summary>The kept updates (the tests).</summary>
		public int CountPending {
			get {
				lock(_lock) {
					return _listPending.Count;
				}
			}
		}

		public PlacedCallReport? GetReport(Guid clientCallKey) {
			lock(_lock) {
				return _dictReports.TryGetValue(clientCallKey,out PlacedCallReport? placedCallReport) ? placedCallReport : null;
			}
		}

		///<summary>Reports are sent only while the CRM is there and answering, and the server serves the placed calls.</summary>
		private bool CanReport => _crmSession.State==CrmState.Available && _crmSession.IsApiAnswering
			&& _crmSession.Permissions.IsServed(ApiOperations.CreateCommPlacedCall) && _crmSession.Permissions.IsServed(ApiOperations.UpdateCommPlacedCall);

		public bool IsReported(Guid clientCallKey) {
			PlacedCallReport? placedCallReport=GetReport(clientCallKey);
			return placedCallReport!=null && (placedCallReport.State==PlacedCallReportState.Open || placedCallReport.State==PlacedCallReportState.Answered);
		}

		#region Outbound
		public async System.Threading.Tasks.Task<string?> StartOutboundAsync(SoftphoneDialRequest dialRequest,Guid clientCallKey,CancellationToken cancellationToken) {
			if(!CanReport) {
				return null;
			}
			try {
				await _semaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(false);
			}
			catch(OperationCanceledException) {
				return null;
			}
			try {
				return StartOutbound(dialRequest,clientCallKey,cancellationToken);
			}
			finally {
				_semaphoreSlim.Release();
			}
		}

		private string? StartOutbound(SoftphoneDialRequest dialRequest,Guid clientCallKey,CancellationToken cancellationToken) {
			SendPending(isEndsOnly:false);//before the next create, oldest first
			string phone=LiveCallPick.Digits(dialRequest.Number);
			CommPlacedCallCreate commPlacedCallCreate=new CommPlacedCallCreate {
				Direction="Outbound",
				ComputerNum=ComputerNumOrNull(),
				PatNum=dialRequest.PatNum>0 ? dialRequest.PatNum : (long?)null,
			};
			if(dialRequest.ContactNum>0) {
				commPlacedCallCreate.ContactNum=dialRequest.ContactNum;
			}
			else {
				//crm.md 13.9 (closed): the number dialled; the API files the call under the number's contact, made Unreviewed when there is none.
				commPlacedCallCreate.Phone=(dialRequest.Number.StartsWith("+",StringComparison.Ordinal) ? "+" : "")+phone;
			}
			PlacedCallReport placedCallReport=new PlacedCallReport(clientCallKey,_timeProvider) { State=PlacedCallReportState.Starting };
			lock(_lock) {
				_dictReports[clientCallKey]=placedCallReport;
			}
			CommVersioned<CommPlacedCall>? commVersioned=Create(commPlacedCallCreate,placedCallReport,dialRequest.PatNum);
			if(commVersioned==null) {
				placedCallReport.State=PlacedCallReportState.GivenUp;
				return null;
			}
			placedCallReport.Created(commVersioned);
			if(cancellationToken.IsCancellationRequested) {
				//It answered after the softphone stopped waiting and dialled unreported: the record is ended at once, so the API holds no open call.
				_actionLog("Softphone: report: the create answered too late; "+placedCallReport.ToLogText()+" ended as Failed.");
				SendUpdate(placedCallReport,placedCallReport.MakeEnded(PlacedCallEndReason.Failed),isEnd:true);
				return null;
			}
			string dialString=commVersioned.Value.DialString??"";
			if(dialString=="") {
				_actionLog("Softphone: report: the record has no dial string; "+placedCallReport.ToLogText()+" ended as Failed, the call placed unreported.");
				SendUpdate(placedCallReport,placedCallReport.MakeEnded(PlacedCallEndReason.Failed),isEnd:true);
				return null;
			}
			_actionLog("Softphone: report: outbound "+placedCallReport.ToLogText()+" patient "+dialRequest.PatNum.ToString(CultureInfo.InvariantCulture)+".");
			return dialString;
		}
		#endregion Outbound

		#region Inbound
		public async System.Threading.Tasks.Task StartInboundAsync(Guid clientCallKey,string phone,long patNum,CancellationToken cancellationToken) {
			if(!CanReport || !_crmSession.Permissions.CanSeeLiveCalls) {
				return;
			}
			await _semaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				StartInbound(clientCallKey,phone,patNum);
			}
			finally {
				_semaphoreSlim.Release();
			}
		}

		private void StartInbound(Guid clientCallKey,string phone,long patNum) {
			CommLiveCallList commLiveCallList;
			try {
				commLiveCallList=_crmSession.Client.ListLiveCalls();
			}
			catch(ApiException ex) {
				LogFailure("the live calls could not be read",ex);
				return;
			}
			if(commLiveCallList.IsEnabled!=true || commLiveCallList.IsStale==true) {
				_actionLog("Softphone: report: the answered call is not reported (live calls are off or out of date).");
				return;
			}
			CommLiveCall? commLiveCall=LiveCallPick.Pick(commLiveCallList.Items,phone);
			if(commLiveCall==null) {
				_actionLog("Softphone: report: the answered call is not reported (no single ringing call has its number).");
				return;
			}
			CommPlacedCallCreate commPlacedCallCreate=new CommPlacedCallCreate {
				Direction="Inbound",
				CallNum=commLiveCall.CallNum,
				ComputerNum=ComputerNumOrNull(),
				PatNum=patNum>0 ? patNum : (long?)null,
			};
			PlacedCallReport placedCallReport=new PlacedCallReport(clientCallKey,_timeProvider) { State=PlacedCallReportState.Starting };
			lock(_lock) {
				_dictReports[clientCallKey]=placedCallReport;
			}
			CommVersioned<CommPlacedCall>? commVersioned=Create(commPlacedCallCreate,placedCallReport,patNum);
			if(commVersioned==null) {
				placedCallReport.State=PlacedCallReportState.GivenUp;
				return;
			}
			placedCallReport.Created(commVersioned);
			_actionLog("Softphone: report: inbound "+placedCallReport.ToLogText()+" live call "+commLiveCall.CallNum.ToString(CultureInfo.InvariantCulture)+".");
			//It was answered here as it was recorded.
			if(SendUpdate(placedCallReport,placedCallReport.MakeAnswered(),isEnd:false)) {
				placedCallReport.State=PlacedCallReportState.Answered;
			}
		}
		#endregion Inbound

		#region Answered, ended, a hidden caller's number
		public System.Threading.Tasks.Task AnsweredAsync(Guid clientCallKey,CancellationToken cancellationToken) {
			return RunOnRecordAsync(clientCallKey,placedCallReport => {
				if(placedCallReport.State!=PlacedCallReportState.Open) {
					return;
				}
				if(SendUpdate(placedCallReport,placedCallReport.MakeAnswered(),isEnd:false)) {
					placedCallReport.State=PlacedCallReportState.Answered;
				}
			},cancellationToken);
		}

		public System.Threading.Tasks.Task EndedAsync(Guid clientCallKey,PlacedCallEndReason placedCallEndReason,CancellationToken cancellationToken) {
			return RunOnRecordAsync(clientCallKey,placedCallReport => {
				if(placedCallReport.State!=PlacedCallReportState.Open && placedCallReport.State!=PlacedCallReportState.Answered) {
					return;
				}
				SendUpdate(placedCallReport,placedCallReport.MakeEnded(placedCallEndReason),isEnd:true);
				lock(_lock) {
					_dictReports.Remove(clientCallKey);//the pending end, if any, keeps its report
				}
			},cancellationToken);
		}

		public async System.Threading.Tasks.Task<string> MoveToNumberAsync(Guid clientCallKey,string phone,CancellationToken cancellationToken) {
			string digits=LiveCallPick.Digits(phone);
			if(digits.Length<7 || digits.Length>15) {
				return "Type the caller's number: 7 to 15 digits.";
			}
			string problem="This call is not reported to the OpenPMS API.";
			await RunOnRecordAsync(clientCallKey,placedCallReport => {
				if(placedCallReport.State!=PlacedCallReportState.Open && placedCallReport.State!=PlacedCallReportState.Answered) {
					return;
				}
				try {
					CommVersioned<CommPlacedCall> commVersioned=UpdateWithRetry(placedCallReport,new CommPlacedCallUpdate { Phone=(phone.Trim().StartsWith("+",StringComparison.Ordinal) ? "+" : "")+digits });
					placedCallReport.ETag=commVersioned.ETag;
					_actionLog("Softphone: report: "+placedCallReport.ToLogText()+" moved to contact "+commVersioned.Value.ContactNum.ToString(CultureInfo.InvariantCulture)+".");
					problem="";
				}
				catch(ApiException ex) {
					LogFailure("the call could not be moved to the number given",ex);
					problem=ex.Status==422 ? "The OpenPMS API did not take that number: "+CommFormat.Clean(ex.Message,120)
						: ex is ApiUnavailableException ? ex.GetNoAnswerText("The OpenPMS API is not answering; try again in a moment.")
						: "The OpenPMS API refused: "+CommFormat.Clean(ex.Message,120);
				}
			},cancellationToken).ConfigureAwait(false);
			return problem;
		}

		private async System.Threading.Tasks.Task RunOnRecordAsync(Guid clientCallKey,Action<PlacedCallReport> action,CancellationToken cancellationToken) {
			await _semaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				PlacedCallReport? placedCallReport=GetReport(clientCallKey);
				if(placedCallReport!=null) {
					action(placedCallReport);
				}
			}
			finally {
				_semaphoreSlim.Release();
			}
		}
		#endregion Answered, ended, a hidden caller's number

		#region Pending
		public async System.Threading.Tasks.Task FlushAsync(CancellationToken cancellationToken) {
			lock(_lock) {
				if(_listPending.Count==0) {
					return;
				}
			}
			await _semaphoreSlim.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				SendPending(isEndsOnly:false);
			}
			finally {
				_semaphoreSlim.Release();
			}
		}

		///<summary>Sends the kept updates, oldest first, and drops those past their limits (logged). Stops at the first the API still does not take.
		///isEndsOnly: only the ends (a 409 already_on_a_call).</summary>
		private void SendPending(bool isEndsOnly) {
			while(true) {
				PlacedCallPendingUpdate? placedCallPendingUpdate;
				lock(_lock) {
					DropExpired();
					placedCallPendingUpdate=_listPending.FirstOrDefault(x => !isEndsOnly || x.IsEnd);
					if(placedCallPendingUpdate==null) {
						return;
					}
					_listPending.Remove(placedCallPendingUpdate);
				}
				if(!SendUpdate(placedCallPendingUpdate.Report,placedCallPendingUpdate.Update,placedCallPendingUpdate.IsEnd,placedCallPendingUpdate)) {
					return;//kept again: the API is still not taking it
				}
			}
		}

		private void DropExpired() {
			foreach(PlacedCallPendingUpdate placedCallPendingUpdate in _listPending.Where(x => _timeProvider.GetElapsedTime(x.TimestampKept)>MaxPendingAge).ToList()) {
				_listPending.Remove(placedCallPendingUpdate);
				placedCallPendingUpdate.Report.State=PlacedCallReportState.GivenUp;
				_actionLog("Softphone: report: an update of "+placedCallPendingUpdate.Report.ToLogText()+" was dropped after 15 minutes; the API ends the record itself.");
			}
		}

		private void Keep(PlacedCallPendingUpdate placedCallPendingUpdate) {
			lock(_lock) {
				_listPending.Add(placedCallPendingUpdate);
				_listPending.Sort((x,y) => x.TimestampKept.CompareTo(y.TimestampKept));
				while(_listPending.Count>MaxPending) {
					PlacedCallPendingUpdate placedCallPendingUpdateOldest=_listPending[0];
					_listPending.RemoveAt(0);
					placedCallPendingUpdateOldest.Report.State=PlacedCallReportState.GivenUp;
					_actionLog("Softphone: report: an update of "+placedCallPendingUpdateOldest.Report.ToLogText()+" was dropped (more than "
						+MaxPending.ToString(CultureInfo.InvariantCulture)+" kept); the API ends the record itself.");
				}
			}
		}
		#endregion Pending

		#region Sending
		///<summary>The create, once more after this user's own pending end clears a 409 already_on_a_call. Null when not recorded (logged).</summary>
		private CommVersioned<CommPlacedCall>? Create(CommPlacedCallCreate commPlacedCallCreate,PlacedCallReport placedCallReport,long patNum) {
			for(int attempt=0;attempt<2;attempt++) {
				try {
					CommVersioned<CommPlacedCall> commVersioned=_crmSession.Client.CreatePlacedCall(commPlacedCallCreate,placedCallReport.IdempotencyKey,RequestTimeout);
					MarkAnswering();
					return commVersioned;
				}
				catch(ApiException ex) when(ex.Status==409 && ex.Code=="already_on_a_call" && attempt==0 && HasPendingEnd()) {
					_actionLog("Softphone: report: "+ex.ToLogLine()+"; this workstation's own pending end is sent first.");
					SendPending(isEndsOnly:true);
				}
				catch(ApiException ex) {
					LogFailure("the call "+placedCallReport.ClientCallKey.ToString("N")+" (patient "+patNum.ToString(CultureInfo.InvariantCulture)
						+") is not reported",ex);
					return null;
				}
			}
			return null;
		}

		private bool HasPendingEnd() {
			lock(_lock) {
				return _listPending.Any(x => x.IsEnd);
			}
		}

		///<summary>Sends an update with If-Match; a 412 reads the record again and sends once more; a 409 (already ended) is final. When the API does
		///not answer, the update is kept (placedCallPendingUpdate: the one being sent again). True when the API took it.</summary>
		private bool SendUpdate(PlacedCallReport placedCallReport,CommPlacedCallUpdate commPlacedCallUpdate,bool isEnd,
			PlacedCallPendingUpdate? placedCallPendingUpdate=null)
		{
			try {
				CommVersioned<CommPlacedCall> commVersioned=UpdateWithRetry(placedCallReport,commPlacedCallUpdate);
				placedCallReport.ETag=commVersioned.ETag;
				if(isEnd) {
					placedCallReport.State=PlacedCallReportState.Ended;
				}
				MarkAnswering();
				return true;
			}
			catch(ApiException ex) when(ex.Status==409 && !ex.IsRecordBusy) {
				_actionLog("Softphone: report: "+placedCallReport.ToLogText()+" was already ended by the API: "+ex.ToLogLine());
				placedCallReport.State=PlacedCallReportState.Ended;
				return true;//final: nothing to send again
			}
			catch(ApiException ex) when(ex is ApiUnavailableException || ex.Status>=500 || ex.Status==429 || ex.IsRecordBusy) {
				LogFailure("an update of "+placedCallReport.ToLogText()+" is kept to be sent again",ex);
				Keep(placedCallPendingUpdate??new PlacedCallPendingUpdate(placedCallReport,commPlacedCallUpdate,_timeProvider.GetTimestamp(),isEnd));
				return false;
			}
			catch(ApiException ex) {
				//Refused (403, another user signed in now, 404): nothing more is sent for this call; the API ends it itself.
				_actionLog("Softphone: report: an update of "+placedCallReport.ToLogText()+" was refused: "+ex.ToLogLine());
				placedCallReport.State=PlacedCallReportState.GivenUp;
				return true;
			}
		}

		private CommVersioned<CommPlacedCall> UpdateWithRetry(PlacedCallReport placedCallReport,CommPlacedCallUpdate commPlacedCallUpdate) {
			if(placedCallReport.ETag=="") {
				placedCallReport.ETag=_crmSession.Client.GetPlacedCall(placedCallReport.PlacedCallNum,RequestTimeout).ETag;
			}
			try {
				return _crmSession.Client.UpdatePlacedCall(placedCallReport.PlacedCallNum,commPlacedCallUpdate,placedCallReport.ETag,RequestTimeout);
			}
			catch(ApiPreconditionFailedException) {
				//412: the record changed (the API matched it to the phone system's history): read it again and send once more.
				placedCallReport.ETag=_crmSession.Client.GetPlacedCall(placedCallReport.PlacedCallNum,RequestTimeout).ETag;
				return _crmSession.Client.UpdatePlacedCall(placedCallReport.PlacedCallNum,commPlacedCallUpdate,placedCallReport.ETag,RequestTimeout);
			}
		}

		private long? ComputerNumOrNull() {
			long computerNum=_funcComputerNum();
			return computerNum>0 ? computerNum : (long?)null;
		}

		private void MarkAnswering() {
			lock(_lock) {
				if(_isFailing) {
					_actionLog("Softphone: report: the OpenPMS API takes the reports again.");
				}
				_isFailing=false;
			}
		}

		///<summary>Logs a failure: once until the next success for an outage, always for a refusal. The problem's text is never logged (it can quote
		///values).</summary>
		private void LogFailure(string what,ApiException apiException) {
			bool isOutage=apiException is ApiUnavailableException || apiException.Status>=500;
			lock(_lock) {
				if(isOutage && _isFailing) {
					return;
				}
				if(isOutage) {
					_isFailing=true;
				}
			}
			_actionLog("Softphone: report: "+what+": "+apiException.ToLogLine());
		}
		#endregion Sending
	}
}
