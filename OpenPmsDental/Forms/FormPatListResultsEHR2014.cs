using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDental.UI;
using System.Drawing.Printing;

namespace OpenPmsDental {
	public partial class FormPatListResultsEHR2014:FormODBase {
		private List<EhrPatListElement2014> _listEhrPatListElement2014s;
		private EhrPatientList _ehrPatientList;
		private DataTable _table;
		private bool _isHeadingPrinted;
		private int _pagesPrinted;

		public FormPatListResultsEHR2014(List<EhrPatListElement2014> listEhrPatListElement2014s) {
			InitializeComponent();
			InitializeLayoutManager();
			PatientFieldView.AddToGrid(gridMain);
			_listEhrPatListElement2014s=listEhrPatListElement2014s;
		}

		private void FormPatListResults_Load(object sender,EventArgs e) {
			if(PrefC.GetString(PrefName.SoftwareName)!="") {
				this.Text+=" - "+PrefC.GetString(PrefName.SoftwareName);
			}
			if(!TryReadList()) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			EhrMeasureEvent ehrMeasureEvent=new EhrMeasureEvent();
			ehrMeasureEvent.DateTEvent=DateTime.Now;
			ehrMeasureEvent.EventType=EhrMeasureEventType.PatientList;
			ClinicalL.TrySave(() => EhrMeasureEvents.Insert(ehrMeasureEvent));
			FillGrid();
		}

		///<summary>READS-EHR, part 7: from the database, or as a report of the OpenPMS API. False when the user cancelled or was told why there is no list.</summary>
		private bool TryReadList() {
			if(!ReportRuns.IsByApi(EhrPatientList.REPORT)) {
				_ehrPatientList=EhrPatientList.FromDatabase(_listEhrPatListElement2014s);
				return true;
			}
			string problem=EhrPatientList.GetProblem(_listEhrPatListElement2014s);
			if(problem!="") {
				MessageBox.Show(problem);
				return false;
			}
			if(EhrPatientList.IsPeriodEmpty(_listEhrPatListElement2014s)) {
				_ehrPatientList=EhrPatientList.MakeEmpty();
				return true;
			}
			ReportAnswer reportAnswer=ReportRunL.Run(EhrPatientList.REPORT,EhrPatientList.MakeRequest(_listEhrPatListElement2014s));
			if(reportAnswer==null) {
				return false;
			}
			try {
				_ehrPatientList=EhrPatientList.FromAnswer(reportAnswer,_listEhrPatListElement2014s);
				return true;
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//an answer without a column
				ReportRunL.Tell(EhrPatientList.REPORT,ex);
				return false;
			}
		}

		///<summary>"" for a problem, a medication or an allergy without a day.</summary>
		private static string GetDateShown(object value) {
			return value is DateTime date ? (date.Year<1880 ? "" : date.ToShortDateString()) : value.ToString();
		}

