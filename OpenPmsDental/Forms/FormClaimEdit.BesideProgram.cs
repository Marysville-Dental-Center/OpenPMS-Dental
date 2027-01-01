// FB-2d-1 part C (docs/specs/fb2d-windows-beside-the-program.md, section 3.2, and docs/specs/fb2-chart-notes-and-claims.md, 4.3): Edit Claim
// beside the program, and one person at a time. Opening the window takes the claim's lock (RecordLocks); anyone else gets the claim read-only
// with a band naming who has it, and Edit now once it is given back. The open window marks its lock every minute; Security Admin may release a
// lock by hand (logged). Closing the window by any path gives the lock back.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data.Common;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		#region Fields - lock
		///<summary>True while this window holds the claim's lock.</summary>
		private bool _isLockHeld;
		///<summary>True while the window is read-only because someone else has the claim (or this window's hold was released by hand).</summary>
		private bool _isLockReadOnly;
		///<summary>Who had the claim when the band was last filled; null when the band offers Edit now.</summary>
		private RecordLock? _recordLockOther;
		private Timer? _timerLock;
		private Panel? _panelLockBand;
		private System.Windows.Forms.Label? _labelLockBand;
		private UI.Button? _butLockEditNow;
		private UI.Button? _butLockRelease;
		///<summary>Set by the window's opener when Edit Claim is beside the program: Edit now closes this window and asks the opener for a fresh
		///one. Null for a blocking caller: Edit now then opens a fresh blocking window in this one's place.</summary>
		public Action<Claim>? ActionReopen;
		#endregion Fields - lock

		///<summary>A window shown beside the program (Show, not ShowDialog) does not close when DialogResult is set.</summary>
		private void CloseIfBesideProgram() {
			if(!Modal && !IsDisposed && !Disposing) {
				Close();
			}
		}

		///<summary>For who opened it, once it is closed: by a Save or a Delete of its own. It also closes with OK when somebody else had deleted the claim, and then it has saved nothing.</summary>
		public bool IsSavedAtClosing => DialogResult==DialogResult.OK && !_isClaimGone;

		#region Beside the program: PatientWindows
		///<summary>What a person changed in the fields since the window was filled or saved; null until it is filled.</summary>
		private TypedEditWatch? _typedEditWatch;

		///<summary>Rule 5: closing now loses the payments typed into the grid (FB-2a.5), or what a person changed in the claim's fields. What the window itself filled in or
		///calculated asks nothing, such as the status and the date of a payment that was just entered.</summary>
		public bool HasUnsavedChanges() {
			return !_isLockReadOnly && (_dictPayStaged.Count>0 || (!_isNotAuthorized && !_isClinicHidden && _typedEditWatch?.IsChanged==true));
		}

		///<summary>Rule 5, Yes: Save with every check it makes today. False when a check refused: the window stays open.</summary>
		public bool SaveAndClose() {
			if(_isLockReadOnly) {
				Close();
				return true;
			}
			butSave_Click(this,EventArgs.Empty);
			return IsDisposed || DialogResult==DialogResult.OK;
		}

		///<summary>Rule 5, No: closes without saving the typed payments and without the "Changes will be lost" question.</summary>
		public void CloseWithoutSaving() {
			if(_dictPayStaged.Count>0) {
				PayInPlace_Discard();
			}
			_isClosingWithoutQuestion=true;
			Close();
		}

		///<summary>True for a close the user already answered (rule 5's No), so FormClosing does not ask again.</summary>
		private bool _isClosingWithoutQuestion;
		#endregion Beside the program: PatientWindows

		#region Lock
		///<summary>End of Load: takes the claim's lock, or makes the window read-only with the band when someone else has it. A window that is
		///read-only already (no permission, a hidden clinic) takes no lock: it cannot write.</summary>
		private void Lock_Init(bool isReadOnlyAlready) {
			if(_claim==null || _claim.ClaimNum==0 || IsDisposed || isReadOnlyAlready) {
				return;
			}
			FormClosed+=Lock_FormClosed;
			if(IsReadThroughApi) {
				LockReads_Take();
				return;
			}
			RecordLock? recordLockOther;
			try {
				recordLockOther=RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,_claim.ClaimNum,Security.CurUser.UserNum,ODEnvironment.MachineName,
					ClaimEditLocks.GetFreeMinutes());
			}
			catch(DbException ex) {
				//A database without the table (a step not run yet) or a lost connection: Edit Claim works as before, without the lock.
				Logger.WriteLine("Edit Claim lock for claim "+_claim.ClaimNum+" not taken: "+ex.Message,"ClaimEditLock");
				return;
			}
			_timerLock=new Timer { Interval=ClaimEditLocks.KEEP_ALIVE_SECONDS*1000 };
			_timerLock.Tick+=Lock_TimerTick;
			_timerLock.Start();
			if(recordLockOther==null) {
				_isLockHeld=true;
				return;
			}
			Lock_MakeReadOnly();
			Lock_ShowHeld(recordLockOther);
		}

		private void Lock_TimerTick(object? sender,EventArgs e) {
			if(IsReadThroughApi) {
				LockReads_Tick();
				return;
			}
			try {
				if(_isLockHeld) {
					if(!RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,_claim.ClaimNum,Security.CurUser.UserNum,ODEnvironment.MachineName)) {
						_isLockHeld=false;
						Lock_MakeReadOnly();
						Lock_ShowBand(ClaimEditLocks.TEXT_LOST,isEditNow:false,isRelease:false);
					}
					return;
				}
				if(!_isLockReadOnly || _recordLockOther==null) {
					return;
				}
				RecordLock? recordLock=RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,_claim.ClaimNum,ClaimEditLocks.GetFreeMinutes());
				if(recordLock==null) {
					Lock_ShowFreed(_recordLockOther);
				}
				else if(recordLock.ForkRecordLockNum!=_recordLockOther.ForkRecordLockNum) {
					Lock_ShowHeld(recordLock);
				}
			}
			catch(DbException ex) {
				Logger.WriteLine("Edit Claim lock check for claim "+_claim.ClaimNum+" failed: "+ex.Message,"ClaimEditLock");
			}
		}

		///<summary>Every closing path gives the lock back (OK, Cancel, the close box, a patient change, log off, closing the program).</summary>
		private void Lock_FormClosed(object? sender,FormClosedEventArgs e) {
			_isLockClosed=true;
			_apiScreenLock?.Dispose();
			_timerLock?.Stop();
			_timerLock?.Dispose();
			_timerLock=null;
			if(!_isLockHeld) {
				return;
			}
			_isLockHeld=false;
			Lock_GiveBack();
		}

		private void Lock_GiveBack() {
			try {
				if(IsReadThroughApi) {
					long claimNum=_claim.ClaimNum;
					//CLICKS: the window does not wait for it; the program's end does. One that fails is in the log.
					OpenPmsDentalBusiness.Api.PatientsArea.BackgroundSaves.Shared.Run(() => ClaimEditLockCalls.GiveBack(claimNum));
				}
				else {
					RecordLocks.Release(RecordLocks.TYPE_CLAIM,_claim.ClaimNum,Security.CurUser.UserNum,ODEnvironment.MachineName);
				}
			}
			catch(Exception ex) when(ex is DbException || ex is ApiException) {
				//The lock is freed after the setting's minutes without its mark.
				Logger.WriteLine("Edit Claim lock for claim "+_claim.ClaimNum+" not given back: "+ex.Message,"ClaimEditLock");
			}
		}

		///<summary>Read-only: every control disabled, except the tabs (to read them), Preview and Print, and the band.</summary>
		private void Lock_MakeReadOnly() {
			_isLockReadOnly=true;
			SetFormReadOnly(PanelClient);
			butPreview.Enabled=true;
			butPrint.Enabled=true;
		}

		private void Lock_ShowHeld(RecordLock recordLock) {
			_recordLockOther=recordLock;
			Lock_ShowBand(ClaimEditLocks.GetTextHeld(Userods.GetName(recordLock.UserNum),recordLock.ComputerName,recordLock.DateTimeTaken),
				isEditNow:false,isRelease:Security.IsAuthorized(EnumPermType.SecurityAdmin,true));
		}

		private void Lock_ShowFreed(RecordLock recordLockGone) {
			_recordLockOther=null;
			Lock_ShowBand(ClaimEditLocks.GetTextFreed(Userods.GetName(recordLockGone.UserNum)),isEditNow:true,isRelease:false);
		}

		///<summary>The band across the bottom row, between History and Save, where the Delete note was (Delete is disabled while read-only).</summary>
		private void Lock_ShowBand(string text,bool isEditNow,bool isRelease) {
			if(_panelLockBand==null) {
				Control parent=label20.Parent;
				int left=butHistory.Right+LayoutManager.Scale(8);
				int top=label20.Top;
				Rectangle rectangle=new Rectangle(left,top,butSave.Left-LayoutManager.Scale(8)-left,butSave.Bottom-top);
				_panelLockBand=new Panel { Bounds=rectangle,BackColor=UiTheme.WarningSubtle,Name="panelLockBand" };
				int widthButton=LayoutManager.Scale(75);
				int gap=LayoutManager.Scale(4);
				_butLockEditNow=new UI.Button { Text=Lan.g(this,"Edit now"),Name="butLockEditNow",
					Bounds=new Rectangle(rectangle.Width-widthButton-gap,(rectangle.Height-butSave.Height)/2,widthButton,butSave.Height) };
				_butLockEditNow.Click+=butLockEditNow_Click;
				_butLockRelease=new UI.Button { Text=Lan.g(this,"Release"),Name="butLockRelease",Bounds=_butLockEditNow.Bounds };
				_butLockRelease.Click+=butLockRelease_Click;
				_labelLockBand=new System.Windows.Forms.Label { Name="labelLockBand",ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Font=Font,
					TextAlign=ContentAlignment.MiddleLeft,Bounds=new Rectangle(gap,0,rectangle.Width-widthButton-3*gap,rectangle.Height) };
				_panelLockBand.Controls.Add(_labelLockBand);
				_panelLockBand.Controls.Add(_butLockEditNow);
				_panelLockBand.Controls.Add(_butLockRelease);
				label20.Visible=false;
				LayoutManager.Add(_panelLockBand,parent);
				_panelLockBand.BringToFront();
			}
			_labelLockBand!.Text=Lan.g(this,text);
			_butLockEditNow!.Visible=isEditNow;
			_butLockRelease!.Visible=isRelease;
			_panelLockBand.Enabled=true;
			foreach(Control control in _panelLockBand.Controls) {
				control.Enabled=true;
			}
		}

		///<summary>Edit now: takes the lock and reloads the claim in a fresh window. Never by itself: two waiting people would race.</summary>
		private void butLockEditNow_Click(object? sender,EventArgs e) {
			RecordLock? recordLockOther;
			try {
				if(IsReadThroughApi) {
					ClaimEditLockState claimEditLockState=ClaimEditLockCalls.Take(_claim.ClaimNum);
					recordLockOther=claimEditLockState.IsMine ? null : claimEditLockState.Holder;
				}
				else {
					recordLockOther=RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,_claim.ClaimNum,Security.CurUser.UserNum,ODEnvironment.MachineName,
						ClaimEditLocks.GetFreeMinutes());
				}
			}
			catch(Exception ex) when(ex is DbException || ex is ApiException) {
				Logger.WriteLine("Edit Claim lock for claim "+_claim.ClaimNum+" not taken on Edit now: "+ex.Message,"ClaimEditLock");
				if(IsLockRefused(ex)) {
					_butLockEditNow!.Visible=false;
					return;
				}
				MsgBox.Show(this,"The claim could not be opened for editing. Try again.");
				return;
			}
			if(recordLockOther!=null) {//someone else was quicker
				Lock_ShowHeld(recordLockOther);
				return;
			}
			//The fresh window finds the lock held by this user at this computer and keeps it; this one must not give it back when it closes.
			_isLockHeld=false;
			Claim? claim=IsReadThroughApi ? _claim.Copy() : Claims.GetClaim(_claim.ClaimNum);//read through the API, the fresh window reads it, and says when it is gone
			if(claim==null) {
				Lock_GiveBack();
				MsgBox.Show(this,"The claim has been deleted.");
				_isClosingWithoutQuestion=true;
				Close();
				return;
			}
			_isClosingWithoutQuestion=true;
			if(ActionReopen!=null) {
				Action<Claim> actionReopen=ActionReopen;
				Close();
				actionReopen(claim);
				return;
			}
			Hide();
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,_patient,_family);
			formClaimEdit.IsNew=false;
			formClaimEdit.IsFromBatchWindow=IsFromBatchWindow;
			formClaimEdit.ShowDialog();
			DialogResult=formClaimEdit.DialogResult==DialogResult.OK ? DialogResult.OK : DialogResult.Cancel;
		}

		///<summary>Release by hand (Security Admin): frees the lock at once and writes the security log. The holder's window turns read-only at its
		///next minute.</summary>
		private void butLockRelease_Click(object? sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Release the other person's hold on this claim? Payments they typed but did not save are not saved.")) {
				return;
			}
			RecordLock? recordLock=null;
			try {
				if(IsReadThroughApi) {
					ClaimEditLockCalls.Release(_claim.ClaimNum);//and it writes the security log
				}
				else {
					recordLock=RecordLocks.ReleaseAny(RecordLocks.TYPE_CLAIM,_claim.ClaimNum);
				}
			}
			catch(Exception ex) when(ex is DbException || ex is ApiException) {
				Logger.WriteLine("Edit Claim lock for claim "+_claim.ClaimNum+" not released: "+ex.Message,"ClaimEditLock");
				MsgBox.Show(this,"The hold could not be released. Try again.");
				return;
			}
			if(recordLock!=null) {
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,_claim.PatNum,
					ClaimEditLocks.GetLogTextReleased(_claim.ClaimNum,Userods.GetName(recordLock.UserNum),recordLock.ComputerName));
				Lock_ShowFreed(recordLock);
				return;
			}
			if(_recordLockOther!=null) {
				Lock_ShowFreed(_recordLockOther);
			}
		}
		#endregion Lock
	}
}
