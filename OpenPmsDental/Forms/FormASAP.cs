using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;
using OpenPmsDentalBusiness.Softphone;
using Recall=OpenPmsDentalBusiness.Recall;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormASAP:FormODBase {
		private List<Appointment> _listAppointmentsASAP;
		private bool _doPrintHeading;
		private int _pagesPrinted;
		///<summary>A list of patient names and patNums. Gets refilled every time FillGridAppts() is invoked.</summary>
		private List<Patients.PatientName> _listPatientNames=new List<Patients.PatientName>();
		private List<Provider> _listProviders;
		private List<Site> _listSites;
		///<summary>READS-APPT: null while the lists are read from the database.</summary>
		private ApiListWindow<List<AppointmentWorklistItem>> _apiListAppts;
		private ApiListWindow<DataTable> _apiListRecalls;
		///<summary></summary>
		public FormASAP() {
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the row's menu offers a Call item for each of the patient's numbers (owner, 2026-11-30: all numbers).
			ClickToCall.AddToGrid(gridAppts,x => x>=0 && x<gridAppts.ListGridRows.Count && gridAppts.ListGridRows[x].Tag is Appointment appointment ? ClickToCall.GetPatientTargets(appointment.PatNum) : null);
			ClickToCall.AddToGrid(gridRecalls,x => x>=0 && x<gridRecalls.ListGridRows.Count && gridRecalls.ListGridRows[x].Tag is Recall recall ? ClickToCall.GetPatientTargets(recall.PatNum) : null);
			Lan.F(this);
		}

		private void FormASAP_Load(object sender,System.EventArgs e) {
			Cursor=Cursors.WaitCursor;
			SetFilterControlsAndAction(() => {
					if(tabControl.SelectedIndex==0) {
						FillGridAppts();
					}
					else {
						FillGridRecalls();
					}
				},comboProv,comboSite,comboClinic,comboAptStatus,comboNumberReminders,checkGroupFamilies);
			_listProviders=Providers.GetDeepCopy(true);
			comboProv.IncludeAll=true;
			comboProv.Items.AddProvsFull(_listProviders);
			comboProv.IsAllSelected=true;
			if(PrefC.GetBool(PrefName.EnterpriseApptList)){
				comboClinic.SetWithoutAll();
			}
			if(PrefC.GetBool(PrefName.EasyHidePublicHealth)){
				comboSite.Visible=false;
				labelSite.Visible=false;
			}
			else{
				_listSites=Sites.GetDeepCopy();
				comboSite.IncludeAll=true;
				comboSite.SelectedIndex=0;
				comboSite.Items.AddList(_listSites,x => x.Description);
				comboSite.IsAllSelected=true;
			}
			splitContainer.Panel2Collapsed=true;
			comboAptStatus.Items.Add(Lan.g(this,ApptStatus.Scheduled.ToString()),ApptStatus.Scheduled);
			comboAptStatus.Items.Add(Lan.g(this,ApptStatus.Planned.ToString()),ApptStatus.Planned);
			comboAptStatus.Items.Add(Lan.g(this,ApptStatus.UnschedList.ToString()),ApptStatus.UnschedList);
			comboAptStatus.Items.Add(Lan.g(this,ApptStatus.Broken.ToString()),ApptStatus.Broken);
			comboShowHygiene.Items.Add(Lan.g(this,FromASAPShowAppointment.All.GetDescription()),FromASAPShowAppointment.All);
			comboShowHygiene.Items.Add(Lan.g(this,FromASAPShowAppointment.NonHygiene.GetDescription()),FromASAPShowAppointment.NonHygiene);
			comboShowHygiene.Items.Add(Lan.g(this,FromASAPShowAppointment.Hygiene.GetDescription()),FromASAPShowAppointment.Hygiene);
			checkGroupFamilies.Checked=PrefC.GetBool(PrefName.RecallGroupByFamily);
			comboNumberReminders.Items.Add(Lan.g(this,"All"));
			comboNumberReminders.Items.Add("0");
			comboNumberReminders.Items.Add("1");
			comboNumberReminders.Items.Add("2");
			comboNumberReminders.Items.Add("3");
			comboNumberReminders.Items.Add("4");
			comboNumberReminders.Items.Add("5");
			comboNumberReminders.Items.Add("6+");
			comboNumberReminders.SelectedIndex=0;
			int daysPast=PrefC.GetInt(PrefName.RecallDaysPast);
			int daysFuture=PrefC.GetInt(PrefName.RecallDaysFuture);
			if(daysPast==-1){
				textDateStart.Text="";
			}
			else{
				textDateStart.Text=DateTime.Today.AddDays(-daysPast).ToShortDateString();
			}
			if(daysFuture==-1) {
				textDateEnd.Text="";
			}
			else {
				textDateEnd.Text=DateTime.Today.AddDays(daysFuture).ToShortDateString();
			}
			LayoutManager.LayoutFormBoundsAndFonts(this);
			Cursor=Cursors.Default;
		}

		///<summary>There is a bug in ODProgress.cs that forces windows that use a progress bar on load to go behind other applications. 
		///This is a temporary workaround until we decide how to address the issue.</summary>
		private void FormASAP_Shown(object sender,EventArgs e) {
			FillGridAppts();
		}

		private void tabControl_SelectedIndexChanged(object sender,EventArgs e) {
			switch(tabControl.SelectedIndex) {
				case 0:
				default:
					FillGridAppts();
					break;
				case 1:
					FillGridRecalls();
					break;
			}
		}

		#region Appointments Tab

		private void FillGridAppts(){
			long siteNum=0;
			if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
				siteNum=comboSite.GetSelectedKey<Site>(x => x.SiteNum);
			}
			List<ApptStatus> listAppStatuses=comboAptStatus.GetListSelected<ApptStatus>();
			if(ApiListWindow.IsReadThroughApi) {
				AskAppts(siteNum,listAppStatuses);
				return;
			}
			List<long> listClinicNums=comboClinic.ListClinicNumsLimit;
			List<Appointment> listAppointmentsASAP=null;
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => { 
				listAppointmentsASAP=Appointments.RefreshASAP(comboProv.GetSelectedProvNum(),siteNum,listClinicNums,listAppStatuses,codeRangeFilter.StartRange,
					codeRangeFilter.EndRange);
				};
			progressOD.ShowDialog();
			//Cancelled (S3a-1c): the grid and its list stay as they were. The list was null on the first fill, and the worker can still be running.
			if(progressOD.IsCancelled) {
				return;
			}
			int scrollVal=gridAppts.ScrollValue;
			List<long> listAptNumsSelected=gridAppts.SelectedTags<Appointment>().Select(x => x.AptNum).ToList();
			List<long> listPatNums=_listPatientNames.Select(x=>x.PatNum).ToList();
			if(listAppointmentsASAP.Any(x => !listPatNums.Contains(x.PatNum))) {
				_listPatientNames=Patients.GetPatientNameList(listAppointmentsASAP.Select(x => x.PatNum).ToList());
			}
			ShowAppts(listAppointmentsASAP);
			gridAppts.ScrollValue=scrollVal;
			for(int i=0;i<gridAppts.ListGridRows.Count;i++) {
				if(listAptNumsSelected.Contains(((Appointment)gridAppts.ListGridRows[i].Tag).AptNum)) {
					gridAppts.SetSelected(i,true);
				}
			}
		}

		///<summary>READS-APPT: the list from the OpenPMS API, in the background. All, Hygiene and Non-hygiene are of what is there already.</summary>
		private void AskAppts(long siteNum,List<ApptStatus> listApptStatuses) {
			if(_apiListAppts==null) {
				_apiListAppts=new ApiListWindow<List<AppointmentWorklistItem>>(gridAppts,LayoutManager,"The ASAP List",AppointmentLists.ReadWorklist,x => {
						TakeNames(x.Where(y => y.PatientName!=null).Select(y => new Patients.PatientName { PatNum=y.Appointment.PatNum,Name=y.PatientName }));
						ShowAppts(x.Select(y => y.Appointment).ToList());
					},() => ShowAppts(new List<Appointment>()),x => ((Appointment)gridAppts.ListGridRows[x].Tag).AptNum);
			}
			AppointmentListFilter appointmentListFilter=new AppointmentListFilter { ProvNum=comboProv.GetSelectedProvNum(),SiteNum=siteNum,ClinicNum=ApiListWindow.GetClinicNum(comboClinic),
				CodeFrom=codeRangeFilter.StartRange,CodeTo=codeRangeFilter.EndRange };
			_apiListAppts.Ask(AppointmentLists.AskWorklist(AppointmentWorklistKind.Asap,appointmentListFilter,listAptStatuses:listApptStatuses.OrderBy(x => x)));
		}

		///<summary>A name that changed since replaces the one before.</summary>
		private void TakeNames(IEnumerable<Patients.PatientName> enumerablePatientNames) {
			_listPatientNames=enumerablePatientNames.Concat(_listPatientNames).GroupBy(x => x.PatNum).Select(x => x.First()).ToList();
		}

		private void ShowAppts(List<Appointment> listAppointmentsASAP) {
			_listAppointmentsASAP=listAppointmentsASAP;
			gridAppts.BeginUpdate();
			gridAppts.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableASAP","Patient"),140);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Date"),71,HorizontalAlignment.Center,GridSortingStrategy.DateParse);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Unsched Status"),110);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Apt Status"),75);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Prov"),50);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Procedures"),150);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Length"),60,GridSortingStrategy.AmountParse);
			gridAppts.Columns.Add(col);
			col=new GridColumn(Lan.g("TableASAP","Notes"),154);
			gridAppts.Columns.Add(col);
			gridAppts.ListGridRows.Clear();
			GridRow row;
			FromASAPShowAppointment fromASAPShowAppointment=comboShowHygiene.GetSelected<FromASAPShowAppointment>();
			for(int i=0;i<_listAppointmentsASAP.Count;i++) {
				if(fromASAPShowAppointment==FromASAPShowAppointment.Hygiene && !_listAppointmentsASAP[i].IsHygiene) {
					continue;
				}
				if(fromASAPShowAppointment==FromASAPShowAppointment.NonHygiene && _listAppointmentsASAP[i].IsHygiene) {
					continue;
				}
				row=new GridRow();
				Patients.PatientName patientName=_listPatientNames.FirstOrDefault(x=>x.PatNum==_listAppointmentsASAP[i].PatNum);
				if(patientName.Name is null) {
					patientName.Name=Lan.g(this,"UNKNOWN");
				}
				row.Cells.Add(patientName.Name);
				if(_listAppointmentsASAP[i].AptDateTime.Year < 1880){//shouldn't be possible.
					row.Cells.Add("");
				}
				else{
					row.Cells.Add(_listAppointmentsASAP[i].AptDateTime.ToShortDateString());
				}
				row.Cells.Add(Defs.GetName(DefCat.RecallUnschedStatus,_listAppointmentsASAP[i].UnschedStatus));
				row.Cells.Add(_listAppointmentsASAP[i].AptStatus.ToString());
				if(_listAppointmentsASAP[i].IsHygiene) {
					row.Cells.Add(Providers.GetAbbr(_listAppointmentsASAP[i].ProvHyg));
				}
				else {
					row.Cells.Add(Providers.GetAbbr(_listAppointmentsASAP[i].ProvNum));
				}
				row.Cells.Add(_listAppointmentsASAP[i].ProcDescript);
				row.Cells.Add(_listAppointmentsASAP[i].Length.ToString());
				row.Cells.Add(_listAppointmentsASAP[i].Note);
				row.Tag=_listAppointmentsASAP[i];
				gridAppts.ListGridRows.Add(row);
			}
			gridAppts.EndUpdate();
		}

		private void gridAppts_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			long aptNum=((Appointment)gridAppts.ListGridRows[e.Row].Tag).AptNum;
			int currentScroll=gridAppts.ScrollValue;
			using IDisposable saves=_apiListAppts?.Saves();
			Patient patient=Patients.GetPat(((Appointment)gridAppts.ListGridRows[e.Row].Tag).PatNum); //check against grid
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule: true);
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.PinIsVisible=true;
			formApptEdit.ShowDialog();
			if(formApptEdit.DialogResult!=DialogResult.OK){
				return;
			}
			if(formApptEdit.PinClicked) {
				SendPinboard_Click(); //Whatever they double clicked on will still be selected, just fire the event to send it to the pinboard.
				DialogResult=DialogResult.OK;
			}
			else {
				FillGridAppts();
				int currentSelection=gridAppts.ListGridRows.FindIndex(x => ((Appointment)x.Tag).AptNum==aptNum);//it can stand elsewhere now, or be gone
				if(currentSelection>=0) {
					gridAppts.SetSelected(currentSelection,true);
				}
				gridAppts.ScrollValue=currentScroll;
			}
		}

		///<summary>Open PMS (docs/specs/scheduling-releases.md, section 3): a planned appointment's ASAP is its priority, so an open staff release of one taken
		///off the list is lowered from ASAP to Routine too. Without an API address nothing is sent; a refusal is shown, the priority stays changed.</summary>
		private void LowerReleasesOfPlanned(List<Appointment> listAppointmentsPlanned) {
			if(listAppointmentsPlanned.Count==0 || !UserControlSchedulingRelease.IsShown()) {
				return;
			}
			int countFailed=0;
			string failure="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Updating the scheduling releases...");
			progressWin.ActionMain=() => {
				SchedulingReleaseApiClient client=new SchedulingReleaseApiClient(ApiConnection.GetSession);
				foreach(Appointment appointment in listAppointmentsPlanned) {
					string aptNum=appointment.AptNum.ToString(System.Globalization.CultureInfo.InvariantCulture);
					try {
						if(SchedulingReleaseAsapRemoval.Run(client,appointment.PatNum,appointment.AptNum,"opms-asap"+aptNum+"-"+Guid.NewGuid().ToString("N").Substring(0,12))) {
							ApiLog.Write("SREL: planned appointment "+aptNum+": urgency lowered to Routine from the ASAP List.");
						}
					}
					catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException || ex is SchedulingReleaseNotServedException) {
						ApiLog.Write("SREL: the release of planned appointment "+aptNum+" was not lowered from the ASAP List: "
							+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
						countFailed++;
						failure=ex.Message;
					}
				}
			};
			progressWin.ShowDialog();
			if(countFailed>0) {
				MessageBox.Show(this,Lan.g(this,"The priority was changed, but the scheduling release of")+" "+countFailed.ToString()+" "
					+Lan.g(this,"planned appointment(s) still says ASAP. Open the appointment's Scheduling tab and save it to update it.")+"\r\n"+failure,
					Lan.g(this,"ASAP List"));
			}
		}

		private void RemoveAppts_Click() {
			if(!Security.IsAuthorized(EnumPermType.AppointmentEdit)) {
				return;
			}
			if(gridAppts.SelectedIndices.Length>0 && !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Change priority to normal for all selected appointments?")) {
				return;
			}
			using IDisposable saves=_apiListAppts?.Saves();
			List<Appointment> listAppointmentsPlanned=new List<Appointment>();
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: all of them in one save, with their entries
				List<Appointment> listAppointmentsSelected=gridAppts.SelectedGridRows.Select(x => (Appointment)x.Tag).ToList();
				if(AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					AppointmentSaves.SetPriority(listAppointmentsSelected.Select(x => x.AptNum).ToList(),ApptPriority.Normal,AppointmentPriorityPlace.AsapList);
				})) {
					LowerReleasesOfPlanned(listAppointmentsSelected.FindAll(x => x.AptStatus==ApptStatus.Planned));
				}
				FillGridAppts();
				return;
			}
			for(int i=0;i<gridAppts.SelectedIndices.Length;i++) {
				Appointment appointment=(Appointment)gridAppts.SelectedGridRows[i].Tag;
				DateTime datePrevious=appointment.DateTStamp;
				Appointments.SetPriority(appointment,ApptPriority.Normal);
				SecurityLogs.MakeLogEntry(EnumPermType.AppointmentEdit,appointment.PatNum,"Appointment priority set from ASAP to normal from ASAP list.",appointment.AptNum,
					datePrevious);
				if(appointment.AptStatus==ApptStatus.Planned) {
					listAppointmentsPlanned.Add(appointment);
				}
			}
			LowerReleasesOfPlanned(listAppointmentsPlanned);
			FillGridAppts();
		}

		private void SendPinboard_Click() {
			if(gridAppts.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			List<long> listAptNums=new List<long>();
			List<Appointment> listAppointmentsSelected=gridAppts.SelectedIndices.Select(x => (Appointment)gridAppts.ListGridRows[x].Tag).ToList();
			List<Patient> listPatients=Patients.GetMultPats(listAppointmentsSelected.Select(x => x.PatNum).ToList()).ToList();
			int patsArchivedOrDeceased=0;
			for(int i=0;i<listAppointmentsSelected.Count;i++) {
				Patient patient=listPatients.FirstOrDefault(x => x.PatNum==listAppointmentsSelected[i].PatNum);
				if(patient!=null && patient.PatStatus.In(PatientStatus.Archived,PatientStatus.Deceased)) {
					patsArchivedOrDeceased++;
					continue;
				}
				if(listAppointmentsSelected[i].AptStatus==ApptStatus.Planned) {
					if(Procedures.GetProcsForSingle(listAppointmentsSelected[i].AptNum,isPlanned: true).Count(x => x.ProcStatus==ProcStat.C) > 0) {
						MsgBox.Show(this,"Not allowed to send a planned appointment to the pinboard if completed procedures are attached. Edit the planned "
							+"appointment first.");
						return;
					}
					Appointment apppointmentNext=Appointments.GetScheduledPlannedApt(listAppointmentsSelected[i].AptNum);
					if(apppointmentNext!=null) {
						if(apppointmentNext.AptStatus==ApptStatus.Complete) {
							//Warn the user they are moving a completed appointment.
							if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You are about to move an already completed appointment.  Continue?")) {
								return;
							}
						}
						else if(apppointmentNext.AptStatus==ApptStatus.Scheduled) {
							//Warn the user they are moving an already scheduled appointment.
							if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"You are about to move an appointment already on the schedule.  Continue?")) {
								return;
							}
						}
					}
				}
				listAptNums.Add(listAppointmentsSelected[i].AptNum);
			}
			List<string> listUserMsgs=new List<string>();
			if(patsArchivedOrDeceased > 0) {
				listUserMsgs.Add(Lan.g(this,"Appointments skipped because patient status is archived or deceased:")+" "+patsArchivedOrDeceased+".");
			}
			if(listAptNums.Count==0) {
				listUserMsgs.Add(Lan.g(this,"There are no appointments to send to the pinboard."));
			}
			if(listUserMsgs.Count>0) {
				MessageBox.Show(string.Join("\r\n",listUserMsgs));
				if(listAptNums.Count==0) {
					return;
				}
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAptNums,dateSelected:DateTime.Today);//Pins all appointments to the pinboard that were in listAptNums.
		}
		#endregion Appointments Tab

		#region Recalls Tab

		private void FillGridRecalls() {
			DateTime dateFrom;
			DateTime dateTo;
			if(textDateStart.Text==""){
				dateFrom=DateTime.MinValue;
			}
			else{
				dateFrom=PIn.Date(textDateStart.Text);
			}
			if(textDateEnd.Text=="") {
				dateTo=DateTime.MaxValue;
			}
			else {
				dateTo=PIn.Date(textDateEnd.Text);
			}
			long siteNum=0;
			if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
				siteNum=comboSite.GetSelectedKey<Site>(x => x.SiteNum);
			}
			if(ApiListWindow.IsReadThroughApi) {
				AskRecalls(dateFrom,textDateEnd.Text=="" ? DateTime.MinValue : dateTo,siteNum);
				return;
			}
			List<long> listClinicNums=comboClinic.ListClinicNumsLimit;
			RecallListShowNumberReminders recallListShowNumberReminders=(RecallListShowNumberReminders)comboNumberReminders.SelectedIndex;
			DataTable tableRecalls=null;
			List<Recall> listRecalls=null;
			long maxReminders=PrefC.GetLong(PrefName.RecallMaxNumberReminders);
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => { 
				tableRecalls=Recalls.GetRecallList(dateFrom,dateTo,checkGroupFamilies.Checked,comboProv.GetSelectedProvNum(),listClinicNums,
					siteNum,RecallListSort.DueDate,recallListShowNumberReminders,maxReminders,isAsap: true,codeRangeFilter.StartRange,codeRangeFilter.EndRange);
				listRecalls=Recalls.GetMultRecalls(tableRecalls.Rows.OfType<DataRow>().Select(x => PIn.Long(x["RecallNum"].ToString())).ToList());
			};
			progressOD.ShowDialog();
			if(progressOD.IsCancelled){
				return;
			}
			List<long> listRecallNumsSelected=gridRecalls.SelectedTags<Recall>().Select(x => x.RecallNum).ToList();
			ShowRecalls(tableRecalls,dataRow => listRecalls.FirstOrDefault(x => x.RecallNum==PIn.Long(dataRow["RecallNum"].ToString())));
			for(int i=0;i<gridRecalls.ListGridRows.Count;i++) {
				if(gridRecalls.ListGridRows[i].Tag is Recall recall && listRecallNumsSelected.Contains(recall.RecallNum)) {
					gridRecalls.SetSelected(i,true);
				}
			}
		}

		///<summary>READS-APPT: the list from the OpenPMS API, in the background.</summary>
		private void AskRecalls(DateTime dateFrom,DateTime dateTo,long siteNum) {
			if(_apiListRecalls==null) {
				_apiListRecalls=new ApiListWindow<DataTable>(gridRecalls,LayoutManager,"The ASAP List's recalls",(x,y) => AppointmentLists.ReadRecalls(y,x.Has("GroupByFamily")),
					x => ShowRecalls(x,AppointmentLists.MakeRecallShown),() => ShowRecalls(Recalls.MakeRecallListTable(),AppointmentLists.MakeRecallShown),
					x => ((Recall)gridRecalls.ListGridRows[x].Tag).RecallNum);
			}
			AppointmentListFilter appointmentListFilter=new AppointmentListFilter { ProvNum=comboProv.GetSelectedProvNum(),SiteNum=siteNum,ClinicNum=ApiListWindow.GetClinicNum(comboClinic),
				CodeFrom=codeRangeFilter.StartRange,CodeTo=codeRangeFilter.EndRange,DateFrom=dateFrom,DateTo=dateTo };
			_apiListRecalls.Ask(AppointmentLists.AskAsapRecalls(appointmentListFilter,comboNumberReminders.SelectedIndex-1,checkGroupFamilies.Checked));
		}

		private void ShowRecalls(DataTable tableRecalls,Func<DataRow,Recall> funcGetRecall) {
			gridRecalls.BeginUpdate();
			gridRecalls.Columns.Clear();
			GridColumn col;
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.RecallList);
			//Web Sched was removed. Databases migrated from Open Dental can still have a 'WebSched' display field row, which is left in place but not shown.
			listDisplayFields.RemoveAll(x => x.InternalName=="WebSched");
			for(int i=0;i<listDisplayFields.Count;i++) {
				if(listDisplayFields[i].Description=="") {
					col=new GridColumn(listDisplayFields[i].InternalName,listDisplayFields[i].ColumnWidth);
				}
				else {
					col=new GridColumn(listDisplayFields[i].Description,listDisplayFields[i].ColumnWidth);
				}
				col.Tag=listDisplayFields[i].InternalName;
				gridRecalls.Columns.Add(col);
			}
			gridRecalls.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<tableRecalls.Rows.Count;i++){
				row=new GridRow();
				for(int f=0;f<listDisplayFields.Count;f++) {
					switch(listDisplayFields[f].InternalName){
						case "Due Date":
							row.Cells.Add(tableRecalls.Rows[i]["dueDate"].ToString());
							break;
						case "Patient":
							row.Cells.Add(tableRecalls.Rows[i]["patientName"].ToString());
							break;
						case "Age":
							row.Cells.Add(tableRecalls.Rows[i]["age"].ToString());
							break;
						case "Type":
							row.Cells.Add(tableRecalls.Rows[i]["recallType"].ToString());
							break;
						case "Interval":
							row.Cells.Add(tableRecalls.Rows[i]["recallInterval"].ToString());
							break;
						case "#Remind":
							row.Cells.Add(tableRecalls.Rows[i]["numberOfReminders"].ToString());
							break;
						case "LastRemind":
							row.Cells.Add(tableRecalls.Rows[i]["dateLastReminder"].ToString());
							break;
						case "Contact":
							row.Cells.Add(tableRecalls.Rows[i]["contactMethod"].ToString());
							break;
						case "Status":
							row.Cells.Add(tableRecalls.Rows[i]["status"].ToString());
							break;
						case "Note":
							row.Cells.Add(tableRecalls.Rows[i]["Note"].ToString());
							break;
						case "BillingType":
							row.Cells.Add(tableRecalls.Rows[i]["billingType"].ToString());
							break;
						case "Carrier Name":
							row.Cells.Add(tableRecalls.Rows[i]["CarrierName"].ToString());
							break;
					}
				}
				row.Tag=funcGetRecall(tableRecalls.Rows[i]);
				Patients.PatientName patientName=new Patients.PatientName();
				patientName.PatNum=PIn.Long(tableRecalls.Rows[i]["PatNum"].ToString());
				patientName.Name=PIn.String(tableRecalls.Rows[i]["patientName"].ToString());
				if(_listPatientNames.Count==0 || !_listPatientNames.Any(x => x.PatNum==patientName.PatNum)) {
					_listPatientNames.Add(patientName);
				}
				gridRecalls.ListGridRows.Add(row);
			}
			gridRecalls.EndUpdate();
		}

		///<summary>The recalls of the rows as they are stored, to change them: the list from the API has their numbers alone. One that is gone is left out.</summary>
		private List<Recall> GetRecallsWhole(List<Recall> listRecalls) {
			return _apiListRecalls==null ? listRecalls : Recalls.GetMultRecalls(listRecalls.Select(x => x.RecallNum).ToList());
		}

		private void gridRecalls_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Recall recall=(Recall)gridRecalls.ListGridRows[e.Row].Tag;
			Patient patient=Patients.GetPat(recall.PatNum);
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule: true);
			using FormRecallEdit formRecallEdit=new FormRecallEdit();
			formRecallEdit.RecallCur=GetRecallsWhole(new List<Recall> { recall }).FirstOrDefault();
			if(formRecallEdit.RecallCur==null) {
				MsgBox.Show(this,"This recall has been deleted.");
				_apiListRecalls?.Forget();
				FillGridRecalls();
				return;
			}
			using IDisposable saves=_apiListRecalls?.Saves();
			formRecallEdit.ShowDialog();
			if(formRecallEdit.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGridRecalls();
		}

		private void RemoveRecalls_Click() {
			if(gridRecalls.SelectedIndices.Length==0 
				|| !MsgBox.Show(this,MsgBoxButtons.OKCancel,"Change priority to normal for all selected recalls?")) 
			{
				return;
			}
			using IDisposable saves=_apiListRecalls?.Saves(isSeveral:true);
			List<Recall> listRecallsSelected=GetRecallsWhole(gridRecalls.SelectedIndices.Select(x => (Recall)gridRecalls.ListGridRows[x].Tag).ToList());
			try {
				for(int i=0;i<listRecallsSelected.Count;i++) {
					Recall recallOld=listRecallsSelected[i].Copy();
					listRecallsSelected[i].Priority=RecallPriority.Normal;
					Recalls.Update(listRecallsSelected[i],recallOld);//SP-RECALL: the OpenPMS API's updateRecall, which writes the security log entry
				}
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
			}
			FillGridRecalls();
		}

		private void MakeAppointment_Click() {
			if(!Security.IsAuthorized(EnumPermType.AppointmentCreate) || gridRecalls.SelectedIndices.Length==0) {
				return;
			}
			using IDisposable saves=_apiListRecalls?.Saves(isSeveral:true);
			List<Recall> listRecallsSelected=gridRecalls.SelectedIndices.Select(x => (Recall)gridRecalls.ListGridRows[x].Tag).ToList();
			for(int i=0;i<listRecallsSelected.Count;i++) {
				if(PatientAppointmentsL.IsReadThroughApi) {
					if(!TryMakeAppointmentRouted(listRecallsSelected[i])) {
						return;
					}
					continue;
				}
				Patient patient=Patients.GetPat(listRecallsSelected[i].PatNum);
				Patient patientMerged=AppointmentL.GetPatientMergePrompt(patient.PatNum);
				if(patientMerged!=null) {
					patient=patientMerged;
				}
				if(patient.PatStatus.In(PatientStatus.Archived,PatientStatus.Deceased)) {
					MsgBox.Show(this,"Appointments cannot be scheduled for "+patient.PatStatus.ToString().ToLower()+" patients.");
					return;
				}
				Family family=Patients.GetFamily(patient.PatNum);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
				List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
				Appointment appointment;
				try {
					appointment=AppointmentL.CreateRecallApt(patient,listInsPlans,listRecallsSelected[i].RecallNum,listInsSubs);
				}
				catch(ApplicationException ex) when(AppointmentCalls.IsOn()) {
					AppointmentL.ShowRecallRefusal(ex);
					return;
				}
				GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:new List<long>() { appointment.AptNum }, patNum:patient.PatNum, dateSelected:DateTime.Today);
			}
			FillGridRecalls();
		}

		///<summary>READS-APPT, part 7 d: the patient, and into whom they were merged, in one question that everybody who makes appointments may ask. The recall, the coverage and whether it is scheduled already the save looks at. False,
		///having said why, when no appointment was made: the other recalls wait then, as from the database.</summary>
		private bool TryMakeAppointmentRouted(Recall recall) {
			AppointmentsOfPatient appointmentsOfPatient=PatientAppointmentsL.Read(this,recall.PatNum);
			if(appointmentsOfPatient==null) {
				return false;
			}
			Patient patient=appointmentsOfPatient.Patient;
			Patient patientMerged=AppointmentL.GetPatientMergePrompt(appointmentsOfPatient.ListMergedInto);
			if(patientMerged!=null) {
				patient=patientMerged;
			}
			if(patient.PatStatus.In(PatientStatus.Archived,PatientStatus.Deceased)) {
				MsgBox.Show(this,"Appointments cannot be scheduled for "+patient.PatStatus.ToString().ToLower()+" patients.");
				return false;
			}
			Appointment appointment;
			try {
				appointment=AppointmentL.CreateRecallRouted(patient,recall.RecallNum,DateTime.MinValue,0).Appointment;
			}
			catch(ApplicationException ex) {
				AppointmentL.ShowRecallRefusal(ex);
				return false;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments,listPinApptNums:new List<long>() { appointment.AptNum },patNum:patient.PatNum,dateSelected:DateTime.Today);
			return true;
		}
		#endregion Recalls Tab
		
		private void gridMenuRight_click(object sender,System.EventArgs e) {
			ToolStripMenuItem toolStripMenuItem=(ToolStripMenuItem)sender;
			if(tabControl.SelectedIndex==0) {
				if(gridAppts.SelectedIndices.Length<=0) {
					return;
				}
				switch(menuApptsRightClick.Items.IndexOf(toolStripMenuItem)) {
					case 0:
						SelectPatient_Click(((Appointment)gridAppts.SelectedGridRows.Last().Tag).PatNum);
						break;
					case 1:
						if(gridAppts.SelectedIndices.Length==0) {
							MsgBox.Show(this,"Please select an appointment first.");
							return;
						}
						SeeChart_Click(((Appointment)gridAppts.SelectedGridRows.Last().Tag).PatNum);
						break;
					case 2:
						SendPinboard_Click();
						break;
					case 3:
						RemoveAppts_Click();
						break;
				}
			}
			else {//Recall tab selected
				if(gridRecalls.SelectedIndices.Length<=0) {
					return;
				}
				Recall recall=gridRecalls.SelectedIndices.Select(x => (Recall)gridRecalls.ListGridRows[x].Tag).ToList().FirstOrDefault();
				switch(menuRecallsRightClick.Items.IndexOf(toolStripMenuItem)) {
					case 0:
						SelectPatient_Click(recall.PatNum);
						break;
					case 1:
						if(gridRecalls.SelectedIndices.Length==0) {
							MsgBox.Show(this,"Please select a recall first first.");
							return;
						}
						SeeChart_Click(recall.PatNum);
						break;
					case 2:
						MakeAppointment_Click();
						break;
					case 3:
						RemoveRecalls_Click();
						break;
				}
			}
		}

		private void SelectPatient_Click(long patnum) {
			Patient patient=Patients.GetPat(patnum);//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule: true);
		}

		///<summary>If multiple patients are selected in the list, it will use the last patient to show the chart for.</summary>
		private void SeeChart_Click(long patnum) {
			Patient patient=Patients.GetPat(patnum); //If multiple selected, just use the last one.
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule: false); //Selects the patient in OpenPmsDental.
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:patient.PatNum);
		}

		private void butRefresh_Click(object sender,EventArgs e) {
			if(!ApiListWindow.IsReadThroughApi) {
				FillGridAppts();
				FillGridRecalls();
				return;
			}
			if(tabControl.SelectedIndex==1) {
				_apiListRecalls?.Forget();
				FillGridRecalls();
				return;
			}
			_apiListAppts?.Forget();
			FillGridAppts();
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if((tabControl.SelectedIndex==0 ? _apiListAppts?.SayIfLoading() : _apiListRecalls?.SayIfLoading())==true) {
				return;
			}
			_pagesPrinted=0;	
			_doPrintHeading=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.AsapList),PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle bounds=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string text;
			using Font headingFont=new Font("Arial",13,FontStyle.Bold);
			using Font subHeadingFont=new Font("Arial",10,FontStyle.Bold);
			int y=bounds.Top;
			int center=bounds.X+bounds.Width/2;
			#region printHeading
			int headingPrintH=0;
			if(!_doPrintHeading) {
				if(tabControl.SelectedIndex==0) {
					text=Lan.g(this,"ASAP Appointment List");
				}
				else {
					text=Lan.g(this,"ASAP Recall List");
				}
				g.DrawString(text,headingFont,Brushes.Black,center-g.MeasureString(text,headingFont).Width/2,y);
				//yPos+=(int)g.MeasureString(text,headingFont).Height;
				//text=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				//g.DrawString(text,subHeadingFont,Brushes.Black,center-g.MeasureString(text,subHeadingFont).Width/2,yPos);
				y+=25;
				_doPrintHeading=true;
				headingPrintH=y;
			}
			#endregion
			if(tabControl.SelectedIndex==0) {
				y=gridAppts.PrintPage(g,_pagesPrinted,bounds,headingPrintH);
			}
			else {
				y=gridRecalls.PrintPage(g,_pagesPrinted,bounds,headingPrintH);
			}
			_pagesPrinted++;
			if(y==-1) {
				e.HasMorePages=true;
			}
			else {
				e.HasMorePages=false;
			}
		}

		private void comboShowHygiene_SelectionChangeCommitted(object sender,EventArgs e) {
			if(_apiListAppts?.Shown!=null) {
				_apiListAppts.Redraw();
				return;
			}
			FillGridAppts();
		}
	
	}
}