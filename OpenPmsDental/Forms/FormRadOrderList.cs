using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDental.UI;
using System.Collections;

namespace OpenPmsDental {
	///<summary>This form was originally designed to show providers all radiology procedures that are not flagged as CPOE.
	///It is named generically because it can be enhanced in the future to actually show more than just radiology orders that need action.</summary>
	public partial class FormRadOrderList:FormODBase {
		private Userod _userod;
		private List<RadiologyOrderRow> _listRadiologyOrderRows=new List<RadiologyOrderRow>();

		public FormRadOrderList(Userod userod) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			gridMain.ContextMenuStrip=menuRightClick;
			gridMain.DoAddGridItemsToContextMenuStrip=true;
			_userod=userod;
		}

		private void FormProcRadLists_Load(object sender,EventArgs e) {
			RefreshRadOrdersForUser(_userod);
		}

		///<summary>Refreshes the list of radiology orders showing with the rad orders associated to the user passed in.</summary>
		public void RefreshRadOrdersForUser(Userod userod) {
			_listRadiologyOrderRows.Clear();
			if(userod==null) {
				FillGrid();//Nothing to show the user.
				return;
			}
			_userod=userod;
			_listRadiologyOrderRows=RadiologyOrderList.Get(_userod.ProvNum);
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.AllowSortingByColumn=true;
			GridColumn col=new GridColumn(Lan.g("TableRadiologyOrders","Date"),90,HorizontalAlignment.Center,GridSortingStrategy.DateParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRadiologyOrders","Name"),220);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRadiologyOrders","Code"),50);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRadiologyOrders","Abbr"),90);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableRadiologyOrders","Description"),110){ IsWidthDynamic=true };
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_listRadiologyOrderRows.Count;i++) {
				ProcedureCode procedureCode=ProcedureCodes.GetFirstOrDefault(x => x.CodeNum==_listRadiologyOrderRows[i].Procedure.CodeNum);
				if(procedureCode==null) {
					continue;
				}
				row=new GridRow();
				row.Cells.Add(_listRadiologyOrderRows[i].AptDateTime.ToShortDateString());
				row.Cells.Add(_listRadiologyOrderRows[i].PatientName);
				row.Cells.Add(procedureCode.ProcCode);
				row.Cells.Add(procedureCode.AbbrDesc);
				row.Cells.Add(procedureCode.Descript);
				row.Tag=_listRadiologyOrderRows[i].Procedure;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void butGotoFamily_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.FamilyModule)) {
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a radiology order first.");
				return;
			}
			Procedure procedure=(Procedure)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Family, patNum:procedure.PatNum);
		}

		private void butGotoChart_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ChartModule)) {
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a radiology order first.");
				return;
			}
			Procedure procedure=(Procedure)gridMain.ListGridRows[gridMain.GetSelectedIndex()].Tag;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:procedure.PatNum);
		}

		private void butSelected_Click(object sender,EventArgs e) {
			if(gridMain.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Please select at least one radiology order to approve.");
				return;
			}
			List<Procedure> listProceduresSelected=new List<Procedure>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				listProceduresSelected.Add((Procedure)gridMain.ListGridRows[gridMain.SelectedIndices[i]].Tag);
			}
			if(!Approve(listProceduresSelected)) {
				return;
			}
			_listRadiologyOrderRows.RemoveAll(x => listProceduresSelected.Contains(x.Procedure));
			FillGrid();
		}

		///<summary>False when the OpenPMS API refused it, which the user has been told: they stay in the list.</summary>
		private bool Approve(List<Procedure> listProcedures) {
			try {
				using IDisposable shown=OpenPmsDentalBusiness.Api.Rows.ShownRecords.Of<Procedure>(listProcedures).Begin();
				Procedures.UpdateCpoeForProcs(listProcedures.Select(x => x.ProcNum).Distinct().ToList(),true);
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				ProceduresQuestionL.ShowRefusal(this,ex);
				return false;
			}
		}

		private void butAll_Click(object sender,EventArgs e) {
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Approve all radiology orders?")) {
				return;
			}
			if(!Approve(_listRadiologyOrderRows.Select(x => x.Procedure).ToList())) {
				return;
			}
			DialogResult=DialogResult.OK;
			this.Close();
		}

	}
}