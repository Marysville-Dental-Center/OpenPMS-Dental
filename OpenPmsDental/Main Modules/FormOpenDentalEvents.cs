// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the main window's part of the OpenPMS API's event stream. At sign-in, once the
// API session is open and the API serves the stream, the sign-in's stream (ApiConnection.GetEvents) starts: the API's alert count is read again at
// once on workflow.alert.*, and on the computer that retrieves claim reports clearinghouse.report.available starts Get Reports for the OpenPMS API
// clearinghouse (one at a time, one more queued, a catch-up on every connect and reset), which the claim report timer then skips while the stream
// does it. The stream is closed while the user is inactive (the alert poll's limit) and ends at log off and exit. The timers stay as the fallback.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Net;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountingArea;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The sign-in's event stream once started (the claim report timer's thread reads it); null before, after log off, and when the API
		///does not serve it.</summary>
		private volatile ApiEventStream? _apiEventStream;
		///<summary>The report retrieval the stream starts, on the computer that retrieves claim reports only.</summary>
		private volatile ApiEventRefresh<long,string>? _apiEventRefreshReports;
		///<summary>READS-L5: tells the stream of the user's input and of Windows waking, and says when it is not open. Null while this build reads nothing through the API: then nothing of it runs.</summary>
		private volatile ApiStreamWatch? _apiStreamWatch;
		private readonly List<ApiEventSubscription> _listApiEventSubscriptions=new List<ApiEventSubscription>();
		///<summary>Counts the sign-ins' ends, so a stream found after its user logged off is not started.</summary>
		private long _generationApiEvents;

		///<summary>At sign-in (SetThreads): opens the API session off the UI thread when this computer has an API address, then starts the stream
		///when the API serves it. Nothing otherwise; the timers and every Refresh work as before.</summary>
		private void BeginApiEventsThread() {
			if(Security.CurUser==null || ApiConnection.GetAddress()==null || _apiEventStream!=null) {
				return;
			}
			long generation=_generationApiEvents;
			long userNum=Security.CurUser.UserNum;
			long clinicNum=Clinics.ClinicNum;
			string claimReportComputer=PrefC.GetString(PrefName.ClaimReportComputerName);
			bool isReportComputer=!PrefC.GetBool(PrefName.ClaimReportReceivedByService) && claimReportComputer!=""
				&& claimReportComputer==Dns.GetHostName();
			TimeSpan timeSpanInactive=WorkflowAlertMonitor.GetInactiveLimit(PrefC.GetInt(PrefName.AlertInactiveMinutes),
				PrefC.GetInt(PrefName.SecurityLogOffAfterMinutes));
			DateTime dateTimeSignIn=DateTime.Now;
			//The API mode's idle rule (openpms-api-mode.md 3.5), with the alert poll's limit: the user counts as active from the sign-in on.
			Func<bool> funcIsActive=() => DateTime.Now-(Security.DateTimeLastActivity>dateTimeSignIn ? Security.DateTimeLastActivity : dateTimeSignIn)
				<=timeSpanInactive;
			Task.Run(() => {
				ApiEventStream? apiEventStream;
				try {
					ApiConnection.GetSession();//network I/O: never on the UI thread
					apiEventStream=ApiConnection.GetEvents();
				}
				catch(ApiException ex) {
					ApiLog.Write("Events: no stream for this sign-in: "+ex.ToLogLine());
					return;
				}
				if(apiEventStream==null) {
					return;//the API does not serve it: the timers and Refresh do the work
				}
				try {
					BeginInvoke(() => StartApiEvents(apiEventStream,generation,userNum,clinicNum,isReportComputer,funcIsActive));
				}
				catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
					ApiLog.Write("Events: the main window closed before the stream started.");
				}
			});
		}

		///<summary>On the UI thread: the subscriptions of the main window, then the stream. Nothing when its user logged off meanwhile.</summary>
		private void StartApiEvents(ApiEventStream apiEventStream,long generation,long userNum,long clinicNum,bool isReportComputer,Func<bool> funcIsActive) {
			if(generation!=_generationApiEvents || _apiEventStream!=null) {
				return;
			}
			_apiEventStream=apiEventStream;
			_listApiEventSubscriptions.Add(apiEventStream.Subscribe("workflow.alert.*",x => PollWorkflowAlertsNow(),PollWorkflowAlertsNow));
			SubscribeTaskEvents(apiEventStream,userNum);//MA-ROUTE-TASKS
			ApiEventSubscription? apiEventSubscriptionAccounts=AccountingEvents.SubscribeAccounts(apiEventStream,() => Accounts.RefreshCache());//MA-ROUTE-ACCT
			if(apiEventSubscriptionAccounts!=null) {
				_listApiEventSubscriptions.Add(apiEventSubscriptionAccounts);
			}
			if(isReportComputer) {
				ApiEventRefresh<long,string> apiEventRefreshReports=OpenPmsApiClearinghouseEvents.MakeRetrieval(
					() => OpenPmsApiClearinghouseEvents.RetrieveReports(clinicNum,userNum));
				_apiEventRefreshReports=apiEventRefreshReports;
				_listApiEventSubscriptions.Add(OpenPmsApiClearinghouseEvents.SubscribeRetrieval(apiEventStream,apiEventRefreshReports));
			}
			if(ApiStreamWatch.IsUsedInThisBuild) {
				_apiStreamWatch=new ApiStreamWatch(apiEventStream,TimeProvider.System,ShowApiStreamLine);
			}
			apiEventStream.Start(funcIsActive);
		}

		///<summary>READS-L5: each key and move of the mouse in any window of the program (ODGlobalUserActiveHandler).</summary>
		internal void ApiEvents_NoteInput() {
			_apiStreamWatch?.NoteInput();
		}

		///<summary>READS-L5: why changes of other computers do not show by themselves now, for Alerts (n?) and the line in its window; "" when they do.</summary>
		private string GetApiStreamLine() {
			return _apiStreamWatch?.Line??"";
		}

		///<summary>On any thread.</summary>
		private void ShowApiStreamLine() {
			try {
				BeginInvoke(SetAlertsMenuText);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				ApiLog.Write("Events: the main window closed before the stream's state was shown.");
			}
		}

		///<summary>On the stream's delivery thread (a poll is network I/O): the API's alert count (in Alerts (n), ALERTS-ONE) read now, shown on the UI
		///thread. Nothing before the sign-in's monitor exists.</summary>
		private void PollWorkflowAlertsNow() {
			WorkflowAlertMonitor? workflowAlertMonitor=_workflowAlertMonitor;
			if(workflowAlertMonitor==null) {
				return;
			}
			WorkflowAlertStatus workflowAlertStatus=workflowAlertMonitor.Poll();
			BeginInvoke(() => ApplyWorkflowStatus(workflowAlertMonitor,workflowAlertStatus));
		}

		///<summary>The claim report timer's question (on its thread): skip this clearinghouse because the stream does its retrieval?</summary>
		private bool IsClaimReportSkipped(Clearinghouse clearinghouse) {
			ApiEventRefresh<long,string>? apiEventRefreshReports=_apiEventRefreshReports;
			if(apiEventRefreshReports==null) {
				return false;
			}
			return OpenPmsApiClearinghouseEvents.IsSkippedByTimer(clearinghouse.CommBridge,_apiEventStream?.IsConnected==true,apiEventRefreshReports.IsBusy);
		}

		///<summary>At log off and exit, before the session ends (ApiConnection.EndSession then ends the stream): the main window's subscriptions.
		///</summary>
		private void EndApiEvents() {
			_generationApiEvents++;
			foreach(ApiEventSubscription apiEventSubscription in _listApiEventSubscriptions) {
				apiEventSubscription.Dispose();
			}
			_listApiEventSubscriptions.Clear();
			_apiEventRefreshReports?.Dispose();
			_apiEventRefreshReports=null;
			_apiEventStream=null;
			if(_apiStreamWatch!=null) {
				_apiStreamWatch.Dispose();
				_apiStreamWatch=null;
				SetAlertsMenuText();
			}
		}
	}
}
