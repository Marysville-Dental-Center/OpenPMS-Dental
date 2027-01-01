using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormRecallsPat:FormODBase {
		public long PatNum;
		///<summary>This is just the list for the current patient.</summary>
		private List<Recall> _listRecalls=new List<Recall>();
		///<summary>READS-RECALLS: of the reads through the API, so that an older answer does not come over a newer one.</summary>
		private int _countReads;
		private bool _isPerio;

		public FormRecallsPat() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormRecallsPat_Load(object sender,EventArgs e) {
			/*
			//patient may or may not have existing recalls.
			Recall recallCur=null;
			for(int i=0;i<RecallList.Count;i++){
				if(RecallList[i].PatNum==PatCur.PatNum){
					recallCur=RecallList[i];
				}
			}*/
			//for testing purposes and because synchronization might have bugs, always synch here:
			//This might add a recall.
			//Recalls.Synch(PatNum);			
			FillGrid();
		}

		///<summary>Lists the patient's recalls as stored, then syncs them (SP-RECALL: the OpenPMS API's synchRecalls, which also sets the scheduled
		///dates) and lists them again when the sync has run. PERF-FIX (docs/specs/performance-fixes.md, 2.4): the sync runs on the recall queue's
		///worker and the window awaits it, never blocking.</summary>
		private void FillGrid() {
			if(OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Recalls)) {
				_=ReadThenSynchThenReadAsync();
				return;
			}
			FillGridFromDb();
			_=SynchThenFillGridAsync();
		}

		private async System.Threading.Tasks.Task SynchThenFillGridAsync() {
			try {
				await Recalls.SynchAsync(PatNum);//never faults: a refusal is logged
				if(IsDisposed || !IsHandleCreated) {
					return;
				}
				FillGridFromDb();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				//The recalls as read before the sync stay listed; the same failure a sync-then-list would have shown.
				FriendlyException.Show(Lan.g(this,"The patient's recalls could not be read again after the recall sync."),ex);
			}
		}

		///<summary>READS-RECALLS: the same through the API, in the background. Until the recalls are there Set Perio is off, which goes by them. A read without an answer is said, and what was listed stays.</summary>
		private async System.Threading.Tasks.Task ReadThenSynchThenReadAsync() {
			int countReads=++_countReads;
			butPerio.Enabled=false;
			try {
				if(await ReadAsync(countReads)) {
					await Recalls.SynchAsync(PatNum);//never faults: a refusal is logged
					await ReadAsync(countReads);
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				if(!IsDisposed && countReads==_countReads) {
					MessageBox.Show(this,ex.Message);
				}
			}
		}

		///<summary>False when the window is closed, or reads anew already.</summary>
		private async System.Threading.Tasks.Task<bool> ReadAsync(int countReads) {
			long patNum=PatNum;
			List<Recall> listRecalls=await System.Threading.Tasks.Task.Run(() => Recalls.GetList(patNum));
			if(IsDisposed || countReads!=_countReads) {
				return false;
			}
			_listRecalls=listRecalls;
			ShowRecalls();
			butPerio.Enabled=true;
			return true;
		}

		private void FillGridFromDb() {
			_listRecalls=Recalls.GetList(PatNum);
			ShowRecalls();
		}

		private void ShowRecalls() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableRecallsPat","Type"),90);
			gridMain.Columns.Add(col);
			//col=new ODGridColumn(Lan.g("TableRecallsPat","Disabled"),60,HorizontalAlignment.Center);
			//gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","PreviousDate"),82);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Due Date"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Sched Date"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Interval"),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Status"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Time Override"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRecallsPat","Note"),98);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			GridCell cell;
			_isPerio=false;
			butPerio.Text=Lan.g(this,"Set Perio");
			string cellStr;
			for(int i=0;i<_listRecalls.Count;i++){
				if(PrefC.GetLong(PrefName.RecallTypeSpecialPerio)==_listRecalls[i].RecallTypeNum){
					_isPerio=true;
					butPerio.Text=Lan.g(this,"Set Prophy");
				}
				row=new GridRow();
				row.Cells.Add(RecallTypes.GetDescription(_listRecalls[i].RecallTypeNum));
				//if(RecallList[i].IsDisabled){
				//	row.Cells.Add("X");
				//}
				//else{
				//	row.Cells.Add("");
				//}
				if(_listRecalls[i].DatePrevious.Year<1880){
					row.Cells.Add("");
				}
				else{
					row.Cells.Add(_listRecalls[i].DatePrevious.ToShortDateString());
				}
				if(_listRecalls[i].DateDue.Year<1880){
					row.Cells.Add("");
				}
				else{
					cell=new GridCell(_listRecalls[i].DateDue.ToShortDateString());
					if(_listRecalls[i].DateDue<DateTime.Today){
						cell.Bold=YN.Yes;
						cell.ColorText=Color.Firebrick;
					}
					row.Cells.Add(cell);
				}
				if(_listRecalls[i].DateScheduled.Year<1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listRecalls[i].DateScheduled.ToShortDateString());
				}
				row.Cells.Add(_listRecalls[i].RecallInterval.ToString());
				row.Cells.Add(Defs.GetValue(DefCat.RecallUnschedStatus,_listRecalls[i].RecallStatus));
				row.Cells.Add(_listRecalls[i].TimePatternOverride);
				cellStr="";
				if(_listRecalls[i].IsDisabled) {
					cellStr+=Lan.g(this,"Disabled");
				}
				if(_listRecalls[i].DisableUntilDate.Year>1880) {
					if(cellStr!="") {
						cellStr+=", ";
					}
					cellStr+=Lan.g(this,"Disabled until ")+_listRecalls[i].DisableUntilDate.ToShortDateString();
				}
				if(_listRecalls[i].DisableUntilBalance>0) {
					if(cellStr!="") {
						cellStr+=", ";
					}
					cellStr+=Lan.g(this,"Disabled until balance ")+_listRecalls[i].DisableUntilBalance.ToStringNetFx("c");
				}
				if(_listRecalls[i].Note!="") {
					if(cellStr!="") {
						cellStr+=", ";
					}
					cellStr+=_listRecalls[i].Note;
				}
				row.Cells.Add(cellStr);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormRecallEdit formRecallEdit=new FormRecallEdit();
			formRecallEdit.RecallCur=_listRecalls[e.Row].Copy();
			formRecallEdit.ShowDialog();
			FillGrid();
		}

		private void butPerio_Click(object sender,EventArgs e) {
			//make sure we have both special types properly setup.
			if(!RecallTypes.PerioAndProphyBothHaveTriggers()){
				MsgBox.Show(this,"Prophy and Perio special recall types are not setup properly.  They must both exist, and they must both have a trigger.");
				return;
			}
			//SP-RECALL: the OpenPMS API switches the recall (type, the type's interval, the patient's sync) and writes the security log entries.
			try {
				if(_isPerio){
					//change the perio types to prophy
					Recall recallPerio=_listRecalls.Find(x => x.RecallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialPerio));
					if(recallPerio!=null) {
						Recalls.SwitchType(recallPerio.RecallNum,PrefC.GetLong(PrefName.RecallTypeSpecialProphy));
					}
					FillGrid();
					return;
				}
				//change any prophy types to perio
				Recall recallProphy=_listRecalls.Find(x => x.RecallTypeNum==PrefC.GetLong(PrefName.RecallTypeSpecialProphy));
				if(recallProphy!=null) {
					Recalls.SwitchType(recallProphy.RecallNum,PrefC.GetLong(PrefName.RecallTypeSpecialPerio));
				}
				else {//if none found, then add a perio
					Recall recall=new Recall();
					recall.PatNum=PatNum;
					recall.RecallInterval=RecallTypes.GetInterval(PrefC.GetLong(PrefName.RecallTypeSpecialPerio));
					recall.RecallTypeNum=PrefC.GetLong(PrefName.RecallTypeSpecialPerio);
					Recalls.Insert(recall,ClaimsApiQuestionL.Ask);
				}
			}
			catch(OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException) {
				//Cancel at the question whether it is the same one as before: the list shows what is there
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//the API cannot be used now, or it refused the switch
				MessageBox.Show(this,ex.Message);
			}
			FillGrid();
		}

		private void butAdd_Click(object sender,EventArgs e) {
			Recall recall=new Recall();
			recall.RecallTypeNum=0;//user will have to pick
			recall.PatNum=PatNum;
			recall.RecallInterval=new Interval(0,0,6,0);
			using FormRecallEdit formRecallEdit=new FormRecallEdit();
			formRecallEdit.IsNew=true;
			formRecallEdit.RecallCur=recall;
			formRecallEdit.ShowDialog();
			FillGrid();
		}

		private void FormRecallsPat_FormClosing(object sender,FormClosingEventArgs e) {
			//check for duplicates that might cause a malfunction.
			int prophyCount=0;
			for(int i=0;i<_listRecalls.Count;i++) {
				if(RecallTypes.ProphyType==_listRecalls[i].RecallTypeNum) {
					prophyCount++;
				}
				if(RecallTypes.PerioType==_listRecalls[i].RecallTypeNum) {
					prophyCount++;
				}
			}
			if(prophyCount>1) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Multiple prophy and/or perio recalls detected.  A patient should have only one prophy or perio recall, and the calculations will not work correctly otherwise.  Continue anyway?")){
					e.Cancel=true;
				}
			}
			Plugins.HookAddCode(this,"FormRecallsPat.FormClosing_end",PatNum);
		}

	}
}