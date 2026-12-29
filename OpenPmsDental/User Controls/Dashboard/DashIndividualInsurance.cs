using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>This is used in both the dashboard and in ControlTreat.  We paint instead of using controls because it's snappier, but mostly because we couldn't do it any other way. Dynamic addition of controls does not play well with LayoutManager and threads.</summary>
	public partial class DashIndividualInsurance:Control,IDashWidgetField {
		private List<InsPlan> _listInsPlans;
		private List<InsSub> _listInsSubs;
		private List<PatPlan> _listPatPlans;
		private List<Benefit> _listBenefits;
		private List<ClaimProcHist> _histList;
		private Patient _pat;
		///<summary>Told with the module's data; null: worked out from the lists.</summary>
		private List<CoverageLeft> _listCoverages;
		public LayoutManagerForms LayoutManager=new LayoutManagerForms();
		private string _strPriMax="";
		private string _strPriDed="";
		private string _strPriDedRem="";
		private string _strPriUsed="";
		private string _strPriPend="";
		private string _strPriRem="";
		private string _strSecMax="";
		private string _strSecDed="";
		private string _strSecDedRem="";
		private string _strSecUsed="";
		private string _strSecPend="";
		private string _strSecRem="";

		public DashIndividualInsurance() {
			InitializeComponent();
			DoubleBuffered=true;
		}

		public void PassLayoutManager(LayoutManagerForms layoutManager){
			//this is only in dashboard.  In ControlTreat, the LayoutManager is set during layout.
			LayoutManager=layoutManager;
		}

		protected override Size DefaultSize {
			get {
				return new Size(193,160);
			}
		}

		protected override void OnPaint(PaintEventArgs e) {
			base.OnPaint(e);
			Graphics g=e.Graphics;//don't dispose
			using SolidBrush brushBack=new SolidBrush(ColorOD.Background);
			g.FillRectangle(brushBack,ClientRectangle);
			using Pen penOutline=new Pen(ColorOD.Outline);
			Rectangle rectangle=new Rectangle(0,0,Width-1,Height-1);
			GraphicsHelper.DrawRoundedRectangle(g,UiTheme.GetPen(EnumUiColor.Stroke),rectangle,4);//UI-13: the outline in Stroke (was Silver)
			//We must ignore the Font and do our own.
			float scaledFontSize=LayoutManager.ScaleFontODZoom(8.25f);
			//scaledFontSize*=0.97f;//layout manager uses .92
			//using Font fontTitle=new Font(FontFamily.GenericSansSerif,scaledFontSize);
			using Font font=new Font(FontFamily.GenericSansSerif,scaledFontSize);
			g.DrawString(Lan.g(this,"Individual Insurance"),font,Brushes.Black,4,1);
			StringFormat stringFormat;//disposed as used and at bottom
			stringFormat=new StringFormat();
			//top labels-------------------------------------------------------------------------
			stringFormat.Alignment=StringAlignment.Center;//horiz
			stringFormat.LineAlignment=StringAlignment.Far;
			rectangle=new Rectangle(LayoutManager.Scale(74),LayoutManager.Scale(16),LayoutManager.Scale(60),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Primary"),font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(16),LayoutManager.Scale(60),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Secondary"),font,Brushes.Black,rectangle,stringFormat);
			//UI-12 slice 1 (fix round 8): the row labels on one line, right-aligned on the boxes' left (70 px), drawn whole: a label wider than its
			//rectangle ("Ded Remain" at the font GDI+ measures) was wrapped and cut ("Ded Remai"); the rectangles start at the control's left edge.
			using StringFormat stringFormatLabel=new StringFormat(StringFormatFlags.NoWrap|StringFormatFlags.NoClip);
			stringFormatLabel.Alignment=StringAlignment.Far;
			stringFormatLabel.LineAlignment=StringAlignment.Center;
			//row 1-----------------------------------------------------------------------
			stringFormat?.Dispose();
			stringFormat=new StringFormat();
			stringFormat.Alignment=StringAlignment.Far;
			stringFormat.LineAlignment=StringAlignment.Center;
			rectangle=new Rectangle(0,LayoutManager.Scale(37),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"AnnualMax"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(36),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriMax,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(36),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecMax,font,Brushes.Black,rectangle,stringFormat);
			//row 2-------------------------------------------------------------------------
			rectangle=new Rectangle(0,LayoutManager.Scale(57),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Deductible"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(56),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriDed,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(56),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecDed,font,Brushes.Black,rectangle,stringFormat);
			//row 3-------------------------------------------------------------------------
			rectangle=new Rectangle(0,LayoutManager.Scale(77),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Ded Remain"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(76),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriDedRem,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(76),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecDedRem,font,Brushes.Black,rectangle,stringFormat);
			//row 4-------------------------------------------------------------------------
			rectangle=new Rectangle(0,LayoutManager.Scale(97),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Ins Used"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(96),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriUsed,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(96),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecUsed,font,Brushes.Black,rectangle,stringFormat);
			//row 5-------------------------------------------------------------------------
			rectangle=new Rectangle(0,LayoutManager.Scale(117),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Pending"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(116),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriPend,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(116),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecPend,font,Brushes.Black,rectangle,stringFormat);
			//row 6-------------------------------------------------------------------------
			rectangle=new Rectangle(0,LayoutManager.Scale(137),LayoutManager.Scale(70),LayoutManager.Scale(15));
			g.DrawString(Lan.g(this,"Remain"),font,Brushes.Black,rectangle,stringFormatLabel);
			rectangle=new Rectangle(LayoutManager.Scale(73),LayoutManager.Scale(136),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strPriRem,font,Brushes.Black,rectangle,stringFormat);
			rectangle=new Rectangle(LayoutManager.Scale(131),LayoutManager.Scale(136),LayoutManager.Scale(58),LayoutManager.Scale(18));
			g.FillRectangle(Brushes.White,rectangle);
			g.DrawRectangle(penOutline,rectangle);
			g.DrawString(_strSecRem,font,Brushes.Black,rectangle,stringFormat);
			stringFormat?.Dispose();
		}

		public string GetPriMax() {
			return _strPriMax;
		}

		public string GetPriDed() {
			return _strPriDed;
		}

		public string GetPriDedRem() {
			return _strPriDedRem;
		}

		public string GetPriUsed() {
			return _strPriUsed;
		}

		public string GetPriPend() {
			return _strPriPend;
		}

		public string GetPriRem() {
			return _strPriRem;
		}

		public string GetSecMax() {
			return _strSecMax;
		}

		public string GetSecDed() {
			return _strSecDed;
		}

		public string GetSecDedRem() {
			return _strSecDedRem;
		}

		public string GetSecUsed() {
			return _strSecUsed;
		}

		public string GetSecPend() {
			return _strSecPend;
		}

		public string GetSecRem() {
			return _strSecRem;
		}

		public void SetData(PatientDashboardDataEventArgs data,SheetField sheetField) {
			if(data.Pat!=null && data.ListCoverages!=null) {
				_pat=data.Pat;
				_listCoverages=data.ListCoverages;
				return;
			}
			if(!IsNecessaryDataAvailable(data)) {
				return;
			}
			ExtractData(data);
		}

		private bool IsNecessaryDataAvailable(PatientDashboardDataEventArgs data) {
			if(data.Pat==null || data.ListInsPlans==null || data.ListInsSubs==null || data.ListPatPlans==null || data.ListBenefits==null) {
				return false;
			}
			return true;
		}

		private void ExtractData(PatientDashboardDataEventArgs data) {
			_listCoverages=null;
			_listInsPlans=data.ListInsPlans;
			_listInsSubs=data.ListInsSubs;
			_listPatPlans=data.ListPatPlans;
			_listBenefits=data.ListBenefits;
			_pat=data.Pat;
			_histList=data.HistList??ClaimProcs.GetHistList(_pat.PatNum,_listBenefits,_listPatPlans,_listInsPlans,DateTime.Today,_listInsSubs);
		}

		public void RefreshData(Patient pat,SheetField sheetField) {
			_listCoverages=null;
			_listInsPlans=new List<InsPlan>();
			_listInsSubs=new List<InsSub>();
			_listPatPlans=new List<PatPlan>();
			_listBenefits=new List<Benefit>();
			_histList=new List<ClaimProcHist>();
			_pat=pat;
			if(_pat==null) {
				return;
			}
			_listPatPlans=PatPlans.Refresh(_pat.PatNum);
			_listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(_pat.PatNum));
			_listInsPlans=InsPlans.RefreshForSubList(_listInsSubs);
			_listBenefits=Benefits.Refresh(_listPatPlans,_listInsSubs);
			_histList=ClaimProcs.GetHistList(_pat.PatNum,_listBenefits,_listPatPlans,_listInsPlans,DateTime.Today,_listInsSubs);
		}

		public void RefreshView() {
			if(_listCoverages!=null) {
				ShowCoverages(_listCoverages);
				return;
			}
			RefreshInsurance(_pat,_listInsPlans,_listInsSubs,_listPatPlans,_listBenefits,_histList);
		}

		public void RefreshInsurance(Patient pat,List<InsPlan> listInsPlans,List<InsSub> listInsSubs,List<PatPlan> listPatPlans,List<Benefit> listBenefits,List<ClaimProcHist> histList,DateTime dateAsOf=default)
		{
			if(pat==null) {
				ShowCoverages(new List<CoverageLeft>());
				return;
			}
			ShowCoverages(BenefitsLeft.GetCoverages(pat,listPatPlans,listInsSubs,listInsPlans,listBenefits,histList,dateAsOf.Year<1880 ? DateTime.Today : dateAsOf));
		}

		///<summary>The first and the second coverage; what is missing stays empty.</summary>
		public void ShowCoverages(List<CoverageLeft> listCoverages) {
			CoverageLeft coveragePri=listCoverages.Count>0 ? listCoverages[0] : null;
			CoverageLeft coverageSec=listCoverages.Count>1 ? listCoverages[1] : null;
			_strPriMax=ToText(coveragePri?.AnnualMax);
			_strPriDed=ToText(coveragePri?.Deductible);
			_strPriDedRem=ToText(coveragePri?.DeductibleRemaining);
			_strPriUsed=ToText(coveragePri?.Used);
			_strPriPend=ToText(coveragePri?.Pending);
			_strPriRem=ToText(coveragePri?.Remaining);
			_strSecMax=ToText(coverageSec?.AnnualMax);
			_strSecDed=ToText(coverageSec?.Deductible);
			_strSecDedRem=ToText(coverageSec?.DeductibleRemaining);
			_strSecUsed=ToText(coverageSec?.Used);
			_strSecPend=ToText(coverageSec?.Pending);
			_strSecRem=ToText(coverageSec?.Remaining);
			Invalidate();
		}

		internal static string ToText(double? amount) {
			return amount==null ? "" : amount.Value.ToStringNetFx("F");
		}
	}
}
