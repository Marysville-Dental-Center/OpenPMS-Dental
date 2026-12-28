using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.WebTypes.Shared.XWeb;
using PayConnectService=OpenPmsDentalBusiness.PayConnectService;

namespace OpenPmsDental {
	public partial class FormXWebTransactions:FormODBase {
		///<summary>The XWeb and PayConnect transactions for the selected date range and clinics.</summary>
		private DataTable _tableTrans;
		///<summary>The list of clinics available to the current user.</summary>
		private List<Clinic> _listClinics;

		public FormXWebTransactions() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormXWebTransactions_Load(object sender,EventArgs e) {
			if(PrefC.HasClinicsEnabled) {
				FillClinics();
			}
			else {
				comboClinic.Visible=false;
				labelClinic.Visible=false;
			}
			textDateFrom.Text=DateTime.Today.ToShortDateString();
			textDateTo.Text=DateTime.Today.ToShortDateString();
			FillGrid();
		}

		///<summary>Fills the clinics combo box with the clincs available to this user.</summary>
		private void FillClinics() {
			_listClinics=Clinics.GetForUserod(Security.CurUser);
			comboClinic.Items.Add(Lan.g(this,"All"));
			comboClinic.SelectedIndex=0;
			int offset=1;
			if(!Security.CurUser.ClinicIsRestricted) {
				comboClinic.Items.Add(Lan.g(this,"Unassigned"));
				offset++;
			}
			for(int i=0;i<_listClinics.Count;i++) {
				comboClinic.Items.Add(_listClinics[i].Abbr);
			}
			comboClinic.SelectedIndex=_listClinics.FindIndex(x => x.ClinicNum==Clinics.ClinicNum)+offset;
			if(comboClinic.SelectedIndex-offset<0) {
				comboClinic.SelectedIndex=0;
			}
		}

