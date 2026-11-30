// CRM-1b, the first section of package API-SET: Setup > OpenPMS API > Practice settings (docs/specs/openpms-api-mode.md 3.10; docs/specs/crm.md 12.15,
// answer 5). One tab per part the server serves; today Communication (the inbox's wait colours, the closed items' days, how often texts are read, the
// practice's lead sources and the users left out of the CRM), built from the specification's field table with API-1's settings editor
// (ApiSettingsEditor, FrmApiSettingEdit), read and saved with its ETag. The OpenPMS API keeps them; the program keeps no copy. The calls run on a
// background thread (ApiPracticeSettings); this window only shows them.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the window needs from the program: the API's address (for messages), the practice's users, and the reads and saves (the signed-in
	///user's session in the program; fictional in the gallery).</summary>
	public sealed class ApiPracticeSettingsWindowData {
		public string Address { get; set; }="";
		public List<FrontDeskChoice> ListUsers { get; set; }=new List<FrontDeskChoice>();
		///<summary>Reads everything the window shows. Synchronous: run on a background thread.</summary>
		public Func<ApiPracticeSettingsContent> FuncRead { get; set; }=() => new ApiPracticeSettingsContent();
		///<summary>Saves the Communication section's changes with the ETag read. Synchronous: run on a background thread.</summary>
		public Func<ApiSettingsEditor,string,CommVersioned<CommSettings>> FuncSaveComm { get; set; }=(x,y) => throw new InvalidOperationException("Nothing to save to.");

		public static ApiPracticeSettingsWindowData ForThisComputer() {
			ApiPracticeSettingsWindowData apiPracticeSettingsWindowData=new ApiPracticeSettingsWindowData();
			string address=ApiConnection.GetAddress()?.ToString()??"";
			apiPracticeSettingsWindowData.Address=address;
			apiPracticeSettingsWindowData.ListUsers=Userods.GetDeepCopy().OrderBy(x => x.UserName).Select(x => new FrontDeskChoice(x.UserNum,x.UserName,x.IsHidden))
				.ToList();
			apiPracticeSettingsWindowData.FuncRead=() => ApiPracticeSettings.Read(ApiConnection.GetSession,ApiConnection.ETags,address);
			apiPracticeSettingsWindowData.FuncSaveComm=(apiSettingsEditor,eTag) => ApiPracticeSettings.SaveComm(ApiConnection.GetSession,ApiConnection.ETags,
				apiSettingsEditor,eTag);
			return apiPracticeSettingsWindowData;
		}
	}

	public partial class FrmApiPracticeSettings:FrmODBase {
		private readonly ApiPracticeSettingsWindowData _apiPracticeSettingsWindowData;
		private readonly ApiPracticeSettingsContent? _apiPracticeSettingsContentPreloaded;
		private ApiSettingsEditor? _apiSettingsEditorComm;
		private string _eTagComm="";
		private bool _isBusy;

		///<summary>apiPracticeSettingsContentPreloaded: the gallery's fictional content, shown without reading the API.</summary>
		public FrmApiPracticeSettings(ApiPracticeSettingsWindowData apiPracticeSettingsWindowData,ApiPracticeSettingsContent? apiPracticeSettingsContentPreloaded=null) {
			_apiPracticeSettingsWindowData=apiPracticeSettingsWindowData;
			_apiPracticeSettingsContentPreloaded=apiPracticeSettingsContentPreloaded;
			InitializeComponent();
			Load+=FrmApiPracticeSettings_Load;
			FormClosing+=FrmApiPracticeSettings_FormClosing;
			PreviewKeyDown+=FrmApiPracticeSettings_PreviewKeyDown;
			gridSettings.CellDoubleClick+=(sender,e) => butEditSetting_Click(sender,EventArgs.Empty);
		}

		private async void FrmApiPracticeSettings_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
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
				Show(_apiPracticeSettingsContentPreloaded);
				return;
			}
			await ReadAsync();
		}

		private async System.Threading.Tasks.Task ReadAsync() {
			SetBusy(true);
			try {
				ApiPracticeSettingsContent apiPracticeSettingsContent=await System.Threading.Tasks.Task.Run(_apiPracticeSettingsWindowData.FuncRead);
				Show(apiPracticeSettingsContent);
			}
			catch(ApiException ex) {
				ShowNotServed(ex.Message);
			}
			finally {
				SetBusy(false);
			}
		}

		///<summary>Shows what was read (also the gallery's content): each section the server serves, else why nothing is shown.</summary>
		public void Show(ApiPracticeSettingsContent apiPracticeSettingsContent) {
			if(apiPracticeSettingsContent.NotServedMessage!="" || apiPracticeSettingsContent.Comm==null) {
				ShowNotServed(apiPracticeSettingsContent.NotServedMessage);
				return;
			}
			labelMessage.Visible=false;
			tabControl.Visible=true;
			_apiSettingsEditorComm=ApiSettingsEditor.ForComm(apiPracticeSettingsContent.Comm.Value);
			_eTagComm=apiPracticeSettingsContent.Comm.ETag;
			FillSettings();
		}

		private void ShowNotServed(string message) {
			tabControl.Visible=false;
			labelMessage.Visible=true;
			labelMessage.Text=message;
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
						&& DateTimeOffset.TryParse(value.Trim('"'),System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.None,
						out DateTimeOffset dateTimeOffset))
					{
						value=dateTimeOffset.ToString("g",System.Globalization.CultureInfo.CurrentCulture);
					}
					gridRow.Cells.Add(apiSettingRow.Kind==ApiSettingKind.User ? FrontDeskText.GetSettingValue(apiSettingRow,_apiPracticeSettingsWindowData.ListUsers)
						: value);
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
			labelSettingsNote.Text=hasChanges ? "Changed settings are in bold; Save sends them."
				: "The inbox's colours: amber after the first minutes, red after the second. Each workstation uses new values at its next refresh.";
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in new[] { butEditSetting,butSaveSettings,butReloadSettings,butClose }) {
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
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(_apiSettingsEditorComm,apiSettingRow,_apiPracticeSettingsWindowData.ListUsers);
			frmApiSettingEdit.ShowDialog();
			FillSettings();
		}

		private async void butSaveSettings_Click(object? sender,EventArgs e) {
			ApiSettingsEditor? apiSettingsEditor=_apiSettingsEditorComm;
			if(_isBusy || apiSettingsEditor==null) {
				return;
			}
			if(!apiSettingsEditor.HasChanges) {
				MsgBox.Show(this,"No setting was changed.");
				return;
			}
			string eTag=_eTagComm;
			SetBusy(true);
			labelStatus.Text="";
			try {
				CommVersioned<CommSettings> commVersioned=await System.Threading.Tasks.Task.Run(() => _apiPracticeSettingsWindowData.FuncSaveComm(apiSettingsEditor,eTag));
				//The answer's values and its ETag: a second Save needs no reload.
				_apiSettingsEditorComm=ApiSettingsEditor.ForComm(commVersioned.Value);
				_eTagComm=commVersioned.ETag;
				FillSettings();
				labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.Success);
				labelStatus.Text="Saved.";
			}
			catch(ApiException ex) {
				labelStatus.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				labelStatus.Text=ex.FieldErrors.Count==0 ? ex.Message
					: string.Join(" ",ex.FieldErrors.Select(x => ApiSettingsEditor.GetLabel(x.Field,ApiSettingKind.Text)+": "+x.Message));
			}
			catch(ArgumentException ex) {
				labelStatus.Text=ex.Message;
			}
			finally {
				SetBusy(false);
			}
		}

		private async void butReloadSettings_Click(object? sender,EventArgs e) {
			if(_isBusy) {
				return;
			}
			if(_apiSettingsEditorComm!=null && _apiSettingsEditorComm.HasChanges
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Reload and drop the changed settings?"))
			{
				return;
			}
			labelStatus.Text="";
			await ReadAsync();
		}

		private void FrmApiPracticeSettings_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
				return;
			}
			if(_apiSettingsEditorComm!=null && _apiSettingsEditorComm.HasChanges
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close without saving the changed settings?"))
			{
				e.Cancel=true;
			}
		}

		private void FrmApiPracticeSettings_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
			}
			if(butEditSetting.IsAltKey(Key.E,e)) {
				butEditSetting_Click(this,EventArgs.Empty);
			}
			if(butSaveSettings.IsAltKey(Key.S,e)) {
				butSaveSettings_Click(this,EventArgs.Empty);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
