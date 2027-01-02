using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using System.Data;
using CodeBase;
using System.Linq;

namespace OpenPmsDental{
	/// <summary>
	/// Summary description for FormBasicTemplate.
	/// </summary>
	public partial class FormAudit : FormODBase {
		///<summary>The selected patNum.  Can be 0 to include all.</summary>
		private long _patNum;
		///<summary>This gets set externally beforehand.  Lets user quickly select audit trail for current patient.</summary>
		public long CurPatNum;
		///<summary>This alphabetizes the permissions, except for "none", which is always first.  If using a foreign language, the order will be according to the English version, not the foreign translated text.</summary>
		private List<string> _listPermissionsAlphabetic;
		private bool _hasHeadingPrinted;
		private int _pagesPrinted;
		private int _headingPrintH;
		private List<Userod> _listUserods;

		///<summary></summary>
		public FormAudit()
		{
			//
			// Required for Windows Form Designer support
			//
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			//Permissions
			EnumPermType[] permissionsArray=(EnumPermType[])Enum.GetValues(typeof(EnumPermType));
			_listPermissionsAlphabetic=new List<string>();
			for(int i=1;i<permissionsArray.Length;i++){//skips the None permission so it can be inserted at the top
				if(GroupPermissions.HasAuditTrail(permissionsArray[i])) {
					_listPermissionsAlphabetic.Add(permissionsArray[i].ToString());
				}
			}
			_listPermissionsAlphabetic.Sort();
			_listPermissionsAlphabetic.RemoveAll(x => x=="TextMessageView");
			_listPermissionsAlphabetic.Insert(0,EnumPermType.None.ToString());
			//LogSources
			comboLogSource.IncludeAll=true;
			List<LogSources> listLogSourcesAlphabetic=Enum.GetValues(typeof(LogSources)).Cast<LogSources>()
				.OrderByDescending(x => x==LogSources.None)//All and None should be the first items suggested to the user.
				.ThenBy(x => x.GetDescription())
				.ToList();
			listLogSourcesAlphabetic.RemoveAll(x => x==LogSources.TextMessaging);//Does not make security log entries
			comboLogSource.Items.AddListEnum(listLogSourcesAlphabetic);
		}

		private void FormAudit_Load(object sender, System.EventArgs e) {
			textDateFrom.Text=DateTime.Today.AddDays(-10).ToShortDateString();
			textDateTo.Text=DateTime.Today.ToShortDateString();
			//Permission
			for(int i=0;i<_listPermissionsAlphabetic.Count;i++){
				if(i==0){
					comboPermission.Items.Add(Lan.g(this,"All"));//None
				}
				else{
					comboPermission.Items.Add(Lan.g("enumPermissions",_listPermissionsAlphabetic[i]));
				}
			}
			comboPermission.SelectedIndex=0;
			//LogSource
			comboLogSource.IsAllSelected=true;
			//User
			_listUserods=Userods.GetDeepCopy();
			comboUser.Items.Add(Lan.g(this,"All"));
			comboUser.Items.Add(Lan.g(this,"None"));
			comboUser.SelectedIndex=0; //To start with "All" selected.
			for(int i=0;i<_listUserods.Count;i++){
				comboUser.Items.Add(_listUserods[i].UserName);
			}
			_patNum=CurPatNum;
			if(_patNum==0) {
				textPatient.Text="";
			}
			else {
				textPatient.Text=Patients.GetLim(_patNum).GetNameLF();
			}
			textRows.Text=PrefC.GetString(PrefName.AuditTrailEntriesDisplayed);
			FillGrid();
		}

		private void comboUser_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboPermission_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void comboLogSource_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void butCurrent_Click(object sender,EventArgs e) {
			_patNum=CurPatNum;
			if(_patNum==0){
				textPatient.Text="";
			}
			else{
				textPatient.Text=Patients.GetLim(_patNum).GetNameLF();
			}
			FillGrid();
		}

		private void butFind_Click(object sender,EventArgs e) {
			FrmPatientSelect frmPatientSelect=new FrmPatientSelect();
			frmPatientSelect.ShowDialog();
			if(frmPatientSelect.IsDialogCancel){
				return;
			}
			_patNum=frmPatientSelect.PatNumSelected;
			textPatient.Text=Patients.GetLim(_patNum).GetNameLF();
			FillGrid();
		}

		private void butAll_Click(object sender,EventArgs e) {
			_patNum=0;
			textPatient.Text="";
			FillGrid();
		}

