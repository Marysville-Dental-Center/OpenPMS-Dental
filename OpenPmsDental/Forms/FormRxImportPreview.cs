// RX-IMPORT (docs/specs/rx-setup-import.md, section 1): the preview of an import file that passed every check. It lists every row with its
// fields, marks the rows already in Rx Setup's list ("Already there", skipped) and says how many Import adds. Import writes them as Add New
// does (RxDefImport.Write, RxDefs.Insert); Cancel adds nothing.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public partial class FormRxImportPreview:FormODBase {
		private readonly List<RxDefImportRow> _listRows;
		private readonly string _path;

		///<summary>listRows: the file's rows, marked by RxDefImport.MarkAlreadyThere. path: the file, for the security log (its name only).</summary>
		public FormRxImportPreview(List<RxDefImportRow> listRows,string path) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_listRows=listRows;
			_path=path;
		}

		private void FormRxImportPreview_Load(object? sender,EventArgs e) {
			int countNew=_listRows.Count(x => !x.IsAlreadyThere);
			int countThere=_listRows.Count-countNew;
			labelSummary.Text=GetSummaryText(countNew,countThere);
			butImport.Enabled=countNew>0;
			FillGrid();
		}

		///<summary>"3 templates will be added; 1 is already there and is skipped."</summary>
		public static string GetSummaryText(int countNew,int countThere) {
			string text=countNew==0
				? Lan.g(nameof(FormRxImportPreview),"Nothing to add: every template in the file is already there.")
				: countNew.ToString(CultureInfo.CurrentCulture)+" "+(countNew==1 ? Lan.g(nameof(FormRxImportPreview),"template will be added")
					: Lan.g(nameof(FormRxImportPreview),"templates will be added"));
			if(countNew>0 && countThere>0) {
				text+="; "+countThere.ToString(CultureInfo.CurrentCulture)+" "+(countThere==1
					? Lan.g(nameof(FormRxImportPreview),"is already there and is skipped")
					: Lan.g(nameof(FormRxImportPreview),"are already there and are skipped"));
			}
			return countNew>0 ? text+"." : text;
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Row"),45,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Import"),95));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Drug"),150));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Controlled"),70,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Sig"),220));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Disp"),70));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Refills"),60));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Notes"),180));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Proc Required"),95,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","Patient Instructions"),220));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableRxImportPreview","RxCui"),80,HorizontalAlignment.Right));
			gridMain.ListGridRows.Clear();
			foreach(RxDefImportRow rowImport in _listRows) {
				GridRow row=new GridRow();
				row.Cells.Add(rowImport.RowNumber.ToString(CultureInfo.CurrentCulture));
				row.Cells.Add(rowImport.IsAlreadyThere ? Lan.g(this,"Already there") : Lan.g(this,"Add"));
				row.Cells.Add(rowImport.RxDef.Drug);
				row.Cells.Add(rowImport.RxDef.IsControlled ? "X" : "");
				row.Cells.Add(rowImport.RxDef.Sig);
				row.Cells.Add(rowImport.RxDef.Disp);
				row.Cells.Add(rowImport.RxDef.Refills);
				row.Cells.Add(rowImport.RxDef.Notes);
				row.Cells.Add(rowImport.RxDef.IsProcRequired ? "X" : "");
				row.Cells.Add(rowImport.RxDef.PatientInstruction);
				row.Cells.Add(rowImport.RxDef.RxCui==0 ? "" : rowImport.RxDef.RxCui.ToString(CultureInfo.CurrentCulture));
				if(rowImport.IsAlreadyThere) {
					row.ColorText=UiTheme.TextSecondary;
				}
				row.Tag=rowImport;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void butImport_Click(object? sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {//again at the click: a window left open after a sign-out cannot import
				return;
			}
			RxDefImportWriteResult writeResult=RxDefImport.Write(_listRows,rxDef => RxDefs.Insert(rxDef));
			if(writeResult.CountAdded>0) {
				SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,RxDefImport.GetLogText(writeResult.CountAdded,_path));
			}
			if(writeResult.RowNumberFailed!=0) {
				MsgBox.Show(Lan.g(this,"Row")+" "+writeResult.RowNumberFailed.ToString(CultureInfo.CurrentCulture)+" "
					+Lan.g(this,"could not be added; the import stopped there.")+" "
					+writeResult.CountAdded.ToString(CultureInfo.CurrentCulture)+" "+Lan.g(this,"added before it.")+" "
					+Lan.g(this,"Importing the file again adds the rest: the rows already added are skipped."));
			}
			DialogResult=DialogResult.OK;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			DialogResult=DialogResult.Cancel;
		}
	}
}
