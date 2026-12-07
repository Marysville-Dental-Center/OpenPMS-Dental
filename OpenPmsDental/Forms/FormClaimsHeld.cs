// HELD-CLAIMS (docs/specs/held-claims.md, section 2): the claims the OpenPMS API holds for a person to send, and the ones that failed, with
// Send, Send by Mail and Send by Fax (HELD-FAX, section 7). Opened from Insurance Claims (Manage > Send Claims). The API's calls run in a progress window, off the UI thread; the
// logic is in OpenPmsApiHeldClaims.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	///<summary>Held Claims: the deliveries held for staff (Show: Held) or failed (Show: Failed). Refreshed on opening and with Refresh.</summary>
	public partial class FormClaimsHeld:FormODBase {
		private ClearinghouseApiClient? _clearinghouseApiClient;
		private List<HeldClaimRow> _listRows=new List<HeldClaimRow>();

		public FormClaimsHeld() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			comboShow.Items.Add(Lan.g(this,"Held"));
			comboShow.Items.Add(Lan.g(this,"Failed"));
			comboShow.SelectedIndex=0;
			FillInfo();
		}

		private void FormClaimsHeld_Load(object sender,EventArgs e) {
			RefreshRows();
		}

		private bool IsFailedShown() {
			return comboShow.SelectedIndex==1;
		}

		private ClearinghouseApiClient GetClient() {
			_clearinghouseApiClient??=OpenPmsApiHeldClaims.CreateClient();
			return _clearinghouseApiClient;
		}

		///<summary>The line over the grid and the buttons that apply to what is shown.</summary>
		private void FillInfo() {
			bool isFailed=IsFailedShown();
			labelInfo.Text=Lan.g(this,isFailed ? OpenPmsApiHeldClaims.MessageFailedInfo : OpenPmsApiHeldClaims.MessageHeldInfo);
			butSend.Enabled=!isFailed;
			butSendMail.Enabled=!isFailed;
			SetFaxButton();
		}

		///<summary>Send by Fax is enabled for a selected held claim whose payer has a fax channel; a click says why when it cannot take the claim.</summary>
		private void SetFaxButton() {
			int index=gridMain.GetSelectedIndex();
			HeldClaimRow? heldClaimRow=index==-1 || IsFailedShown() ? null : gridMain.ListGridRows[index].Tag as HeldClaimRow;
			butSendFax.Enabled=heldClaimRow!=null && heldClaimRow.HasFax;
		}

		///<summary>Reads the deliveries in the chosen state from the API and fills the grid; a failure is shown and leaves the grid empty.</summary>
		private void RefreshRows() {
			string state=IsFailedShown() ? ClearinghouseApiClient.StateFailed : ClearinghouseApiClient.StateHeld;
			List<ClearinghouseDelivery> listDeliveries=new List<ClearinghouseDelivery>();
			List<ClearinghousePayer>? listPayers=null;
			string error="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Reading the claims from the OpenPMS API...");
			progressWin.ActionMain=() => {
				try {
					listDeliveries=GetClient().ListDeliveries(state);
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					error=OpenPmsApiClearinghouse.GetFailureMessage(ex);
					return;
				}
				if(state!=ClearinghouseApiClient.StateHeld || listDeliveries.Count==0) {
					return;
				}
				try {
					listPayers=GetClient().ListPayers();//which payers take faxes now: Send by Fax
				}
				catch(Exception ex) when(ex is ApiException || ex is ClearinghouseApiNotServedException) {
					ApiLog.Write("HELD-FAX: the payers could not be read; no claim offers fax.");
				}
			};
			progressWin.ShowDialog();
			if(progressWin.IsCancelled) {
				return;
			}
			if(error!="") {
				MessageBox.Show(this,Lan.g(this,error));
			}
			List<HeldClaimRow> listRows=OpenPmsApiHeldClaims.GetRows(listDeliveries,OpenPmsApiHeldClaims.GetPatientNamesFromDb,
				OpenPmsApiHeldClaims.GetCarrierNamesFromDb);
			OpenPmsApiHeldClaims.SetFax(listRows,listPayers);
			FillGrid(listRows);
		}

		///<summary>Fills the grid with rows (the gallery passes its fictional rows here).</summary>
		private void FillGrid(List<HeldClaimRow> listRows) {
			_listRows=listRows;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Date"),120));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Carrier"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Claim"),100));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"How"),110));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"State"),70));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Reason"),120){ IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(HeldClaimRow heldClaimRow in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(heldClaimRow.DateCreated.Year<1880 ? "" : heldClaimRow.DateCreated.ToString("g"));
				gridRow.Cells.Add(heldClaimRow.PatientName);
				gridRow.Cells.Add(heldClaimRow.CarrierName);
				gridRow.Cells.Add(heldClaimRow.ClaimIdentifier);
				gridRow.Cells.Add(heldClaimRow.How);
				gridRow.Cells.Add(heldClaimRow.State);
				gridRow.Cells.Add(heldClaimRow.Reason);
				gridRow.Tag=heldClaimRow;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
			SetFaxButton();
		}

		private void gridMain_SelectionCommitted(object? sender,EventArgs e) {
			SetFaxButton();
		}

		private void comboShow_SelectionChangeCommitted(object? sender,EventArgs e) {
			FillInfo();
			RefreshRows();
		}

		private void butSend_Click(object sender,EventArgs e) {
			SendSelected(null);
		}

		private void butSendMail_Click(object sender,EventArgs e) {
			SendSelected(ClearinghouseApiClient.ChannelMail);
		}

		private void butSendFax_Click(object sender,EventArgs e) {
			SendSelected(ClearinghouseApiClient.ChannelFax);
		}

		///<summary>Sends the selected held claim on its own channel (channel null), by mail or by fax, then refreshes. One claim at a time.</summary>
		private void SendSelected(string? channel) {
			int index=gridMain.GetSelectedIndex();
			if(index==-1) {
				MsgBox.Show(this,"Please select a claim first.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimSend)) {
				return;
			}
			HeldClaimRow heldClaimRow=(HeldClaimRow)gridMain.ListGridRows[index].Tag;
			if(!heldClaimRow.IsHeld) {
				MsgBox.Show(this,"This claim is not waiting to be sent.");
				return;
			}
			if(channel==ClearinghouseApiClient.ChannelFax) {
				string refusal=OpenPmsApiHeldClaims.GetFaxRefusal(heldClaimRow);
				if(refusal!="") {
					MessageBox.Show(this,Lan.g(this,refusal));//the channel's StateDetail as the API wrote it; nothing is sent
					return;
				}
			}
			bool isSent=false;
			string message="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Sending the claim through the OpenPMS API...");
			progressWin.ActionMain=() => {
				isSent=OpenPmsApiHeldClaims.Send(GetClient(),heldClaimRow.DeliveryNum,channel,out message);
			};
			progressWin.ShowDialog();
			if(!isSent && message!="") {
				MessageBox.Show(this,Lan.g(this,message));
			}
			else if(isSent && channel==ClearinghouseApiClient.ChannelMail) {
				MsgBox.Show(this,OpenPmsApiHeldClaims.MessageSentByMail);
			}
			else if(isSent && channel==ClearinghouseApiClient.ChannelFax) {
				MsgBox.Show(this,OpenPmsApiHeldClaims.MessageSentByFax);
			}
			RefreshRows();
		}

		private void gridMain_CellDoubleClick(object? sender,ODGridClickEventArgs e) {
			if(e.Row<0 || e.Row>=gridMain.ListGridRows.Count) {
				return;
			}
			HeldClaimRow heldClaimRow=(HeldClaimRow)gridMain.ListGridRows[e.Row].Tag;
			Claim? claim=heldClaimRow.ClaimNum==0 ? null : Claims.GetClaim(heldClaimRow.ClaimNum);
			if(claim==null) {
				MsgBox.Show(this,"The claim has been deleted.");
				return;
			}
			using FormClaimEdit formClaimEdit=new FormClaimEdit(claim,Patients.GetPat(claim.PatNum),Patients.GetFamily(claim.PatNum));
			formClaimEdit.ShowDialog();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshRows();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
