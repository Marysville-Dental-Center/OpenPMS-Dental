// SREL-2 (docs/specs/scheduling-releases.md, sections 2 and 5): the Online Scheduling tab of the provider's window, its group "Online scheduling
// releases": the provider's defaults for a scheduling release (operatories, times, how many days out). A release made without those values takes them
// (the OpenPMS API fills them in). SREL-3 (owner, 2026-12-09: "One set, copied"): one set for the provider, and under it the online booking rule sets
// that cover the provider, each with the defaults it holds now and whether they are the set's; the window's Save writes the set into every one of them
// (each the chosen operatories it offers) before it saves the provider (SchedulingRulesClient.SavePresets). Nothing is written until the set is changed,
// or a rule set the last Save could not write is tried again. The rule sets are read from the API when the window opens. The logic is in
// SchedulingReleaseRulesLogic.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Scheduling;

namespace OpenPmsDental {
	public partial class UserControlReleaseDefaults:UserControl {
		public const string MessageReading="Reading the online booking rule sets...";
		public const string MessageNewProvider="Save the new provider first; then open it again to set its online scheduling defaults.";
		public const string MessageNoRuleSets="No online booking rule set covers this provider. Rule sets are made in Setup > Appointments > "
			+"Online Scheduling.";
		private long _provNum;
		private bool _hasClinics;
		private List<long> _listClinicNumsProv=new List<long>();
		private List<ApiSettingChoice> _listClinics=new List<ApiSettingChoice>();
		private List<Operatory> _listOperatories=new List<Operatory>();
		///<summary>The rule sets as read (null until read, or when they cannot be shown), each with the defaults saved in it.</summary>
		private List<SchedulingPresetRow>? _listRows;
		///<summary>The one set as shown when the rule sets were read (SchedulingReleaseRulesLogic.GetSharedDraft): the set is edited when what is typed
		///differs from it.</summary>
		private SchedulingPresetDraft _draftShown=new SchedulingPresetDraft();
		///<summary>The rule set whose times and latest date the set shows (null: none has defaults).</summary>
		private SchedulingPresetRow? _rowShown;
		private bool _isFilling;
		///<summary>For the tests and the gallery: the client to use instead of the program's API connection.</summary>
		public SchedulingRulesClient? ClientOverride;

		public UserControlReleaseDefaults() {
			InitializeComponent();
			foreach(Label label in new[] { labelTimesHint,labelLatestUnit,labelOpsHint }) {
				label.ForeColor=UiTheme.TextSecondary;
			}
			ShowMessage("");
		}

		private SchedulingRulesClient GetClient() {
			return ClientOverride??new SchedulingRulesClient(ApiConnection.GetSession,ApiConnection.GetAddress()?.ToString()??"");
		}

		///<summary>The provider (0: a new one, not saved yet), whether clinics are on, the provider's clinics (empty: all), the clinics by name and the
		///operatories to offer.</summary>
		public void Init(long provNum,bool hasClinics,List<long> listClinicNumsProv,List<ApiSettingChoice> listClinics,List<Operatory> listOperatories) {
			_provNum=provNum;
			_hasClinics=hasClinics;
			_listClinicNumsProv=listClinicNumsProv.ToList();
			_listClinics=listClinics.ToList();
			_listOperatories=listOperatories.ToList();
			if(provNum==0) {
				ShowMessage(Lan.g(this,MessageNewProvider));
			}
		}

		#region Reading
		///<summary>Reads the rule sets in the background and fills the group; the window stays usable meanwhile. A new provider reads nothing.</summary>
		public async void LoadFromApiAsync() {
			try {
				if(_provNum==0) {
					return;
				}
				ShowMessage(Lan.g(this,MessageReading));
				SchedulingRulesClient client=GetClient();
				long provNum=_provNum;
				bool hasClinics=_hasClinics;
				List<long> listClinicNumsProv=_listClinicNumsProv.ToList();
				(SchedulingPresetsRead? read,string error) result=await System.Threading.Tasks.Task.Run(() => Read(client,provNum,hasClinics,listClinicNumsProv));
				if(IsDisposed) {
					return;
				}
				if(result.read==null) {
					ShowMessage(result.error);
					return;
				}
				Fill(result.read);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ApiLog.Write("SREL-2: a provider's online scheduling defaults could not be shown: "+ex.GetType().Name);
				if(!IsDisposed) {
					ShowMessage(Lan.g(this,"The online booking rule sets could not be read."));
				}
			}
		}

