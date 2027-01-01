// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.5.1 and section 7): the Commlog window saved through the OpenPMS API: Save, the autosave (in the background, so that
// no typing waits for it), closing without saving, Delete; and what happens to an entry that cannot be saved as the program closes, whatever saves it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDental {
	public partial class FrmCommItem {
		///<summary>All workstations are shut down: the program does not wait longer for an answer.</summary>
		private static readonly TimeSpan _timeoutClosing=TimeSpan.FromSeconds(5);
		///<summary>Null while the program writes commlogs itself.</summary>
		private CommlogWindowSave? _commlogWindowSave;
		private bool _isAutosaveRunning;
		private bool _isClosedHere;
		///<summary>The entry shows what was kept on this computer, which is not saved.</summary>
		private bool _isKeptShown;
		///<summary>Its Load came to the end. False for a window that closed by itself as it opened, because something could not be read or the user may not: nobody saw what it was given to show.</summary>
		public bool IsFilled { get; private set; }

		private bool Routed_Save(bool showMsg,TimeSpan? timeout) {
			Commlog commlog=_commlog.Copy();
			try {
				_commlogWindowSave!.Save(commlog,isAutosave:false,timeout);
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: a commlog was not saved: "+ex.ToLogLine());
				if(showMsg) {
					SetupListsL.ShowRefusal(ex);
				}
				return false;
			}
			Routed_TakeStored(commlog);
			if(IsPersistent) {
				_commlogWindowSave.StartAnother();
				AfterPersistentSave();
			}
			return true;
		}

		private void Routed_TakeStored(Commlog commlog) {
			_commlog.CommlogNum=commlog.CommlogNum;
			_commlog.DateTEntry=commlog.DateTEntry;
			_commlog.IsNew=false;
			commlog.IsNew=false;
			_commlogOld=commlog;
			textCommlogNum.Text=commlog.CommlogNum.ToString();
		}

		///<summary>What is shown now is stored in the background. Not stored, it stays in the window, the title says so, and the next tick tries again.</summary>
		private async void Routed_AutoSave() {
			if(_isAutosaveRunning) {
				return;
			}
			_isAutosaveRunning=true;
			Commlog commlog=_commlog.Copy();
			try {
				await System.Threading.Tasks.Task.Run(() => _commlogWindowSave!.Save(commlog,isAutosave:true));
				if(_isClosedHere) {
					return;
				}
				Routed_TakeStored(commlog);
				this.Text=Lans.g(this,"Communication Item - Saved:")+" "+DateTime.Now;
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: a commlog was not saved by itself: "+ex.ToLogLine());
				if(!_isClosedHere) {
					this.Text=Lans.g(this,"Communication Item - Not saved yet:")+" "+ex.Message;
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("MA-ROUTE-TASKS: a commlog was not saved by itself: "+ex.GetType().Name);
			}
			finally {
				_isAutosaveRunning=false;
			}
		}

		///<summary>Closed without Save: what an autosave stored is deleted, one that is under way too.</summary>
		private void Routed_Discard() {
			try {
				_commlogWindowSave!.Discard();
			}
			catch(ApiException ex) {
				ApiLog.Write("MA-ROUTE-TASKS: an autosaved commlog was not deleted: "+ex.ToLogLine());
				MsgBox.Show(Lans.g(this,"The commlog that was saved automatically is still in the chart:")+"\r\n"+SetupListsL.GetText(ex));
			}
		}

		///<summary>False: not deleted, and the window stays open.</summary>
		private bool Routed_Delete() {
			try {
				_commlogWindowSave!.Delete();
				IsDeletedHere=true;
				return true;
			}
			catch(ApiException ex) {
				SetupListsL.ShowRefusal(ex);
				return ex.Code==CommlogSaves.CodeTextMessage;//closes then, as it always did
			}
		}

		#region Not saved as the program closes
		///<summary>Shows what was kept on this computer, over the entry the window was opened with. Call it before the window is shown.</summary>
		public void ShowKept(CommlogKept commlogKept) {
			commlogKept.ApplyTo(_commlog);
			_commlog.UserNum=Security.CurUser.UserNum;
			_commlog.Signature="";
			_commlog.SigIsTopaz=false;
			_isKeptShown=true;
		}

		///<summary>The window goes away with the program and its entry is not saved: a field does not read, or nothing answered. It is kept on this computer and offered when the
		///same user signs in here again.</summary>
		private void KeepUnsaved() {
			Commlog commlog=_commlog.Copy();
			commlog.Note=textNote.Text;
			if(DateTime.TryParse(textDateTime.Text,out DateTime dateTime)) {
				commlog.CommDateTime=dateTime;
			}
			if(DateTime.TryParse(textDateTimeEnd.Text,out DateTime dateTimeEnd)) {
				commlog.DateTimeEnd=dateTimeEnd;
			}
			if(listType.SelectedIndex>=0) {
				commlog.CommType=_listDefsCommlogTypes[listType.SelectedIndex].DefNum;
			}
			if(listMode.SelectedIndex>=0) {
				commlog.Mode_=listMode.GetSelected<CommItemMode>();
			}
			if(listSentOrReceived.SelectedIndex>=0) {
				commlog.SentOrReceived=listSentOrReceived.GetSelected<CommSentOrReceived>();
			}
			if((IsPersistent || _commlogOld.IsNew) && string.IsNullOrWhiteSpace(commlog.Note)) {
				return;
			}
			if(IsPersistent) {
				commlog.CommlogNum=0;//the one it saved before
			}
			(System.Text.Json.Nodes.JsonObject body,string idempotencyKey)? unsent=IsValid(false) ? _commlogWindowSave?.GetUnsent(commlog) : null;
			CommlogsKept.ForCurrentUser().Keep(commlog,unsent?.body,unsent?.idempotencyKey??"");
		}
		#endregion Not saved as the program closes
	}
}
