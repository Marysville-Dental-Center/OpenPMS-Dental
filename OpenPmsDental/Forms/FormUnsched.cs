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
///<summary></summary>
	public partial class FormUnsched:FormODBase {
		///<summary></summary>
		public static string ProceduresForCur;
		private List<Appointment> _listAppointmentsUnsched;
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		private int _pagesPrinted;
		private List<long> _listAptNumsSelected;
		private List<Provider> _listProviders;
		private List<Site> _listSites;
		///<summary>READS-APPT: null while the list is read from the database.</summary>
		private ApiListWindow<List<AppointmentWorklistItem>> _apiList;

		///<summary>PatientGoTo must be set before calling Show() or ShowDialog().</summary>
		public FormUnsched(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the row's menu offers a Call item for each of the patient's numbers (owner, 2026-11-30: all numbers).
			ClickToCall.AddToGrid(grid,x => _listAppointmentsUnsched!=null && x>=0 && x<_listAppointmentsUnsched.Count
				? ClickToCall.GetPatientTargets(_listAppointmentsUnsched[x].PatNum) : null);
			Lan.F(this);
		}

		private void FormUnsched_Load(object sender, System.EventArgs e) {
			Cursor=Cursors.WaitCursor;
			comboOrder.Items.Add(Lan.g(this,"UnschedStatus"));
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
			_listAptNumsSelected=new List<long>();
			LayoutMenu();
			InitDateRange();
			Cursor=Cursors.Default;
		}

		private void LayoutMenu() {
			menuMain.BeginUpdate();
			menuMain.Add(new MenuItemOD("Setup",setupToolStripMenuItem_Click));
			menuMain.EndUpdate();
		}

		///<summary>There is a bug in ODProgress.cs that forces windows that use a progress bar on load to go behind other applications. 
		///This is a temporary workaround until we decide how to address the issue.</summary>
		private void FormUnsched_Shown(object sender,EventArgs e) {
			FillGrid();
		}

		private void setupToolStripMenuItem_Click(object sender,EventArgs e) {
			using FormUnschedListSetup formUnschedListSetup=new FormUnschedListSetup();
			if(formUnschedListSetup.ShowDialog()==DialogResult.OK) {
				InitDateRange();
			}
		}

		private void InitDateRange() {
			int dayCount=PrefC.GetInt(PrefName.UnschedDaysPast);
			if(dayCount==-1) {
				//Set the text to blank
				dateRangePicker.SetDateTimeFrom(DateTime.MinValue);
			}
			else {
				dateRangePicker.SetDateTimeFrom(DateTime.Today.AddDays(-dayCount));
			}
			dayCount=PrefC.GetInt(PrefName.UnschedDaysFuture);
			if(dayCount==-1) {
				//Set the text to blank. We check for DateTime.MinValue in Appointments.RefreshUnsched() and modify the query to not have an end date.
				dateRangePicker.SetDateTimeTo(DateTime.MinValue);
			}
			else {
				dateRangePicker.SetDateTimeTo(DateTime.Today.AddDays(dayCount));
			}
		}

		private void menuRight_click(object sender,System.EventArgs e) {
			if(grid.SelectedIndices.Length==0) {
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
				case 3:
					Delete_Click();
					break;
			}
		}

		private void grid_MouseUp(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right && grid.SelectedIndices.Length>0) {
				//To maintain legacy behavior we will use the last selected index if multiple are selected.
				Patient patient=Patients.GetLim(_listAppointmentsUnsched[grid.SelectedIndices[grid.SelectedIndices.Length-1]].PatNum);
				toolStripMenuItemSelectPatient.Text=Lan.g(grid.TranslationName,"Select Patient")+" ("+patient.GetNameFL()+")";
			}
		}

		private void SelectPatient_Click() {
			//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			long patNum=_listAppointmentsUnsched[grid.SelectedIndices[grid.SelectedIndices.Length-1]].PatNum;
			Patient patient=Patients.GetPat(patNum);
			GlobalFormOpenDental.PatientSelected(patient,true);
		}

		///<summary>If multiple patients are selected in UnchedList, will select the last patient to remain consistent with sending to pinboard behavior.</summary>
		private void SeeChart_Click() {
			if(grid.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			Patient patient=Patients.GetPat(_listAppointmentsUnsched[grid.SelectedIndices[grid.SelectedIndices.Length-1]].PatNum);//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			GlobalFormOpenDental.PatientSelected(patient,false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:patient.PatNum);
		}

		private void SendPinboard_Click() {
			if(grid.SelectedIndices.Length==0) {
				MsgBox.Show("Please select an appointment first.");
				return;
			}
			_listAptNumsSelected.Clear();
			int patsRestricted=0;
			for(int i=0;i<grid.SelectedIndices.Length;i++) {
				if(PatRestrictionL.IsRestricted(_listAppointmentsUnsched[grid.SelectedIndices[i]].PatNum,PatRestrict.ApptSchedule,true)) {
					patsRestricted++;
					continue;
				}
				_listAptNumsSelected.Add(_listAppointmentsUnsched[grid.SelectedIndices[i]].AptNum);
			}
			if(patsRestricted>0) {
				if(_listAptNumsSelected.Count==0) {
					MsgBox.Show("All selected appointments have been skipped due to patient restriction "
						+PatRestrictions.GetPatRestrictDesc(PatRestrict.ApptSchedule)+".");
					return;
				}
				MessageBox.Show("Appointments skipped due to patient restriction "+PatRestrictions.GetPatRestrictDesc(PatRestrict.ApptSchedule)
					+": "+patsRestricted+".");
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:_listAptNumsSelected, dateSelected:DateTime.Today);//This will send all appointments in _listAptSelected to the pinboard, and will select the patient attached to the last appointment in _listAptSelected.
		}

		private void Delete_Click() {
			if(!Security.IsAuthorized(EnumPermType.AppointmentEdit)) {
				return;
			}
			using IDisposable saves=_apiList?.Saves();
			if(grid.SelectedIndices.Length>1) {
				if(!MsgBox.Show(MsgBoxButtons.OKCancel,"Delete all selected appointments permanently?")) {
					return;
				}
			}
			bool isNoteKept=false;//MA-ROUTE-APPT
			List<Appointment> listAppointmentsWithNote=new List<Appointment>();
			List<long> listAptNumsSelected=new List<long>();
			for(int i = 0;i<grid.SelectedIndices.Length;i++) {
				listAptNumsSelected.Add(_listAppointmentsUnsched[grid.SelectedIndices[i]].AptNum);
				if(!string.IsNullOrEmpty(_listAppointmentsUnsched[grid.SelectedIndices[i]].Note)) {
					listAppointmentsWithNote.Add(_listAppointmentsUnsched[grid.SelectedIndices[i]]);
				}
			}
			if(listAppointmentsWithNote.Count>0) {//There were notes in the appointment(s) we are about to delete and we must ask if they want to save them in a commlog.
				string commlogMsg="";
				if(grid.SelectedIndices.Length==1) {
					commlogMsg=Commlogs.GetDeleteApptCommlogMessage(listAppointmentsWithNote[0].Note,listAppointmentsWithNote[0].AptStatus);
				}
				else {
					commlogMsg="One or more appointments have notes.  Save appointment notes in CommLogs?";
				}
				DialogResult dialogResult=MessageBox.Show(commlogMsg,"Question...",MessageBoxButtons.YesNoCancel);
				if(dialogResult==DialogResult.Cancel) {
					return;
				}
				else if(dialogResult==DialogResult.Yes && AppointmentCalls.IsOn()) {
					isNoteKept=true;
				}
				else if(dialogResult==DialogResult.Yes) {
					List<Commlog> listCommlogs=new List<Commlog>();
					for(int i = 0;i<listAppointmentsWithNote.Count;i++) {
						Commlog commlog =new Commlog();
						commlog.PatNum=listAppointmentsWithNote[i].PatNum;
						commlog.CommDateTime=DateTime.Now;
						commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.APPT);
						commlog.Note=Lan.g(this,"Deleted Appt. & saved note")+": ";
						if(listAppointmentsWithNote[i].ProcDescript!="") {
							commlog.Note+=listAppointmentsWithNote[i].ProcDescript+": ";
						}
						commlog.Note+=listAppointmentsWithNote[i].Note;
						commlog.UserNum=Security.CurUser.UserNum;
						//there is no dialog here because it is just a simple entry
						listCommlogs.Add(commlog);
					}
					if(!SetupListsL.TrySave(() => Commlogs.InsertMany(listCommlogs,CommlogOrigin.Appointment))) {
						return;//nothing is deleted while its note is not kept
					}
				}
			}
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: with the notes' commlog entries and the entries of the Audit Trail
				AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					AppointmentSaves.Delete(listAptNumsSelected,AppointmentDeletePlace.UnscheduledList,isNoteKept);
				});
				FillGrid();
				return;
			}
			Appointments.Delete(listAptNumsSelected);
			for(int i = 0;i<grid.SelectedIndices.Length;i++) {
				SecurityLogs.MakeLogEntry(EnumPermType.AppointmentEdit,_listAppointmentsUnsched[grid.SelectedIndices[i]].PatNum,
					Lan.g(this,"Appointment deleted from the Unscheduled list."),_listAppointmentsUnsched[grid.SelectedIndices[i]].AptNum,_listAppointmentsUnsched[grid.SelectedIndices[i]].DateTStamp);
			}
			FillGrid();
		}

		private void FillGrid() {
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
			bool showBrokenAppts;
			showBrokenAppts=checkBrokenAppts.Checked;
			if(ApiListWindow.IsReadThroughApi) {
				AskList(order,provNum,siteNum,showBrokenAppts);
				return;
			}
			List<long> listClinicNums=comboClinic.ListClinicNumsLimit;
			Dictionary<long,string> dictPatNames=null;
			List<Appointment> listAppointmentsUnsched=null;
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => {
				listAppointmentsUnsched=Appointments.RefreshUnsched(order,provNum,siteNum,showBrokenAppts,listClinicNums,
					codeRangeFilter.StartRange,codeRangeFilter.EndRange,dateRangePicker.GetDateTimeFrom(),dateRangePicker.GetDateTimeTo());
				dictPatNames=Patients.GetPatientNames(listAppointmentsUnsched.Select(x => x.PatNum).ToList());
			};
			progressOD.ShowDialog();
			//Cancelled (S3a-1c): the grid and its list stay as they were, the rows matching the list. The names may not have been read, and the
			//worker can still be running.
			if(progressOD.IsCancelled) {
				return;
			}
			int scrollVal=grid.ScrollValue;
			ShowList(listAppointmentsUnsched,dictPatNames);
			grid.ScrollValue=scrollVal;
		}

		///<summary>READS-APPT: the list from the OpenPMS API, in the background.</summary>
		private void AskList(string order,long provNum,long siteNum,bool showBrokenAppts) {
			if(_apiList==null) {
				_apiList=new ApiListWindow<List<AppointmentWorklistItem>>(grid,LayoutManager,"The Unscheduled List",AppointmentLists.ReadWorklist,
					x => ShowList(x.Select(y => y.Appointment).ToList(),x.Where(y => y.PatientName!=null).GroupBy(y => y.Appointment.PatNum).ToDictionary(y => y.Key,y => y.First().PatientName)),
					() => ShowList(new List<Appointment>(),new Dictionary<long,string>()),x => _listAppointmentsUnsched[x].AptNum);
			}
			AppointmentListFilter appointmentListFilter=new AppointmentListFilter { ProvNum=provNum,SiteNum=siteNum,ClinicNum=ApiListWindow.GetClinicNum(comboClinic),
				CodeFrom=codeRangeFilter.StartRange,CodeTo=codeRangeFilter.EndRange,DateFrom=dateRangePicker.GetDateTimeFrom(),DateTo=dateRangePicker.GetDateTimeTo() };
			_apiList.Ask(AppointmentLists.AskWorklist(AppointmentWorklistKind.Unscheduled,appointmentListFilter,order=="status" ? "Status" : order=="alph" ? "Name" : "Date",showBrokenAppts));
		}

		private void ShowList(List<Appointment> listAppointmentsUnsched,Dictionary<long,string> dictPatNames) {
			_listAppointmentsUnsched=listAppointmentsUnsched;
			grid.BeginUpdate();
			grid.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableUnsched","Patient"),140);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","Date"),70);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","AptStatus"),90);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","UnschedStatus"),110);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","Prov"),50);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","Procedures"),150);
			grid.Columns.Add(col);
			col=new GridColumn(Lan.g("TableUnsched","Notes"),195);
			grid.Columns.Add(col);
			grid.ListGridRows.Clear();
			GridRow row;
			for(int i = 0;i<_listAppointmentsUnsched.Count;i++) {
				row=new GridRow();
				row.Cells.Add(dictPatNames.TryGetValue(_listAppointmentsUnsched[i].PatNum,out string patName) ? patName : Lan.g(this,"UNKNOWN"));
				if(_listAppointmentsUnsched[i].AptDateTime.Year < 1880) {
					row.Cells.Add("");
				}
				else {
					row.Cells.Add(_listAppointmentsUnsched[i].AptDateTime.ToShortDateString());
				}
				if(_listAppointmentsUnsched[i].AptStatus == ApptStatus.Broken) {
					row.Cells.Add(Lan.g(this,"Broken"));
				}
				else {
					row.Cells.Add(Lan.g(this,"Unscheduled"));
				}
				row.Cells.Add(Defs.GetName(DefCat.RecallUnschedStatus,_listAppointmentsUnsched[i].UnschedStatus));
				row.Cells.Add(Providers.GetAbbr(_listAppointmentsUnsched[i].IsHygiene ? _listAppointmentsUnsched[i].ProvHyg : _listAppointmentsUnsched[i].ProvNum));
				row.Cells.Add(_listAppointmentsUnsched[i].ProcDescript);
				row.Cells.Add(_listAppointmentsUnsched[i].Note);
				grid.ListGridRows.Add(row);
			}
			grid.EndUpdate();
		}

		private void grid_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			long aptNum=_listAppointmentsUnsched[e.Row].AptNum;
			int currentScroll=grid.ScrollValue;//tbApts.ScrollValue;
			using IDisposable saves=_apiList?.Saves();
			Patient patient=Patients.GetPat(_listAppointmentsUnsched[e.Row].PatNum);//If multiple selected, just take the one that was clicked on.
			GlobalFormOpenDental.PatientSelected(patient,true);
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.PinIsVisible=true;
			formApptEdit.ShowDialog();
			if(formApptEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			if(formApptEdit.PinClicked) {
				SendPinboard_Click();//Whatever they double clicked on will still be selected, just fire the event.
				DialogResult=DialogResult.OK;//this is an obsolete line. Window stays open.
				return;
			}
			FillGrid();
			int currentSelection=_listAppointmentsUnsched.FindIndex(x => x.AptNum==aptNum);//it can stand elsewhere now, or be gone
			if(currentSelection>=0) {
				grid.SetSelected(currentSelection,true);
			}
			grid.ScrollValue=currentScroll;
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			_apiList?.Forget();
			FillGrid();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.UnscheduledList));
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangleBounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangleBounds.Top;
			int center=rectangleBounds.X+rectangleBounds.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				text=Lan.g(this,"Unscheduled List");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				//yPos+=(int)g.MeasureString(text,headingFont).Height;
				//text=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				//g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				yPos+=25;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			yPos=grid.PrintPage(g,_pagesPrinted,rectangleBounds,_heightHeadingPrint);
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