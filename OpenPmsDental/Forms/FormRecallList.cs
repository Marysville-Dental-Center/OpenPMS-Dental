using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	///<summary></summary>
	public partial class FormRecallList:FormODBase {
		private int pagesPrinted;
		private DataTable _tableAddress;
		private int patientsPrinted;
		private DataTable _tableRecalls;
		private bool _isHeadingPrinted;
		private int _heightHeadingPrint;
		///<summary>Short list, for the two combo boxes.</summary>
		private List<Provider> _listProviders;
		///<summary>Default starting offset from Date Since for Date Stop.</summary>
		private const int _reactDateStopOffset=-36;

		///<summary>Each tab should have an ODGrid set as the tag, returns the grid attached to the currently selected tab.</summary>
		private GridOD _grid { get { return (GridOD)tabControl.SelectedTab.Tag; } }

		///<summary>Returns the PatNum of the first selected row in the corresponding grid.  Can return 0.</summary>
		private long _patNumCur {
			get {
				if(_grid==gridReminders){
					if(_grid.SelectedTag<Recalls.RecallRecent>()!=null){
						return _grid.SelectedTag<Recalls.RecallRecent>().PatNum;
					}
				}
				else if(_grid.SelectedTag<PatRowTag>()!=null){
					return _grid.SelectedTag<PatRowTag>().PatNum;
				}
				return 0;
			}
		}

		private bool IsRecallGridSelected() {
			return _grid==gridRecalls;
		}

		private bool IsReactivationGridSelected() {
			return _grid==gridReactivations;
		}

		private bool IsReminderGridSelected() {
			return _grid==gridReminders;
		}

		private bool DoGroupFamilies() {
			return (IsRecallGridSelected() && checkGroupFamiliesRecalls.Checked) || (IsReactivationGridSelected() && checkGroupFamiliesReact.Checked);
		}
		
		///<summary></summary>
		public FormRecallList(){
			InitializeComponent();// Required for Windows Form Designer support
			InitializeLayoutManager();
			//CRM-3c (docs/specs/click-to-call.md): the row's menu offers a Call item for each of the patient's numbers (owner, 2026-11-30: all numbers).
			ClickToCall.AddToGrid(gridRecalls,x => x>=0 && x<gridRecalls.ListGridRows.Count && gridRecalls.ListGridRows[x].Tag is PatRowTag patRowTag ? ClickToCall.GetPatientTargets(patRowTag.PatNum) : null);
			ClickToCall.AddToGrid(gridReactivations,x => x>=0 && x<gridReactivations.ListGridRows.Count && gridReactivations.ListGridRows[x].Tag is PatRowTag patRowTag ? ClickToCall.GetPatientTargets(patRowTag.PatNum) : null);
			gridRecalls.ContextMenuStrip=menuRightClick;
			gridRecalls.DoAddGridItemsToContextMenuStrip=true;
			gridReminders.ContextMenuStrip=menuRightClick;
			gridReminders.DoAddGridItemsToContextMenuStrip=true;
			gridReactivations.ContextMenuStrip=menuRightClick;
			gridReactivations.DoAddGridItemsToContextMenuStrip=true;
			if(!PrefC.GetBool(PrefName.ShowFeatureReactivations)) {
				tabControl.Controls.Remove(tabPageReactivations);
			}
			Lan.F(this);
		}

		private void FormRecallList_Load(object sender, System.EventArgs e) {
			if(ODBuild.IsDebug()) {
				butECards.Visible=true;
			}
			checkGroupFamiliesRecalls.Checked=PrefC.GetBool(PrefName.RecallGroupByFamily);
			checkGroupFamiliesReact.Checked=PrefC.GetBool(PrefName.ReactivationGroupByFamily);
			#region Fill Sort Types
			comboSortRecalls.Items.AddEnums<RecallListSort>();
			comboSortRecalls.SelectedIndex=0;
			comboSortReact.Items.AddEnums<ReactivationListSort>();
			comboSortReact.SelectedIndex=0;
			#endregion Fill Sort Types
			#region Fill Number Reminders and Reactivations
			comboShowReminders.IncludeAll=true;
			comboShowReactivate.IncludeAll=true;
			int maxReactivationNums=PrefC.GetInt(PrefName.ReactivationCountContactMax);
			for(int i=0;i<=6;i++) {
				if(i==6) {
					comboShowReminders.Items.Add("6+",(RecallListShowNumberReminders)(i+1));
				}
				else{
					comboShowReminders.Items.Add(i.ToString(),(RecallListShowNumberReminders)(i+1));
				}
				if(maxReactivationNums>-1 && maxReactivationNums<(i+1)) {
					continue; //pref doesn't allow us more contacts than this anyway
				}
				if(i==6) {
					comboShowReactivate.Items.Add("6+",(RecallListShowNumberReminders)(i+1));
					continue;
				}
				comboShowReactivate.Items.Add(i.ToString(),(RecallListShowNumberReminders)(i+1));
				
			}
			comboShowReminders.IsAllSelected=true;
			comboShowReactivate.IsAllSelected=true;
			#endregion Fill Number Reminders and Reactivations
			#region Set Recall Dates
			int daysPast=PrefC.GetInt(PrefName.RecallDaysPast);
			int daysFuture=PrefC.GetInt(PrefName.RecallDaysFuture);
			//since this is the selected tab on load the datePicker load event will fire before this load event we need to overwrite the defaults
			if(daysPast==-1) {
				datePickerRecalls.SetDateTimeFrom(DateTime.MinValue);
			}
			else {
				datePickerRecalls.SetDateTimeFrom(DateTime.Today.AddDays(-daysPast));
			}
			if(daysFuture==-1) {
				datePickerRecalls.SetDateTimeTo(DateTime.MinValue);
			}
			else {
				datePickerRecalls.SetDateTimeTo(DateTime.Today.AddDays(daysFuture));
			}
			#endregion Set Recall Dates
			#region Set Reactivation Dates
			int daysSince=PrefC.GetInt(PrefName.ReactivationDaysPast);
			//set the default, datePicker load event will fire when the tab is selected and fill from and to dates with the defaults
			if(daysSince==-1) {
				datePickerReact.DefaultDateTimeFrom=DateTime.MinValue;
				datePickerReact.DefaultDateTimeTo=DateTime.MinValue;
			}
			else {
				datePickerReact.DefaultDateTimeFrom=DateTime.Today.AddDays(-daysSince).AddMonths(_reactDateStopOffset);
				datePickerReact.DefaultDateTimeTo=DateTime.Today.AddDays(-daysSince);
			}
			#endregion Set Reactivation Dates
			#region Set Reminder Dates
			//set the default, datePicker load event will fire when the tab is selected and fill from and to dates with the defaults
			datePickerRemind.DefaultDateTimeFrom=DateTime.Today.AddMonths(-1);
			datePickerRemind.DefaultDateTimeTo=DateTime.Today;
			#endregion Set Reminder Dates
			#region Providers
			_listProviders=Providers.GetDeepCopy(isShort:true);
			comboProviderRecalls.IncludeAll=true;
			comboProviderRecalls.Items.AddList(_listProviders,x => x.GetLongDesc());
			comboProviderRecalls.IsAllSelected=true;
			comboProviderReact.IncludeAll=true;
			comboProviderReact.Items.AddList(_listProviders,x => x.GetLongDesc());
			comboProviderReact.IsAllSelected=true;
			#endregion Providers
			if(PrefC.GetBool(PrefName.EnterpriseApptList)){
				comboClinicRecalls.SetWithoutAll();
			}
			#region Sites
			if(PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
				labelSiteRecalls.Visible=false;
				comboSiteRecalls.Visible=false;
				labelSiteReact.Visible=false;
				comboSiteReact.Visible=false;
			}
			else {
				List<Site> listSites=Sites.GetDeepCopy();
				comboSiteRecalls.IncludeAll=true;
				comboSiteRecalls.Items.AddList(listSites,x => x.Description);
				comboSiteRecalls.IsAllSelected=true;
				comboSiteReact.IncludeAll=true;
				comboSiteReact.Items.AddList(listSites,x => x.Description);
				comboSiteReact.IsAllSelected=true;
			}
			#endregion Sites
			#region Unscheduled Statuses
			List<Def> listDefsRecallUnschedStatus=Defs.GetDefsForCategory(DefCat.RecallUnschedStatus,true);
			comboSetStatusRecalls.Items.AddDefNone();
			comboSetStatusRecalls.Items.AddDefs(listDefsRecallUnschedStatus);
			comboSetStatusReact.Items.AddDefNone();
			comboSetStatusReact.Items.AddDefs(listDefsRecallUnschedStatus);
			#endregion Unscheduled Statuses
			#region Billing Types
			comboBillingTypes.IncludeAll=true;
			comboBillingTypes.Items.AddDefs(Defs.GetDefsForCategory(DefCat.BillingTypes));
			comboBillingTypes.IsAllSelected=true;
			#endregion Billing Types
			#region Recall Types
			comboRecallTypes.IncludeAll=true;
			string recallTypesShowingPref=PrefC.GetString(PrefName.RecallTypesShowingInList);
			List<RecallType> listRecallTypes=null;
			if(string.IsNullOrEmpty(recallTypesShowingPref)) {
				listRecallTypes=RecallTypes.GetDeepCopy();
			}
			else {
				listRecallTypes=RecallTypes.GetWhere(x => recallTypesShowingPref.Split(',').Contains(x.RecallTypeNum.ToString()));
			}
			comboRecallTypes.Items.AddList(listRecallTypes,x => x.Description);
			comboRecallTypes.IsAllSelected=true;
			#endregion Recall Types
			FillComboEmail();
		}
		///<summary>Due to a bug in ODProgress.cs load methods that spawn progress bars must be moved into the Shown() event to prevent the form from popping up behind the main program. (this seems like an old irrelevant note)</summary>
		private void FormRecallList_Shown(object sender,EventArgs e) {
			FillRecalls();
			Plugins.HookAddCode(this,"FormRecallList.Load_End",_tableRecalls);
		}

		private long GetSiteNumRecalls() {
			return PrefC.GetBool(PrefName.EasyHidePublicHealth) || comboSiteRecalls.IsAllSelected ? 0 : comboSiteRecalls.GetSelectedKey<Site>(x => x.SiteNum);
		}

		/// <summary> Gets the main recall table list </summary>
		private DataTable GetRecallTable(){//long clinicNum, long siteNum, long maxReminders){
			long siteNum=GetSiteNumRecalls();
			long maxReminders=PrefC.GetLong(PrefName.RecallMaxNumberReminders);
			//If dateTimeTo is blank, default to DateTime.MaxValue.
			return Recalls.GetRecallList(datePickerRecalls.GetDateTimeFrom(),datePickerRecalls.GetDateTimeTo(true),checkGroupFamiliesRecalls.Checked,
				comboProviderRecalls.GetSelectedProvNum(),comboClinicRecalls.ListClinicNumsLimit,siteNum,comboSortRecalls.GetSelected<RecallListSort>(),
				comboShowReminders.GetSelected<RecallListShowNumberReminders>(),maxReminders,doShowReminded:checkIncludeReminded.Checked,
				listRecallTypes:comboRecallTypes.GetListSelected<RecallType>());
		}

		private void FillCurGrid(){
			if(IsRecallGridSelected()){
				FillRecalls();
				return;
			}
			if(IsReminderGridSelected()){
				FillGridReminders();
				return;
			}
			if(IsReactivationGridSelected()){
				FillReactivationGrid();
			}
		}

		private void FillComboEmail() {
			comboEmailFromReact.Items.Clear();
			comboEmailFromRecalls.Items.Clear();
			long curUserNum=Security.CurUser.UserNum;
			//Excludes any email addresses that are associated to a clinic or are the default practice and are not associated with the current user.
			List<EmailAddress> listEmailAdresses=EmailAddresses.GetEmailAddressesForComboBoxes(curUserNum);
			comboEmailFromReact.Items.AddList(listEmailAdresses,x=>EmailAddresses.GetDisplayStringForComboBox(x,curUserNum));
			comboEmailFromRecalls.Items.AddList(listEmailAdresses,x=>EmailAddresses.GetDisplayStringForComboBox(x,curUserNum));
			comboEmailFromReact.SetSelected(0);
			comboEmailFromRecalls.SetSelected(0);
		}

		///<summary>Shows a progress window and fills the main Recall List grid. Goes to database.</summary>
		private void FillRecalls() {
			//Verification
			if(!datePickerRecalls.IsValid()) {
				return;
			}
			if(IsReadThroughApi) {
				Reads_AskRecalls();
				return;
			}
			//remember which recallnums were selected
			List<PatRowTag> listPatRowTagsSelected=gridRecalls.SelectedTags<PatRowTag>();
			Cursor=Cursors.WaitCursor;
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => _tableRecalls=GetRecallTable();
			progressOD.ShowDialog();
			if(progressOD.IsCancelled){
				return;
			}
			ShowRecalls(_tableRecalls);
			for(int i=0;i<gridRecalls.ListGridRows.Count;i++) {
				if(listPatRowTagsSelected.Any(x => x.PriKeyNum==((PatRowTag)gridRecalls.ListGridRows[i].Tag).PriKeyNum)) {
					gridRecalls.SetSelected(i,true);
				}
			}
			Cursor=Cursors.Default;
		}

		///<summary>The rows, from the database or from the OpenPMS API, which leaves out by itself those whose types do not conflict.</summary>
		private void ShowRecalls(DataTable tableRecalls) {
			_tableRecalls=tableRecalls;
			bool isConflictingChecked=checkShowConflictingTypes.Checked && !IsReadThroughApi;
			gridRecalls.BeginUpdate();
			gridRecalls.Columns.Clear();
			List<DisplayField> listDisplayFields=DisplayFields.GetForCategory(DisplayFieldCategory.RecallList);
			//Web Sched was removed. Databases migrated from Open Dental can still have a 'WebSched' display field row, which is left in place but not shown.
			listDisplayFields.RemoveAll(x => x.InternalName=="WebSched");
			GridColumn col;
			for(int i=0;i<listDisplayFields.Count;i++) {
				col=new GridColumn(string.IsNullOrEmpty(listDisplayFields[i].Description)?listDisplayFields[i].InternalName:listDisplayFields[i].Description,listDisplayFields[i].ColumnWidth) { Tag=listDisplayFields[i].InternalName };
				if(listDisplayFields[i].InternalName.In("Due Date","LastRemind")) {
					col.SortingStrategy=GridSortingStrategy.DateParse;
					col.TextAlign=HorizontalAlignment.Center;
				}
				else if(listDisplayFields[i].InternalName.In("Age","#Remind")) {
					col.SortingStrategy=GridSortingStrategy.AmountParse;
					col.TextAlign=HorizontalAlignment.Right;
				}
				gridRecalls.Columns.Add(col);
			}
			gridRecalls.ListGridRows.Clear();
			GridRow row;
			List<long> listConflictingPatNums=new List<long>();
			if(isConflictingChecked) {
				listConflictingPatNums=Recalls.GetConflictingPatNums(_tableRecalls.Rows.OfType<DataRow>().Select(x => PIn.Long(x["PatNum"].ToString())).ToList());
			}
			for(int i=0;i<_tableRecalls.Rows.Count;i++) {
				long patNum=PIn.Long(_tableRecalls.Rows[i]["PatNum"].ToString());
				if(isConflictingChecked) {
					//If the RecallType checkbox is checked, show patients with future scheduled appointments that have conflicting recall appointments.
					//Ex. A patient is scheduled for a perio recall but their recall type is set to prophy
					if(!listConflictingPatNums.Contains(patNum)) {
						//The patient does not have any conflicting recall type.
						//Continue since we don't want to show them when the RecallTypes checkbox is checked. 
						continue;
					}
					long recallTypeNum=PIn.Long(_tableRecalls.Rows[i]["RecallTypeNum"].ToString());
					if(!RecallTypes.IsSpecialRecallType(recallTypeNum)) {
						//Make sure recall type is Perio or Prophy
						continue;
					}
				}
				row=new GridRow();
				List<String> listInternalNames=listDisplayFields.Select(x => x.InternalName).ToList();
				for(int j=0; j<listInternalNames.Count;j++) {
					switch(listInternalNames[j]){
						case "Due Date":
							row.Cells.Add(_tableRecalls.Rows[i]["dueDate"].ToString());
							break;
						case "Patient":
							row.Cells.Add(_tableRecalls.Rows[i]["patientName"].ToString());
							break;
						case "Age":
							row.Cells.Add(_tableRecalls.Rows[i]["age"].ToString());
							break;
						case "Type":
							row.Cells.Add(_tableRecalls.Rows[i]["recallType"].ToString());
							break;
						case "Interval":
							row.Cells.Add(_tableRecalls.Rows[i]["recallInterval"].ToString());
							break;
						case "#Remind":
							row.Cells.Add(_tableRecalls.Rows[i]["numberOfReminders"].ToString());
							break;
						case "LastRemind":
							row.Cells.Add(_tableRecalls.Rows[i]["dateLastReminder"].ToString());
							break;
						case "Contact":
							row.Cells.Add(_tableRecalls.Rows[i]["contactMethod"].ToString());
							break;
						case "Status":
							row.Cells.Add(_tableRecalls.Rows[i]["status"].ToString());
							break;
						case "Note":
							row.Cells.Add(_tableRecalls.Rows[i]["Note"].ToString());
							break;
						case "BillingType":
							row.Cells.Add(_tableRecalls.Rows[i]["billingType"].ToString());
							break;
						case "Carrier Name":
							row.Cells.Add(_tableRecalls.Rows[i]["CarrierName"].ToString());
							break;
					}
				}
				PatRowTag patRowTag=new PatRowTag();
				patRowTag.PatNum=patNum;
				patRowTag.PatientName=_tableRecalls.Rows[i]["patientName"].ToString();
				patRowTag.PriKeyNum=PIn.Long(_tableRecalls.Rows[i]["RecallNum"].ToString());
				patRowTag.StatusDefNum=PIn.Long(_tableRecalls.Rows[i]["RecallStatus"].ToString());
				patRowTag.NumReminders=PIn.Int(_tableRecalls.Rows[i]["numberOfReminders"].ToString());
				patRowTag.Email=PIn.String(_tableRecalls.Rows[i]["Email"].ToString());
				patRowTag.ContactMethodRecallPref=PIn.Enum<ContactMethod>(_tableRecalls.Rows[i]["PreferRecallMethod"].ToString());
				patRowTag.GuarantorNum=PIn.Long(_tableRecalls.Rows[i]["Guarantor"].ToString());
				patRowTag.ClinicNum=PIn.Long(_tableRecalls.Rows[i]["ClinicNum"].ToString());
				patRowTag.DateDue=PIn.Date(_tableRecalls.Rows[i]["dueDate"].ToString());
				patRowTag.WirelessPhone=PIn.String(_tableRecalls.Rows[i]["WirelessPhone"].ToString());
				row.Tag=patRowTag;
				gridRecalls.ListGridRows.Add(row);
			}
			gridRecalls.EndUpdate();
			labelPatientCount.Text=Lan.g(this,"Patient Count:")+" "+gridRecalls.ListGridRows.Count;
		}
		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary> 
		private void grid_CellClick(object sender,OpenPmsDental.UI.ODGridClickEventArgs e) {
			SetFamilyColors();
		}

		private void SetFamilyColors() { 
			if(_grid==gridReminders) {
				return; //family colors not applicable here
			}
			if(_grid.SelectedIndices.Length!=1) { //If we don't have a single row selected, reset colors to black
				for(int i=0;i<_grid.ListGridRows.Count;i++) {
					_grid.ListGridRows[i].ColorText=Color.Black;
				}
				_grid.Invalidate();
				return;
			}
			//only one row is selected so highlight family members if we can
			long guar=_grid.SelectedTag<PatRowTag>().GuarantorNum;
			int famCount=0;
			for(int i=0;i<_grid.ListGridRows.Count;i++) {
				if(((PatRowTag)_grid.ListGridRows[i].Tag).GuarantorNum==guar){ //family member
					famCount++;
					_grid.ListGridRows[i].ColorText=Color.Red;
					continue;
				}
				_grid.ListGridRows[i].ColorText=Color.Black;
			}
			if(famCount==1) {//only the highlighted patient is red at this point
				_grid.ListGridRows[_grid.SelectedIndices[0]].ColorText=Color.Black;
			}
			_grid.Invalidate();
		}

		private void gridRecalls_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Recall recall=Recalls.GetRecall(((PatRowTag)gridRecalls.ListGridRows[e.Row].Tag).PriKeyNum);
			if(recall==null) {
				MsgBox.Show(this,"Recall for this patient has been removed.");
				Reads_Forget();
				FillRecalls();
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			long selectedPatNum=((PatRowTag)gridRecalls.ListGridRows[e.Row].Tag).PatNum;
			using FormRecallEdit formRecallEdit=new FormRecallEdit();
			formRecallEdit.RecallCur=recall.Copy();
			if(formRecallEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			if(recall.RecallStatus!=formRecallEdit.RecallCur.RecallStatus//if the status has changed
				|| (recall.IsDisabled != formRecallEdit.RecallCur.IsDisabled)//or any of the three disabled fields was changed
				|| (recall.DisableUntilDate != formRecallEdit.RecallCur.DisableUntilDate)
				|| (recall.DisableUntilBalance != formRecallEdit.RecallCur.DisableUntilBalance)
				|| (recall.Note != formRecallEdit.RecallCur.Note))//or a note was added
			{
				//make a commlog entry
				//unless there is an existing recall commlog entry for today
				if(HasRecallCommlogToday(selectedPatNum)==false) {
					Commlog commLog=new Commlog();
					commLog.CommDateTime=DateTime.Now;
					commLog.Mode_=CommItemMode.Phone;//user can change this, of course.
					commLog.SentOrReceived=CommSentOrReceived.Sent;
					commLog.CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.RECALL);
					commLog.PatNum=selectedPatNum;
					commLog.Note="";
					if(recall.RecallStatus!=formRecallEdit.RecallCur.RecallStatus) {
						if(formRecallEdit.RecallCur.RecallStatus==0) {
							commLog.Note+=Lan.g(this,"Status None");
						}
						else {
							commLog.Note+=Defs.GetName(DefCat.RecallUnschedStatus,formRecallEdit.RecallCur.RecallStatus);
						}
					}
					if(recall.DisableUntilDate!=formRecallEdit.RecallCur.DisableUntilDate && formRecallEdit.RecallCur.DisableUntilDate.Year>1880) {
						if(commLog.Note!="") {
							commLog.Note+=",  ";
						}
						commLog.Note+=Lan.g(this,"Disabled until ")+formRecallEdit.RecallCur.DisableUntilDate.ToShortDateString();
					}
					if(recall.DisableUntilBalance!=formRecallEdit.RecallCur.DisableUntilBalance && formRecallEdit.RecallCur.DisableUntilBalance>0) {
						if(commLog.Note!="") {
							commLog.Note+=",  ";
						}
						commLog.Note+=Lan.g(this,"Disabled until balance below ")+formRecallEdit.RecallCur.DisableUntilBalance.ToStringNetFx("c");
					}
					if(recall.Note!=formRecallEdit.RecallCur.Note) {
						if(commLog.Note!="") {
							commLog.Note+=",  ";
						}
						commLog.Note+=formRecallEdit.RecallCur.Note;
					}
					commLog.Note+=".  ";
					commLog.UserNum=Security.CurUser.UserNum;
					commLog.IsNew=true;
					FrmCommItem frmCommItem=new FrmCommItem(commLog);
					frmCommItem.ShowDialog();
				}
			}
			FillRecalls();
			List<int> listIndexes=new List<int>();
			for(int i=0;i<gridRecalls.ListGridRows.Count;i++) {
				long patNum=((PatRowTag)gridRecalls.ListGridRows[i].Tag).PatNum;
				if(patNum==selectedPatNum){
					listIndexes.Add(i);
				}
			}
			gridRecalls.SetSelected(listIndexes.ToArray(),true);
			SetFamilyColors();
		}

		///<summary>Creates a recall appointment and returns the AptNum in a list.  Validation should be done prior to invoking this method.
		///Shows an error message to the user and then returns an empty list if anything goes wrong.</summary>
		private List<Appointment> SchedPatRecall(long recallNum,Patient patient,List<InsSub> listInSubs,List<InsPlan> listInsPlans) {
			bool hasProphyPerio=Recalls.HasProphyOrPerioScheduled(_patNumCur);
			if(hasProphyPerio) {
				MsgBox.Show(this,"Recall has already been scheduled.");
				FillCurGrid();
				return new List<Appointment>();
			}
			if(PatRestrictionL.IsRestricted(patient.PatNum,PatRestrict.ApptSchedule)) {
				return new List<Appointment>();
			}
			Recall recall=Recalls.GetRecall(recallNum);
			Appointment appointment;
			try{
				appointment=AppointmentL.CreateRecallApt(patient,listInsPlans,recallNum,listInSubs);
			}
			catch(Exception ex){
				AppointmentL.ShowRecallRefusal(ex);
				return new List<Appointment>();
			}
			//The appointment got saved with min date. We need the object to have the actual appointment date so we can jump to the appointment date.
			appointment.AptDateTime=recall.DateDue;
			return new List<Appointment>() { appointment };
		}

		///<summary>Creates recall appointments for the family and returns a list of all the AptNums.
		///Validation should be done prior to invoking this method.
		///Shows a message to the user if there were any restricted patients or no appointments created.</summary>
		public List<Appointment> SchedFamRecall(Family family,List<InsSub> listInsSubs,List<InsPlan> listInsPlans) {
			Appointment appointment;
			List<Appointment> listAppointments=new List<Appointment>();
			int patsRestricted=0;
			List<Recall> listRecalls=Recalls.GetList(family.ListPats.Select(x => x.PatNum).ToList());
			bool doRefreshGrid=false;
			for(int i=0;i<family.ListPats.Length;i++) {
				if(PatRestrictionL.IsRestricted(family.ListPats[i].PatNum,PatRestrict.ApptSchedule,true)) {
					patsRestricted++;
					continue;
				}
				if(Recalls.HasProphyOrPerioScheduled(family.ListPats[i].PatNum,listRecalls)) {
					doRefreshGrid=true;
					continue;
				}
				Recall recall=listRecalls.FirstOrDefault(x=>x.PatNum==family.ListPats[i].PatNum);
				if(recall==null) {
					continue;
				}
				try{
					//Passes in -1 as the RecallNum. This will create an appointment for either a Perio or Prophy recall type only.
					appointment=AppointmentL.CreateRecallApt(family.ListPats[i],listInsPlans,-1,listInsSubs);
				}
				catch(Exception ex) {
					ex.DoNothing();
					continue;
				}
				//The appointment got saved with min date. We need the object in memory to have the actual appointment date so we can jump to the appointment date.
				appointment.AptDateTime=recall.DateDue;
				listAppointments.Add(appointment);
			}
			if(patsRestricted>0) {
				MessageBox.Show(Lan.g(this,"Family members skipped due to patient restriction")+" "+PatRestrictions.GetPatRestrictDesc(PatRestrict.ApptSchedule)
					+": "+patsRestricted+".");
			}
			if(listAppointments.Count==0) {
				MsgBox.Show(this,"No recall is due.");
				if(doRefreshGrid) {
					FillCurGrid();
				}
				return new List<Appointment>();
			}
			return listAppointments;
		}
		
		private void checkGroupFamilies_Click(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			FillCurGrid();
			Cursor=Cursors.Default;
		}

		private void checkShowConflictingTypes_Click(object sender,EventArgs e) {
			Cursor=Cursors.WaitCursor;
			FillRecalls();
			Cursor=Cursors.Default;
		}

		private void butReport_Click(object sender, System.EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.UserQuery)) {
				return;
			}
			if(_apiListRecalls?.SayIfLoading()==true) {
				return;
			}
			if(gridRecalls.ListGridRows.Count < 1){
				MsgBox.Show(this,"There are no Patients in the Recall table.  Must have at least one to run report.");    
				return;
			}
			List<long> recallNums=new List<long>();
			if(gridRecalls.SelectedIndices.Length==0) {
				recallNums=gridRecalls.ListGridRows.Select(x => ((PatRowTag)x.Tag).PriKeyNum).ToList();
			}
			else{
				recallNums=gridRecalls.SelectedTags<PatRowTag>().Select(x => x.PriKeyNum).ToList();
			}
			using FormRpRecall formRpRecall=new FormRpRecall(recallNums);
			formRpRecall.ShowDialog();
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butLabels_Click(object sender, System.EventArgs e) {
			if(IsGridEmpty()){
				return;
			}
			if(!IsStatusSet(PrefName.RecallStatusMailed,PrefName.ReactivationStatusMailed)){
				return;
			}
			if(!IsAnyPatToContact("labels",ContactMethod.Mail)) {
				return;
			}
			CommItemTypeAuto commItemTypeAuto=CommItemTypeAuto.REACT;
			if(IsRecallGridSelected()){
				commItemTypeAuto=CommItemTypeAuto.RECALL;
			}
			using IDisposable saves=Reads_BeginSaves();
			if(!TryFillAddrTable()) {
				return;
			}
			pagesPrinted=0;
			patientsPrinted=0;
			PrintedItem printedItemLabels=PrintedItem.Of(commItemTypeAuto==CommItemTypeAuto.RECALL ? PrintedKind.RecallLabels : PrintedKind.ReactivationLabels);
			PrinterL.TryPreview(pdLabels_PrintPage,printedItemLabels,PrintSituation.LabelSheet,new Margins(0,0,0,0),PrintoutOrigin.AtMargin,
				totalPages:(int)Math.Ceiling((double)_tableAddress.Rows.Count/30)
			);
			if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Change statuses and make commlog entries for all of the selected patients?")) {
				ProcessComms(commItemTypeAuto,IsRecallGridSelected());
			}
			FillCurGrid();
			Cursor=Cursors.Default;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butLabelOne_Click(object sender,EventArgs e) {
			if(!IsAnyRowSelected()){
				return;
			}
			CommItemTypeAuto commItemTypeAuto=CommItemTypeAuto.REACT;
			if(IsRecallGridSelected()){
				commItemTypeAuto=CommItemTypeAuto.RECALL;
			}
			using IDisposable saves=Reads_BeginSaves();
			if(!TryFillAddrTable()) {
				return;
			}
			patientsPrinted=0;
			string text;
			List<(string text,string name)> listTexts=new List<(string text,string name)>();
			while(patientsPrinted<_tableAddress.Rows.Count) {
				text="";
				if(DoGroupFamilies() && _tableAddress.Rows[patientsPrinted]["famList"].ToString()!="") {//print family label
					text=_tableAddress.Rows[patientsPrinted]["guarLName"].ToString()+" "+Lan.g(this,"Household")+"\r\n";
				}
				else {//print single label
					text=_tableAddress.Rows[patientsPrinted]["patientNameFL"].ToString()+"\r\n";
				}
				text+=_tableAddress.Rows[patientsPrinted]["address"].ToString()+"\r\n";
				text+=_tableAddress.Rows[patientsPrinted]["City"].ToString()+", "
					+_tableAddress.Rows[patientsPrinted]["State"].ToString()+" "
					+_tableAddress.Rows[patientsPrinted]["Zip"].ToString()+"\r\n";
				listTexts.Add((text,""));
				patientsPrinted++;
			}
			if(!LabelSingle.PrintTexts(listTexts)) {
				Cursor=Cursors.Default;
				return;
			}
			if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Did all the labels finish printing correctly?  Statuses will be changed and commlog entries made for all of the selected patients.  Click Yes only if labels printed successfully.")) {
				ProcessComms(commItemTypeAuto,IsRecallGridSelected());
			}
			FillCurGrid();
			Cursor=Cursors.Default;
		}

		///<summary>Changes made to printing recall postcards need to be made in FormConfirmList.butPostcards_Click() as well.
		///Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butPostcards_Click(object sender,System.EventArgs e) {
			if(IsGridEmpty()){
				return;
			}
			if(!IsStatusSet(PrefName.RecallStatusMailed,PrefName.ReactivationStatusMailed)){
				return;
			}
			if(!IsAnyPatToContact("postcards",ContactMethod.Mail)) {
				return;
			}
			CommItemTypeAuto commItemTypeAuto=CommItemTypeAuto.REACT;
			if(IsRecallGridSelected()){
				commItemTypeAuto=CommItemTypeAuto.RECALL;
			}
			using IDisposable saves=Reads_BeginSaves();
			if(!TryFillAddrTable()) {
				return;
			}
			pagesPrinted=0;
			patientsPrinted=0;
			PaperSize paperSize;
			PrintoutOrientation orient=PrintoutOrientation.Default;
			long postcardsPerSheet=PostcardSheets.GetPerSheet(PrefName.ReactivationPostcardsPerSheet);
			if(commItemTypeAuto==CommItemTypeAuto.RECALL) {
				postcardsPerSheet=PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet);
			}
			if(postcardsPerSheet==1) {
				paperSize=new PaperSize("Postcard",500,700);
				orient=PrintoutOrientation.Landscape;
			}
			else if(postcardsPerSheet==3) {
				paperSize=new PaperSize("Postcard",850,1100);
			}
			else {//4
				paperSize=new PaperSize("Postcard",850,1100);
				orient=PrintoutOrientation.Landscape;
			}
			int totalPages=(int)Math.Ceiling((double)_tableAddress.Rows.Count/(double)postcardsPerSheet);
			PrintedItem printedItemPostcards=PrintedItem.Of(commItemTypeAuto==CommItemTypeAuto.RECALL ? PrintedKind.RecallPostcards : PrintedKind.ReactivationPostcards);
			PrinterL.TryPreview(pdCards_PrintPage,printedItemPostcards,PrintSituation.Postcard, new Margins(0,0,0,0), PrintoutOrigin.AtMargin, paperSize,orient,
				totalPages
			);
			if(MsgBox.Show(this,MsgBoxButtons.YesNo,"Did all the postcards finish printing correctly?  Statuses will be changed and commlog entries made for all of the selected patients.  Click Yes only if postcards printed successfully.")) {
				ProcessComms(commItemTypeAuto,IsRecallGridSelected());
			}
			FillCurGrid();
			Cursor=Cursors.Default;
		}

		private void butUndo_Click(object sender,EventArgs e) {
			using FormRecallListUndo formRecallListUndo=new FormRecallListUndo();
			formRecallListUndo.ShowDialog();
			if(formRecallListUndo.DialogResult==DialogResult.OK) {
				Reads_Forget();
				FillRecalls();
			}
		}

		private void butECards_Click(object sender,EventArgs e) {
			if(!Programs.IsEnabled(ProgramName.Divvy)) {
				if(MsgBox.Show(this,MsgBoxButtons.OKCancel,"The Divvy Program Link is not enabled. Would you like to enable it now?")) {
					using FormProgramLinkEdit formProgramLinkEdit=new FormProgramLinkEdit();
					formProgramLinkEdit.ProgramCur=Programs.GetCur(ProgramName.Divvy);
					formProgramLinkEdit.ShowDialog();
					SetupListsL.SetInvalid(InvalidType.Programs);
				}
				if(!Programs.IsEnabled(ProgramName.Divvy)) {
					return;
				}
			}
			if(gridRecalls.ListGridRows.Count < 1) {
				MessageBox.Show(Lan.g(this,"There are no Patients in the Recall table.  Must have at least one to send."));
				return;
			}
			if(PrefC.GetLong(PrefName.RecallStatusMailed)==0) {
				MsgBox.Show(this,"You need to set a status first in the Recall Setup window.");
				return;
			}
			if(gridRecalls.SelectedIndices.Length==0) {
				for(int i=0;i<gridRecalls.ListGridRows.Count;i++){
					ContactMethod contactMethod=((PatRowTag)gridRecalls.ListGridRows[i].Tag).ContactMethodRecallPref;
					if(contactMethod.In(ContactMethod.Mail,ContactMethod.None)){
						gridRecalls.SetSelected(i);
					}
				}
			}
			if(gridRecalls.SelectedIndices.Length==0) {
				MsgBox.Show(this,"No patients of mail type.");
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Send postcards for all of the selected patients?")) {
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			if(!TryFillAddrTable()) {
				return;
			}
			DivvyConnect.Postcard postcard;
			DivvyConnect.Recipient recipient;
			DivvyConnect.Postcard[] listPostcards=new DivvyConnect.Postcard[gridRecalls.SelectedIndices.Length];
			string message;
			long clinicNum;
			Clinic clinic;
			string phone;
			for(int i=0;i<_tableAddress.Rows.Count;i++) {
				postcard=new DivvyConnect.Postcard();
				recipient=new DivvyConnect.Recipient();
				recipient.Name=_tableAddress.Rows[i]["patientNameFL"].ToString();
				recipient.ExternalRecipientID=_tableAddress.Rows[i]["patNums"].ToString();
				recipient.Address1=_tableAddress.Rows[i]["Address"].ToString();//Includes Address2
				recipient.City=_tableAddress.Rows[i]["City"].ToString();
				recipient.State=_tableAddress.Rows[i]["State"].ToString();
				recipient.Zip=_tableAddress.Rows[i]["Zip"].ToString();
				postcard.AppointmentDateTime=PIn.Date(_tableAddress.Rows[i]["dateDue"].ToString());//js I don't know why they would ask for this.  We put this in our message.
				//Body text, family card ------------------------------------------------------------------
				if(checkGroupFamiliesRecalls.Checked	&& _tableAddress.Rows[i]["famList"].ToString()!=""){
					if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="0") {
						message=PrefC.GetString(PrefName.RecallPostcardFamMsg);
					}
					else if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="1") {
						message=PrefC.GetString(PrefName.RecallPostcardFamMsg2);
					}
					else {
						message=PrefC.GetString(PrefName.RecallPostcardFamMsg3);
					}
					message=ReplaceTags.ReplaceExactTag(message,"[FamilyList]",_tableAddress.Rows[i]["famList"].ToString());
				}
				//Body text, single card-------------------------------------------------------------------
				else{
					if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="0") {
						message=PrefC.GetString(PrefName.RecallPostcardMessage);
					}
					else if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="1") {
						message=PrefC.GetString(PrefName.RecallPostcardMessage2);
					}
					else {
						message=PrefC.GetString(PrefName.RecallPostcardMessage3);
					}
					message=ReplaceTags.ReplaceExactTag(message,"[DueDate]",_tableAddress.Rows[i]["dateDue"].ToString());
					message=ReplaceTags.ReplaceExactTag(message,"[NameF]",_tableAddress.Rows[i]["patientNameF"].ToString());
					message=ReplaceTags.ReplaceExactTag(message,"[NameFL]",_tableAddress.Rows[i]["patientNameFL"].ToString());
				}
				Clinic clinicCur=GetClinicOfRecall(PIn.Long(_tableAddress.Rows[i]["recallNums"].ToString().Split(',').FirstOrDefault()));
				message=DivvyConnect.DivvyPostcardSending.FillOffice(message,clinicCur,PrefC.GetString(PrefName.PracticeTitle),PrefC.GetString(PrefName.PracticePhone));
				postcard.Message=ReplaceTags.Finish(message);
				postcard.Recipient=recipient;
				postcard.DesignID=PIn.Int(ProgramProperties.GetPropVal(ProgramName.Divvy,"DesignID for Recall Cards"));
				listPostcards[i]=postcard;
			}
			DivvyConnect.Practice practice=new DivvyConnect.Practice();
			clinicNum=PIn.Long(_tableAddress.Rows[patientsPrinted]["ClinicNum"].ToString());
			Clinic clinicAssigned=Clinics.GetClinic(clinicNum); // this patient assigned to a clinic
			bool isUsingClinics=PrefC.HasClinicsEnabled && Clinics.GetCount() > 0; //if using clinics
			if(isUsingClinics && clinicAssigned !=null) { 
				clinic=Clinics.GetClinic(clinicNum);
				practice.Company=clinic.Description;
				practice.Address1=clinic.Address;
				practice.Address2=clinic.Address2;
				practice.City=clinic.City;
				practice.State=clinic.State;
				practice.Zip=clinic.Zip;
				phone=clinic.Phone;
			}
			else {
				practice.Company=PrefC.GetString(PrefName.PracticeTitle);
				practice.Address1=PrefC.GetString(PrefName.PracticeAddress);
				practice.Address2=PrefC.GetString(PrefName.PracticeAddress2);
				practice.City=PrefC.GetString(PrefName.PracticeCity);
				practice.State=PrefC.GetString(PrefName.PracticeST);
				practice.Zip=PrefC.GetString(PrefName.PracticeZip);
				phone=PrefC.GetString(PrefName.PracticePhone);
			}
			practice.Phone=TelephoneNumbers.ReFormat(phone);
			DivvyConnect.PostcardServiceClient postcardServiceClient=new DivvyConnect.PostcardServiceClient();
			Cursor=Cursors.WaitCursor;
			string username=ProgramProperties.GetPropVal(ProgramName.Divvy,"Username");
			//An exception or no answer comes back as a Failure answer, so nothing below records the rows as mailed (the default answer of
			//before was CompletedSucessfully). The .NET 10 build answers Failure with the O-10 message (DivvyPostcardService.cs).
			DivvyConnect.PostcardReturnMessage postcardReturnMessage=DivvyConnect.DivvyPostcardSending.Send(
				() => postcardServiceClient.SendPostcards(DivvyConnect.DivvyPostcardSending.GetApiKey(),username,DivvyConnect.DivvyPostcardSending.GetPassword(),listPostcards,practice),out string messages);
			messages+="MessageCode: "+postcardReturnMessage.MessageCode.ToString();//MessageCode enum. 0=CompletedSuccessfully, 1=CompletedWithErrors, 2=Failure
			MsgBox.Show(this,"Return Messages: "+postcardReturnMessage.Message+"\r\n"+messages);
			//Records the rows as mailed only when the answer is CompletedSucessfully.
			DivvyConnect.DivvyPostcardSending.RecordIfAllSent(postcardReturnMessage,() => {
				Cursor=Cursors.WaitCursor;
				if(IsRecallGridSelected()) {
					ProcessComms(CommItemTypeAuto.RECALL,IsRecallGridSelected(),CommItemMode.Mail);
				}
				else {
					ProcessComms(CommItemTypeAuto.REACT,IsRecallGridSelected(),CommItemMode.Mail);
				}
			});
			if(postcardReturnMessage.MessageCode==DivvyConnect.MessageCode.CompletedWithErrors) {
				for(int i=0;i<postcardReturnMessage.PostcardMessages.Length;i++) {
					//todo: process return messages. Update commlog and change recall statuses for postcards that were sent.
				}
			}
			FillRecalls();
			Cursor=Cursors.Default;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butEmail_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.EmailSend)) {
				return;
			}
			if(IsGridEmpty()) {
				return;
			}
			if(!EmailAddresses.ExistsValidEmail()) {
				MsgBox.Show(this,"You need to enter an SMTP server name in e-mail setup before you can send e-mail.");
				return;
			}
			if(!IsStatusSet(PrefName.RecallStatusEmailed,PrefName.ReactivationStatusEmailed)) {
				return;
			}
			//Returns true if some patients already selected, otherwise tries to select all patients with email as preferred recall method automatically.
			if(!IsAnyPatToContact("email",ContactMethod.Email,false)) {
				return;
			}
			(long patNum,string name) GetRecipient(PatRowTag patRowTag) => (patRowTag.PatNum,patRowTag.PatientName??patRowTag.PatientShown.name);
			List<(long patNum,string name)> listLeftOut=new List<(long patNum,string name)>();
			for(int i=_grid.SelectedIndices.Length-1;i>=0;i--) {
				if(EmailAddresses.GetValidMailAddress(_grid.SelectedTags<PatRowTag>()[i].Email)==null) {
					listLeftOut.Insert(0,GetRecipient(_grid.SelectedTags<PatRowTag>()[i]));
					_grid.SetSelected(_grid.SelectedIndices[i],false);
				}
			}
			if(_grid.SelectedIndices.Length==0){
				MsgBox.Show(this,"None of the selected patients had valid email addresses entered.");
				return;
			}
			if(MessageBox.Show(this,RecipientNames.GetQuestion("Send an e-mail to this patient?","Send an e-mail to these {0} patients?",_grid.SelectedTags<PatRowTag>().Select(GetRecipient),
				"Left out, without a valid e-mail address ({0}):",listLeftOut),"",MessageBoxButtons.YesNo)!=DialogResult.Yes)
			{
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			if(!TryFillAddrTable()) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			//OS-EMAIL: the OpenPMS API says first which patients it would skip (unsubscribed or opted out, Do Not Contact, no or invalid address).
			List<EmailRecipientSkipped> listSkipped;
			if(!CheckEmailRecipients(out listSkipped)) {
				Cursor=Cursors.Default;
				return;
			}
			List<EmailRecipientSkipped> listSkippedSending=new List<EmailRecipientSkipped>();
			//Email
			EmailMessage emailMessage;
			string str="";
			EmailAddress emailAddress;
			int sentEmailCount=0;
			string language="";
			//Capturing these variables now because SendEmailUnsecure can call Application.DoEvents which means the user can change the selected grid.
			bool isRecallGridSelected=IsRecallGridSelected();
			GridOD grid=_grid;
			bool doGroupFamilies=DoGroupFamilies();
			List<PatRowTag> listPatRowTagsSent=new List<PatRowTag>();
			for(int i=0;i<_tableAddress.Rows.Count;i++){
				emailMessage=new EmailMessage();
				emailMessage.PatNum=PIn.Long(_tableAddress.Rows[i]["emailPatNum"].ToString());
				emailMessage.ToAddress=PIn.String(_tableAddress.Rows[i]["email"].ToString());//might be guarantor email
				if(EmailRecipients.IsSkipped(listSkipped,emailMessage.PatNum,emailMessage.ToAddress)) {
					continue;//Shown before sending; no commlog or status for it.
				}
				language=PIn.String(_tableAddress.Rows[i]["Language"].ToString());//might be guarantor language
				Clinic clinic;
				if(isRecallGridSelected) {
					clinic=GetClinicOfRecall(PIn.Long(_tableAddress.Rows[i]["recallNums"].ToString().Split(',').FirstOrDefault()));
				}
				else {
					clinic=Clinics.GetClinic(PIn.Long(_tableAddress.Rows[i]["ClinicNum"].ToString()));
				}
				long clinicNumEmail=clinic?.ClinicNum??Clinics.ClinicNum;
				OpenPmsDental.UI.ComboBox cbEmail=isRecallGridSelected?comboEmailFromRecalls:comboEmailFromReact;
				emailAddress=cbEmail.GetSelected<EmailAddress>()??new EmailAddress();
				if(emailAddress.EmailAddressNum==0) { //clinic/practice default
					clinicNumEmail=PIn.Long(_tableAddress.Rows[i]["ClinicNum"].ToString());
					emailAddress=EmailAddresses.GetByClinic(clinicNumEmail);
				}
				emailAddress=EmailAddresses.OverrideSenderAddressClinical(emailAddress,clinicNumEmail); //Use clinic's Email Sender Address Override, if present
				emailMessage.FromAddress=emailAddress.GetFrom();
				if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="0") {
					emailMessage.Subject=PrefC.GetString(PrefName.ReactivationEmailSubject);
					if(isRecallGridSelected){
						emailMessage.Subject=LanguagePats.GetPrefTranslation(PrefName.RecallEmailSubject,language);
					}
				}
				else if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="1") {
					emailMessage.Subject=PrefC.GetString(PrefName.ReactivationEmailSubject);
					if(isRecallGridSelected) {
						emailMessage.Subject=LanguagePats.GetPrefTranslation(PrefName.RecallEmailSubject2,language);
					}
				}
				else {
					emailMessage.Subject=PrefC.GetString(PrefName.ReactivationEmailSubject);
					if(isRecallGridSelected){
						emailMessage.Subject=LanguagePats.GetPrefTranslation(PrefName.RecallEmailSubject3,language);
					}
				}
				//family
				if(doGroupFamilies && _tableAddress.Rows[i]["famList"].ToString()!="") {
					if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="0") {
						str=PrefC.GetString(PrefName.ReactivationEmailFamMsg);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailFamMsg,language);
						}
					}
					else if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="1") {
						str=PrefC.GetString(PrefName.ReactivationEmailFamMsg);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailFamMsg2,language);
						}
					}
					else {
						str=PrefC.GetString(PrefName.ReactivationEmailFamMsg);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailFamMsg3,language);
						}
					}
					str=ReplaceTags.ReplaceExactTag(str,"[FamilyList]",_tableAddress.Rows[i]["famList"].ToString());
				}
				//single
				else {
					if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="0") {
						str=PrefC.GetString(PrefName.ReactivationEmailMessage);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailMessage,language);
						}
					}
					else if(_tableAddress.Rows[i]["numberOfReminders"].ToString()=="1") {
						str=PrefC.GetString(PrefName.ReactivationEmailMessage);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailMessage2,language);
						}
					}
					else {
						str=PrefC.GetString(PrefName.ReactivationEmailMessage);
						if(isRecallGridSelected) {
							str=LanguagePats.GetPrefTranslation(PrefName.RecallEmailMessage3,language);
						}
					}
					str=ReplaceTags.ReplaceExactTag(str,"[DueDate]",PIn.Date(_tableAddress.Rows[i]["dateDue"].ToString()).ToShortDateString());
					str=ReplaceTags.ReplaceExactTag(str,"[NameF]",_tableAddress.Rows[i]["patientNameF"].ToString());
					str=ReplaceTags.ReplaceExactTag(str,"[NameFL]",_tableAddress.Rows[i]["patientNameFL"].ToString());
				}
				string officePhone="";
				string mainPhone=TelephoneNumbers.ReFormat(PrefC.GetString(PrefName.PracticePhone));
				if(clinic==null) {
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicName]",PrefC.GetString(PrefName.PracticeTitle));
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicPhone]",mainPhone);
					officePhone=mainPhone;
				}
				else {
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicName]",clinic.Abbr);
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicPhone]",TelephoneNumbers.ReFormat(clinic.Phone));
					officePhone=clinic.Phone;
				}
				str=ReplaceTags.ReplaceExactTag(str,"[PracticeName]",PrefC.GetString(PrefName.PracticeTitle));
				str=ReplaceTags.ReplaceExactTag(str,"[PracticePhone]",mainPhone);
				str=ReplaceTags.ReplaceExactTag(str,"[OfficePhone]",officePhone);
				emailMessage.BodyText=EmailMessages.FindAndReplacePostalAddressTag(ReplaceTags.Finish(str),clinicNumEmail);
				emailMessage.MsgDateTime=DateTime.Now;
				emailMessage.SentOrReceived=EmailSentOrReceived.Sent;
				emailMessage.MsgType=EmailMessageSource.Recall;
				try{
					EmailMessages.SendEmail(emailMessage,emailAddress,EmailPurpose.Recall);
				}
				catch(EmailSendRefusedException ex) when(ex.IsRecipientSkipped) {
					//Its state changed since the check: shown with the others at the end, the same way.
					listSkippedSending.Add(EmailRecipients.FromRefusal(ex,emailMessage.ToAddress,_tableAddress.Rows[i]["patientNameFL"].ToString()));
					continue;
				}
				catch(EmailSendRefusedException ex) when(ex.IsUnsubscribePageNotSet) {
					Cursor=Cursors.Default;
					MessageBox.Show(this,ex.Message,Text);
					break;
				}
				catch(Exception ex){
					Cursor=Cursors.Default;
					str=ex.Message+"\r\n";
					if(ex.GetType()==typeof(System.ArgumentException)){
						str+=$"Go to Setup, {(isRecallGridSelected ? "Recall":"Reactivation")}.  The subject for an email may not be multiple lines.\r\n";
					}
					MessageBox.Show(str+"Patient:"+_tableAddress.Rows[i]["patientNameFL"].ToString());
					break;
				}
				sentEmailCount++;
				//Add current row to the list of rows sent.
				if(isRecallGridSelected) {
					List<long> listRecallNums=_tableAddress.Rows[i]["recallNums"].ToString().Split(',').Select(x => PIn.Long(x)).ToList();
					for(int j=0;j<grid.ListGridRows.Count;j++) {
						if(listRecallNums.Contains(((PatRowTag)grid.ListGridRows[j].Tag).PriKeyNum)) {
							listPatRowTagsSent.Add((PatRowTag)grid.ListGridRows[j].Tag);
						}
					}
				}
				else {//Reactivation
					List<long> listPatNums=_tableAddress.Rows[i]["patNums"].ToString().Split(',').Select(x => PIn.Long(x)).ToList();
					for(int j=0;j<grid.ListGridRows.Count;j++) {
						if(listPatNums.Contains(((PatRowTag)grid.ListGridRows[j].Tag).PatNum)) {
							listPatRowTagsSent.Add((PatRowTag)grid.ListGridRows[j].Tag);
						}
					}
				}
			}
			if(isRecallGridSelected) {
				ProcessComms(CommItemTypeAuto.RECALL,isRecallGridSelected,CommItemMode.Email,listPatRowTagsSent);
			}
			else {
				ProcessComms(CommItemTypeAuto.REACT,isRecallGridSelected,CommItemMode.Email,listPatRowTagsSent);
			}
			FillCurGrid();
			if(sentEmailCount>0) {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="EmailsSent",List=isRecallGridSelected ? "Recall" : "Reactivation",Count=sentEmailCount },
					() => SecurityLogs.MakeLogEntry(EnumPermType.EmailSend,0,$"{(isRecallGridSelected? "Recall":"Reactivation")} Emails Sent: "+sentEmailCount));
			}
			Cursor=Cursors.Default;
			if(listSkippedSending.Count>0) {
				using FormEmailSkipped formEmailSkipped=new FormEmailSkipped(listSkippedSending,GetEmailListName(),EmailSkippedWhen.WhileSending);
				formEmailSkipped.ShowDialog();
			}
		}

		///<summary>OS-EMAIL: the list the patients were selected in, for Patients Not E-mailed.</summary>
		private string GetEmailListName() {
			return Lan.g(this,IsRecallGridSelected() ? "Recall" : "Reactivation");
		}

		///<summary>OS-EMAIL: asks the OpenPMS API which rows of _tableAddress it would skip for a recall e-mail (checkEmailRecipients, Purpose Recall)
		///and shows them with their reasons. False, having said why, when nothing is to be sent: the API could not be asked or refused, every row is
		///skipped, or the user stops.</summary>
		private bool CheckEmailRecipients(out List<EmailRecipientSkipped> listSkipped) {
			listSkipped=new List<EmailRecipientSkipped>();
			List<EmailRecipient> listRecipients=new List<EmailRecipient>();
			for(int i=0;i<_tableAddress.Rows.Count;i++) {
				listRecipients.Add(new EmailRecipient {
					PatNum=PIn.Long(_tableAddress.Rows[i]["emailPatNum"].ToString()),
					Address=PIn.String(_tableAddress.Rows[i]["email"].ToString()),
					Name=_tableAddress.Rows[i]["patientNameFL"].ToString(),
				});
			}
			try {
				listSkipped=EmailRecipients.CheckBeforeSend(EmailPurpose.Recall,listRecipients);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Default;
				string message=ex.Code==EmailApiClient.CodeUnsubscribePageNotSet ? EmailRecipients.GetUnsubscribePageNotSetText() : ex.Message;
				MessageBox.Show(this,Lan.g(this,"No e-mail was sent.")+"\r\n"+message,Text);
				return false;
			}
			if(listSkipped.Count==0) {
				return true;
			}
			Cursor=Cursors.Default;
			if(listSkipped.Count>=listRecipients.Count) {
				using FormEmailSkipped formEmailSkippedAll=new FormEmailSkipped(listSkipped,GetEmailListName(),EmailSkippedWhen.AllSkipped);
				formEmailSkippedAll.ShowDialog();
				return false;
			}
			using FormEmailSkipped formEmailSkipped=new FormEmailSkipped(listSkipped,GetEmailListName(),EmailSkippedWhen.BeforeSending);
			formEmailSkipped.ShowDialog();
			if(MessageBox.Show(this,Lan.g(this,"E-mail the other selected patients?")+" ("+(listRecipients.Count-listSkipped.Count)+")",Text,
				MessageBoxButtons.YesNo)!=DialogResult.Yes)
			{
				return false;
			}
			Cursor=Cursors.WaitCursor;
			return true;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes. If gridRows is null, will make commlogs for
		///the selected rows.</summary>
		private void ProcessComms(CommItemTypeAuto commItemTypeAuto,bool isRecallGridSelected,CommItemMode commItemMode=CommItemMode.Mail,
			List<PatRowTag> listPatRowTagsSent=null) 
		{
			Cursor=Cursors.WaitCursor;
			long status;
			if(commItemMode==CommItemMode.Mail) {
				if(isRecallGridSelected) {
					status=PrefC.GetLong(PrefName.RecallStatusMailed);
				}
				else {
					status=PrefC.GetLong(PrefName.ReactivationStatusMailed);
				}
			}
			else {//Email
				if(isRecallGridSelected) {
					status=PrefC.GetLong(PrefName.RecallStatusEmailed);
				}
				else {
					status=PrefC.GetLong(PrefName.ReactivationStatusEmailed);
				}
			}
			listPatRowTagsSent=listPatRowTagsSent??_grid.SelectedTags<PatRowTag>();
			bool isCommlogRouted=TaskCalls.IsOn();//MA-ROUTE-TASKS: all commlogs in one call
			if(isCommlogRouted && !SetupListsL.TrySave(() => Commlogs.InsertForRecallsOrReactivations(listPatRowTagsSent.Select(x => (x.PatNum,x.NumReminders)).ToList(),
				commItemMode,status,commItemTypeAuto)))
			{
				Cursor=Cursors.Default;
				MsgBox.Show(this,"What was printed or sent stays so, but neither its commlogs nor the status were saved. Set the status with Set Status, so that nobody gets it a second time.");
				return;
			}
			for(int i=0;i<listPatRowTagsSent.Count;i++) {
				if(!isCommlogRouted) {
					Commlogs.InsertForRecallOrReactivation(listPatRowTagsSent[i].PatNum,commItemMode,listPatRowTagsSent[i].NumReminders,status,commItemTypeAuto);
				}
			}
			if(commItemTypeAuto!=CommItemTypeAuto.RECALL) {//REACTIVATION
				SetupListsL.TrySave(() => Reactivations.SetStatuses(listPatRowTagsSent.Select(x => (x.PatNum,x.PriKeyNum)).ToList(),status));
				return;
			}
			string messageNotSet;
			try {
				messageNotSet=GetTextRecallsGone(listPatRowTagsSent,Recalls.UpdateStatuses(listPatRowTagsSent.Select(x => x.PriKeyNum).ToList(),status));//SP-RECALL: all in one call
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//the commlogs are made; the recalls' status waits for the next send
				OpenPmsDentalBusiness.Api.ApiLog.Write("SP-RECALL: the status of the recalls was not set: "+ex.ToLogLine());
				messageNotSet=Lan.g(this,"The commlogs were made, but the status of the recalls was not set:")+"\r\n"+ex.Message;
			}
			if(messageNotSet!="") {
				Cursor=Cursors.Default;
				MessageBox.Show(this,messageNotSet);
			}
		}

		///<summary>Whose recall was deleted meanwhile, so that no status was set; "" when none was.</summary>
		private string GetTextRecallsGone(List<PatRowTag> listPatRowTags,List<long> listRecallNumsGone) {
			List<string> listNames=listPatRowTags.FindAll(x => listRecallNumsGone.Contains(x.PriKeyNum)).Select(x => x.PatientName).Distinct().ToList();
			return listNames.Count==0 ? "" : Lan.g(this,"No status was set for these patients, because their recall was deleted meanwhile:")+"\r\n"+string.Join("\r\n",listNames);
		}

		///<summary>raised for each page to be printed.</summary>
		private void pdLabels_PrintPage(object sender, PrintPageEventArgs ev){
			int totalPages=(int)Math.Ceiling((double)_tableAddress.Rows.Count/30);
			Graphics g=ev.Graphics;
			float yPos=63;//75;
			float xPos=50;
			string text="";
			while(yPos<1000 && patientsPrinted<_tableAddress.Rows.Count){
				text="";
				if(DoGroupFamilies() && _tableAddress.Rows[patientsPrinted]["famList"].ToString()!=""){//print family label
					text=_tableAddress.Rows[patientsPrinted]["guarLName"].ToString()+" "+Lan.g(this,"Household")+"\r\n";
				}
				else {//print single label
					text=_tableAddress.Rows[patientsPrinted]["patientNameFL"].ToString()+"\r\n";
				}
				text+=_tableAddress.Rows[patientsPrinted]["address"].ToString()+"\r\n";
				text+=_tableAddress.Rows[patientsPrinted]["City"].ToString()+", "
					+_tableAddress.Rows[patientsPrinted]["State"].ToString()+" "
					+_tableAddress.Rows[patientsPrinted]["Zip"].ToString()+"\r\n";
				Rectangle rectangle=new Rectangle((int)xPos,(int)yPos,275,100);
				PrinterL.FitText(text,new Font(FontFamily.GenericSansSerif,11),Brushes.Black,rectangle,new StringFormat(),g);
				//reposition for next label
				xPos+=275;
				if(xPos>850){//drop a line
					xPos=50;
					yPos+=100;
				}
				patientsPrinted++;
			}
			pagesPrinted++;
			if(pagesPrinted==totalPages){
				ev.HasMorePages=false;
				pagesPrinted=0;//because it has to print again from the print preview
				patientsPrinted=0;
				return;
			}
			ev.HasMorePages=true;
		}
	
		///<summary>raised for each page to be printed.</summary>
		private void pdCards_PrintPage(object sender, PrintPageEventArgs ev){
			long postCardsPerSheet=PostcardSheets.GetPerSheet(PrefName.ReactivationPostcardsPerSheet);
			if(IsRecallGridSelected()){
				postCardsPerSheet=PostcardSheets.GetPerSheet(PrefName.RecallPostcardsPerSheet);
			}
			int totalPages=(int)Math.Ceiling((double)_tableAddress.Rows.Count/(double)postCardsPerSheet);
			Graphics g=ev.Graphics;
			int yAdj=(int)(PrefC.GetDouble(PrefName.RecallAdjustDown)*100);
			int xAdj=(int)(PrefC.GetDouble(PrefName.RecallAdjustRight)*100);
			float yPos=0+yAdj;//these refer to the upper left origin of each postcard
			float xPos=0+xAdj;
			const int bottomPageMargin=100;
			long clinicNum;
			Clinic clinic;
			string str;
			string language;
			while(yPos<ev.PageBounds.Height-bottomPageMargin && patientsPrinted<_tableAddress.Rows.Count){
				//Return Address--------------------------------------------------------------------------
				clinicNum=PIn.Long(_tableAddress.Rows[patientsPrinted]["ClinicNum"].ToString());
				string practicePhone=TelephoneNumbers.ReFormat(PrefC.GetString(PrefName.PracticePhone));
				language=_tableAddress.Rows[patientsPrinted]["Language"].ToString();
				if(PrefC.GetBool(PrefName.RecallCardsShowReturnAdd)){
					if(PrefC.HasClinicsEnabled && Clinics.GetCount() > 0 //if using clinics
						&& Clinics.GetClinic(clinicNum)!=null)//and this patient assigned to a clinic
					{
						clinic=Clinics.GetClinic(clinicNum);
						str=clinic.Description+"\r\n";
						g.DrawString(str,new Font(FontFamily.GenericSansSerif,9,FontStyle.Bold),Brushes.Black,xPos+45,yPos+60);
						str=clinic.Address+"\r\n";
						if(clinic.Address2!="") {
							str+=clinic.Address2+"\r\n";
						}
						str+=clinic.City+",  "+clinic.State+"  "+clinic.Zip+"\r\n";
						str+=TelephoneNumbers.ReFormat(clinic.Phone);
					}
					else {
						str=PrefC.GetString(PrefName.PracticeTitle)+"\r\n";
						g.DrawString(str,new Font(FontFamily.GenericSansSerif,9,FontStyle.Bold),Brushes.Black,xPos+45,yPos+60);
						str=PrefC.GetString(PrefName.PracticeAddress)+"\r\n";
						if(PrefC.GetString(PrefName.PracticeAddress2)!="") {
							str+=PrefC.GetString(PrefName.PracticeAddress2)+"\r\n";
						}
						str+=PrefC.GetString(PrefName.PracticeCity)+",  "+PrefC.GetString(PrefName.PracticeST)+"  "+PrefC.GetString(PrefName.PracticeZip)+"\r\n";
						str+=practicePhone;
					}
					g.DrawString(str,new Font(FontFamily.GenericSansSerif,8),Brushes.Black,xPos+45,yPos+75);
				}
				//Body text, family card ------------------------------------------------------------------
				if(DoGroupFamilies()	&& _tableAddress.Rows[patientsPrinted]["famList"].ToString()!=""){
					str=GetPostcardMessage(_tableAddress.Rows[patientsPrinted]["numberOfReminders"].ToString(),isFam:true,language);
					str=ReplaceTags.ReplaceExactTag(str,"[FamilyList]",_tableAddress.Rows[patientsPrinted]["famList"].ToString());
				}
				//Body text, single card-------------------------------------------------------------------
				else{
					str=GetPostcardMessage(_tableAddress.Rows[patientsPrinted]["numberOfReminders"].ToString(),isFam:false,language);
					str=ReplaceTags.ReplaceExactTag(str,"[DueDate]",_tableAddress.Rows[patientsPrinted]["dateDue"].ToString());
					str=ReplaceTags.ReplaceExactTag(str,"[NameF]",_tableAddress.Rows[patientsPrinted]["patientNameF"].ToString());
					str=ReplaceTags.ReplaceExactTag(str,"[NameFL]",_tableAddress.Rows[patientsPrinted]["patientNameFL"].ToString());
				}
				if(PrefC.HasClinicsEnabled && Clinics.GetClinic(clinicNum)!=null) {//has clinics and patient is assigned to a clinic.  
					Clinic clinicCur=Clinics.GetClinic(clinicNum);
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicName]",clinicCur.Abbr);
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicPhone]",TelephoneNumbers.ReFormat(clinicCur.Phone));
					string officePhone=clinicCur.Phone;
					if(string.IsNullOrEmpty(officePhone)) {
						officePhone=practicePhone;
					}
					str=ReplaceTags.ReplaceExactTag(str,"[OfficePhone]",TelephoneNumbers.ReFormat(officePhone));
				}
				else {//use practice information for default. 
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicName]",PrefC.GetString(PrefName.PracticeTitle));
					str=ReplaceTags.ReplaceExactTag(str,"[ClinicPhone]",practicePhone);
					str=ReplaceTags.ReplaceExactTag(str,"[OfficePhone]",practicePhone);
				}
				str=ReplaceTags.ReplaceExactTag(str,"[PracticeName]",PrefC.GetString(PrefName.PracticeTitle));
				str=ReplaceTags.ReplaceExactTag(str,"[PracticePhone]",practicePhone);
				str=ReplaceTags.Finish(str);
				g.DrawString(str,new Font(FontFamily.GenericSansSerif,10),Brushes.Black,new RectangleF(xPos+45,yPos+180,250,190));
				//Patient's Address-----------------------------------------------------------------------
				if(DoGroupFamilies() && _tableAddress.Rows[patientsPrinted]["famList"].ToString()!="")//print family card
				{
					str=_tableAddress.Rows[patientsPrinted]["guarLName"].ToString()+" "+Lan.g(this,"Household")+"\r\n";
				}
				else{//print single card
					str=_tableAddress.Rows[patientsPrinted]["patientNameFL"].ToString()+"\r\n";
				}
				str+=_tableAddress.Rows[patientsPrinted]["address"].ToString()+"\r\n";
				str+=_tableAddress.Rows[patientsPrinted]["City"].ToString()+", "
					+_tableAddress.Rows[patientsPrinted]["State"].ToString()+" "
					+_tableAddress.Rows[patientsPrinted]["Zip"].ToString()+"\r\n";
				g.DrawString(str,new Font(FontFamily.GenericSansSerif,11),Brushes.Black,xPos+320,yPos+240);
				if(postCardsPerSheet==1){
					//Setting it to this value will cause it to break out of the while loop.
					yPos=ev.PageBounds.Height-bottomPageMargin;
				}
				else if(postCardsPerSheet==3){
					yPos+=366;
				}
				else{//4
					xPos+=550;
					if(xPos>1000){
						xPos=0+xAdj;
						yPos+=425;
					}
				}
				patientsPrinted++;
			}//while
			pagesPrinted++;
			if(pagesPrinted==totalPages){
				ev.HasMorePages=false;
				pagesPrinted=0;
				patientsPrinted=0;
				return;
			}
			ev.HasMorePages=true;
		}

		///<summary>Shared functionality with Recalls, Recently Contacted, and Reactivations, be careful when making changes.</summary>
		private void butRefresh_Click(object sender, System.EventArgs e) {
			_grid.SetAll(false);
			Reads_Forget();
			FillCurGrid();
		}

		private void butSetStatusRecalls_Click(object sender, System.EventArgs e) {
			if(!IsAnyRowSelected()) {
				return;
			}
			long newStatus=0;
			if(comboSetStatusRecalls.SelectedIndex>0){//not None or no selection
				newStatus=comboSetStatusRecalls.GetSelected<Def>().DefNum;
			}
			using IDisposable saves=Reads_BeginSaves();
			List<PatRowTag> listPatRowTags=gridRecalls.SelectedTags<PatRowTag>();
			List<long> listRecallNumsGone;
			try {
				listRecallNumsGone=Recalls.UpdateStatuses(listPatRowTags.Select(x => x.PriKeyNum).ToList(),newStatus);//SP-RECALL: all in one call
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				MessageBox.Show(this,ex.Message);
				FillCurGrid();
				return;
			}
			if(listRecallNumsGone.Count>0) {//the others have their status, and they alone get the commlog entry that names it
				MessageBox.Show(this,GetTextRecallsGone(listPatRowTags,listRecallNumsGone));
				for(int i=0;i<gridRecalls.ListGridRows.Count;i++) {
					if(listRecallNumsGone.Contains(((PatRowTag)gridRecalls.ListGridRows[i].Tag).PriKeyNum)) {
						gridRecalls.SetSelected(i,false);
					}
				}
				if(gridRecalls.SelectedIndices.Length==0) {
					FillCurGrid();
					return;
				}
			}
			CommCreate(CommItemTypeAuto.RECALL,doIncludeNote:true);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butGotoFamily_Click(object sender,EventArgs e) {
			if(!IsOneRowSelected()) {
				return;
			}
			//button does not show when Recently Contacted tab is selected.
			if(!Security.IsAuthorized(EnumPermType.FamilyModule)) {
				return;
			}
			WindowState=FormWindowState.Minimized;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Family, patNum:_patNumCur);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butGotoAccount_Click(object sender,EventArgs e) {
			if(!IsOneRowSelected()) {
				return;
			}
			//button does not show when Recently Contacted tab is selected.
			if(!Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			WindowState=FormWindowState.Minimized;
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:_patNumCur);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butCommlog_Click(object sender,EventArgs e) {
			if(IsRecallGridSelected()) {
				CommCreate(CommItemTypeAuto.RECALL,doIncludeNote:false);
				return;
			}
			CommCreate(CommItemTypeAuto.REACT,doIncludeNote:false);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void CommCreate(CommItemTypeAuto commItemTypeAuto,bool doIncludeNote,long defNumStatus=0) {
			if(!IsAnyRowSelected()) {
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			List<long> listPatNums=_grid.SelectedTags<PatRowTag>().Select(x => x.PatNum).ToList();
			//show the first one, and then make all the others very similar
			Commlog commlog=new Commlog();
			commlog.PatNum=listPatNums[0];
			commlog.CommDateTime=DateTime.Now;
			commlog.SentOrReceived=CommSentOrReceived.Sent;
			commlog.Mode_=CommItemMode.Phone;//user can change this, of course.
			commlog.CommType=Commlogs.GetTypeAuto(commItemTypeAuto);
			commlog.UserNum=Security.CurUser.UserNum;
			if(doIncludeNote) {
				commlog.Note=Lan.g(this,(commItemTypeAuto==CommItemTypeAuto.RECALL?"Recall ":"Reactivation ")+" reminder.");
				string status=Lan.g(this,"Status None");
				if(defNumStatus > 0) {
					status=Defs.GetName(DefCat.RecallUnschedStatus,defNumStatus);
				}
				else if(commItemTypeAuto==CommItemTypeAuto.RECALL && comboSetStatusRecalls.SelectedIndex>0) {//comboStatus not None
					status=comboSetStatusRecalls.GetSelected<Def>().ItemName;
				}
				else if(commItemTypeAuto==CommItemTypeAuto.REACT && comboSetStatusReact.SelectedIndex>0) {//comboReactStatus not None
					status=comboSetStatusReact.GetSelected<Def>().ItemName;
				}
				commlog.Note+="  "+status;
			}
			commlog.IsNew=true;
			FrmCommItem frmCommItem=new FrmCommItem(commlog);
			frmCommItem.ShowDialog();
			if(!frmCommItem.IsDialogOK || frmCommItem.IsDeletedHere) {//deleted: nothing to repeat for the other patients
				FillCurGrid();
				return;
			}
			if(listPatNums.Count>1) {
				List<Commlog> listCommlogs=listPatNums.Skip(1).Select(x => Commlogs.GetCopyForPatient(commlog,x)).ToList();
				CommlogL.TryRecord(listCommlogs,CommlogOrigin.Window,Lan.g(this,"The commlog of the first patient is saved, but those of the others are not:"));
			}
			FillCurGrid();
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butPrint_Click(object sender,EventArgs e) {
			if(Reads_SayIfLoading()) {
				return;
			}
			pagesPrinted=0;
			_isHeadingPrinted=false;
			PrinterL.TryPrintOrDebugRpPreview(pd_PrintPage,PrintedItem.Of(IsRecallGridSelected() ? PrintedKind.RecallList : PrintedKind.ReactivationList),PrintoutOrientation.Landscape);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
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
				text=Lan.g(this,$"{(IsRecallGridSelected()?"Recall":"Reactivation")} List");
				g.DrawString(text,fontHeading,Brushes.Black,center-g.MeasureString(text,fontHeading).Width/2,yPos);
				yPos+=(int)g.MeasureString(text,fontHeading).Height;
				if(IsRecallGridSelected()) {
					text=datePickerRecalls.GetDateTimeFrom().ToShortDateString()+" "+Lan.g(this,"to")+" "+datePickerRecalls.GetDateTimeTo().ToShortDateString();
				}
				else {//Reactivation
					text=$"Since {datePickerReact.GetDateTimeTo()}";
				}
				g.DrawString(text,fontSubHeading,Brushes.Black,center-g.MeasureString(text,fontSubHeading).Width/2,yPos);
				yPos+=20;
				_isHeadingPrinted=true;
				_heightHeadingPrint=yPos;
			}
#endregion
			yPos=_grid.PrintPage(g,pagesPrinted,rectangleBounds,_heightHeadingPrint);
			pagesPrinted++;
			if(yPos==-1) {
				e.HasMorePages=true;
				return;
			}
			e.HasMorePages=false;
		}
	
		///<summary>We don't fill tabPageRecall when selected as that is the default selected tab and is filled on load.</summary>
		private void tabControl_SelectedIndexChanged(object sender,EventArgs e) {
			if(_grid.Columns.Count>0) {
				return;
			}
			if(IsReminderGridSelected()) {//The grid has not been initialized yet.
				FillGridReminders();
				return;
			}
			if(IsReactivationGridSelected()) {
				FillReactivationGrid();
			}
		}

		private void FillGridReminders() {
			if(IsReadThroughApi) {
				if(datePickerRemind.IsValid()) {
					Reads_AskReminders();
				}
				return;
			}
			List<Recalls.RecallRecent> listRecallsRecent=new List<Recalls.RecallRecent>();
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => { 
				//If dateTimeTo is blank, default to DateTime.MaxValue.
				listRecallsRecent=Recalls.GetRecentRecalls(datePickerRemind.GetDateTimeFrom(),datePickerRemind.GetDateTimeTo(true),comboClinicRemind.ListClinicNumsToShow);
				};
			progressOD.ShowDialog();
			if(progressOD.IsCancelled){
				return;
			}
			ShowReminders(listRecallsRecent);
		}

		private void ShowReminders(List<Recalls.RecallRecent> listRecallsRecent) {
			gridReminders.BeginUpdate();
			gridReminders.Columns.Clear();
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Date Time Sent"),140,GridSortingStrategy.DateParse));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Patient"),200));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Reminder Type"),180));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Age"),50,GridSortingStrategy.AmountParse));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Due Date"),100,GridSortingStrategy.DateParse));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Recall Type"),130));
			gridReminders.Columns.Add(new GridColumn(Lan.g(this,"Recall Status"),130));
			gridReminders.ListGridRows.Clear();
			for(int i=0;i<listRecallsRecent.Count;i++) {
				GridRow row=new GridRow();
				row.Cells.Add(listRecallsRecent[i].DateSent.ToString());
				row.Cells.Add(listRecallsRecent[i].PatientName);
				row.Cells.Add(listRecallsRecent[i].ReminderType);
				row.Cells.Add(listRecallsRecent[i].Age.ToString());
				row.Cells.Add(listRecallsRecent[i].DueDate.Year<1880?"":listRecallsRecent[i].DueDate.ToShortDateString());
				row.Cells.Add(listRecallsRecent[i].RecallType);
				row.Cells.Add(listRecallsRecent[i].RecallStatus);
				row.Tag=listRecallsRecent[i];
				gridReminders.ListGridRows.Add(row);
			}
			gridReminders.EndUpdate();
		}
		private void FillReactivationGrid() {
			if(!Defs.GetDefsForCategory(DefCat.CommLogTypes).Any(x => x.ItemValue==CommItemTypeAuto.REACT.GetDescription(true))) {
				MsgBox.Show(this,Lan.g(this,"First you must set up a Reactivation commlog type in definitions"));
				return;
			}
			//Verification
			if(!datePickerReact.IsValid()) {
				return;
			}
			if(IsReadThroughApi) {
				Reads_AskReactivations();
				return;
			}
			List<PatRowTag> listPatRowTagsSelected=gridReactivations.SelectedTags<PatRowTag>();//remember selected rows
			List<long> listClinicNums=comboClinicReact.ListClinicNumsLimit;
			long siteNum=GetSiteNumReact();
			DataTable tableReacts=new DataTable();
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => { 
				//If dateTimeTo is blank, default to DateTime.MaxValue.
				tableReacts=Reactivations.GetReactivationList(datePickerReact.GetDateTimeTo(true),datePickerReact.GetDateTimeFrom(),
					checkGroupFamiliesReact.Checked,checkShowDoNotContact.Checked,!checkExcludeInactive.Checked,comboProviderReact.GetSelectedProvNum(),
					listClinicNums,siteNum,comboBillingTypes.GetSelectedDefNum(),comboSortReact.GetSelected<ReactivationListSort>(),
					comboShowReactivate.GetSelected<RecallListShowNumberReminders>());
			};
			progressOD.StartingMessage=Lans.g(this,"Retrieving Reactivation List...");
			progressOD.ShowDialog();
			if(progressOD.IsCancelled){
				return;
			}
			ShowReactivations(tableReacts);
			for(int i=0;i<gridReactivations.ListGridRows.Count;i++) {//LB2 (docs/port-notes/READS-RECALLS.md): by patient, as most have no reactivation yet
				if(listPatRowTagsSelected.Any(x => x.PatNum==((PatRowTag)gridReactivations.ListGridRows[i].Tag).PatNum)) {
					gridReactivations.SetSelected(i,true);
				}
			}
		}

		private long GetSiteNumReact() {
			return PrefC.GetBool(PrefName.EasyHidePublicHealth) || comboSiteReact.IsAllSelected ? 0 : comboSiteReact.GetSelected<Site>().SiteNum;
		}

		private void ShowReactivations(DataTable tableReacts) {
			gridReactivations.BeginUpdate();
			gridReactivations.Columns.Clear();
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Last Seen"),75,GridSortingStrategy.DateParse));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Patient"),90));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Age"),30,GridSortingStrategy.AmountParse));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Provider"),90));
			if(PrefC.HasClinicsEnabled) {
				gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Clinic"),75));
			}
			if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
				gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Site"),75));
			}
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Billing Type"),85));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"#Remind"),56,GridSortingStrategy.AmountParse));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Last Contacted"),100,GridSortingStrategy.DateParse));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Contact"),100));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Status"),80));
			gridReactivations.Columns.Add(new GridColumn(Lan.g(this,"Note"),149));
			gridReactivations.ListGridRows.Clear();
			for(int i=0;i<tableReacts.Rows.Count;i++) {
				GridRow rowNew=new GridRow();
				if(PIn.Bool(tableReacts.Rows[i]["DoNotContact"].ToString())) {
					rowNew.ColorBackG=Color.Orange;
				}
				rowNew.Cells.Add(PIn.Date(tableReacts.Rows[i]["DateLastProc"].ToString()).ToShortDateString());
				rowNew.Cells.Add(Patients.GetNameLF(tableReacts.Rows[i]["LName"].ToString(),tableReacts.Rows[i]["FName"].ToString(),tableReacts.Rows[i]["Preferred"].ToString(),tableReacts.Rows[i]["MiddleI"].ToString()));
				rowNew.Cells.Add(tableReacts.Rows[i]["Age"].ToString());
				rowNew.Cells.Add(Providers.GetLongDesc(PIn.Long(tableReacts.Rows[i]["PriProv"].ToString())));
				if(PrefC.HasClinicsEnabled) {
					rowNew.Cells.Add(Clinics.GetDesc(PIn.Long(tableReacts.Rows[i]["ClinicNum"].ToString())));
				}
				if(!PrefC.GetBool(PrefName.EasyHidePublicHealth)) {
					rowNew.Cells.Add(Sites.GetDescription(PIn.Long(tableReacts.Rows[i]["SiteNum"].ToString())));
				}
				rowNew.Cells.Add(tableReacts.Rows[i]["BillingType"].ToString());
				rowNew.Cells.Add(tableReacts.Rows[i]["ContactedCount"].ToString());
				rowNew.Cells.Add(tableReacts.Rows[i]["DateLastContacted"].ToString());
				rowNew.Cells.Add(tableReacts.Rows[i]["ContactMethod"].ToString()); 
				long status=PIn.Long(tableReacts.Rows[i]["ReactivationStatus"].ToString());
				rowNew.Cells.Add(status>0?Defs.GetDef(DefCat.RecallUnschedStatus,status).ItemName:"");
				rowNew.Cells.Add(tableReacts.Rows[i]["ReactivationNote"].ToString());
				PatRowTag patRowTag=new PatRowTag();
				patRowTag.PatNum=PIn.Long(tableReacts.Rows[i]["PatNum"].ToString());
				patRowTag.PriKeyNum=PIn.Long(tableReacts.Rows[i]["ReactivationNum"].ToString());
				patRowTag.StatusDefNum=status;
				patRowTag.PatientShown=(Patients.GetNameFL(tableReacts.Rows[i]["LName"].ToString(),tableReacts.Rows[i]["FName"].ToString(),tableReacts.Rows[i]["Preferred"].ToString(),tableReacts.Rows[i]["MiddleI"].ToString()),
					tableReacts.Rows[i]["DateLastContacted"].ToString());
				patRowTag.Reactivation=new Reactivation { ReactivationNum=patRowTag.PriKeyNum,PatNum=patRowTag.PatNum,ReactivationStatus=status,ReactivationNote=tableReacts.Rows[i]["ReactivationNote"].ToString(),
					DoNotContact=PIn.Bool(tableReacts.Rows[i]["DoNotContact"].ToString()) };
				patRowTag.NumReminders=PIn.Int(tableReacts.Rows[i]["ContactedCount"].ToString());
				patRowTag.Email=tableReacts.Rows[i]["Email"].ToString();
				patRowTag.ContactMethodRecallPref=PIn.Enum<ContactMethod>(tableReacts.Rows[i]["PreferRecallMethod"].ToString());
				patRowTag.GuarantorNum=PIn.Long(tableReacts.Rows[i]["Guarantor"].ToString());
				patRowTag.ClinicNum=PIn.Long(tableReacts.Rows[i]["ClinicNum"].ToString());
				patRowTag.WirelessPhone=PIn.String(tableReacts.Rows[i]["WirelessPhone"].ToString());
				rowNew.Tag=patRowTag;
				gridReactivations.ListGridRows.Add(rowNew);
			}
			gridReactivations.EndUpdate();
			labelReactPatCount.Text=Lan.g(this,"Patient Count:")+" "+gridReactivations.ListGridRows.Count.ToString();
		}

		private void gridReactivations_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using IDisposable saves=Reads_BeginSaves();
			PatRowTag patRowTag=(PatRowTag)gridReactivations.ListGridRows[e.Row].Tag;
			FormReactivationEdit formReactivationEdit;//disposed
			if(patRowTag.PriKeyNum==0) {//Patient has never been contacted for reactivations before.
				formReactivationEdit=new FormReactivationEdit(patRowTag.PatNum);
			}
			else {
				Reactivation reactivation=IsReadThroughApi ? patRowTag.Reactivation.Copy() : Reactivations.GetOne(patRowTag.PriKeyNum);//the API's list follows every change by itself
				if(reactivation==null) {
					MsgBox.Show(this,"This reactivation was deleted.");
					FillReactivationGrid();
					return;
				}
				formReactivationEdit=new FormReactivationEdit(reactivation);
			}
			formReactivationEdit.PatientShown=patRowTag.PatientShown;
			formReactivationEdit.ShowDialog();
			if(formReactivationEdit.DialogResult==DialogResult.Yes) { //indicates the reactivation status changed
				CommCreate(CommItemTypeAuto.REACT,doIncludeNote:true,defNumStatus:formReactivationEdit.ReactivationCur.ReactivationStatus);
			}
			if(formReactivationEdit.DialogResult==DialogResult.OK || formReactivationEdit.DialogResult==DialogResult.Yes || formReactivationEdit.DialogResult==DialogResult.Abort) {
				FillReactivationGrid();
			}
			SetFamilyColors();
			formReactivationEdit?.Dispose();
		}

		private void butSetStatusReact_Click(object sender,EventArgs e) {
			long status=0;
			if(comboSetStatusReact.SelectedIndex>0){//not None or no selection
				status=comboSetStatusReact.GetSelected<Def>().DefNum;
			}
			if(!IsAnyRowSelected()) {
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			List<PatRowTag> listPatRowTags=gridReactivations.SelectedTags<PatRowTag>();
			if(!SetupListsL.TrySave(() => Reactivations.SetStatuses(listPatRowTags.Select(x => (x.PatNum,x.PriKeyNum)).ToList(),status))) {
				return;
			}
			CommCreate(CommItemTypeAuto.REACT,doIncludeNote:true);
		}

		public List<Appointment> SchedPatReact(long patNum) {
			List<Appointment> listAppointmentsReturned=new List<Appointment>();
			if(PatRestrictionL.IsRestricted(patNum,PatRestrict.ApptSchedule)) {
				return listAppointmentsReturned;
			}
			using FormApptEdit formApptEdit=new FormApptEdit(0,patNum);
			if(formApptEdit.ShowDialog()==DialogResult.OK) {
				listAppointmentsReturned.Add(formApptEdit.GetAppointmentCur());
			}
			return listAppointmentsReturned;
		}

		public List<Appointment> SchedFamReact(Family family) {
			List<Appointment> listAppointmentsReturned=new List<Appointment>();
				for(int i=0;i<family.ListPats.Count();i++) {
				if(PatRestrictionL.IsRestricted(family.ListPats[i].PatNum,PatRestrict.ApptSchedule)) {
					MsgBox.Show(Lan.g(this,$"Skipping family member {family.ListPats[i].GetNameFirstOrPrefL()} due to patient restriction")+" "+PatRestrictions.GetPatRestrictDesc(PatRestrict.ApptSchedule));
					continue;
				}
				listAppointmentsReturned.AddRange(SchedPatReact(family.ListPats[i].PatNum));
			}
			return listAppointmentsReturned;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private bool IsGridEmpty() {
			if(Reads_SayIfLoading()) {
				return true;
			}
			if(_grid.ListGridRows.Count<1) {
				MsgBox.Show(this,"There are no Patients in the table.  Must have at least one.");    
				return true;
			}
			return false;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private bool IsAnyRowSelected() {
			if(_grid.SelectedIndices.Length>0) {
				return true;
			}
			if(!IsGridEmpty() && _grid.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a patient first.");
			}
			return false;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private bool IsOneRowSelected() {
			if(!IsAnyRowSelected()) {
				return false;
			}
			if(_grid.SelectedIndices.Length>1) {
				MsgBox.Show(this,"Please select only one patient first.");
				return false;
			}
			return true;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private bool IsStatusSet(PrefName prefNameRecall,PrefName prefNameReactivation) {
			if((IsRecallGridSelected() && PrefC.GetLong(prefNameRecall)==0) || (IsReactivationGridSelected() && PrefC.GetLong(prefNameReactivation)==0)) {
				MsgBox.Show(this,$"You need to set a status first in the {(IsRecallGridSelected()?"Recall":"Reactivations")} Setup window.");
				return false;
			}
			return true;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private bool IsAnyPatToContact(string previewType,ContactMethod contactMethod,bool doAskPreview=true) {
			if(_grid.SelectedIndices.Length>0) {
				return true;
			}
			//No rows selected, try to select rows that don't have a status
			for(int i=0;i<_grid.ListGridRows.Count;i++) {
				PatRowTag patRowTag=(PatRowTag)_grid.ListGridRows[i].Tag;
				if(patRowTag.StatusDefNum!=0 //we only want rows without a status
					|| (patRowTag.ContactMethodRecallPref!=contactMethod && (contactMethod!=ContactMethod.Mail || patRowTag.ContactMethodRecallPref!=ContactMethod.None)))
				{
					continue; 
				}
				_grid.SetSelected(i,true);
			}
			if(_grid.SelectedIndices.Length==0){
				MsgBox.Show(this,$"No patients of {contactMethod.ToString()} type.");
				return false;
			}
			if(doAskPreview && !MsgBox.Show(this,MsgBoxButtons.OKCancel,$"Preview {previewType} for all of the selected patients?")) {
				return false;
			}
			return true;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private string GetPostcardMessage(string numReminders,bool isFam,string language) {
			if(string.IsNullOrWhiteSpace(language)) {
				language=PrefC.GetLanguageAndRegion().ThreeLetterISOLanguageName;
			}
			PrefName prefName=PrefName.ReactivationPostcardMessage;
			if(isFam){
				prefName=PrefName.ReactivationPostcardFamMsg;
			}
			if(!IsRecallGridSelected()) {
				return PrefC.GetString(prefName);
			}
			if(numReminders=="0") {
				prefName=PrefName.RecallPostcardMessage;
				if(isFam){
					prefName=PrefName.RecallPostcardFamMsg; 
				}
				return LanguagePats.GetPrefTranslation(prefName,language);
			}
			if(numReminders=="1") {
				prefName=PrefName.RecallPostcardMessage2;
				if(isFam){
					prefName=PrefName.RecallPostcardFamMsg2;
				}
				return LanguagePats.GetPrefTranslation(prefName,language);
			}
			prefName=PrefName.RecallPostcardMessage3;
			if(isFam){
				prefName=PrefName.RecallPostcardFamMsg3;
			}
			return LanguagePats.GetPrefTranslation(prefName,language);
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.</summary>
		private void butSched_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.AppointmentCreate)) {
				return;
			}
			if(!IsOneRowSelected()) {
				return;
			}
			using IDisposable saves=Reads_BeginSaves();
			Family family=Patients.GetFamily(_patNumCur);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Appointment> listAppointmentsPinned=new List<Appointment>();
			bool isRecall=false;
			switch(((UI.Button)sender).Tag.ToString()) {
				case "SchedPatRecall":
					listAppointmentsPinned=SchedPatRecall(_grid.SelectedTag<PatRowTag>().PriKeyNum,family.GetPatient(_patNumCur),listInsSubs,listInsPlans);
					isRecall=true;
					break;
				case "SchedFamRecall":
					if(!Recalls.IsRecallProphyOrPerio(Recalls.GetRecall(_grid.SelectedTag<PatRowTag>().PriKeyNum))) {
						MsgBox.Show(this,"Only recall types of Prophy or Perio can be scheduled for families.");
						return;
					}
					listAppointmentsPinned=SchedFamRecall(family,listInsSubs,listInsPlans);
					isRecall=true;
					break;
				case "SchedPatReact":
					listAppointmentsPinned=SchedPatReact(_patNumCur);
					break;
				case "SchedFamReact":
					listAppointmentsPinned=SchedFamReact(family);
					break;
			}
			if(listAppointmentsPinned.Count<1) {
				return;
			}
			WindowState=FormWindowState.Minimized;
			if(isRecall && listAppointmentsPinned[listAppointmentsPinned.Count-1].AptDateTime>=DateTime.Today) { //we're dealing with a future recall(s), so pin it and jump to it's date
				GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAppointmentsPinned.Select(x=>x.AptNum).ToList(), patNum:_patNumCur,dateSelected:listAppointmentsPinned[listAppointmentsPinned.Count-1].AptDateTime,doShowSearch:true);
			}
			else { //it's a reactivation / it's a recall that is overdue or unsafe to jump to, so just pin it and jump to today's date
				GlobalFormOpenDental.GoToModule(EnumModuleType.Appointments, listPinApptNums:listAppointmentsPinned.Select(x=>x.AptNum).ToList(), patNum:_patNumCur, dateSelected:DateTime.Today);
			}
			//no securitylog entry needed.  It will be made as each appt is dragged off pinboard.
			_grid.SetAll(false);
			FillCurGrid();
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes. The rows are in the order in which the grid shows
		///the selected patients, also after a click on a column header.</summary>
		private DataTable GetAddrTable() {
			if(IsRecallGridSelected()) {//RECALL
				_tableAddress=Recalls.GetAddrTable(_grid.SelectedTags<PatRowTag>().Select(x => x.PriKeyNum).ToList(),checkGroupFamiliesRecalls.Checked);
				return _tableAddress;
			}
			//REACTIVATION
			_tableAddress=Reactivations.GetAddrTable(_grid.SelectedTags<PatRowTag>().Select(x => x.PatNum).ToList(),checkGroupFamiliesReact.Checked);
			return _tableAddress;
		}

		///<summary>Shared functionality with Recalls and Reactivations, be careful when making changes.
		///Contains the various properties we might need when the user wants to do an operation for a specific row or set of rows.
		///TODO in the future, use this to replace the need to use _tableRecalls in this form.</summary>
		private class PatRowTag {
			public long PatNum;
			///<summary>Can be either the recall num or the reactivation num depending on the grid.</summary>
			public long PriKeyNum;
			public long StatusDefNum;
			public int NumReminders;
			public string Email;
			public ContactMethod ContactMethodRecallPref;
			public long GuarantorNum;
			public long ClinicNum;
			public DateTime DateDue;
			public string WirelessPhone;
			///<summary>Recalls only: as the list shows it.</summary>
			public string PatientName;
			///<summary>Reactivations only: for Edit Reactivation (FormReactivationEdit.PatientShown).</summary>
			public (string name,string lastContact) PatientShown;
			///<summary>Reactivations only: as the list has it.</summary>
			public Reactivation Reactivation;
		}

		///<summary>Rebuilds the context menu when the user right-clicks on the grids in this form. Rebuilding the context menu each time rather than just once on form_load is necessary to ensure that the correct context values are passed along to the user's selected function.</summary>
		private void gridContextMenu_Popup(object sender, System.ComponentModel.CancelEventArgs e) {
			menuRightClick.Items.Clear();
			if(_grid.GetSelectedIndex()==-1) {
				return;//the grid's Opening, after this one, adds its items and opens the menu
			}
			//add our local-only context menu entries
			menuRightClick.Items.Add(menuItemSeeFamily);
			menuRightClick.Items.Add(menuItemSeeAccount);
			e.Cancel=false;//filled here: a ContextMenuStrip without shown items starts its Opening cancelled
		}

	}
}
