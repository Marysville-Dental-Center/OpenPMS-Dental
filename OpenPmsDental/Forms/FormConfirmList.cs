/*=============================================================================================================
Open Dental GPL license Copyright (C) 2003  Jordan Sparks, DMD.  http://www.open-dent.com,  www.docsparks.com
See header in FormOpenDental.cs for complete text.  Redistributions must retain this text.
===============================================================================================================*/
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.Collections;
using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Email;
using CodeBase;
using System.Linq;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental{
///<summary></summary>
	public partial class FormConfirmList : FormODBase {
		///<summary>Will be set to true when form closes if user click Send to Pinboard.</summary>
		public bool IsPinClicked=false;
		private int _pagesPrinted;
		private DataTable _tableAddresses;
		private int _patientsPrinted;
		///<summary>This list of appointments displayed</summary>
		private DataTable _tableAppointments;
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		private List<Provider> _listProviders;
		private List<Def> _listDefsApptConfirmed;
		///<summary>READS-APPT: null while the list is read from the database.</summary>
		private ApiListWindow<DataTable> _apiList;
		///<summary>Of _tableAddresses, for the text on the postcards.</summary>
		private List<Appointment> _listAppointmentsAddresses;

		///<summary></summary>
		public FormConfirmList(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the row's menu offers a Call item for each of the patient's numbers (owner, 2026-11-30: all numbers).
			ClickToCall.AddToGrid(gridMain,x => _tableAppointments!=null && x>=0 && x<_tableAppointments.Rows.Count
				? ClickToCall.GetPatientTargets(PIn.Long(_tableAppointments.Rows[x]["PatNum"].ToString())) : null);
			Lan.F(this);
		}

		private void FormConfirmList_Load(object sender, System.EventArgs e) {
			List<string> listRecallOptions=new List<string>() {
				"All",
				"Recall Only",
				"Exclude Recall",
				"Hygiene Prescheduled"
			};
			comboShowRecall.Items.AddList(listRecallOptions);
			Cursor=Cursors.WaitCursor;
			comboShowRecall.SelectedIndex=0;//Default to show all.
			textDateFrom.Text=AddWorkDays(1,DateTime.Today).ToShortDateString();
			textDateTo.Text=AddWorkDays(2,DateTime.Today).ToShortDateString();
			comboProv.Items.Add(Lan.g(this,"All"));
			comboProv.SelectedIndex=0;
			_listProviders=Providers.GetDeepCopy(true);
			for(int i=0;i<_listProviders.Count;i++) {
				comboProv.Items.Add(_listProviders[i].GetLongDesc());
			}
			if(PrefC.GetBool(PrefName.EnterpriseApptList)){
				comboClinic.SetWithoutAll();
			}
			//textPostcardMessage.Text=PrefC.GetString(PrefName.ConfirmPostcardMessage");
			comboStatus.Items.Clear();
			comboViewStatus.Items.Clear();
			comboViewStatus.Items.Add(Lan.g(this,"None"),new Def());
			comboViewStatus.SelectedIndex=0;
			_listDefsApptConfirmed=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true);
			for(int i=0;i<_listDefsApptConfirmed.Count;i++){
				comboStatus.Items.Add(_listDefsApptConfirmed[i].ItemName);
				comboViewStatus.Items.Add(_listDefsApptConfirmed[i].ItemName,_listDefsApptConfirmed[i]);
			}
			if(!Security.IsAuthorized(EnumPermType.ApptConfirmStatusEdit,suppressMessage:true)) {//Suppress message because it would be very annoying to users.
				comboStatus.Enabled=false;
			}
			if(!Programs.IsEnabled(ProgramName.CallFire)) {
				butText.Enabled=false;
			}
			FillComboEmail();
			checkGroupFamilies.Checked=PrefC.GetBool(PrefName.ConfirmGroupByFamily);
			Cursor=Cursors.Default;
			Plugins.HookAddCode(this,"FormConfirmList.Load_End",butText);
		}

		///<summary>There is a bug in ODProgress.cs that forces windows that use a progress bar on load to go behind other applications. 
		///This is a temporary workaround until we decide how to address the issue.</summary>
		private void FormConfirmList_Shown(object sender,EventArgs e) {
			FillMain();
		}

		private void FillComboEmail() {
			long curUserNum=Security.CurUser.UserNum;
			List<EmailAddress> emailAddresses=EmailAddresses.GetEmailAddressesForComboBoxes(curUserNum);
			comboEmailFrom.Items.AddList(emailAddresses,(x)=>EmailAddresses.GetDisplayStringForComboBox(x,curUserNum));
			comboEmailFrom.SelectedIndex=0;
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

		private void SelectPatient_Click() {
			//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			long patNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]]["PatNum"].ToString());
			Patient patient=Patients.GetPat(patNum);
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule:true);
		}

		private void gridMain_MouseUp(object sender,MouseEventArgs e) {
			if(e.Button==MouseButtons.Right && gridMain.SelectedIndices.Length>0) {
				//To maintain legacy behavior we will use the last selected index if multiple are selected.
				Patient patient=Patients.GetLim(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]]["PatNum"].ToString()));
				toolStripMenuItemSelectPatient.Text=Lan.g(gridMain.TranslationName,"Select Patient")+" ("+patient.GetNameFL()+")";
			}
		}

		///<summary>If multiple patients are selected in UnchedList, will select the last patient to remain consistent with sending to pinboard behavior.</summary>
		private void SeeChart_Click() {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			//If multiple selected, just take the last one to remain consistent with SendPinboard_Click.
			long patNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[gridMain.SelectedIndices.Length-1]]["PatNum"].ToString());
			Patient patient=Patients.GetPat(patNum);
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule:false);
			GlobalFormOpenDental.GoToModule(EnumModuleType.Chart,patNum:patient.PatNum);
		}

		private void SendPinboard_Click() {
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select an appointment first.");
				return;
			}
			List<long> listAptNumsSelected=new List<long>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				listAptNumsSelected.Add(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
			}
			//This will send all appointments in listAptNumsSelected to the pinboard, and will select the patient attached to the last appointment.
			GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAptNumsSelected,dateSelected:DateTime.Today);
		}

		///<summary>Adds the specified number of work days, skipping saturday and sunday.</summary>
		private DateTime AddWorkDays(int days,DateTime date){
			DateTime dateTime=date;
			for(int i=0;i<days;i++){
				dateTime=dateTime.AddDays(1);
				//then, this part jumps to monday if on a sat or sun
				while(dateTime.DayOfWeek==DayOfWeek.Saturday || dateTime.DayOfWeek==DayOfWeek.Sunday){
					dateTime=dateTime.AddDays(1);
				}
			}
			return dateTime;
		}

		///<summary>Without this, a mistyped date showed every appointment before or after the other one, and the messages went to all of them.</summary>
		private bool AreDatesValid() {
			if(textDateFrom.IsValid() && textDateTo.IsValid()) {
				return true;
			}
			MsgBox.Show(this,"Please enter a valid date.");
			return false;
		}

		///<summary>FillMain was refused: the list on the screen is not the one of the dates in the boxes, or lacks what was just sent or set.</summary>
		private bool _isRefreshDue;
		///<summary>The list on the screen begins with the practice's first appointment.</summary>
		private bool _isWithoutFirstDate;

		///<summary>For E-mail, Text and Postcards, which go to the whole list when nobody is selected: a confirmation of every earlier appointment is never meant. Those who are selected are meant, whatever the dates. Says
		///what to do.</summary>
		private bool IsListToSend() {
			if(!AreDatesValid()) {
				return false;
			}
			if(gridMain.SelectedIndices.Length>0) {
				return true;
			}
			if(PIn.Date(textDateFrom.Text).Year<1880) {
				MsgBox.Show(this,"Please enter a first date.");
				return false;
			}
			if(_isRefreshDue || _isWithoutFirstDate) {//the date was corrected, and the list is still the one of before
				MsgBox.Show(this,"Please press Refresh first.");
				return false;
			}
			return true;
		}

		private void FillMain(){
			if(!AreDatesValid()) {
				_isRefreshDue=true;
				return;//the list that is there stays
			}
			_isRefreshDue=false;
			DateTime dateFrom=PIn.Date(textDateFrom.Text);
			_isWithoutFirstDate=dateFrom.Year<1880;
			DateTime dateTo=PIn.Date(textDateTo.Text);
			long provNum=0;
			if(comboProv.SelectedIndex!=0) {
				provNum=_listProviders[comboProv.SelectedIndex-1].ProvNum;
			}
			bool showRecalls=false;
			bool showNonRecalls=false;
			bool showHygienePrescheduled=false;
			if(comboShowRecall.SelectedIndex==0 || comboShowRecall.SelectedIndex==1) {//All or Recall Only
				showRecalls=true;
			}
			if(comboShowRecall.SelectedIndex==0 || comboShowRecall.SelectedIndex==2) {//All or Exclude Recalls
				showNonRecalls=true;
			}
			if(comboShowRecall.SelectedIndex==0 || comboShowRecall.SelectedIndex==3) {//All or Hygiene Prescheduled
				showHygienePrescheduled=true;
			}
			Def def=comboViewStatus.GetSelected<Def>();
			if(ApiListWindow.IsReadThroughApi) {
				if(_apiList==null) {
					_apiList=new ApiListWindow<DataTable>(gridMain,LayoutManager,"The Confirmation List",(x,y) => AppointmentLists.ReadConfirmations(y,x.Has("IsGroupedByFamily")),ShowTable,
						() => ShowTable(Appointments.MakeConfirmListTable()),x => PIn.Long(_tableAppointments.Rows[x]["AptNum"].ToString()),SetFamilyColors);
				}
				string kind=comboShowRecall.SelectedIndex switch { 1 => "Recall",2 => "NotRecall",3 => "HygienePrescheduled",_ => "" };
				_apiList.Ask(AppointmentLists.AskConfirmations(dateFrom,dateTo,provNum,ApiListWindow.GetClinicNum(comboClinic),def.DefNum,kind,checkGroupFamilies.Checked));
				return;
			}
			List<long> listClinicNums=comboClinic.ListClinicNumsLimit;
			ProgressWin progress=new ProgressWin();
			DataTable table=null;
			progress.ActionMain=() => table=Appointments.GetConfirmList(dateFrom,dateTo,provNum,listClinicNums,showRecalls,showNonRecalls,
				showHygienePrescheduled,def.DefNum,checkGroupFamilies.Checked);
			progress.ShowDialog();
			if(progress.IsCancelled){
				return;
			}
			int scrollVal=gridMain.ScrollValue;
			ShowTable(table);
			gridMain.ScrollValue=scrollVal;
		}

		private void ShowTable(DataTable table) {
			_tableAppointments=table;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col=new GridColumn(Lan.g("TableConfirmList","Date Time"),70);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","DateSched"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Patient"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Age"),30);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Contact"),150);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Addr/Ph Note"),100);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Status"),80);//confirmed
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Procs"),110);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Medical"),80);
			gridMain.Columns.Add(col);
			col=new GridColumn(Lan.g("TableConfirmList","Appt Note"),124);
			gridMain.Columns.Add(col);
			gridMain.ListGridRows.Clear();
			GridRow row;
			GridCell cell;
			for(int i=0;i<_tableAppointments.Rows.Count;i++) {
				Patient patient=new Patient {
					FName=PIn.String(_tableAppointments.Rows[i]["FName"].ToString()),
					Preferred=PIn.String(_tableAppointments.Rows[i]["Preferred"].ToString()),
					LName=PIn.String(_tableAppointments.Rows[i]["LName"].ToString()),
				};
				row=new GridRow();
				row.Cells.Add(PIn.DateT(_tableAppointments.Rows[i]["AptDateTime"].ToString()).ToString());
				row.Cells.Add(_tableAppointments.Rows[i]["dateSched"].ToString());
				row.Cells.Add(patient.GetNameLF());
				row.Cells.Add(_tableAppointments.Rows[i]["age"].ToString());
				row.Cells.Add(_tableAppointments.Rows[i]["contactMethod"].ToString());
				row.Cells.Add(_tableAppointments.Rows[i]["AddrNote"].ToString());
				row.Cells.Add(_tableAppointments.Rows[i]["confirmed"].ToString());
				row.Cells.Add(_tableAppointments.Rows[i]["ProcDescript"].ToString());
				cell=new GridCell(_tableAppointments.Rows[i]["medNotes"].ToString());
				cell.ColorText=Color.Red;
				row.Cells.Add(cell);
				row.Cells.Add(_tableAppointments.Rows[i]["Note"].ToString());
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void grid_CellClick(object sender, OpenPmsDental.UI.ODGridClickEventArgs e) {
			//row selected before this event triggered
			SetFamilyColors();
			comboStatus.SelectedIndex=-1;
		}

		private void SetFamilyColors(){
			if(gridMain.SelectedIndices.Length!=1){
				for(int i=0;i<gridMain.ListGridRows.Count;i++){
					gridMain.ListGridRows[i].ColorText=Color.Black;
				}
				gridMain.Invalidate();
				return;
			}
			long guarantor=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[0]]["Guarantor"].ToString());
			int famCount=0;
			for(int i=0;i<gridMain.ListGridRows.Count;i++){
				if(PIn.Long(_tableAppointments.Rows[i]["Guarantor"].ToString())==guarantor){
					famCount++;
					gridMain.ListGridRows[i].ColorText=Color.Red;
				}
				else{
					gridMain.ListGridRows[i].ColorText=Color.Black;
				}
			}
			if(famCount==1){//only the highlighted patient is red at this point
				gridMain.ListGridRows[gridMain.SelectedIndices[0]].ColorText=Color.Black;
			}
			gridMain.Invalidate();
		}

		private void grid_Click(object sender,EventArgs e) {
			
		}

		private void grid_CellDoubleClick(object sender, OpenPmsDental.UI.ODGridClickEventArgs e) {
			Cursor=Cursors.WaitCursor;
			long aptNum=PIn.Long(_tableAppointments.Rows[e.Row]["AptNum"].ToString());
			Patient patient=Patients.GetPat(PIn.Long(_tableAppointments.Rows[e.Row]["PatNum"].ToString()));
			GlobalFormOpenDental.PatientSelected(patient,isRefreshCurModule:true);
			using IDisposable saves=_apiList?.Saves();
			using FormApptEdit formApptEdit=new FormApptEdit(aptNum);
			formApptEdit.PinIsVisible=true;
			formApptEdit.ShowDialog();
			if(formApptEdit.PinClicked) {//set from inside form.
				SendPinboard_Click();//Whatever they double clicked on will still be selected, just fire the event.
				DialogResult=DialogResult.OK;
			}
			else {
				FillMain();
			}
			for(int i=0;i<_tableAppointments.Rows.Count;i++){
				if(PIn.Long(_tableAppointments.Rows[i]["AptNum"].ToString())==aptNum){
					gridMain.SetSelected(i,true);
				}
			}
			SetFamilyColors();
			Cursor=Cursors.Default;
		}

		private void comboStatus_SelectionChangeCommitted(object sender, System.EventArgs e) {
			if(gridMain.SelectedIndices.Length==0){
				return;//because user could never initiate this action.
			}
			if(comboStatus.SelectedIndex==-1) {
				return;//User selected the comboBox but deslected after not selecting a value.
			}
			using IDisposable saves=_apiList?.Saves();
			Appointment appointment;
			Cursor=Cursors.WaitCursor;
			long[] longArrayAptNumsSelected=new long[gridMain.SelectedIndices.Length];
			for(int i=0;i<gridMain.SelectedIndices.Length;i++){
				longArrayAptNumsSelected[i]=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString());
			}
			if(AppointmentCalls.IsOn()) {//MA-ROUTE-APPT: all of them in one save
				Routed_SetConfirmed(longArrayAptNumsSelected,_listDefsApptConfirmed[comboStatus.SelectedIndex].DefNum,AppointmentConfirmPlace.ConfirmationList);
			}
			for(int i=0;i<gridMain.SelectedIndices.Length && !AppointmentCalls.IsOn();i++){
				appointment=Appointments.GetOneApt(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
				if(appointment==null) {
					continue;//Deleted since the list was filled.
				}
				Appointment appointmentOld=appointment.Copy();
				int idxSelected=comboStatus.SelectedIndex;
				Appointments.SetConfirmed(appointment,_listDefsApptConfirmed[idxSelected].DefNum);//as on the schedule: times and the group note on arrival
				appointment.Confirmed=_listDefsApptConfirmed[idxSelected].DefNum;//over the Middle Tier the copy here is not changed
				if(appointment.Confirmed!=appointmentOld.Confirmed) {
					//Log confirmation status changes.
					SecurityLogs.MakeLogEntry(EnumPermType.ApptConfirmStatusEdit,appointment.PatNum,Lans.g(this,"Appointment confirmation status changed from")+" "
						+Defs.GetName(DefCat.ApptConfirmed,appointmentOld.Confirmed)+" "+Lans.g(this,"to")+" "+Defs.GetName(DefCat.ApptConfirmed,appointment.Confirmed)
						+" "+Lans.g(this,"from the confirmation list")+".",appointment.AptNum,appointmentOld.DateTStamp);
				}
			}
			FillMain();
			//reselect all the apts
			for(int i=0;i<_tableAppointments.Rows.Count;i++){
				for(int j=0;j<longArrayAptNumsSelected.Length;j++){
					if(PIn.Long(_tableAppointments.Rows[i]["AptNum"].ToString())==longArrayAptNumsSelected[j]){
						gridMain.SetSelected(i,true);
					}
				}
			}
			SetFamilyColors();
			comboStatus.SelectedIndex=-1;
			Cursor=Cursors.Default;
		}

		///<summary>MA-ROUTE-APPT: the status for all of them in one save, with their times, group notes and entries. A refusal is shown, and false returned.</summary>
		private bool Routed_SetConfirmed(IReadOnlyCollection<long> listAptNums,long defNum,AppointmentConfirmPlace appointmentConfirmPlace) {
			return AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				AppointmentSaves.ConfirmMany(listAptNums,defNum,appointmentConfirmPlace);
			});
		}

		private void butReport_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
				return;
			}
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			if(_tableAppointments.Rows.Count==0) {
				MessageBox.Show(Lan.g(this,"There are no appointments in the list.  Must have at least one to run report."));
				return;
			}
			long[] longArrayAptNums;
			if(gridMain.SelectedIndices.Length==0) {
				longArrayAptNums=new long[_tableAppointments.Rows.Count];
				for(int i = 0;i<longArrayAptNums.Length;i++) {
					longArrayAptNums[i]=PIn.Long(_tableAppointments.Rows[i]["AptNum"].ToString());
				}
			}
			else {
				longArrayAptNums=new long[gridMain.SelectedIndices.Length];
				for(int i = 0;i<longArrayAptNums.Length;i++) {
					longArrayAptNums[i]=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString());
				}
			}
			using FormRpConfirm formRpConfirm=new FormRpConfirm(longArrayAptNums);
			formRpConfirm.ShowDialog();
		}

		private void butLabels_Click(object sender,System.EventArgs e) {
			if(_apiList?.SayIfLoading()==true) {
				return;
			}
			if(_tableAppointments.Rows.Count==0) {
				MessageBox.Show(Lan.g(this,"There are no appointments in the list.  Must have at least one to print."));
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				for(int i = 0;i<_tableAppointments.Rows.Count;i++) {
					gridMain.SetSelected(i,true);
				}
			}
			List<long> listAptNums=new List<long>();
			for(int i = 0;i<gridMain.SelectedIndices.Length;i++) {
				listAptNums.Add(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
			}
			if(!ReadAddresses(listAptNums)) {
				return;
			}
			_pagesPrinted=0;
			_patientsPrinted=0;
			Margins margins = new Margins(0,0,0,0);
			PrinterL.TryPreview(pdLabels_PrintPage,
				PrintedItem.Of(PrintedKind.ConfirmationLabels),
				PrintSituation.LabelSheet,
				margins,
				PrintoutOrigin.AtMargin,
				totalPages:(int)Math.Ceiling((double)_tableAddresses.Rows.Count/30)
			);
		}

		///<summary>The addresses of the appointments, and the appointments as they are now. False, having said why, when they cannot be read.</summary>
		private bool ReadAddresses(List<long> listAptNums) {
			bool isGrouped=checkGroupFamilies.Checked;
			if(!ApiListWindow.IsReadThroughApi) {
				_tableAddresses=Appointments.GetAddrTable(listAptNums,isGrouped);
				_listAppointmentsAddresses=Appointments.GetMultApts(_tableAddresses.Select().Select(x => PIn.Long(x["AptNum"].ToString())).ToList());
				return true;
			}
			return TryReadFromApi(() => (_tableAddresses,_listAppointmentsAddresses)=AppointmentLists.GetAddresses(listAptNums,isGrouped));
		}

		///<summary>The appointments chosen as they are now, for the messages about them: the list can be older. Null, having said why, when they cannot be read.</summary>
		private List<Appointment> GetAppointmentsForMessages() {
			List<long> listAptNums=gridMain.SelectedIndices.Select(x => PIn.Long(_tableAppointments.Rows[x]["AptNum"].ToString())).ToList();
			if(!ApiListWindow.IsReadThroughApi) {
				return Appointments.GetMultApts(listAptNums);//Get all appointments with one query rather than looping.
			}
			List<Appointment> listAppointments=null;
			return TryReadFromApi(() => listAppointments=AppointmentLists.GetForMessages(listAptNums)) ? listAppointments : null;
		}

		///<summary>Those chosen whose appointment was deleted since the list was read are chosen no more, before the messages are made: left out only when its turn came, the last of a family left the
		///family's other appointments to the message of the next family. False, having said why, when nobody is left.</summary>
		private bool LeaveOutDeleted(List<Appointment> listAppointments) {
			for(int i=gridMain.SelectedIndices.Length-1;i>=0;i--) {
				int index=gridMain.SelectedIndices[i];
				long aptNum=PIn.Long(_tableAppointments.Rows[index]["AptNum"].ToString());
				if(!listAppointments.Exists(x => x.AptNum==aptNum)) {
					gridMain.SetSelected(index,false);
				}
			}
			if(gridMain.SelectedIndices.Length>0) {
				return true;
			}
			Cursor=Cursors.Default;
			MsgBox.Show(this,"The appointments were deleted meanwhile. No message was sent.");
			_apiList?.Forget();
			FillMain();
			return false;
		}

		///<summary>The message went out, and the API did not save the status: without this staff would send it again.</summary>
		private void ShowNotMarked(List<string> listNames) {
			if(listNames.Count>0) {
				MessageBox.Show(this,Lan.g(this,"These patients got their message, but the status of their appointments was not saved. Set it in the list, and do not send the message again:")
					+"\r\n"+string.Join("\r\n",listNames.Distinct()));
			}
		}

		private string GetNameOfRow(int index) {
			return PIn.String(_tableAppointments.Rows[index]["LName"].ToString())+", "+PIn.String(_tableAppointments.Rows[index]["FName"].ToString());
		}

		private static void EnterEmailsSent(int count) {
			if(count<=0) {
				return;
			}
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="EmailsSent",List="Confirmation",Count=count },
				() => SecurityLogs.MakeLogEntry(EnumPermType.EmailSend,0,"Confirmation Emails Sent: "+count));
		}

		private bool TryReadFromApi(Action action) {
			string error=null;
			ProgressWin progressWin=new ProgressWin();
			progressWin.ActionMain=() => {
				try {
					action();
				}
				catch(OpenPmsDentalBusiness.Api.ApiException ex) {
					error=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(error!=null) {
				MessageBox.Show(this,error);
			}
			return error==null && !progressWin.IsCancelled;
		}

		///<summary>Changes made to printing confirmation postcards need to be made in FormRecallList.butPostcards_Click() as well.</summary>
		private void butPostcards_Click(object sender,System.EventArgs e) {
			if(_apiList?.SayIfLoading()==true || !IsListToSend()) {
				return;
			}
			if(_tableAppointments.Rows.Count==0) {
				MessageBox.Show(Lan.g(this,"There are no appointments in the list.  Must have at least one to print."));
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				ContactMethod contactMethod;
				for(int i=0;i<_tableAppointments.Rows.Count;i++) {
					contactMethod=(ContactMethod)PIn.Long(_tableAppointments.Rows[i]["PreferConfirmMethod"].ToString());
					if(contactMethod!=ContactMethod.Mail && contactMethod!=ContactMethod.None) {
						continue;
					}
					gridMain.SetSelected(i,true);
				}
			}
			List<long> listAptNums=new List<long>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				listAptNums.Add(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
			}
			if(listAptNums.Count==0) {
				MsgBox.Show(this,"No postcards necessary because contact method is not set to Mail for anyone in the list.");
				return;
			}
			if(!ReadAddresses(listAptNums)) {
				return;
			}
			_pagesPrinted=0;
			_patientsPrinted=0;
			PaperSize paperSize;
			PrintoutOrientation printoutOrientation=PrintoutOrientation.Default;
			if(PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet)==1) {
				paperSize=new PaperSize("Postcard",500,700);
				printoutOrientation=PrintoutOrientation.Landscape;
			}
			else if(PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet)==3) {
				paperSize=new PaperSize("Postcard",850,1100);
			}
			else {//4
				paperSize=new PaperSize("Postcard",850,1100);
				printoutOrientation=PrintoutOrientation.Landscape;
			}
			int totalPages=((int)Math.Ceiling((double)_tableAddresses.Rows.Count/(double)PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet)));
			Margins margins = new Margins(0,0,0,0);
			bool isDialogOk=PrinterL.TryPreview(pdCards_PrintPage,
				PrintedItem.Of(PrintedKind.ConfirmationPostcards),
				PrintSituation.Postcard,
				margins,
				PrintoutOrigin.AtMargin,
				paperSize,
				printoutOrientation,
				totalPages
			);
			if(!isDialogOk) { //dialog result not OK, postcards weren't sent to the printer.
				return;
			}
			List<Commlog> listCommlogs=new List<Commlog>();
			for(int i=0;i<_tableAddresses.Rows.Count;i++) { //loop through the address table and create commlog entries for all selected.
				Commlog commlog=new Commlog();
				commlog.CommDateTime=DateTime.Now;
				commlog.Mode_=CommItemMode.Mail;
				commlog.Note="Confirmation postcard printed for "+_tableAddresses.Rows[i]["LName"].ToString()
						+", "+_tableAddresses.Rows[i]["FName"].ToString()+"\r\n"+_tableAddresses.Rows[i]["Address"].ToString()+"\r\n";
				if(_tableAddresses.Rows[i]["Address2"].ToString()!="") {
					commlog.Note+=_tableAddresses.Rows[i]["Address2"].ToString()+"\r\n";
				}
				commlog.Note+=_tableAddresses.Rows[i]["City"].ToString()+", "
				+_tableAddresses.Rows[i]["State"].ToString()+"   "
				+_tableAddresses.Rows[i]["Zip"].ToString()+"\r\n";
				commlog.PatNum=PIn.Long(_tableAddresses.Rows[i]["PatNum"].ToString());
				commlog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.MISC);
				commlog.SentOrReceived=CommSentOrReceived.Sent;
				commlog.UserNum=Security.CurUser.UserNum;
				listCommlogs.Add(commlog);
			}
			CommlogL.TryRecord(listCommlogs,CommlogOrigin.Postcard,Lan.g(this,"The postcards are printed, but their commlogs were not made:"));
		}

		///<summary>raised for each page to be printed.</summary>
		private void pdLabels_PrintPage(object sender, PrintPageEventArgs ev){
			int totalPages=(int)Math.Ceiling((double)_tableAddresses.Rows.Count/30);
			Graphics g=ev.Graphics;
			float yPos=75;
			float xPos=50;
			string text="";
			while(yPos<1000 && _patientsPrinted<_tableAddresses.Rows.Count){
				if(checkGroupFamilies.Checked && _tableAddresses.Rows[_patientsPrinted]["famList"].ToString()!="") {
					text=_tableAddresses.Rows[_patientsPrinted]["guarLName"].ToString()+" "+Lan.g(this,"Household")+"\r\n";
				}
				else {
					text=_tableAddresses.Rows[_patientsPrinted]["FName"].ToString()+" "
						+_tableAddresses.Rows[_patientsPrinted]["MiddleI"].ToString()+" "
						+_tableAddresses.Rows[_patientsPrinted]["LName"].ToString()+"\r\n";
				}
				text+=_tableAddresses.Rows[_patientsPrinted]["Address"].ToString()+"\r\n";
				if(_tableAddresses.Rows[_patientsPrinted]["Address2"].ToString()!=""){
					text+=_tableAddresses.Rows[_patientsPrinted]["Address2"].ToString()+"\r\n";
				}
				text+=_tableAddresses.Rows[_patientsPrinted]["City"].ToString()+", "
					+_tableAddresses.Rows[_patientsPrinted]["State"].ToString()+"   "
					+_tableAddresses.Rows[_patientsPrinted]["Zip"].ToString()+"\r\n";
				Rectangle rectangle=new Rectangle((int)xPos,(int)yPos,275,100);
				using Font font=new Font(FontFamily.GenericSansSerif,11);
				PrinterL.FitText(text,font,Brushes.Black,rectangle,new StringFormat(),g);
				//reposition for next label
				xPos+=275;
				if(xPos>850){//drop a line
					xPos=50;
					yPos+=100;
				}
				_patientsPrinted++;
			}
			_pagesPrinted++;
			if(_pagesPrinted>=totalPages){
				ev.HasMorePages=false;
				_pagesPrinted=0;//because it has to print again from the print preview
				_patientsPrinted=0;
			}
			else{
				ev.HasMorePages=true;
			}
			g.Dispose();
		}

		///<summary>raised for each page to be printed.</summary>
		private void pdCards_PrintPage(object sender, PrintPageEventArgs ev){
			int totalPages=(int)Math.Ceiling((double)_tableAddresses.Rows.Count/(double)PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet));
			Graphics g=ev.Graphics;
			int yAdjust=(int)(PrefC.GetDouble(PrefName.RecallAdjustDown)*100);
			int xAdjust=(int)(PrefC.GetDouble(PrefName.RecallAdjustRight)*100);
			float yPos=0+yAdjust;//these refer to the upper left origin of each postcard
			float xPos=0+xAdjust;
			const int bottomPageMargin=100;
			string postcardMessage;
			List<Appointment> listAppointments=_listAppointmentsAddresses;
			while(yPos<ev.PageBounds.Height-bottomPageMargin && _patientsPrinted<_tableAddresses.Rows.Count){
				//Return Address--------------------------------------------------------------------------
				if(PrefC.GetBool(PrefName.RecallCardsShowReturnAdd)){
					if(!PrefC.HasClinicsEnabled || PIn.Long(_tableAddresses.Rows[_patientsPrinted]["ClinicNum"].ToString())==0) {//No clinics or no clinic selected for this appt
						postcardMessage=PrefC.GetString(PrefName.PracticeTitle)+"\r\n";
						using Font font=new Font(FontFamily.GenericSansSerif,9,FontStyle.Bold);
						g.DrawString(postcardMessage,font,Brushes.Black,xPos+45,yPos+60);
						postcardMessage=PrefC.GetString(PrefName.PracticeAddress)+"\r\n";
						if(PrefC.GetString(PrefName.PracticeAddress2)!="") {
							postcardMessage+=PrefC.GetString(PrefName.PracticeAddress2)+"\r\n";
						}
						postcardMessage+=PrefC.GetString(PrefName.PracticeCity)+",  "+PrefC.GetString(PrefName.PracticeST)+"  "+PrefC.GetString(PrefName.PracticeZip)+"\r\n";
						string phone=PrefC.GetString(PrefName.PracticePhone);
						if(phone.Length==10) {
							postcardMessage+=TelephoneNumbers.ReFormat(phone);
						}
						else {//any other phone format
							postcardMessage+=phone;
						}
					}
					else {//Clinics enabled and clinic selected
						Clinic clinic=Clinics.GetClinic(PIn.Long(_tableAddresses.Rows[_patientsPrinted]["ClinicNum"].ToString()));
						postcardMessage=clinic.Description+"\r\n";
						using Font font=new Font(FontFamily.GenericSansSerif,9,FontStyle.Bold);
						g.DrawString(postcardMessage,font,Brushes.Black,xPos+45,yPos+60);
						postcardMessage=clinic.Address+"\r\n";
						if(clinic.Address2!="") {
							postcardMessage+=clinic.Address2+"\r\n";
						}
						postcardMessage+=clinic.City+",  "+clinic.State+"  "+clinic.Zip+"\r\n";
						string phone=clinic.Phone;
						if(phone.Length==10) {
							postcardMessage+=TelephoneNumbers.ReFormat(phone);
						}
						else {//any other phone format
							postcardMessage+=phone;
						}
					}
					using Font fontReturn=new Font(FontFamily.GenericSansSerif,8);
					g.DrawString(postcardMessage,fontReturn,Brushes.Black,xPos+45,yPos+75);
				}
				//Body text-------------------------------------------------------------------------------
				string famList=_tableAddresses.Rows[_patientsPrinted]["famList"].ToString();
				if(checkGroupFamilies.Checked	&& famList!=""){
					postcardMessage=PrefC.GetString(PrefName.ConfirmPostcardFamMessage);
					postcardMessage=postcardMessage.Replace("[FamilyApptList]",famList);
				}
				//Body text, single card-------------------------------------------------------------------
				else{
					Patient patient=new Patient();
					patient.FName=PIn.String(_tableAddresses.Rows[_patientsPrinted]["FName"].ToString());
					patient.Preferred=PIn.String(_tableAddresses.Rows[_patientsPrinted]["Preferred"].ToString());
					patient.ClinicNum=PIn.Long(_tableAddresses.Rows[_patientsPrinted]["ClinicNum"].ToString());
					long aptNum=PIn.Long(_tableAddresses.Rows[_patientsPrinted]["AptNum"].ToString());
					Appointment appt=listAppointments.Find(x => x.AptNum==aptNum);
					if(appt==null) {
						_patientsPrinted++;//else it came back to this one for ever
						continue;//Skipping this confirmation if appointment was deleted, very unlikely to happen.
					}
					postcardMessage=PatComm.BuildConfirmMessage(ContactMethod.Mail,patient,appt);
				}
				using Font fontBody=new Font(FontFamily.GenericSansSerif,10);
				RectangleF rectangleF=new RectangleF(xPos+45,yPos+180,250,190);
				g.DrawString(postcardMessage,fontBody,Brushes.Black,rectangleF);
				//Patient's Address-----------------------------------------------------------------------
				if(checkGroupFamilies.Checked	&& _tableAddresses.Rows[_patientsPrinted]["famList"].ToString()!="")//print family card
				{
					postcardMessage=_tableAddresses.Rows[_patientsPrinted]["guarLName"].ToString()+" "+Lan.g(this,"Household")+"\r\n";
				}
				else{//print single card
					postcardMessage=_tableAddresses.Rows[_patientsPrinted]["FName"].ToString()+" "
						+_tableAddresses.Rows[_patientsPrinted]["MiddleI"].ToString()+" "
						+_tableAddresses.Rows[_patientsPrinted]["LName"].ToString()+"\r\n";
				}
				postcardMessage+=_tableAddresses.Rows[_patientsPrinted]["Address"].ToString()+"\r\n";
					if(_tableAddresses.Rows[_patientsPrinted]["Address2"].ToString()!=""){
						postcardMessage+=_tableAddresses.Rows[_patientsPrinted]["Address2"].ToString()+"\r\n";
					}
					postcardMessage+=_tableAddresses.Rows[_patientsPrinted]["City"].ToString()+", "
						+_tableAddresses.Rows[_patientsPrinted]["State"].ToString()+"   "
						+_tableAddresses.Rows[_patientsPrinted]["Zip"].ToString()+"\r\n";
				using Font fontAddress=new Font(FontFamily.GenericSansSerif,11);
				g.DrawString(postcardMessage,fontAddress,Brushes.Black,xPos+320,yPos+240);
				if(PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet)==1){
					//Setting it to this value will cause it to break out of the while loop.
					yPos=ev.PageBounds.Height-bottomPageMargin;
				}
				else if(PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet)==3){
					yPos+=366;
				}
				else{//4
					xPos+=550;
					if(xPos>1000){
						xPos=0+xAdjust;
						yPos+=425;
					}
				}
				_patientsPrinted++;
			}//while
			_pagesPrinted++;
			if(_pagesPrinted==totalPages){
				ev.HasMorePages=false;
				_pagesPrinted=0;
				_patientsPrinted=0;
			}
			else{
				ev.HasMorePages=true;
			}
		}

		private void butRefresh_Click(object sender, System.EventArgs e) {
			if(!AreDatesValid()) {
				return;
			}
			_apiList?.Forget();
			FillMain();
		}

		private void butSetStatus_Click(object sender, System.EventArgs e) {
			/*if(comboStatus.SelectedIndex==-1){
				return;
			}
			int[] originalRecalls=new int[tbMain.SelectedIndices.Length];
			for(int i=0;i<tbMain.SelectedIndices.Length;i++){
				originalRecalls[i]=((RecallItem)MainAL[tbMain.SelectedIndices[i]]).RecallNum;
				Recalls.UpdateStatus(
					((RecallItem)MainAL[tbMain.SelectedIndices[i]]).RecallNum,
					Defs.Short[(int)DefCat.RecallUnschedStatus][comboStatus.SelectedIndex].DefNum);
				//((RecallItem)MainAL[tbMain.SelectedIndices[i]]).up
			}
			FillMain();
			for(int i=0;i<tbMain.MaxRows;i++){
				for(int j=0;j<originalRecalls.Length;j++){
					if(originalRecalls[j]==((RecallItem)MainAL[i]).RecallNum){
						tbMain.SetSelected(i,true);
					}
				}
			}*/
		}

		///<summary>OS-EMAIL: asks the OpenPMS API which selected rows it would skip for a confirmation e-mail (checkEmailRecipients, Purpose
		///Confirmation; the guarantor's address when families are grouped), deselects them and shows them with their reasons. False, having said why,
		///when nothing is to be sent: the API could not be asked or refused, or every selected row is skipped.</summary>
		private bool CheckEmailRecipients() {
			string columnPatNum=checkGroupFamilies.Checked ? "Guarantor" : "PatNum";
			string columnEmail=checkGroupFamilies.Checked ? "guarEmail" : "email";
			List<EmailRecipient> listRecipients=new List<EmailRecipient>();
			for(int i=0;i<gridMain.SelectedIndices.Length;i++) {
				DataRow dataRow=_tableAppointments.Rows[gridMain.SelectedIndices[i]];
				long patNum=PIn.Long(dataRow[columnPatNum].ToString());
				string address=dataRow[columnEmail].ToString();
				if(listRecipients.Exists(x => x.PatNum==patNum && string.Equals(x.Address,address,StringComparison.OrdinalIgnoreCase))) {
					continue;//A family's guarantor is asked about once.
				}
				listRecipients.Add(new EmailRecipient { PatNum=patNum,Address=address,
					Name=dataRow["FName"].ToString()+" "+dataRow["LName"].ToString() });
			}
			List<EmailRecipientSkipped> listSkipped;
			Cursor=Cursors.WaitCursor;
			try {
				listSkipped=EmailRecipients.CheckBeforeSend(EmailPurpose.Confirmation,listRecipients);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Default;
				string message=ex.Code==EmailApiClient.CodeUnsubscribePageNotSet ? EmailRecipients.GetUnsubscribePageNotSetText() : ex.Message;
				MessageBox.Show(this,Lan.g(this,"No e-mail was sent.")+"\r\n"+message,Text);
				return false;
			}
			Cursor=Cursors.Default;
			if(listSkipped.Count==0) {
				return true;
			}
			for(int i=gridMain.SelectedIndices.Length-1;i>=0;i--) {
				DataRow dataRow=_tableAppointments.Rows[gridMain.SelectedIndices[i]];
				if(EmailRecipients.IsSkipped(listSkipped,PIn.Long(dataRow[columnPatNum].ToString()),dataRow[columnEmail].ToString())) {
					gridMain.SetSelected(gridMain.SelectedIndices[i],false);
				}
			}
			bool isAllSkipped=gridMain.SelectedIndices.Length==0;
			using FormEmailSkipped formEmailSkipped=new FormEmailSkipped(listSkipped,Lan.g(this,"Confirmation"),
				isAllSkipped ? EmailSkippedWhen.AllSkipped : EmailSkippedWhen.BeforeSending);
			formEmailSkipped.ShowDialog();
			return !isAllSkipped;
		}

		private void butEmail_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)){
				return;
			}
			if(_apiList?.SayIfLoading()==true || !IsListToSend()) {
				return;
			}
			if(gridMain.ListGridRows.Count==0) {
				MsgBox.Show(this,"There are no Patients in the table.  Must have at least one.");
				return;
			}
			if(!EmailAddresses.ExistsValidEmail()) {
				MsgBox.Show(this,"You need to enter an SMTP server name in e-mail setup before you can send e-mail.");
				return;
			}
			if(PrefC.GetLong(PrefName.ConfirmStatusEmailed)==0) {
				MsgBox.Show(this,"No 'Status for e-mailed confirmation' set in the Setup Confirmation window.");
				return;
			}
			if(comboEmailFrom.GetSelected<EmailAddress>() is null) {
				MsgBox.Show(this,"No valid email address is selected.");
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {
				ContactMethod contactMethod;
				for(int i=0;i<_tableAppointments.Rows.Count;i++) {
					contactMethod=(ContactMethod)PIn.Int(_tableAppointments.Rows[i][checkGroupFamilies.Checked?"guarPreferConfirmMethod":"PreferConfirmMethod"].ToString());
					if(contactMethod!=ContactMethod.Email) {
						continue;
					}
					if(_tableAppointments.Rows[i]["confirmed"].ToString()==Defs.GetName(DefCat.ApptConfirmed,PrefC.GetLong(PrefName.ConfirmStatusEmailed))) {//Already confirmed by email
						continue;
					}
					if(_tableAppointments.Rows[i][checkGroupFamilies.Checked?"guarEmail":"email"].ToString()=="") {
						continue;
					}
					gridMain.SetSelected(i,true);
				}
				if(gridMain.SelectedIndices.Length==0) {
					MsgBox.Show(this,"Confirmations have been sent to all patients of email type who also have an email address entered.");
					return;
				}
			}
			else {//deselect the ones that do not have email addresses specified
				int skipped=0;
				for(int i=gridMain.SelectedIndices.Length-1;i>=0;i--) {
					if(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarEmail":"email"].ToString()=="") {
						skipped++;
						gridMain.SetSelected(gridMain.SelectedIndices[i],false);
					}
				}
				if(gridMain.SelectedIndices.Length==0) {
					MsgBox.Show(this,"None of the selected patients had email addresses entered.");
					return;
				}
				if(skipped>0) {
					MessageBox.Show(Lan.g(this,"Selected patients skipped due to missing email addresses: ")+skipped.ToString());
				}
			}
			//OS-EMAIL: the OpenPMS API says first which patients it would skip (unsubscribed or opted out, Do Not Contact, no or invalid address);
			//they are deselected and shown.
			if(!CheckEmailRecipients()) {
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Send email to all of the selected patients?")) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			EmailMessage emailMessage;
			List<EmailRecipientSkipped> listSkippedSending=new List<EmailRecipientSkipped>();
			string confirmationMessage="";
			List<long> listPatNumsSelected=new List<long>();
			List<long> listPatNumsFailed=new List<long>();
			EmailAddress emailAddressChosen=comboEmailFrom.GetSelected<EmailAddress>();
			int countSent=0;
			List<string> listNamesNotMarked=new List<string>();
			string errors="";
			string familyApptList="";
			List<long> listAptNumsToUpdate=new List<long>();
			List<Appointment> listAppointments=GetAppointmentsForMessages();
			if(listAppointments==null) {
				Cursor=Cursors.Default;
				return;
			}
			if(!LeaveOutDeleted(listAppointments)) {
				return;
			}
			using IDisposable saves=_apiList?.Saves(isSeveral:true);//the rows stay while they are gone through
			for(int i=0;i<gridMain.SelectedIndices.Length;i++){				
				Patient patient=new Patient();
				patient.FName=PIn.String(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["FName"].ToString());
				patient.Preferred=PIn.String(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["Preferred"].ToString());
				patient.ClinicNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["ClinicNum"].ToString());
				long aptNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString());
				Appointment appt=listAppointments.Find(x => x.AptNum==aptNum);
				if(appt==null) {
					continue;//Skipping this confirmation if appointment was deleted, very unlikely to happen.
				}
				if(checkGroupFamilies.Checked) {//build the list of appointments a family has scheduled
					if(i==gridMain.SelectedIndices.Length-1 
						|| _tableAppointments.Rows[gridMain.SelectedIndices[i]]["Guarantor"].ToString()!=_tableAppointments.Rows[gridMain.SelectedIndices[i+1]]["Guarantor"].ToString()) 
					{
						if(familyApptList!=""){
							familyApptList+="\r\n"+PatComm.BuildAppointmentMessage(patient,appt);
							//continue with sending an email, because there are no more family members
						}
					}
					else if(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["Guarantor"].ToString()==_tableAppointments.Rows[gridMain.SelectedIndices[i+1]]["Guarantor"].ToString()) {
						listAptNumsToUpdate.Add(aptNum);
						familyApptList+=(familyApptList!=""?"\r\n":"")+PatComm.BuildAppointmentMessage(patient,appt);
						continue;//skip sending emails to anyone that isn't the guarantor or isn't a single patient
					}
				}
				listAptNumsToUpdate.Add(aptNum);
				emailMessage=new EmailMessage();
				long clinicNum=Clinics.ClinicNum;
				EmailAddress emailAddress=emailAddressChosen;//of this patient's clinic: the first one's was kept for all who came after
				emailMessage.PatNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"Guarantor":"PatNum"].ToString());
				emailMessage.ToAddress=_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarEmail":"email"].ToString();//Could be guarantor email.
				if(emailAddress.EmailAddressNum==0) { //clinic/practice default
					clinicNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarClinicNum":"ClinicNum"].ToString());
					emailAddress=EmailAddresses.GetByClinic(clinicNum);
				}
				emailAddress=EmailAddresses.OverrideSenderAddressClinical(emailAddress,clinicNum); //Use clinic's Email Sender Address Override, if present
				emailMessage.FromAddress=emailAddress.GetFrom();				
				emailMessage.Subject=PrefC.GetString(PrefName.ConfirmEmailSubject);
				listPatNumsSelected.Add(emailMessage.PatNum);
				if(checkGroupFamilies.Checked && familyApptList!="") {
					confirmationMessage=PrefC.GetString(PrefName.ConfirmPostcardFamMessage);
					confirmationMessage=confirmationMessage.Replace("[FamilyApptList]",familyApptList);
					familyApptList="";
				}
				else {
					confirmationMessage=PatComm.BuildConfirmMessage(ContactMethod.Email,patient,appt);
				}
				emailMessage.BodyText=EmailMessages.FindAndReplacePostalAddressTag(confirmationMessage,clinicNum);
				emailMessage.MsgDateTime=DateTime.Now;
				emailMessage.SentOrReceived=EmailSentOrReceived.Sent;
				emailMessage.MsgType=EmailMessageSource.Confirmation;
				try {
					EmailMessages.SendEmail(emailMessage,emailAddress,EmailPurpose.Confirmation);
				}
				catch(EmailSendRefusedException ex) when(ex.IsRecipientSkipped) {
					//Its state changed since the check: shown with the others at the end, the same way; its appointments are not marked.
					listSkippedSending.Add(EmailRecipients.FromRefusal(ex,emailMessage.ToAddress,patient.GetNameFirstOrPreferred()));
					listAptNumsToUpdate.Clear();
					continue;
				}
				catch(EmailSendRefusedException ex) when(ex.IsUnsubscribePageNotSet) {
					Cursor=Cursors.Default;
					MessageBox.Show(this,ex.Message,Text);
					ShowNotMarked(listNamesNotMarked);
					EnterEmailsSent(countSent);
					FillMain();
					return;
				}
				catch (Exception ex){
					listPatNumsFailed.Add(emailMessage.PatNum);
					//NAMES-2 (record-names-2.md, section 6.1): the patient's reference, named in the message box.
					string errorLine="Message not sent to "+RecordReferenceText.Of(RecordKind.Patient,emailMessage.PatNum)+":  "+ex.Message;
					if(!errors.Contains(errorLine)) {//unique messages only.
						errors+=(errorLine+"\r\n");
					}
					listAptNumsToUpdate.Clear();//Not sent, so these must not be marked with the next message that is.
					continue;
				}
				countSent++;
				if(AppointmentCalls.IsOn()) {
					if(!Routed_SetConfirmed(listAptNumsToUpdate,PrefC.GetLong(PrefName.ConfirmStatusEmailed),AppointmentConfirmPlace.ConfirmationListMessage)) {
						listNamesNotMarked.Add(GetNameOfRow(gridMain.SelectedIndices[i]));
					}
					listAptNumsToUpdate.Clear();
				}
				for(int j=0; j<listAptNumsToUpdate.Count; j++) {
					Appointment apptToUpdate=Appointments.GetOneApt(listAptNumsToUpdate[j]);
					if(apptToUpdate==null) {
						continue;//Deleted since the list was filled.
					}
					Appointments.SetConfirmed(apptToUpdate,PrefC.GetLong(PrefName.ConfirmStatusEmailed));
				}
				listAptNumsToUpdate.Clear();
			}
			Cursor=Cursors.Default;
			ShowNotMarked(listNamesNotMarked);
			EnterEmailsSent(countSent);//before the questions: No to the details left the entry out
			if(listSkippedSending.Count>0) {
				using FormEmailSkipped formEmailSkipped=new FormEmailSkipped(listSkippedSending,Lan.g(this,"Confirmation"),EmailSkippedWhen.WhileSending);
				formEmailSkipped.ShowDialog();
			}
			if(listPatNumsFailed.Count>0 && listPatNumsFailed.Count==listPatNumsSelected.Count){ //all failed; a family has one message
				//no need to refresh
				if(DialogResult.Yes != MessageBox.Show(Lan.g(this,"All emails failed. Possibly due to invalid email addresses, a loss of connectivity, or a firewall blocking communication.  Would you like to see additional details?"),"",MessageBoxButtons.YesNo)){
					return;
				}
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(StoredTextNamer.ForMessage(errors));//NAMES-2
				msgBoxCopyPaste.ShowDialog();
				return;
			}
			else if(listPatNumsFailed.Count>0){//if some failed
				FillMain();
				gridMain.SetAll(false);
				//reselect only the failed ones
				for(int i=0;i<_tableAppointments.Rows.Count;i++) { //table.Rows.Count=grid.Rows.Count
					long patNum=PIn.Long(_tableAppointments.Rows[i][checkGroupFamilies.Checked?"Guarantor":"PatNum"].ToString());//who the message was for
					if(listPatNumsFailed.Contains(patNum)) {
						gridMain.SetSelected(i,true);
					}
				}
				if(DialogResult.Yes != MessageBox.Show(Lan.g(this,"Some emails failed to send.  All failed email confirmations have been selected in the confirmation list.  Would you like to see additional details?"),"",MessageBoxButtons.YesNo)) {
					return;
				}
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(StoredTextNamer.ForMessage(errors));//NAMES-2
				msgBoxCopyPaste.ShowDialog();
				return;
			}
			//none failed
			FillMain();
			gridMain.SetAll(false);
			//reselect the original list 
			for(int i=0;i<_tableAppointments.Rows.Count;i++) {
				long patNum=PIn.Long(_tableAppointments.Rows[i][checkGroupFamilies.Checked?"Guarantor":"PatNum"].ToString());
				if(listPatNumsSelected.Contains(patNum)) {
					gridMain.SetSelected(i,true);
				}
			}
		}

		private void butText_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.TextMessageSend)) {
				return;
			}
			long patNum;
			string wirelessPhone;
			YN YNtxtMsgOk;
			if(_apiList?.SayIfLoading()==true || !IsListToSend()) {
				return;
			}
			if(gridMain.ListGridRows.Count==0) {
				MsgBox.Show(this,"There are no Patients in the table.  Must have at least one.");
				return;
			}
			if(PrefC.GetLong(PrefName.ConfirmStatusTextMessaged)==0) {
				MsgBox.Show(this,"You need to set a status for text message confirmations in the Confirmation Setup window.");
				return;
			}
			if(gridMain.SelectedIndices.Length==0) {//None selected. Select all of type text that are not yet confirmed by text message.
				ContactMethod contactMethod;
				for(int i=0;i<_tableAppointments.Rows.Count;i++) {
					contactMethod=(ContactMethod)PIn.Int(_tableAppointments.Rows[i][checkGroupFamilies.Checked?"guarPreferConfirmMethod":"PreferConfirmMethod"].ToString());
					if(contactMethod!=ContactMethod.TextMessage) {
						continue;
					}
					if(_tableAppointments.Rows[i]["confirmed"].ToString()==Defs.GetName(DefCat.ApptConfirmed,PrefC.GetLong(PrefName.ConfirmStatusTextMessaged))) {//Already confirmed by text
						continue;
					}
					if(!_tableAppointments.Rows[i]["contactMethod"].ToString().StartsWith("Text:")) {//Check contact method
						continue;
					}
					gridMain.SetSelected(i,true);
				}
				if(gridMain.SelectedIndices.Length==0) {
					MsgBox.Show(this,"All patients of text message type have been sent confirmations.");
					return;
				}
			}
			//deselect the ones that do not have text messages specified or are not OK to send texts to or have already been texted
			int skipped=0;
			for(int i=gridMain.SelectedIndices.Length-1;i>=0;i--) {
				wirelessPhone=_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarWirelessPhone":"WirelessPhone"].ToString();
				if(wirelessPhone=="") {//Check for wireless number
					skipped++;
					gridMain.SetSelected(gridMain.SelectedIndices[i],false);
					continue;
				}
				YNtxtMsgOk=(YN)PIn.Int(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarTxtMsgOK":"TxtMsgOk"].ToString());
				if(YNtxtMsgOk==YN.Unknown	&& PrefC.GetBool(PrefName.TextMsgOkStatusTreatAsNo)) {//Check if OK to text
					skipped++;
					gridMain.SetSelected(gridMain.SelectedIndices[i],false);
					continue;
				}
				if(YNtxtMsgOk==YN.No){//Check if OK to text
					skipped++;
					gridMain.SetSelected(gridMain.SelectedIndices[i],false);
					continue;
				}
			}
			if(gridMain.SelectedIndices.Length==0) {
				MsgBox.Show(this,"None of the selected patients have wireless phone numbers and are OK to text.");
				return;
			}
			if(skipped>0) {
				MessageBox.Show(Lan.g(this,"Selected patients skipped: ")+skipped.ToString());
			}
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Send text message to all of the selected patients?")) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			FormTxtMsgEdit formTxtMsgEdit=new FormTxtMsgEdit();
			string confirmationMessage="";
			string familyApptList="";
			List<long> listAptNums=new List<long>();
			//Appointment apt;
			List<Appointment> listAppointments=GetAppointmentsForMessages();
			if(listAppointments==null) {
				Cursor=Cursors.Default;
				return;
			}
			if(!LeaveOutDeleted(listAppointments)) {
				return;
			}
			List<string> listNamesNotMarked=new List<string>();
			using IDisposable saves=_apiList?.Saves(isSeveral:true);//the rows stay while they are gone through
			for(int i=0;i<gridMain.SelectedIndices.Length;i++){
				Patient patient=new Patient();
				patient.FName=PIn.String(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["FName"].ToString());
				patient.Preferred=PIn.String(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["Preferred"].ToString());
				patient.ClinicNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["ClinicNum"].ToString());
				patient.PriProv=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["PriProv"].ToString());
				long aptNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString());
				Appointment appt=listAppointments.Find(x => x.AptNum==aptNum);
				if(appt==null) {
					continue;//Skipping this confirmation if appointment was deleted, very unlikely to happen.
				}
				if(checkGroupFamilies.Checked) {//build the list of appointments a family has scheduled
					if(i==gridMain.SelectedIndices.Length-1 
						|| _tableAppointments.Rows[gridMain.SelectedIndices[i]]["Guarantor"].ToString()!=_tableAppointments.Rows[gridMain.SelectedIndices[i+1]]["Guarantor"].ToString()) 
					{
						if(familyApptList!=""){
							familyApptList+="\r\n"+PatComm.BuildAppointmentMessage(patient,appt);
							//continue with sending an email, because there are no more family members
						}
					}
					else if(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["Guarantor"].ToString()==_tableAppointments.Rows[gridMain.SelectedIndices[i+1]]["Guarantor"].ToString()) {
						listAptNums.Add(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
						familyApptList+=(familyApptList!=""?"\r\n":"")+PatComm.BuildAppointmentMessage(patient,appt);
						continue;//skip sending emails to anyone that isn't the guarantor or isn't a single patient
					}
				}
				listAptNums.Add(PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]]["AptNum"].ToString()));
				patNum=PIn.Long(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"Guarantor":"PatNum"].ToString());
				wirelessPhone=PIn.String(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarWirelessPhone":"WirelessPhone"].ToString());
				YNtxtMsgOk=((YN)PIn.Int(_tableAppointments.Rows[gridMain.SelectedIndices[i]][checkGroupFamilies.Checked?"guarTxtMsgOK":"TxtMsgOk"].ToString()));
				if(checkGroupFamilies.Checked && familyApptList!="") {
					confirmationMessage=PrefC.GetString(PrefName.ConfirmTextFamMessage);
					confirmationMessage=confirmationMessage.Replace("[FamilyApptList]",familyApptList);
					familyApptList="";
				}
				else {
					confirmationMessage=PatComm.BuildConfirmMessage(ContactMethod.TextMessage,patient,appt);
				}
				List<long> listAptNumsInMessage=listAptNums;
				listAptNums=new List<long>();//Each message marks only its own appointments, and none when it was not sent.
				if(formTxtMsgEdit.SendText(patNum,wirelessPhone,confirmationMessage,YNtxtMsgOk)) {
					if(AppointmentCalls.IsOn()) {
						if(!Routed_SetConfirmed(listAptNumsInMessage,PrefC.GetLong(PrefName.ConfirmStatusTextMessaged),AppointmentConfirmPlace.ConfirmationListMessage)) {
							listNamesNotMarked.Add(GetNameOfRow(gridMain.SelectedIndices[i]));
						}
						listAptNumsInMessage=new List<long>();
					}
					for(int j=0; j<listAptNumsInMessage.Count; j++) {
						long aptNumOld=listAptNumsInMessage[j];
						long confirmStatusNew=PrefC.GetLong(PrefName.ConfirmStatusTextMessaged);
						Appointment appointmentOld = Appointments.GetOneApt(aptNumOld);
						if(appointmentOld==null) {
							continue;//Deleted since the list was filled.
						}
						long confirmStatusOld=appointmentOld.Confirmed;
						Appointments.SetConfirmed(appointmentOld,confirmStatusNew);
						if(confirmStatusNew!=confirmStatusOld) {
							//Log confirmation status changes.
							SecurityLogs.MakeLogEntry(EnumPermType.ApptConfirmStatusEdit,patNum,
								Lans.g(this,"Appointment confirmation status automatically changed from")+" "
								+Defs.GetName(DefCat.ApptConfirmed,confirmStatusOld)+" "+Lans.g(this,"to")+" "+Defs.GetName(DefCat.ApptConfirmed,confirmStatusNew)
								+" "+Lans.g(this,"from the confirmation list")+".",aptNumOld,appointmentOld.DateTStamp);
						}
					}
				}
				else {//There was an exception thrown in FormTME.SendText() meaning something went wrong.  Give the user an option to stop sending messages.
					if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"There was an error sending, do you want to continue sending messages?")) {
						break;
					}
				}
			}
			ShowNotMarked(listNamesNotMarked);
			FillMain();
			Cursor=Cursors.Default;
		}

		private void CheckGroupFamilies_Click(object sender,EventArgs e) {
			FillMain();
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			/*if(  textDaysPast.errorProvider1.GetError(textDaysPast)!=""
				|| textDaysFuture.errorProvider1.GetError(textDaysFuture)!="")
			{
				MessageBox.Show(Lan.g(this,"Please fix data entry errors first."));
				return;
			}
			Prefs.Cur.PrefName="RecallDaysPast";
			Prefs.Cur.ValueString=textDaysPast.Text;
			Prefs.UpdateCur();
			Prefs.Cur.PrefName="RecallDaysFuture";
			Prefs.Cur.ValueString=textDaysFuture.Text;
			Prefs.UpdateCur();
			DataValid.SetInvalid(InvalidTypes.Prefs);*/
		}

		private void butPrint_Click(object sender,EventArgs e) {
			if(!AreDatesValid() || _apiList?.SayIfLoading()==true) {
				return;
			}
			_pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(PrintedKind.ConfirmationList),PrintoutOrientation.Landscape);
		}

		private void pd_PrintPage(object sender,System.Drawing.Printing.PrintPageEventArgs e) {
			Rectangle rectangle=e.MarginBounds;
			//new Rectangle(50,40,800,1035);//Some printers can handle up to 1042
			Graphics g=e.Graphics;
			string headerText;
			using Font fontHeading=new Font("Arial",13,FontStyle.Bold);
			using Font fontSubHeading=new Font("Arial",10,FontStyle.Bold);
			int yPos=rectangle.Top;
			int center=rectangle.X+rectangle.Width/2;
			#region printHeading
			if(!_isHeadingPrinted) {
				headerText=Lan.g(this,"Confirmation List");
				g.DrawString(headerText,fontHeading,Brushes.Black,center-g.MeasureString(headerText,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(headerText,fontHeading).Height;
				headerText=textDateFrom.Text+" "+Lan.g(this,"to")+" "+textDateTo.Text;
				g.DrawString(headerText,fontSubHeading,Brushes.Black,center-g.MeasureString(headerText,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
			#endregion
			yPos=gridMain.PrintPage(g,_pagesPrinted,rectangle,_heightHeadingPrint);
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