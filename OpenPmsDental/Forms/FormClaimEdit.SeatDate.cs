// SEAT-DATE-2 (docs/specs/seat-date-claims.md, sections 2 and 9; docs/port-notes/SEAT-DATE.md): Edit Claim's strip for a prosthetic claim the
// OpenPMS API keeps until its seat. While the hold waits: two lines above the procedures grid, as wide as it, in the theme's notice colours, with Keep
// Waiting, Send on Prep Date and Date on Seat on the right, and the status list locked at the claim's stored status (U, or H for a claim behind it:
// the API refuses any other, OpenPMS-Dental-API 909310e). Once released: one line, no buttons. Each button saves the window's changes first (the
// stored status kept), then calls with the ETag that save answered, then reads the claim and its hold again. Shown only when the API serves the
// feature ClaimSeatDate with the claims area; the hold is read off the UI thread. The logic is in ClaimsSeatDate.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Claim=OpenPmsDentalBusiness.Claim;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		#region Fields - seat date
		private ApiEventRefresh<long,SeatHoldRead>? _apiEventRefreshSeat;
		private ClaimSeatHold? _claimSeatHold;
		private SeatHoldStrip? _seatHoldStrip;
		private Panel? _panelSeat;
		private System.Windows.Forms.Label? _labelSeatLine1;
		private System.Windows.Forms.Label? _labelSeatLine2;
		private UI.Button? _butSeatKeepWaiting;
		private UI.Button? _butSeatPrepDate;
		private UI.Button? _butSeatDateOnSeat;
		private ToolTip? _toolTipSeat;
		///<summary>The height the strip took from the procedures grid (0: no strip shown).</summary>
		private int _heightSeatTaken;
		///<summary>The grid's designer minimum height (it never shrinks below it on a resize), before the strip took its share; null while the strip takes none.</summary>
		private int? _heightGridMinBeforeSeat;
		///<summary>The status list's Enabled before the strip locked it (null while it is not locked).</summary>
		private bool? _isStatusEnabledBeforeSeat;
		///<summary>The claim's stored status, as getClaim answered it with the hold (else as the window read it); "" before the hold is read.</summary>
		private string _claimStatusSeatStored="";
		///<summary>While the claim waits: the stored status the lock shows and every save sends (UpdateClaim, Seat_KeepStoredStatus); null otherwise.
		///</summary>
		private string? _claimStatusSeatLocked;
		///<summary>The ETag of the window's last save through saveClaimEdit (UpdateClaimRouted); "" before one.</summary>
		private string _eTagSaved="";
		#endregion Fields - seat date

		///<summary>SEAT-DATE-2: true when a seat button saved this new claim (it is no longer new: Cancel keeps it), so New Claim counts it as saved.
		///</summary>
		public bool IsSavedNewBySeat { get; private set; }

		///<summary>At the end of Load: reads the claim's hold off the UI thread when the API serves the seat-date parts here (section 7).</summary>
		private void Seat_Init() {
			if(!ApiClaims.IsSeatDateServedKept() || IsReadThroughApi) {//READS-RD6: it comes with the claim (Reads_ShowRows)
				return;
			}
			_apiEventRefreshSeat=new ApiEventRefresh<long,SeatHoldRead>("Edit Claim's seat hold",ClaimsSeatDate.ReadHold,
				(claimNum,read) => Seat_Show(read.Hold,read.ClaimStatus),
				x => BeginInvoke(x));
			_apiEventRefreshSeat.Request(_claim.ClaimNum);
			FormClosed+=(sender,e) => {
				_apiEventRefreshSeat?.Dispose();
				_apiEventRefreshSeat=null;
				_toolTipSeat?.Dispose();
				_toolTipSeat=null;
			};
		}

		///<summary>On the UI thread: the strip for the hold, and the claim's stored status as getClaim answered it with the hold (claimStatusApi; else the
		///window's own read).</summary>
		private void Seat_Show(ClaimSeatHold? claimSeatHold,string claimStatusApi) {
			if(IsDisposed) {
				return;
			}
			_claimSeatHold=claimSeatHold;
			//else the status read last from the practice database: after a call, the claim read again (Seat_After); before one, as the window opened
			_claimStatusSeatStored=ClaimsSeatDate.GetStatusStored(claimStatusApi,_claimStatusSeatStored!="" ? _claimStatusSeatStored : _claimOld?.ClaimStatus);
			List<long> listClaimProcNums=_listClaimProcsForClaim.Select(x => x.ProcNum).Where(x => x>0).ToList();
			List<long> listProcNumsHeld=claimSeatHold?.ProcNums??new List<long>();
			List<Procedure> listProceduresHeld=_listProcedures.Where(x => listProcNumsHeld.Contains(x.ProcNum)).ToList();
			_seatHoldStrip=ClaimsSeatDate.GetStrip(claimSeatHold,_claim.ClaimNum,listClaimProcNums,listProceduresHeld,
				(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers),Userods.GetName,x => Lan.g(this,x));
			bool isEditable=!_isNotAuthorized && !_isClinicHidden && !_isLockReadOnly && Security.IsAuthorized(EnumPermType.ClaimSend,true);
			Seat_Apply(_seatHoldStrip,isEditable);
		}

		///<summary>On the UI thread: the strip's lines, its buttons (enabled when isEditable) and the status lock (the gallery passes its fictional
		///strips here).</summary>
		private void Seat_Apply(SeatHoldStrip seatHoldStrip,bool isEditable) {
			_seatHoldStrip=seatHoldStrip;
			if(seatHoldStrip.Shown==SeatHoldShown.None) {
				Seat_HideStrip();
				Seat_LockStatus(false);
				return;
			}
			bool isWaiting=seatHoldStrip.Shown==SeatHoldShown.Waiting;
			Seat_ShowStrip(isWaiting,isEditable);
			_labelSeatLine1!.Text=seatHoldStrip.Line1;
			_labelSeatLine2!.Text=seatHoldStrip.Line2;
			_toolTipSeat!.SetToolTip(_labelSeatLine1,seatHoldStrip.Line1);
			Seat_LockStatus(isWaiting);
		}

		///<summary>The strip over the grid's top, as wide as the grid: two lines and the buttons while waiting, one line once released. The grid moves
		///down and is shortened by the strip's height, through the layout manager so 150% keeps it.</summary>
		private void Seat_ShowStrip(bool isWaiting,bool isEditable) {
			int gap=LayoutManager.Scale(4);
			int heightLine=butSave.Height-LayoutManager.Scale(4);
			int heightStrip=isWaiting ? 2*heightLine+3*gap : heightLine+2*gap;
			if(_panelSeat==null) {
				Control parent=gridProc.Parent??PanelClient;
				_toolTipSeat=new ToolTip();
				_panelSeat=new Panel { BackColor=UiTheme.WarningSubtle,Name="panelSeat",
					Bounds=new Rectangle(gridProc.Left,gridProc.Top,gridProc.Width,heightStrip) };
				_labelSeatLine1=new System.Windows.Forms.Label { Name="labelSeatLine1",ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Font=Font,
					TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true };
				_labelSeatLine2=new System.Windows.Forms.Label { Name="labelSeatLine2",ForeColor=UiTheme.Text,BackColor=UiTheme.WarningSubtle,Font=Font,
					TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true };
				_butSeatKeepWaiting=new UI.Button { Text=Lan.g(this,"Keep Waiting"),Name="butSeatKeepWaiting" };
				_butSeatKeepWaiting.Click+=butSeatKeepWaiting_Click;
				_butSeatPrepDate=new UI.Button { Text=Lan.g(this,"Send on Prep Date"),Name="butSeatPrepDate" };
				_butSeatPrepDate.Click+=butSeatPrepDate_Click;
				_butSeatDateOnSeat=new UI.Button { Text=Lan.g(this,"Date on Seat..."),Name="butSeatDateOnSeat" };
				_butSeatDateOnSeat.Click+=butSeatDateOnSeat_Click;
				_panelSeat.Controls.Add(_labelSeatLine1);
				_panelSeat.Controls.Add(_labelSeatLine2);
				_panelSeat.Controls.Add(_butSeatKeepWaiting);
				_panelSeat.Controls.Add(_butSeatPrepDate);
				_panelSeat.Controls.Add(_butSeatDateOnSeat);
				LayoutManager.Add(_panelSeat,parent);
				_panelSeat.BringToFront();
			}
			//the grid gives the strip its height (given back first when the strip changes height); its minimum height gives the same
			int heightGrid=gridProc.Height+_heightSeatTaken-heightStrip-gap;
			_heightGridMinBeforeSeat??=gridProc.MinimumSize.Height;
			gridProc.MinimumSize=new Size(gridProc.MinimumSize.Width,Math.Max(0,Math.Min(_heightGridMinBeforeSeat.Value,heightGrid)));
			LayoutManager.Move(gridProc,new Rectangle(gridProc.Left,gridProc.Top-_heightSeatTaken+heightStrip+gap,gridProc.Width,heightGrid));
			_heightSeatTaken=heightStrip+gap;
			LayoutManager.Move(_panelSeat,new Rectangle(gridProc.Left,gridProc.Top-_heightSeatTaken,gridProc.Width,heightStrip));
			_panelSeat.Visible=true;
			int widthKeep=LayoutManager.Scale(100);
			int widthPrep=LayoutManager.Scale(120);
			int widthSeat=LayoutManager.Scale(100);
			int heightButton=butSave.Height;
			int topButton=(heightStrip-heightButton)/2;
			int leftSeat=_panelSeat.Width-gap-widthSeat;
			int leftPrep=leftSeat-gap-widthPrep;
			int leftKeep=leftPrep-gap-widthKeep;
			_butSeatDateOnSeat!.Bounds=new Rectangle(leftSeat,topButton,widthSeat,heightButton);
			_butSeatPrepDate!.Bounds=new Rectangle(leftPrep,topButton,widthPrep,heightButton);
			_butSeatKeepWaiting!.Bounds=new Rectangle(leftKeep,topButton,widthKeep,heightButton);
			int widthText=(isWaiting ? leftKeep : _panelSeat.Width)-3*gap;
			_labelSeatLine1!.Bounds=new Rectangle(2*gap,gap,widthText,heightLine);
			_labelSeatLine2!.Bounds=new Rectangle(2*gap,2*gap+heightLine,widthText,heightLine);
			_labelSeatLine2.Visible=isWaiting;
			foreach(UI.Button button in new[] { _butSeatKeepWaiting,_butSeatPrepDate,_butSeatDateOnSeat }) {
				button.Visible=isWaiting;
				button.Enabled=isEditable;
			}
		}

		private void Seat_HideStrip() {
			if(_panelSeat==null || _heightSeatTaken==0) {
				return;
			}
			_panelSeat.Visible=false;
			LayoutManager.Move(gridProc,new Rectangle(gridProc.Left,gridProc.Top-_heightSeatTaken,gridProc.Width,gridProc.Height+_heightSeatTaken));
			_heightSeatTaken=0;
			if(_heightGridMinBeforeSeat!=null) {
				gridProc.MinimumSize=new Size(gridProc.MinimumSize.Width,_heightGridMinBeforeSeat.Value);
				_heightGridMinBeforeSeat=null;
			}
		}

		///<summary>While waiting the status list shows the claim's stored status (U, or H for a claim behind it) and is disabled, with the tooltip saying
		///how to send it now (the owner, question 5); every save keeps that status (Seat_KeepStoredStatus).</summary>
		private void Seat_LockStatus(bool isLocked) {
			if(isLocked) {
				_isStatusEnabledBeforeSeat??=comboClaimStatus.Enabled;
				_claimStatusSeatLocked=_claimStatusSeatStored=="" ? null : _claimStatusSeatStored;
				int indexStored=_listClaimStatuses?.FindIndex(x => x.GetDescription(true)==_claimStatusSeatLocked)??-1;
				if(indexStored>=0) {
					comboClaimStatus.SelectedIndex=indexStored;
				}
				comboClaimStatus.Enabled=false;
				string tip=Lan.g(this,ClaimsSeatDate.TextStatusLocked);
				_toolTipSeat?.SetToolTip(comboClaimStatus,tip);
				_toolTipSeat?.SetToolTip(label2,tip);
				return;
			}
			_claimStatusSeatLocked=null;
			if(_isStatusEnabledBeforeSeat!=null) {
				comboClaimStatus.Enabled=_isStatusEnabledBeforeSeat.Value;
				_isStatusEnabledBeforeSeat=null;
			}
			_toolTipSeat?.SetToolTip(comboClaimStatus,"");
			_toolTipSeat?.SetToolTip(label2,"");
		}

		///<summary>In UpdateClaim, after the status is taken from the list: a waiting claim keeps its stored status whatever the list shows (the API
		///refuses another, 409 claim_seat_held).</summary>
		private void Seat_KeepStoredStatus() {
			_claim.ClaimStatus=ClaimsSeatDate.GetStatusToSave(_claim.ClaimStatus,_claimStatusSeatLocked);
		}

		private void butSeatKeepWaiting_Click(object? sender,EventArgs e) {
			if(!Seat_SaveFirst(out string eTag)) {
				return;
			}
			SeatHoldCallResult seatHoldCallResult;
			using(Reads_BeginSaves()) {
				seatHoldCallResult=ClaimsSeatDate.KeepWaiting(_claim.ClaimNum,eTag);
			}
			Seat_After(seatHoldCallResult);
		}

		private void butSeatPrepDate_Click(object? sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,ClaimsSeatDate.TextAskPrepDate)) {
				return;
			}
			if(!Seat_SaveFirst(out string eTag)) {
				return;
			}
			SeatHoldCallResult seatHoldCallResult;
			using(Reads_BeginSaves()) {
				seatHoldCallResult=ClaimsSeatDate.Release(_claim.ClaimNum,eTag,ApiClaims.ReleaseOnPrepDate);
			}
			Seat_After(seatHoldCallResult);
		}

		private void butSeatDateOnSeat_Click(object? sender,EventArgs e) {
			List<string> listSeatCodes=_seatHoldStrip?.ListSeatCodes??new List<string>();
			ToothNumberingNomenclature nomenclature=(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers);
			//read again, a seat may have been completed since the window opened
			IReadOnlyList<Procedure>? listProcedures=GetSeatProceduresNow();
			if(listProcedures==null) {
				return;
			}
			List<SeatProcedureRow> listRows=ClaimsSeatDate.GetSeatProcedures(listProcedures,listSeatCodes,
				x => ProcedureCodes.GetStringProcCode(x,doThrowIfMissing:false),x => Providers.GetAbbr(x),nomenclature,x => Lan.g(this,x));
			if(listRows.Count==0) {
				MessageBox.Show(this,ClaimsSeatDate.GetNoSeatProcedureText(listSeatCodes,x => Lan.g(this,x)));
				return;
			}
			List<GridColumn> listGridColumns=new List<GridColumn> {
				new GridColumn(Lan.g(this,"Date"),80,HorizontalAlignment.Center),
				new GridColumn(Lan.g(this,"Code"),70),
				new GridColumn(Lan.g(this,"Teeth"),80){ IsWidthDynamic=true },
				new GridColumn(Lan.g(this,"Provider"),80)
			};
			List<GridRow> listGridRows=new List<GridRow>();
			foreach(SeatProcedureRow seatProcedureRow in listRows) {
				GridRow gridRow=new GridRow(seatProcedureRow.ProcDate.ToShortDateString(),seatProcedureRow.ProcCode,seatProcedureRow.Teeth,
					seatProcedureRow.Provider);
				gridRow.Tag=seatProcedureRow;
				listGridRows.Add(gridRow);
			}
			long seatProcNum;
			using(FormGridSelection formGridSelection=new FormGridSelection(listGridColumns,listGridRows,Lan.g(this,"Date on Seat"),
				Lan.g(this,"Completed seat procedures")))
			{
				if(formGridSelection.ShowDialog()!=DialogResult.OK || formGridSelection.ListSelectedTags.Count==0) {
					return;
				}
				seatProcNum=((SeatProcedureRow)formGridSelection.ListSelectedTags[0]).ProcNum;
			}
			if(!Seat_SaveFirst(out string eTag)) {
				return;
			}
			SeatHoldCallResult seatHoldCallResult;
			using(Reads_BeginSaves()) {
				seatHoldCallResult=ClaimsSeatDate.Release(_claim.ClaimNum,eTag,ApiClaims.ReleaseOnSeat,seatProcNum);
			}
			Seat_After(seatHoldCallResult);
		}

		///<summary>The window's own changes first, as OK saves them (the stored status kept; a new claim saved as new), and the ETag that save answered.
		///False when the save was refused (shown) or a question cancelled.</summary>
		private bool Seat_SaveFirst(out string eTag) {
			eTag="";
			if(!ClaimIsValid()) {
				return false;
			}
			_eTagSaved="";
			_isOkSave=IsNew;//a new claim is written as new ("New claim created"), as OK writes it
			try {
				UpdateClaim();
			}
			finally {
				_isOkSave=false;
			}
			if(_isClaimSaveRefused) {
				return false;
			}
			if(IsNew) {//saved: Cancel no longer takes it back
				IsNew=false;
				IsSavedNewBySeat=true;
			}
			eTag=_eTagSaved;
			return eTag!="";
		}

		///<summary>After a call: its refusal in the API's words; then the claim, its procedures and its hold read again and drawn, as after Split.</summary>
		private void Seat_After(SeatHoldCallResult seatHoldCallResult) {
			if(!seatHoldCallResult.IsDone && seatHoldCallResult.ErrorText!="") {
				MessageBox.Show(this,seatHoldCallResult.ErrorText);
			}
			if(!RefreshClaimAndRows()) {
				MsgBox.Show(this,"Claim has been deleted by another user.");
				DialogResult=DialogResult.Cancel;
				CloseIfBesideProgram();
				return;
			}
			//the status stored now (a release changed it): kept until the hold read after it locks or unlocks the list again
			_claimStatusSeatStored=ClaimsSeatDate.GetStatusStored(_claim.ClaimStatus,null);
			if(_claimStatusSeatLocked!=null) {
				_claimStatusSeatLocked=_claimStatusSeatStored=="" ? null : _claimStatusSeatStored;
			}
			if(!IsReadThroughApi) {
				_listProcedures=Procedures.Refresh(_patient.PatNum);
			}
			FillForm();
			_apiEventRefreshSeat?.Request(_claim.ClaimNum);
		}
	}
}
