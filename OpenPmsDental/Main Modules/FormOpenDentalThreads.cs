using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using System.Xml;
using CodeBase;
using DataConnectionBase;
using Newtonsoft.Json;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	//Partial class file which houses all thread related business for FormOpenDental.
	public partial class FormOpenDental:FormODBase {
		#region Thread instances. Only keep an instance when necessary for guarding against re-entrace.
		///<summary>Add your thread instance to this list if you only want this thread to only be started once.</summary>
		private List<ODThread> _listOdThreadsRunOnce=new List<ODThread>();
		///<summary>Used internally to await for all threads to exit before attempting to restart.</summary>
		private List<NamedResetEvent> _listThreadExitWaitHandles=new List<NamedResetEvent>();
		private ODThread _odThreadDataConnectionLost;
		private ODThread _odThreadCrashedTableMonitor;
		private ODThread _odThreadMiddleTierConnectionLost;
		private ODThread _odThreadDataReaderNullMonitor;
		#endregion

		///<summary>Signal processing timer. Gets started in FormOpenDental.FormOpenDentalShown(), 
		///and should not be shut off unless signal polling frequency gets set to 0, or already was 0.
		///When enabled, high priority signals will always get processed. Low priority signals will get backlogged until _hasSignalProcessingPaused is false.</summary>
		private System.Windows.Forms.Timer timerSignals;

		///<summary>Starts or stops all local timers and threads that should be started and stopped.
		///Only starts signal timer if interval preference is set to non-zero value.
		///The Windows Forms timer is designed for use in a single-threaded environment which requires this method called from the main UI thread 
		///or marshal / invoke the call onto another thread.</summary>
		private void SetTimersAndThreads(bool doStart) {
			SetTimers(doStart);//The calling method is in charge of invoking or not invoking based on being inside main thread or not.
			SetThreads(doStart);//The calling method is in charge of invoking or not invoking based on being inside main thread or not.
		}

		///<summary>Starts or stops the local timers owned by FormOpenDental.
		///Only starts signal timer if interval preference is set to non-zero value.
		///The Windows Forms timer is designed for use in a single-threaded environment which requires this method called from the main UI thread 
		///or marshal / invoke the call onto another thread.</summary>
		private void SetTimers(bool doStart) {
			if(doStart) {
				timerTimeIndic.Start();
			}
			else {
				timerTimeIndic.Stop();
			}
		}

		///<summary>Either starts all possible threads owned by FormOpenDental or stops a select few threads which are safe to stop.
		///Some threads are not designed to be stopped once they've started.  E.g. heartbeat, data connection lost, etc.</summary>
		private void SetThreads(bool doStart) {
			//We need to lock this entire method because we can't have threads being added while threads are being removed at the same time.
			lock(_listThreadExitWaitHandles) {
				//Make sure our threads from last time are dead and gone.
				if(!_listThreadExitWaitHandles.IsNullOrEmpty()) {
					DateTime dateTimeStart=DateTime.Now;
					TimeSpan timeSpanTotalWait=TimeSpan.FromSeconds(30);
					//WaitAll will throw an exception when called from main thread. Instead we have to loop through each thread individually and WaitOne.
					for(int i=0; i<_listThreadExitWaitHandles.Count; i++) {
						//Accumulate total wait time over all threads and only allow a total of 30 seconds.
						int msRemaining=(int)timeSpanTotalWait.Subtract(DateTime.Now.Subtract(dateTimeStart)).TotalMilliseconds;
						//Always wait at least 1 ms.
						Logger.LogActionIfOverTimeLimit(
							$"Waiting to stop: {_listThreadExitWaitHandles[i].Name}",
							LogPath.Threads,
							() => { _listThreadExitWaitHandles[i].WaitOne(Math.Max(msRemaining,1)); }
						);					
					}
					_listThreadExitWaitHandles.Clear();
					Logger.LogToPath("Stopped threads",LogPath.Threads,LogPhase.Unspecified);
				}
				if(doStart) {
					Logger.LogToPath("Starting threads",LogPath.Threads,LogPhase.Unspecified);
					Logger.LogActionIfOverTimeLimit("BeginClaimReportThread",LogPath.Threads,() => BeginClaimReportThread());
					Logger.LogActionIfOverTimeLimit("BeginCanadianItransCarrierThread",LogPath.Threads,() => BeginCanadianItransCarrierThread());
					Logger.LogActionIfOverTimeLimit("BeginLogOffThread",LogPath.Threads,() => BeginLogOffThread());
					Logger.LogActionIfOverTimeLimit("BeginUpdateFormTextThread",LogPath.Threads,() => BeginUpdateFormTextThread());
					Logger.LogActionIfOverTimeLimit("BeginComputerHeartbeatThread",LogPath.Threads,() => BeginComputerHeartbeatThread());
					//OS-ALERTS (docs/specs/od-service-jobs-api.md, section 3): the clock check and the maintenance reminders are the OpenPMS API's alert
					//checks (ClockCheck, MaintenanceReminders); their threads are gone, with no fallback here.
					Logger.LogActionIfOverTimeLimit("CheckAlerts",LogPath.Threads,() => CheckAlerts(doRunOnThread: true));
					Logger.LogActionIfOverTimeLimit("BeginWorkflowAlertsThread",LogPath.Threads,() => BeginWorkflowAlertsThread());
					Logger.LogActionIfOverTimeLimit("BeginApiEventsThread",LogPath.Threads,() => BeginApiEventsThread());//API-EVENTS
					Logger.LogActionIfOverTimeLimit("BeginUpdateCheckThread",LogPath.Threads,() => BeginUpdateCheckThread());//UPDATE-CHECK
					Logger.LogActionIfOverTimeLimit("BeginPredetCatchUpThread",LogPath.Threads,() => BeginPredetCatchUpThread());//PREDET-CATCHUP
					Logger.LogActionIfOverTimeLimit("BeginCommlogsKeptThread",LogPath.Threads,() => BeginCommlogsKeptThread());//MA-ROUTE-TASKS
					Logger.LogActionIfOverTimeLimit("BeginPunchesThread",LogPath.Threads,() => BeginPunchesThread());//MA-ROUTE-ACCT
					Logger.LogActionIfOverTimeLimit("BeginCardResultsKeptThread",LogPath.Threads,() => BeginCardResultsKeptThread());//MA-ROUTE-LEDGER
					Logger.LogActionIfOverTimeLimit("BeginScheduleCopyThread",LogPath.Threads,() => BeginScheduleCopyThread());//READS-APPT
					Logger.LogToPath("Started threads",LogPath.Threads,LogPhase.Unspecified);
					return;
				}
				Logger.LogToPath("Stopping threads",LogPath.Threads,LogPhase.Unspecified);
				Enum.GetValues(typeof(FormODThreadNames)).Cast<FormODThreadNames>().ForEach(threadName => {
					switch(threadName) {
						//Do not kill these.
						case FormODThreadNames.RegKeyIsForTesting:
						case FormODThreadNames.ODServiceStarter:
						case FormODThreadNames.ComputerHeartbeat:
						case FormODThreadNames.RegistrationKeyIsDisabled:
						case FormODThreadNames.CrashedTableMonitor:
						case FormODThreadNames.DataConnectionLost:
						case FormODThreadNames.MiddleTierConnectionLost:
						case FormODThreadNames.LicenseAgreementSignature:
							break;
						//Kill these.
						case FormODThreadNames.CanadianItransCarrier:
						case FormODThreadNames.ClaimReport:
						case FormODThreadNames.LogOff:
						case FormODThreadNames.PunchesWaiting:
						case FormODThreadNames.CardResultsKept:
						case FormODThreadNames.ODServiceMonitor:
						case FormODThreadNames.Podium:
						case FormODThreadNames.ReplicationMonitor:
						case FormODThreadNames.UpdateFormText:
						case FormODThreadNames.WebSync:
						case FormODThreadNames.CheckAlerts:
						default:
							//Add these to our list so we can wait on them to exit before restarting the threads next time.
							_listThreadExitWaitHandles.AddRange(ODThread.QuitAsyncThreadsByGroupName(threadName.GetDescription()));
							break;
					}
				});
			}
		}

		///<summary>Checks to see if there is a thread running with the passed in group name. Will return true if there is or if a thread that is only set to run once has already ran. 
		///Will return false if no thread is running.</summary>
		private bool IsThreadAlreadyRunning(FormODThreadNames threadName) {
			if(_listOdThreadsRunOnce.Any(x => x.GroupName==threadName.GetDescription())) {
				return true;
			}
			List<ODThread> listThreads=ODThread.GetThreadsByGroupName(threadName.GetDescription());
			return !listThreads.IsNullOrEmpty();
		}		

		#region CanadianItransCarrierThread

		private void BeginCanadianItransCarrierThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.CanadianItransCarrier)) {
				return;
			}
			if(!CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canada
				return;
			}
			//Only an office whose default clearinghouse is ITRANS 2.0 with its response (ICD install) path set reads the carrier list.
			Clearinghouse clearinghouseDefault=Clearinghouses.GetDefaultDental();
			if(clearinghouseDefault==null || clearinghouseDefault.CommBridge!=EclaimsCommBridge.ITRANS2
				|| string.IsNullOrWhiteSpace(clearinghouseDefault.ResponsePath))
			{
				return;
			}
			ODThread odThread=new ODThread((int)TimeSpan.FromHours(1).TotalMilliseconds,(o) => {
				ItransNCpl.TryCarrierUpdate();
			});
			odThread.AddExceptionHandler((e) => e.DoNothing());
			odThread.GroupName=FormODThreadNames.CanadianItransCarrier.GetDescription();
			odThread.Name=FormODThreadNames.CanadianItransCarrier.GetDescription();
			odThread.Start();
		}

		#endregion
		#region CheckAlertsThread

		///<summary>May begin a thread that checks for alerts and update the main alerts tool bar menu.
		///Pass false to doRunOnThread if you want to run alerts on the main thread.</summary>
		private void CheckAlerts(bool doRunOnThread=false) {
			if(TaskReads.IsOn()) {//READS-TASKS B6: they start with the sign-in's stream and follow it
				CheckMyAlerts();
				return;
			}
			if(doRunOnThread && IsThreadAlreadyRunning(FormODThreadNames.CheckAlerts)) {
				return;
			}
			ODThread.WorkerDelegate getAlerts=new ODThread.WorkerDelegate((o) => {
				DateTime dtInactive=Security.DateTimeLastActivity.AddMinutes(PrefC.GetInt(PrefName.AlertInactiveMinutes));
				if(PrefC.GetInt(PrefName.AlertInactiveMinutes)!=0 && DateTime.Now>dtInactive) {
					return;//user has been inactive for a while, so stop checking alerts.
				}
				long clinicNumCur=Clinics.ClinicNum;
				long userNumCur=Security.CurUser.UserNum;
				//OS-ALERTS: inventory's low-stock and expiring alerts are the OpenPMS API's (InventoryAlerts); the program no longer refreshes them.
				Logger.LogToPath("",LogPath.Signals,LogPhase.Start);
				List<AlertItem> listAlertItemsForUser=AlertItems.GetAlertsItemsForUser(userNumCur,clinicNumCur);
				List<long> listNumsRead=AlertReads.RefreshForAlertNums(userNumCur,listAlertItemsForUser.Select(x => x.AlertItemNum).ToList()).Select(x => x.AlertItemNum).ToList();
				AlertLines alertLines=AlertLines.Make(listAlertItemsForUser,listNumsRead,userNumCur);
				this.InvokeIfRequired(() => {//so that _alertLines needs no lock
					_alertLines=alertLines;
					AddAlertsToMenu();
				});
			});
			if(!doRunOnThread) {
				getAlerts(null);
				return;
			}
			int checkAlertsIntervalMS=(int)CodeBase.ODTimeSpan.FromSeconds(PrefC.GetInt(PrefName.AlertCheckFrequencySeconds)).TotalMilliseconds;
			if(checkAlertsIntervalMS==0) {
				//Office has disabled alert checking. We won't periodically check alerts, but we will do it when the user does something alert related.
				return;
			}
			ODThread odThread=new ODThread(checkAlertsIntervalMS,getAlerts);
			odThread.AddExceptionHandler((ex) => ex.DoNothing());
			odThread.GroupName=FormODThreadNames.CheckAlerts.GetDescription();
			odThread.Name=FormODThreadNames.CheckAlerts.GetDescription();
			odThread.Start(true);
		}

		#endregion
		#region ClaimReportThread

		///<summary>If the local computer is the computer where claim reports are retrieved then this thread runs in the background and will retrieve
		///and import reports for the default clearinghouse or for clearinghouses where both the Payors field is not empty plus the Eformat matches the
		///region the user is in.  If an error is returned from the importation, this thread will silently fail.</summary>
		private void BeginClaimReportThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.ClaimReport)) {
				return;
			}
			if(PrefC.GetBool(PrefName.ClaimReportReceivedByService)) {
				return;
			}
			int claimReportRetrieveIntervalMS=(int)CodeBase.ODTimeSpan.FromMinutes(PrefC.GetInt(PrefName.ClaimReportReceiveInterval)).TotalMilliseconds;
			//CATCHUP-PROG (docs/specs/catch-up-program.md, section 2): a time of day (interval 0) used to run once and end the thread, so a sign-in
			//before the time retrieved nothing that day. The thread now looks every minute; the first run at sign-in is as before (it retrieves
			//when a set time was missed, and imports reports downloaded by hand), and later runs only when the set time has come.
			bool isTimeOfDayMode=claimReportRetrieveIntervalMS<=0;
			if(isTimeOfDayMode) {
				claimReportRetrieveIntervalMS=(int)TimeSpan.FromMinutes(1).TotalMilliseconds;
			}
			bool isFirstRun=true;
			ODThread odThread=new ODThread(claimReportRetrieveIntervalMS,(o) => {
				string claimReportComputer=PrefC.GetString(PrefName.ClaimReportComputerName);
				if(claimReportComputer=="" || claimReportComputer!=Dns.GetHostName()) {
					return;
				}
				bool isFirstRunNow=isFirstRun;
				isFirstRun=false;
				if(isTimeOfDayMode && !isFirstRunNow && !Clearinghouses.IsTimeToRetrieveReportsAutomatic()) {
					return;
				}
				//Only run for the selected clinic, if clinics are enabled. API-EVENTS: the OpenPMS API clearinghouse is skipped while the event stream
				//retrieves its reports (FormOpenDentalEvents); the timer stays its fallback.
				Clearinghouses.RetrieveReportsAutomatic(false,IsClaimReportSkipped);
			});
			odThread.AddExceptionHandler(ex => ex.DoNothing());
			odThread.GroupName=FormODThreadNames.ClaimReport.GetDescription();
			odThread.Name=FormODThreadNames.ClaimReport.GetDescription();
			odThread.Start();
		}

		#endregion
		#region ComputerHeartbeatThread

		private void BeginComputerHeartbeatThread() {
			if(_workstationHeartbeat!=null) {
				System.Threading.Tasks.Task.Run(() => ODException.SwallowAnyException(OpenPmsDentalBusiness.Eclaims.LegacySendRecovery.RunInBackground));//as with the first heartbeat below
				return;//READS-L5: sent since the program's start
			}
			if(IsThreadAlreadyRunning(FormODThreadNames.ComputerHeartbeat)) {
				return;
			}
			ODThread threadCompHeartbeat=new ODThread(180000,o => {//Every three minutes
				ODException.SwallowAnyException(() => {
					Computers.UpdateHeartBeat(ODEnvironment.MachineName,false);
					if(Security.CurUser!=null) {
						ActiveInstances.Upsert(Security.CurUser.UserNum,Computers.GetCur().ComputerNum,Process.GetCurrentProcess().Id);
					}
				});
				//LEGACY-SEND: what became of a claim's send that this computer could not tell the OpenPMS API: it stopped, or the API was away
				ODException.SwallowAnyException(OpenPmsDentalBusiness.Eclaims.LegacySendRecovery.RunInBackground);
			});
			threadCompHeartbeat.AddExceptionHandler((e) => e.DoNothing());
			threadCompHeartbeat.GroupName=FormODThreadNames.ComputerHeartbeat.GetDescription();
			threadCompHeartbeat.Name=FormODThreadNames.ComputerHeartbeat.GetDescription();
			threadCompHeartbeat.Start();
		}

		#endregion
		#region CrashedTableMonitorThread

		private void BeginCrashedTableMonitorThread(CrashedTableEventArgs e) {
			if(_odThreadCrashedTableMonitor!=null) {
				return;
			}
			_odThreadCrashedTableMonitor=new ODThread((o) => {
				string errorMessage=(string)e.Tag;
				Func<bool> funcShouldWindowClose=() => {
					if(DataConnection.IsTableCrashed(e.TableName)) {
						return false;//The table is still marked as crashed so do not close the Connection Lost window.
					}
					else {
						//We have detected that the table is no longer marked as crashed so let everyone know and then close the Connection Lost window.
						CrashedTableEvent.Fire(new CrashedTableEventArgs(false,e.TableName));
						return true;
					}
				};
				using FormConnectionLost FormCL=new FormConnectionLost(funcShouldWindowClose,ODEventType.CrashedTable,errorMessage,typeof(CrashedTableEvent));
				if(FormCL.ShowDialog()==DialogResult.Cancel) {
					ExitCode=108;//User decided to exit the program due to a crashed table UE.
					Environment.Exit(ExitCode);
					return;
				}
			});
			_odThreadCrashedTableMonitor.AddExceptionHandler((ex) => ex.DoNothing());
			_odThreadCrashedTableMonitor.AddExitHandler((ex) => _odThreadCrashedTableMonitor=null);
			_odThreadCrashedTableMonitor.GroupName=FormODThreadNames.CrashedTableMonitor.GetDescription();
			_odThreadCrashedTableMonitor.Name=FormODThreadNames.CrashedTableMonitor.GetDescription();
			_odThreadCrashedTableMonitor.Start();
		}

		#endregion
		#region DataConnectionLostThread

		private void BeginDataConnectionLostThread(DataConnectionEventArgs e) {
			if(_odThreadDataConnectionLost!=null) {
				return;
			}
			_odThreadDataConnectionLost=new ODThread((o) => {
				//Stop all appropriate threads and open the Connection Lost window.
				//It is not safe to stop timers at this point because we would need to invoke back over to the main thread which is waiting in a Join().
				Logger.LogToPath("Database connection lost",LogPath.Threads,LogPhase.Unspecified); 
				SetThreads(false);//Only stop threads because the main thread is locked waiting for this thread to finish, which means ticks cannot fire.
				string errorMessage=(string)e.Tag;
				Func<bool> funcTestConnection=() => {
					using(DataConnection dconn=new DataConnection()) {
						try {
							//Only a test: the event can come from any thread, also from one whose connection is a read-only or reporting server of its
							//own (docs/specs/db-connection-security.md section 5.1). So it never becomes the main (static) connection, nor this thread's
							//context, from which the exit handler below starts the program's threads again (SetThreads). For a loss on the main
							//connection the static connection already holds that string.
							dconn.TestConnectionString(e.ConnectionString,DataConnection.DBtype);
							//Tell everyone that the data connection has been found.
							Logger.LogToPath("Database connection restored",LogPath.Threads,LogPhase.Unspecified);
							DataConnectionEvent.Fire(new DataConnectionEventArgs(DataConnectionEventType.ConnectionRestored,true,e.ConnectionString));
						}
						catch(Exception ex) {
							ex.DoNothing();
							return false;//Data connection is still lost so do not close the Connection Lost window.
						}
					}
					return true;//Data connection has been found so close the Connection Lost window.
				};
				using FormConnectionLost FormCL=new FormConnectionLost(funcTestConnection,ODEventType.DataConnection,errorMessage);
				if(FormCL.ShowDialog()==DialogResult.Cancel) {
					//This is problematic because it causes DirectX to cause a UE but there doesn't seem to be a better way to close without using the database.
					ExitCode=106;//Connection to specified database has failed
					Environment.Exit(ExitCode);
					return;
				}
			});
			//Add exception handling just in case MySQL is unreachable at any point in the lifetime of this session.
			_odThreadDataConnectionLost.AddExceptionHandler((ex) => ex.DoNothing());
			_odThreadDataConnectionLost.AddExitHandler((ex) => {
				//Restart our threads no matter what happened.  If we're killing the program this won't matter anyway.
				SetThreads(true);//Start the threads because they were the only ones stopped, the timers were locked up via a Join() on the main thread.
				//Important that this only get set to null AFTER we have restarted the threads. This our re-entrance blocker at the top of this method.
				_odThreadDataConnectionLost=null;
			});
			_odThreadDataConnectionLost.GroupName=FormODThreadNames.DataConnectionLost.GetDescription();
			_odThreadDataConnectionLost.Name=FormODThreadNames.DataConnectionLost.GetDescription();
			_odThreadDataConnectionLost.Start();
		}

		#endregion
		#region DataReaderNullMonitorThread

		private void BeginDataReaderNullMonitorThread(DataReaderNullEventArgs e) {
			if(_odThreadDataReaderNullMonitor!=null) {
				return;
			}
			_odThreadDataReaderNullMonitor=new ODThread(o => {
				string errorMessage=(string)e.Tag;
				using FormConnectionLost FormCL=new FormConnectionLost(e.FuncRetryQuery,e.EventType,errorMessage,typeof(DataReaderNullEvent));
				if(FormCL.ShowDialog()==DialogResult.Cancel) {
					Environment.Exit(ExitCode);
					return;
				}
			});
			_odThreadDataReaderNullMonitor.AddExceptionHandler((ex) => ex.DoNothing());
			_odThreadDataReaderNullMonitor.AddExitHandler((ex) => _odThreadDataReaderNullMonitor=null);
			_odThreadDataReaderNullMonitor.GroupName=FormODThreadNames.DataReaderNullMonitor.GetDescription();
			_odThreadDataReaderNullMonitor.Name=FormODThreadNames.DataReaderNullMonitor.GetDescription();
			_odThreadDataReaderNullMonitor.Start();
		}

		#endregion DataReaderNullMonitorThread
		#region LogOffThread

		///<summary>Begins the thread that checks for a forced log off.</summary>
		private void BeginLogOffThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.LogOff)) {
				return;
			}
			ODThread odThread=new ODThread((int)TimeSpan.FromSeconds(15).TotalMilliseconds,(o) => { LogOffWorker(); });
			//Do not add an exception handler for the log off thread.  If it fails for any unhandled reason then the program should crash.
			odThread.GroupName=FormODThreadNames.LogOff.GetDescription();
			odThread.Name=FormODThreadNames.LogOff.GetDescription();
			odThread.Start();
		}

		///<summary>Thread set to run every 15 seconds. This interval must be longer than the interval of the timer in FormLogoffWarning (10s), or it will go into a loop.</summary>
		private void LogOffWorker() {
			int logOffTimerMins=0;//Default the automatic log off feature to off until the preference cache / MySQL can be reached.
			try {
				logOffTimerMins=PrefC.LogOffTimer;
			}
			catch(System.Data.Common.DbException ex) {
				//The thread in charge of this worker does not have an exception handler registered on purpose.
				//There are certain exceptions that can be thrown when accessing PrefC.LogOffTimer that should crash the program.
				//However, failing to communicate with MySQL should not cause the program to crash.
				ex.DoNothing();
			}
			if(logOffTimerMins==0) {
				return;
			}
			if(this.InvokeRequired) {
				//Invoke here as the following uses Application wide variables and accesses UI elements when logging off.
				this.Invoke(() => LogOffWorker());
				return;
			}
			for(int f=Application.OpenForms.Count-1;f>=0;f--) {//This checks if any forms are open that make us not want to automatically log off. Currently only FormTerminal is checked for.
				Form openForm;
				try {
					openForm=Application.OpenForms[f];
				}
				catch(Exception ex) {
					ex.DoNothing();//We have received a bug submission for an index out of range exception from the above line.
					continue;
				}
				//If anything is in progress we should halt the autologoff. After the window finishes, this will get hit after a maximum of 15 seconds and perform the auto-logoff.
				if(new List<string> { "FormTerminal", "FormProgress", "ProgressOD", "FormProgressAuto" }.Contains(openForm.Name)){
					return;
				}
			}
			//Warning.  When debugging this, the ActiveForm will be impossible to determine by setting breakpoints.
			//string activeFormText=Form.ActiveForm.Text;
			//If a breakpoint is set below here, ActiveForm will erroneously show as null.
			Form formActive=Form.ActiveForm;
			if(formActive==null) {//some other program has focus
				_formRecentlyOpenForLogoff=null;
				//Do not alter IsFormLogOnLastActive because it could still be active in background.
			}
			else if(formActive==this) {//main form active
				_formRecentlyOpenForLogoff=null;
				//User must have logged back in so IsFormLogOnLastActive should be false.
				_isFormLogOnLastActive=false;
			}
			else {//Some Open Dental dialog is active.
				if(formActive==_formRecentlyOpenForLogoff) {
					//The same form is active as last time, so don't add events again.
					//The active form will now be constantly resetting the dateTimeLastActivity.
				}
				else {//this is the first time this form has been encountered, so attach events and don't do anything else
					_formRecentlyOpenForLogoff=formActive;
					Security.DateTimeLastActivity=DateTime.Now;
					//Flag FormLogOn as the active form so that OD doesn't continue trying to log the user off when using the web service.
					if(formActive.GetType()==typeof(FormLogOn)) {
						_isFormLogOnLastActive=true;
					}
					else {
						_isFormLogOnLastActive=false;
					}
					return;
				}
			}
			DateTime dtDeadline=Security.DateTimeLastActivity+CodeBase.ODTimeSpan.FromMinutes(logOffTimerMins);
			//Debug.WriteLine("Now:"+DateTime.Now.ToLongTimeString()+", Deadline:"+dtDeadline.ToLongTimeString());
			if(DateTime.Now<dtDeadline) {
				return;
			}
			if(Security.CurUser==null) {//nobody logged on
				return;
			}
			//The above check works unless using web service.  With web service, CurUser is not set to null when FormLogOn is shown.
			if(_isFormLogOnLastActive) {//Don't try to log off a user that is already logged off.
				return;
			}
			DateTime dateTimeWarned=DateTime.Now;
			FrmLogoffWarning frmLogOffWarning=new FrmLogoffWarning();
			frmLogOffWarning.ShowDialog();
			if(!frmLogOffWarning.IsDialogOK || _dateTimeDictationActivity>dateTimeWarned) {//SCRIBE-1: or they speak a dictation, with no hand for Cancel
				Security.DateTimeLastActivity=DateTime.Now;
				return;//user hit cancel, so don't log off
			}
			LogOffByItself();
		}

		///<summary>Set while the program logs the user off by itself, until the log-on window comes (FinishLogOff): who signs in there can be logged off anew.</summary>
		private object _logOffByItself;

		///<summary>The program logs the user off without being asked: their time ran out, or Windows was locked. Returns at once. Call it on the main UI thread.</summary>
		private void LogOffByItself() {
			object logOffByItself=new object();
			if(Interlocked.CompareExchange(ref _logOffByItself,logOffByItself,null)!=null) {
				return;//the one before is still closing the windows
			}
			long generationSignIn=OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn();
			//User could be working outside of OD and the Log On window will never become "active" so we set it here for a fail safe.
			_isFormLogOnLastActive=true;
			//We are on the main UI thread.
			//Launch the LogOffNow() inside a new thread so that we can leave the UI thread to allow other invoke calls to execute inside LogOffNow().
			//Invoke calls which are nested are delayed until the parent invoke finishes.
			//We need form Close() to cause ShowDialog() to return immediately instead of after leaving LogOffNow(). On this thread a message that a window shows as it closes would also hold up
			//the log-off until somebody answers it.
			ODThread thread=new ODThread((o) => {
				try {
					LogOffNow(true);
					if(generationSignIn==OpenPmsDentalBusiness.Api.ApiConnection.GetGenerationSignIn()) {
						Logger.WriteLine("The program did not log the user off by itself: a window stayed open.","LogOff");
					}
				}
				catch(Exception ex) {//its text can name what was on the screen
					ODException.SwallowAnyException(() => Logger.WriteLine("The program's own log-off ended with "+ex.GetType().Name+".","LogOff"));
				}
				finally {
					Interlocked.CompareExchange(ref _logOffByItself,null,logOffByItself);//not one that began since
				}
			});
			thread.Start();
		}

		#endregion
		#region MiddleTierConnectionMonitorThread

		private void BeginMiddleTierConnectionMonitorThread(MiddleTierConnectionEventArgs e) {
			if(_odThreadMiddleTierConnectionLost!=null) {
				return;
			}
			RemotingClient.HasMiddleTierConnectionFailed=true;
			_odThreadMiddleTierConnectionLost=new ODThread((o) => {
				//Stop all appropriate threads and open the Connection Lost window.
				//It is not safe to stop timers at this point because we would need to invoke back over to the main thread which is waiting in a Join().
				Logger.LogToPath("Middle-Tier connection lost",LogPath.Threads,LogPhase.Unspecified);
				SetThreads(false);//Only stop threads because the main thread is locked waiting for this thread to finish, which means ticks cannot fire.
				string errorMessage=(string)e.Tag;
				Func<bool> funcShouldWindowClose=() => {
					//Very simple MiddleTier communication, small payload.
					if(RemotingClient.IsMiddleTierAvailable()) {
						//Tell everyone that the Middle Tier is back online.
						RemotingClient.HasMiddleTierConnectionFailed=false;
						Logger.LogToPath("Middle-Tier connection restored",LogPath.Threads,LogPhase.Unspecified);
						MiddleTierConnectionEvent.Fire(new MiddleTierConnectionEventArgs(true));
						return true;//Middle Tier is back online so close the Connection Lost window.
					}
					else {
						return false;//Middle Tier is not back online yet so don't close the Connection Lost window.
					}
				};
				using FormConnectionLost FormCL=new FormConnectionLost(funcShouldWindowClose,ODEventType.MiddleTierConnection,errorMessage
					,typeof(MiddleTierConnectionEvent));
				//Halt the thread here until clicking 'Retry' is successful, clicking 'Exit Program', or an event fires indicating connection is back.
				if(FormCL.ShowDialog()==DialogResult.Cancel) {
					//This is problematic because it causes DirectX to cause a UE but there doesn't seem to be a better way to close without using the database.
					ExitCode=107;//Connection to the Middle Tier has failed
					Environment.Exit(ExitCode);
					return;
				}
			});
			_odThreadMiddleTierConnectionLost.AddExceptionHandler((ex) => ex.DoNothing());
			_odThreadMiddleTierConnectionLost.AddExitHandler((ex) => {
				_odThreadMiddleTierConnectionLost=null;
				//Restart our threads no matter what happened.  If we're killing the program this won't matter anyway.
				SetThreads(true);//Start the threads because they were the only ones stopped, the timers were locked up via a Join() on the main thread.
			});
			_odThreadMiddleTierConnectionLost.GroupName=FormODThreadNames.MiddleTierConnectionLost.GetDescription();
			_odThreadMiddleTierConnectionLost.Name=FormODThreadNames.MiddleTierConnectionLost.GetDescription();
			_odThreadMiddleTierConnectionLost.Start();
		}

		#endregion
		#region ODServiceStarterThread

		///<summary>Spawns a thread that attempts to start this program's own services (ServicesHelper.GetServicesToStart). Open Dental's
		///services, whose names start with ProgramNames.LegacyServicePrefix, are never started.</summary>
		private void BeginODServiceStarterThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.ODServiceStarter)) {
				return;
			}
			ODThread odThread=new ODThread((o) => {
				if(PrefC.GetString(PrefName.WebServiceServerName)!="" && ODEnvironment.IdIsThisComputer(PrefC.GetString(PrefName.WebServiceServerName))) {
					//An InvalidOperationException can get thrown if services could not start.  E.g. current user is not running the program as an
					//administrator.	We do not want to halt the startup sequence here.  If we want to notify customers of a downed service, there needs to
					//be an additional monitoring service installed.
					ServicesHelper.StartServices(ServicesHelper.GetServicesToStart());
				}
			});
			//If the thread that attempts to start the services fails for any reason, silently fail.
			odThread.AddExceptionHandler(ex => ex.DoNothing());
			odThread.GroupName=FormODThreadNames.ODServiceStarter.GetDescription();
			odThread.Name=FormODThreadNames.ODServiceStarter.GetDescription();
			odThread.Start(true);
		}

		///<summary>Spawns a thread that attempts to start the Patient Dashboard.</summary>
		private void BeginODDashboardStarterThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.Dashboard)) {
				return;
			}
			ODThread odThread=new ODThread((o) => {
				RefreshMenuDashboards();
				if(Security.CurUser!=null) {
					InitDashboards(Security.CurUser.UserNum);
				}
			});
			//If the thread that attempts to start Open Dental dashboard fails for any reason, silently fail.
			odThread.AddExceptionHandler(ex => {
				if(!OpenPmsDentalBusiness.Api.PatientsArea.DashboardReads.IsToStayClosed(ex)) {
					OpenPmsDentalBusiness.Api.ApiLog.Write("The Patient Dashboard was not opened at sign-in: "+ex.GetType().Name);
					return;
				}
				if(Security.CurUser!=null && Security.CurUser.UserNum!=0) {//Defensive to ensure all Patient Dashboard userprefs are not deleted.
					UserOdPrefs.DeleteForValueString(Security.CurUser.UserNum,UserOdFkeyType.Dashboard,string.Empty);//All Dashboard userodprefs for this user.
					DataValid.SetInvalid(InvalidType.UserOdPrefs);
				}
			});
			odThread.GroupName=FormODThreadNames.Dashboard.GetDescription();
			odThread.Name=FormODThreadNames.Dashboard.GetDescription();
			odThread.Start(true);
		}

		#endregion
		#region PlaySoundsThread

		///<summary>Begins a thread that will play sounds based on the given signals.</summary>
		private void BeginPlaySoundsThread(List<SigMessage> listSigMessages) {
			//Do not check if the thread is already running. If there are more sounds to play, play them. 
			ODThread odThread=new ODThread((o) => PlaySoundsWorker(listSigMessages));
			odThread.AddExceptionHandler((e) => e.DoNothing());
			odThread.GroupName=FormODThreadNames.PlaySounds.GetDescription();
			odThread.Name=FormODThreadNames.PlaySounds.GetDescription();
			odThread.Start();
		}

		private void PlaySoundsWorker(List<SigMessage> listSigMessages) {
			//loop through each signal
			foreach(SigMessage sigMessage in listSigMessages) { 
				if(sigMessage.AckDateTime.Year > 1880) {
					continue;//don't play any sounds for acks.
				}
				//play all the sounds.
				List<SigElementDef> listSigElementDefs=SigElementDefs.GetDefsForSigMessage(sigMessage);
				foreach(SigElementDef sigElement in listSigElementDefs) {
					if(sigElement.Sound=="") {
						continue;
					}
					ODException.SwallowAnyException(() => {
						byte[] rawData=Convert.FromBase64String(sigElement.Sound);
						SoundHelper.PlaySoundSync(rawData);//sound will finish playing before thread continues
					});
				}
				Thread.Sleep(1000);//pause 1 second between signals.
			}
		}

		#endregion
		//OS-VENDOR (docs/specs/od-service-jobs-api.md, section 5): Podium's review invitations are the OpenPMS API's PodiumInvitations job; the
		//program's Podium thread is gone.
		#region ShutdownThread

		///<summary>Begins a thread that shutsdown Open Dental.</summary>
		private void BeginShutdownThread() {
			//If this thread is already running, do not start another one.
			if(IsThreadAlreadyRunning(FormODThreadNames.Shutdown)) {
				return;
			}
			ODThread odThread=new ODThread((o) => {
				Thread.Sleep(15000);//15 seconds
				CloseOpenForms(true);
				this.Invoke(Application.Exit);
			});
			//Do not add an exception handler for the shutdown thread.  If it fails for any unhandled reason then the program should crash.
			odThread.GroupName=FormODThreadNames.Shutdown.GetDescription();
			odThread.Name=FormODThreadNames.Shutdown.GetDescription();
			odThread.Start();
		}

		#endregion
		#region TasksThread

		///<summary>Begins a thread that handles all tasks from signals. Only call within signal processing.</summary>
		private void BeginTasksThread(List<Signalod> listSignalTasks,List<long> listEditedTaskNums) {
			if(TaskReads.IsOn()) {//READS-TASKS B2: the user's tasks come by the events; here only the open windows and lists
				RefreshOpenTasksOrPopupNewTasks(listSignalTasks,null,null,null);
				return;
			}
			//Do not call IsThreadAlreadyRunning(FormODThreadNames.Tasks) here.
			//Allow this thread to re-enter in the rare case that a subsequent run is required while the first run is still busy.
			//We don't want to miss the specific input that belongs to the second run.
			//SamO and Luke made this decision as it retains previous behavior.			
			ODThread threadTasks=new ODThread(new ODThread.WorkerDelegate((o) => {
				List<TaskNote> listRefreshedTaskNotes=null;
				List<UserOdPref> listBlockedTaskLists=null;
				//JM: Bug fix, but we do not know what would cause Security.CurUser to be null. Worst case task wont show till next signal tick.
				long userNumCur=Security.CurUser?.UserNum??0;
				List<OpenPmsDentalBusiness.Task> listRefreshedTasks=Tasks.GetNewTasksThisUser(userNumCur,Clinics.ClinicNum,listEditedTaskNums);
				if(listRefreshedTasks.Exists(x => TaskReads.GetInfo(x)==null)) {//MA-ROUTE-TASKS: the OpenPMS API says these with the task
					listRefreshedTaskNotes=TaskNotes.GetForTasks(listRefreshedTasks.Select(x => x.TaskNum).ToList());
					listBlockedTaskLists=UserOdPrefs.GetByUserAndFkeyType(userNumCur,UserOdFkeyType.TaskListBlock);
				}
				this.Invoke((() => HandleRefreshedTasks(listSignalTasks,listEditedTaskNums,listRefreshedTasks,listRefreshedTaskNotes,
					listBlockedTaskLists)));
			}));
			threadTasks.AddExceptionHandler((e) => e.DoNothing());
			threadTasks.GroupName=FormODThreadNames.Tasks.GetDescription();
			threadTasks.Name=FormODThreadNames.Tasks.GetDescription();
			threadTasks.Start();
		}

		#endregion
		#region UpdateFormTextThread

		///<summary>Begins a thread that updates the title text if necessary in the case of an update. Always rounds down so as not to give users 
		///the impression that there is more time than there really is until the update.</summary>
		private void BeginUpdateFormTextThread() {
			if(IsThreadAlreadyRunning(FormODThreadNames.UpdateFormText)) {
				return;
			}
			ODThread odThreadUpdateFormText=new ODThread((int)TimeSpan.FromSeconds(1).TotalMilliseconds,(o) => {
				//The Form.Text property is thead safe. Will invoke as a safety precaution still as the assignment will be nearly instant.
				this.Invoke(() => {
					string mainTitleText=PatientL.GetMainTitleSamePat();
					this.Text=mainTitleText;
				});
			});
			odThreadUpdateFormText.AddExceptionHandler((e) => e.DoNothing());
			odThreadUpdateFormText.GroupName=FormODThreadNames.UpdateFormText.GetDescription();
			odThreadUpdateFormText.Name=FormODThreadNames.UpdateFormText.GetDescription();
			odThreadUpdateFormText.Start();
		}

		#endregion
		//The ApiEvents thread, which polled the database for Open Dental's local REST API subscriptions, was removed with the API.

		///<summary>A list of the names and group names for all threads spawned from FormOpenDental.</summary>
		public enum FormODThreadNames {
			[Obsolete]
			CacheFillForFees,
			CanadianItransCarrier,
			CheckAlerts,
			ClaimReport,
			ComputerHeartbeat,
			CrashedTableMonitor,
			DataConnectionLost,
			///<summary>Not used. The thread that filled the EHR code list from Open Dental's EHR.dll was removed with that hook. Kept so the later values
			///keep their numbers.</summary>
			[Obsolete]
			EhrCodeList,
			///<summary>DEPRECATED. This thread now runs from Open Dental Service solution</summary>
			EnableAdditionalFeatures,
			LicenseAgreementSignature,
			LogOff,
			MiddleTierConnectionLost,
			ODServiceMonitor,
			ODServiceStarter,
			PlaySounds,
			Podium,
			RegKeyIsForTesting,
			ReplicationMonitor,
			Shutdown,
			Tasks,
			///<summary>Not used. The time check's thread was removed by OS-ALERTS: the OpenPMS API's ClockCheck checks the database server's clock. Kept
			///so the later values keep their numbers.</summary>
			[Obsolete]
			TimeSync,
			UpdateFormText,
			WebSync,
			Dashboard,
			RegistrationKeyIsDisabled,
			DataReaderNullMonitor,
			///<summary>Not used. The vendor job host's thread was removed by CATCHUP-PROG (owner, 2026-12-13: no periodic work on practice computers;
			///docs/specs/catch-up-program.md, section 5). Kept so the later values keep their numbers.</summary>
			[Obsolete]
			VendorJobs,
			///<summary>Not used. The maintenance reminders' thread was removed by OS-ALERTS: the OpenPMS API's MaintenanceReminders raises them. Kept so
			///the later values keep their numbers.</summary>
			[Obsolete]
			MaintenanceReminders,
			///<summary>API-2: the poll of the OpenPMS API's open workflow alerts (docs/specs/openpms-api-mode.md, 3.7.1).</summary>
			WorkflowAlerts,
			///<summary>UPDATE-CHECK: the check for a newer published build every UpdateCheckMinutes (docs/specs/update-check.md, section 5).</summary>
			UpdateCheck,
			///<summary>PREDET-CATCHUP: the deferred predeterminations due across patients, run once at sign-in (docs/specs/catch-up-program.md, section 4).
			///</summary>
			PredetCatchUp,
			///<summary>MA-ROUTE-ACCT: sends the punches that wait on this computer for the OpenPMS API.</summary>
			PunchesWaiting,
			///<summary>MA-ROUTE-LEDGER: sends the card companies' answers that this computer keeps to the OpenPMS API.</summary>
			CardResultsKept,
			///<summary>READS-APPT: keeps the copy of the schedule on this computer (docs/specs/schedule-copy.md).</summary>
			ScheduleCopy
		}
	}
}