		private void FillGrid() {
			_table=_ehrPatientList.Table;
			int colWidth=0;
			Graphics g=CreateGraphics();
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn("PatNum",60,HorizontalAlignment.Center);
			col.SortingStrategy=GridSortingStrategy.AmountParse;
			gridMain.Columns.Add(col);
			col=new GridColumn("Full Name",200);
			col.SortingStrategy=GridSortingStrategy.StringCompare;
			gridMain.Columns.Add(col);
			for(int i=0;i<_listEhrPatListElement2014s.Count;i++) {
				switch(_listEhrPatListElement2014s[i].Restriction) {
					case EhrRestrictionType.Birthdate:
						col=new GridColumn("Birthdate",80,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.DateParse;
						gridMain.Columns.Add(col);
						col=new GridColumn("Age",80,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.AmountParse;
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.Gender:
						col=new GridColumn("Gender",80,HorizontalAlignment.Center);
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.LabResult:
						colWidth=System.Convert.ToInt32(g.MeasureString("Lab Value: "+_listEhrPatListElement2014s[i].CompareString,this.Font).Width);
						colWidth=colWidth+(colWidth/10);//Add 10%
						col=new GridColumn("Lab Value: "+_listEhrPatListElement2014s[i].CompareString,colWidth,HorizontalAlignment.Center);
						col.SortingStrategy=_listEhrPatListElement2014s[i].LabValueType==EhrLaboratories.HL70125.NM ? GridSortingStrategy.AmountParse : GridSortingStrategy.StringCompare;
						gridMain.Columns.Add(col);
						colWidth=System.Convert.ToInt32(g.MeasureString("Lab Date: "+_listEhrPatListElement2014s[i].CompareString,this.Font).Width);
						colWidth=colWidth+(colWidth/10);//Add 10%
						col=new GridColumn("Lab Date: "+_listEhrPatListElement2014s[i].CompareString,colWidth,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.DateParse;
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.Medication:
						colWidth=System.Convert.ToInt32(g.MeasureString("Prescription Date: "+_listEhrPatListElement2014s[i].CompareString,this.Font).Width);
						colWidth=colWidth+(colWidth/10);//Add 10%
						col=new GridColumn("Prescription Date: "+_listEhrPatListElement2014s[i].CompareString,colWidth,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.DateParse;
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.Problem:
						colWidth=System.Convert.ToInt32(g.MeasureString("Date Diagnosed: "+DiseaseDefs.GetNameByCode(_listEhrPatListElement2014s[i].CompareString),this.Font).Width);
						colWidth=colWidth+(colWidth/10);//Add 10%
						col=new GridColumn("Date Diagnosed: "+DiseaseDefs.GetNameByCode(_listEhrPatListElement2014s[i].CompareString),colWidth,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.DateParse;
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.Allergy:
						colWidth=System.Convert.ToInt32(g.MeasureString("Date Alergic Reaction: "+_listEhrPatListElement2014s[i].CompareString,this.Font).Width);
						colWidth=colWidth+(colWidth/10);//Add 10%
						col=new GridColumn("Date Alergic Reaction: "+_listEhrPatListElement2014s[i].CompareString,colWidth,HorizontalAlignment.Center);
						col.SortingStrategy=GridSortingStrategy.DateParse;
						gridMain.Columns.Add(col);
						break;
					case EhrRestrictionType.CommPref:
						col=new GridColumn("Communication Preference",180,HorizontalAlignment.Center);
						gridMain.Columns.Add(col);
						break;
				}
			}
				//  colWidth=System.Convert.ToInt32(g.MeasureString(elementList[i].CompareString,this.Font).Width);
				//  colWidth=colWidth+(colWidth/10);//Add 10%
				//  if(colWidth<90) {
				//    colWidth=90;//Minimum of 90 width.
				//  }
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<_table.Rows.Count;i++) {
				row=new GridRow();
				row.Cells.Add(_table.Rows[i]["PatNum"].ToString());
				row.Cells.Add(_table.Rows[i]["LName"].ToString()+", "+_table.Rows[i]["FName"].ToString());
				//Add 3 to j to compensate for PatNum, LName and FName.
				int k=0;//added to j to iterate through the table columns as j itterates through the elementList 
				for(int j=0;j<_listEhrPatListElement2014s.Count;j++){//sometimes one element might pull two columns, Lab Results for instance.//<elementList.Count;j++) {
					switch(_listEhrPatListElement2014s[j].Restriction) {
						case EhrRestrictionType.Medication:
						case EhrRestrictionType.Problem:
						case EhrRestrictionType.Allergy:
							row.Cells.Add(GetDateShown(_table.Rows[i][j+k+3]));
							break;
						case EhrRestrictionType.Birthdate:
							row.Cells.Add(new GridCellPatientField(_ehrPatientList.IsBirthdateLeftOut
								? PatientFieldShown.BirthdateLeftOut(PIn.Long(_table.Rows[i]["PatNum"].ToString()),OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.EhrPatientList)
								: PatientFieldShown.Birthdate(PIn.Long(_table.Rows[i]["PatNum"].ToString()),PIn.Date(_table.Rows[i][j+k+3].ToString()),
									OpenPmsDentalBusiness.Api.PatientsArea.PatientImports.FieldViewPlace.EhrPatientList)));
							row.Cells.Add(_table.Rows[i][j+k+4].ToString());//age
							k++;//to keep the count correct.
							break;
						case EhrRestrictionType.LabResult:
							row.Cells.Add(_table.Rows[i][j+k+3].ToString());//obsVal
							row.Cells.Add(_table.Rows[i][j+k+4].ToString().Replace(" 12:00:00 AM",""));//safely remove irrelevant time entries.//date
							k++;//to keep the count correct.
							break;
						case EhrRestrictionType.Gender:
							switch(_table.Rows[i][j+k+3].ToString()) {
								case "0"://Male
									row.Cells.Add("Male");
									break;
								case "1"://Female
									row.Cells.Add("Female");
									break;
								case "2"://Unknown
								default:
									row.Cells.Add("Unknown");
									break;
							}
							break;
						case EhrRestrictionType.CommPref:
							switch(_table.Rows[i][j+k+3].ToString()) {
								case "0"://None
									row.Cells.Add("None");
									break;
								case "1"://DoNotCall
									row.Cells.Add("Do Not Call");
									break;
								case "2"://HmPhone
									row.Cells.Add("Home Phone");
									break;
								case "3"://WkPhone
									row.Cells.Add("Work Phone");
									break;
								case "4"://WirelessPh
									row.Cells.Add("Wireless Phone");
									break;
								case "5"://Email
									row.Cells.Add("Email");
									break;
								case "6"://SeeNotes
									row.Cells.Add("See Notes");
									break;
								case "7"://Mail
									row.Cells.Add("Mail");
									break;
								case "8"://TextMessage		
									row.Cells.Add("TextMessage");
									break;
							}
							break;
					}
				}
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			g.Dispose();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.EhrPatientList2014));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text="Patient List";
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				//Subheading required by some states for EHR reporting.  Shows software name, date the report was generated, and which provider is logged in at time of report.
				string providerName="";
				if(Security.CurUser.ProvNum != 0) {
					providerName=Providers.GetProv(Security.CurUser.ProvNum).GetLongDesc(); //Used GetLongDesc to match the EHR measures printout.  In the future we may want to enhance to use Formal Name and NPI
				}
				text=providerName;
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text=PrefC.GetString(PrefName.SoftwareName);
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				text=DateTime.Now.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontSubHeading).Height;
				_isHeadingPrinted=true;
				//headingPrintH=yPos;
			}
			#endregion
			int yPosTop=yPos;
			yPos=PatientFieldView.PrintPage(gridMain,() => gridMain.PrintPage(g,_pagesPrinted,bounds,yPosTop));
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
			g.Dispose();
		}

	}
}