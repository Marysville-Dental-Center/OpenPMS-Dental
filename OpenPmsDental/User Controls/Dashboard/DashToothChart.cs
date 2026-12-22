using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using System.Drawing.Drawing2D;
using CodeBase;

namespace OpenPmsDental {
	public partial class DashToothChart:PictureBox,IDashWidgetField {
		///<summary>Disposed</summary>
		private Image _imgToothChart;
		private SheetField _sheetField;
		public LayoutManagerForms LayoutManager;

		public DashToothChart() {
			InitializeComponent();
		}

		public void PassLayoutManager(LayoutManagerForms layoutManager){
			LayoutManager=layoutManager;
		}

		public void SetData(PatientDashboardDataEventArgs data,SheetField sheetField) {
			if(!IsNecessaryDataAvailable(data)) {
				return;
			}
			_imgToothChart?.Dispose();
			if(data.ImageToothChart==null) {//Check for this first, since it will be quicker than creating an image from the active treatment plan.
				_imgToothChart=null;
			}
			else{
				_imgToothChart=(Image)data.ImageToothChart.Clone();
			}
		}

		///<summary>The Chart module's picture that the WPF chart made in the background after a refill (TC-3b), set by the dashboard's refresh thread
		///when it arrives (UserControlDashboard, ToothChartDashboardWait): the picture SetData takes from ImageToothChart with the other engines, kept
		///as a copy in the same way. RefreshView then draws it.</summary>
		public void SetImageToothChart(Image image) {
			if(image==null) {
				return;
			}
			_imgToothChart?.Dispose();
			_imgToothChart=(Image)image.Clone();
		}

		///<summary>On the dashboard's refresh thread, just before the Chart module's picture made in the background is set (TC-3b): gives a copy to
		///every tooth chart field of the widget, unless the current patient (patNumCur) is no longer the picture's (the refresh that the patient change
		///started runs next and shows the new patient's chart). True when a field took it.</summary>
		public static bool SetImageInWidget(Control controlWidget,long patNum,long patNumCur,Image image) {
			if(patNum!=patNumCur || image==null) {
				return false;
			}
			List<DashToothChart> listDashToothCharts=UIHelper.GetAllControls(controlWidget).OfType<DashToothChart>().ToList();
			for(int i=0;i<listDashToothCharts.Count;i++) {
				listDashToothCharts[i].SetImageToothChart(image);
			}
			return listDashToothCharts.Count>0;
		}

		private bool IsNecessaryDataAvailable(PatientDashboardDataEventArgs data) {
			if(data.Pat==null || data.ImageToothChart==null) {
				return false;
			}
			return true;
		}

		//private Image ExtractToothChart(PatientDashboardDataEventArgs data) {
		//	if(data.ImageToothChart!=null) {//Check for this first, since it will be quicker than creating an image from the active treatment plan.
		//		return (Image)data.ImageToothChart.Clone();
		//	}
		//	return null;
		//}

		public void RefreshData(Patient pat,SheetField sheetField) {
			long patNum=pat?.PatNum??0;
			_sheetField=sheetField;
			TreatPlan treatPlan=TreatPlans.GetActiveForPat(patNum);
			List<Appointment> listAppts=Appointments.GetTodaysApptsForPat(patNum);
			_imgToothChart?.Dispose();
			_imgToothChart=GetToothChart(pat,treatPlan,listAppts:listAppts);
		}

		private Image GetToothChart(Patient pat,TreatPlan treatPlan,List<Procedure> listProcs=null,List<Appointment> listAppts=null) {
			long patNum=pat?.PatNum??0;
			if(treatPlan!=null && treatPlan.ListProcTPs.IsNullOrEmpty()) {
				listProcs=listProcs??Procedures.Refresh(patNum);
				treatPlan.ListProcTPs=GetTreatProcTPs(listProcs);
			}
			List<Procedure> listProcsFiltered=OpenPmsDentalBusiness.SheetPrinting.FilterProceduresForToothChart(listProcs,treatPlan,true);
			return SheetPrinting.GetToothChartHelper(patNum,true,treatPlan,listProcsFiltered,isInPatientDashboard:true,pat,listAppts);
		}

		///<summary>Returns a list of limited versions of ProcTP corresponding to the Procedures in listProcs.  Intended to mimic the logic in 
		///ContrTreat.LoadActiveTP, on a limited data basis in order to extract the necessary data to create a ToothChart.</summary>
		private List<ProcTP> GetTreatProcTPs(List<Procedure> listProcsAll) {
			List<Procedure> listProcs=Procedures.SortListByTreatPlanPriority(listProcsAll.FindAll(x => x.ProcStatus==ProcStat.TP),PrefC.IsTreatPlanSortByTooth);
			List<ProcTP> listProcTPs=new List<ProcTP>();
			foreach(Procedure proc in listProcs) {
				ProcTP procTP=new ProcTP();
				procTP.ProcNumOrig=proc.ProcNum;
				procTP.ToothNumTP=Tooth.Display(proc.ToothNum);
				procTP.ProcCode=ProcedureCodes.GetStringProcCode(proc.CodeNum);
				if(ProcedureCodes.GetProcCode(proc.CodeNum).TreatArea==TreatmentArea.Surf) {
					procTP.Surf=ProcLingualClassVs.SurfToDisplay(proc);//LINGUAL-V: L5 and B5
				}
				else {
					procTP.Surf=proc.Surf;//for UR, L, etc.
				}
				listProcTPs.Add(procTP);
			}
			return listProcTPs;
		}

		public void RefreshView() {
			if(_imgToothChart is null) {
				return;
			}
			Image img=new Bitmap(Width,Height);
			using Graphics g = Graphics.FromImage(img);
			g.SmoothingMode=SmoothingMode.HighQuality;
			OpenPmsDentalBusiness.SheetPrinting.DrawScaledImage(0,0,Width,Height,g,null,_imgToothChart);
			Image?.Dispose();
			Image=img;
		}
	}
}
