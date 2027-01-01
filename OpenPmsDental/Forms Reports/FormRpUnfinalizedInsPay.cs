using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using System.Linq;
using OpenPmsDental.UI;
using System.Drawing.Printing;
using System.IO;
using CodeBase;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace OpenPmsDental {
	public partial class FormRpUnfinalizedInsPay:FormODBase {
		private bool _headingPrinted;
		private int _pagesPrinted;
		private int _headingPrintH;

		private List<RpUnfinalizedInsPay.UnfinalizedInsPay> _listUnfinalizedInsPay;

		public FormRpUnfinalizedInsPay() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
    }

    private void FormRpInsPayPlansPastDue_Load(object sender,EventArgs e) {
      FillType();
      if(!LoadData()) {
        DialogResult=DialogResult.Cancel;
        return;
			}
			FillGrid();
    }

    private void FillType() {
			comboBoxMultiType.Items.AddEnums<RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType>();
			comboBoxMultiType.IsAllSelected=true;
		}

		///<summary>Retrieves data and uses them to create new UnfinalizedInsPay objects.
		///Heavy lifting done here once upon load.  This also gets called if the user clicks "Refresh Data".</summary>
		private bool LoadData() {
			if(ReportRuns.IsByApi("UnfinalizedInsPay")) {
				return TryReadPayments();
			}
			_listUnfinalizedInsPay=RpUnfinalizedInsPay.GetUnfinalizedInsPay(textCarrier.Text);
      return true;
		}

		///<summary>RD-8: reads the payments through the OpenPMS API, of all clinics that the user may see: FillGrid filters. False when the user cancelled or was told why not; the list stays then.</summary>
		private bool TryReadPayments() {
			string carrierName=textCarrier.Text.Trim();
			ReportAnswer reportAnswer=ReportRunL.Run("UnfinalizedInsPay",new ReportRunRequest { Text=carrierName=="" ? null : carrierName });
			if(reportAnswer==null) {
				return false;
			}
			try {
				_listUnfinalizedInsPay=reportAnswer.GetTable("Payments").Rows.Select(x => new RpUnfinalizedInsPay.UnfinalizedInsPay(x)).ToList();
			}
			catch(ApiException ex) {//an answer without a column
				ReportRunL.Tell("UnfinalizedInsPay",ex);
				return false;
			}
			return true;
		}

		///<summary>Actually fill the grid with the data. Filtering based on the user-defined criteria gets done here.</summary>
		private void FillGrid() {
			//get the user-entered filter values.
			//carrier filter is already taken care of in LoadData()
			List<long> listClinicNums=comboClinics.ListClinicNumsToShow;//Only clinics this person has access to.
			//fill the grid
			gridMain.BeginUpdate();
			//columns
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Type"),120,GridSortingStrategy.StringCompare);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Patient"),200,GridSortingStrategy.StringCompare);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Carrier"),200,GridSortingStrategy.StringCompare);
			gridMain.Columns.Add(col);
			if(PrefC.HasClinicsEnabled) {
				col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Clinic"),160,GridSortingStrategy.StringCompare);
				gridMain.Columns.Add(col);
			}
			col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Date"),90,GridSortingStrategy.DateParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Date of Service"),100,GridSortingStrategy.DateParse);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnfinalizedInsPay","Amount"),90,GridSortingStrategy.AmountParse);
			gridMain.Columns.Add(col);
			//rows
			gridMain.ListGridRows.Clear();
			GridRow row;
			foreach(RpUnfinalizedInsPay.UnfinalizedInsPay unfinalCur in _listUnfinalizedInsPay) {
				if(!comboBoxMultiType.IsAllSelected 
					&& !comboBoxMultiType.GetListSelected<RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType>().Contains(unfinalCur.Type)) 
				{
					continue;
				}
				else {
					//no filter.
				}
				if(PrefC.HasClinicsEnabled && (!listClinicNums.Contains(unfinalCur.ClinicCur.ClinicNum))) {
					continue;
				}
				row=new GridRow();
				string patName=unfinalCur.PatientName;
				if(unfinalCur.CountPats > 1) {
					patName+=" "+Lan.g(this,"(one of {0} patients)").Replace("{0}",unfinalCur.CountPats.ToString());
				}
				string carrierName=unfinalCur.CarrierCur.CarrierName;
				row.Cells.Add(Lan.g(this,unfinalCur.Type.GetDescription()));
				row.Cells.Add(patName);
				row.Cells.Add(carrierName);
				if(PrefC.HasClinicsEnabled) {
					string clinicAbbr=unfinalCur.ClinicCur.Abbr;
					if(unfinalCur.ClinicCur.ClinicNum==0) {//Unassigned, see RpUnfinalizedInsPay.UnfinalizedInsPay(...)
						clinicAbbr=Lan.g(this,clinicAbbr);
					}
					else if(unfinalCur.ClinicCur.IsHidden) {
						clinicAbbr+=$" ({Lan.g(this,"Hidden")})";
					}
					row.Cells.Add(clinicAbbr);
				}
				row.Cells.Add(unfinalCur.Date.ToShortDateString());
				row.Cells.Add((unfinalCur.DateOfService.Year < 1880)?"": unfinalCur.DateOfService.ToShortDateString());
				row.Cells.Add(unfinalCur.Amount.ToStringNetFx("f"));
				row.Tag=unfinalCur;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void comboBoxMulti_SelectionChangeCommitted(object sender,EventArgs e) {
			FillGrid();
		}

		private void ComboClinics_SelectionChangeCommitted(object sender, EventArgs e){
			FillGrid();
		}

		private void gridMain_MouseUp(object sender,MouseEventArgs e) {
			if(gridMain.SelectedIndices.Length==0) {
				contextMenuStrip1.Hide();
				return;
			}
			if(e.Button==MouseButtons.Right) {
				RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
				switch(unfinalPay.Type) {
					case RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType.PartialPayment:
						goToAccountToolStripMenuItem.Visible=unfinalPay.CountPats!=0;
						openClaimToolStripMenuItem.Visible=false;
						createCheckToolStripMenuItem.Visible=false;
						openEOBToolStripMenuItem.Visible=true;
						deleteEOBToolStripMenuItem.Visible=true;
						break;
					case RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType.UnfinalizedPayment:
						openEOBToolStripMenuItem.Visible=false;
						deleteEOBToolStripMenuItem.Visible=false;
						goToAccountToolStripMenuItem.Visible=true;
						openClaimToolStripMenuItem.Visible=true;
						createCheckToolStripMenuItem.Visible=true;
						break;
					default://should never happen.
						goToAccountToolStripMenuItem.Visible=false;
						openClaimToolStripMenuItem.Visible=false;
						createCheckToolStripMenuItem.Visible=false;
						openEOBToolStripMenuItem.Visible=false;
						deleteEOBToolStripMenuItem.Visible=false;
						break;
				}
			}
		}

		///<summary>What a click reads. With the report by the API: under the progress window, and false, having said why, when there is no answer.</summary>
		private bool TryRead(Action action) {
			if(ReportRuns.IsByApi("UnfinalizedInsPay")) {
				return ApiListWindow.TryRead(this,action);
			}
			action();
			return true;
		}

		///<summary>For a payment that was made just now. Null when there is no answer: it is there all the same, and whoever asks says so.</summary>
		private static ClaimPayment ReadMade(long claimPaymentNum) {
			try {
				return ClaimPayments.GetOne(claimPaymentNum);
			}
			catch(ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("API-READS: insurance payment "+claimPaymentNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+" was made and not read: "+ex.ToLogLine());
				return null;
			}
		}

		/// <summary>Creates a check for the claim selected. Copied logic from FormClaimEdit.cs</summary>
		private void createCheckToolStripMenuItem_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPayCreate)) {//date not checked here, but it will be checked when saving the check to prevent backdating
				return;
			}
			if(PrefC.GetBool(PrefName.ClaimPaymentBatchOnly)) {
				//Is there a permission in the manage module that would block this behavior? Are we sending the user into a TRAP?!
				MsgBox.Show(this,"Please use Batch Insurance in Manage Module to Finalize Payments.");
				return;
			}
			RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
			if(!TryRead(unfinalPay.ReadRecords)) {
				return;
			}
			if(unfinalPay.ClaimCur==null) {
				MsgBox.Show(this,"Unable to find claim for this partial payment.");
				return;
			}
			List<ClaimProc> listClaimProcForClaim=ClaimProcs.RefreshForClaim(unfinalPay.ClaimCur.ClaimNum);
			if(!listClaimProcForClaim.Any(x => ClaimProcs.GetInsPaidStatuses().Contains(x.Status))) {
				MessageBox.Show(Lan.g(this,"There are no valid received payments for this claim."));
				return;
			}
			//CLAIMS-MOVE-7 follow-up (G22 of docs/specs/claims-move-program.md): with the claims area served, createClaimPaymentBatch makes the
			//partial payment for the row's claim and clinic, attaches every outstanding row as AttachAllOutstandingToPayment does and answers CheckAmt.
			bool isServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			Family famCur=Patients.GetFamily(unfinalPay.PatientCur.PatNum);
			ClaimPayment claimPayment=null;
			if(isServed) {
				//CLAIMS-MOVE-11: Source UnfinalizedInsPay, so nothing to attach is refused in Create Check's own words.
				claimPayment=ClaimsPaymentRouted.CreateFinalizePayment(unfinalPay.ClaimCur.ClaimNum,false,unfinalPay.ClinicCur.ClinicNum,ReadMade,
					out string errorText,OpenPmsDentalBusiness.Api.ApiClaims.SourceUnfinalizedInsPay,funcAskAgain:text => ClaimL.AskSaveAgain(this,text));
				if(claimPayment==null) {
					MessageBox.Show(this,errorText);
					return;
				}
			}
			if(!isServed) {
				claimPayment=new ClaimPayment();
				claimPayment.CheckDate=MiscData.GetNowDateTime().Date;//Today's date for easier tracking by the office and to avoid backdating before accounting lock dates.
				claimPayment.IsPartial=true;
				claimPayment.ClinicNum=unfinalPay.ClinicCur.ClinicNum;
				List<InsSub> listInsSub=InsSubs.RefreshForFam(famCur);
				List<InsPlan> listInsPlan=InsPlans.RefreshForSubList(listInsSub);
				claimPayment.CarrierName=Carriers.GetName(InsPlans.GetPlan(unfinalPay.ClaimCur.PlanNum,listInsPlan)?.CarrierNum??0);//blank when the claim's plan is gone
				ClaimPayments.Insert(claimPayment);
				List<ClaimProc> listClaimProcs=ClaimProcs.AttachAllOutstandingToPayment(claimPayment.ClaimPaymentNum,PrefC.DateClaimReceivedAfter);
				if(listClaimProcs.Count==0) {
					MsgBox.Show(this,"There are no insurance payments to attach. Older insurance payments may be filtered out due to the Preference\r\n"+
						"'Show claims received after days (blank to disable)'.");
					try {
						ClaimPayments.Delete(claimPayment);
					}
					catch(Exception ex) {
						MessageBox.Show(ex.Message);
					}
					return;
				}
				double amt=listClaimProcs.Sum(x => x.InsPayAmt);
				claimPayment.CheckAmt=amt;
				try {
					ClaimPayments.Update(claimPayment);
				}
				catch(ApplicationException ex) {
					MessageBox.Show(ex.Message);
					return;
				}
			}
			FormClaimEdit.FormFinalizePaymentHelper(claimPayment,unfinalPay.ClaimCur,unfinalPay.PatientCur,famCur);
			LoadData();
			FillGrid();
		}

		/// <summary>Opens the current selected claim.</summary>
		private void openClaimToolStripMenuItem_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
			//Refresh claim from database.  Will return null if not in db, or unfinalPay.ClaimCur already null.
			if(!TryRead(() => {
				unfinalPay.ReadRecords();
				unfinalPay.ClaimCur=Claims.GetClaim(unfinalPay.ClaimCur?.ClaimNum??0);
			})) {
				return;
			}
			if(unfinalPay.ClaimCur==null) {
				MsgBox.Show(this,"Claim has been deleted by another user.");
			}
			else {
				Family famCur=Patients.GetFamily(unfinalPay.PatientCur.PatNum);
				if(famCur.GetPatient(unfinalPay.PatientCur.PatNum)==null) {
					MsgBox.Show(this,Claims.MESSAGE_PATIENT_GONE);
					return;
				}
				PatientWindows patientWindows=BesideProgramWindows.GetMainPatientWindows(out Form formMain);
				if(patientWindows!=null) {//FB-2d-1 part C: Edit Claim beside the program; the report refills when it closes
					BesideProgramWindows.ShowClaimEdit(patientWindows,formMain,unfinalPay.ClaimCur,unfinalPay.PatientCur,famCur,isSaved => {
						if(!IsDisposed) {
							LoadData();
							FillGrid();
						}
					});
					return;
				}
				using FormClaimEdit FormCE=new FormClaimEdit(unfinalPay.ClaimCur,unfinalPay.PatientCur,famCur);
				FormCE.ShowDialog();
			}
			LoadData();
			FillGrid();
		}

		/// <summary>Go to the selected patient's account.</summary>
		private void goToAccountToolStripMenuItem_Click(object sender,EventArgs e) {
			RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:unfinalPay.PatientCur.PatNum);
		}

		/// <summary>Opens the selected insurance payment.</summary>
		private void openEOBToolStripMenuItem_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPayCreate)) {
				return;
			}
			RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
			if(!TryRead(unfinalPay.ReadRecords)) {
				return;
			}
			if(unfinalPay.ClaimPaymentCur==null) {
				MsgBox.Show(this,"This claim payment has been deleted.");
				return;
			}
			using FormClaimPayBatch FormCPB=new FormClaimPayBatch(unfinalPay.ClaimPaymentCur);
			FormCPB.ShowDialog();
			LoadData();
			FillGrid();
		}

		/// <summary>Deletes the selected insurance payment selected.</summary>
		private void deleteEOBToolStripMenuItem_Click(object sender,EventArgs e) {
			RpUnfinalizedInsPay.UnfinalizedInsPay unfinalPay=(RpUnfinalizedInsPay.UnfinalizedInsPay)gridMain.ListGridRows[gridMain.SelectedIndices[0]].Tag;
			ClaimPayment claimPayment=null;
			List<ClaimPaySplit> listClaimPaySplits=null;
			//As it is now: somebody may have finished it, changed its date or deleted it since the list was filled.
			if(!TryRead(() => {
				unfinalPay.ReadRecords();
				claimPayment=unfinalPay.ClaimPaymentCur==null ? null : ClaimPayments.GetOne(unfinalPay.ClaimPaymentCur.ClaimPaymentNum);
				listClaimPaySplits=claimPayment==null ? null : ClaimPaymentsRouted.ReadClaimsOf(claimPayment.ClaimPaymentNum);
			})) {
				return;
			}
			if(claimPayment==null || listClaimPaySplits==null) {
				MsgBox.Show(this,"This claim payment has been deleted.");
				return;
			}
			if(!ClaimPayments.IsChangeAuthorized(claimPayment,false)) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this insurance check?")) {
				return;
			}
			try {
				ClaimPaymentsRouted.DeleteShown(claimPayment,listClaimPaySplits);//CLAIMS-MOVE-7: deleteClaimPayment, which writes the log, with the area served
				if(!ClaimPaymentsRouted.IsLogTheApis()) {
					SecurityLogs.MakeLogEntry(EnumPermType.InsPayEdit,0,RecordReferenceText.Capitalize(RecordReferenceText.Of(RecordKind.InsPayment,claimPayment.ClaimPaymentNum))+" deleted");//NAMES-2
				}
			}
			catch(ApplicationException ex) {
				MessageBox.Show(ex.Message);
				return;
			}
			LoadData();
			FillGrid();
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			LoadData();
			FillGrid();
		}

		//Copied from FormRpOutstandingIns.cs
		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;	
			_headingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.UnfinalizedInsPayments),PrintoutOrientation.Landscape);
		}

		//Copied from FormRpOutstandingIns.cs
		private void pd_PrintPage(object sender,PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			Graphics g=e.Graphics;
			string text;
			Font headingFont=new Font("Arial",13,FontStyle.Bold);
			Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_headingPrinted) {
				text=Lan.g(this,"Unfinalized Insurance Payment Report");
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				if(comboBoxMultiType.IsAllSelected) {
					text="For All Types";
				}
				else {
					text="For Types: ";
					for(int i=0;i<comboBoxMultiType.SelectedIndices.Count;i++) {
						if(i!=0) {
							text+=", ";
						}
						text+=comboBoxMultiType.Items.GetTextShowingAt(i);
					}
				}
				g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,headingFont).Height;
				if(PrefC.HasClinicsEnabled) {
					text="For Clinics: ";
					if(comboClinics.IsAllSelected) {
						text+="All Clinics (Includes hidden)";
					} else {
						text+=comboClinics.GetStringSelectedClinics();
					}
					g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
					yPos+=20;
				}
				_headingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,bounds,_headingPrintH);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

		//Copied from FormRpOutstandingIns.cs
		private void butExport_Click(object sender,System.EventArgs e) {
			string fileName=Lan.g(this,"Unfinalized Insurance Payments");
			string filePath=ODFileUtils.CombinePaths(Path.GetTempPath(),fileName);
			SaveFileDialog saveFileDialog=new SaveFileDialog();
			saveFileDialog.AddExtension=true;
			saveFileDialog.FileName=fileName;
			if(!Directory.Exists(PrefC.GetString(PrefName.ExportPath))) {
				try {
					Directory.CreateDirectory(PrefC.GetString(PrefName.ExportPath));
					saveFileDialog.InitialDirectory=PrefC.GetString(PrefName.ExportPath);
				}
				catch {
					//initialDirectory will be blank
				}
			}
			else {
				saveFileDialog.InitialDirectory=PrefC.GetString(PrefName.ExportPath);
			}
			saveFileDialog.Filter="Text files(*.txt)|*.txt|Excel Files(*.xls)|*.xls|All files(*.*)|*.*";
			saveFileDialog.FilterIndex=0;
			if(saveFileDialog.ShowDialog()!=DialogResult.OK) {
				return;
			}
			filePath=saveFileDialog.FileName;
			try {
				using(StreamWriter sw=new StreamWriter(filePath,false))
				{
					GridODExport.WriteReport(sw,gridMain);
				}
			}
			catch {
				MessageBox.Show(Lan.g(this,"File in use by another program.  Close and try again."));
				return;
			}
			MessageBox.Show(Lan.g(this,"File created successfully"));
		}
		
	}
}