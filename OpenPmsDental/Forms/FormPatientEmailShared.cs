// UNIQUE-EMAIL (docs/specs/unique-patient-email.md, section 3): the patients who share an e-mail address. Shown before the update that sets the
// rule, which waits until none share one, and as Reports > Standard > Lists > Patients Sharing an E-mail Address. Printable and exportable.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDental {
	///<summary>Every patient whose e-mail address another patient also has, by address. isUpgrade: shown at start-up instead of the update, which
	///does not run until the addresses are corrected.</summary>
	public partial class FormPatientEmailShared:FormODBase {
		private readonly List<PatientEmailShared> _listShared;
		private readonly bool _isUpgrade;
		private readonly bool _isAdoption;
		private int _pagesPrinted;
		private bool _isHeadingPrinted;
		private int _heightHeading;

		public FormPatientEmailShared(List<PatientEmailShared> listShared,bool isUpgrade,bool isAdoption=false) {
			InitializeComponent();
			InitializeLayoutManager();
			PatientFieldView.AddToGrid(gridMain);
			Lan.F(this);
			_listShared=listShared;
			_isUpgrade=isUpgrade;
			_isAdoption=isAdoption;
		}

		///<summary>For the Reports menu. Null when it is read through the OpenPMS API (RD-8) and the user cancelled or was told why not.</summary>
		public static List<PatientEmailShared>? ReadShared() {
			if(!ReportRuns.IsByApi("PatientsSharingEmail")) {
				return PatientEmailRule.GetShared(Clinics.GetClinicNumsOfAll(Security.CurUser));
			}
			if(GroupPermissions.GetPermsForReports(Security.CurUser).Count==0) {//the report asks for the permission for any report
				MsgBox.Show("FormReportsMore","You do not have permission to run this report.");
				return null;
			}
			ReportAnswer? reportAnswer=ReportRunL.Run("PatientsSharingEmail",new OpenPmsDentalBusiness.Api.ReportRunRequest());
			if(reportAnswer==null) {
				return null;
			}
			try {
				return reportAnswer.GetTable("Patients").Rows.Select(x => new PatientEmailShared {
					GroupEmail=x.GetText("SharedEmail"),
					PatNum=x.GetNum("PatNum"),
					LName=x.GetText("LName"),
					FName=x.GetText("FName"),
					PatStatus=SetupListCalls.ToEnum<PatientStatus>(x.GetText("PatStatus"),"runReport","PatStatus"),
					Birthdate=x.GetDate("PatientBirthdate"),
					IsBirthdateHidden=reportAnswer.GetTable("Patients").GetColumn("PatientBirthdate").IsMasked && x.IsNull("PatientBirthdate"),
					Email=x.GetText("Email")
				}).ToList();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//an answer without a column, or a word that this version does not know
				ReportRunL.Tell("PatientsSharingEmail",ex);
				return null;
			}
		}

		private void FormPatientEmailShared_Load(object sender,EventArgs e) {
			int countAddresses=PatientEmailRule.Group(_listShared).Count;
			labelIntro.Text=_isAdoption ? PatientEmailSharedText.GetIntroAdoption(countAddresses,_listShared.Count) : PatientEmailSharedText.GetIntro(_isUpgrade,countAddresses,_listShared.Count);
			FillGrid();
		}

		private void FillGrid() {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"E-mail Address"),220){ IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"PatNum"),70,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Last Name"),130));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"First Name"),110));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Status"),80));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Birthdate"),80,HorizontalAlignment.Center));
			gridMain.ListGridRows.Clear();
			foreach(PatientEmailShared patientEmailShared in _listShared) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(patientEmailShared.Email);
				gridRow.Cells.Add(patientEmailShared.PatNum.ToString());
				gridRow.Cells.Add(patientEmailShared.LName);
				gridRow.Cells.Add(patientEmailShared.FName);
				gridRow.Cells.Add(Lan.g("enumPatientStatus",patientEmailShared.PatStatus.ToString()));
				if(patientEmailShared.IsBirthdateHidden) {
					gridRow.Cells.Add(Patients.GetBirthdateMask());
				}
				else {
					gridRow.Cells.Add(new GridCellPatientField(PatientFieldShown.Birthdate(patientEmailShared.PatNum,patientEmailShared.Birthdate,
						OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.PatientEmailShared)));
				}
				gridRow.Tag=patientEmailShared;
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}

		private void butExport_Click(object sender,EventArgs e) {
			gridMain.Export(gridMain.Title);
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.PatientsSharingEmail),PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangle=e.MarginBounds;
			Graphics g=e.Graphics!;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			int yPos=rectangle.Top;
			int center=rectangle.X+rectangle.Width/2;
			if(!_isHeadingPrinted) {
				string text=Lan.g(this,"Patients Sharing an E-mail Address");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height+10;
				_isHeadingPrinted=true;
				_heightHeading=yPos;
			}
			yPos=PatientFieldView.PrintPage(gridMain,() => gridMain.PrintPage(g,_pagesPrinted,rectangle,_heightHeading));
			_pagesPrinted++;
			e.HasMorePages=(yPos==-1);
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
