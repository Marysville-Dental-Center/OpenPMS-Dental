using System;
using System.Drawing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using CodeBase;
using OpenPmsDentalBusiness.Api.AccountingArea;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormReconciles : FormODBase {
		private List<Reconcile> _listReconciles;
		private long _accountNum;

		///<summary></summary>
		public FormReconciles(long accountNum)
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_accountNum=accountNum;
		}

		private void FormReconciles_Load(object sender, System.EventArgs e) {
			if(!FillGrid()) {
				DialogResult=DialogResult.Cancel;
			}
		}

		///<summary>False when the OpenPMS API gave no answer: what is shown stays.</summary>
		private bool FillGrid(){
			if(!TaskSideWindows.TryRead(this,() => _listReconciles=Reconciles.GetList(_accountNum))) {
				return false;
			}
			grid.BeginUpdate();
			grid.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableReconciles","Date"),80);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableReconciles","Ending Bal"),100,HorizontalAlignment.Right);
			grid.Columns.Add(col);
			grid.ListGridRows.Clear();
			OpenPmsDental.UI.GridRow row;
			for(int i=0;i<_listReconciles.Count;i++){
				row=new OpenPmsDental.UI.GridRow();
				row.Cells.Add(_listReconciles[i].DateReconcile.ToShortDateString());
				row.Cells.Add(_listReconciles[i].EndingBal.ToStringNetFx("F"));
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
			grid.ScrollToEnd();
			return true;
		}

		private void grid_CellDoubleClick(object sender, OpenPmsDental.UI.ODGridClickEventArgs e) {
			using FormReconcileEdit formReconcileEdit=new FormReconcileEdit(_listReconciles[e.Row]);
			formReconcileEdit.ShowDialog();
			if(formReconcileEdit.DialogResult==DialogResult.Cancel){
				return;
			}
			FillGrid();
		}

		///<summary></summary>
		private void butAdd_Click(object sender, System.EventArgs e) {
			if(!AccountingAccess.IsEditAllowed()) {
				return;
			}
			Reconcile reconcile=new Reconcile();
			reconcile.DateReconcile=DateTime.Today;
			reconcile.AccountNum=_accountNum;
			if(AccountingCalls.IsOn()) {//MA-ROUTE-ACCT: through the API nothing is stored before Save
				reconcile.ReconcileNum=AccountingSaves.ReconcileNumNew;
			}
			else {
				Reconciles.Insert(reconcile);
			}
			using FormReconcileEdit formReconcileEdit=new FormReconcileEdit(reconcile);
			formReconcileEdit.IsNew=true;
			formReconcileEdit.ShowDialog();
			if(formReconcileEdit.DialogResult!=DialogResult.OK){
				return;
			}
			FillGrid();
		}

	}
}