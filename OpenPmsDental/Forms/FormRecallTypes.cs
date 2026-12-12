using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;
using System.Globalization;
using System.Threading;
using OpenPmsDentalBusiness.Api;
using RecallType=OpenPmsDentalBusiness.RecallType;
using RecallTrigger=OpenPmsDentalBusiness.RecallTrigger;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormRecallTypes:FormODBase {
		private bool _hasChanged;
		private List<RecallType> _listRecallTypes;
		///<summary>SP-RECALL: cancelled when the window closes; following a run stops then, and the run goes on in the OpenPMS API.</summary>
		private readonly CancellationTokenSource _cancellationTokenSource=new CancellationTokenSource();
		private bool _isFollowing;
		//public bool IsSelectionMode;
		//<summary>Only used if IsSelectionMode.  On OK, contains selected pharmacyNum.  Can be 0.  Can also be set ahead of time externally.</summary>
		//public int SelectedPharmacyNum;

		///<summary></summary>
		public FormRecallTypes()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRecallTypes_Load(object sender, System.EventArgs e) {
			/*if(IsSelectionMode){
				butClose.Text=Lan.g(this,"Cancel");
			}
			else{
				butOK.Visible=false;
				butNone.Visible=false;
			}*/
			FillGrid();
			//Open Dental 26.2, off by default. SP-RECALL: the OpenPMS API's setting Recalls.SwitchProphyPerio.
			try {
				checkAutoSwitchProphyPerio.Checked=ApiRecalls.GetSwitchProphyPerio();
			}
			catch(ApiException ex) {//the API cannot be used now, or does not serve recalls: recall writes are refused, with this message
				ApiLog.Write("SP-RECALL: Recall Types could not read the OpenPMS API: "+ex.ToLogLine());
				checkAutoSwitchProphyPerio.Enabled=false;
				butSynch.Enabled=false;
				label1.Text=Lan.g(this,RecallSynchFollower.TextUnavailable);
				string message=ex.Message;
				BeginInvoke(() => MessageBox.Show(this,message));//once the window shows: the reason, too long for the line
				return;
			}
			FollowRunningAsync();
			/*if(SelectedPharmacyNum!=0){
				for(int i=0;i<PharmacyC.Listt.Count;i++){
					if(PharmacyC.Listt[i].PharmacyNum==SelectedPharmacyNum){
						gridMain.SetSelected(i,true);
						break;
					}
				}
			}*/
		}

		private void FillGrid(){
			RecallTypes.RefreshCache();
			_listRecallTypes=RecallTypes.GetDeepCopy();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableRecallTypes","Description"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallTypes","Special Type"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallTypes","Triggers"),190);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallTypes","Interval"),60);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallTypes","Time Pattern"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallTypes","Procedures"),190);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			//string txt;
			for(int i=0;i<_listRecallTypes.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listRecallTypes[i].Description);
				row.Cells.Add(RecallTypes.GetSpecialTypeStr(_listRecallTypes[i].RecallTypeNum));
				row.Cells.Add(GetStringForType(_listRecallTypes[i].RecallTypeNum));
				row.Cells.Add(_listRecallTypes[i].DefaultInterval.ToString());
				row.Cells.Add(_listRecallTypes[i].TimePattern);
				row.Cells.Add(_listRecallTypes[i].Procedures);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private string GetStringForType(long recallTypeNum) {
			if(recallTypeNum==0){
				return "";
			}
			List<RecallTrigger> listRecallTriggers=RecallTriggers.GetForType(recallTypeNum);
			string retVal="";
			for(int i=0;i<listRecallTriggers.Count;i++){
				if(i>0){
					retVal+=",";
				}
				retVal+=ProcedureCodes.GetStringProcCode(listRecallTriggers[i].CodeNum);
			}
			return retVal;
		}

		private void butAdd_Click(object sender, System.EventArgs e) {
			using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit();
			formRecallTypeEdit.RecallTypeCur=new RecallType();
			formRecallTypeEdit.RecallTypeCur.IsNew=true;
			formRecallTypeEdit.ShowDialog();
			FillGrid();
			_hasChanged=true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			/*if(IsSelectionMode){
				SelectedPharmacyNum=PharmacyC.Listt[e.Row].PharmacyNum;
				DialogResult=DialogResult.OK;
				return;
			}
			else{*/
			using FormRecallTypeEdit formRecallTypeEdit=new FormRecallTypeEdit();
			formRecallTypeEdit.RecallTypeCur=_listRecallTypes[e.Row].Copy();
			formRecallTypeEdit.ShowDialog();
			FillGrid();
			_hasChanged=true;
			//}*/
		}

		///<summary>Open Dental 26.2: saved at once, like the recall types themselves. Turning it on switches nobody for procedures completed before;
		///each patient's recall switches when the next trigger procedure is completed. SP-RECALL: the OpenPMS API keeps the setting and its rules
		///(updateSettingValues, part Recalls, key Recalls.SwitchProphyPerio) and writes the security log entry.</summary>
		private void checkAutoSwitchProphyPerio_Click(object sender,EventArgs e) {
			bool isOnNew=checkAutoSwitchProphyPerio.Checked;
			if(isOnNew && !RecallTypes.PerioAndProphyBothHaveTriggers()) {
				MsgBox.Show(this,"The Prophy and Perio special recall types must both exist and both have a trigger before recalls can switch automatically.");
			}
			try {
				ApiRecalls.SaveSwitchProphyPerio(isOnNew);
			}
			catch(ApiException ex) {//not saved: the box shows what is stored
				ApiLog.Write("SP-RECALL: the automatic Prophy and Perio switch was not saved: "+ex.ToLogLine());
				checkAutoSwitchProphyPerio.Checked=!isOnNew;
				MessageBox.Show(this,ex.Message);
			}
		}

		///<summary>SP-RECALL: Recall Sync for all patients is the OpenPMS API's RecallSync job. Sync starts a run (or finds the one running, from any
		///computer) and shows its progress until it ends; the window stays usable and may be closed, and the run goes on.</summary>
		private async void butSynch_Click(object sender,EventArgs e) {
			try {
				DataValid.SetInvalid(InvalidType.RecallTypes);
				butSynch.Enabled=false;
				label1.Text=Lan.g(this,"Starting Recall Sync in the OpenPMS API...");
				RecallSynchProgress recallSynchProgress;
				try {
					recallSynchProgress=await System.Threading.Tasks.Task.Run(() => RecallSynchFollower.Start(Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress));
				}
				catch(ApiException ex) {
					ApiLog.Write("SP-RECALL: Recall Sync was not started: "+ex.ToLogLine());
					if(IsDisposed) {
						return;
					}
					label1.Text=RecallSynchFollower.TextIdle;
					butSynch.Enabled=true;
					MessageBox.Show(this,ex.Message);
					return;
				}
				if(IsDisposed) {
					return;
				}
				if(recallSynchProgress==null) {
					label1.Text=Lan.g(this,RecallSynchFollower.TextPaused);
					butSynch.Enabled=true;
					return;
				}
				_hasChanged=false;
				await FollowAsync(recallSynchProgress);
			}
			catch(Exception ex) {//an event handler: nothing may escape
				ApiLog.Write("SP-RECALL: following Recall Sync failed: "+ex.GetType().Name);
				if(!IsDisposed) {
					butSynch.Enabled=true;
				}
			}
		}

		///<summary>On load: a run already going (from this or another computer, or the nightly run) is shown until it ends.</summary>
		private async void FollowRunningAsync() {
			try {
				RecallSynchProgress recallSynchProgress=await System.Threading.Tasks.Task.Run(ApiRecalls.GetSynchProgress);
				if(IsDisposed || !RecallSynchFollower.IsActive(recallSynchProgress)) {
					return;
				}
				butSynch.Enabled=false;
				await FollowAsync(recallSynchProgress);
			}
			catch(Exception ex) {//an event handler's work: nothing may escape; the window keeps its line
				ApiLog.Write("SP-RECALL: Recall Types could not read Recall Sync's progress: "+ex.GetType().Name);
			}
		}

		///<summary>Shows the run's progress every RecallSynchFollower.IntervalDefault until it ends or the window closes.</summary>
		private async System.Threading.Tasks.Task FollowAsync(RecallSynchProgress recallSynchProgressFirst) {
			if(_isFollowing) {
				return;
			}
			_isFollowing=true;
			try {
				ShowProgress(recallSynchProgressFirst);
				if(!RecallSynchFollower.IsActive(recallSynchProgressFirst)) {
					return;
				}
				Progress<RecallSynchProgress> progress=new Progress<RecallSynchProgress>(ShowProgress);//made on the UI thread: reports come back to it
				await RecallSynchFollower.FollowAsync(ApiRecalls.GetSynchProgress,progress,RecallSynchFollower.IntervalDefault,TimeProvider.System,
					_cancellationTokenSource.Token);
			}
			catch(OperationCanceledException) {
				//The window closed: the run goes on in the API.
			}
			catch(ApiException ex) {
				if(!IsDisposed) {
					label1.Text=ex.Message;
				}
			}
			finally {
				_isFollowing=false;
				if(!IsDisposed) {
					butSynch.Enabled=true;
				}
			}
		}

		private void ShowProgress(RecallSynchProgress recallSynchProgress) {
			if(IsDisposed) {
				return;
			}
			label1.Text=RecallSynchFollower.GetText(recallSynchProgress);//counts in the user's culture, not a fixed text to translate
		}

		private void FormRecallTypes_FormClosing(object sender,FormClosingEventArgs e) {
			if(!_hasChanged) {
				return;
			}
			DataValid.SetInvalid(InvalidType.RecallTypes);
			if(MessageBox.Show(Lan.g(this,"Recalls for all patients should be synchronized.  Synchronize now?"),"",MessageBoxButtons.YesNo)
				!=DialogResult.Yes)
			{
				return;
			}
			//SP-RECALL: the run starts in the OpenPMS API and goes on after the window closes (a quick request; its progress is not followed).
			try {
				RecallSynchProgress recallSynchProgress=RecallSynchFollower.Start(Recalls.SynchAllPatients,ApiRecalls.GetSynchProgress);
				if(recallSynchProgress==null) {
					MsgBox.Show(this,RecallSynchFollower.TextPaused);
				}
			}
			catch(ApiException ex) {
				ApiLog.Write("SP-RECALL: Recall Sync was not started: "+ex.ToLogLine());
				MessageBox.Show(this,Lan.g(this,"Recalls should be synchronized again later:")+" "+ex.Message);
			}
		}

		private void FormRecallTypes_FormClosed(object sender,FormClosedEventArgs e) {
			_cancellationTokenSource.Cancel();
			_cancellationTokenSource.Dispose();
		}

	}
}