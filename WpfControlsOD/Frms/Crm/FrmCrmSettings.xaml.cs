// CRM-1: Setup > CRM (docs/specs/crm.md, 11.5; owner, 2026-11-29): the two refresh settings, the interval (60 seconds by default) and the minutes of
// inactivity after which refreshing stops (10 by default), so an idle computer does not keep its OpenPMS API session alive. Setup permission. Kept
// in the program's settings table (CrmRefreshSetting, package FORKSET); the values the window opens with and saves through are passed in, so the
// gallery needs no database.
// UI-ORG-1 (docs/specs/ui-organization.md #13, U1 and U9; owner, 2026-12-02, answer 3: "Move to Setup > CRM"): the CRM's whole setup in one place.
// Below the refresh settings, the Communication settings the OpenPMS API keeps for the practice (the inbox's wait colours, the closed items' days, how
// often texts are read, the lead sources, the users left out of the CRM). API-SET-1 (docs/specs/api-practice-settings.md, section 4): drawn from the
// API's settings catalog (part Comm) when the window opens, read and saved with their ETag (ApiSettingsWindowData, ApiSettingsGridView); a derived
// value says where it is set. Each value is saved to its owner: the refresh settings to the program's settings table, the Communication settings to
// the OpenPMS API. The calls run on a background thread; this window only shows them. When the API does not answer or does not serve them, the
// window says so and the refresh settings still save.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.ComponentModel;
using System.Globalization;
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
		private readonly ApiSettingsWindowData? _apiSettingsWindowData;
		private readonly ApiSettingsSection? _apiSettingsSectionPreloaded;
		private ApiSettingsSection? _apiSettingsSectionComm;
		private ApiSettingsEditor? _apiSettingsEditorComm;
		private bool _isBusy;

		///<summary>The window on this database's settings and this computer's OpenPMS API (null: no API address).</summary>
		public FrmCrmSettings(ApiSettingsWindowData? apiSettingsWindowData):this(CrmRefreshSetting.Read(),apiSettingsWindowData) {
		}

		private FrmCrmSettings(CrmRefreshValues crmRefreshValues,ApiSettingsWindowData? apiSettingsWindowData)
			:this(crmRefreshValues.Seconds,crmRefreshValues.ActiveMinutes,CrmRefreshSetting.SaveBoth,apiSettingsWindowData)
		{
		}

		///<summary>funcSave saves the two refresh values and returns whether either changed. apiSettingsWindowData: the OpenPMS API's reads and saves (null:
		///the Communication part says there is no API); apiSettingsSectionPreloaded: the gallery's fictional section, shown without reading the API.
		///</summary>
		public FrmCrmSettings(int seconds,int activeMinutes,Func<int,int,bool> funcSave,ApiSettingsWindowData? apiSettingsWindowData=null,
			ApiSettingsSection? apiSettingsSectionPreloaded=null)
		{
			_seconds=seconds;
			_activeMinutes=activeMinutes;
			_funcSave=funcSave;
			_apiSettingsWindowData=apiSettingsWindowData;
			_apiSettingsSectionPreloaded=apiSettingsSectionPreloaded;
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
			ApiSettingsGridView.SetColumns(gridSettings,230,160);
			if(_apiSettingsSectionPreloaded!=null) {
				ShowComm(_apiSettingsSectionPreloaded);
				return;
			}
			if(_apiSettingsWindowData==null) {
				ShowCommMessage(CrmEntry.TextNoAddress);
				return;
			}
			await ReadCommAsync();
		}

		#region Communication settings, kept by the OpenPMS API
		private async System.Threading.Tasks.Task ReadCommAsync() {
			ApiSettingsWindowData? apiSettingsWindowData=_apiSettingsWindowData;
			if(apiSettingsWindowData==null) {
				return;
			}
			SetBusy(true);
			try {
				ApiSettingsSection apiSettingsSection=await System.Threading.Tasks.Task.Run(() => apiSettingsWindowData.FuncRead(ApiSettingsParts.Comm));
				ShowComm(apiSettingsSection);
			}
			catch(ApiException ex) {
				ShowCommMessage(ex.Message);
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>Shows what was read (also the gallery's section): the Communication settings when the server serves them, else why they are not shown.
		///</summary>
		public void ShowComm(ApiSettingsSection apiSettingsSection) {
			if(!apiSettingsSection.IsServed) {
				ShowCommMessage(apiSettingsSection.NotServedMessage);
				return;
			}
			labelMessage.Visible=false;
			gridSettings.Visible=true;
			butEditSetting.Visible=true;
			_apiSettingsSectionComm=apiSettingsSection;
			_apiSettingsEditorComm=ApiSettingsEditor.FromSection(apiSettingsSection,_apiSettingsWindowData?.References??ApiSettingReferences.None);
			FillSettings();
		}

		///<summary>The Communication part cannot be shown (no API, not answering, not served): the reason where the grid would be; Reload asks again.
		///</summary>
		private void ShowCommMessage(string message) {
			_apiSettingsSectionComm=null;
			_apiSettingsEditorComm=null;
			gridSettings.Visible=false;
			butEditSetting.Visible=false;
			labelMessage.Visible=true;
			labelMessage.Text="The communication settings kept by the OpenPMS API cannot be shown: "+message;
			labelSettingsNote.Text="";
		}

		private void FillSettings() {
			ApiSettingsGridView.Fill(gridSettings,_apiSettingsEditorComm);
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
			ApiSettingsGridView.EditSelected(this,gridSettings,_apiSettingsEditorComm);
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
			ApiSettingsSection? apiSettingsSection=_apiSettingsSectionComm;
			if(apiSettingsEditor!=null && apiSettingsSection!=null && apiSettingsEditor.HasChanges && _apiSettingsWindowData!=null) {
				ApiSettingsWindowData apiSettingsWindowData=_apiSettingsWindowData;
				string missing=apiSettingsEditor.GetMissingPermission(apiSettingsWindowData.FuncIsAuthorized);
				if(missing!="") {
					labelStatus.Text=missing;
					return;
				}
				System.Text.Json.Nodes.JsonObject jsonObjectChanges=apiSettingsEditor.GetChanges();
				SetBusy(true);
				labelStatus.Text="";
				try {
					ApiSettingsSection apiSettingsSectionSaved=await System.Threading.Tasks.Task.Run(() => apiSettingsWindowData.FuncSave(ApiSettingsParts.Comm,
						jsonObjectChanges,apiSettingsSection.ETag,apiSettingsSection.Entries));
					ShowComm(apiSettingsSectionSaved);
				}
				catch(ApiException ex) {
					labelStatus.Text=apiSettingsEditor.GetSaveProblem(ex);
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
