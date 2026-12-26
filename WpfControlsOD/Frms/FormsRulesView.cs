// API-SET-2 (docs/specs/api-practice-settings.md, section 5): Setup > Forms and Notes > eForms' Due Rules tab, the forms due rules the OpenPMS API keeps. A grid of the
// rules in their order (form, when it is due, ages, clinic with clinics, required before the visit, staff present only), the reason in place of the
// grid when the API does not serve them, and Add, Edit, Delete, Up, Down and Reload. Edit reads the rule again (its ETag) and opens Edit Due Rule
// (FrmFormsDueRuleEdit); Delete, Up and Down check the permission first, then read each rule they change again and send it with If-Match. A rule
// changed on another computer (412) is said and the list read again. The rules read are handed to the Forms tab's "Due when" column. The logic is in
// OpenPmsDentalBusiness.Api.Forms (FormsRuleLogic, FormsRulesClient); this class only connects it to the controls.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Forms;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the Due Rules tab needs: the practice's records to pick from and name, the client (the signed-in user's session; null in the gallery),
	///and the gallery's fictional rules, shown without reading.</summary>
	public sealed class FormsRulesWindowData {
		public FormsRuleChoices Choices { get; set; }=new FormsRuleChoices();
		///<summary>Reads and saves; null in the gallery.</summary>
		public FormsRulesClient? Client { get; set; }
		///<summary>The gallery's rules (or why they are not shown), shown when the window opens without reading; null in the program.</summary>
		public FormsRulesRead? Preloaded { get; set; }

		///<summary>The OpenPMS API of this computer and the signed-in user's session, the records from this database's caches.</summary>
		public static FormsRulesWindowData ForThisComputer(string address) {
			return new FormsRulesWindowData {
				Choices=FormsRuleChoices.ForThisDatabase(),
				Client=new FormsRulesClient(ApiConnection.GetSession,address),
			};
		}
	}

	///<summary>The Due Rules tab's controls and what its buttons do.</summary>
	public sealed class FormsRulesTab {
		private readonly FrmODBase _frmODBase;
		private readonly FormsRulesWindowData _formsRulesWindowData;
		private readonly Func<EnumPermType,bool> _funcIsAuthorized;
		private readonly Grid _grid;
		private readonly Label _labelMessage;
		private readonly Label _labelNote;
		private readonly Button[] _arrayButtonsServed;
		private readonly Button _butReload;
		private readonly Action<FormsRulesRead> _actionRead;
		private readonly Func<long> _funcEFormDefNumSelected;
		private bool _isBusy;

		///<summary>arrayButtonsServed: Add, Edit, Delete, Up and Down, in that order (shown only when the rules are). actionRead: told each time the rules are
		///read (the Forms tab's column). funcEFormDefNumSelected: the form selected in the Forms tab, a new rule's form (0 for none).</summary>
		public FormsRulesTab(FrmODBase frmODBase,FormsRulesWindowData formsRulesWindowData,Func<EnumPermType,bool> funcIsAuthorized,Grid grid,Label labelMessage,
			Label labelNote,Button[] arrayButtonsServed,Button butReload,Action<FormsRulesRead> actionRead,Func<long> funcEFormDefNumSelected)
		{
			_frmODBase=frmODBase;
			_formsRulesWindowData=formsRulesWindowData;
			_funcIsAuthorized=funcIsAuthorized;
			_grid=grid;
			_labelMessage=labelMessage;
			_labelNote=labelNote;
			_arrayButtonsServed=arrayButtonsServed;
			_butReload=butReload;
			_actionRead=actionRead;
			_funcEFormDefNumSelected=funcEFormDefNumSelected;
			_labelNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			_labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			_labelMessage.IsWrap=true;
			_grid.CellDoubleClick+=(sender,e) => Run(EditAsync,"edited");
			arrayButtonsServed[0].Click+=(sender,e) => Run(AddAsync,"added");
			arrayButtonsServed[1].Click+=(sender,e) => Run(EditAsync,"edited");
			arrayButtonsServed[2].Click+=(sender,e) => Run(DeleteAsync,"deleted");
			arrayButtonsServed[3].Click+=(sender,e) => Run(() => MoveAsync(isUp:true),"moved");
			arrayButtonsServed[4].Click+=(sender,e) => Run(() => MoveAsync(isUp:false),"moved");
			_butReload.Click+=(sender,e) => Run(ReadAsync,"read");
		}

		public FormsRulesRead? Read { get; private set; }

		public bool IsBusy {
			get {
				return _isBusy;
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
				ApiLog.Write("A forms due rule could not be "+verb+": "+ex.GetType().Name);
				MsgBox.Show(_frmODBase,"The due rule could not be "+verb+": "+ex.Message);
			}
		}

		///<summary>The rules when the window opens: the gallery's, or read on a background thread.</summary>
		public async System.Threading.Tasks.Task LoadAsync() {
			if(_formsRulesWindowData.Preloaded!=null) {
				Show(_formsRulesWindowData.Preloaded);
				return;
			}
			await ReadAsync();
		}

		private async System.Threading.Tasks.Task ReadAsync() {
			FormsRulesClient? formsRulesClient=_formsRulesWindowData.Client;
			if(formsRulesClient==null) {
				return;
			}
			SetBusy(true);
			try {
				FormsRulesRead formsRulesRead=await System.Threading.Tasks.Task.Run(() => formsRulesClient.Read());
				Show(formsRulesRead);
			}
			catch(ApiException ex) {
				ApiLog.Write("The forms due rules could not be read: "+ex.ToLogLine());
				Show(FormsRulesRead.NotServed(ex.Message));
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>The rules, or why they are not shown, in place of the grid; the Forms tab told.</summary>
		public void Show(FormsRulesRead formsRulesRead) {
			Read=formsRulesRead;
			bool isServed=formsRulesRead.IsServed;
			_grid.Visible=isServed;
			foreach(Button button in _arrayButtonsServed) {
				button.Visible=isServed;
			}
			_labelMessage.Visible=!isServed;
			_labelMessage.Text=isServed ? "" : formsRulesRead.NotServedMessage;
			_labelNote.Text=isServed ? "Up and Down change the rules' order. Saving needs Patient Services Setup." : "";
			Fill();
			_actionRead(formsRulesRead);
		}

		private void Fill() {
			FormsRuleChoices formsRuleChoices=_formsRulesWindowData.Choices;
			long ruleNumSelected=GetSelected()?.RuleNum??0;
			_grid.BeginUpdate();
			_grid.Columns.Clear();
			_grid.Columns.Add(new GridColumn("Form",160));
			_grid.Columns.Add(new GridColumn("Due when",240) { IsWidthDynamic=true });
			_grid.Columns.Add(new GridColumn("Ages",84));
			if(formsRuleChoices.HasClinics) {
				_grid.Columns.Add(new GridColumn("Clinic",80));
			}
			_grid.Columns.Add(new GridColumn("Before visit",76,System.Windows.HorizontalAlignment.Center));
			_grid.Columns.Add(new GridColumn("Staff only",70,System.Windows.HorizontalAlignment.Center));
			_grid.ListGridRows.Clear();
			foreach(FormsRule formsRule in Read?.Rules??new List<FormsRule>()) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(formsRuleChoices.GetFormName(formsRule.EFormDefNum,formsRule.Description));
				gridRow.Cells.Add(FormsRuleLogic.GetWhenText(formsRule,formsRuleChoices));
				gridRow.Cells.Add(FormsRuleLogic.GetAgesText(formsRule.MinAge,formsRule.MaxAge));
				if(formsRuleChoices.HasClinics) {
					gridRow.Cells.Add(FormsRuleLogic.GetClinicText(formsRule.ClinicNum,formsRuleChoices));
				}
				gridRow.Cells.Add(formsRule.RequiredBeforeVisit==true ? "X" : "");
				gridRow.Cells.Add(formsRule.StaffPresentOnly==true ? "X" : "");
				gridRow.Tag=formsRule;
				_grid.ListGridRows.Add(gridRow);
			}
			_grid.EndUpdate();
			Select(ruleNumSelected);
		}

		private void Select(long ruleNum) {
			for(int i=0;i<_grid.ListGridRows.Count;i++) {
				if(_grid.ListGridRows[i].Tag is FormsRule formsRule && formsRule.RuleNum==ruleNum) {
					_grid.SetSelected(i);
					return;
				}
			}
		}

		private FormsRule? GetSelected() {
			int index=_grid.GetSelectedIndex();
			if(index<0 || index>=_grid.ListGridRows.Count) {
				return null;
			}
			return _grid.ListGridRows[index].Tag as FormsRule;
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in _arrayButtonsServed.Concat(new[] { _butReload })) {
				button.IsEnabled=!isBusy;
			}
		}

		///<summary>Whether the user may save due rules; when not, the click says which permission is missing.</summary>
		private bool CheckPermission() {
			string missing=FormsRuleLogic.GetMissingPermission(_funcIsAuthorized);
			if(missing=="") {
				return true;
			}
			MsgBox.Show(_frmODBase,missing);
			return false;
		}

		private async System.Threading.Tasks.Task AddAsync() {
			if(Read==null || !Read.IsServed || !CheckPermission()) {
				return;
			}
			await OpenAsync(null,"");
		}

		private async System.Threading.Tasks.Task EditAsync() {
			FormsRule? formsRuleListed=GetSelected();
			FormsRulesClient? formsRulesClient=_formsRulesWindowData.Client;
			if(formsRuleListed==null) {
				MsgBox.Show(_frmODBase,"Select a due rule first.");
				return;
			}
			if(formsRulesClient==null) {
				return;
			}
			SetBusy(true);
			ApiResponse<FormsRule> apiResponse;
			try {
				apiResponse=await System.Threading.Tasks.Task.Run(() => formsRulesClient.GetFresh(formsRuleListed));
			}
			catch(ApiPreconditionFailedException ex) {
				SetBusy(false);
				MsgBox.Show(_frmODBase,ex.Message);
				await ReadAsync();
				return;
			}
			finally {
				SetBusy(false);
			}
			await OpenAsync(apiResponse.Value!,apiResponse.ETag);
		}

		///<summary>Edit Due Rule on formsRuleOld (as read, with eTag), or on a new rule; the list read again after a save or a 412.</summary>
		private async System.Threading.Tasks.Task OpenAsync(FormsRule? formsRuleOld,string eTag) {
			FormsRulesClient? formsRulesClient=_formsRulesWindowData.Client;
			FormsRuleChoices formsRuleChoices=_formsRulesWindowData.Choices;
			int itemOrderNew=FormsRuleLogic.GetItemOrderNew(Read?.Rules??new List<FormsRule>());
			Func<FormsRuleDraft,FormsRule>? funcSave=null;
			if(formsRulesClient!=null) {
				funcSave=formsRuleDraft => formsRulesClient.Save(formsRuleDraft,formsRuleChoices,formsRuleOld,eTag,itemOrderNew,Guid.NewGuid().ToString("N"));
			}
			FrmFormsDueRuleEdit frmFormsDueRuleEdit=new FrmFormsDueRuleEdit(formsRuleChoices,formsRuleOld,_funcEFormDefNumSelected(),funcSave,_funcIsAuthorized);
			frmFormsDueRuleEdit.ShowDialog();
			if(frmFormsDueRuleEdit.IsChangedElsewhere || (frmFormsDueRuleEdit.IsDialogOK && frmFormsDueRuleEdit.RuleSaved!=null)) {
				await ReadAsync();
				if(frmFormsDueRuleEdit.RuleSaved!=null) {
					Select(frmFormsDueRuleEdit.RuleSaved.RuleNum);
				}
			}
		}

		private async System.Threading.Tasks.Task DeleteAsync() {
			FormsRule? formsRuleListed=GetSelected();
			FormsRulesClient? formsRulesClient=_formsRulesWindowData.Client;
			if(formsRuleListed==null) {
				MsgBox.Show(_frmODBase,"Select a due rule first.");
				return;
			}
			if(!CheckPermission() || formsRulesClient==null) {
				return;
			}
			string text="Delete the due rule for "+_formsRulesWindowData.Choices.GetFormName(formsRuleListed.EFormDefNum,formsRuleListed.Description)+" ("
				+FormsRuleLogic.GetWhenText(formsRuleListed,_formsRulesWindowData.Choices)+")?";
			if(!MsgBox.Show(_frmODBase,MsgBoxButtons.YesNo,text)) {
				return;
			}
			await SendAsync(() => formsRulesClient.DeleteListed(formsRuleListed));
		}

		private async System.Threading.Tasks.Task MoveAsync(bool isUp) {
			FormsRule? formsRuleListed=GetSelected();
			FormsRulesClient? formsRulesClient=_formsRulesWindowData.Client;
			List<FormsRule> listRules=Read?.Rules??new List<FormsRule>();
			if(formsRuleListed==null) {
				MsgBox.Show(_frmODBase,"Select a due rule first.");
				return;
			}
			int index=listRules.IndexOf(formsRuleListed);
			if(index<0 || (isUp && index==0) || (!isUp && index==listRules.Count-1)) {
				return;
			}
			if(!CheckPermission() || formsRulesClient==null) {
				return;
			}
			await SendAsync(() => formsRulesClient.Move(listRules,index,isUp));
			Select(formsRuleListed.RuleNum);
		}

		///<summary>Sends a change on a background thread, then reads the list again; a refusal said (a 412 as a change made elsewhere).</summary>
		private async System.Threading.Tasks.Task SendAsync(Action action) {
			SetBusy(true);
			try {
				await System.Threading.Tasks.Task.Run(action);
			}
			catch(ApiException ex) {
				ApiLog.Write("A forms due rule could not be changed: "+ex.ToLogLine());
				SetBusy(false);
				MsgBox.Show(_frmODBase,FormsRuleLogic.GetSaveProblem(ex));
			}
			finally {
				SetBusy(false);
			}
			await ReadAsync();
		}
	}
}
