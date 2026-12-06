// CRM-1: Setup > CRM (docs/specs/crm.md, 11.5; owner, 2026-11-29): the two refresh settings, the interval (60 seconds by default) and the minutes of
// inactivity after which refreshing stops (10 by default), so an idle computer does not keep its OpenPMS API session alive. Setup permission. Kept
// in the program's settings table (CrmRefreshSetting, package FORKSET); the values the window opens with and saves through are passed in, so the
// gallery needs no database.
// UI-ORG-1 (docs/specs/ui-organization.md #3 and #13, U1 and U9; owner, 2026-12-02, answer 3: "Move to Setup > CRM"): the CRM's whole setup in one
// place. Below the refresh settings, the Communication settings the OpenPMS API keeps for the practice (the inbox's wait colours, the closed items'
// days, how often texts are read, the lead sources, the users left out of the CRM), moved here from Setup > OpenPMS API > Practice settings, built
// from the specification's field table with API-1's settings editor and read and saved with their ETag (ApiPracticeSettings). Each value is saved
// to its owner: the refresh settings to the program's settings table, the Communication settings to the OpenPMS API. The calls run on a background
// thread; this window only shows them. When the API does not answer or does not serve them, the window says so and the refresh settings still save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmCrmSettings:FrmODBase {
		private readonly int _seconds;
		private readonly int _activeMinutes;
		private readonly Func<int,int,bool> _funcSave;
		private readonly ApiPracticeSettingsWindowData? _apiPracticeSettingsWindowData;
		private readonly ApiPracticeSettingsContent? _apiPracticeSettingsContentPreloaded;
		private ApiSettingsEditor? _apiSettingsEditorComm;
		private string _eTagComm="";
		private bool _isBusy;

		///<summary>The window on this database's settings and this computer's OpenPMS API.</summary>
		public FrmCrmSettings(ApiPracticeSettingsWindowData apiPracticeSettingsWindowData):this(CrmRefreshSetting.Read(),apiPracticeSettingsWindowData) {
		}

		private FrmCrmSettings(CrmRefreshValues crmRefreshValues,ApiPracticeSettingsWindowData apiPracticeSettingsWindowData)
			:this(crmRefreshValues.Seconds,crmRefreshValues.ActiveMinutes,CrmRefreshSetting.SaveBoth,apiPracticeSettingsWindowData)
		{
		}

		///<summary>funcSave saves the two refresh values and returns whether either changed. apiPracticeSettingsWindowData: the OpenPMS API's reads and
		///saves (null: the Communication part says there is no API); apiPracticeSettingsContentPreloaded: the gallery's fictional content, shown without
		///reading the API.</summary>
		public FrmCrmSettings(int seconds,int activeMinutes,Func<int,int,bool> funcSave,ApiPracticeSettingsWindowData? apiPracticeSettingsWindowData=null,
			ApiPracticeSettingsContent? apiPracticeSettingsContentPreloaded=null)
		{
			_seconds=seconds;
			_activeMinutes=activeMinutes;
			_funcSave=funcSave;
			_apiPracticeSettingsWindowData=apiPracticeSettingsWindowData;
			_apiPracticeSettingsContentPreloaded=apiPracticeSettingsContentPreloaded;
			InitializeComponent();
			Load+=FrmCrmSettings_Load;
			FormClosing+=FrmCrmSettings_FormClosing;
			PreviewKeyDown+=FrmCrmSettings_PreviewKeyDown;
			gridSettings.CellDoubleClick+=(sender,e) => butEditSetting_Click(sender,EventArgs.Empty);
		}

		private async void FrmCrmSettings_Load(object? sender,EventArgs e) {
			Lang.F(this);
			textRefresh.Text=_seconds.ToString(CultureInfo.CurrentCulture);
			textActive.Text=_activeMinutes.ToString(CultureInfo.CurrentCulture);
			labelHint.Text="Every workstation with the CRM refreshes its inbox count at this interval ("+CrmRefreshSetting.MinSeconds+" to "
				+CrmRefreshSetting.MaxSeconds+" seconds), and only while someone used it in the last minutes set here ("+CrmRefreshSetting.MinActiveMinutes
				+" to "+CrmRefreshSetting.MaxActiveMinutes+"), so an idle computer lets its OpenPMS API session end. A change takes effect at each "
				+"workstation's next refresh.";
			labelHint.IsWrap=true;
			labelHint.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelSettingsNote.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelMessage.Visible=false;
			gridSettings.BeginUpdate();
			gridSettings.Columns.Clear();
			gridSettings.Columns.Add(new GridColumn("Setting",230));
			gridSettings.Columns.Add(new GridColumn("Value",300) { IsWidthDynamic=true });
			gridSettings.Columns.Add(new GridColumn("Specification's default",160));
			gridSettings.EndUpdate();
			if(_apiPracticeSettingsContentPreloaded!=null) {
				ShowComm(_apiPracticeSettingsContentPreloaded);
				return;
			}
			if(_apiPracticeSettingsWindowData==null) {
				ShowCommMessage(CrmEntry.TextNoAddress);
				return;
			}
			await ReadCommAsync();
		}

		#region Communication settings, kept by the OpenPMS API
		private async System.Threading.Tasks.Task ReadCommAsync() {
			ApiPracticeSettingsWindowData? apiPracticeSettingsWindowData=_apiPracticeSettingsWindowData;
			if(apiPracticeSettingsWindowData==null) {
				return;
			}
			SetBusy(true);
			try {
				ApiPracticeSettingsContent apiPracticeSettingsContent=await System.Threading.Tasks.Task.Run(apiPracticeSettingsWindowData.FuncRead);
				ShowComm(apiPracticeSettingsContent);
			}
			catch(ApiException ex) {
				ShowCommMessage(ex.Message);
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>Shows what was read (also the gallery's content): the Communication settings when the server serves them, else why they are not shown.
		///</summary>
		public void ShowComm(ApiPracticeSettingsContent apiPracticeSettingsContent) {
			if(apiPracticeSettingsContent.NotServedMessage!="" || apiPracticeSettingsContent.Comm==null) {
				ShowCommMessage(apiPracticeSettingsContent.NotServedMessage);
				return;
			}
			labelMessage.Visible=false;
			gridSettings.Visible=true;
			butEditSetting.Visible=true;
			_apiSettingsEditorComm=ApiSettingsEditor.ForComm(apiPracticeSettingsContent.Comm.Value);
			_eTagComm=apiPracticeSettingsContent.Comm.ETag;
			FillSettings();
		}

		///<summary>The Communication part cannot be shown (no API, not answering, not served): the reason where the grid would be; Reload asks again.
		///</summary>
		private void ShowCommMessage(string message) {
			_apiSettingsEditorComm=null;
			gridSettings.Visible=false;
			butEditSetting.Visible=false;
			labelMessage.Visible=true;
			labelMessage.Text="The communication settings kept by the OpenPMS API cannot be shown: "+message;
			labelSettingsNote.Text="";
		}

		///<summary>The section's rows: each setting by its specification name in words, its value, and the specification's default; a list row shows its
		///items comma-separated (Edit lists them one per line).</summary>
		private void FillSettings() {
			int indexSelected=gridSettings.GetSelectedIndex();
			gridSettings.BeginUpdate();
			gridSettings.ListGridRows.Clear();
			if(_apiSettingsEditorComm!=null) {
				foreach(ApiSettingRow apiSettingRow in _apiSettingsEditorComm.Rows) {
					GridRow gridRow=new GridRow();
					gridRow.Cells.Add(apiSettingRow.IsUnknown ? apiSettingRow.Label+" (shown only)" : apiSettingRow.Label);
					string value=apiSettingRow.ValueText;
					if(value=="" && apiSettingRow.IsNullable && !apiSettingRow.IsReadOnly) {
						value="(the API chooses)";
					}
					//A read-only time (DateTimeModified) as people read it, not as its JSON.
					if(apiSettingRow.IsReadOnly && value.Length>2 && value.StartsWith("\"",StringComparison.Ordinal)
						&& DateTimeOffset.TryParse(value.Trim('"'),CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeOffset))
					{
						value=dateTimeOffset.ToString("g",CultureInfo.CurrentCulture);
					}
					gridRow.Cells.Add(apiSettingRow.Kind==ApiSettingKind.User ? FrontDeskText.GetSettingValue(apiSettingRow,_apiPracticeSettingsWindowData?.ListUsers
						??new System.Collections.Generic.List<FrontDeskChoice>()) : value);
					gridRow.Cells.Add(apiSettingRow.DefaultText);
					gridRow.Bold=apiSettingRow.IsChanged;
					if(apiSettingRow.IsReadOnly) {
						gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
					}
					gridRow.Tag=apiSettingRow;
					gridSettings.ListGridRows.Add(gridRow);
				}
			}
			gridSettings.EndUpdate();
			if(indexSelected>=0 && indexSelected<gridSettings.ListGridRows.Count) {
				gridSettings.SetSelected(indexSelected);
			}
			bool hasChanges=_apiSettingsEditorComm?.HasChanges??false;
			labelSettingsNote.Text=hasChanges ? "Changed settings are in bold; Save sends them to the OpenPMS API."
				: "The inbox's colours: amber after the first minutes, red after the second. Each workstation uses new values at its next refresh.";
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in new[] { butEditSetting,butReloadSettings,butSave,butCancel }) {
				button.IsEnabled=!isBusy;
			}
		}

		private void butEditSetting_Click(object? sender,EventArgs e) {
			if(_isBusy || _apiSettingsEditorComm==null) {
				return;
			}
			if(gridSettings.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Select a setting first.");
				return;
			}
			ApiSettingRow apiSettingRow=gridSettings.SelectedTag<ApiSettingRow>();
			if(apiSettingRow.IsReadOnly) {
				MsgBox.Show(this,apiSettingRow.Label+" is shown only: this version of Open PMS does not change it.");
				return;
			}
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(_apiSettingsEditorComm,apiSettingRow,_apiPracticeSettingsWindowData?.ListUsers
				??new System.Collections.Generic.List<FrontDeskChoice>());
			frmApiSettingEdit.ShowDialog();
			FillSettings();
		}

		private async void butReloadSettings_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			if(_apiSettingsEditorComm!=null && _apiSettingsEditorComm.HasChanges
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Reload and drop the changed communication settings?"))
			{
				return;
			}
			labelStatus.Text="";
			await ReadCommAsync();
		}
		#endregion Communication settings, kept by the OpenPMS API

		private void FrmCrmSettings_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butSave.IsAltKey(Key.S,e)) {
				butSave_Click(this,new EventArgs());
			}
			if(butCancel.IsAltKey(Key.C,e)) {
				butCancel_Click(this,new EventArgs());
			}
			if(butEditSetting.IsAltKey(Key.E,e)) {
				butEditSetting_Click(this,EventArgs.Empty);
			}
		}

		///<summary>Saves each changed value to its owner: the Communication settings to the OpenPMS API first (a refusal keeps the window open with the
		///reason), then the refresh settings to the program's settings table.</summary>
		private async void butSave_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			if(!int.TryParse(textRefresh.Text.Trim(),NumberStyles.Integer,CultureInfo.CurrentCulture,out int seconds)
				|| CrmRefreshSetting.GetProblem(seconds)!="")
			{
				MsgBox.Show(CrmRefreshSetting.GetProblem(CrmRefreshSetting.MinSeconds-1));
				return;
			}
			if(!int.TryParse(textActive.Text.Trim(),NumberStyles.Integer,CultureInfo.CurrentCulture,out int activeMinutes)
				|| CrmRefreshSetting.GetActiveMinutesProblem(activeMinutes)!="")
			{
				MsgBox.Show(CrmRefreshSetting.GetActiveMinutesProblem(CrmRefreshSetting.MinActiveMinutes-1));
				return;
			}
			ApiSettingsEditor? apiSettingsEditor=_apiSettingsEditorComm;
			if(apiSettingsEditor!=null && apiSettingsEditor.HasChanges && _apiPracticeSettingsWindowData!=null) {
				ApiPracticeSettingsWindowData apiPracticeSettingsWindowData=_apiPracticeSettingsWindowData;
				string eTag=_eTagComm;
				SetBusy(true);
				labelStatus.Text="";
				try {
					CommVersioned<CommSettings> commVersioned=await System.Threading.Tasks.Task.Run(() => apiPracticeSettingsWindowData.FuncSaveComm(apiSettingsEditor,eTag));
					_apiSettingsEditorComm=ApiSettingsEditor.ForComm(commVersioned.Value);
					_eTagComm=commVersioned.ETag;
					FillSettings();
				}
				catch(ApiException ex) {
					labelStatus.Text=ex.FieldErrors.Count==0 ? ex.Message
						: string.Join(" ",ex.FieldErrors.Select(x => ApiSettingsEditor.GetLabel(x.Field,ApiSettingKind.Text)+": "+x.Message));
					return;
				}
				catch(ArgumentException ex) {
					labelStatus.Text=ex.Message;
					return;
				}
				finally {
					SetBusy(false);
				}
			}
			try {
				_funcSave(seconds,activeMinutes);
			}
			catch(ApplicationException ex) {//no Setup on the server side, or a setting the table refuses
				MsgBox.Show(ex.Message);
				return;
			}
			_isClosingSaved=true;
			IsDialogOK=true;
		}

		private bool _isClosingSaved;

		private void butCancel_Click(object? sender,EventArgs e) {
			IsDialogOK=false;
		}

		private void FrmCrmSettings_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
				return;
			}
			if(!_isClosingSaved && _apiSettingsEditorComm!=null && _apiSettingsEditorComm.HasChanges
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close without saving the changed communication settings?"))
			{
				e.Cancel=true;
			}
		}
	}
}
