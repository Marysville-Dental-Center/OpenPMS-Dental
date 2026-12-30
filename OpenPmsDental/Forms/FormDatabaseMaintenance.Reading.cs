// READS-SETUP (docs/port-notes/READS-SETUP.md, Database Maintenance): what the window does otherwise when it is read through the OpenPMS API: the Runs tab, Save beside Print, and the tools that first
// ask the service how much there is to do. Nothing here is made or called while the program reads the database itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	public partial class FormDatabaseMaintenance {
		private readonly BackupBefore _backupBefore=new BackupBefore();
		private const int DAYS_OF_RUNS=30;
		private UI.TabPage? _tabRuns;
		private ODDateRangePicker? _dateRangeRuns;
		private GridOD? _gridRuns;
		private UI.Button? _butSaveResults;
		///<summary>The window closes at once, as the service did not answer.</summary>
		private bool _isReadFailed;

		///<summary>On load, for a window that is read through the API. Also called by the gallery.</summary>
		private void Reading_MakeControls() {
			textChecks.Text=Lan.g(this,"This tool will check the entire database for any improper settings, inconsistencies, or corruption.")+"\r\n"
				+Lan.g(this,"The server notes what was run: see Runs. Save puts the results into a file.")+"\r\n"
				+Lan.g(this,"Breakdown: After clicking Fix, double click the row to see breakdown of items that need manual attention.")+"\r\n"
				+Lan.g(this,"Explain: Click the Explain button to see a long description.");
			_butSaveResults=new UI.Button();
			_butSaveResults.Name="butSaveResults";
			_butSaveResults.Text=Lan.g(this,"Save...");
			_butSaveResults.Anchor=butPrint.Anchor;
			_butSaveResults.Bounds=new System.Drawing.Rectangle(butPrint.Right+LayoutManager.Scale(6),butPrint.Top,LayoutManager.Scale(75),butPrint.Height);
			_butSaveResults.Click+=butSaveResults_Click;
			LayoutManager.Add(_butSaveResults,tabChecks);
			_tabRuns=new UI.TabPage();
			_tabRuns.Name="tabRuns";
			_tabRuns.Text=Lan.g(this,"Runs");
			LayoutManager.Add(_tabRuns,tabControlDBM);
			_dateRangeRuns=new ODDateRangePicker();
			_dateRangeRuns.Name="dateRangeRuns";
			_dateRangeRuns.Bounds=new System.Drawing.Rectangle(8,8,453,24);
			_dateRangeRuns.DefaultDateTimeFrom=DateTime.Today.AddDays(-DAYS_OF_RUNS);
			_dateRangeRuns.DefaultDateTimeTo=DateTime.Today;
			_dateRangeRuns.SetDateTimeTo(_dateRangeRuns.DefaultDateTimeTo);//now too: the control does it only when it is first shown, and the click that shows it asks for the runs
			_dateRangeRuns.SetDateTimeFrom(_dateRangeRuns.DefaultDateTimeFrom);
			LayoutManager.AddUnscaled(_dateRangeRuns,_tabRuns);//with what it contains, which Add would leave at 100%
			LayoutManager.LayoutControlBoundsAndFonts(_tabRuns);
			UI.Button butRefreshRuns=new UI.Button();
			butRefreshRuns.Name="butRefreshRuns";
			butRefreshRuns.Text=Lan.g(this,"Refresh");
			butRefreshRuns.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(467),LayoutManager.Scale(8),LayoutManager.Scale(75),LayoutManager.Scale(24));
			butRefreshRuns.Click+=(sender,e) => FillGridRuns();
			LayoutManager.Add(butRefreshRuns,_tabRuns);
			_gridRuns=new GridOD();
			_gridRuns.Name="gridRuns";
			_gridRuns.Title=Lan.g(this,"Checks and Tools That Were Run");
			_gridRuns.TranslationName="TableDatabaseMaintenanceRuns";
			_gridRuns.Bounds=new System.Drawing.Rectangle(LayoutManager.Scale(8),LayoutManager.Scale(40),_tabRuns.ClientSize.Width-LayoutManager.Scale(16),
				_tabRuns.ClientSize.Height-LayoutManager.Scale(48));
			_gridRuns.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;
			LayoutManager.Add(_gridRuns,_tabRuns);
			tabControlDBM.SelectedIndexChanged+=(sender,e) => {
				if(tabControlDBM.SelectedTab==_tabRuns) {
					FillGridRuns();
				}
			};
		}

		private void FillGridRuns() {
			if(_dateRangeRuns==null || _gridRuns==null) {
				return;
			}
			List<MaintenanceRun> listMaintenanceRuns=new List<MaintenanceRun>();
			Cursor=Cursors.WaitCursor;
			bool isRead=InsuranceL.TrySave(() => listMaintenanceRuns=MaintenanceChecks.GetRuns(_dateRangeRuns.GetDateTimeFrom(),_dateRangeRuns.GetDateTimeTo(isDefaultMaxDateT:true)));
			Cursor=Cursors.Default;
			if(isRead) {
				ShowRuns(listMaintenanceRuns);
			}
		}

		///<summary>Also called by the gallery.</summary>
		private void ShowRuns(List<MaintenanceRun> listMaintenanceRuns) {
			_gridRuns!.BeginUpdate();
			_gridRuns.Columns.Clear();
			_gridRuns.Columns.Add(new GridColumn(Lan.g(this,"Started"),140));
			_gridRuns.Columns.Add(new GridColumn(Lan.g(this,"User"),90));
			_gridRuns.Columns.Add(new GridColumn(Lan.g(this,"Check or Tool"),250));
			_gridRuns.Columns.Add(new GridColumn(Lan.g(this,"What"),75));
			_gridRuns.Columns.Add(new GridColumn(Lan.g(this,"Result"),150){ IsWidthDynamic=true });
			_gridRuns.ListGridRows.Clear();
			foreach(MaintenanceRun maintenanceRun in listMaintenanceRuns) {
				GridRow row=new GridRow();
				row.Cells.Add(PracticeClock.FromApi(maintenanceRun.StartedAt).ToString());
				string userName=Userods.GetName(maintenanceRun.UserNum??0);
				row.Cells.Add(userName=="" && maintenanceRun.UserNum>0 ? RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.User,maintenanceRun.UserNum.Value)) : userName);
				row.Cells.Add(maintenanceRun.Check+(maintenanceRun.PatNum>0 ? " ("+RecordReferenceText.Of(RecordKind.Patient,maintenanceRun.PatNum.Value)+")" : ""));
				row.Cells.Add(MaintenanceChecks.GetModeText(maintenanceRun.Mode));
				row.Cells.Add(MaintenanceChecks.GetResultText(maintenanceRun));
				_gridRuns.ListGridRows.Add(row);
			}
			_gridRuns.EndUpdate();
		}

		///<summary>What Print prints, as a file that the user names: the program writes none by itself any more.</summary>
		private void butSaveResults_Click(object? sender,EventArgs e) {
			string text=GetResultsText();
			using SaveFileDialog saveFileDialog=new SaveFileDialog();
			saveFileDialog.Filter="Text files(*.txt)|*.txt";
			saveFileDialog.FileName="Database Maintenance "+DateTime.Now.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture)+".txt";
			if(saveFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			try {
				File.WriteAllText(saveFileDialog.FileName,text,Encoding.UTF8);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				MessageBox.Show(Lan.g(this,"The file was not saved:")+" "+ex.Message);
				return;
			}
			MsgBox.Show(this,"Saved.");
		}

		#region Tools
		///<summary>Asks the service while the cursor waits. False when it refused, which was shown.</summary>
		private bool TryAsk(Action action) {
			Cursor=Cursors.WaitCursor;
			bool isDone=InsuranceL.TrySave(action);
			Cursor=Cursors.Default;
			return isDone;
		}

		private void Reading_EtransFix() {
			OldTransactionTextsResult? result=null;
			if(!TryAsk(() => result=MaintenanceChecks.ClearOldTransactionTexts(null))) {
				return;
			}
			string before=result!.Before.ToDateTime(TimeOnly.MinValue).ToShortDateString();
			if(result.NumberFound==0 && result.Texts==0) {
				MessageBox.Show(Lan.g(this,"There are no etrans message text entries to clear out from before")+" "+before+".");
				return;
			}
			string question=Lan.g(this,"This will clear out the message texts of the electronic transactions from before")+" "+before+".\r\n"
				+Lan.g(this,"Transactions:")+" "+result.NumberFound+"   "+Lan.g(this,"Texts:")+" "+result.Texts+"\r\n\r\n"
				+Lan.g(this,"What is cleared can't be brought back from here. Continue?");
			if(MessageBox.Show(question,Lan.g(this,"Etrans"),MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			if(!_backupBefore.TryBefore(ServerBackups.StepDatabaseMaintenance)) {
				MsgBox.Show(this,"Etrans message text entries were not altered.  Please try again.");
				return;
			}
			long numberExpected=result.NumberFound;
			if(TryAsk(() => result=MaintenanceChecks.ClearOldTransactionTexts(numberExpected))) {
				MsgBox.Show(this,"Etrans message text entries over a year old removed");
			}
		}

		private void Reading_RecalcEstFix() {
			DroppedPlanEstimatesResult? result=null;
			if(!TryAsk(() => result=MaintenanceChecks.RecalculateDroppedPlanEstimates(null))) {
				return;
			}
			if(result!.NumberFound==0) {
				MsgBox.Show(this,"No patient has an estimate that belongs to a dropped insurance plan.");
				return;
			}
			string question=Lan.g(this,"Patients with an estimate that belongs to a dropped insurance plan:")+" "+result.NumberFound+"\r\n"
				+Lan.g(this,"Their procedures with such an estimate:")+" "+result.Procedures+"\r\n\r\n"
				+Lan.g(this,"The estimates of these procedures are calculated again for the current plans, and those of the dropped plans are deleted. Continue?");
			if(MessageBox.Show(question,Lan.g(this,"Recalc Estimates"),MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				return;
			}
			long numberExpected=result.NumberFound;
			if(TryAsk(() => result=MaintenanceChecks.RecalculateDroppedPlanEstimates(numberExpected))) {
				MessageBox.Show(Lan.g(this,"Done.")+(result!.StillToCompute>0
					? "\r\n"+Lan.g(this,"The server calculates the estimates now. Patients still to come:")+" "+result.StillToCompute : ""));
			}
		}

		private void Reading_RemoveNullsFix() {
			NullTextsResult? result=null;
			if(!TryAsk(() => result=MaintenanceChecks.ReplaceNullTexts())) {
				return;
			}
			_isCacheInvalid=true;
			MessageBox.Show(Lan.g(this,"Number of null strings replaced with empty strings")+": "+result!.NumberFound
				+(result.LeftOut.Count>0 ? "\r\n"+Lan.g(this,"Left as they are, as the server may not write them:")+" "+string.Join(", ",result.LeftOut) : ""));
		}

		private void Reading_ActiveTPsFix() {
			long countPatients=0;
			if(!TryAsk(() => countPatients=MaintenanceChecks.CountPatientsWithoutActivePlan())) {
				return;
			}
			if(countPatients==0) {
				MsgBox.Show(this,"Done");
				return;
			}
			if(MessageBox.Show(Lan.g(this,"Patients with treatment planned procedures and no active treatment plan:")+" "+countPatients+"\r\n"
				+Lan.g(this,"Each gets an active treatment plan. Do you wish to continue?"),Lan.g(this,"Active TP's"),MessageBoxButtons.YesNo)!=DialogResult.Yes)
			{
				return;
			}
			string message="";
			if(!TryAsk(() => message=MaintenanceChecks.CreateMissingActiveTPs())) {
				return;
			}
			MessageBox.Show(string.IsNullOrEmpty(message) ? Lan.g(this,"Done") : message);
		}
		#endregion Tools
	}
}