		private void FillGrid() {
			List<long> listClinicNums=new List<long>();
			if(PrefC.HasClinicsEnabled && comboClinic.SelectedIndex!=0) {//Not 'All' selected
				if(Security.CurUser.ClinicIsRestricted) {
					listClinicNums.Add(_listClinics[comboClinic.SelectedIndex-1].ClinicNum);//Minus 1 for 'All'
				}
				else {
					if(comboClinic.SelectedIndex==1) {//'Unassigned' selected
						listClinicNums.Add(0);
					}
					else if(comboClinic.SelectedIndex>1) {
						listClinicNums.Add(_listClinics[comboClinic.SelectedIndex-2].ClinicNum);//Minus 2 for 'All' and 'Unassigned'
					}
				}
			}
			else {
				listClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);//empty: every transaction
			}
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			DateTime dateTo=PIn.Date(textDateTo.Text);
			_tableTrans=XWebResponses.GetApprovedTransactions(listClinicNums,dateFrom,dateTo);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Patient"),120);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Amount"),60,HorizontalAlignment.Right);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Date"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Tran Type"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Card Number"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Expiration"),70);
			gridMain.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g(this,"Clinic"),100);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g(this,"Transaction ID"),110);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_tableTrans.Rows.Count;i++) {
				bool isXWeb=IsXWebTransaction(i); //Only other option at the moment is PayConnect. This will need to be refactored if we add more payment options
				row=new GridRow();
				row.Cells.Add(_tableTrans.Rows[i]["Patient"].ToString());
				row.Cells.Add(PIn.Double(_tableTrans.Rows[i]["Amount"].ToString()).ToStringNetFx("f"));
				row.Cells.Add(PIn.Date(_tableTrans.Rows[i]["DateTUpdate"].ToString()).ToShortDateString());
				if(isXWeb) {
					XWebTransactionStatus tranStatus=(XWebTransactionStatus)PIn.Int(_tableTrans.Rows[i]["TransactionStatus"].ToString());
					row.Cells.Add(GetXWebTranTypeByStatus(tranStatus));
				}
				else {
					//This is actually the PayConnectResponseWeb.TransType
					row.Cells.Add(_tableTrans.Rows[i]["TransactionStatus"].ToString());
				}
				row.Cells.Add(CardNumberMask.Mask(_tableTrans.Rows[i]["MaskedAcctNum"].ToString()));
				row.Cells.Add(_tableTrans.Rows[i]["ExpDate"].ToString());
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(_tableTrans.Rows[i]["Clinic"].ToString());
				}
				row.Cells.Add(_tableTrans.Rows[i]["TransactionID"].ToString());
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private string GetXWebTranTypeByStatus(XWebTransactionStatus status) {
			string strTranStatus;
			switch(status) {
				case XWebTransactionStatus.DtgPaymentApproved:
				case XWebTransactionStatus.HpfCompletePaymentApproved:
				case XWebTransactionStatus.HpfCompletePaymentApprovedPartial:
				case XWebTransactionStatus.EdgeExpressCompletePaymentApproved:
				case XWebTransactionStatus.EdgeExpressCompletePaymentApprovedPartial:
					strTranStatus="Sale";
					break;
				case XWebTransactionStatus.DtgPaymentReturned:
					strTranStatus="Return";
					break;
				case XWebTransactionStatus.DtgPaymentVoided:
					strTranStatus="Void";
					break;
				case XWebTransactionStatus.HpfExpired:
				case XWebTransactionStatus.EdgeExpressExpired:
					strTranStatus="Declined";//only those the processor declined are in the list
					break;
				default://These other values should not be returned from the query.
					strTranStatus=status.ToString();
					break;
			}
			return strTranStatus;
		}

		private bool IsXWebTransaction(int selectedIndex) {
			return PIn.Int(_tableTrans.Rows[selectedIndex]["isXWeb"].ToString())==1;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(textDateFrom.Text==""
				|| textDateTo.Text==""
				|| !textDateFrom.IsValid()
				|| !textDateTo.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			FillGrid();
		}

		private void gridMain_MouseDown(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right) {
				gridMain.SetAll(false);
			}
		}

		private void contextMenu_Opening(object sender,System.ComponentModel.CancelEventArgs e) {
			if(gridMain.SelectedIndices.Length!=1) {
				e.Cancel=true;
				return;
			}
			try {
				SetContextMenuItemVisibility();
			}
			catch(Exception ex) {
				MsgBox.Show("An error occurred: "+ex.Message);
				e.Cancel=true;
			}
		}

		private void SetContextMenuItemVisibility() {
			int idxSelected=gridMain.GetSelectedIndex();
			if(idxSelected<0) {
				return;
			}
			openPaymentToolStripMenuItem.Visible=PIn.Bool(_tableTrans.Rows[idxSelected]["doesPaymentExist"].ToString());
			voidPaymentToolStripMenuItem.Visible=PortalPaymentL.CanVoid(_tableTrans.Rows[idxSelected]);
			processReturnToolStripMenuItem.Visible=voidPaymentToolStripMenuItem.Visible;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			if(e.Row<0 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			long patNum=PIn.Long(_tableTrans.Rows[e.Row]["PatNum"].ToString());
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
		}

		private void menuItemGoTo_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length<1 || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			long patNum=PIn.Long(_tableTrans.Rows[gridMain.SelectedIndices[0]]["PatNum"].ToString());
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:patNum);
		}

		private void openPaymentToolStripMenuItem_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length<1) {
				return;
			}
			if(PortalPaymentL.OpenPayment(this,PIn.Long(_tableTrans.Rows[gridMain.SelectedIndices[0]]["PaymentNum"].ToString()))) {
				FillGrid();
			}
		}

		private void voidPaymentToolStripMenuItem_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length<1) {
				return;
			}
			if(PortalPaymentL.Void(this,_tableTrans.Rows[gridMain.SelectedIndices[0]])) {
				FillGrid();
			}
		}

		private void processReturnToolStripMenuItem_Click(object sender,EventArgs e) {
			if(gridMain.SelectedIndices.Length<1) {
				return;
			}
			if(PortalPaymentL.Return(this,_tableTrans.Rows[gridMain.SelectedIndices[0]])) {
				FillGrid();
			}
		}
	}
}