using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.Api.ReportsArea;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using PracticeClock=OpenPmsDentalBusiness.Api.PracticeClock;
using ProcedureReferred=OpenPmsDentalBusiness.Api.ProcedureReferred;

namespace OpenPmsDental {
	public partial class FormReferralProcTrack:FormODBase {
		private DataTable _tableReferrals;
		private List<RefAttach> _listRefAttaches;
		private DateTime _dateFrom;
		private DateTime _dateTo;
		private int _pagesPrinted;
		private bool _isHeadPrinted;
		private int _heightHeadingPrint;
		///<summary>The OpenPMS API has entered in the Audit Trail that the window was opened.</summary>
		public bool IsOpeningTold { get; private set; }

		public FormReferralProcTrack() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private void FormReferralProcTrack_Load(object sender,EventArgs e) {
			_dateFrom=DateTime.Now.AddMonths(-1);
			textDateFrom.Text=_dateFrom.ToShortDateString();
			_dateTo=DateTime.Now;
			textDateTo.Text=_dateTo.ToShortDateString();
			FillGrid();
		}

		private void FillGrid() {
			if(!textDateTo.IsValid() || !textDateFrom.IsValid()) {//Test To and From dates
				MsgBox.Show(this,"Please enter valid To and From dates.");
				return;
			}
			_dateFrom=PIn.Date(textDateFrom.Text);
			_dateTo=PIn.Date(textDateTo.Text);
			if(_dateTo<_dateFrom) {
				MsgBox.Show(this,"Date To cannot be before Date From.");
				return;
			}
			List<ProcedureReferred> listProceduresReferred=null;//null: read from the database
			if(ReportLists.IsByApi("ReferredProcTracking")) {
				bool isOpening=!IsOpeningTold && ReportOpenings.IsTold(OpenPmsDentalBusiness.Api.ApiOperations.ListProceduresReferred);
				listProceduresReferred=ReportRunL.Read("ReferredProcTracking",x => ReportLists.GetProceduresReferred(_dateFrom,_dateTo,checkComplete.Checked,x,isOpening));
				if(listProceduresReferred==null) {
					return;//cancelled, or the user was told; the list stays
				}
				IsOpeningTold|=isOpening;
				try {
					_listRefAttaches=listProceduresReferred.ConvertAll(x => ToRefAttach(x));
				}
				catch(ApiException ex) {//a word that this version does not know
					ReportRunL.Tell("ReferredProcTracking",ex);
					return;
				}
			}
			else {
				List<long> listClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);
				_listRefAttaches=RefAttaches.RefreshForReferralProcTrack(_dateFrom,_dateTo,checkComplete.Checked,listClinicNums);
				_tableReferrals=Procedures.GetReferred(_dateFrom,_dateTo,checkComplete.Checked,listClinicNums);
			}
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn(Lan.g(this,"Patient"),124);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Referred To"),125);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Description"),125);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Note"),125);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Date Referred"),87);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Date Done"),86);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Status"),84);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			if(listProceduresReferred!=null) {
				for(int i=0;i<listProceduresReferred.Count;i++) {
					ProcedureReferred procedureReferred=listProceduresReferred[i];
					Patient patient=new Patient { LName=procedureReferred.LName,FName=procedureReferred.FName,MiddleI=procedureReferred.MiddleI,Preferred=procedureReferred.Preferred };
					gridMain.ListGridRows.Add(MakeRow(patient.GetNameLF(),procedureReferred.ReferralLName,procedureReferred.ReferralFName,procedureReferred.ReferralMName,procedureReferred.CodeNum,_listRefAttaches[i]));
				}
			}
			else {
				for(int i=0;i<_tableReferrals.Rows.Count;i++) {
					DataRow dataRow=_tableReferrals.Rows[i];
					RefAttach refAttach=new RefAttach { Note=dataRow["Note"].ToString(),RefDate=PIn.Date(dataRow["RefDate"].ToString()),DateProcComplete=PIn.Date(dataRow["DateProcComplete"].ToString()),
						RefToStatus=(ReferralToStatus)PIn.Int(dataRow["RefToStatus"].ToString()) };
					gridMain.ListGridRows.Add(MakeRow(Patients.GetPat(PIn.Long(dataRow["PatNum"].ToString())).GetNameLF(),dataRow["LName"].ToString(),dataRow["FName"].ToString(),dataRow["MName"].ToString(),
						PIn.Long(dataRow["CodeNum"].ToString()),refAttach));
				}
			}
			gridMain.EndUpdate();
		}

		private static GridRow MakeRow(string patientName,string lNameReferral,string fNameReferral,string mNameReferral,long codeNum,RefAttach refAttach) {
			GridRow row=new GridRow();
			row.Cells.Add(patientName);
			row.Cells.Add(lNameReferral+", "+fNameReferral+" "+mNameReferral);
			row.Cells.Add(ProcedureCodes.GetLaymanTerm(codeNum));
			row.Cells.Add(refAttach.Note);
			row.Cells.Add(refAttach.RefDate.Year<1880 ? "" : refAttach.RefDate.ToShortDateString());
			row.Cells.Add(refAttach.DateProcComplete.Year<1880 ? "" : refAttach.DateProcComplete.ToShortDateString());
			row.Cells.Add(refAttach.RefToStatus==ReferralToStatus.None ? "" : refAttach.RefToStatus.ToString());
			return row;
		}

		///<summary>RD-8: the whole row, for the window that a double-click opens.</summary>
		private static RefAttach ToRefAttach(ProcedureReferred procedureReferred) {
			return new RefAttach {
				RefAttachNum=procedureReferred.RefAttachNum??0,
				ReferralNum=procedureReferred.ReferralNum??0,
				PatNum=procedureReferred.PatNum??0,
				ItemOrder=procedureReferred.ItemOrder??0,
				RefDate=procedureReferred.RefDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				RefType=SetupListCalls.ToEnum<ReferralType>(procedureReferred.RefType,"listProceduresReferred","RefType"),
				RefToStatus=SetupListCalls.ToEnum<ReferralToStatus>(procedureReferred.RefToStatus,"listProceduresReferred","RefToStatus"),
				Note=procedureReferred.Note??"",
				IsTransitionOfCare=procedureReferred.IsTransitionOfCare??false,
				ProcNum=procedureReferred.ProcNum??0,
				DateProcComplete=procedureReferred.DateProcComplete?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,
				ProvNum=procedureReferred.ProvNum??0,
				DateTStamp=PracticeClock.FromApi(procedureReferred.DateTStamp)
			};
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			FrmRefAttachEdit frmRefAttachEdit=new FrmRefAttachEdit();
			RefAttach refAttach=_listRefAttaches[e.Row].Copy();
			frmRefAttachEdit.RefAttachCur=refAttach;
			frmRefAttachEdit.ShowDialog();
			FillGrid();
			//reselect
			for(int i=0;i<_listRefAttaches.Count;i++){
				if(_listRefAttaches[i].RefAttachNum==refAttach.RefAttachNum) {
					gridMain.SetSelected(i,true);
				}
			}
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void checkComplete_Click(object sender,EventArgs e) {
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			_pagesPrinted=0;
			_isHeadPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.ReferredProcedures));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			Graphics g=e.Graphics;
			string text;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_isHeadPrinted) {
				text=Lan.g(this,"Referred Procedure Tracking");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				if(checkComplete.Checked) {
					text="Including Incomplete Procedures";
				}
				else {
					text="Including Only Complete Procedures";
				}
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				text="From "+_dateFrom.ToShortDateString()+" to "+_dateTo.ToShortDateString();
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangleBounds,_heightHeadingPrint);
			_pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
				text="Total Referrals: "+_listRefAttaches.Count;
				g.DrawString(text,fontSubHeading,Brushes.Black,center+gridMain.Width/2-g.MeasureString(text,fontSubHeading).Width-10,yPos);
			}
			g.Dispose();
		}

	}
}