using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OpenPmsDentalBusiness;
using WpfControls.UI;

namespace OpenPmsDental {
	/// <summary>This form shows all of the security log entries for one fKey item. So far this only applies to a single appointment or a single procedure code.</summary>
	public partial class FrmAuditOneType : FrmODBase {
		private AuditRecordKind _auditRecordKind;
		private long _patNum;
		private List <EnumPermType> _listPermissions;
		private long _fKey;

		///<summary>Supply what the record is, its patient and its number (0 for a kind that has none), and the title.</summary>
		public FrmAuditOneType(AuditRecordKind auditRecordKind,long patNum,string title,long fKey) {
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			Text=title;
			_auditRecordKind=auditRecordKind;
			_patNum=patNum;
			_listPermissions=AuditTrails.GetPermissions(auditRecordKind);
			_fKey=fKey;
			Load+=FrmAuditOneType_Load;
		}

		private void FrmAuditOneType_Load(object sender, System.EventArgs e) {
			Lang.F(this);
			//Default is "Changes made to this appointment before the update to 12.3 will not be reflected below, but can be found in the regular audit trail."
			if(_listPermissions.Contains(EnumPermType.ProcFeeEdit)) {
				labelDisclaimer.Text=Lang.g(this,"Changes made to this procedure fee before the update to 13.2 were not tracked in the audit trail.");
			} 
			else if(_listPermissions.Contains(EnumPermType.InsPlanChangeCarrierName)) {
				labelDisclaimer.Text=Lang.g(this,"Changes made to the carrier for this ins plan before the update to 13.2 were not tracked in the audit trail.");
			}
			else if(_listPermissions.Contains(EnumPermType.RxEdit)) {
				labelDisclaimer.Text=Lang.g(this,"Changes made to the carrier for this Rx before the update to 14.2 were not tracked in the audit trail.");
			}
			else if(_listPermissions.Contains(EnumPermType.OrthoChartEditFull)) {
				labelDisclaimer.Text=Lang.g(this,"Changes made to the ortho chart for this date before the update to 14.3 were not tracked in the audit trail.");
			}
			else if(_listPermissions.Contains(EnumPermType.ImageEdit) 
				|| _listPermissions.Contains(EnumPermType.ImageDelete)
				|| _listPermissions.Contains(EnumPermType.ImageCreate) 
				|| _listPermissions.Contains(EnumPermType.ImageExport))
			{
				labelDisclaimer.Text=Lang.g(this,"Edits and deletes before 15.1 and creates and exports before 21.1 for this document will not be reflected below.");
			}
			else if(_listPermissions.Contains(EnumPermType.EhrMeasureEventEdit)) {
				labelDisclaimer.Text=Lang.g(this,"Changes made to this measure event before the update to 15.2 will not be reflected below.");
			}
			FillGrid();
		}

		private void FillGrid() {
			List<AuditLine> listAuditLines=new List<AuditLine>();
			try {
				listAuditLines=AuditTrails.GetRecord(_auditRecordKind,_patNum,_fKey);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MsgBox.Show(ex.Message);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lang.g(this,"There was a problem refreshing the Audit Trail with the current filters."),ex);
			}
			grid.BeginUpdate();
			grid.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lang.g("TableAudit","Date Time"),120);
			grid.Columns.Add(col);
			col=new GridColumn(Lang.g("TableAudit","User"),70);
			grid.Columns.Add(col);
			col=new GridColumn(Lang.g("TableAudit","Permission"),170);
			grid.Columns.Add(col);
			col=new GridColumn(Lang.g("TableAudit","Log Text"),510);
			grid.Columns.Add(col);
			grid.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<listAuditLines.Count;i++) {
				row=new GridRow();
				row.Cells.Add(listAuditLines[i].LogDateTime.ToShortDateString()+" "+listAuditLines[i].LogDateTime.ToShortTimeString());
				//Will be null for audit trails made by outside entities that do not require users to be logged in.  E.g. Web Sched.
				row.Cells.Add(listAuditLines[i].UserName??"unknown");
				row.Cells.Add(listAuditLines[i].PermName);
				row.Cells.Add(listAuditLines[i].LogText);
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
			grid.ScrollToEnd();
		}

	}
}