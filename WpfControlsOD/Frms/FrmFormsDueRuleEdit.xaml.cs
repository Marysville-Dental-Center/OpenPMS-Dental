// API-SET-2 (docs/specs/api-practice-settings.md, section 5): Edit Due Rule, one of the forms due rules the OpenPMS API keeps, built by hand. Left: the
// form, the clinic (with clinics), how often, the ages, required before the visit, only with staff present, and the task filed when the form is signed
// (task list, priority, text, the answers it names, picked from the form's fields' reportable names). Right, "Due for": what makes the form due, with
// only the chosen trigger's rows (every patient; appointments of some types or every visit; planned treatment by procedure code ranges; joining a
// discount plan). A saved rule's form and trigger are shown, not offered: the specification's update has neither. The rows become a FormsRuleDraft;
// FormsRuleLogic checks it and makes the JSON; the save runs on a background thread, and a refusal (409, 422) keeps the window open with what was typed.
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
using OpenPmsDentalBusiness.Api.Forms;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmFormsDueRuleEdit:FrmODBase {
		private readonly FormsRuleChoices _formsRuleChoices;
		private readonly FormsRule? _formsRuleOld;
		private readonly FormsRuleDraft _formsRuleDraft;
		private readonly Func<FormsRuleDraft,FormsRule>? _funcSave;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;
		private bool _isSaving;
		///<summary>The height the row of the clinic takes; without clinics the rows under it move up by it and the task's answers grow by it.</summary>
		private const double ROW_PITCH=27;

		///<summary>The rule as the API has it after OK (null on Cancel).</summary>
		public FormsRule? RuleSaved { get; private set; }
		///<summary>The save was refused because the rule changed on another computer: the list is to be read again.</summary>
		public bool IsChangedElsewhere { get; private set; }

		///<summary>formsRuleOld: the rule as read (with the ETag funcSave holds), or null for a new rule of eFormDefNumNew (0: none chosen yet). funcSave
		///sends the draft (run on a background thread; null in the gallery, where OK only checks).</summary>
		public FrmFormsDueRuleEdit(FormsRuleChoices formsRuleChoices,FormsRule? formsRuleOld,long eFormDefNumNew,Func<FormsRuleDraft,FormsRule>? funcSave,
			Func<EnumPermType,bool> funcIsAuthorized)
		{
			_formsRuleChoices=formsRuleChoices;
			_formsRuleOld=formsRuleOld;
			_formsRuleDraft=formsRuleOld==null ? FormsRuleLogic.NewDraft(eFormDefNumNew) : FormsRuleLogic.FromRule(formsRuleOld);
			_funcSave=funcSave;
			_funcIsAuthorized=funcIsAuthorized;
			InitializeComponent();
			Load+=FrmFormsDueRuleEdit_Load;
			PreviewKeyDown+=FrmFormsDueRuleEdit_PreviewKeyDown;
			FormClosing+=FrmFormsDueRuleEdit_FormClosing;
		}

		///<summary>The gallery: the rows as typed, before OK.</summary>
		public FormsRuleDraft GetDraftShown() {
			GetDraft(out FormsRuleDraft formsRuleDraft);
			return formsRuleDraft;
		}

		private void FrmFormsDueRuleEdit_Load(object? sender,EventArgs e) {
			Lang.F(this);
			Text=_formsRuleOld==null ? "Add Due Rule" : "Edit Due Rule";
			foreach(Label label in new[] { labelAgesHint,labelNoAnswers,labelPatientNote,labelCodesHint,labelJoinedHint,labelUndatedHint,labelNote }) {
				label.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			bool isNew=_formsRuleOld==null;
			comboForm.Visible=isNew;
			labelFormValue.Visible=!isNew;
			comboTrigger.Visible=isNew;
			labelTriggerValue.Visible=!isNew;
			labelNote.Visible=!isNew;
			FormsRuleDraft formsRuleDraft=_formsRuleDraft;
			//Form
			foreach(FormsRuleForm formsRuleForm in _formsRuleChoices.Forms) {
				int index=comboForm.Items.Add(formsRuleForm.Description,formsRuleForm);
				if(formsRuleForm.EFormDefNum==formsRuleDraft.EFormDefNum) {
					comboForm.SelectedIndex=index;
				}
			}
			labelFormValue.Text=isNew ? "" : _formsRuleChoices.GetFormName(_formsRuleOld!.EFormDefNum,_formsRuleOld.Description);
			comboForm.SelectionChangeCommitted+=(o,args) => FillIncludeFields(GetIncludeFieldsChecked());
			//Clinic
			if(_formsRuleChoices.HasClinics) {
				comboClinic.Items.Add("All clinics",null);
				comboClinic.SelectedIndex=0;
				foreach(ApiSettingChoice apiSettingChoice in GetOffered(_formsRuleChoices.Clinics,new[] { formsRuleDraft.ClinicNum })) {
					int index=comboClinic.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
					if(apiSettingChoice.Num==formsRuleDraft.ClinicNum) {
						comboClinic.SelectedIndex=index;
					}
				}
				if(formsRuleDraft.ClinicNum!=0 && !_formsRuleChoices.Clinics.Any(x => x.Num==formsRuleDraft.ClinicNum)) {//one this computer does not have stays, by its number: else a save would make it a rule for all clinics
					ApiSettingChoice apiSettingChoiceUnknown=new ApiSettingChoice(formsRuleDraft.ClinicNum,FormsRuleChoices.GetName(_formsRuleChoices.Clinics,formsRuleDraft.ClinicNum,"Clinic"));
					comboClinic.SelectedIndex=comboClinic.Items.Add(apiSettingChoiceUnknown.ToString(),apiSettingChoiceUnknown);
				}
			}
			else {
				labelClinic.Visible=false;
				comboClinic.Visible=false;
				MoveUp(ROW_PITCH,labelHowOften,comboFrequency,textIntervalDays,labelDays,labelAges,textMinAge,labelAgesTo,textMaxAge,labelAgesHint,checkRequired,
					checkStaffPresent,groupTask);
				//The window keeps its height (the Due for group needs it): the When signed group ends where it did, its answers' list taller.
				groupTask.Height+=ROW_PITCH;
				listIncludeFields.Height+=ROW_PITCH;
			}
			//How often, ages, the two checks
			foreach(string frequency in FormsFrequencies.All) {
				int index=comboFrequency.Items.Add(FormsFrequencies.GetText(frequency),frequency);
				if(frequency==formsRuleDraft.Frequency) {
					comboFrequency.SelectedIndex=index;
				}
			}
			comboFrequency.SelectionChangeCommitted+=(o,args) => ShowIntervalDays();
			textIntervalDays.Text=formsRuleDraft.IntervalDaysText;
			ShowIntervalDays();
			textMinAge.Text=formsRuleDraft.MinAgeText;
			textMaxAge.Text=formsRuleDraft.MaxAgeText;
			checkRequired.Checked=formsRuleDraft.RequiredBeforeVisit;
			checkStaffPresent.Checked=formsRuleDraft.StaffPresentOnly;
			//When signed
			checkTask.Checked=formsRuleDraft.HasTask;
			checkTask.Click+=(o,args) => EnableTask();
			foreach(ApiSettingChoice apiSettingChoice in GetOffered(_formsRuleChoices.TaskLists,new[] { formsRuleDraft.TaskListNum })) {
				int index=comboTaskList.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
				if(apiSettingChoice.Num==formsRuleDraft.TaskListNum) {
					comboTaskList.SelectedIndex=index;
				}
			}
			comboPriority.Items.Add("None",null);
			comboPriority.SelectedIndex=0;
			foreach(ApiSettingChoice apiSettingChoice in GetOffered(_formsRuleChoices.Priorities,new[] { formsRuleDraft.PriorityDefNum })) {
				int index=comboPriority.Items.Add(apiSettingChoice.ToString(),apiSettingChoice);
				if(apiSettingChoice.Num==formsRuleDraft.PriorityDefNum) {
					comboPriority.SelectedIndex=index;
				}
			}
			textTaskText.Text=formsRuleDraft.TaskText;
			FillIncludeFields(formsRuleDraft.IncludeFields);
			EnableTask();
			//Due for
			foreach(string trigger in FormsTriggers.All) {
				int index=comboTrigger.Items.Add(FormsTriggers.GetText(trigger),trigger);
				if(trigger==formsRuleDraft.Trigger) {
					comboTrigger.SelectedIndex=index;
				}
			}
			labelTriggerValue.Text=FormsTriggers.GetText(formsRuleDraft.Trigger);
			comboTrigger.SelectionChangeCommitted+=(o,args) => ShowTrigger();
			foreach(RadioButton radioButton in new[] { radioEveryVisit,radioAppointmentTypes,radioAnyPlan,radioThesePlans }) {
				radioButton.Click+=(o,args) => EnableLists();
			}
			radioEveryVisit.Checked=formsRuleDraft.IsEveryVisit;
			radioAppointmentTypes.Checked=!formsRuleDraft.IsEveryVisit;
			FillChecked(listAppointmentTypes,_formsRuleChoices.AppointmentTypes,formsRuleDraft.AppointmentTypeNums);
			textCodes.Text=formsRuleDraft.CodeRangesText;
			radioAnyPlan.Checked=formsRuleDraft.IsAnyPlan;
			radioThesePlans.Checked=!formsRuleDraft.IsAnyPlan;
			FillChecked(listPlans,_formsRuleChoices.DiscountPlans,formsRuleDraft.DiscountPlanNums);
			FillChecked(listExclude,_formsRuleChoices.DiscountPlans,formsRuleDraft.ExcludeDiscountPlanNums);
			if(formsRuleDraft.JoinedSince!=null) {
				textJoined.Value=formsRuleDraft.JoinedSince.Value.ToDateTime(TimeOnly.MinValue);
			}
			textUndated.Text=formsRuleDraft.UndatedSubsAfterText;
			ShowTrigger();
			EnableLists();
		}

		///<summary>The records offered: the visible ones, and the hidden ones the rule names already.</summary>
		private static List<ApiSettingChoice> GetOffered(List<ApiSettingChoice> listChoices,IEnumerable<long> listNumsNamed) {
			HashSet<long> hashSetNamed=new HashSet<long>(listNumsNamed);
			return listChoices.Where(x => !x.IsHidden || hashSetNamed.Contains(x.Num)).ToList();
		}

		private static void FillChecked(ListBox listBox,List<ApiSettingChoice> listChoices,List<long> listNumsChecked) {
			List<ApiSettingChoice> listOffered=GetOffered(listChoices,listNumsChecked);
			//A record this computer does not have stays checked, by its number, so a save keeps it.
			foreach(long num in listNumsChecked.Where(x => !listChoices.Any(y => y.Num==x))) {
				listOffered.Add(new ApiSettingChoice(num,FormsRuleChoices.GetName(listChoices,num,"Record")));
			}
			for(int i=0;i<listOffered.Count;i++) {
				listBox.Items.Add(listOffered[i].ToString(),listOffered[i]);
				listBox.SetSelected(i,listNumsChecked.Contains(listOffered[i].Num));
			}
		}

		private static void MoveUp(double offset,params FrameworkElement[] arrayElements) {
			foreach(FrameworkElement element in arrayElements) {
				element.Margin=new Thickness(element.Margin.Left,element.Margin.Top-offset,element.Margin.Right,element.Margin.Bottom);
			}
		}

		private void ShowIntervalDays() {
			bool isInterval=comboFrequency.GetSelected<string>()==FormsFrequencies.Interval;
			textIntervalDays.Visible=isInterval;
			labelDays.Visible=isInterval;
		}

		private void ShowTrigger() {
			string trigger=_formsRuleOld?.Trigger??comboTrigger.GetSelected<string>()??FormsTriggers.Patient;
			panelPatient.Visibility=trigger==FormsTriggers.Patient ? Visibility.Visible : Visibility.Collapsed;
			panelAppointment.Visibility=trigger==FormsTriggers.Appointment ? Visibility.Visible : Visibility.Collapsed;
			panelTreatment.Visibility=trigger==FormsTriggers.Treatment ? Visibility.Visible : Visibility.Collapsed;
			panelDiscountPlan.Visibility=trigger==FormsTriggers.DiscountPlan ? Visibility.Visible : Visibility.Collapsed;
		}

		///<summary>The appointment types are picked only for "these types", the plans only for "these plans".</summary>
		private void EnableLists() {
			listAppointmentTypes.IsEnabled=radioAppointmentTypes.Checked;
			listPlans.IsEnabled=radioThesePlans.Checked;
		}

		private void EnableTask() {
			bool hasTask=checkTask.Checked==true;
			foreach(FrameworkElement element in new FrameworkElement[] { labelTaskList,comboTaskList,labelPriority,comboPriority,labelTaskText,textTaskText,
				labelIncludeFields,listIncludeFields,labelNoAnswers })
			{
				element.IsEnabled=hasTask;
			}
		}

		private List<string> GetIncludeFieldsChecked() {
			return listIncludeFields.GetListSelected<string>();
		}

		///<summary>The answers a task may name: the chosen form's fields' reportable names, and any the rule names already (kept checked).</summary>
		private void FillIncludeFields(List<string> listChecked) {
			long eFormDefNum=_formsRuleOld?.EFormDefNum??comboForm.GetSelected<FormsRuleForm>()?.EFormDefNum??0;
			List<string> listNames=(_formsRuleChoices.GetForm(eFormDefNum)?.ReportableNames??new List<string>()).ToList();
			listNames.AddRange(listChecked.Where(x => !listNames.Contains(x,StringComparer.Ordinal)));
			listIncludeFields.Items.Clear();
			for(int i=0;i<listNames.Count;i++) {
				listIncludeFields.Items.Add(listNames[i],listNames[i]);
				listIncludeFields.SetSelected(i,listChecked.Contains(listNames[i],StringComparer.Ordinal));
			}
			listIncludeFields.Visible=listNames.Count>0;
			labelNoAnswers.Visible=listNames.Count==0;
		}

		///<summary>The rows as a draft; "" or the problem of a row the window reads itself (the date).</summary>
		private string GetDraft(out FormsRuleDraft formsRuleDraft) {
			formsRuleDraft=new FormsRuleDraft();
			formsRuleDraft.EFormDefNum=_formsRuleOld?.EFormDefNum??comboForm.GetSelected<FormsRuleForm>()?.EFormDefNum??0;
			formsRuleDraft.ClinicNum=comboClinic.GetSelected<ApiSettingChoice>()?.Num??0;
			formsRuleDraft.Trigger=_formsRuleOld?.Trigger??comboTrigger.GetSelected<string>()??"";
			formsRuleDraft.Frequency=comboFrequency.GetSelected<string>()??"";
			formsRuleDraft.IntervalDaysText=textIntervalDays.Text;
			formsRuleDraft.MinAgeText=textMinAge.Text;
			formsRuleDraft.MaxAgeText=textMaxAge.Text;
			formsRuleDraft.IsEveryVisit=radioEveryVisit.Checked;
			formsRuleDraft.AppointmentTypeNums=listAppointmentTypes.GetListSelected<ApiSettingChoice>().Select(x => x.Num).ToList();
			formsRuleDraft.CodeRangesText=textCodes.Text;
			formsRuleDraft.IsAnyPlan=radioAnyPlan.Checked;
			formsRuleDraft.DiscountPlanNums=listPlans.GetListSelected<ApiSettingChoice>().Select(x => x.Num).ToList();
			formsRuleDraft.ExcludeDiscountPlanNums=listExclude.GetListSelected<ApiSettingChoice>().Select(x => x.Num).ToList();
			formsRuleDraft.UndatedSubsAfterText=textUndated.Text;
			formsRuleDraft.RequiredBeforeVisit=checkRequired.Checked==true;
			formsRuleDraft.StaffPresentOnly=checkStaffPresent.Checked==true;
			formsRuleDraft.HasTask=checkTask.Checked==true;
			formsRuleDraft.TaskListNum=comboTaskList.GetSelected<ApiSettingChoice>()?.Num??0;
			formsRuleDraft.PriorityDefNum=comboPriority.GetSelected<ApiSettingChoice>()?.Num??0;
			formsRuleDraft.TaskText=textTaskText.Text;
			formsRuleDraft.IncludeFields=GetIncludeFieldsChecked();
			if(formsRuleDraft.Trigger==FormsTriggers.DiscountPlan && textJoined.Text.Trim()!="") {
				if(!textJoined.IsValid()) {
					return "Joined on or after: type a date, or leave it blank.";
				}
				formsRuleDraft.JoinedSince=DateOnly.FromDateTime(textJoined.Value);
			}
			else if(formsRuleDraft.Trigger!=FormsTriggers.DiscountPlan) {
				formsRuleDraft.JoinedSince=_formsRuleDraft.JoinedSince;
			}
			return "";
		}

		private void FrmFormsDueRuleEdit_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butOK.IsAltKey(Key.O,e)) {
				butOK_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
		}

		private void FrmFormsDueRuleEdit_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(_isSaving) {
				e.Cancel=true;
			}
		}

		private async void butOK_Click(object? sender,EventArgs e) {
			if(_isSaving) {
				return;
			}
			string problem=GetDraft(out FormsRuleDraft formsRuleDraft);
			if(problem=="") {
				problem=FormsRuleLogic.Check(formsRuleDraft,_formsRuleChoices);
			}
			if(problem!="") {
				MsgBox.Show(this,problem);
				return;
			}
			string missing=FormsRuleLogic.GetMissingPermission(_funcIsAuthorized);
			if(missing!="") {
				MsgBox.Show(this,missing);
				return;
			}
			if(_funcSave==null) {
				IsDialogOK=true;
				return;
			}
			Func<FormsRuleDraft,FormsRule> funcSave=_funcSave;
			SetSaving(true);
			try {
				RuleSaved=await System.Threading.Tasks.Task.Run(() => funcSave(formsRuleDraft));
			}
			catch(ApiPreconditionFailedException ex) {
				ApiLog.Write("A forms due rule could not be saved: "+ex.ToLogLine());
				SetSaving(false);
				IsChangedElsewhere=true;
				MsgBox.Show(this,ex.Message);
				IsDialogOK=false;
				return;
			}
			catch(ApiException ex) {
				//409, 422, 403 or the API down: the API's message, and the window stays open with what was typed.
				ApiLog.Write("A forms due rule could not be saved: "+ex.ToLogLine());
				SetSaving(false);
				MsgBox.Show(this,FormsRuleLogic.GetSaveProblem(ex));
				return;
			}
			catch(ArgumentException ex) {
				ApiLog.Write("A forms due rule was not sent: "+ex.GetType().Name);
				SetSaving(false);
				MsgBox.Show(this,ex.Message);
				return;
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("A forms due rule could not be saved: "+ex.GetType().Name);
				SetSaving(false);
				MsgBox.Show(this,"The due rule could not be saved: "+ex.Message);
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
