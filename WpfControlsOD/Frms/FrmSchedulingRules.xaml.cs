// API-SET-3 (docs/specs/api-practice-settings.md, sections 4 and 5): Setup > Appointments > Online Scheduling, the booking rule sets the OpenPMS API
// keeps. A grid of the rule sets by name (name, enabled, clinic with clinics, who may book, the open days), the reason in place of the grid when the API
// does not serve them or does not answer, and Add, Edit, Delete, Reload and Close. Edit reads the rule set again (its ETag) and opens its window
// (FrmSchedulingRuleEdit); Delete checks the permission first, asks, then reads the rule set again and sends the delete with If-Match. A rule set changed
// on another computer (412) is said and the list read again. The logic is in OpenPmsDentalBusiness.Api.Scheduling (SchedulingRuleLogic,
// SchedulingRulesClient); this window only connects it to the controls.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the Online Scheduling window needs: the practice's records to pick from and name, the client (the signed-in user's session; null in
	///the gallery), the gallery's fictional rule sets shown without reading, and the program's procedure code picker.</summary>
	public sealed class SchedulingRulesWindowData {
		public SchedulingRuleChoices Choices { get; set; }=new SchedulingRuleChoices();
		///<summary>Reads and saves; null in the gallery.</summary>
		public SchedulingRulesClient? Client { get; set; }
		///<summary>The gallery's rule sets (or why they are not shown), shown when the window opens without reading; null in the program.</summary>
		public SchedulingRulesRead? Preloaded { get; set; }
		///<summary>Opens the program's procedure code list to pick the late fee code: the code, or null on Cancel; null where there is no picker (the
		///gallery).</summary>
		public Func<string?>? FuncPickProcCode { get; set; }

		///<summary>The OpenPMS API of this computer and the signed-in user's session, the records from this database's caches.</summary>
		public static SchedulingRulesWindowData ForThisComputer(string address,Func<string?>? funcPickProcCode) {
			return new SchedulingRulesWindowData {
				Choices=SchedulingRuleChoices.ForThisDatabase(),
				Client=new SchedulingRulesClient(ApiConnection.GetSession,address),
				FuncPickProcCode=funcPickProcCode,
			};
		}
	}

	public partial class FrmSchedulingRules:FrmODBase {
		private readonly SchedulingRulesWindowData _schedulingRulesWindowData;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;
		private bool _isBusy;

		///<summary>funcIsAuthorized: Security.IsAuthorized without its message in the program (the click says which permission is missing).</summary>
		public FrmSchedulingRules(SchedulingRulesWindowData schedulingRulesWindowData,Func<EnumPermType,bool> funcIsAuthorized) {
			_schedulingRulesWindowData=schedulingRulesWindowData;
			_funcIsAuthorized=funcIsAuthorized;
			InitializeComponent();
			Load+=FrmSchedulingRules_Load;
			PreviewKeyDown+=FrmSchedulingRules_PreviewKeyDown;
			FormClosing+=FrmSchedulingRules_FormClosing;
			gridRules.CellDoubleClick+=(sender,e) => Run(EditAsync,"edited");
			butAdd.Click+=(sender,e) => Run(AddAsync,"added");
			butEdit.Click+=(sender,e) => Run(EditAsync,"edited");
			butDelete.Click+=(sender,e) => Run(DeleteAsync,"deleted");
			butReload.Click+=(sender,e) => Run(ReadAsync,"read");
		}

		///<summary>The rule sets as last read (or why they are not shown); null until read.</summary>
		public SchedulingRulesRead? Read { get; private set; }

		private async void FrmSchedulingRules_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			try {
				if(_schedulingRulesWindowData.Preloaded!=null) {
					Show(_schedulingRulesWindowData.Preloaded);
					return;
				}
				await ReadAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("The online scheduling rule sets could not be shown: "+ex.GetType().Name);
				Show(SchedulingRulesRead.NotServed("The rule sets could not be read: "+ex.Message));
			}
		}

		///<summary>A button's work, its failure said and logged (async void: an event handler).</summary>
		private async void Run(Func<System.Threading.Tasks.Task> funcTask,string verb) {
			if(_isBusy) {
				return;
			}
			try {
				await funcTask();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("An online scheduling rule set could not be "+verb+": "+ex.GetType().Name);
				MsgBox.Show(this,"The rule set could not be "+verb+": "+ex.Message);
			}
		}

		private async System.Threading.Tasks.Task ReadAsync() {
			SchedulingRulesClient? schedulingRulesClient=_schedulingRulesWindowData.Client;
			if(schedulingRulesClient==null) {
				return;
			}
			SetBusy(true);
			try {
				SchedulingRulesRead schedulingRulesRead=await System.Threading.Tasks.Task.Run(() => schedulingRulesClient.Read());
				Show(schedulingRulesRead);
			}
			catch(ApiUnavailableException ex) {
				ApiLog.Write("The online scheduling rule sets could not be read: "+ex.ToLogLine());
				Show(SchedulingRulesRead.NotServed(ex.GetNoAnswerText(SchedulingRulesClient.GetNotAnsweringMessage(schedulingRulesClient.Address))));
			}
			catch(ApiException ex) {
				ApiLog.Write("The online scheduling rule sets could not be read: "+ex.ToLogLine());
				Show(SchedulingRulesRead.NotServed(ex.Message));
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>The rule sets, or why they are not shown, in place of the grid.</summary>
		private void Show(SchedulingRulesRead schedulingRulesRead) {
			Read=schedulingRulesRead;
			bool isServed=schedulingRulesRead.IsServed;
			gridRules.Visible=isServed;
			butAdd.Visible=isServed;
			butEdit.Visible=isServed;
			butDelete.Visible=isServed;
			labelMessage.Visible=!isServed;
			labelMessage.Text=isServed ? "" : schedulingRulesRead.NotServedMessage;
			labelNote.Text=isServed ? "Patients and staff book online under the enabled rule set of their clinic. Saving needs Patient Services Setup." : "";
			Fill();
		}

		private void Fill() {
			SchedulingRuleChoices schedulingRuleChoices=_schedulingRulesWindowData.Choices;
			long ruleNumSelected=GetSelected()?.RuleNum??0;
			gridRules.BeginUpdate();
			gridRules.Columns.Clear();
			gridRules.Columns.Add(new GridColumn("Name",160) { IsWidthDynamic=true });
			gridRules.Columns.Add(new GridColumn("Enabled",60,System.Windows.HorizontalAlignment.Center));
			if(schedulingRuleChoices.HasClinics) {
				gridRules.Columns.Add(new GridColumn("Clinic",90));
			}
			gridRules.Columns.Add(new GridColumn("Who may book",270));
			gridRules.Columns.Add(new GridColumn("Open days",140));
			gridRules.ListGridRows.Clear();
			foreach(SchedulingRule schedulingRule in Read?.Rules??new List<SchedulingRule>()) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(schedulingRule.Name);
				gridRow.Cells.Add(schedulingRule.IsEnabled ? "X" : "");
				if(schedulingRuleChoices.HasClinics) {
					gridRow.Cells.Add(SchedulingRuleLogic.GetClinicText(schedulingRule.ClinicNum,schedulingRuleChoices));
				}
				gridRow.Cells.Add(SchedulingRuleLogic.GetAudiencesText(schedulingRule.Audiences));
				gridRow.Cells.Add(SchedulingRuleLogic.GetOpenDaysText(schedulingRule.Days));
				gridRow.Tag=schedulingRule;
				gridRules.ListGridRows.Add(gridRow);
			}
			gridRules.EndUpdate();
			Select(ruleNumSelected);
		}

		private void Select(long ruleNum) {
			for(int i=0;i<gridRules.ListGridRows.Count;i++) {
				if(gridRules.ListGridRows[i].Tag is SchedulingRule schedulingRule && schedulingRule.RuleNum==ruleNum) {
					gridRules.SetSelected(i);
					return;
				}
			}
		}

		private SchedulingRule? GetSelected() {
			int index=gridRules.GetSelectedIndex();
			if(index<0 || index>=gridRules.ListGridRows.Count) {
				return null;
			}
			return gridRules.ListGridRows[index].Tag as SchedulingRule;
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in new[] { butAdd,butEdit,butDelete,butReload }) {
				button.IsEnabled=!isBusy;
			}
		}

		///<summary>Whether the user may save rule sets; when not, the click says which permission is missing.</summary>
		private bool CheckPermission() {
			string missing=SchedulingRuleLogic.GetMissingPermission(_funcIsAuthorized);
			if(missing=="") {
				return true;
			}
			MsgBox.Show(this,missing);
			return false;
		}

		private async System.Threading.Tasks.Task AddAsync() {
			if(Read==null || !Read.IsServed || !CheckPermission()) {
				return;
			}
			await OpenAsync(null,"");
		}

		private async System.Threading.Tasks.Task EditAsync() {
			SchedulingRule? schedulingRuleListed=GetSelected();
			SchedulingRulesClient? schedulingRulesClient=_schedulingRulesWindowData.Client;
			if(schedulingRuleListed==null) {
				MsgBox.Show(this,"Select a rule set first.");
				return;
			}
			if(schedulingRulesClient==null) {
				return;
			}
			SetBusy(true);
			ApiResponse<SchedulingRule> apiResponse;
			try {
				apiResponse=await System.Threading.Tasks.Task.Run(() => schedulingRulesClient.GetFresh(schedulingRuleListed));
			}
			catch(ApiPreconditionFailedException ex) {
				SetBusy(false);
				MsgBox.Show(this,ex.Message);
				await ReadAsync();
				return;
			}
			finally {
				SetBusy(false);
			}
			await OpenAsync(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>The rule set window on schedulingRuleOld (as read, with eTag), or on a new rule set; the list read again after a save or a 412.</summary>
		private async System.Threading.Tasks.Task OpenAsync(SchedulingRule? schedulingRuleOld,string eTag) {
			SchedulingRulesClient? schedulingRulesClient=_schedulingRulesWindowData.Client;
			SchedulingRuleChoices schedulingRuleChoices=_schedulingRulesWindowData.Choices;
			Func<SchedulingRuleDraft,SchedulingRule>? funcSave=null;
			if(schedulingRulesClient!=null) {
				string idempotencyKey=Guid.NewGuid().ToString("N");
				funcSave=schedulingRuleDraft => schedulingRulesClient.Save(schedulingRuleDraft,schedulingRuleChoices,schedulingRuleOld,eTag,idempotencyKey);
			}
			FrmSchedulingRuleEdit frmSchedulingRuleEdit=new FrmSchedulingRuleEdit(schedulingRuleChoices,schedulingRuleOld,funcSave,_funcIsAuthorized,
				_schedulingRulesWindowData.FuncPickProcCode);
			frmSchedulingRuleEdit.ShowDialog();
			if(frmSchedulingRuleEdit.IsChangedElsewhere || (frmSchedulingRuleEdit.IsDialogOK && frmSchedulingRuleEdit.RuleSaved!=null)) {
				await ReadAsync();
				if(frmSchedulingRuleEdit.RuleSaved!=null) {
					Select(frmSchedulingRuleEdit.RuleSaved.RuleNum);
				}
			}
		}

		private async System.Threading.Tasks.Task DeleteAsync() {
			SchedulingRule? schedulingRuleListed=GetSelected();
			SchedulingRulesClient? schedulingRulesClient=_schedulingRulesWindowData.Client;
			if(schedulingRuleListed==null) {
				MsgBox.Show(this,"Select a rule set first.");
				return;
			}
			if(!CheckPermission() || schedulingRulesClient==null) {
				return;
			}
			string text="Delete the rule set "+schedulingRuleListed.Name+"? Online booking for its clinic and the people it lets book stops until another "
				+"enabled rule set covers them.";
			if(!MsgBox.Show(this,MsgBoxButtons.YesNo,text)) {
				return;
			}
			SetBusy(true);
			try {
				await System.Threading.Tasks.Task.Run(() => schedulingRulesClient.DeleteListed(schedulingRuleListed));
			}
			catch(ApiException ex) {
				ApiLog.Write("An online scheduling rule set could not be deleted: "+ex.ToLogLine());
				SetBusy(false);
				MsgBox.Show(this,SchedulingRuleLogic.GetSaveProblem(ex));
			}
			finally {
				SetBusy(false);
			}
			await ReadAsync();
		}

		private void FrmSchedulingRules_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
			}
		}

		private void FrmSchedulingRules_FormClosing(object? sender,System.ComponentModel.CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			Close();
		}
	}
}
