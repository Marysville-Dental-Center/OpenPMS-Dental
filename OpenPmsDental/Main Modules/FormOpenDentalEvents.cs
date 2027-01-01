// API-EVENTS (docs/specs/clearinghouse-followups.md, section 7): the main window's part of the OpenPMS API's event stream. At sign-in, once the
// API session is open and the API serves the stream, the sign-in's stream (ApiConnection.GetEvents) starts: the API's alert count is read again at
// once on workflow.alert.*, and on the computer that retrieves claim reports clearinghouse.report.available starts Get Reports for the OpenPMS API
// clearinghouse (one at a time, one more queued, a catch-up on every connect and reset), which the claim report timer then skips while the stream
// does it. The stream is closed while the user is inactive (the alert poll's limit) and ends at log off and exit. The timers stay as the fallback.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Windows.Forms;
using OpenPmsDental.UI;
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
		///<summary>READS-L5: the line under the menu bar while changes of other computers do not show by themselves; without height otherwise.</summary>
		private NoticeLine _noticeLine=null!;
		private Timer _timerNoticeLine=null!;
		///<summary>READS-L5: this workstation's heartbeat from the program's start on. Null while this build reads nothing through the API: the heartbeat's thread (BeginComputerHeartbeatThread) then sends it from the first sign-in on.</summary>
		private WorkstationHeartbeat? _workstationHeartbeat;
		///<summary>READS-L5: getProgramStatus, asked at the program's start beside everything else. Null when it is not asked.</summary>
		private System.Threading.Tasks.Task<RunningProgramCheck?>? _taskProgramCheck;
		private DateTime _dateTimeSignInApiEvents=DateTime.Now;
		private TimeSpan _timeSpanInactiveApiEvents=TimeSpan.FromMinutes(10);//until the preferences are read
		private readonly List<ApiEventSubscription> _listApiEventSubscriptions=new List<ApiEventSubscription>();
		///<summary>Counts the sign-ins' ends, so a stream found after its user logged off is not started.</summary>
		private long _generationApiEvents;

		///<summary>READS-L5: as soon as somebody is signed in: the event stream, before the lists are asked for, so that no change falls between the two. What the main window subscribes, the limit of
		///inactivity among it, comes with the lists (BeginApiEventsThread). Nothing while this build reads nothing through the API.</summary>
		private void StartApiStreamSoon() {
			if(!ApiRouting.IsReadOn() || Security.CurUser==null) {
				return;
			}
			_dateTimeSignInApiEvents=DateTime.Now;
			if(_workstationHeartbeat!=null) {
				_workstationHeartbeat.IsUpdating=false;//whoever waited for an update is through
			}
			ApiConnection.GetEvents()?.Start(IsUserActiveForApiEvents);
		}

		///<summary>READS-L5: the API mode's idle rule, as BeginApiEventsThread has it. Any thread.</summary>
		private bool IsUserActiveForApiEvents() {
			DateTime dateTimeLast=Security.DateTimeLastActivity>_dateTimeSignInApiEvents ? Security.DateTimeLastActivity : _dateTimeSignInApiEvents;
			return DateTime.Now-dateTimeLast<=_timeSpanInactiveApiEvents;
		}

		///<summary>READS-L5: the user is signed in: waits for their lists, which were asked for with the session (ApiLists.LoadForUserSoon). False when the program is closing. At once while this build reads
		///nothing through the API. Without them the window says why, with three ways on: again, somebody else, or the end. Somebody else: whoever was signed in without being asked (their Windows account) can be the one
		///whom the API refuses, and would be the same one at the next start.</summary>
		private bool WaitForListsOfUser() {
			if(!ApiLists.IsOn() || Security.CurUser==null) {
				return true;
			}
			ApiLists.LoadForUserSoon();//asked for already, but for a sign-in without a session of its own (an administrator without a password)
			string error="";
			if(ApiLists.IsLoadedForUser()) {
				error=ApiLists.GetErrorOfUser(isWait:false)??"";
			}
			else {
				ProgressWin progressWin=new ProgressWin { StartingMessage=Lan.g(this,"Loading the lists..."),ShowCancelButton=false,ActionMain=() => error=ApiLists.GetErrorOfUser(isWait:true)??"" };
				progressWin.ShowDialog();
			}
			if(error=="") {
				TakeRowOfUser();
				return true;
			}
			using FormConnectionLost formConnectionLost=new FormConnectionLost(null,CodeBase.ODEventType.DataConnection,error) {
				FuncRetry=() => {
					ApiLists.LoadForUserSoon();
					return ApiLists.GetErrorOfUser(isWait:true)??"";
				},
				TextOther=Lan.g(this,"Log On as Somebody Else"),
			};
			switch(formConnectionLost.ShowDialog()) {
				case DialogResult.OK:
					TakeRowOfUser();
					return true;
				case DialogResult.No:
					return LogOnAsSomebodyElse();
				default:
					ExitCode=106;//as without a database
					Environment.Exit(ExitCode);
					return false;
			}
		}

		///<summary>The sign-in that got no session is over, and the log-on window comes, which also offers the copy of the schedule while the API is away. False when the program is closing.</summary>
		private bool LogOnAsSomebodyElse() {
			ApiConnection.EndSession();
			Security.CurUser=null;
			Security.IsUserLoggedIn=false;
			ShowLogOn();//waits for their lists too where the program starts without a database
			if(Security.CurUser==null) {
				return false;//cancelled
			}
			StartApiStreamSoon();//the one before ended with its sign-in
			return WaitForListsOfUser();//at once when they are here
		}

		///<summary>READS-L5: at the program's start, before anybody signs in: what tells this program that it is to close, and asks whether it may go on before the event stream is opened. Nothing while
		///this build reads nothing through the API, or without the API's address.</summary>
		private void StartWorkstation() {
			if(_workstationHeartbeat!=null || !ApiRouting.IsReadOn() || (ApiConnection.TransportOverride==null && ApiConnection.GetAddress()==null)) {
				return;
			}
			ProgramGate programGate=ProgramGate.ForThisProgram(() => Prefs.DictIsNull() ? AboutBoxInfo.ProductName : AboutBoxInfo.GetSoftwareName(),
				(runningProgramCheck,isUserAway) => InvokeIfOpen(() => ProgramGate_MustClose(runningProgramCheck,isUserAway)));
			ApiConnection.ProgramGateCur=programGate;
			_taskProgramCheck=Task.Run<RunningProgramCheck?>(async () => {
				try {
					return await programGate.CheckAsync(System.Threading.CancellationToken.None).ConfigureAwait(false);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("The program's status could not be asked: "+((ex as ApiException)?.ToLogLine()??ex.GetType().Name));
					return null;
				}
			});
			string computerName=CodeBase.ODEnvironment.MachineName;
			ImagingCapture.Recovery.ImagesNotTakenCounter imagesNotTakenCounter=new ImagingCapture.Recovery.ImagesNotTakenCounter();
			_workstationHeartbeat=new WorkstationHeartbeat(() => OpenPmsDentalBusiness.Api.SetupLists.ApiWorkstations.SendHeartbeat(computerName,Environment.MachineName,
				imagesNotTaken:ImagesWaitingL.GetForHeartbeat(imagesNotTakenCounter)),
				ApiConnection.IsSessionOfThisProgram,isAll => InvokeIfOpen(() => InitiateShutdown(isAll)),
				//LEGACY-SEND: what became of a claim's send that this computer could not tell the OpenPMS API: it stopped, or the API was away
				() => {
					imagesNotTakenCounter.Answered();
					if(Security.IsUserLoggedIn) {
						CodeBase.ODException.SwallowAnyException(LegacySendRecovery.RunInBackground);
					}
				},TimeProvider.System,ApiLog.Write);
			_workstationHeartbeat.Start();
		}

		///<summary>READS-L5: whether the API said that this program is the practice's release and the database as it needs it, so that the start need not ask the database. False for everything else: another
		///release, an update that is running or failed, steps that are missing, no answer. Then the start does what it always did, with its messages. The answer is on its way since before the
		///database was connected, so nobody waits longer than for a call.</summary>
		private bool IsProgramGatePassed() {
			if(_taskProgramCheck==null) {
				return false;
			}
			RunningProgramCheck? runningProgramCheck=null;
			if(_taskProgramCheck.IsCompleted) {
				runningProgramCheck=_taskProgramCheck.GetAwaiter().GetResult();
			}
			else {
				ProgressWin progressWin=new ProgressWin { ShowCancelButton=false,ActionMain=() => runningProgramCheck=_taskProgramCheck.GetAwaiter().GetResult() };
				progressWin.ShowDialog();
			}
			if(_workstationHeartbeat!=null) {
				_workstationHeartbeat.IsUpdating=runningProgramCheck?.IsUpdateRunning==true;
			}
			return runningProgramCheck!=null && runningProgramCheck.CanGoOn && runningProgramCheck.IsPublishedBuild;
		}

		private void EndWorkstation() {
			_workstationHeartbeat?.Dispose();
			ApiConnection.ProgramGateCur=null;
		}

		private void InvokeIfOpen(Action action) {
			try {
				BeginInvoke(action);
			}
			catch(Exception ex) when(ex is InvalidOperationException || ex is ObjectDisposedException) {
				ApiLog.Write("The main window closed meanwhile.");
			}
		}

		///<summary>On the UI thread. Nobody was at work: as signal processing does when the user comes back (IsDbConnectionSafe). Somebody is: with the seconds to save of a shutdown.</summary>
		private void ProgramGate_MustClose(RunningProgramCheck runningProgramCheck,bool isUserAway) {
			if(!isUserAway) {
				InitiateShutdown(doShutdownAll:false,runningProgramCheck.Message);
				return;
			}
			timerSignals.Stop();
			if(runningProgramCheck.IsNewBuildPublished) {
				PrefL.PullPublishedRelease(isSilent:false);//UPDATE-CHECK: the copier ends this program and starts the new one
				if(SignedReleasesOnly.IsRefused(runningProgramCheck.BuildIdPublished)) {
					timerSignals.Start();//a release that this computer may not install: the program goes on in its own, and the event stream's next attempt passes the gate
					return;
				}
			}
			MessageBox.Show(this,runningProgramCheck.Message);
			ProcessKillCommand();
		}

		///<summary>At sign-in (SetThreads): opens the API session off the UI thread, then starts the stream
		///when the API serves it. Nothing otherwise; the timers and every Refresh work as before.</summary>
		private void BeginApiEventsThread() {
			if(Security.CurUser==null || _apiEventStream!=null) {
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
			if(ApiRouting.IsReadOn()) {
				_timeSpanInactiveApiEvents=timeSpanInactive;
				funcIsActive=IsUserActiveForApiEvents;
				//READS-L5: there as soon as somebody is signed in. It waits for the session and tries again until there is one, so an API that is down now leaves nobody without it.
				ApiEventStream? apiEventStreamOfSignIn=ApiConnection.GetEvents();
				if(apiEventStreamOfSignIn!=null) {
					StartApiEvents(apiEventStreamOfSignIn,generation,userNum,clinicNum,isReportComputer,funcIsActive);
				}
				return;
			}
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
			if(ApiRouting.IsReadOn()) {
				//READS-L5: this workstation, or this session (Key), is to close. With no stream open the heartbeat's answer tells it.
				_listApiEventSubscriptions.Add(apiEventStream.Subscribe("workstation.shutdown",x => InvokeIfOpen(() => InitiateShutdown(doShutdownAll:x[0].Key==null))));
			}
			StartEventSignals(apiEventStream);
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

		///<summary>In the constructor, before the menu bar is put behind it: what is added later is docked first.</summary>
		private void InitializeNoticeLine() {
			_noticeLine=new NoticeLine { Name="noticeLine",Bounds=new System.Drawing.Rectangle(0,0,ClientSize.Width,0),Dock=DockStyle.Top };
			_noticeLine.RefreshClick+=(sender,e) => {
				if(controlCrm.Visible) {
					controlCrm.RefreshShown();
				}
				RefreshCurrentModule(hasForceRefresh:true);//of the modules, the one that is shown
				if(controlAppt.Visible) {
					controlAppt.RefreshPeriodAnew();
				}
				if(controlFamily.Visible) {
					controlFamily.RefreshFamilyAnew();
				}
				if(controlAccount.Visible) {
					controlAccount.RefreshAccountAnew();
				}
				if(controlTreat.Visible) {
					controlTreat.RefreshTreatAnew();
				}
				if(controlChart.Visible) {
					controlChart.RefreshChartAnew();
				}
				if(controlImages.Visible) {
					controlImages.RefreshImagesAnew();
				}
				if(controlManage.Visible) {
					controlManage.RefreshMessages();//its employees came with RefreshCurrentModule
				}
			};
			LayoutManager.Add(_noticeLine,this);
			_timerNoticeLine=new Timer { Interval=250 };
			_timerNoticeLine.Tick+=(sender,e) => ShowNoticeLine();
			Disposed+=(sender,e) => _timerNoticeLine.Dispose();
		}

		///<summary>On the UI thread. The line moves the module by its height, so it does not come or go while a mouse button is down: a click or a drag would end somewhere else.</summary>
		private void ShowNoticeLine() {
			_timerNoticeLine.Stop();
			(string text,bool hasRefresh)=_apiStreamWatch?.GetNotice(GetModulesAsOf())??("",false);
			if((text=="")!=(_noticeLine.Notice=="") && Control.MouseButtons!=MouseButtons.None) {
				_timerNoticeLine.Start();
				return;
			}
			if(_noticeLine.SetNotice(text,hasRefresh,LayoutManager)) {
				LayoutManager.LayoutFormBoundsAndFonts(this);
				LayoutControls();
			}
		}

		///<summary>READS-ASOF: another module is shown, whose time is another. Nothing while this build reads nothing through the API.</summary>
		private void ShowNoticeLineOfModule() {
			if(_apiStreamWatch!=null) {
				ShowNoticeLine();
			}
		}

		///<summary>READS-ASOF: of every module that somebody sees, also in a window of its own or on the right side: the line speaks for the whole program. The CRM says by itself that it can't be read, and so do
		///the task lists and the mailbox, in their titles.</summary>
		private List<ApiShownAsOf> GetModulesAsOf() {
			return new ApiShownAsOf?[] {
				controlAppt.Visible ? controlAppt.ShownAsOf : null,
				controlFamily.Visible ? controlFamily.ShownAsOf : null,
				controlAccount.Visible ? controlAccount.ShownAsOf : null,
				controlTreat.Visible ? controlTreat.ShownAsOf : null,
				controlChart.Visible ? controlChart.ShownAsOf : null,
				controlImages.Visible ? controlImages.ShownAsOf : null,
				controlManage.Visible ? controlManage.ShownAsOf : null,
			}.Where(x => x!=null).Select(x => x!.Value).ToList();
		}

		private void ShowApiStreamState() {
			SetAlertsMenuText();
			_formAlerts?.RefreshLineStream();
			ShowNoticeLine();
		}

		///<summary>On any thread.</summary>
		private void ShowApiStreamLine() {
			try {
				BeginInvoke(ShowApiStreamState);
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
			EndMyTasks();//READS-TASKS B2
			EndMyAlerts();//B6
			EndEventSignals();
			_apiEventRefreshReports?.Dispose();
			_apiEventRefreshReports=null;
			_apiEventStream=null;
			if(_apiStreamWatch!=null) {
				_apiStreamWatch.Dispose();
				_apiStreamWatch=null;
				ShowApiStreamState();
			}
		}
	}
}
