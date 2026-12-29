// OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): the program's way to the billing runs in the OpenPMS API (BillingChargesClient) and
// the card processors' credentials (BillingCredentials). A call runs off the UI thread behind a progress window; a refusal, the API down, no API
// address or the feature not listed is told to the user and the caller gets nothing back. There is no fallback: the program no longer runs these
// itself. BillingRunWatcher asks for a started run's progress on a timer until it ends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Task=System.Threading.Tasks.Task;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	public static class BillingChargesL {
		///<summary>A client for this sign-in's session, or null when this computer has no OpenPMS API address.</summary>
		public static BillingChargesClient? CreateClient() {
			if(ApiConnection.GetAddress()==null) {
				return null;
			}
			return new BillingChargesClient(ApiConnection.GetSession,ApiConnection.GetCapabilities,ApiConnection.GetAddressText());
		}

		///<summary>Whether the API this computer signed in to lists the tool's feature (read when the session opened; false before, or with no address).
		///For notes in the windows only: a run asks the API itself.</summary>
		public static bool IsServedHere(BillingChargeTool billingChargeTool) {
			if(ApiConnection.GetAddress()==null) {
				return false;
			}
			return BillingChargesClient.IsServed(ApiConnection.GetCapabilities(),billingChargeTool);
		}

		///<summary>Runs func off the UI thread behind a progress window and returns true with its result; or tells the user why it could not be done
		///and returns false. actionRefused: gets the refusal, for a window that has to do something about it; null for none.</summary>
		public static bool TryRun<T>(BillingChargeTool billingChargeTool,string waitMessage,Func<BillingChargesClient,T> func,out T result,Action<ApiException>? actionRefused=null) {
			result=default!;
			BillingChargesClient? billingChargesClient=CreateClient();
			if(billingChargesClient==null) {
				MsgBox.Show(BillingChargesClient.GetNoAddressMessage(billingChargeTool));
				return false;
			}
			T resultRun=default!;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=waitMessage;
			progressWin.ActionMain=() => {
				resultRun=func(billingChargesClient);
			};
			try {
				progressWin.ShowDialog();
				result=resultRun;
				return true;
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: "+ex.ToLogLine());
				MsgBox.Show(BillingChargesClient.GetFailureMessage(ex,billingChargeTool,billingChargesClient.Address));
				actionRefused?.Invoke(ex);
				return false;
			}
		}

		///<summary>As a dynamic payment plan's window opens: the API issues the charges due up to today (issueDynamicPayPlanCharges), behind a progress
		///window. A plan that is not an open dynamic plan (409 not_open_dynamic) has none to issue and is passed over quietly; anything else that stops
		///it is told, and the window opens with the charges the plan has.</summary>
		public static void IssueDynamicPayPlanCharges(long payPlanNum) {
			BillingChargesClient? billingChargesClient=CreateClient();
			if(billingChargesClient==null) {
				MsgBox.Show(BillingChargesClient.GetNoAddressMessage(BillingChargeTool.PayPlanCharges)+"\r\n"
					+Lans.g("BillingChargesL","The plan opens with the charges it has."));
				return;
			}
			string idempotencyKey=BillingChargesClient.MakeIdempotencyKey(BillingChargesClient.FeaturePayPlanCharges,payPlanNum.ToString(),
				DateTimeOffset.UtcNow);
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=Lans.g("BillingChargesL","Asking the OpenPMS API for the plan's charges due...");
			progressWin.ActionMain=() => {
				billingChargesClient.IssueDynamicPayPlanCharges(payPlanNum,idempotencyKey);
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==BillingChargesClient.CodeNotOpenDynamic) {
				ApiLog.Write("OS-BILLING: payment plan "+payPlanNum+": "+ex.ToLogLine());
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: payment plan "+payPlanNum+": "+ex.ToLogLine());
				MsgBox.Show(BillingChargesClient.GetFailureMessage(ex,BillingChargeTool.PayPlanCharges,billingChargesClient.Address)+"\r\n"
					+Lans.g("BillingChargesL","The plan opens with the charges it has."));
			}
		}

		///<summary>The same while the window is being read, off its thread and with no message of its own. Returns what staff are to be told; "" for nothing.</summary>
		public static string IssueDynamicPayPlanChargesInBackground(long payPlanNum) {
			BillingChargesClient? billingChargesClient=CreateClient();
			string textOpens="\r\n"+Lans.g("BillingChargesL","The plan opens with the charges it has.");
			if(billingChargesClient==null) {
				return BillingChargesClient.GetNoAddressMessage(BillingChargeTool.PayPlanCharges)+textOpens;
			}
			try {
				billingChargesClient.IssueDynamicPayPlanCharges(payPlanNum,BillingChargesClient.MakeIdempotencyKey(BillingChargesClient.FeaturePayPlanCharges,payPlanNum.ToString(),DateTimeOffset.UtcNow));
				return "";
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: payment plan "+payPlanNum+": "+ex.ToLogLine());
				return ex.Status==409 && ex.Code==BillingChargesClient.CodeNotOpenDynamic ? ""
					: BillingChargesClient.GetFailureMessage(ex,BillingChargeTool.PayPlanCharges,billingChargesClient.Address)+textOpens;
			}
		}

		///<summary>PAYPLAN-PROJ (docs/specs/payplan-projection.md): a saved dynamic plan's charges to come from the API (listProjectedPayPlanCharges),
		///behind a progress window; or, when they cannot be read, why, with the note the window shows in their place (no message box: the issue call
		///as the window opens already says when the API is not answering).</summary>
		public static PayPlanProjection ReadPayPlanProjection(OpenPmsDentalBusiness.PayPlan payPlan) {
			BillingChargesClient? billingChargesClient=CreateClient();
			if(billingChargesClient==null) {
				return PayPlanProjections.MakeNoAddress();
			}
			PayPlanProjection? payPlanProjection=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=Lans.g("BillingChargesL","Asking the OpenPMS API for the plan's charges to come...");
			progressWin.ActionMain=() => {
				payPlanProjection=PayPlanProjections.Read(billingChargesClient,payPlan);
			};
			progressWin.ShowDialog();
			return payPlanProjection??PayPlanProjections.FromException(new ApiException(ApiOperations.ListProjectedPayPlanCharges.OperationId,0,"not_read","",
				"the schedule was not read"),billingChargesClient.Address);
		}

		#region Credentials
		///<summary>The program's copy of a card processor's credentials as the cache has it now (call before Save, and after DataValid.SetInvalid).
		///</summary>
		public static Dictionary<(long clinicNum,string name),string?> ReadCredentials(ProgramName programName) {
			Program? program=Programs.GetCur(programName);
			if(program==null) {
				return new Dictionary<(long clinicNum,string name),string?>();
			}
			return BillingCredentials.Read(programName,ProgramProperties.GetForProgram(program.ProgramNum));
		}

		///<summary>After the setup window saved the program's copy: sends what changed to the OpenPMS API, behind a progress window. Says so when it
		///could not be sent, and which saved ones could not be read; says nothing when nothing changed or the API takes no card processor credentials yet (logged).</summary>
		public static void SendCredentialChanges(ProgramName programName,long programNum,Dictionary<(long clinicNum,string name),string?> dictBefore) {
			if(OpenPmsDentalBusiness.Api.SetupLists.SetupListsApi.IsOn()) {//MA-ROUTE-2: saveProgramLink stored both copies.
				return;
			}
			ProgramProperties.RefreshCache();//The Save's rows, whether or not the window's invalidation refreshed the cache yet.
			Dictionary<(long clinicNum,string name),string?> dictAfter=ReadCredentials(programName);
			List<BillingCredentialChange> listChanges=BillingCredentials.GetChanges(dictBefore,dictAfter);
			List<(long clinicNum,string name)> listNotKnown=BillingCredentials.GetNotKnown(dictBefore,dictAfter);
			if(listChanges.Count==0 && listNotKnown.Count==0) {
				return;
			}
			if(ApiConnection.GetAddress()==null) {
				if(listChanges.Count==0) {
					return;//no OpenPMS API: nothing is charged there
				}
				ApiLog.Write("OS-BILLING: program link "+programNum+" credentials changed on a computer with no OpenPMS API address; not sent.");
				MsgBox.Show(BillingCredentials.GetNotSentText("this computer has no OpenPMS API address."));
				return;
			}
			Exception? exception=null;
			bool isServed=true;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=Lans.g("BillingChargesL","Sending the credentials to the OpenPMS API...");
			progressWin.ActionMain=() => {
				ApiSession apiSession=ApiConnection.GetSession();
				SystemCapabilities systemCapabilities=ApiConnection.GetCapabilities()
					??apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				if(!BillingCredentials.IsSendServed(systemCapabilities)) {
					isServed=false;
					return;
				}
				foreach(BillingCredentialChange billingCredentialChange in listChanges) {
					BillingCredentials.Send(apiSession,programNum,billingCredentialChange);
				}
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: "+ex.ToLogLine());
				exception=ex;
			}
			if(!isServed) {
				ApiLog.Write("OS-BILLING: program link "+programNum+" credentials not sent: the API does not run recurring charges yet.");
				return;
			}
			if(exception!=null && listChanges.Count>0) {
				string reason=exception is ApiUnavailableException apiUnavailableException ? apiUnavailableException.GetNoAnswerText(Lans.g("BillingChargesL","the OpenPMS API is not answering.")) : exception.Message;
				MsgBox.Show(BillingCredentials.GetNotSentText(reason));
			}
			if(listNotKnown.Count>0) {
				ApiLog.Write("OS-BILLING: program link "+programNum+" credentials not sent, as the saved ones can't be read: "+string.Join(",",listNotKnown.Select(x => x.name+" of clinic "+x.clinicNum))+".");
				MsgBox.Show(BillingCredentials.GetNotKnownText(listNotKnown,
					x => !PrefC.HasClinicsEnabled ? "" : x==0 ? Lans.g("BillingChargesL","Headquarters") : Clinics.GetAbbr(x)));
			}
		}

		///<summary>The OpenPMS API's test of the values typed in the window, for the line the window adds after its own test; "" when the API offers
		///no test of this processor (or none yet, or this computer has no address).</summary>
		public static string TestCredentials(ProgramName programName,long programNum,long clinicNum,IReadOnlyDictionary<string,string> dictValues) {
			if(!BillingCredentials.IsTestOffered(programName) || ApiConnection.GetAddress()==null) {
				return "";
			}
			string text="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.ShowCancelButton=false;
			progressWin.StartingMessage=Lans.g("BillingChargesL","Asking the OpenPMS API to test the credentials...");
			progressWin.ActionMain=() => {
				ApiSession apiSession=ApiConnection.GetSession();
				SystemCapabilities systemCapabilities=ApiConnection.GetCapabilities()
					??apiSession.Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
				if(!BillingCredentials.IsTestServed(systemCapabilities)) {
					return;
				}
				text=BillingCredentials.GetTestText(BillingCredentials.Test(apiSession,programNum,clinicNum,dictValues));
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: "+ex.ToLogLine());
				text=Lans.g("BillingChargesL","The OpenPMS API's test could not be run:")+" "+(ex is ApiUnavailableException
					? ex.GetNoAnswerText(Lans.g("BillingChargesL","the OpenPMS API is not answering.")) : ex.Message);
			}
			return text;
		}
		#endregion Credentials
	}

	///<summary>Asks for a billing run's progress (getBillingChargeRun) on a timer on the UI thread until it ends; each read on a worker thread. The
	///window shows each answer (actionUpdate) and what the run did once it ended (actionEnded). A read that fails is shown (actionError) and asked
	///again at the next tick: the run goes on in the API.</summary>
	public sealed class BillingRunWatcher:IDisposable {
		private readonly BillingChargesClient _billingChargesClient;
		private readonly Timer _timer;
		private readonly Action<WorkflowBillingChargeRun> _actionUpdate;
		private readonly Action<WorkflowBillingChargeRun> _actionEnded;
		private readonly Action<string> _actionError;
		private bool _isReading;
		private bool _isDisposed;

		public BillingRunWatcher(BillingChargesClient billingChargesClient,long runNum,Action<WorkflowBillingChargeRun> actionUpdate,
			Action<WorkflowBillingChargeRun> actionEnded,Action<string> actionError)
		{
			_billingChargesClient=billingChargesClient;
			RunNum=runNum;
			_actionUpdate=actionUpdate;
			_actionEnded=actionEnded;
			_actionError=actionError;
			_timer=new Timer();
			_timer.Interval=(int)BillingChargeRuns.PollInterval.TotalMilliseconds;
			_timer.Tick+=Timer_Tick;
		}

		public long RunNum { get; }

		///<summary>True until the run ended (or the watcher stopped).</summary>
		public bool IsWatching {
			get {
				return _timer.Enabled;
			}
		}

		public void Start() {
			_timer.Start();
		}

		///<summary>Asks the API to stop the run (cancelWorkflowRun) on a worker thread; the next read shows it stopped. Throws ApiException.</summary>
		public Task CancelAsync() {
			return Task.Run(() => _billingChargesClient.CancelRun(RunNum));
		}

		private async void Timer_Tick(object? sender,EventArgs e) {
			if(_isReading || _isDisposed) {
				return;
			}
			_isReading=true;
			try {
				WorkflowBillingChargeRun workflowBillingChargeRun=await Task.Run(() => _billingChargesClient.GetRun(RunNum));
				if(_isDisposed) {
					return;
				}
				_actionUpdate(workflowBillingChargeRun);
				if(BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
					_timer.Stop();
					_actionEnded(workflowBillingChargeRun);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: run "+RunNum+" read: "+ex.ToLogLine());
				if(!_isDisposed) {
					_actionError(ex is ApiUnavailableException ? ex.GetNoAnswerText(Lans.g("BillingChargesL","The OpenPMS API is not answering; the run goes on there. "
						+"Asking again...")) : ex.Message);
				}
			}
			catch(Exception ex) {
				ApiLog.Write("OS-BILLING: run "+RunNum+" read failed: "+ex.GetType().Name);
				if(!_isDisposed) {
					_timer.Stop();
					_actionError(Lans.g("BillingChargesL","The run's progress could not be read:")+" "+ex.Message);
				}
			}
			finally {
				_isReading=false;
			}
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			_timer.Stop();
			_timer.Tick-=Timer_Tick;
			_timer.Dispose();
		}
	}
}
