// FB-2a.5 (docs/specs/fb2-chart-notes-and-claims.md, section 4.2): claim payments typed straight into Edit Claim's procedure grid. The rules are
// ClaimPayEntry's (OpenPmsDentalBusiness), the same By Procedure uses; this file holds the window part. FormClaimEdit.cs calls in with one-line
// hooks (Load, FillGrids, the row helper, Save and closing).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormClaimEdit {
		#region Fields - pay in place
		///<summary>Typed values not saved yet, by ClaimProcNum: a copy of the claim procedure with the edits. Owned by this window.</summary>
		private readonly Dictionary<long,ClaimProc> _dictPayStaged=new Dictionary<long,ClaimProc>();
		///<summary>How many payments the OpenPMS API has stored from this window: typed into the rows, By Total, By Procedure and Supplemental.</summary>
		private int _countPayStored;
		///<summary>The claim procedures as they were when staged (audit entries, snapshot, the concurrency check).</summary>
		private readonly Dictionary<long,ClaimProc> _dictPayStagedOld=new Dictionary<long,ClaimProc>();
		///<summary>The staged claim procedures that were not received: Save Payment receives them, as By Procedure does.</summary>
		private readonly HashSet<long> _hashSetPayReceiving=new HashSet<long>();
		private List<Def> _listPayTrackingDefs=new List<Def>();
		private ToolTip _toolTipPay;
		///<summary>The claim status before a payment was typed (shown as an italic Received until Save Payment or Undo), -1 when none.</summary>
		private int _indexClaimStatusBeforePay=-1;
		///<summary>The status box's italic. Keeps no font it did not make: the box's own font could be replaced and disposed by its parent or the
		///layout while the italic was shown, and setting it back threw (closing after a typed payment was discarded).</summary>
		private ControlItalic _controlItalicClaimStatus;
		#endregion Fields - pay in place

		#region Hooks
		///<summary>Called first in Load: the grid takes typed cells while it keeps its multi-row selection.</summary>
		private void PayInPlace_Init() {
			_listPayTrackingDefs=Defs.GetDefsForCategory(DefCat.ClaimPaymentTracking,true);
			gridProc.EditableInMultiSelect=true;
			gridProc.FuncCellIsEditable=(col,row) => PayInPlace_GetRefusal(col,row)=="";
			gridProc.CellEnter+=gridProc_PayCellEnter;
			gridProc.CellTextChanged+=gridProc_PayCellTextChanged;
			gridProc.CellSelectionCommitted+=gridProc_PayCellSelectionCommitted;
			gridProc.MouseDown+=gridProc_PayMouseDown;
			_toolTipPay=new ToolTip();
			_controlItalicClaimStatus=new ControlItalic(comboClaimStatus);
			Disposed+=(sender,e) => {
				_toolTipPay.Dispose();
				_controlItalicClaimStatus.Dispose();
			};
			PayInPlace_UpdateButtons();
		}

		///<summary>Marks the typed columns editable and gives Pay Tracking its choices. Called by FillGrids after the columns are made.</summary>
		private void PayInPlace_SetupColumns() {
			foreach(ClaimPayCell cell in Enum.GetValues(typeof(ClaimPayCell))) {
				int idx=PayInPlace_GetColumnIndex(cell);
				if(idx<0) {
					continue;
				}
				if(cell==ClaimPayCell.PayTracking) {
					List<string> listChoices=new List<string> { Lan.g(this,"None") };
					listChoices.AddRange(_listPayTrackingDefs.Select(x => x.ItemName));
					gridProc.Columns[idx].ListDisplayStrings=listChoices;
					gridProc.Columns[idx].DropDownWidth=160;
				}
				else {
					gridProc.Columns[idx].IsEditable=true;
				}
			}
		}

		///<summary>The claim procedure a row shows: its staged copy when one is being typed.</summary>
		private ClaimProc PayInPlace_GetShown(ClaimProc claimProc) {
			if(_dictPayStaged.TryGetValue(claimProc.ClaimProcNum,out ClaimProc claimProcStaged)) {
				return claimProcStaged;
			}
			return claimProc;
		}

		///<summary>Staged rows shaded, Pay Tracking's choice per row, a row whose credits exceed its fee in the warning colour. Called by FillGrids.
		///</summary>
		private void PayInPlace_AfterRows() {
			int idxPayTracking=PayInPlace_GetColumnIndex(ClaimPayCell.PayTracking);
			for(int i=0;i<gridProc.ListGridRows.Count;i++) {
				if(!(gridProc.ListGridRows[i].Tag is ClaimProc claimProcTag)) {
					continue;
				}
				ClaimProc claimProc=PayInPlace_GetShown(claimProcTag);
				if(idxPayTracking>-1 && idxPayTracking<gridProc.ListGridRows[i].Cells.Count) {
					int idxDef=_listPayTrackingDefs.FindIndex(x => x.DefNum==claimProc.ClaimPaymentTracking);
					gridProc.ListGridRows[i].Cells[idxPayTracking].ComboSelectedIndex=idxDef+1;
				}
				PayInPlace_ColorRow(gridProc.ListGridRows[i],claimProc);
			}
			PayInPlace_UpdateButtons();
		}

		private double PayInPlace_GetAllowedTotal() {
			return gridProc.GetTags<ClaimProc>().Select(x => PayInPlace_GetShown(x)).Where(x => x.AllowedOverride!=-1).Sum(x => x.AllowedOverride);
		}

		///<summary>Save (OK): typed payments are saved first. False when that was refused or cancelled.</summary>
		private bool PayInPlace_SaveBeforeClaim() {
			_isPaymentSavedByOk=false;
			if(_dictPayStaged.Count==0) {
				return true;
			}
			int countStored=_countPayStored;
			bool isSaved=PayInPlace_Save();
			_isPaymentSavedByOk=_countPayStored>countStored;
			return isSaved;
		}

		///<summary>Whether one of these rows has a payment that was typed and is not saved.</summary>
		private bool PayInPlace_IsAnyTyped(List<ClaimProc> listClaimProcs) {
			return listClaimProcs.Any(x => _dictPayStaged.ContainsKey(x.ClaimProcNum));
		}

		///<summary>Closing without Save with typed payments: save them, discard them, or go back. False to stay open.</summary>
		private bool PayInPlace_CanClose() {
			if(_dictPayStaged.Count==0) {
				return true;
			}
			DialogResult dialogResult=MessageBox.Show(this,Lan.g(this,"The payments typed into the procedures are not saved. Save them?")+"\r\n"
				+Lan.g(this,"Yes saves the payment, No discards it, Cancel goes back."),Lan.g(this,"Unsaved payment"),MessageBoxButtons.YesNoCancel);
			if(dialogResult==DialogResult.Cancel) {
				return false;
			}
			if(dialogResult==DialogResult.Yes) {
				return PayInPlace_Save();
			}
			PayInPlace_Discard();
			return true;
		}
		#endregion Hooks

		#region Cells
		private int PayInPlace_GetColumnIndex(ClaimPayCell cell) {
			string heading;
			switch(cell) {
				case ClaimPayCell.Deduct: heading="Deduct"; break;
				case ClaimPayCell.Allowed: heading="Allowed"; break;
				case ClaimPayCell.InsPay: heading="Ins Pay"; break;
				case ClaimPayCell.WriteOff: heading="Write-off"; break;
				case ClaimPayCell.PayTracking: heading="Pay Tracking"; break;
				default: heading="Remarks"; break;
			}
			return gridProc.Columns.GetIndex(Lan.g("TableClaimProc",heading));
		}

		///<summary>The typed cell of a column index, or null for the other columns.</summary>
		private ClaimPayCell? PayInPlace_GetCell(int col) {
			foreach(ClaimPayCell cell in Enum.GetValues(typeof(ClaimPayCell))) {
				if(PayInPlace_GetColumnIndex(cell)==col) {
					return cell;
				}
			}
			return null;
		}

		///<summary>Why the cell cannot be typed into, "" when it can, null-safe for any column (other columns: "").</summary>
		private string PayInPlace_GetRefusal(int col,int row) {
			ClaimPayCell? cell=PayInPlace_GetCell(col);
			if(cell==null || row<0 || row>=gridProc.ListGridRows.Count || !(gridProc.ListGridRows[row].Tag is ClaimProc claimProc)) {
				return "";
			}
			return ClaimPayEntry.GetCellRefusal(claimProc,cell.Value,PayInPlace_GetRights());
		}

		///<summary>The user's rights for the claim as it is now (the status may change while the window is open).</summary>
		private ClaimPayCellRights PayInPlace_GetRights() {
			ClaimPayCellRights rights=new ClaimPayCellRights();
			rights.ClaimType=_claim.ClaimType;
			rights.ClaimStatus=_claim.ClaimStatus;
			if(_claim.ClaimStatus.In(ClaimStatus.Sent.GetDescription(true),ClaimStatus.Received.GetDescription(true))) {
				rights.CanEditSentClaim=Security.IsAuthorized(EnumPermType.ClaimSentEdit,_claim.DateSent,true);
			}
			rights.CanCreatePayment=Security.IsAuthorized(EnumPermType.InsPayCreate,true);
			List<Procedure> listProceduresOnClaim=_listProcedures.FindAll(x => _listClaimProcsForClaim.Any(y => y.ProcNum==x.ProcNum));
			DateTime dateEntryMin=listProceduresOnClaim.Count==0 ? DateTime.Today : listProceduresOnClaim.Min(x => x.DateEntryC);
			rights.CanEditWriteOff=Security.IsAuthorized(EnumPermType.InsWriteOffEdit,dateEntryMin,true);
			rights.FuncCanEditReceived=x => Security.IsAuthorized(EnumPermType.ClaimProcReceivedEdit,x.DateEntry,true);
			rights.FuncCanEditPayment=x => Security.IsAuthorized(EnumPermType.InsPayEdit,x.DateCP,true);
			rights.FuncIsOrthoAutoConsolidated=PayInPlace_IsOrthoAutoConsolidated;
			return rights;
		}

		private bool PayInPlace_IsOrthoAutoConsolidated(ClaimProc claimProc) {
			if(!DoConsolidateOrthoPayments()) {
				return false;
			}
			long orthoAutoCodeNum=InsPlans.GetOrthoAutoProc(InsPlans.GetPlan(_claim.PlanNum,_listInsPlans));
			return Procedures.GetProcFromList(_listProcedures,claimProc.ProcNum).CodeNum==orthoAutoCodeNum;
		}

		///<summary>A click on a typed column's cell that cannot be typed into says why.</summary>
		private void gridProc_PayMouseDown(object sender,MouseEventArgs e) {
			if(e.Button!=MouseButtons.Left) {
				return;
			}
			int row=gridProc.PointToRow(e.Y);
			int col=gridProc.PointToCol(e.X);
			string refusal=PayInPlace_GetRefusal(col,row);
			if(refusal=="") {
				return;
			}
			_toolTipPay.Show(refusal,gridProc,new Point(e.X,e.Y+LayoutManager.Scale(16)),LayoutManager.Scale(4000));
		}

		///<summary>The editor opened on a cell: the first edit of a not-received row stages every row By Procedure would take; a received row is
		///staged alone (a correction).</summary>
		private void gridProc_PayCellEnter(object sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=gridProc.ListGridRows.Count || !(gridProc.ListGridRows[e.Row].Tag is ClaimProc claimProc)) {
				return;
			}
			if(_dictPayStaged.ContainsKey(claimProc.ClaimProcNum)) {
				return;
			}
			if(claimProc.Status==ClaimProcStatus.NotReceived) {
				PayInPlace_StageReceiving();
			}
			else {
				PayInPlace_Stage(claimProc,isReceiving:false);
			}
			PayInPlace_RefreshRowTexts();
		}

		private void gridProc_PayCellTextChanged(object sender,EventArgs e) {
			Point pointCell=gridProc.SelectedCell;
			ClaimPayCell? cell=PayInPlace_GetCell(pointCell.X);
			if(cell==null || pointCell.Y<0 || pointCell.Y>=gridProc.ListGridRows.Count || !(gridProc.ListGridRows[pointCell.Y].Tag is ClaimProc claimProc)) {
				return;
			}
			if(!_dictPayStaged.TryGetValue(claimProc.ClaimProcNum,out ClaimProc claimProcStaged)) {
				return;
			}
			ClaimPayEntry.ApplyCell(claimProcStaged,cell.Value,gridProc.ListGridRows[pointCell.Y].Cells[pointCell.X].Text);
			PayInPlace_RefreshRowTexts(exceptRow:pointCell.Y,exceptCol:pointCell.X);
		}

		private void gridProc_PayCellSelectionCommitted(object sender,ODGridClickEventArgs e) {
			if(PayInPlace_GetCell(e.Col)!=ClaimPayCell.PayTracking || e.Row<0 || !(gridProc.ListGridRows[e.Row].Tag is ClaimProc claimProc)) {
				return;
			}
			if(!_dictPayStaged.ContainsKey(claimProc.ClaimProcNum)) {
				if(claimProc.Status==ClaimProcStatus.NotReceived) {
					PayInPlace_StageReceiving();
				}
				else {
					PayInPlace_Stage(claimProc,isReceiving:false);
				}
			}
			if(!_dictPayStaged.ContainsKey(claimProc.ClaimProcNum)) {//READS-RD6: the payment plans could not be read, which was said
				FillGrids(doRefreshData:false);
				return;
			}
			int idx=gridProc.ListGridRows[e.Row].Cells[e.Col].ComboSelectedIndex;
			long defNum=idx<=0 || idx>_listPayTrackingDefs.Count ? 0 : _listPayTrackingDefs[idx-1].DefNum;
			ClaimPayEntry.ApplyCell(_dictPayStaged[claimProc.ClaimProcNum],ClaimPayCell.PayTracking,"",defNum);
			PayInPlace_RefreshRowTexts();
		}
		#endregion Cells

		#region Staging
		///<summary>Stages the rows By Procedure takes with nothing highlighted, with its starting values and payment plan.</summary>
		private void PayInPlace_StageReceiving() {
			Func<ClaimProc,bool> funcIsOrtho=PayInPlace_IsOrthoAutoConsolidated;
			List<ClaimProc> listToStage=_listClaimProcsForClaim.FindAll(x => ClaimPayEntry.IsStagedWithFirstEdit(x,funcIsOrtho)
				&& !_dictPayStaged.ContainsKey(x.ClaimProcNum));
			long payPlanNum=0;
			List<PayPlan> listPayPlans=listToStage.Count==0 ? new List<PayPlan>() : GetPayPlansOfClaim(listToStage[0]);
			if(listPayPlans==null) {
				return;
			}
			for(int i=0;i<listToStage.Count;i++) {
				ClaimProc claimProcStaged=PayInPlace_Stage(listToStage[i],isReceiving:true);
				if(i==0) {
					if(listPayPlans.Count==1) {
						payPlanNum=listPayPlans[0].PayPlanNum;
					}
					else if(listPayPlans.Count>1) {
						using FormPayPlanSelect formPayPlanSelect=new FormPayPlanSelect(listPayPlans);
						formPayPlanSelect.ShowDialog();
						if(formPayPlanSelect.DialogResult==DialogResult.OK) {
							payPlanNum=formPayPlanSelect.PayPlanNumSelected;
						}
					}
				}
				claimProcStaged.PayPlanNum=payPlanNum;
			}
		}

		private ClaimProc PayInPlace_Stage(ClaimProc claimProc,bool isReceiving) {
			ClaimProc claimProcStaged=claimProc.Copy();
			ClaimProc claimProcOld=claimProc.Copy();
			if(claimProcOld.SecDateTEdit.Year<1880) {//ClaimProcsSeen: the rows could not be read after a save of this window that was not done. They are still those that it read last.
				claimProcOld.SecDateTEdit=_claimRowsKnown.GetTime(claimProc.ClaimProcNum)??claimProcOld.SecDateTEdit;
			}
			_dictPayStagedOld[claimProc.ClaimProcNum]=claimProcOld;
			if(isReceiving) {
				ClaimPayEntry.SetStartingValues(claimProcStaged,DateTime.Now);
				_hashSetPayReceiving.Add(claimProc.ClaimProcNum);
			}
			_dictPayStaged[claimProc.ClaimProcNum]=claimProcStaged;
			return claimProcStaged;
		}

		///<summary>Rewrites the staged rows' cells and the totals from the staged values without refilling the grid, so the open editor stays.
		///The cell being typed keeps the user's text.</summary>
		private void PayInPlace_RefreshRowTexts(int exceptRow=-1,int exceptCol=-1) {
			double claimFee=0,dedApplied=0,insPayEst=0,insPayAmt=0,writeOff=0,procFeeTotal=0;
			for(int i=0;i<gridProc.ListGridRows.Count;i++) {
				GridRow gridRow=gridProc.ListGridRows[i];
				if(!(gridRow.Tag is ClaimProc claimProcTag)) {
					continue;
				}
				ClaimProc claimProc=PayInPlace_GetShown(claimProcTag);
				claimFee+=claimProc.FeeBilled;
				dedApplied+=claimProc.DedApplied;
				insPayEst+=claimProc.InsPayEst;
				insPayAmt+=claimProc.InsPayAmt;
				writeOff+=claimProc.WriteOff;
				double procFee=claimProc.Status==ClaimProcStatus.Supplemental ? 0 : Procedures.GetProcFromList(_listProcedures,claimProc.ProcNum).ProcFeeTotal;
				procFeeTotal+=procFee;
				if(!_dictPayStaged.ContainsKey(claimProcTag.ClaimProcNum)) {
					continue;
				}
				PayInPlace_SetCellText(gridRow,i,ClaimPayCell.Deduct,claimProc.DedApplied.ToStringNetFx("F"),exceptRow,exceptCol);
				PayInPlace_SetCellText(gridRow,i,ClaimPayCell.Allowed,claimProc.AllowedOverride==-1 ? "" : claimProc.AllowedOverride.ToStringNetFx("F"),
					exceptRow,exceptCol);
				PayInPlace_SetCellText(gridRow,i,ClaimPayCell.InsPay,claimProc.InsPayAmt.ToStringNetFx("F"),exceptRow,exceptCol);
				PayInPlace_SetCellText(gridRow,i,ClaimPayCell.WriteOff,claimProc.WriteOff.ToStringNetFx("F"),exceptRow,exceptCol);
				int idxPatResp=gridProc.Columns.GetIndex(Lan.g("TableClaimProc","Pat Resp"));
				if(idxPatResp>-1) {
					gridRow.Cells[idxPatResp].Text=(procFee-claimProc.WriteOff-claimProc.InsPayAmt).ToStringNetFx("F");
				}
				int idxStatus=gridProc.Columns.GetIndex(Lan.g("TableClaimProc","Status"));
				if(idxStatus>-1 && claimProc.Status==ClaimProcStatus.Received) {
					gridRow.Cells[idxStatus].Text=Lan.g("TableClaimProc","Recd");
				}
				PayInPlace_ColorRow(gridRow,claimProc);
			}
			if(_claim.ClaimType=="Cap") {
				insPayEst=0;
				insPayAmt=0;
			}
			textClaimFee.Text=claimFee.ToStringNetFx("F");
			textDedApplied.Text=dedApplied.ToStringNetFx("F");
			textAllowedTotal.Text=PayInPlace_GetAllowedTotal().ToStringNetFx("F");
			textInsPayEst.Text=insPayEst.ToStringNetFx("F");
			textInsPayAmt.Text=insPayAmt.ToStringNetFx("F");
			textWriteOff.Text=writeOff.ToStringNetFx("F");
			if(_loadData.DoShowPatResp) {
				textPatResp.Text=(procFeeTotal-writeOff-insPayAmt).ToStringNetFx("F");
			}
			//A total over its range shows in the warning colour at once.
			foreach(ValidDouble validDouble in new[] { textDedApplied,textAllowedTotal,textInsPayAmt,textWriteOff }) {
				validDouble.ForeColor=validDouble.IsValid() ? UiTheme.Text : UiTheme.Warning;
			}
			gridProc.Invalidate();
			PayInPlace_UpdateButtons();
		}

		private void PayInPlace_SetCellText(GridRow gridRow,int row,ClaimPayCell cell,string text,int exceptRow,int exceptCol) {
			int idx=PayInPlace_GetColumnIndex(cell);
			if(idx<0 || (row==exceptRow && idx==exceptCol)) {
				return;
			}
			gridRow.Cells[idx].Text=text;
		}

		///<summary>A staged row is shaded; a row whose credits exceed its fee shows in the warning colour.</summary>
		private void PayInPlace_ColorRow(GridRow gridRow,ClaimProc claimProc) {
			if(!_dictPayStaged.ContainsKey(claimProc.ClaimProcNum)) {
				return;
			}
			gridRow.ColorBackG=UiTheme.AccentSubtle;
			double procFee=Procedures.GetProcFromList(_listProcedures,claimProc.ProcNum).ProcFeeTotal;
			bool isOverFee=claimProc.Status!=ClaimProcStatus.Supplemental && claimProc.ProcNum!=0
				&& claimProc.InsPayAmt+claimProc.WriteOff>procFee+0.005;
			gridRow.ColorText=isOverFee ? UiTheme.Warning : UiTheme.Text;
		}

		private void PayInPlace_UpdateButtons() {
			bool hasStaged=_dictPayStaged.Count>0;
			butSavePayment.Enabled=hasStaged;
			butUndoPayment.Enabled=hasStaged;
			butWriteOffUnpaid.Enabled=hasStaged;
			butDeductiblePayment.Enabled=hasStaged;
			PayInPlace_ShowStatus();
		}

		///<summary>While a payment is typed on rows not received yet, the claim status box reads Received in italic, as it will be after Save
		///Payment (design 4.2; owner, 2026-12-03: the shaded rows and the italic status both). Undo puts the status back.</summary>
		private void PayInPlace_ShowStatus() {
			if(_hashSetPayReceiving.Count>0) {
				if(_indexClaimStatusBeforePay<0) {
					_indexClaimStatusBeforePay=comboClaimStatus.SelectedIndex;
				}
				int indexReceived=_listClaimStatuses.IndexOf(ClaimStatus.Received);
				if(indexReceived>-1 && comboClaimStatus.SelectedIndex!=indexReceived) {
					comboClaimStatus.SelectedIndex=indexReceived;
				}
				_controlItalicClaimStatus?.Set(true);//null before Load
				return;
			}
			if(_indexClaimStatusBeforePay>=0) {
				comboClaimStatus.SelectedIndex=_indexClaimStatusBeforePay;
				_indexClaimStatusBeforePay=-1;
			}
			_controlItalicClaimStatus?.Set(false);//null before Load
		}

		private void PayInPlace_Discard() {
			_dictPayStaged.Clear();
			_dictPayStagedOld.Clear();
			_hashSetPayReceiving.Clear();
			FillGrids(doRefreshData:false);
		}

		///<summary>The staged claim procedures in the grid's order.</summary>
		private List<ClaimProc> PayInPlace_GetStagedInOrder() {
			return _listClaimProcsForClaim.Where(x => _dictPayStaged.ContainsKey(x.ClaimProcNum)).Select(x => _dictPayStaged[x.ClaimProcNum]).ToList();
		}
		#endregion Staging

		#region Buttons
		private void butUndoPayment_Click(object sender,EventArgs e) {
			PayInPlace_Discard();
		}

		///<summary>Deductible: as By Procedure's, on the staged rows, onto the selected one.</summary>
		private void butDeductiblePayment_Click(object sender,EventArgs e) {
			List<ClaimProc> listStaged=PayInPlace_GetStagedInOrder();
			int idxTarget=-1;
			if(gridProc.SelectedIndices.Length==1 && gridProc.ListGridRows[gridProc.SelectedIndices[0]].Tag is ClaimProc claimProcSelected) {
				idxTarget=listStaged.FindIndex(x => x.ClaimProcNum==claimProcSelected.ClaimProcNum);
			}
			if(idxTarget<0) {
				MsgBox.Show(this,"Please select one procedure being paid.  Then click this button to assign the deductible to that procedure.");
				return;
			}
			if(!ClaimPayEntry.MoveDeductible(listStaged,idxTarget)) {
				MsgBox.Show(this,"There does not seem to be a deductible to apply.  You can still apply a deductible manually by double clicking on a procedure.");
				return;
			}
			FillGrids(doRefreshData:false);
		}

		///<summary>Write Off Unpaid: as By Procedure's Write Off, on the staged rows (the labs' total payment stays By Procedure's, in Canada).</summary>
		private void butWriteOffUnpaid_Click(object sender,EventArgs e) {
			if(!PayInPlace_GetRights().CanEditWriteOff) {
				MsgBox.Show(this,"Changing a write-off needs the Insurance Write-off Edit permission.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Write off unpaid amount on each procedure?")) {
				return;
			}
			List<ClaimProc> listStaged=PayInPlace_GetStagedInOrder();
			List<Procedure> listProceduresLabs=new List<Procedure>();
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				listProceduresLabs=IsReadThroughApi ? listStaged.SelectMany(x => Procedures.GetCanadianLabFees(x.ProcNum,_listProcedures)).ToList()
					: Procedures.GetCanadianLabFees(listStaged.Select(x => x.ProcNum).ToList());
			}
			ClaimPayEntry.WriteOffUnpaid(listStaged,IsReadThroughApi ? _listProcedures : Procedures.Refresh(_patient.PatNum),listProceduresLabs);
			FillGrids(doRefreshData:false);
		}

		private void butSavePayment_Click(object sender,EventArgs e) {
			PayInPlace_Save();
		}

		///<summary>Save Payment: By Procedure's Save on the staged rows, from ClaimPayEntry, in its order; then what Edit Claim does after By Procedure
		///(Received, date received, supplemental transfers removed, "mark them all received?"). Corrections of received rows get their audit entry and
		///no snapshot. Another workstation's change since staging refuses the save. False when nothing was written.</summary>
		private bool PayInPlace_Save() {
			if(_dictPayStaged.Count==0) {
				return true;
			}
			//CLAIMS-MOVE G23: with the claims area served, the rows received and the corrections are saved by receiveClaimPayment (InPlace, each
			//stored row with the SecDateTEdit it was typed on), which writes the side effects and the audit entries as below.
			bool isServed=IsClaimsAreaServedNow();
			List<ClaimProc> listStaged=PayInPlace_GetStagedInOrder();
			List<ClaimPayEntryRow> listRows=new List<ClaimPayEntryRow>();
			for(int i=0;i<listStaged.Count;i++) {
				listRows.Add(PayInPlace_GetTypedRow(listStaged[i]));
			}
			string error;
			try {
				error=ClaimPayEntry.GetRowsError(listStaged,listRows);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ClaimL.ShowCreditsNotRead(ex);
				return false;
			}
			if(error!="") {
				MessageBox.Show(this,error);
				return false;
			}
			if(ClaimL.AreCreditsGreaterThanProcFee(ClaimPayEntry.GetHypothetical(listStaged,listRows))) {
				return false;
			}
			ClaimPayEntry.ApplyRows(listStaged,listRows);
			PayInPlace_RefreshRowTexts();
			if(!textDedApplied.IsValid() || !textAllowedTotal.IsValid() || !textInsPayAmt.IsValid() || !textWriteOff.IsValid()) {
				MsgBox.Show(this,"One or more column totals exceed the maximum allowed value, please fix data entry errors.");
				return false;
			}
			//Another workstation: refuse when a staged row changed since it was staged.
			OpenPmsDentalBusiness.Api.ClaimsArea.ClaimEditData claimEditDataNow=null;
			if(IsReadThroughApi && !Reads_TryGetNow(out claimEditDataNow)) {
				return false;
			}
			for(int i=0;i<listStaged.Count;i++) {
				ClaimProc claimProcDb=IsReadThroughApi ? claimEditDataNow?.LoadData.ListClaimProcs.Find(x => x.ClaimProcNum==listStaged[i].ClaimProcNum)
					: ClaimProcs.GetOneClaimProc(listStaged[i].ClaimProcNum);
				ClaimProc claimProcOld=_dictPayStagedOld[listStaged[i].ClaimProcNum];
				if(claimProcDb==null || claimProcDb.SecDateTEdit!=claimProcOld.SecDateTEdit) {
					MsgBox.Show(this,_isPaymentMaybeSaved ? "This claim's procedures have changed since you typed the payment, probably because the server has finished saving it. The claim is reloaded: look at it before you enter anything."
						: "Another user changed this claim's procedures since you started typing. The claim is reloaded; please enter the payment again.");
					PayInPlace_Discard();
					RefreshRows();
					FillGrids();
					return false;
				}
			}
			List<ClaimProc> listReceiving=listStaged.FindAll(x => _hashSetPayReceiving.Contains(x.ClaimProcNum));
			if(isServed) {
				List<ClaimProc> listToSave=listStaged.FindAll(x => _hashSetPayReceiving.Contains(x.ClaimProcNum)
					|| ClaimPayEntry.IsPaymentChanged(x,_dictPayStagedOld[x.ClaimProcNum]));
				Dictionary<long,DateTime> dictSecDateTEdit=listToSave.ToDictionary(x => x.ClaimProcNum,x => _dictPayStagedOld[x.ClaimProcNum].SecDateTEdit);
				//CLAIMS-MOVE-13 (S1): each row's other columns typed on (the Deductible button's estimates) against the row as staged from the database.
				if(listToSave.Count>0 && !ReceivePaymentRouted(ClaimsPaymentRouted.ModeInPlace,listToSave,dictSecDateTEdit,
					listToSave.Select(x => _dictPayStagedOld[x.ClaimProcNum]).ToList()))
				{
					return false;
				}
			}
			if(!isServed && listReceiving.Count>0) {
				List<ClaimProc> listReceivingOld=listReceiving.Select(x => _dictPayStagedOld[x.ClaimProcNum]).ToList();
				ClaimPayEntry.SaveSideEffects(listReceiving,listReceivingOld,GetBlueBookEstimateData(),
					listClaimProcs => FeeL.SaveAllowedFeesFromClaimPayment(listClaimProcs,_listInsPlans),isCalledFromClaimEdit:true,Security.CurUser.UserNum);
			}
			for(int i=0;i<listStaged.Count && !isServed;i++) {
				ClaimProc claimProcOld=_dictPayStagedOld[listStaged[i].ClaimProcNum];
				if(!_hashSetPayReceiving.Contains(listStaged[i].ClaimProcNum)) {
					if(!ClaimPayEntry.IsPaymentChanged(listStaged[i],claimProcOld)) {
						continue;
					}
					ClaimProcs.CreateAuditTrailEntryForClaimProcPayment(listStaged[i],claimProcOld,true);
				}
				ClaimProcs.Update(listStaged[i]);
			}
			_dictPayStaged.Clear();
			_dictPayStagedOld.Clear();
			_hashSetPayReceiving.Clear();
			_indexClaimStatusBeforePay=-1;//saved: the status stays Received (set below), no longer italic
			if(listReceiving.Count>0) {
				_isPaymentEntered=true;
				comboClaimStatus.SelectedIndex=_listClaimStatuses.IndexOf(ClaimStatus.Received);
				if(textDateRec.Text=="") {
					textDateRec.Text=DateTime.Today.ToShortDateString();
				}
				if(!isServed) {//CLAIMS-MOVE G23: receiveClaimPayment removed them
					ClaimProcs.RemoveSupplementalTransfersForClaims(_claim.ClaimNum);
				}
				RefreshRows();
				FillGrids();
				if(!AreAllReceived()) {
					if(MsgBox.Show(MsgBoxButtons.YesNo,"Not all claim procedures on the claim are marked received. Would you like to mark them all as received?")) {
						MarkAllReceived(isAtPayment:true);//CLAIMS-MOVE-13 (S6): served, written at once
					}
				}
			}
			RefreshRows();
			FillGrids();
			return true;
		}

		///<summary>A staged row's typed text from the grid, for By Procedure's checks (invalid text is reported, not taken as 0).</summary>
		private ClaimPayEntryRow PayInPlace_GetTypedRow(ClaimProc claimProcStaged) {
			ClaimPayEntryRow row=ClaimPayEntryRow.FromClaimProc(claimProcStaged,isPayTrackingShown:true);
			for(int i=0;i<gridProc.ListGridRows.Count;i++) {
				if(!(gridProc.ListGridRows[i].Tag is ClaimProc claimProc) || claimProc.ClaimProcNum!=claimProcStaged.ClaimProcNum) {
					continue;
				}
				GridRow gridRow=gridProc.ListGridRows[i];
				row.Deduct=PayInPlace_GetCellText(gridRow,ClaimPayCell.Deduct,row.Deduct);
				row.Allowed=PayInPlace_GetCellText(gridRow,ClaimPayCell.Allowed,row.Allowed);
				row.InsPay=PayInPlace_GetCellText(gridRow,ClaimPayCell.InsPay,row.InsPay);
				row.WriteOff=PayInPlace_GetCellText(gridRow,ClaimPayCell.WriteOff,row.WriteOff);
				row.Remarks=PayInPlace_GetCellText(gridRow,ClaimPayCell.Remarks,row.Remarks);
				break;
			}
			return row;
		}

		private string PayInPlace_GetCellText(GridRow gridRow,ClaimPayCell cell,string textDefault) {
			int idx=PayInPlace_GetColumnIndex(cell);
			if(idx<0 || idx>=gridRow.Cells.Count) {
				return textDefault;
			}
			return gridRow.Cells[idx].Text;
		}
		#endregion Buttons
	}
}
