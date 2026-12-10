// SREL-2 (docs/specs/scheduling-releases.md, sections 2 and 5): the Online Scheduling tab of the provider's window, its group "Online scheduling
// releases": the provider's defaults for a scheduling release (operatories, times, how many days out) in each online booking rule set that covers the
// provider, one row per rule set. A release made without those values takes them (the OpenPMS API fills them in). The rule sets are read from the API
// when the window opens; the window's Save sends the defaults that changed before it saves the provider (SchedulingRulesClient.SavePresets). The
// logic is in SchedulingReleaseRulesLogic.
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
		public const string MessageNoRuleSets="No online booking rule set covers this provider. Rule sets are made in Setup > Appointments > Online "
			+"Scheduling.";
		private long _provNum;
		private bool _hasClinics;
		private List<long> _listClinicNumsProv=new List<long>();
		private List<ApiSettingChoice> _listClinics=new List<ApiSettingChoice>();
		private List<Operatory> _listOperatories=new List<Operatory>();
		///<summary>The rule sets as read (null until read, or when they cannot be shown); each row's Draft holds what is typed.</summary>
		private List<SchedulingPresetRow>? _listRows;
		///<summary>The row shown below the grid (-1: none).</summary>
		private int _indexRow=-1;
		private bool _isFilling;
		///<summary>For the tests and the gallery: the client to use instead of the program's API connection.</summary>
		public SchedulingRulesClient? ClientOverride;

		public UserControlReleaseDefaults() {
			InitializeComponent();
			foreach(Label label in new[] { labelTimesHint,labelLatestUnit }) {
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
				return (null,"The OpenPMS API at "+client.Address+" is not answering, so this provider's online scheduling defaults cannot be shown. "
					+"Open the provider again to try again.");
			}
			catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException) {
				ApiLog.Write("SREL-2: the rule sets for provider "+provNum.ToString(CultureInfo.InvariantCulture)+" could not be read: "+ex.GetType().Name);
				return (null,ex.Message);
			}
		}

		///<summary>Fills the group from the rule sets read: the grid and the first row's defaults; why not, in the grid's place.</summary>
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
			_indexRow=0;
			ShowMessage("");
			FillGrid();
			ShowRow();
		}

		///<summary>message: shown in the grid's place, the editing controls hidden; "": the grid and the editing controls.</summary>
		private void ShowMessage(string message) {
			bool isMessage=message!="" || _listRows==null;
			labelMessage.Text=message;
			labelMessage.Visible=isMessage;
			foreach(Control control in new Control[] { gridRules,labelEditing,labelOps,comboOps,labelTimes,textTimes,labelTimesHint,labelLatest,textLatest,
				labelLatestUnit })
			{
				control.Visible=!isMessage;
			}
		}

		private void FillGrid() {
			if(_listRows==null) {
				return;
			}
			gridRules.BeginUpdate();
			gridRules.Columns.Clear();
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Rule set"),150));
			if(_hasClinics) {
				gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Clinic"),110));
			}
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Operatories"),150));
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Times"),150) { IsWidthDynamic=true });
			gridRules.Columns.Add(new GridColumn(Lan.g(gridRules.TranslationName,"Latest date"),110));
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
				gridRules.ListGridRows.Add(gridRow);
			}
			gridRules.EndUpdate();
			if(_indexRow>=0 && _indexRow<_listRows.Count) {
				gridRules.SetSelected(_indexRow,true);
			}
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

		///<summary>The operatories a rule set's defaults can name: the rule set's own operatories, else those of its clinic (every operatory for all
		///clinics); the ones the defaults already name are kept.</summary>
		private List<long> GetOperatoriesOffered(SchedulingPresetRow schedulingPresetRow) {
			List<long> listOperatoryNums=(schedulingPresetRow.Rule.OperatoryNums??new List<long>()).ToList();
			if(listOperatoryNums.Count==0) {
				long clinicNum=schedulingPresetRow.Rule.ClinicNum??0;
				listOperatoryNums=_listOperatories.Where(x => clinicNum<=0 || x.ClinicNum==0 || x.ClinicNum==clinicNum).Select(x => x.OperatoryNum).ToList();
			}
			listOperatoryNums.AddRange(schedulingPresetRow.Draft.OperatoryNums.Where(x => !listOperatoryNums.Contains(x)));
			return listOperatoryNums;
		}

		///<summary>The defaults of the row at _indexRow in the controls under the grid.</summary>
		private void ShowRow() {
			if(_listRows==null || _indexRow<0 || _indexRow>=_listRows.Count) {
				return;
			}
			_isFilling=true;
			SchedulingPresetRow schedulingPresetRow=_listRows[_indexRow];
			labelEditing.Text=Lan.g(this,"The defaults in the rule set")+" "+schedulingPresetRow.Rule.Name;
			comboOps.Items.Clear();
			List<ApiSettingChoice> listChoices=GetOperatoryChoices();
			foreach(long operatoryNum in GetOperatoriesOffered(schedulingPresetRow)) {
				comboOps.Items.Add(SchedulingRuleChoices.GetName(listChoices,operatoryNum,"Operatory"),operatoryNum);
			}
			for(int i=0;i<comboOps.Items.Count;i++) {
				if(comboOps.Items.GetObjectAt(i) is long operatoryNum && schedulingPresetRow.Draft.OperatoryNums.Contains(operatoryNum)) {
					comboOps.SetSelected(i,true);
				}
			}
			textTimes.Text=schedulingPresetRow.Draft.WindowsText;
			textLatest.Text=schedulingPresetRow.Draft.LatestDaysText;
			labelLatestUnit.Text=Lan.g(this,"days after the release is made (blank: the rule set's")+" "
				+SchedulingReleaseRulesLogic.GetRuleLatestDays(schedulingPresetRow.Rule).ToString(CultureInfo.CurrentCulture)+")";
			_isFilling=false;
		}

		///<summary>The controls under the grid into the row they show.</summary>
		private void StoreRow() {
			if(_isFilling || _listRows==null || _indexRow<0 || _indexRow>=_listRows.Count) {
				return;
			}
			SchedulingPresetDraft schedulingPresetDraft=_listRows[_indexRow].Draft;
			schedulingPresetDraft.OperatoryNums=comboOps.GetListSelected<long>();
			schedulingPresetDraft.WindowsText=textTimes.Text;
			schedulingPresetDraft.LatestDaysText=textLatest.Text.Trim();
		}

		private void gridRules_SelectionCommitted(object? sender,EventArgs e) {
			int index=gridRules.GetSelectedIndex();
			if(index<0 || index==_indexRow) {
				return;
			}
			StoreRow();
			_indexRow=index;
			FillGrid();
			ShowRow();
		}

		private void Defaults_Changed(object? sender,EventArgs e) {
			if(_isFilling) {
				return;
			}
			StoreRow();
			FillGrid();
		}

		///<summary>The gallery: types defaults into the row at index, as staff do.</summary>
		public void SetRow(int index,SchedulingPresetDraft schedulingPresetDraft) {
			if(_listRows==null) {
				return;
			}
			_listRows[index].Draft=schedulingPresetDraft;
			_indexRow=index;
			FillGrid();
			ShowRow();
		}
		#endregion Reading

		#region Saving
		///<summary>Whether any row's defaults differ from the rule set's as read.</summary>
		public bool IsChanged() {
			StoreRow();
			return _listRows!=null && _listRows.Any(x => SchedulingReleaseRulesLogic.CheckPreset(x.Draft)!=""
				|| SchedulingReleaseRulesLogic.IsPresetChanged(x.Draft,x.Rule,_provNum));
		}

		///<summary>"" when every row can be sent; else the first problem ("Rule set Main: times: ..."), its row shown.</summary>
		public string Check() {
			StoreRow();
			if(_listRows==null) {
				return "";
			}
			for(int i=0;i<_listRows.Count;i++) {
				string problem=SchedulingReleaseRulesLogic.CheckPreset(_listRows[i].Draft);
				if(problem!="") {
					SelectRow(i);
					return Lan.g(this,"Rule set")+" "+_listRows[i].Rule.Name+": "+problem;
				}
			}
			return "";
		}

		private void SelectRow(int index) {
			_indexRow=index;
			FillGrid();
			ShowRow();
		}

		///<summary>The window's Save, before it saves the provider: sends the defaults that changed (Check passed). True when all were saved or nothing
		///changed; false with the reason shown, the window staying open: a 412 shows what is saved now, other refusals keep what was typed.</summary>
		public bool Save() {
			if(_listRows==null || !IsChanged()) {
				return true;
			}
			SchedulingRulesClient client=GetClient();
			List<SchedulingPresetRow> listRows=_listRows;
			long provNum=_provNum;
			SchedulingPresetSaveResult? schedulingPresetSaveResult=null;
			string failure="";
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g(this,"Saving the provider's online scheduling defaults...");
			progressWin.ActionMain=() => {
				try {
					schedulingPresetSaveResult=client.SavePresets(listRows,provNum);
				}
				catch(Exception ex) when(ex is ApiException || ex is ApiConfigurationException) {
					ApiLog.Write("SREL-2: the online scheduling defaults of provider "+provNum.ToString(CultureInfo.InvariantCulture)+" were not saved: "
						+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
					failure=ex.Message;
				}
			};
			progressWin.ShowDialog();
			if(failure=="" && schedulingPresetSaveResult!=null && schedulingPresetSaveResult.Problem=="") {
				return true;
			}
			if(schedulingPresetSaveResult!=null && schedulingPresetSaveResult.IndexProblem>=0) {
				failure=schedulingPresetSaveResult.Problem;
				_indexRow=schedulingPresetSaveResult.IndexProblem;
			}
			FillGrid();
			ShowRow();
			MessageBox.Show(this,Lan.g(this,"The provider is not saved: its online scheduling defaults were not saved.")+"\r\n"+failure,
				Lan.g(this,"Online Scheduling"));
			return false;
		}
		#endregion Saving
	}
}
