// PREDET-2 (docs/specs/predetermination-decision.md, sections 2 to 5): Setup > Family / Insurance > Predeterminations. The program's two settings
// (PredetSettings: the candidate codes, edited and checked as Edit Carrier's preauthorization list is, and the quiet time) and the OpenPMS API's
// follow-up job settings (PredetClient: the portion rise tolerance, the days, the answers measured and the task list), read and saved through
// the API on a worker thread. The window holds no rules of its own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Task=System.Threading.Tasks.Task;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TasksArea;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDental {
	///<summary>The caller checks Setup before opening it (Setup is checked again by ForkSettings.Save); the API checks Workflow Setup for its part.
	///</summary>
	public partial class FormPredeterminationSetup:FormODBase {
		private PredetClient? _predetClient;
		///<summary>The follow-up job as read; null while it is being read.</summary>
		private PredetFollowUpRead? _predetFollowUpRead;
		///<summary>The task list of each combo item, 0 for the API's default (the front desk's).</summary>
		private readonly List<long> _listTaskListNums=new List<long>();
		///<summary>Null when the task lists are read from the database.</summary>
		private TaskListTreeAnswer? _taskListTreeAnswer;

		public FormPredeterminationSetup() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		private async void FormPredeterminationSetup_Load(object? sender,EventArgs e) {
			try {
				textCodes.Text=CarrierPreAuths.ToDisplay(PredetSettings.GetCandidateCodes());
				textQuiet.Text=PredetSettings.GetQuietMinutes().ToString(CultureInfo.CurrentCulture);
				SetFollowUpEnabled(false);
				_predetClient=PredetL.CreateClient();
				if(_predetClient==null) {
					FillFollowUp(new PredetFollowUpRead { NotShownMessage=Lan.g(this,"This computer has no OpenPMS API address, so the follow-up settings the API "
						+"keeps are not shown.") },new List<TaskList>());
					return;
				}
				PredetClient predetClient=_predetClient;
				List<TaskList> listTaskLists;
				if(TaskReads.IsOn()) {//READS-SETUP: every task list in one answer
					_taskListTreeAnswer=await TaskSideReads.ReadTreeAsync(CancellationToken.None);
					if(IsDisposed) {
						return;
					}
					listTaskLists=_taskListTreeAnswer.GetActive(x => x.DateType==TaskDateType.None);
				}
				else {
					listTaskLists=TaskLists.GetForDateType(TaskDateType.None,false);
				}
				listTaskLists=listTaskLists.OrderBy(x => x.Descript,StringComparer.CurrentCultureIgnoreCase).ToList();
				PredetFollowUpRead predetFollowUpRead=await Task.Run(() => predetClient.ReadFollowUp());
				if(IsDisposed) {
					return;
				}
				FillFollowUp(predetFollowUpRead,listTaskLists);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: the setup window could not be filled: "+ex.GetType().Name);
				labelFollowUpStatus.Text=Lan.g(this,"The follow-up settings could not be read.");
			}
		}

		///<summary>Shows the follow-up job's settings, or why they are not shown (the part is then read only). The gallery calls it too.</summary>
		private void FillFollowUp(PredetFollowUpRead predetFollowUpRead,List<TaskList> listTaskLists) {
			_predetFollowUpRead=predetFollowUpRead;
			PredetFollowUpSettings predetFollowUpSettings=predetFollowUpRead.Settings;
			textTolerance.Text=predetFollowUpSettings.PortionRiseTolerance.ToString("F2",CultureInfo.CurrentCulture);
			textDaysBefore.Text=predetFollowUpSettings.DaysBeforeAppointment.ToString(CultureInfo.CurrentCulture);
			textDaysToAnswer.Text=predetFollowUpSettings.DefaultDaysToAnswer.ToString(CultureInfo.CurrentCulture);
			textAnswersMeasured.Text=predetFollowUpSettings.AnswersMeasured.ToString(CultureInfo.CurrentCulture);
			textAnswersNeeded.Text=predetFollowUpSettings.AnswersNeeded.ToString(CultureInfo.CurrentCulture);
			comboTaskList.Items.Clear();
			_listTaskListNums.Clear();
			comboTaskList.Items.Add(Lan.g(this,"The front desk's (the API's default)"));
			_listTaskListNums.Add(0);
			foreach(TaskList taskList in listTaskLists) {
				comboTaskList.Items.Add(taskList.Descript);
				_listTaskListNums.Add(taskList.TaskListNum);
			}
			if(predetFollowUpSettings.TaskListNum>0 && !_listTaskListNums.Contains(predetFollowUpSettings.TaskListNum)) {
				//NAMES: a list not offered here, by its description; a deleted one says so
				TaskList? taskListSaved=_taskListTreeAnswer==null ? TaskLists.GetOne(predetFollowUpSettings.TaskListNum) : _taskListTreeAnswer.Get(predetFollowUpSettings.TaskListNum)?.TaskList;
				comboTaskList.Items.Add(taskListSaved==null ? Lan.g(this,"A deleted task list") : taskListSaved.Descript);
				_listTaskListNums.Add(predetFollowUpSettings.TaskListNum);
			}
			comboTaskList.SelectedIndex=Math.Max(0,_listTaskListNums.IndexOf(predetFollowUpSettings.TaskListNum));
			if(!predetFollowUpRead.IsShown) {
				//Not read: blank, not the defaults, so nothing seems to be the API's value.
				foreach(Control control in new Control[] { textTolerance,textDaysBefore,textDaysToAnswer,textAnswersMeasured,textAnswersNeeded }) {
					control.Text="";
				}
				comboTaskList.Items.Clear();
				_listTaskListNums.Clear();
				labelFollowUpStatus.Text=predetFollowUpRead.NotShownMessage;
				SetFollowUpEnabled(false);
				return;
			}
			labelFollowUpStatus.Text=Lan.g(this,"The OpenPMS API keeps these and files the follow-up tasks: a portion that rose, and no answer before the "
				+"appointment.");
			SetFollowUpEnabled(true);
		}

		private void SetFollowUpEnabled(bool isEnabled) {
			foreach(Control control in new Control[] { textTolerance,textDaysBefore,textDaysToAnswer,textAnswersMeasured,textAnswersNeeded,comboTaskList }) {
				control.Enabled=isEnabled;
			}
		}

		///<summary>Adds the codes picked in the procedure code list to the end of the box, as Edit Carrier does.</summary>
		private void butCodes_Click(object? sender,EventArgs e) {
			using FormProcCodes formProcCodes=new FormProcCodes();
			formProcCodes.IsSelectionMode=true;
			formProcCodes.CanAllowMultipleSelections=true;
			if(formProcCodes.ShowDialog()!=DialogResult.OK) {
				return;
			}
			List<string> listCodesPicked=formProcCodes.ListProcedureCodesSelected.Select(x => x.ProcCode).ToList();
			string codes=CarrierPreAuths.Merge(CarrierPreAuths.FromDisplay(textCodes.Text).Replace(" ",""),listCodesPicked);
			textCodes.Text=CarrierPreAuths.ToDisplay(codes);
		}

		///<summary>The follow-up settings typed, or null with the problem shown.</summary>
		private PredetFollowUpSettings? GetFollowUpSettings() {
			if(!textTolerance.IsValid() || !textDaysBefore.IsValid() || !textDaysToAnswer.IsValid() || !textAnswersMeasured.IsValid()
				|| !textAnswersNeeded.IsValid())
			{
				MsgBox.Show(this,"Please fix the follow-up settings in red first.");
				return null;
			}
			PredetFollowUpSettings predetFollowUpSettings=new PredetFollowUpSettings {
				PortionRiseTolerance=(decimal)textTolerance.Value,
				DaysBeforeAppointment=textDaysBefore.Value,
				DefaultDaysToAnswer=textDaysToAnswer.Value,
				AnswersMeasured=textAnswersMeasured.Value,
				AnswersNeeded=textAnswersNeeded.Value,
				TaskListNum=comboTaskList.SelectedIndex>=0 && comboTaskList.SelectedIndex<_listTaskListNums.Count ? _listTaskListNums[comboTaskList.SelectedIndex] : 0,
				PriorityDefNum=_predetFollowUpRead?.Settings.PriorityDefNum??0,
			};
			List<string> listProblems=predetFollowUpSettings.Check();
			if(listProblems.Count>0) {
				MessageBox.Show(this,string.Join("\r\n",listProblems));
				return null;
			}
			return predetFollowUpSettings;
		}

		private async void butSave_Click(object? sender,EventArgs e) {
			try {
				await SaveAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("PREDET: the setup window could not save: "+ex.GetType().Name);
				MessageBox.Show(this,Lan.g(this,"The settings could not be saved:")+" "+ex.Message);
				butSave.Enabled=true;
			}
		}

		private async Task SaveAsync() {
			PreAuthCodesCheck preAuthCodesCheck=CarrierPreAuths.Check(textCodes.Text);
			if(!preAuthCodesCheck.IsValid) {
				MessageBox.Show(this,preAuthCodesCheck.Error);
				textCodes.Focus();
				return;
			}
			if(preAuthCodesCheck.ListUnknownCodes.Count>0) {
				string message=Lan.g(this,"These procedure codes do not exist yet:")+" "+string.Join(", ",preAuthCodesCheck.ListUnknownCodes)+"\r\n"
					+Lan.g(this,"Save them in the list anyway?");
				if(MessageBox.Show(this,message,"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					textCodes.Focus();
					return;
				}
			}
			if(!textQuiet.IsValid()) {
				MsgBox.Show(this,"The quiet time is a number of minutes from 1 to 240.");
				textQuiet.Focus();
				return;
			}
			PredetFollowUpSettings? predetFollowUpSettings=null;
			bool isFollowUpShown=_predetFollowUpRead!=null && _predetFollowUpRead.IsShown && _predetClient!=null;
			if(isFollowUpShown) {
				predetFollowUpSettings=GetFollowUpSettings();
				if(predetFollowUpSettings==null) {
					return;
				}
			}
			try {
				PredetSettings.Save(preAuthCodesCheck.Codes,textQuiet.Value);
			}
			catch(Exception ex) when(ex is ApplicationException || ex is ODException) {
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(isFollowUpShown && predetFollowUpSettings!=null && IsFollowUpChanged(_predetFollowUpRead!.Settings,predetFollowUpSettings)) {
				butSave.Enabled=false;
				PredetClient predetClient=_predetClient!;
				PredetFollowUpRead predetFollowUpRead=_predetFollowUpRead;
				try {
					await Task.Run(() => predetClient.SaveFollowUp(predetFollowUpRead,predetFollowUpSettings));
				}
				catch(ApiException ex) {
					ApiLog.Write("PREDET: the follow-up settings were not saved: "+ex.ToLogLine());
					butSave.Enabled=true;
					MessageBox.Show(this,Lan.g(this,"The codes and the quiet time were saved; the follow-up settings were not:")+" "+ex.Message);
					return;
				}
			}
			DialogResult=DialogResult.OK;
		}

		private static bool IsFollowUpChanged(PredetFollowUpSettings settingsOld,PredetFollowUpSettings settingsNew) {
			return settingsOld.PortionRiseTolerance!=settingsNew.PortionRiseTolerance
				|| settingsOld.DaysBeforeAppointment!=settingsNew.DaysBeforeAppointment
				|| settingsOld.DefaultDaysToAnswer!=settingsNew.DefaultDaysToAnswer
				|| settingsOld.AnswersMeasured!=settingsNew.AnswersMeasured
				|| settingsOld.AnswersNeeded!=settingsNew.AnswersNeeded
				|| settingsOld.TaskListNum!=settingsNew.TaskListNum;
		}
	}
}
