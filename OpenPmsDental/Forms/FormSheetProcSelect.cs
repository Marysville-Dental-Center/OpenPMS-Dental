using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDental.UI;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormSheetProcSelect:FormODBase {
	
		public List<long> ListProcNumsSelected;
		public long PatNum;

		public FormSheetProcSelect() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormSheetProcSelect_Load(object sender,EventArgs e) {
			ReadProcs();
		}

		private void FillGridProcs(List<ProcedureForSheet> listProcedureForSheets) {
			gridProcs.BeginUpdate();
			gridProcs.ListGridRows.Clear();
			gridProcs.Columns.Clear();
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Date"),70,HorizontalAlignment.Left));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Th"),27,HorizontalAlignment.Left));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Surf"),46,HorizontalAlignment.Left));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Description"),309,HorizontalAlignment.Left));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Stat"),30,HorizontalAlignment.Left));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Amount"),63,HorizontalAlignment.Right));
			gridProcs.Columns.Add(new GridColumn(Lan.g("TableProc","Code"),0,HorizontalAlignment.Center));
			GridRow row;
			for(int i=0;i<listProcedureForSheets.Count;i++) {
				row=new GridRow();
				row.Cells.Add(listProcedureForSheets[i].Procedure_.ProcDate.ToShortDateString());
				row.Cells.Add(Tooth.Display(listProcedureForSheets[i].Procedure_.ToothNum));
				string displaySurf=listProcedureForSheets[i].Surf;
				if(ProcedureCodes.GetProcCode(listProcedureForSheets[i].Procedure_.CodeNum).TreatArea==TreatmentArea.Sextant) {
					displaySurf=Tooth.GetSextant(listProcedureForSheets[i].Procedure_.Surf,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
				}
				row.Cells.Add(displaySurf);
				row.Cells.Add(listProcedureForSheets[i].Description);
				row.Cells.Add(listProcedureForSheets[i].Status);
				row.Cells.Add(listProcedureForSheets[i].Procedure_.ProcFee.ToStringNetFx("C"));
				row.Cells.Add(listProcedureForSheets[i].ProcCode);
				row.Tag=listProcedureForSheets[i].Procedure_;
				gridProcs.ListGridRows.Add(row);
			}
			gridProcs.EndUpdate();
		}

		private void butOK_Click(object sender,EventArgs e) {
			if(gridProcs.SelectedIndices.Length==0) {
				MsgBox.Show("Please select at least 1 procedure.");
				return;
			}
			ListProcNumsSelected=gridProcs.SelectedTags<Procedure>().Select(x =>x.ProcNum).ToList();
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object sender,EventArgs e) {

		}
	}
}