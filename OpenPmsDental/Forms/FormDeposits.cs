using System;
using System.Drawing;
using System.Collections;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Ledger;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormDeposits : FormODBase {
		private List<Deposit> _listDeposits;
		///<summary>Use this from Transaction screen when attaching a source document.</summary>
		public bool IsSelectionMode;
		///<summary>In selection mode, when closing form with OK, this contains selected deposit.</summary>
		public Deposit DepositSelected;

		///<summary></summary>
		public FormDeposits() {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormDeposits_Load(object sender,EventArgs e) {
			if(IsSelectionMode){
				butAdd.Visible=false;
			}
			else{
				butOK.Visible=false;
			}
			FillGrid();
		}

		private void FillGrid(){
			if(Reads_Ask()) {
				return;
			}
			if(PrefC.HasClinicsEnabled) {
				//GetForClinics uses an empty list to indicate "all", which is a loophole if user doesn't select an item.  So:
				if(comboClinics.ListClinicNumsToShow.Count==0) {
					_listDeposits=Deposits.GetForClinics(new List<long>(){ Clinics.ClinicNum },IsSelectionMode);//restrict to current clinic
				}
				else {
					_listDeposits=Deposits.GetForClinics(comboClinics.ListClinicNumsToShow,IsSelectionMode);
				} 
			}
			else {
				if(IsSelectionMode) {
					_listDeposits=Deposits.GetUnattached();
				}
				else {
					_listDeposits=Deposits.Refresh();
				}
			}
			DrawGrid();
			grid.ScrollToEnd();
		}

		///<summary>_listDeposits.</summary>
		private void DrawGrid() {
			grid.BeginUpdate();
			grid.Columns.Clear();
			bool isQuickBooksShown=_dictUnsettled.Count>0;//only while a deposit has something to check there
			GridColumn col=new GridColumn(Lan.g("TableDepositSlips","Date"),80);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableDepositSlips","Amount"),isQuickBooksShown ? 80 : 90,HorizontalAlignment.Right);
			grid.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g("TableDepositSlips","Clinic"),isQuickBooksShown ? 95 : 150);
				grid.Columns.Add(col);
			}
			if(isQuickBooksShown) {
				col=new GridColumn(Lan.g("TableDepositSlips","QuickBooks"),80,HorizontalAlignment.Center);
				grid.Columns.Add(col);
			}
			grid.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listDeposits.Count;i++){
				row=new GridRow();
				row.Cells.Add(_listDeposits[i].DateDeposit.ToShortDateString());
				row.Cells.Add(_listDeposits[i].Amount.ToStringNetFx("F"));
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(" "+_listDeposits[i].ClinicAbbr);//padding left with space to add separation between amount and clinic abbr
				}
				if(isQuickBooksShown) {
					row.Cells.Add(GetQuickBooksText(_listDeposits[i].DepositNum));
				}
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
		}

		private void ComboClinics_SelectionChangeCommitted(object sender,EventArgs e){
			FillGrid();
		}

		private void grid_CellDoubleClick(object sender, OpenPmsDental.UI.ODGridClickEventArgs e) {
			if(IsSelectionMode){
				DepositSelected=_listDeposits[e.Row];
				DialogResult=DialogResult.OK;
				return;
			}
			//not selection mode.
			bool isUnsettled=GetQuickBooksText(_listDeposits[e.Row].DepositNum)!="";
			using FormDepositEdit formDepositEdit=new FormDepositEdit(_listDeposits[e.Row]);
			formDepositEdit.ShowDialog();
			if(formDepositEdit.DialogResult==DialogResult.Cancel && !isUnsettled) {//else it may have been settled there
				return;
			}
			FillGrid();
		}

		///<summary>Not available in selection mode.</summary>
		private void butAdd_Click(object sender,EventArgs e) {
			Deposit deposit=new Deposit();
			deposit.DateDeposit=DateTime.Today;
			if(!DepositReads.IsOn()) {//else it comes with the payments
				deposit.BankAccountInfo=PrefC.GetString(PrefName.PracticeBankNumber);
				Clinic clinic=Clinics.GetClinic(Clinics.ClinicNum);
				if(PrefC.HasClinicsEnabled && clinic!=null){
					deposit.BankAccountInfo=clinic.BankNumber;
				}
			}
			using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit);
			formDepositEdit.IsNew=true;
			formDepositEdit.ShowDialog();
			if(formDepositEdit.DialogResult==DialogResult.Cancel){
				return;
			}
			FillGrid();
		}

		///<summary>Only available in selection mode.</summary>
		private void butOK_Click(object sender,EventArgs e) {
			if(grid.GetSelectedIndex()==-1){
				MsgBox.Show(this,"Please select a deposit first.");
				return;
			}
			DepositSelected=_listDeposits[grid.GetSelectedIndex()];
			DialogResult=DialogResult.OK;
		}
		
	}
}