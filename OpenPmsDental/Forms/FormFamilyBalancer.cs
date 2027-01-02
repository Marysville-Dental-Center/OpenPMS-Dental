using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Misc;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	///<summary>The Family Balancer (Database Maintenance). OS-BILLING (docs/specs/od-service-jobs-api.md, section 7): each of the four tools is a run in
	///the OpenPMS API (runFamilyBalancer), shown here until it ends (getBillingChargeRun); its button stops it (cancelWorkflowRun). The API checks
	///SecurityAdmin on every run. With the feature not listed the run is refused; the program never balances families itself.</summary>
	public partial class FormFamilyBalancer:FormODBase {
		private readonly BackupBefore _backupBefore=new BackupBefore();//READS-SETUP
		///<summary>Setting this field before loading the window will cause all tools within to perform their functions against the family of this PatNum only.</summary>
		public long PatNum;
		///<summary>A detailed log of everything that has happened since this window has been opened. Useful if the user wants to make a log file out of what happened.</summary>
		private StringBuilder _stringBuilderLog=new StringBuilder();
		///<summary>The run going on in the API, null when none.</summary>
		private BillingRunWatcher _billingRunWatcher;
		///<summary>The button of the tool running, null when none.</summary>
		private UI.Button _butRunning;
		///<summary>The run's output lines shown so far.</summary>
		private int _countOutputShown;

		public FormFamilyBalancer() {
			InitializeComponent();
			InitializeLayoutManager();
			labelProgress.Text="";
			labelPayments.Text="";
			datePickerIncomeTransferDate.Value=DateTime.Now;
			datePickerIncomeTransferDate.MaxDate=DateTime.Now;//Users can only pick dates in the past.
			datePickerAsOfDate.Value=DateTime.Now;
			datePickerChangedSinceDate.Value=DateTime.Now.AddDays(-14);//Designed for bi-weekly usage.
		}

		private void FormFamilyBalancer_Load(object sender,EventArgs e) {
			labelProgress.Text="";//Idle: no run yet.
			labelPayments.Text="";
			if(PatNum > 0) {
				this.Text+=" - "+Lan.g(this,"Single Family Mode");
				butConfigureAuto.Visible=false;
			}
			comboOverpayPayType.Items.AddDefs(Defs.GetDefsForCategory(DefCat.PaymentTypes,true));
		}

		private void SetEnabledOnInteractableControls(bool isEnabled) {
			//Date Pickers
			datePickerIncomeTransferDate.Enabled=isEnabled;
			datePickerAsOfDate.Enabled=isEnabled;
			datePickerAsOfDateRecreate.Enabled=isEnabled;
			datePickerChangedSinceDate.Enabled=isEnabled;
			//Check Boxes
			checkDeleteTransfers.Enabled=isEnabled;
			checkDeleteTransfersRecreate.Enabled=isEnabled;
			checkChangedSinceDate.Enabled=isEnabled;
			//Buttons
			butRigorous.Enabled=isEnabled;
			butFIFO.Enabled=isEnabled;
			butRecreate.Enabled=isEnabled;
			butOverpay.Enabled=isEnabled;
			//Labels
			labelAsOfDate.Enabled=isEnabled;
			labelAsOfDateRecreate.Enabled=isEnabled;
			labelAsOfDateDesc.Enabled=isEnabled;
			labelAsOfDateDescRecreate.Enabled=isEnabled;
			labelChangedSinceDate.Enabled=isEnabled;
			labelDeleteTransfers.Enabled=isEnabled;
			labelDeleteTransfersRecreate.Enabled=isEnabled;
			labelIncomeTransferDate.Enabled=isEnabled;
			labelIncomeTransferDateDesc.Enabled=isEnabled;
			//Changed Since Date controls are special and need to be disabled if their corresponding check box is not checked and calling method is enabling interactable controls.
			if(isEnabled && !checkChangedSinceDate.Checked) {
				datePickerChangedSinceDate.Enabled=false;
				labelChangedSinceDate.Enabled=false;
			}
		}

		#region The run in the API
		///<summary>The word on the tool's button: "Rigorous", "FIFO", "Recreate", "Overpay".</summary>
		private string GetToolWord(UI.Button button) {
			if(button==butRigorous) {
				return "Rigorous";
			}
			if(button==butFIFO) {
				return "FIFO";
			}
			if(button==butRecreate) {
				return "Recreate";
			}
			return "Overpay";
		}

		///<summary>Asks the API for the run and shows it until it ends. The other tools wait; this tool's button stops it.</summary>
		private void StartRun(UI.Button button,WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			string problem=FamilyBalancerRuns.Check(workflowFamilyBalancerRequest,DateTime.Today);
			if(problem!="") {
				MsgBox.Show(this,problem);
				return;
			}
			string idempotencyKey=BillingChargesClient.MakeIdempotencyKey(BillingChargesClient.FeatureFamilyBalancer,
				workflowFamilyBalancerRequest.Tool+"-"+(workflowFamilyBalancerRequest.PatNum??0),DateTimeOffset.UtcNow);
			BillingChargesClient billingChargesClient=null;
			if(!BillingChargesL.TryRun(BillingChargeTool.FamilyBalancer,Lan.g(this,"Asking the OpenPMS API to run the Family Balancer..."),x => {
					billingChargesClient=x;
					return x.RunFamilyBalancer(workflowFamilyBalancerRequest,idempotencyKey);
				},out WorkflowBillingChargeRun workflowBillingChargeRun))
			{
				return;
			}
			textOutput.Clear();
			_countOutputShown=0;
			progressBarTransfer.Value=0;
			//Disable the UI so that it cannot change while the run goes on; the tool's own button stays, to stop it.
			SetEnabledOnInteractableControls(false);
			_butRunning=button;
			button.Enabled=true;
			button.Text=FamilyBalancerRuns.GetButtonText(GetToolWord(button),true);
			AddOutput(new List<string> { "======================================================================",
				GetToolWord(button)+" started in the OpenPMS API at "+DateTime.Now,
				"======================================================================" });
			ShowRun(workflowBillingChargeRun);
			if(BillingChargeRuns.IsEnded(workflowBillingChargeRun)) {
				Ended(workflowBillingChargeRun);
				return;
			}
			_billingRunWatcher=new BillingRunWatcher(billingChargesClient,workflowBillingChargeRun.RunNum,ShowRun,Ended,x => labelProgress.Text=x);
			_billingRunWatcher.Start();
		}

		private void ShowRun(WorkflowBillingChargeRun workflowBillingChargeRun) {
			int total=Math.Max(0,workflowBillingChargeRun.Total);
			int done=Math.Max(0,Math.Min(workflowBillingChargeRun.Done,total));
			progressBarTransfer.Maximum=Math.Max(1,total);
			progressBarTransfer.Value=Math.Min(done,progressBarTransfer.Maximum);
			//Use the StringFormat N0 so that commas show for larger numbers.
			labelProgress.Text=workflowBillingChargeRun.State==BillingChargeRuns.StateQueued
				? BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"families")
				: $"{done:N0} / {total:N0}";
			labelPayments.Text=$"{(workflowBillingChargeRun.PaymentsMade??0):N0} New Payments";
			List<string> listLines=BillingChargeRuns.GetNewOutputLines(workflowBillingChargeRun,_countOutputShown);
			_countOutputShown=(workflowBillingChargeRun.Output??new List<string>()).Count;
			AddOutput(listLines);
		}

		///<summary>The run ended: how, the API's message, and every tool free again.</summary>
		private void Ended(WorkflowBillingChargeRun workflowBillingChargeRun) {
			_billingRunWatcher?.Dispose();
			_billingRunWatcher=null;
			List<string> listLines=new List<string> { "======================================================================" };
			listLines.Add(BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"families")+" "+DateTime.Now);
			string message=BillingChargeRuns.GetMessage(workflowBillingChargeRun);
			if(message!="") {
				listLines.Add(message);
			}
			listLines.Add("======================================================================");
			AddOutput(listLines);
			labelProgress.Text=workflowBillingChargeRun.State==BillingChargeRuns.StateSucceeded ? "Done"
				: BillingChargeRuns.GetProgressText(workflowBillingChargeRun,"families");
			if(_butRunning!=null) {
				_butRunning.Text=FamilyBalancerRuns.GetButtonText(GetToolWord(_butRunning),false);
			}
			_butRunning=null;
			SetEnabledOnInteractableControls(true);
		}

		///<summary>Adds lines to the output box and the log; the box keeps the last 1000 lines (the UI slows down with more).</summary>
		private void AddOutput(List<string> listLines) {
			if(listLines.Count==0) {
				return;
			}
			StringBuilder stringBuilderOutput=new StringBuilder();
			for(int i=0;i<listLines.Count;i++) {
				stringBuilderOutput.AppendLine(listLines[i]);
				_stringBuilderLog.AppendLine(listLines[i]);
			}
			if(textOutput.TextLength > 0) {
				textOutput.AppendText("\r\n");
			}
			textOutput.AppendText(stringBuilderOutput.ToString().Trim());
			int lineCount=textOutput.Lines.Length;
			int lineLimit=1000;
			if(lineCount > lineLimit) {
				string[] stringArrayNewLines=new string[lineLimit];
				Array.Copy(textOutput.Lines,lineCount-lineLimit,stringArrayNewLines,0,lineLimit);
				textOutput.Lines=stringArrayNewLines;
			}
			//Automatically put the cursor at the end of the text box which will automatically scroll the most recent content into view.
			textOutput.SelectionStart=Math.Max(0,textOutput.Text.Length-1);
			textOutput.SelectionLength=0;
		}

		///<summary>A tool's button while its run goes on: asks the API to stop it between families. The next read shows it stopped.</summary>
		private async void StopRun() {
			try {
				if(_billingRunWatcher==null || _butRunning==null) {
					return;
				}
				_butRunning.Enabled=false;
				labelProgress.Text=Lan.g(this,"Asking the OpenPMS API to stop...");
				await _billingRunWatcher.CancelAsync();
			}
			catch(ApiException ex) {
				ApiLog.Write("OS-BILLING: Family Balancer stop: "+ex.ToLogLine());
				labelProgress.Text=Lan.g(this,"The run could not be stopped:")+" "+ex.Message;
			}
			finally {
				if(!IsDisposed && _butRunning!=null) {
					_butRunning.Enabled=true;
				}
			}
		}

		///<summary>True when the click was on the running tool (it stops) or another tool while one runs (refused): the caller does nothing more.</summary>
		private bool IsHandledWhileRunning(UI.Button button,string refusal) {
			if(_billingRunWatcher==null) {
				return false;
			}
			if(button==_butRunning) {
				StopRun();
				return true;
			}
			MsgBox.Show(this,refusal);
			return true;
		}
		#endregion The run in the API

		#region Income Transfers

		///<summary>Before transfers are deleted: staff read how many, and which payments stay. False when nothing is to be run, or the API does not look at the amounts, which was said.</summary>
		private bool MayDeleteTransfers(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			string problem=FamilyBalancerRuns.Check(workflowFamilyBalancerRequest,DateTime.Today);
			if(problem!="") {
				MsgBox.Show(this,problem);
				return false;
			}
			if(!BillingChargesL.TryRun(BillingChargeTool.FamilyBalancer,Lan.g(this,"Looking for the income transfers..."),x => x.PreviewFamilyBalancer(workflowFamilyBalancerRequest),
				out FamilyBalancerPreview familyBalancerPreview))
			{
				return false;
			}
			if(MessageBox.Show(this,FamilyBalancerRuns.GetDeleteQuestion(familyBalancerPreview),Text,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
				return false;
			}
			//Purposefully give a warning message that the user has to say No to in order to continue. Make sure they read it and understand.
			return IsBackupDecided();
		}

		///<summary>Before transfers are deleted. False when the user goes to make a backup first.</summary>
		private bool IsBackupDecided() {
			if(OpenPmsDentalBusiness.Api.SecurityArea.ServerBackups.IsOn()) {//READS-SETUP: the server's backups are looked at
				return _backupBefore.TryBefore(OpenPmsDentalBusiness.Api.SecurityArea.ServerBackups.StepFamilyBalancer);
			}
			return !MsgBox.Show(this,MsgBoxButtons.YesNo,"Data may be deleted due to 'Delete All Transfers' being checked.\r\n"
				+"Would you like to go make a manual backup first?");
		}

		private bool IsValidIncomeTransferUI(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			//FormIncomeTransferManage requires PaymentCreate to run.
			//This form requires SecurityAdmin to open, and although rare, a SecuirtyAdmin doesn't have to have PaymentCreate permission.
			if(!Security.IsAuthorized(EnumPermType.PaymentCreate,datePickerIncomeTransferDate.Value.Date)) {
				return false;
			}
			if(checkDeleteTransfers.Checked && !MayDeleteTransfers(workflowFamilyBalancerRequest)) {
				return false;
			}
			//Make sure the user wants to run the tool.
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This process can take a long time.\r\n\r\nContinue?")) {
				return false;
			}
			return true;
		}

		private void checkChangedSinceDate_CheckedChanged(object sender,EventArgs e) {
			labelChangedSinceDate.Enabled=checkChangedSinceDate.Checked;
			datePickerChangedSinceDate.Enabled=checkChangedSinceDate.Checked;
		}

		private bool CanRunWithAutoEnabled() {
			if(!PrefC.GetBool(PrefName.FamilyBalancerEnabled)) {
				return true;
			}
			return MsgBox.Show(this,MsgBoxButtons.YesNo,"Income Transfer is configured to run automatically. Would you still like to continue?");
		}

		private void butRigorous_Click(object sender,EventArgs e) {
			RunIncomeTransfer(butRigorous,true);
		}

		private void butFIFO_Click(object sender,EventArgs e) {
			RunIncomeTransfer(butFIFO,false);
		}

		private void RunIncomeTransfer(UI.Button button,bool isRigorous) {
			if(IsHandledWhileRunning(button,isRigorous ? "Cannot make Rigorous transfers once another process has started."
				: "Cannot make FIFO transfers once another process has started."))
			{
				return;
			}
			if(!CanRunWithAutoEnabled()) {
				return;
			}
			//Warn the user.  Make sure they read it and understand what they are doing.
			if(datePickerAsOfDate.Value<datePickerIncomeTransferDate.Value) {
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Strange behavior may occur if this tool is ran multiple times while the As of Date predates the Income Transfer Date.\r\n\r\n"
					+"Would you like to continue?"))
				{
					return;
				}
			}
			WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest=FamilyBalancerRuns.MakeIncomeTransfer(isRigorous,PatNum,datePickerIncomeTransferDate.Value,datePickerAsOfDate.Value,
				checkDeleteTransfers.Checked,checkChangedSinceDate.Checked ? datePickerChangedSinceDate.Value : (DateTime?)null,null);
			if(!IsValidIncomeTransferUI(workflowFamilyBalancerRequest)) {
				return;
			}
			StartRun(button,workflowFamilyBalancerRequest);
		}

		#endregion

		#region Recreate Splits

		private bool IsValidRecreateSplitsUI(WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest) {
			if(checkDeleteTransfersRecreate.Checked && !MayDeleteTransfers(workflowFamilyBalancerRequest)) {
				return false;
			}
			//Make sure the user wants to run the tool.
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This process can take a long time.\r\n\r\nContinue?")) {
				return false;
			}
			return true;
		}

		private void butRecreate_Click(object sender,EventArgs e) {
			if(IsHandledWhileRunning(butRecreate,"Cannot make Recreate Splits once another process has started.")) {
				return;
			}
			WorkflowFamilyBalancerRequest workflowFamilyBalancerRequest=FamilyBalancerRuns.MakeRecreate(PatNum,datePickerAsOfDateRecreate.Value,checkDeleteTransfersRecreate.Checked,null);
			if(!IsValidRecreateSplitsUI(workflowFamilyBalancerRequest)) {
				return;
			}
			StartRun(butRecreate,workflowFamilyBalancerRequest);
		}

		#endregion

		#region Insurance Overpayments

		private bool IsValidOverpaymentUI() {
			if(comboOverpayPayType.GetSelectedDefNum() < 1) {
				MsgBox.Show(this,"Select a valid Pay Type.");
				return false;
			}
			//Make sure the user wants to run the tool.
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"This process cannot be undone.\r\n\r\nContinue?")) {
				return false;
			}
			return true;
		}

		private void butOverpay_Click(object sender,EventArgs e) {
			if(IsHandledWhileRunning(butOverpay,"Cannot transfer Insurance Overpayments once another process has started.")) {
				return;
			}
			if(!IsValidOverpaymentUI()) {
				return;
			}
			StartRun(butOverpay,FamilyBalancerRuns.MakeOverpay(PatNum,datePickerOverpayPayDate.Value,comboOverpayPayType.GetSelectedDefNum(),null));
		}

		#endregion

		private void butLog_Click(object sender,EventArgs e) {
			if(_stringBuilderLog.Length==0) {
				MsgBox.Show("No Output content to log.");
				return;
			}
			SaveFileDialog saveFileDialog=new SaveFileDialog();
			saveFileDialog.Filter="txt files (*.txt)|*.txt|All files (*.*)|*.*";
			saveFileDialog.FilterIndex=2;
			saveFileDialog.FileName=$"FamilyBalancerOutput_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
			saveFileDialog.RestoreDirectory=true;
			if(saveFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			try {
				File.WriteAllText(saveFileDialog.FileName,_stringBuilderLog.ToString());
			}
			catch(Exception ex) {
				FriendlyException.Show("Error saving Output content into the specified log file. Please try again.",ex);
				return;
			}
			if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Log file created.  Would you like to open the file?")) {
				try {
					ODFileUtils.ShellOpen(saveFileDialog.FileName);
				}
				catch(Exception ex) {
					FriendlyException.Show("Error opening log file. Please manually open the file.",ex);
					return;
				}
			}
		}

		private void butConfigureAuto_Click(object sender,EventArgs e) {
			FrmFamilyBalancerSetup frmFamilyBalancerAutoEdit=new FrmFamilyBalancerSetup();
			frmFamilyBalancerAutoEdit.ShowDialog();
		}

		///<summary>Closing while a run goes on: the run goes on in the API unless the user stops it (Yes); Cancel keeps the window open.</summary>
		private void FormFamilyBalancer_FormClosing(object sender,FormClosingEventArgs e) {
			if(_billingRunWatcher==null) {
				return;
			}
			DialogResult dialogResult=MessageBox.Show(this,Lan.g(this,"The run goes on in the OpenPMS API after this window closes. Stop it?"),Text,
				MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
			if(dialogResult==DialogResult.Cancel) {
				e.Cancel=true;
				return;
			}
			BillingRunWatcher billingRunWatcher=_billingRunWatcher;
			_billingRunWatcher=null;
			if(dialogResult==DialogResult.Yes) {
				long runNum=billingRunWatcher.RunNum;
				billingRunWatcher.CancelAsync().ContinueWith(x => {
					if(x.Exception!=null) {
						ApiLog.Write("OS-BILLING: Family Balancer run "+runNum+" not stopped on close: "+(x.Exception.InnerException is ApiException apiException
							? apiException.ToLogLine() : x.Exception.InnerException?.GetType().Name));
					}
				},TaskScheduler.Default);
			}
			billingRunWatcher.Dispose();
		}
	}
}