		private static (SchedulingPresetsRead?,string) Read(SchedulingRulesClient client,long provNum,bool hasClinics,List<long> listClinicNumsProv) {
			try {
				return (client.ReadPresets(provNum,hasClinics,listClinicNumsProv),"");
			}
			catch(ApiUnavailableException ex) {
				ApiLog.Write("SREL-2: the rule sets for provider "+provNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "+ex.ToLogLine());
				return (null,ex.GetNoAnswerText("The OpenPMS API at "+client.Address+" is not answering, so this provider's online scheduling defaults cannot be shown. "
					+"Open the provider again to try again."));
			}
			catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException) {
				ApiLog.Write("SREL-2: the rule sets for provider "+provNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "+ex.GetType().Name);
				return (null,ex.Message);
			}
		}

		///<summary>Fills the group from the rule sets read: the one set (GetSharedDraft), the line and the list; why not, in their place.</summary>
		public void Fill(SchedulingPresetsRead schedulingPresetsRead) {
			if(!schedulingPresetsRead.IsServed) {
				_listRows=null;
				ShowMessage(schedulingPresetsRead.NotServedMessage);
				return;
			}
			if(schedulingPresetsRead.Rows.Count==0) {
				_listRows=null;
				ShowMessage(Lan.g(this,MessageNoRuleSets));
				return;
			}
			_listRows=schedulingPresetsRead.Rows;
			SchedulingReleaseRulesLogic.SetOperatoriesOffered(_listRows,_listOperatories);
			_draftShown=SchedulingReleaseRulesLogic.GetSharedDraft(_listRows,out _rowShown);
			ShowMessage("");
			FillOperatories();
			ShowDraft(_draftShown);
			ShowState();
		}

		///<summary>message: shown in the place of the set and the list, which are hidden; "": the set and the list.</summary>
		private void ShowMessage(string message) {
			bool isMessage=message!="" || _listRows==null;
			labelMessage.Text=message;
			labelMessage.Visible=isMessage;
			foreach(Control control in new Control[] { labelOps,comboOps,labelOpsHint,labelTimes,textTimes,labelTimesHint,labelLatest,textLatest,
				labelLatestUnit,labelShared,gridRules })
			{
				control.Visible=!isMessage;
			}
		}

		///<summary>The operatories the list offers: every one a covering rule set offers.</summary>
		private void FillOperatories() {
			if(_listRows==null) {
				return;
			}
			comboOps.Items.Clear();
			List<ApiSettingChoice> listChoices=GetOperatoryChoices();
			foreach(long operatoryNum in SchedulingReleaseRulesLogic.GetOperatoriesOfferedAll(_listRows,_listOperatories)) {
				comboOps.Items.Add(SchedulingRuleChoices.GetName(listChoices,operatoryNum,"Operatory"),operatoryNum);
			}
			labelLatestUnit.Text=Lan.g(this,SchedulingReleaseRulesLogic.GetLatestUnitText(_listRows));
		}

		///<summary>The set in the controls.</summary>
		private void ShowDraft(SchedulingPresetDraft schedulingPresetDraft) {
			_isFilling=true;
			try {
				for(int i=0;i<comboOps.Items.Count;i++) {
					comboOps.SetSelected(i,comboOps.Items.GetObjectAt(i) is long operatoryNum && schedulingPresetDraft.OperatoryNums.Contains(operatoryNum));
				}
				textTimes.Text=schedulingPresetDraft.WindowsText;
				textLatest.Text=schedulingPresetDraft.LatestDaysText;
			}
			finally {
				_isFilling=false;
			}
		}

		///<summary>The set as typed.</summary>
		private SchedulingPresetDraft GetTyped() {
			return new SchedulingPresetDraft {
				OperatoryNums=comboOps.GetListSelected<long>(),
				WindowsText=textTimes.Text,
				LatestDaysText=textLatest.Text.Trim(),
			};
		}

		///<summary>Whether the set typed differs from the one shown when the rule sets were read.</summary>
		private bool IsEdited() {
			return !SchedulingReleaseRulesLogic.IsSameSet(GetTyped(),_draftShown);
		}

		///<summary>The line between the set and the list, and the list: each rule set, the defaults it holds now and whether they are the set's.</summary>
		private void ShowState() {
			if(_listRows==null) {
				return;
			}
			SchedulingPresetDraft schedulingPresetDraftTyped=GetTyped();
			bool isTypedValid=SchedulingReleaseRulesLogic.CheckPreset(schedulingPresetDraftTyped)=="";
			labelShared.Text=Lan.g(this,SchedulingReleaseRulesLogic.GetSharedMessage(isTypedValid ? schedulingPresetDraftTyped : _draftShown,_listRows,
				_rowShown,_provNum,IsEdited()));
			gridRules.BeginUpdate();
			gridRules.Columns.Clear();
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Rule set"),150));
			if(_hasClinics) {
				gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Clinic"),100));
			}
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Operatories"),120));
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Times"),150) { IsWidthDynamic=true });
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Latest date"),100));
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Status"),80));
			gridRules.ListGridRows.Clear();
			foreach(SchedulingPresetRow schedulingPresetRow in _listRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add(SchedulingReleaseRulesLogic.GetRuleSetText(schedulingPresetRow.Rule));
				if(_hasClinics) {
					gridRow.Cells.Add(GetClinicText(schedulingPresetRow.Rule));
				}
				gridRow.Cells.Add(SchedulingReleaseRulesLogic.GetOperatoriesText(schedulingPresetRow.Draft.OperatoryNums,GetOperatoryChoices()));
				gridRow.Cells.Add(SchedulingReleaseRulesLogic.GetPresetWindowsText(schedulingPresetRow.Draft));
				gridRow.Cells.Add(SchedulingReleaseRulesLogic.GetPresetLatestText(schedulingPresetRow.Draft,schedulingPresetRow.Rule));
				gridRow.Cells.Add(Lan.g(gridRules.TranslationName,isTypedValid
					? SchedulingReleaseRulesLogic.GetRowStatusText(schedulingPresetDraftTyped,schedulingPresetRow,_provNum)
					: schedulingPresetRow.Problem!="" ? "Not saved" : ""));
				gridRules.ListGridRows.Add(gridRow);
			}
			gridRules.EndUpdate();
		}

		private string GetClinicText(SchedulingRule schedulingRule) {
			if(schedulingRule.ClinicNum==null || schedulingRule.ClinicNum<=0) {
				return Lan.g(this,"All clinics");
			}
			return SchedulingRuleChoices.GetName(_listClinics,schedulingRule.ClinicNum.Value,"Clinic");
		}

		private List<ApiSettingChoice> GetOperatoryChoices() {
			return _listOperatories.Select(x => new ApiSettingChoice(x.OperatoryNum,x.Abbrev)).ToList();
		}

		private void Defaults_Changed(object? sender,EventArgs e) {
			if(_isFilling) {
				return;
			}
			ShowState();
		}

		///<summary>The gallery: types a set, as staff do.</summary>
		public void SetDefaults(SchedulingPresetDraft schedulingPresetDraft) {
			if(_listRows==null) {
				return;
			}
			ShowDraft(schedulingPresetDraft);
			ShowState();
		}
		#endregion Reading

		#region Saving
		///<summary>Whether Save has anything to write (SchedulingReleaseRulesLogic.IsSaveNeeded), or a set typed that cannot be sent (Check says why).
		///</summary>
		public bool IsChanged() {
			if(_listRows==null) {
				return false;
			}
			SchedulingPresetDraft schedulingPresetDraftTyped=GetTyped();
			bool isEdited=IsEdited();
			if(SchedulingReleaseRulesLogic.CheckPreset(schedulingPresetDraftTyped)!="") {
				return isEdited;
			}
			return SchedulingReleaseRulesLogic.IsSaveNeeded(schedulingPresetDraftTyped,_listRows,_provNum,isEdited);
		}

		///<summary>"" when the set can be sent; else its problem.</summary>
		public string Check() {
			if(_listRows==null) {
				return "";
			}
			string problem=SchedulingReleaseRulesLogic.CheckPreset(GetTyped());
			return problem=="" ? "" : Lan.g(this,"Online scheduling defaults")+": "+problem;
		}

		///<summary>The window's Save, before it saves the provider: writes the set into every rule set that does not hold it (Check passed). True when all
		///were saved or nothing was to be written; false with the reason shown, the window staying open: the rule sets not saved are marked, the set typed
		///is kept, and the next Save tries them again.</summary>
		public bool Save() {
			if(!IsChanged()) {
				return true;
			}
			SchedulingRulesClient client=GetClient();
			List<SchedulingPresetRow> listRows=_listRows!;
			SchedulingPresetDraft schedulingPresetDraftTyped=GetTyped();
			long provNum=_provNum;
			SchedulingPresetSaveResult? schedulingPresetSaveResult=null;
			string failure="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the provider's online scheduling defaults...");
			progressWin.ActionMain=() => {
				try {
					schedulingPresetSaveResult=client.SavePresets(listRows,schedulingPresetDraftTyped,provNum);
				}
				catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException) {
					ApiLog.Write("SREL-3: the online scheduling defaults of provider "+provNum.ToString(CultureInfo.InvariantCulture)+" were not saved: "
						+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					failure=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(failure=="" && schedulingPresetSaveResult!=null && schedulingPresetSaveResult.Problem=="") {
				return true;
			}
			ShowState();
			string text=Lan.g(this,"The provider is not saved: its online scheduling defaults were not saved in every rule set.");
			if(schedulingPresetSaveResult!=null && schedulingPresetSaveResult.Problem!="") {
				text+="\r\n"+schedulingPresetSaveResult.Problem;
				if(schedulingPresetSaveResult.CountSaved>0) {
					text+="\r\n"+Lan.g(this,"The other rule sets were saved.");
				}
				text+="\r\n"+Lan.g(this,"Save again to try the rule sets not saved again.");
			}
			else {
				text+="\r\n"+failure;
			}
			MessageBox.Show(this,text,Lan.g(this,"Online Scheduling"));
			return false;
		}
		#endregion Saving
	}
}
