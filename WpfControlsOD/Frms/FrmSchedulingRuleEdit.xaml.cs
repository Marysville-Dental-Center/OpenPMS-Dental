// API-SET-3 (docs/specs/api-practice-settings.md, section 5): one online scheduling booking rule set the OpenPMS API keeps, built by hand, in the
// design's eight tabs: General (name, enabled, clinic with clinics, who may book, the operatories that may be booked, those whose appointments also block
// a time, the blockout types that block times), Visit types (each appointment type offered: the name and description patients see, who may book it,
// book or request or both, narrower operatories, providers, offered first), Hours (each open day: open, close, latest start, breaks), Booking (slot step,
// least notice, last bookable day, the most future appointments, packing), Statuses (the confirmation status by who booked, and the one a patient's
// confirmation sets), Cancellation (patients may cancel, the late window, the late fee code and how it is charged, on-time cancellations recorded),
// Requests and waitlist (task list and priority, the length checked, recall hold, the reasons a patient gives with their visit types; the waitlist) and
// Staff tasks (the events that file a task, the task list, a list per kind). Records are picked from the practice's lists, hidden ones offered only when
// the rule set names them. SREL-2 (docs/specs/scheduling-releases.md, section 5) added Releases: releases on or off, how long a release stays open,
// what Soon means, where the exhaustion task goes, the messages and tasks, and the automatic rules (a list, the selected rule's details beside it:
// codes, patient books or staff schedule, the provider's defaults or its own times, latest date, longest visit, staff's preferences); the providers'
// own defaults are edited in the provider's window and kept here as read. The rows become a SchedulingRuleDraft; SchedulingRuleLogic checks it (the
// tab with the problem is shown) and makes the JSON; the save runs on a background thread, and a refusal (409, 422) keeps the window open with what
// was typed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmSchedulingRuleEdit:FrmODBase {
		private readonly SchedulingRuleChoices _schedulingRuleChoices;
		private readonly SchedulingRule? _schedulingRuleOld;
		private readonly SchedulingRuleDraft _schedulingRuleDraft;
		private readonly Func<SchedulingRuleDraft,SchedulingRule>? _funcSave;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;
		private readonly Func<string?>? _funcPickProcCode;
		private bool _isSaving;
		///<summary>The height the row of the clinic takes; without clinics the rows under it move up by it and the groups grow by it.</summary>
		private const double ROW_PITCH=27;
		//The Hours tab's rows, Monday first (SchedulingWeekdays.All).
		private CheckBox[] _arrayCheckDays=Array.Empty<CheckBox>();
		private TextBox[] _arrayTextOpen=Array.Empty<TextBox>();
		private TextBox[] _arrayTextClose=Array.Empty<TextBox>();
		private TextBox[] _arrayTextLatest=Array.Empty<TextBox>();
		private TextBox[] _arrayTextBreaks=Array.Empty<TextBox>();
		///<summary>The visit types as edited; the one shown is _indexVisitType (-1: none).</summary>
		private List<SchedulingVisitTypeDraft> _listVisitTypes=new List<SchedulingVisitTypeDraft>();
		private int _indexVisitType=-1;
		///<summary>The reasons as edited; the one shown is _indexReason (-1: none).</summary>
		private List<SchedulingReasonDraft> _listReasons=new List<SchedulingReasonDraft>();
		private int _indexReason=-1;
		///<summary>The automatic release rules as edited; the one shown is _indexAutoRule (-1: none).</summary>
		private List<SchedulingAutoRuleDraft> _listAutoRules=new List<SchedulingAutoRuleDraft>();
		private int _indexAutoRule=-1;

		///<summary>The rule set as the API has it after OK (null on Cancel).</summary>
		public SchedulingRule? RuleSaved { get; private set; }
		///<summary>The save was refused because the rule set changed on another computer: the list is to be read again.</summary>
		public bool IsChangedElsewhere { get; private set; }

		///<summary>schedulingRuleOld: the rule set as read (with the ETag funcSave holds), or null for a new one. funcSave sends the draft (run on a
		///background thread; null in the gallery, where OK only checks). funcPickProcCode: the program's procedure code list (null: no "..." button).</summary>
		public FrmSchedulingRuleEdit(SchedulingRuleChoices schedulingRuleChoices,SchedulingRule? schedulingRuleOld,Func<SchedulingRuleDraft,SchedulingRule>? funcSave,
			Func<EnumPermType,bool> funcIsAuthorized,Func<string?>? funcPickProcCode)
		{
			_schedulingRuleChoices=schedulingRuleChoices;
			_schedulingRuleOld=schedulingRuleOld;
			_schedulingRuleDraft=schedulingRuleOld==null ? SchedulingRuleLogic.NewDraft() : SchedulingRuleLogic.FromRule(schedulingRuleOld);
			_funcSave=funcSave;
			_funcIsAuthorized=funcIsAuthorized;
			_funcPickProcCode=funcPickProcCode;
			InitializeComponent();
			Load+=FrmSchedulingRuleEdit_Load;
			PreviewKeyDown+=FrmSchedulingRuleEdit_PreviewKeyDown;
			FormClosing+=FrmSchedulingRuleEdit_FormClosing;
		}

		///<summary>The gallery: the rows as typed, before OK.</summary>
		public SchedulingRuleDraft GetDraftShown() {
			return GetDraft();
		}

		///<summary>Shows a tab by its header (SchedulingRuleTabs).</summary>
		public void SelectTab(string header) {
			for(int i=0;i<tabControl.Items.Count;i++) {
				if(tabControl.Items[i] is TabPage tabPage && tabPage.Header?.ToString()==header) {
					tabControl.SelectedIndex=i;
					return;
				}
			}
		}

		///<summary>The gallery: selects the visit type at index of the Visit types tab, as a click on its row does.</summary>
		public void SelectVisitType(int index) {
			StoreVisitType();
			_indexVisitType=index;
			FillVisitTypes();
		}

		///<summary>The gallery: selects the reason at index of the Requests and waitlist tab, as a click on its row does.</summary>
		public void SelectReason(int index) {
			StoreReason();
			_indexReason=index;
			FillReasons();
		}

		///<summary>The gallery: selects the automatic rule at index of the Releases tab, as a click on its row does.</summary>
		public void SelectAutoRule(int index) {
			StoreAutoRule();
			_indexAutoRule=index;
			FillAutoRules();
		}

		private void FrmSchedulingRuleEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_schedulingRuleOld==null ? "Add Rule Set" : "Edit Rule Set";
			foreach(Label label in new[] { labelVtLabelHint,labelVisitTypeNone,labelHoursHint,labelSlotStepUnit,labelLeadTimeUnit,labelMaxDaysAheadUnit,
				labelMaxFutureUnit,labelGapUnit,labelStatusesHead,labelWindowUnit,labelFeeText,labelFeeHint,labelReqLengthUnit,labelRecallHoldUnit,labelReqHint,
				labelReasonNone,labelMinDaysOutUnit,labelTasksHead,labelTaskListHint,labelRelLatestUnit,labelRelSoonUnit,labelRelExhaustedHint,labelRelAutoHead,
				labelAutoRuleNone,labelArCodesHint,labelArLatestUnit,labelArMaxUnit,labelArTimesHint })
			{
				label.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			_arrayCheckDays=new[] { checkMonday,checkTuesday,checkWednesday,checkThursday,checkFriday,checkSaturday,checkSunday };
			_arrayTextOpen=new[] { textOpenMonday,textOpenTuesday,textOpenWednesday,textOpenThursday,textOpenFriday,textOpenSaturday,textOpenSunday };
			_arrayTextClose=new[] { textCloseMonday,textCloseTuesday,textCloseWednesday,textCloseThursday,textCloseFriday,textCloseSaturday,textCloseSunday };
			_arrayTextLatest=new[] { textLatestMonday,textLatestTuesday,textLatestWednesday,textLatestThursday,textLatestFriday,textLatestSaturday,
				textLatestSunday };
			_arrayTextBreaks=new[] { textBreaksMonday,textBreaksTuesday,textBreaksWednesday,textBreaksThursday,textBreaksFriday,textBreaksSaturday,
				textBreaksSunday };
			SchedulingRuleDraft schedulingRuleDraft=_schedulingRuleDraft;
			LoadGeneral(schedulingRuleDraft);
			_listVisitTypes=schedulingRuleDraft.VisitTypes.Select(x => x.Copy()).ToList();
			LoadVisitTypesTab();
			LoadHours(schedulingRuleDraft);
			LoadBooking(schedulingRuleDraft);
			LoadStatuses(schedulingRuleDraft);
			LoadCancellation(schedulingRuleDraft);
			_listReasons=schedulingRuleDraft.Reasons.Select(x => x.Copy()).ToList();
			LoadRequests(schedulingRuleDraft);
			LoadStaffTasks(schedulingRuleDraft);
			_listAutoRules=schedulingRuleDraft.AutoRules.Select(x => x.Copy()).ToList();
			LoadReleases(schedulingRuleDraft);
		}

		#region Filling the controls
		///<summary>The records offered: the visible ones, and the hidden ones the rule set names already.</summary>
		private static List<ApiSettingChoice> GetOffered(List<ApiSettingChoice> listChoices,IEnumerable<long> listNumsNamed) {
			HashSet<long> hashSetNamed=new HashSet<long>(listNumsNamed);
			return listChoices.Where(x => !x.IsHidden || hashSetNamed.Contains(x.Num)).ToList();
		}

		private static void FillChecked(ListBox listBox,List<ApiSettingChoice> listChoices,List<long> listNumsChecked,string kindText) {
			List<ApiSettingChoice> listOffered=GetOffered(listChoices,listNumsChecked);
			//A record this computer does not have stays checked, by its number, so a save keeps it.
			foreach(long num in listNumsChecked.Where(x => !listChoices.Any(y => y.Num==x)).Distinct()) {
				listOffered.Add(new ApiSettingChoice(num,SchedulingRuleChoices.GetName(listChoices,num,kindText)));
			}
			listBox.Items.Clear();
			for(int i=0;i<listOffered.Count;i++) {
				listBox.Items.Add(listOffered[i].ToString(),listOffered[i]);
				listBox.SetSelected(i,listNumsChecked.Contains(listOffered[i].Num));
			}
		}

		private static List<long> GetChecked(ListBox listBox) {
			return listBox.GetListSelected<ApiSettingChoice>().Select(x => x.Num).ToList();
		}

		///<summary>A picker of one record: textNone first (null) when given, then the records offered; a record this computer does not have, by its number.
		///</summary>
		private static void FillCombo(ComboBox comboBox,List<ApiSettingChoice> listChoices,long numSelected,string? textNone,string kindText) {
			comboBox.Items.Clear();
			if(textNone!=null) {
				comboBox.Items.Add(textNone,null);
				comboBox.SelectedIndex=0;
			}
			List<ApiSettingChoice> listOffered=GetOffered(listChoices,new[] { numSelected });
			if(numSelected>0 && !listChoices.Any(x => x.Num==numSelected)) {
				listOffered.Add(new ApiSettingChoice(numSelected,SchedulingRuleChoices.GetName(listChoices,numSelected,kindText)));
			}
			foreach(ApiSettingChoice apiSettingChoice in listOffered) {
				int index=comboBox.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
				if(apiSettingChoice.Num==numSelected) {
					comboBox.SelectedIndex=index;
				}
			}
		}

		private static long GetNum(ComboBox comboBox) {
			return comboBox.GetSelected<ApiSettingChoice>()?.Num??0;
		}

		private static void MoveUp(double offset,params FrameworkElement[] arrayElements) {
			foreach(FrameworkElement element in arrayElements) {
				element.Margin=new Thickness(element.Margin.Left,element.Margin.Top-offset,element.Margin.Right,element.Margin.Bottom);
			}
		}

		private void LoadGeneral(SchedulingRuleDraft schedulingRuleDraft) {
			textName.Text=schedulingRuleDraft.Name;
			checkEnabled.Checked=schedulingRuleDraft.IsEnabled;
			if(_schedulingRuleChoices.HasClinics) {
				FillCombo(comboClinic,_schedulingRuleChoices.Clinics,schedulingRuleDraft.ClinicNum,"All clinics","Clinic");
			}
			else {
				labelClinic.Visible=false;
				comboClinic.Visible=false;
				MoveUp(ROW_PITCH,labelAudiences,checkExisting,checkNewPatients,checkLinks,checkStaff,groupOperatories,groupBusy,groupBlockouts);
				foreach(GroupBox groupBox in new[] { groupOperatories,groupBusy,groupBlockouts }) {
					groupBox.Height+=ROW_PITCH;
				}
				foreach(ListBox listBox in new[] { listOperatories,listBusy,listBlockouts }) {
					listBox.Height+=ROW_PITCH;
				}
			}
			checkExisting.Checked=schedulingRuleDraft.Audiences.Contains(SchedulingAudiences.ExistingPatient);
			checkNewPatients.Checked=schedulingRuleDraft.Audiences.Contains(SchedulingAudiences.NewPatient);
			checkLinks.Checked=schedulingRuleDraft.Audiences.Contains(SchedulingAudiences.Link);
			checkStaff.Checked=schedulingRuleDraft.Audiences.Contains(SchedulingAudiences.Staff);
			FillChecked(listOperatories,_schedulingRuleChoices.Operatories,schedulingRuleDraft.OperatoryNums,"Operatory");
			radioBusyOnlyBooked.Checked=schedulingRuleDraft.IsBusyOnlyBooked;
			radioBusyAlso.Checked=!schedulingRuleDraft.IsBusyOnlyBooked;
			FillChecked(listBusy,_schedulingRuleChoices.Operatories,schedulingRuleDraft.BusyOperatoryNums,"Operatory");
			radioEveryBlockout.Checked=schedulingRuleDraft.IsEveryBlockout;
			radioTheseBlockouts.Checked=!schedulingRuleDraft.IsEveryBlockout;
			FillChecked(listBlockouts,_schedulingRuleChoices.BlockoutTypes,schedulingRuleDraft.BlockingBlockoutTypes,"Blockout type");
			foreach(RadioButton radioButton in new[] { radioBusyOnlyBooked,radioBusyAlso,radioEveryBlockout,radioTheseBlockouts }) {
				radioButton.Click+=(o,args) => EnableGeneral();
			}
			EnableGeneral();
		}

		private void EnableGeneral() {
			listBusy.IsEnabled=radioBusyAlso.Checked;
			listBlockouts.IsEnabled=radioTheseBlockouts.Checked;
		}

		private void LoadVisitTypesTab() {
			foreach(ApiSettingChoice apiSettingChoice in GetOffered(_schedulingRuleChoices.AppointmentTypes,_listVisitTypes.Select(x => x.AppointmentTypeNum))) {
				comboVtType.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
			}
			foreach(long num in _listVisitTypes.Select(x => x.AppointmentTypeNum).Where(x => x>0 && !_schedulingRuleChoices.AppointmentTypes.Any(y => y.Num==x))
				.Distinct())
			{
				comboVtType.Items.Add(SchedulingRuleChoices.GetName(_schedulingRuleChoices.AppointmentTypes,num,"Appointment type"),new ApiSettingChoice(num,
					SchedulingRuleChoices.GetName(_schedulingRuleChoices.AppointmentTypes,num,"Appointment type")));
			}
			foreach(string mode in SchedulingVisitModes.All.Concat(_listVisitTypes.Select(x => x.Mode).Where(x => !SchedulingVisitModes.All.Contains(x)).Distinct())) {
				comboVtMode.Items.Add(SchedulingVisitModes.GetText(mode),mode);
			}
			gridVisitTypes.SelectionCommitted+=(o,args) => {
				StoreVisitType();
				_indexVisitType=gridVisitTypes.GetSelectedIndex();
				FillVisitTypes();
			};
			butAddVisitType.Click+=(o,args) => AddVisitType();
			butRemoveVisitType.Click+=(o,args) => RemoveVisitType();
			radioVtAllOperatories.Click+=(o,args) => EnableVisitType();
			radioVtTheseOperatories.Click+=(o,args) => EnableVisitType();
			radioVtAnyProvider.Click+=(o,args) => EnableVisitType();
			radioVtTheseProviders.Click+=(o,args) => EnableVisitType();
			_indexVisitType=_listVisitTypes.Count>0 ? 0 : -1;
			FillVisitTypes();
		}

		///<summary>The visit types' grid, the one at _indexVisitType selected and shown on the right.</summary>
		private void FillVisitTypes() {
			gridVisitTypes.BeginUpdate();
			gridVisitTypes.Columns.Clear();
			gridVisitTypes.Columns.Add(new GridColumn("Visit type",150) { IsWidthDynamic=true });
			gridVisitTypes.Columns.Add(new GridColumn("Patients may",96));
			gridVisitTypes.Columns.Add(new GridColumn("First",40,HorizontalAlignment.Center));
			gridVisitTypes.ListGridRows.Clear();
			foreach(SchedulingVisitTypeDraft schedulingVisitTypeDraft in _listVisitTypes) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(SchedulingRuleLogic.GetVisitTypeText(schedulingVisitTypeDraft,_schedulingRuleChoices));
				gridRow.Cells.Add(SchedulingVisitModes.GetText(schedulingVisitTypeDraft.Mode));
				gridRow.Cells.Add(schedulingVisitTypeDraft.IsDefault ? "X" : "");
				gridVisitTypes.ListGridRows.Add(gridRow);
			}
			gridVisitTypes.EndUpdate();
			if(_indexVisitType>=_listVisitTypes.Count) {
				_indexVisitType=_listVisitTypes.Count-1;
			}
			if(_indexVisitType>=0) {
				gridVisitTypes.SetSelected(_indexVisitType);
			}
			ShowVisitType();
		}

		///<summary>The visit type at _indexVisitType in the controls on the right; none: the hint in their place.</summary>
		private void ShowVisitType() {
			bool isShown=_indexVisitType>=0;
			panelVisitType.Visibility=isShown ? Visibility.Visible : Visibility.Collapsed;
			labelVisitTypeNone.Visible=!isShown;
			butRemoveVisitType.IsEnabled=isShown;
			if(!isShown) {
				return;
			}
			SchedulingVisitTypeDraft schedulingVisitTypeDraft=_listVisitTypes[_indexVisitType];
			comboVtType.SelectedIndex=-1;
			for(int i=0;i<comboVtType.Items.Count;i++) {
				if(comboVtType.Items.GetObjectAt(i) is ApiSettingChoice apiSettingChoice && apiSettingChoice.Num==schedulingVisitTypeDraft.AppointmentTypeNum) {
					comboVtType.SelectedIndex=i;
				}
			}
			textVtLabel.Text=schedulingVisitTypeDraft.Label;
			textVtDescription.Text=schedulingVisitTypeDraft.Description;
			checkVtExisting.Checked=schedulingVisitTypeDraft.Audiences.Contains(SchedulingAudiences.ExistingPatient);
			checkVtNewPatients.Checked=schedulingVisitTypeDraft.Audiences.Contains(SchedulingAudiences.NewPatient);
			checkVtLinks.Checked=schedulingVisitTypeDraft.Audiences.Contains(SchedulingAudiences.Link);
			checkVtStaff.Checked=schedulingVisitTypeDraft.Audiences.Contains(SchedulingAudiences.Staff);
			comboVtMode.SelectedIndex=-1;
			for(int i=0;i<comboVtMode.Items.Count;i++) {
				if(comboVtMode.Items.GetObjectAt(i) as string==schedulingVisitTypeDraft.Mode) {
					comboVtMode.SelectedIndex=i;
				}
			}
			checkVtDefault.Checked=schedulingVisitTypeDraft.IsDefault;
			radioVtAllOperatories.Checked=schedulingVisitTypeDraft.IsAllOperatories;
			radioVtTheseOperatories.Checked=!schedulingVisitTypeDraft.IsAllOperatories;
			FillChecked(listVtOperatories,_schedulingRuleChoices.Operatories,schedulingVisitTypeDraft.OperatoryNums,"Operatory");
			radioVtAnyProvider.Checked=schedulingVisitTypeDraft.IsAnyProvider;
			radioVtTheseProviders.Checked=!schedulingVisitTypeDraft.IsAnyProvider;
			FillChecked(listVtProviders,_schedulingRuleChoices.Providers,schedulingVisitTypeDraft.ProvNums,"Provider");
			EnableVisitType();
		}

		private void EnableVisitType() {
			listVtOperatories.IsEnabled=radioVtTheseOperatories.Checked;
			listVtProviders.IsEnabled=radioVtTheseProviders.Checked;
		}

		///<summary>The controls on the right into the visit type they show.</summary>
		private void StoreVisitType() {
			if(_indexVisitType<0 || _indexVisitType>=_listVisitTypes.Count) {
				return;
			}
			SchedulingVisitTypeDraft schedulingVisitTypeDraft=_listVisitTypes[_indexVisitType];
			schedulingVisitTypeDraft.AppointmentTypeNum=GetNum(comboVtType);
			schedulingVisitTypeDraft.Label=textVtLabel.Text;
			schedulingVisitTypeDraft.Description=textVtDescription.Text;
			schedulingVisitTypeDraft.Audiences=GetAudiences(checkVtExisting,checkVtNewPatients,checkVtLinks,checkVtStaff);
			schedulingVisitTypeDraft.Mode=comboVtMode.GetSelected<string>()??schedulingVisitTypeDraft.Mode;
			schedulingVisitTypeDraft.IsDefault=checkVtDefault.Checked==true;
			schedulingVisitTypeDraft.IsAllOperatories=radioVtAllOperatories.Checked;
			schedulingVisitTypeDraft.OperatoryNums=GetChecked(listVtOperatories);
			schedulingVisitTypeDraft.IsAnyProvider=radioVtAnyProvider.Checked;
			schedulingVisitTypeDraft.ProvNums=GetChecked(listVtProviders);
		}

		///<summary>A new visit type, offered to the rule set's audiences, booked directly; selected to be filled in.</summary>
		private void AddVisitType() {
			StoreVisitType();
			List<string> listAudiences=GetAudiences(checkExisting,checkNewPatients,checkLinks,checkStaff);
			_listVisitTypes.Add(new SchedulingVisitTypeDraft { Audiences=listAudiences.Count>0 ? listAudiences : SchedulingAudiences.All.ToList() });
			_indexVisitType=_listVisitTypes.Count-1;
			FillVisitTypes();
		}

		private void RemoveVisitType() {
			if(_indexVisitType<0 || _indexVisitType>=_listVisitTypes.Count) {
				return;
			}
			_listVisitTypes.RemoveAt(_indexVisitType);
			_indexVisitType=Math.Min(_indexVisitType,_listVisitTypes.Count-1);
			FillVisitTypes();
		}

		private static List<string> GetAudiences(CheckBox checkExistingPatient,CheckBox checkNewPatient,CheckBox checkLink,CheckBox checkStaffMember) {
			List<string> listAudiences=new List<string>();
			if(checkExistingPatient.Checked==true) {
				listAudiences.Add(SchedulingAudiences.ExistingPatient);
			}
			if(checkNewPatient.Checked==true) {
				listAudiences.Add(SchedulingAudiences.NewPatient);
			}
			if(checkLink.Checked==true) {
				listAudiences.Add(SchedulingAudiences.Link);
			}
			if(checkStaffMember.Checked==true) {
				listAudiences.Add(SchedulingAudiences.Staff);
			}
			return listAudiences;
		}

		private void LoadHours(SchedulingRuleDraft schedulingRuleDraft) {
			for(int i=0;i<SchedulingWeekdays.All.Count;i++) {
				SchedulingDayDraft schedulingDayDraft=schedulingRuleDraft.GetDay(SchedulingWeekdays.All[i]);
				_arrayCheckDays[i].Checked=schedulingDayDraft.IsOpen;
				_arrayTextOpen[i].Text=schedulingDayDraft.OpenText;
				_arrayTextClose[i].Text=schedulingDayDraft.CloseText;
				_arrayTextLatest[i].Text=schedulingDayDraft.LatestStartText;
				_arrayTextBreaks[i].Text=schedulingDayDraft.BreaksText;
				_arrayCheckDays[i].Click+=(o,args) => EnableHours();
			}
			EnableHours();
		}

		///<summary>A closed day's times are not used: shown, but not editable.</summary>
		private void EnableHours() {
			for(int i=0;i<_arrayCheckDays.Length;i++) {
				bool isOpen=_arrayCheckDays[i].Checked==true;
				foreach(TextBox textBox in new[] { _arrayTextOpen[i],_arrayTextClose[i],_arrayTextLatest[i],_arrayTextBreaks[i] }) {
					textBox.IsEnabled=isOpen;
				}
			}
		}

		private void LoadBooking(SchedulingRuleDraft schedulingRuleDraft) {
			textSlotStep.Text=schedulingRuleDraft.SlotStepText;
			textLeadTime.Text=schedulingRuleDraft.LeadTimeText;
			textMaxDaysAhead.Text=schedulingRuleDraft.MaxDaysAheadText;
			textMaxFuture.Text=schedulingRuleDraft.MaxFutureAppointmentsText;
			checkPacking.Checked=schedulingRuleDraft.IsPackingEnabled;
			textMaxDeadAir.Text=schedulingRuleDraft.MaxDeadAirText;
			textMinUsableGap.Text=schedulingRuleDraft.MinUsableGapText;
			checkWallsOnly.Checked=schedulingRuleDraft.IsEmptyDayWallsOnly;
			checkPacking.Click+=(o,args) => EnableBooking();
			EnableBooking();
		}

		private void EnableBooking() {
			bool isPacking=checkPacking.Checked==true;
			foreach(FrameworkElement element in new FrameworkElement[] { labelMaxDeadAir,textMaxDeadAir,labelMinUsableGap,textMinUsableGap,labelGapUnit,checkWallsOnly }) {
				element.IsEnabled=isPacking;
			}
		}

		private void LoadStatuses(SchedulingRuleDraft schedulingRuleDraft) {
			List<ApiSettingChoice> listStatuses=_schedulingRuleChoices.ConfirmStatuses;
			FillCombo(comboConfirmExisting,listStatuses,schedulingRuleDraft.ConfirmExistingPatient,"None","Status");
			FillCombo(comboConfirmNew,listStatuses,schedulingRuleDraft.ConfirmNewPatient,"None","Status");
			FillCombo(comboConfirmLink,listStatuses,schedulingRuleDraft.ConfirmLink,"None","Status");
			FillCombo(comboConfirmStaff,listStatuses,schedulingRuleDraft.ConfirmStaff,"None","Status");
			FillCombo(comboConfirmConfirmed,listStatuses,schedulingRuleDraft.ConfirmConfirmed,"None","Status");
		}

		private void LoadCancellation(SchedulingRuleDraft schedulingRuleDraft) {
			checkMayCancel.Checked=schedulingRuleDraft.PatientMayCancel;
			radioWindowPractice.Checked=schedulingRuleDraft.IsBrokenApptWindow;
			radioWindowOwn.Checked=!schedulingRuleDraft.IsBrokenApptWindow;
			textWindow.Text=schedulingRuleDraft.CancelWindowText;
			checkExempt.Checked=schedulingRuleDraft.ExemptIfBookedInsideWindow;
			checkMoveLate.Checked=schedulingRuleDraft.MoveInsideWindowIsLate;
			textFeeCode.Text=schedulingRuleDraft.FeeProcCode;
			foreach(string feeMode in SchedulingFeeModes.All) {
				int index=comboFeeMode.Items.Add(SchedulingFeeModes.GetText(feeMode),feeMode);
				if(feeMode==schedulingRuleDraft.FeeMode) {
					comboFeeMode.SelectedIndex=index;
				}
			}
			checkRecordOnTime.Checked=schedulingRuleDraft.RecordOnTimeCancellation;
			butPickFeeCode.Visible=_funcPickProcCode!=null;
			butPickFeeCode.Click+=(o,args) => PickFeeCode();
			textFeeCode.TextChanged+=(o,args) => ShowFeeText();
			radioWindowPractice.Click+=(o,args) => EnableCancellation();
			radioWindowOwn.Click+=(o,args) => EnableCancellation();
			ShowFeeText();
			EnableCancellation();
		}

		private void EnableCancellation() {
			textWindow.IsEnabled=radioWindowOwn.Checked;
			labelWindowUnit.IsEnabled=radioWindowOwn.Checked;
		}

		///<summary>The late fee code's description beside it ("" when blank or not a code here).</summary>
		private void ShowFeeText() {
			string code=textFeeCode.Text.Trim();
			labelFeeText.Text=code=="" || _schedulingRuleChoices.FuncGetProcCodeText==null ? "" : _schedulingRuleChoices.FuncGetProcCodeText(code);
		}

		private void PickFeeCode() {
			if(_funcPickProcCode==null) {
				return;
			}
			string? code=_funcPickProcCode();
			if(code!=null) {
				textFeeCode.Text=code;
				ShowFeeText();
			}
		}

		private void LoadRequests(SchedulingRuleDraft schedulingRuleDraft) {
			FillCombo(comboReqTaskList,_schedulingRuleChoices.TaskLists,schedulingRuleDraft.RequestTaskListNum,"None","Task list");
			FillCombo(comboReqPriority,_schedulingRuleChoices.Priorities,schedulingRuleDraft.RequestTaskPriority,"None","Priority");
			textReqLength.Text=schedulingRuleDraft.RequestLengthText;
			textRecallHold.Text=schedulingRuleDraft.RecallHoldDaysText;
			foreach(ApiSettingChoice apiSettingChoice in GetOffered(_schedulingRuleChoices.AppointmentTypes,_listReasons.Select(x => x.AppointmentTypeNum))) {
				comboReasonType.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
			}
			foreach(long num in _listReasons.Select(x => x.AppointmentTypeNum).Where(x => x>0 && !_schedulingRuleChoices.AppointmentTypes.Any(y => y.Num==x)).Distinct()) {
				string name=SchedulingRuleChoices.GetName(_schedulingRuleChoices.AppointmentTypes,num,"Appointment type");
				comboReasonType.Items.Add(name,new ApiSettingChoice(num,name));
			}
			gridReasons.SelectionCommitted+=(o,args) => {
				StoreReason();
				_indexReason=gridReasons.GetSelectedIndex();
				FillReasons();
			};
			butAddReason.Click+=(o,args) => AddReason();
			butRemoveReason.Click+=(o,args) => RemoveReason();
			_indexReason=_listReasons.Count>0 ? 0 : -1;
			FillReasons();
			checkWaitlist.Checked=schedulingRuleDraft.IsWaitlistEnabled;
			textMinDaysOut.Text=schedulingRuleDraft.WaitlistMinDaysOutText;
			checkWaitlist.Click+=(o,args) => EnableWaitlist();
			EnableWaitlist();
		}

		private void EnableWaitlist() {
			bool isWaitlist=checkWaitlist.Checked==true;
			labelMinDaysOut.IsEnabled=isWaitlist;
			textMinDaysOut.IsEnabled=isWaitlist;
			labelMinDaysOutUnit.IsEnabled=isWaitlist;
		}

		private void FillReasons() {
			gridReasons.BeginUpdate();
			gridReasons.Columns.Clear();
			gridReasons.Columns.Add(new GridColumn("Reason",150) { IsWidthDynamic=true });
			gridReasons.Columns.Add(new GridColumn("Visit type",120));
			gridReasons.Columns.Add(new GridColumn("Procedures",72,HorizontalAlignment.Center));
			gridReasons.ListGridRows.Clear();
			foreach(SchedulingReasonDraft schedulingReasonDraft in _listReasons) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(schedulingReasonDraft.Reason);
				gridRow.Cells.Add(schedulingReasonDraft.AppointmentTypeNum>0 ? SchedulingRuleChoices.GetName(_schedulingRuleChoices.AppointmentTypes,
					schedulingReasonDraft.AppointmentTypeNum,"Appointment type") : "");
				gridRow.Cells.Add(schedulingReasonDraft.NeedsProcedures ? "X" : "");
				gridReasons.ListGridRows.Add(gridRow);
			}
			gridReasons.EndUpdate();
			if(_indexReason>=_listReasons.Count) {
				_indexReason=_listReasons.Count-1;
			}
			if(_indexReason>=0) {
				gridReasons.SetSelected(_indexReason);
			}
			bool isShown=_indexReason>=0;
			panelReason.Visibility=isShown ? Visibility.Visible : Visibility.Collapsed;
			labelReasonNone.Visible=!isShown;
			butRemoveReason.IsEnabled=isShown;
			if(!isShown) {
				return;
			}
			SchedulingReasonDraft schedulingReasonDraftShown=_listReasons[_indexReason];
			textReason.Text=schedulingReasonDraftShown.Reason;
			comboReasonType.SelectedIndex=-1;
			for(int i=0;i<comboReasonType.Items.Count;i++) {
				if(comboReasonType.Items.GetObjectAt(i) is ApiSettingChoice apiSettingChoice && apiSettingChoice.Num==schedulingReasonDraftShown.AppointmentTypeNum) {
					comboReasonType.SelectedIndex=i;
				}
			}
			checkReasonProcs.Checked=schedulingReasonDraftShown.NeedsProcedures;
		}

		private void StoreReason() {
			if(_indexReason<0 || _indexReason>=_listReasons.Count) {
				return;
			}
			SchedulingReasonDraft schedulingReasonDraft=_listReasons[_indexReason];
			schedulingReasonDraft.Reason=textReason.Text;
			schedulingReasonDraft.AppointmentTypeNum=GetNum(comboReasonType);
			schedulingReasonDraft.NeedsProcedures=checkReasonProcs.Checked==true;
		}

		private void AddReason() {
			StoreReason();
			_listReasons.Add(new SchedulingReasonDraft());
			_indexReason=_listReasons.Count-1;
			FillReasons();
		}

		private void RemoveReason() {
			if(_indexReason<0 || _indexReason>=_listReasons.Count) {
				return;
			}
			_listReasons.RemoveAt(_indexReason);
			_indexReason=Math.Min(_indexReason,_listReasons.Count-1);
			FillReasons();
		}

		private void LoadStaffTasks(SchedulingRuleDraft schedulingRuleDraft) {
			checkTaskBooked.Checked=schedulingRuleDraft.TaskBooked;
			checkTaskCancelled.Checked=schedulingRuleDraft.TaskCancelled;
			checkTaskLink.Checked=schedulingRuleDraft.TaskBookedFromLink;
			checkTaskWaitlist.Checked=schedulingRuleDraft.TaskWaitlistJoined;
			checkTaskRelease.Checked=schedulingRuleDraft.TaskBookedFromRelease;
			List<ApiSettingChoice> listTaskLists=_schedulingRuleChoices.TaskLists;
			FillCombo(comboTaskList,listTaskLists,schedulingRuleDraft.TaskListNum,"None","Task list");
			const string textAbove="The task list above";
			FillCombo(comboListNewPatient,listTaskLists,schedulingRuleDraft.TaskListNewPatientBooked,textAbove,"Task list");
			FillCombo(comboListBooked,listTaskLists,schedulingRuleDraft.TaskListBooked,textAbove,"Task list");
			FillCombo(comboListLink,listTaskLists,schedulingRuleDraft.TaskListBookedFromLink,textAbove,"Task list");
			FillCombo(comboListCancelled,listTaskLists,schedulingRuleDraft.TaskListCancelled,textAbove,"Task list");
			FillCombo(comboListWaitlist,listTaskLists,schedulingRuleDraft.TaskListWaitlistJoined,textAbove,"Task list");
			FillCombo(comboListRelease,listTaskLists,schedulingRuleDraft.TaskListBookedFromRelease,textAbove,"Task list");
		}

		private void LoadReleases(SchedulingRuleDraft schedulingRuleDraft) {
			checkRelEnabled.Checked=schedulingRuleDraft.ReleasesEnabled;
			textRelLatest.Text=schedulingRuleDraft.DefaultLatestDaysText;
			textRelSoon.Text=schedulingRuleDraft.SoonDaysText;
			FillCombo(comboRelExhausted,_schedulingRuleChoices.TaskLists,schedulingRuleDraft.ExhaustedTaskListNum,"None","Task list");
			checkRelNotifyStaff.Checked=schedulingRuleDraft.NotifyStaffSchedule;
			checkRelNotifyWaiting.Checked=schedulingRuleDraft.NotifyWaitingSignature;
			checkRelExpiryTask.Checked=schedulingRuleDraft.ExpiryStaffTask;
			checkRelReopen.Checked=schedulingRuleDraft.ReopenOnCancel;
			foreach(string mode in SchedulingReleaseRulesLogic.ListModes.Concat(_listAutoRules.Select(x => x.Mode)
				.Where(x => !SchedulingReleaseRulesLogic.ListModes.Contains(x)).Distinct()))
			{
				comboArMode.Items.Add(SchedulingReleaseRulesLogic.GetModeText(mode),mode);
			}
			foreach(string urgency in SchedulingReleaseLogic.ListUrgencies) {
				comboArUrgency.Items.Add(SchedulingReleaseLogic.GetUrgencyText(urgency),urgency);
			}
			gridAutoRules.SelectionCommitted+=(o,args) => {
				StoreAutoRule();
				_indexAutoRule=gridAutoRules.GetSelectedIndex();
				FillAutoRules();
			};
			butAddAutoRule.Click+=(o,args) => AddAutoRule();
			butRemoveAutoRule.Click+=(o,args) => RemoveAutoRule();
			comboArMode.SelectionChangeCommitted+=(o,args) => EnableAutoRule();
			checkArPreset.Click+=(o,args) => EnableAutoRule();
			_indexAutoRule=_listAutoRules.Count>0 ? 0 : -1;
			FillAutoRules();
		}

		///<summary>The automatic rules' grid, the one at _indexAutoRule selected and shown on the right.</summary>
		private void FillAutoRules() {
			gridAutoRules.BeginUpdate();
			gridAutoRules.Columns.Clear();
			gridAutoRules.Columns.Add(new GridColumn("Rule",134));//fixed widths: a dynamic column collapses while the list is empty
			gridAutoRules.Columns.Add(new GridColumn("On",30,HorizontalAlignment.Center));
			gridAutoRules.Columns.Add(new GridColumn("Scheduling",116));
			gridAutoRules.ListGridRows.Clear();
			foreach(SchedulingAutoRuleDraft schedulingAutoRuleDraft in _listAutoRules) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(schedulingAutoRuleDraft.Name);
				gridRow.Cells.Add(schedulingAutoRuleDraft.IsEnabled ? "X" : "");
				gridRow.Cells.Add(SchedulingReleaseRulesLogic.GetAutoRuleHowText(schedulingAutoRuleDraft));
				gridAutoRules.ListGridRows.Add(gridRow);
			}
			gridAutoRules.EndUpdate();
			if(_indexAutoRule>=_listAutoRules.Count) {
				_indexAutoRule=_listAutoRules.Count-1;
			}
			if(_indexAutoRule>=0) {
				gridAutoRules.SetSelected(_indexAutoRule);
			}
			ShowAutoRule();
		}

		///<summary>The automatic rule at _indexAutoRule in the controls on the right; none: the hint in their place.</summary>
		private void ShowAutoRule() {
			bool isShown=_indexAutoRule>=0;
			panelAutoRule.Visibility=isShown ? Visibility.Visible : Visibility.Collapsed;
			labelAutoRuleNone.Visible=!isShown;
			butRemoveAutoRule.IsEnabled=isShown;
			if(!isShown) {
				return;
			}
			SchedulingAutoRuleDraft schedulingAutoRuleDraft=_listAutoRules[_indexAutoRule];
			textArName.Text=schedulingAutoRuleDraft.Name;
			checkArEnabled.Checked=schedulingAutoRuleDraft.IsEnabled;
			textArCodes.Text=schedulingAutoRuleDraft.ProcCodesText;
			comboArMode.SelectedIndex=-1;
			for(int i=0;i<comboArMode.Items.Count;i++) {
				if(comboArMode.Items.GetObjectAt(i) as string==schedulingAutoRuleDraft.Mode) {
					comboArMode.SelectedIndex=i;
				}
			}
			textArLatest.Text=schedulingAutoRuleDraft.LatestDaysText;
			textArMax.Text=schedulingAutoRuleDraft.MaxMinutesText;
			checkArPreset.Checked=schedulingAutoRuleDraft.UseProviderPreset;
			textArTimes.Text=schedulingAutoRuleDraft.WindowsText;
			comboArUrgency.SelectedIndex=Math.Max(0,SchedulingReleaseLogic.ListUrgencies.ToList().IndexOf(schedulingAutoRuleDraft.Urgency));
			checkArMorning.Checked=schedulingAutoRuleDraft.PartsOfDay.Contains(SchedulingReleaseRulesLogic.PartMorning);
			checkArAfternoon.Checked=schedulingAutoRuleDraft.PartsOfDay.Contains(SchedulingReleaseRulesLogic.PartAfternoon);
			checkArEvening.Checked=schedulingAutoRuleDraft.PartsOfDay.Contains(SchedulingReleaseRulesLogic.PartEvening);
			checkArAssistant.Checked=schedulingAutoRuleDraft.NeedsAssistant;
			checkArRecall.Checked=schedulingAutoRuleDraft.WithNextRecall;
			EnableAutoRule();
		}

		///<summary>A rule the patient books shows its times (editable unless from the provider's defaults); one staff schedule shows staff's preferences.
		///</summary>
		private void EnableAutoRule() {
			bool isStaff=comboArMode.GetSelected<string>()==SchedulingReleaseLogic.ModeStaff;
			panelArSelf.Visibility=isStaff ? Visibility.Collapsed : Visibility.Visible;
			panelArStaff.Visibility=isStaff ? Visibility.Visible : Visibility.Collapsed;
			bool isOwnTimes=checkArPreset.Checked!=true;
			labelArTimes.IsEnabled=isOwnTimes;
			textArTimes.IsEnabled=isOwnTimes;
			labelArTimesHint.IsEnabled=isOwnTimes;
		}

		///<summary>The controls on the right into the automatic rule they show. The parts of the day this build does not know are kept as read.</summary>
		private void StoreAutoRule() {
			if(_indexAutoRule<0 || _indexAutoRule>=_listAutoRules.Count) {
				return;
			}
			SchedulingAutoRuleDraft schedulingAutoRuleDraft=_listAutoRules[_indexAutoRule];
			schedulingAutoRuleDraft.Name=textArName.Text;
			schedulingAutoRuleDraft.IsEnabled=checkArEnabled.Checked==true;
			schedulingAutoRuleDraft.ProcCodesText=textArCodes.Text;
			schedulingAutoRuleDraft.Mode=comboArMode.GetSelected<string>()??schedulingAutoRuleDraft.Mode;
			schedulingAutoRuleDraft.LatestDaysText=textArLatest.Text;
			schedulingAutoRuleDraft.MaxMinutesText=textArMax.Text;
			schedulingAutoRuleDraft.UseProviderPreset=checkArPreset.Checked==true;
			schedulingAutoRuleDraft.WindowsText=textArTimes.Text;
			schedulingAutoRuleDraft.Urgency=comboArUrgency.GetSelected<string>()??schedulingAutoRuleDraft.Urgency;
			List<string> listParts=schedulingAutoRuleDraft.PartsOfDay.Where(x => !SchedulingReleaseRulesLogic.ListPartsOfDay.Contains(x)).ToList();
			if(checkArMorning.Checked==true) {
				listParts.Add(SchedulingReleaseRulesLogic.PartMorning);
			}
			if(checkArAfternoon.Checked==true) {
				listParts.Add(SchedulingReleaseRulesLogic.PartAfternoon);
			}
			if(checkArEvening.Checked==true) {
				listParts.Add(SchedulingReleaseRulesLogic.PartEvening);
			}
			schedulingAutoRuleDraft.PartsOfDay=listParts;
			schedulingAutoRuleDraft.NeedsAssistant=checkArAssistant.Checked==true;
			schedulingAutoRuleDraft.WithNextRecall=checkArRecall.Checked==true;
		}

		///<summary>A new automatic rule (SchedulingReleaseRulesLogic.NewAutoRule), selected to be filled in.</summary>
		private void AddAutoRule() {
			StoreAutoRule();
			_listAutoRules.Add(SchedulingReleaseRulesLogic.NewAutoRule());
			_indexAutoRule=_listAutoRules.Count-1;
			FillAutoRules();
		}

		private void RemoveAutoRule() {
			if(_indexAutoRule<0 || _indexAutoRule>=_listAutoRules.Count) {
				return;
			}
			_listAutoRules.RemoveAt(_indexAutoRule);
			_indexAutoRule=Math.Min(_indexAutoRule,_listAutoRules.Count-1);
			FillAutoRules();
		}
		#endregion Filling the controls

		///<summary>The rows of every tab as a draft (the visit type and the reason shown stored first).</summary>
		private SchedulingRuleDraft GetDraft() {
			StoreVisitType();
			StoreReason();
			StoreAutoRule();
			SchedulingRuleDraft schedulingRuleDraft=new SchedulingRuleDraft();
			//General
			schedulingRuleDraft.Name=textName.Text;
			schedulingRuleDraft.IsEnabled=checkEnabled.Checked==true;
			schedulingRuleDraft.ClinicNum=_schedulingRuleChoices.HasClinics ? GetNum(comboClinic) : _schedulingRuleDraft.ClinicNum;
			//Who books: the four the window shows, and any value this build does not know kept as read.
			schedulingRuleDraft.Audiences=GetAudiences(checkExisting,checkNewPatients,checkLinks,checkStaff)
				.Concat(_schedulingRuleDraft.Audiences.Where(x => !SchedulingAudiences.All.Contains(x))).ToList();
			schedulingRuleDraft.OperatoryNums=GetChecked(listOperatories);
			schedulingRuleDraft.IsBusyOnlyBooked=radioBusyOnlyBooked.Checked;
			schedulingRuleDraft.BusyOperatoryNums=GetChecked(listBusy);
			schedulingRuleDraft.IsEveryBlockout=radioEveryBlockout.Checked;
			schedulingRuleDraft.BlockingBlockoutTypes=GetChecked(listBlockouts);
			//Visit types
			schedulingRuleDraft.VisitTypes=_listVisitTypes.Select(x => x.Copy()).ToList();
			//Hours
			for(int i=0;i<SchedulingWeekdays.All.Count;i++) {
				schedulingRuleDraft.Days.Add(new SchedulingDayDraft {
					Day=SchedulingWeekdays.All[i],
					IsOpen=_arrayCheckDays[i].Checked==true,
					OpenText=_arrayTextOpen[i].Text,
					CloseText=_arrayTextClose[i].Text,
					LatestStartText=_arrayTextLatest[i].Text,
					BreaksText=_arrayTextBreaks[i].Text,
				});
			}
			//Booking
			schedulingRuleDraft.SlotStepText=textSlotStep.Text;
			schedulingRuleDraft.LeadTimeText=textLeadTime.Text;
			schedulingRuleDraft.MaxDaysAheadText=textMaxDaysAhead.Text;
			schedulingRuleDraft.MaxFutureAppointmentsText=textMaxFuture.Text;
			schedulingRuleDraft.IsPackingEnabled=checkPacking.Checked==true;
			schedulingRuleDraft.MaxDeadAirText=textMaxDeadAir.Text;
			schedulingRuleDraft.MinUsableGapText=textMinUsableGap.Text;
			schedulingRuleDraft.IsEmptyDayWallsOnly=checkWallsOnly.Checked==true;
			//Statuses
			schedulingRuleDraft.ConfirmExistingPatient=GetNum(comboConfirmExisting);
			schedulingRuleDraft.ConfirmNewPatient=GetNum(comboConfirmNew);
			schedulingRuleDraft.ConfirmLink=GetNum(comboConfirmLink);
			schedulingRuleDraft.ConfirmStaff=GetNum(comboConfirmStaff);
			schedulingRuleDraft.ConfirmConfirmed=GetNum(comboConfirmConfirmed);
			//Cancellation
			schedulingRuleDraft.PatientMayCancel=checkMayCancel.Checked==true;
			schedulingRuleDraft.IsBrokenApptWindow=radioWindowPractice.Checked;
			schedulingRuleDraft.CancelWindowText=textWindow.Text;
			schedulingRuleDraft.ExemptIfBookedInsideWindow=checkExempt.Checked==true;
			schedulingRuleDraft.MoveInsideWindowIsLate=checkMoveLate.Checked==true;
			schedulingRuleDraft.FeeProcCode=textFeeCode.Text;
			schedulingRuleDraft.FeeMode=comboFeeMode.GetSelected<string>()??_schedulingRuleDraft.FeeMode;
			schedulingRuleDraft.RecordOnTimeCancellation=checkRecordOnTime.Checked==true;
			//Requests and waitlist
			schedulingRuleDraft.RequestTaskListNum=GetNum(comboReqTaskList);
			schedulingRuleDraft.RequestTaskPriority=GetNum(comboReqPriority);
			schedulingRuleDraft.RequestLengthText=textReqLength.Text;
			schedulingRuleDraft.RecallHoldDaysText=textRecallHold.Text;
			schedulingRuleDraft.Reasons=_listReasons.Select(x => x.Copy()).ToList();
			schedulingRuleDraft.IsWaitlistEnabled=checkWaitlist.Checked==true;
			schedulingRuleDraft.WaitlistMinDaysOutText=textMinDaysOut.Text;
			//Staff tasks
			schedulingRuleDraft.TaskBooked=checkTaskBooked.Checked==true;
			schedulingRuleDraft.TaskCancelled=checkTaskCancelled.Checked==true;
			schedulingRuleDraft.TaskBookedFromLink=checkTaskLink.Checked==true;
			schedulingRuleDraft.TaskWaitlistJoined=checkTaskWaitlist.Checked==true;
			schedulingRuleDraft.TaskBookedFromRelease=checkTaskRelease.Checked==true;
			schedulingRuleDraft.TaskListNum=GetNum(comboTaskList);
			schedulingRuleDraft.TaskListNewPatientBooked=GetNum(comboListNewPatient);
			schedulingRuleDraft.TaskListBooked=GetNum(comboListBooked);
			schedulingRuleDraft.TaskListBookedFromLink=GetNum(comboListLink);
			schedulingRuleDraft.TaskListCancelled=GetNum(comboListCancelled);
			schedulingRuleDraft.TaskListWaitlistJoined=GetNum(comboListWaitlist);
			schedulingRuleDraft.TaskListBookedFromRelease=GetNum(comboListRelease);
			//Releases (the providers' defaults as read: each provider's window edits its own)
			schedulingRuleDraft.ReleasesEnabled=checkRelEnabled.Checked==true;
			schedulingRuleDraft.DefaultLatestDaysText=textRelLatest.Text;
			schedulingRuleDraft.SoonDaysText=textRelSoon.Text;
			schedulingRuleDraft.ExhaustedTaskListNum=GetNum(comboRelExhausted);
			schedulingRuleDraft.NotifyStaffSchedule=checkRelNotifyStaff.Checked==true;
			schedulingRuleDraft.NotifyWaitingSignature=checkRelNotifyWaiting.Checked==true;
			schedulingRuleDraft.ExpiryStaffTask=checkRelExpiryTask.Checked==true;
			schedulingRuleDraft.ReopenOnCancel=checkRelReopen.Checked==true;
			schedulingRuleDraft.AutoRules=_listAutoRules.Select(x => x.Copy()).ToList();
			schedulingRuleDraft.Presets=_schedulingRuleDraft.Presets.ToList();
			return schedulingRuleDraft;
		}

		private void FrmSchedulingRuleEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void FrmSchedulingRuleEdit_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(_isSaving) {
				e.Cancel=true;
			}
		}

		private async void butOK_Click(object? sender,EventArgs e) {
			if(_isSaving) {
				return;
			}
			SchedulingRuleDraft schedulingRuleDraft=GetDraft();
			string problem=SchedulingRuleLogic.Check(schedulingRuleDraft,_schedulingRuleChoices,out string tab);
			if(problem!="") {
				SelectTab(tab);
				MsgBox.Show(this,problem);
				return;
			}
			string missing=SchedulingRuleLogic.GetMissingPermission(_funcIsAuthorized);
			if(missing!="") {
				MsgBox.Show(this,missing);
				return;
			}
			if(_funcSave==null) {
				IsDialogOK=true;
				return;
			}
			Func<SchedulingRuleDraft,SchedulingRule> funcSave=_funcSave;
			SetSaving(true);
			try {
				RuleSaved=await System.Threading.Tasks.Task.Run(() => funcSave(schedulingRuleDraft));
			}
			catch(ApiPreconditionFailedException ex) {
				ApiLog.Write("An online scheduling rule set could not be saved: "+ex.ToLogLine());
				SetSaving(false);
				IsChangedElsewhere=true;
				MsgBox.Show(this,ex.Message);
				IsDialogOK=false;
				return;
			}
			catch(ApiException ex) {
				//409, 422, 403 or the API down: the API's message, and the window stays open with what was typed.
				ApiLog.Write("An online scheduling rule set could not be saved: "+ex.ToLogLine());
				SetSaving(false);
				MsgBox.Show(this,SchedulingRuleLogic.GetSaveProblem(ex));
				return;
			}
			catch(ArgumentException ex) {
				ApiLog.Write("An online scheduling rule set was not sent: "+ex.GetType().Name);
				SetSaving(false);
				MsgBox.Show(this,ex.Message);
				return;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("An online scheduling rule set could not be saved: "+ex.GetType().Name);
				SetSaving(false);
				MsgBox.Show(this,"The rule set could not be saved: "+ex.Message);
				return;
			}
			SetSaving(false);
			IsDialogOK=true;
		}

		private void SetSaving(bool isSaving) {
			_isSaving=isSaving;
			butOK.IsEnabled=!isSaving;
			butCancel.IsEnabled=!isSaving;
		}

		private void butCancel_Click(object? sender,EventArgs e) {
			if(_isSaving) {
				return;
			}
			IsDialogOK=false;
		}
	}
}