		private void FillGrid() {
			//Every way of filling the grid asks for this, not only Refresh: an emptied date showed an empty audit trail.
			if( textDateFrom.Text==""
				|| textDateTo.Text==""
				|| !textDateFrom.IsValid()
				|| !textDateTo.IsValid()
				|| !textRows.IsValid()
				|| !textDateEditedFrom.IsValid()
				|| !textDateEditedTo.IsValid())
			{
				MsgBox.Show(this,"Please fix data entry errors first.");
				return;
			}
			AuditTrailFilter auditTrailFilter=new AuditTrailFilter();
			auditTrailFilter.DateFrom=PIn.Date(textDateFrom.Text);
			auditTrailFilter.DateTo=PIn.Date(textDateTo.Text);
			auditTrailFilter.DatePreviousFrom=PIn.Date(textDateEditedFrom.Text);
			if(textDateEditedTo.Text!="") {
				auditTrailFilter.DatePreviousTo=PIn.Date(textDateEditedTo.Text);
			}
			auditTrailFilter.PatNum=_patNum;
			//The combo shows translated names, so map the selected index back to the untranslated enum name. The first is None: all.
			auditTrailFilter.PermType=(EnumPermType)Enum.Parse(typeof(EnumPermType),_listPermissionsAlphabetic[comboPermission.SelectedIndex]);
			if(comboUser.SelectedIndex==1) {
				auditTrailFilter.UserNum=0;//"None"
			}
			else if(comboUser.SelectedIndex>1) {//"All" is manually added to the combobox, so we can't use IsAllSelected.
				auditTrailFilter.UserNum=_listUserods[comboUser.SelectedIndex-2].UserNum;//Subtract 2 for "All" and "None", which are not in _listUserods.
			}
			if(!comboLogSource.IsAllSelected) {
				auditTrailFilter.LogSource=comboLogSource.GetSelected<LogSources>();
			}
			auditTrailFilter.Rows=PIn.Int(textRows.Text);
			List<AuditLine> listAuditLines=new List<AuditLine>();
			try {
				listAuditLines=AuditTrails.GetTrail(auditTrailFilter);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
			}
			catch(Exception ex) {
				FriendlyException.Show(Lan.g(this,"There was a problem refreshing the Audit Trail with the current filters."),ex);
			}
			grid.BeginUpdate();
			grid.Columns.Clear();
			//The columns and rows come from AuditTrailGrid (testable without the window). SECLOGHASH: every row in the grid's default text colour; the
			//security log's hash is no longer checked (docs/specs/remove-security-log-hash.md).
			foreach(GridColumn gridColumn in AuditTrailGrid.GetColumns("TableAudit")) {
				grid.Columns.Add(gridColumn);
			}
			grid.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<listAuditLines.Count;i++) {
				//user might be null due to old bugs.
				string userName=listAuditLines[i].UserName??(Lan.g(this,"Unknown")+"("+POut.Long(listAuditLines[i].UserNum)+")");
				row=AuditTrailGrid.MakeRow(listAuditLines[i],userName);
				//PARITY-WEB: every entry opens, with all its values and its whole text. Of a very long query the list has only the beginning.
				AuditLine auditLine=listAuditLines[i];
				row.Tag=(Action)(()=> {
					MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(AuditTrailGrid.GetEntryText("TableAudit",auditLine,userName));
					msgBoxCopyPaste.Text=Lan.g(this,"Audit Trail Entry");
					msgBoxCopyPaste.NormalizeContent();
					msgBoxCopyPaste.Show();
				});
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
			grid.ScrollToEnd();
		}

		private void grid_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			(grid.ListGridRows[e.Row].Tag as Action)?.Invoke();
		}

		private void butRefresh_Click(object sender, System.EventArgs e) {
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_hasHeadingPrinted=false;
			PrinterL.TryPrintOrDebugClassicPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.AuditTrail),printoutOrientation:PrintoutOrientation.Landscape);
		}

		///<summary>Raised for each page to be printed.</summary>
		private void pd_PrintPage(object sender,PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
				//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font headingFont=new Font("Arial",13,FontStyle.Bold);
			using Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_hasHeadingPrinted) {
				text=Lan.g(this,"Audit Trail");
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				text=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=20;
				_hasHeadingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=grid.PrintPage(g,_pagesPrinted,bounds,_headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
				_pagesPrinted=0;
			}
		}

	}
}





















