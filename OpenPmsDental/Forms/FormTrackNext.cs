using System;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDental.UI;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental{
	/// <summary>The Next appoinment tracking tool.</summary>
	public partial class FormTrackNext : FormODBase {
		private List<Appointment> _listAppointmentsPlanned;
		private int _pagesPrinted;
		private bool _isHeadingPrinted;
		private int _headingPrintH;
		private List<Provider> _listProviders;
		private List<Site> _listSites;
		///<summary>READS-APPT: null while the list is read from the database.</summary>
		private ApiListWindow<List<AppointmentWorklistItem>> _apiList;
		///<summary>With the list from the API, whose answer has them.</summary>
		private Dictionary<long,string> _dictPatNames=new Dictionary<long,string>();

		///<summary>PatientGoTo must be set before calling Show() or ShowDialog().</summary>
		public FormTrackNext(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the row's menu offers a Call item for each of the patient's numbers (owner, 2026-11-30: all numbers).
			ClickToCall.AddToGrid(gridMain,x => _listAppointmentsPlanned!=null && x>=0 && x<_listAppointmentsPlanned.Count
				? ClickToCall.GetPatientTargets(_listAppointmentsPlanned[x].PatNum) : null);
			Lan.F(this);
		}

		private void FormTrackNext_Load(object sender, System.EventArgs e) {
			Cursor=Cursors.WaitCursor;
			comboOrder.Items.Add(Lan.g(this,"Status"));
			comboOrder.Items.Add(Lan.g(this,"Alphabetical"));
			comboOrder.Items.Add(Lan.g(this,"Date"));
			comboOrder.SelectedIndex=0;
			comboProv.Items.Add(Lan.g(this,"All"));
			comboProv.SelectedIndex=0;
			_listProviders=Providers.GetDeepCopy(true);
			for(int i=0;i<_listProviders.Count;i++) {
				comboProv.Items.Add(_listProviders[i].GetLongDesc());
			}
			if(PrefC.GetBool(PrefName.EasyHidePublicHealth)){
				comboSite.Visible=false;
				labelSite.Visible=false;
			}
			else{
				comboSite.Items.Add(Lan.g(this,"All"));
				comboSite.SelectedIndex=0;
				_listSites=Sites.GetDeepCopy();
				for(int i=0;i<_listSites.Count;i++) {
					comboSite.Items.Add(_listSites[i].Description);
				}
			}
			if(PrefC.GetBool(PrefName.EnterpriseApptList)){
				comboClinic.SetWithoutAll();
			}
			LayoutMenu();
			SchedulingReleases_MakeFilter();//SREL-1: Released, with an API address
			InitDateRange();
			RefreshAptList();
			Cursor=Cursors.Default;
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",setupToolStripMenuItem_Click));
			menuMain.EndUpdate();
		}

		///<summary>There is a bug in ODProgress.cs that forces windows that use a progress bar on load to go behind other applications. 
		///This is a temporary workaround until we decide how to address the issue.</summary>
		private void FormTrackNext_Shown(object sender,EventArgs e) {
			FillGrid();
		}

		private void InitDateRange() {
			int dayCount=PrefC.GetInt(PrefName.PlannedApptDaysPast);
			if(dayCount==-1) {
				dateRangePicker.SetDateTimeFrom(DateTime.MinValue);
			}
			else {
				dateRangePicker.SetDateTimeFrom(DateTime.Today.AddDays(-dayCount));
			}
			dayCount=PrefC.GetInt(PrefName.PlannedApptDaysFuture);
			if(dayCount==-1) {
				dateRangePicker.SetDateTimeTo(DateTime.MinValue);
			}
			else {
				dateRangePicker.SetDateTimeTo(DateTime.Today.AddDays(dayCount));
			}
		}

		private void setupToolStripMenuItem_Click(object sender,EventArgs e) {
			using FormTrackNextSetup formTrackNextSetup=new FormTrackNextSetup();
			if(formTrackNextSetup.ShowDialog()==DialogResult.OK) {
				InitDateRange();
			}
		}

		private void menuRight_click(object sender,System.EventArgs e) {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			switch(menuRightClick.Items.IndexOf((ToolStripMenuItem)sender)) {
				case 0:
					SelectPatient_Click();
					break;
				case 1:
					SeeChart_Click();
					break;
				case 2:
					SendPinboard_Click();
					break;
			}
		}

		///<summary>The grid's columns (SREL-1: the Notes column gives the release while Released is ticked). The grid is in BeginUpdate.</summary>
		private void FillGridColumns() {
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g(this,"Patient"),140);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Date"),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Status"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Prov"),50);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g(this,"Procedures"),150);
			gridMain.Columns.Add(col);
			col=new GridColumn(SchedulingReleases_GetHeading(),195);//SREL-1: the release while Released is ticked
			gridMain.Columns.Add(col);
		}

		private void FillGrid(){
			gridMain.BeginUpdate();
			FillGridColumns();
			gridMain.ListGridRows.Clear();
			if(ApiListWindow.IsReadThroughApi) {
				FillGridRows(_dictPatNames);
				return;
			}
			List<Patient> listPatients=null;
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => {
				listPatients=Patients.GetLimForPats(_listAppointmentsPlanned.Select(x => x.PatNum).ToList());
				};
			progressOD.ShowDialog();
			//Cancelled (S3a-1c): the patients were not read (listPatients is null). The grid stays empty; Refresh fills it again.
			if(progressOD.IsCancelled) {
				gridMain.EndUpdate();
				return;
			}
			FillGridRows(listPatients.GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().GetNameLF()));
		}

		///<summary>The grid is in BeginUpdate, without rows.</summary>
		private void FillGridRows(Dictionary<long,string> dictPatNames) {
			GridRow row;
			for(int i = 0;i<_listAppointmentsPlanned.Count;i++) {
				row=new GridRow();
				row.Cells.Add(dictPatNames.TryGetValue(_listAppointmentsPlanned[i].PatNum,out string patName) ? patName : Lan.g(this,"UNKNOWN"));
				if(_listAppointmentsPlanned[i].AptDateTime.Year<1880){
					row.Cells.Add("");
				}
				else{
					row.Cells.Add(_listAppointmentsPlanned[i].AptDateTime.ToShortDateString());
				}
				row.Cells.Add(Defs.GetName(DefCat.RecallUnschedStatus,_listAppointmentsPlanned[i].UnschedStatus));
				if(_listAppointmentsPlanned[i].IsHygiene) {
					Provider provHyg=Providers.GetFirstOrDefault(x => x.ProvNum==_listAppointmentsPlanned[i].ProvHyg);
					row.Cells.Add(provHyg==null?Lan.g(this,"INVALID"):provHyg.Abbr);
				}
				else {
					Provider prov=Providers.GetFirstOrDefault(x => x.ProvNum==_listAppointmentsPlanned[i].ProvNum);
					row.Cells.Add(prov==null?Lan.g(this,"INVALID"):prov.Abbr);
				}
				row.Cells.Add(_listAppointmentsPlanned[i].ProcDescript);
				row.Cells.Add(SchedulingReleases_GetText(_listAppointmentsPlanned[i]));
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void RefreshAptList() {
			string order="";
			switch(comboOrder.SelectedIndex) {
				case 0:
					order="status";
					break;
				case 1:
					order="alph";
					break;
				case 2:
					order="date";
					break;
			}
			long provNum=0;
			if(comboProv.SelectedIndex!=0) {
				provNum=_listProviders[comboProv.SelectedIndex-1].ProvNum;
			}
			long siteNum=0;
			if(!PrefC.GetBool(PrefName.EasyHidePublicHealth) && comboSite.SelectedIndex!=0) {
				siteNum=_listSites[comboSite.SelectedIndex-1].SiteNum;
			}
			if(ApiListWindow.IsReadThroughApi) {
				AskList(order,provNum,siteNum);
				return;
			}
			List<long> listClinicNums=comboClinic.ListClinicNumsLimit;
			_listAppointmentsPlanned=Appointments.RefreshPlannedTracker(order,provNum,siteNum,listClinicNums,codeRangeFilter.StartRange,
				codeRangeFilter.EndRange,dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo());
			SchedulingReleases_Filter();//SREL-1: with Released ticked, only those with an open release
		}

		///<summary>READS-APPT: the list from the OpenPMS API, in the background; with Released ticked, the releases come with it.</summary>
		private void AskList(string order,long provNum,long siteNum) {
			if(_apiList==null) {
				_apiList=new ApiListWindow<List<AppointmentWorklistItem>>(gridMain,LayoutManager,"The Planned Appointment Tracker",AppointmentLists.ReadWorklist,
					ShowList,() => ShowList(new List<AppointmentWorklistItem>()),x => _listAppointmentsPlanned[x].AptNum);
			}
			AppointmentListFilter appointmentListFilter=new AppointmentListFilter { ProvNum=provNum,SiteNum=siteNum,ClinicNum=ApiListWindow.GetClinicNum(comboClinic),
				CodeFrom=codeRangeFilter.StartRange,CodeTo=codeRangeFilter.EndRange,DateFrom=dateRangePicker.GetDateTimeFrom(),DateTo=dateRangePicker.GetDateTimeTo() };
			_apiList.Ask(AppointmentLists.AskWorklist(AppointmentWorklistKind.Planned,appointmentListFilter,order=="status" ? "Status" : order=="alph" ? "Name" : "Date",
				isOnlyReleased:SchedulingReleases_IsFiltered()));
		}

		private void ShowList(List<AppointmentWorklistItem> listItems) {
			_listAppointmentsPlanned=SchedulingReleases_Take(listItems);
			_dictPatNames=listItems.Where(x => x.PatientName!=null).GroupBy(x => x.Appointment.PatNum).ToDictionary(x => x.Key,x => x.First().PatientName);
			FillGrid();
		}

		private void grid_MouseUp(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right && gridMain.SelectedIndices.Length>0) {
				Patient patient=Patients.GetLim(_listAppointmentsPlanned[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]].PatNum);
				toolStripMenuItemSelectPatient.Text=Lan.g(gridMain.TranslationName,"Select Patient")+" ("+patient.GetNameFL()+")";
			}
		}

		private void SelectPatient_Click() {
			//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			long patNum=_listAppointmentsPlanned[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]].PatNum;
			Patient patient=Patients.GetPat(patNum);
			GlobalFormOpenDental.PatientSelected(patient,true);
		}

		private void SeeChart_Click() {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			//Only one can be selected at a time in this grid, but just in case we change it in the future it will select the last one in the list to be consistent with other patient selections.
			Patient patient=Patients.GetPat(_listAppointmentsPlanned[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]].PatNum);
			GlobalFormOpenDental.PatientSelected(patient,false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:patient.PatNum);
		}

		private void SendPinboard_Click() {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			List<long> listAptNum=new List<long>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				listAptNum.Add(_listAppointmentsPlanned[gridMain.SelectedIndices[i]].AptNum);//Will only be one unless multiselect is enabled in the future
			}
			_listAppointmentsPlanned.RemoveAll(x => listAptNum.Contains(x.AptNum));
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAptNum,dateSelected:DateTime.Today);//This will send all appointments in _listAptSelected to the pinboard, and will select the patient attached to the last appointment in _listAptSelected.
			FillGrid();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			long aptNum=_listAppointmentsPlanned[e.Row].AptNum;
			int currentScroll=gridMain.ScrollValue;
			using IDisposable saves=_apiList?.Saves();
			Patient patient=Patients.GetPat(_listAppointmentsPlanned[e.Row].PatNum);//Only one can be selected at a time in this grid.
			GlobalFormOpenDental.PatientSelected(patient,true);
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.PinIsVisible=true;
			formApptEdit.ShowDialog();
			if(formApptEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formApptEdit.PinClicked) {
				SendPinboard_Click();
				DialogResult=DialogResult.OK;
				return;
			}
			RefreshAptList();
			FillGrid();
			int currentSelection=_listAppointmentsPlanned.FindIndex(x => x.AptNum==aptNum);//it can stand elsewhere now, or be gone
			if(currentSelection>=0) {
				gridMain.SetSelected(currentSelection,setValue:true);
			}
			gridMain.ScrollValue=currentScroll;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			_apiList?.Forget();
			RefreshAptList();
			if(!ApiListWindow.IsReadThroughApi) {
				FillGrid();//the list from the API draws itself, and keeps what is selected
			}
		}

		private void butAllDates_Click(object sender,EventArgs e) {
			dateRangePicker.SetDateTimeFrom(DateTime.MinValue);
			dateRangePicker.SetDateTimeTo(DateTime.MinValue);
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.PlannedTracker));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			//Font fontSubHeading=new Font("Arial",10,FontStyle.Bold); // not used
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Planned Appointment Tracker");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				//yPos+=(int)g.MeasureString(text,headingFont).Height;
				//text=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				//g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=25;
				_isHeadingPrinted=true;
				_headingPrintH=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangleBounds,_headingPrintH);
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