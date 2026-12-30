// READS-SETUP (docs/port-notes/READS-SETUP.md, section 11): Backup once the program reads through the OpenPMS API: how the server's backups went, Back Up Now, and Remove Old Data. The folders, the restore,
// the copy to another database server and the optimize are not shown: they are the work of whoever looks after the server.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsDental {
	public partial class FormBackup {
		///<summary>These are null when the program copies the database itself.</summary>
		private Label? _labelHeadline;
		private Label? _labelRestore;
		private readonly BackupBefore _backupBefore=new BackupBefore();
		private GridOD? _gridStatus;
		private OpenPmsDental.UI.Button? _butBackUpNow;

		private void Reading_Load() {
			Reading_MakeControls();
			checkEmailMessage.Checked=false;
			checkSecurityLog.Checked=Security.IsAuthorized(EnumPermType.SecurityAdmin,true);
			checkSecurityLog.Enabled=checkSecurityLog.Checked;//Audit Trail entries need it besides Backup
			dateTimeArchive.Value=PrefC.GetDate(PrefName.ArchiveDate)==DateTime.MinValue ? DateTime.Today.AddYears(-3) : PrefC.GetDate(PrefName.ArchiveDate);
			Reading_FillStatus();
		}

		///<summary>Also called by the gallery.</summary>
		private void Reading_MakeControls() {
			foreach(Control control in tabPageBackup.Controls) {
				control.Visible=false;
			}
			_labelHeadline=new Label();
			_labelHeadline.Name="labelHeadline";
			_labelHeadline.TextAlign=ContentAlignment.MiddleLeft;
			_labelHeadline.Bounds=Reading_Scale(8,8,563,26);
			LayoutManager.Add(_labelHeadline,tabPageBackup);
			_gridStatus=new GridOD();
			_gridStatus.Name="gridStatus";
			_gridStatus.Title=Lan.g(this,"Backups on the Server");
			_gridStatus.TranslationName="TableBackupStatus";
			_gridStatus.Bounds=Reading_Scale(8,42,760,190);
			LayoutManager.Add(_gridStatus,tabPageBackup);
			_butBackUpNow=new OpenPmsDental.UI.Button();
			_butBackUpNow.Name="butBackUpNow";
			_butBackUpNow.Text=Lan.g(this,"Back Up Now");
			_butBackUpNow.Visible=false;
			_butBackUpNow.Bounds=Reading_Scale(577,8,101,26);
			_butBackUpNow.Click+=butBackUpNow_Click;
			LayoutManager.Add(_butBackUpNow,tabPageBackup);
			OpenPmsDental.UI.Button butRefreshStatus=new OpenPmsDental.UI.Button();
			butRefreshStatus.Name="butRefreshStatus";
			butRefreshStatus.Text=Lan.g(this,"Refresh");
			butRefreshStatus.Bounds=Reading_Scale(684,8,84,26);
			butRefreshStatus.Click+=(sender,e) => Reading_FillStatus();
			LayoutManager.Add(butRefreshStatus,tabPageBackup);
			_labelRestore=new Label();
			_labelRestore.Name="labelRestoreAtServer";
			_labelRestore.Text=Lan.g(this,"The server makes the backups. One is restored there too, by whoever looks after it: the server's guide for administrators says how. Have one restored for a trial from time to time: only that shows that the backups "
				+"are good.");
			_labelRestore.Bounds=Reading_Scale(8,240,760,36);
			LayoutManager.Add(_labelRestore,tabPageBackup);
			//Remove Old Data: the wiki is being replaced, and the server looks after its database itself.
			foreach(Control control in new Control[] { checkWikiListHist,checkWikiPageHist,checkArchiveDoBackupFirst,checkOptimize,groupBoxBackupConnection }) {
				control.Visible=false;
			}
			foreach(OpenPmsDental.UI.CheckBox checkBox in new[] { checkWikiListHist,checkWikiPageHist,checkArchiveDoBackupFirst,checkOptimize }) {
				checkBox.Checked=false;
			}
			label7.Text=Lan.g(this,"This removes old entries up to and with the day that you choose. Open PMS looks for a backup first: what is removed can't be brought back from here. The Audit Trail's entries of the last 12 months "
				+"always stay.");
			labelSelectTables.Text=Lan.g(this,"What to remove:");
			checkSecurityLog.Text=Lan.g(this,"Audit Trail");
			checkEmailMessage.Text=Lan.g(this,"E-mails");
			checkTaskHist.Text=Lan.g(this,"History of tasks");
			label2.Text=Lan.g(this,"Up to and with this day:");
			LayoutManager.MoveWidth(checkTaskHist,checkSecurityLog.Width);
			LayoutManager.MoveLocation(checkTaskHist,checkWikiListHist.Location);
			LayoutManager.MoveLocation(label2,new Point(label2.Left,checkWikiPageHist.Top));
			LayoutManager.MoveLocation(dateTimeArchive,new Point(dateTimeArchive.Left,label2.Bottom+LayoutManager.Scale(2)));
			LayoutManager.MoveLocation(butSaveArchiveData,new Point(dateTimeArchive.Left,dateTimeArchive.Bottom+LayoutManager.Scale(8)));
			LayoutManager.MoveLocation(butArchive,new Point(butSaveArchiveData.Right+LayoutManager.Scale(6),butSaveArchiveData.Top));
		}

		private Rectangle Reading_Scale(int x,int y,int width,int height) {
			return new Rectangle(LayoutManager.Scale(x),LayoutManager.Scale(y),LayoutManager.Scale(width),LayoutManager.Scale(height));
		}

		private void Reading_FillStatus() {
			SystemBackupStatus? systemBackupStatus=null;
			Cursor=Cursors.WaitCursor;
			bool isRead=InsuranceL.TrySave(() => systemBackupStatus=ServerBackups.GetStatus());
			Cursor=Cursors.Default;
			if(isRead) {
				Reading_ShowStatus(systemBackupStatus!);
			}
		}

		///<summary>Also called by the gallery.</summary>
		private void Reading_ShowStatus(SystemBackupStatus systemBackupStatus) {
			_labelHeadline!.Text=ServerBackups.GetHeadline(systemBackupStatus);
			_butBackUpNow!.Visible=ServerBackups.CanAskForOne(systemBackupStatus);
			_gridStatus!.BeginUpdate();
			_gridStatus.Columns.Clear();
			_gridStatus.Columns.Add(new GridColumn(Lan.g(this,"What"),260));
			_gridStatus.Columns.Add(new GridColumn(Lan.g(this,"State"),300) { IsWidthDynamic=true });
			_gridStatus.ListGridRows.Clear();
			foreach((string name,string text) in ServerBackups.GetLines(systemBackupStatus)) {
				_gridStatus.ListGridRows.Add(new GridRow(name,text));
			}
			_gridStatus.EndUpdate();
		}

		private void butBackUpNow_Click(object? sender,EventArgs e) {
			SystemBackupStatus? systemBackupStatus=null;
			if(!InsuranceL.TrySave(() => systemBackupStatus=BackupBefore.Make())) {
				return;
			}
			if(systemBackupStatus==null) {//the user no longer waits
				Reading_FillStatus();
				return;
			}
			Reading_ShowStatus(systemBackupStatus);
		}

		///<summary>Whether the old data may go: something is chosen, the user says yes, and there is a backup or the user goes on without one.</summary>
		private bool Reading_CanRemoveOldData() {
			if(!checkSecurityLog.Checked && !checkEmailMessage.Checked && !checkTaskHist.Checked) {
				MsgBox.Show(this,"Please select what to remove first.");
				return false;
			}
			string question=Lan.g(this,"This removes the selected data up to")+" "+dateTimeArchive.Value.ToShortDateString()+". "+Lan.g(this,"It can't be brought back from here. Continue?");
			if(MessageBox.Show(this,question,"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
				return false;
			}
			return _backupBefore.TryBefore(ServerBackups.StepRemoveOldData);
		}

		private void Reading_SaveArchive() {
			if(!PrefsL.TrySave(_prefsShown,() => Prefs.UpdateDateT(PrefName.ArchiveDate,dateTimeArchive.Value.Date))) {
				return;
			}
			DataValid.SetInvalid(InvalidType.Prefs);
			MsgBox.Show(this,"Saved");
		}
	}
}
