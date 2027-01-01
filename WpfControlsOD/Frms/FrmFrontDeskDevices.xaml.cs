// API-1: Setup > Users and Security > Front Desk Devices (docs/specs/openpms-api-mode.md, section 3.8), Security Admin: the practice's shared devices, new devices'
// enroll codes, the staff PINs (never a PIN) and a new PIN for a user, the open device sessions, and the front desk settings kept by the OpenPMS API.
// The calls are ApiFrontDesk's, on a background thread; the text is FrontDeskText's; this window only shows them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What the front desk windows need from the program: the API's address (for messages), clinics (when on, the ones the user may see), the
	///practice's users (hidden ones marked), the adapter, and the user picker. ForThisComputer fills it; the gallery and the tests pass fictional
	///values.</summary>
	public sealed class FrontDeskWindowData {
		public string Address { get; set; }="";
		public bool HasClinics { get; set; }
		public List<FrontDeskChoice> ListClinics { get; set; }=new List<FrontDeskChoice>();
		public List<FrontDeskChoice> ListUsers { get; set; }=new List<FrontDeskChoice>();
		///<summary>The adapter over the signed-in user's session; null in the gallery (nothing is asked).</summary>
		public ApiFrontDesk? ApiFrontDesk { get; set; }
		///<summary>Picks a visible user on the UI thread; null when cancelled.</summary>
		public Func<FrmODBase,FrontDeskChoice?> FuncPickUser { get; set; }=frm => null;
		///<summary>API-SET-1: the practice's records the Settings tab picks from; null: the users above.</summary>
		public ApiSettingReferences? References { get; set; }
		///<summary>API-SET-1: whether the signed-in user holds a permission a changed setting needs (checked before Save; the API checks again).</summary>
		public Func<EnumPermType,bool> FuncIsAuthorized { get; set; }=x => true;

		///<summary>The records the Settings tab picks from: References, else the users.</summary>
		public ApiSettingReferences GetReferences() {
			if(References!=null) {
				return References;
			}
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> {
				{ "User",ListUsers.Select(x => new ApiSettingChoice(x.Num,x.Name,x.IsHidden)).ToList() },
			});
		}

		public static FrontDeskWindowData ForThisComputer() {
			FrontDeskWindowData frontDeskWindowData=new FrontDeskWindowData();
			frontDeskWindowData.Address=ApiConnection.GetAddressText();
			frontDeskWindowData.HasClinics=PrefC.HasClinicsEnabled;
			if(frontDeskWindowData.HasClinics) {
				frontDeskWindowData.ListClinics=Clinics.GetForUserod(Security.CurUser).Select(x => new FrontDeskChoice(x.ClinicNum,x.Abbr)).ToList();
			}
			frontDeskWindowData.ListUsers=Userods.GetDeepCopy().OrderBy(x => x.UserName).Select(x => new FrontDeskChoice(x.UserNum,x.UserName,x.IsHidden))
				.ToList();
			frontDeskWindowData.ApiFrontDesk=new ApiFrontDesk(ApiConnection.GetSession,ApiConnection.ETags);
			frontDeskWindowData.References=ApiSettingReferences.ForThisDatabase();
			frontDeskWindowData.FuncIsAuthorized=x => Security.IsAuthorized(x,true);
			frontDeskWindowData.FuncPickUser=frm => {
				FrmUserPick frmUserPick=new FrmUserPick();
				frmUserPick.ListUserodsFiltered=Userods.GetDeepCopy(true);//Visible users only: the API makes PINs for visible users.
				frmUserPick.IsSelectionMode=true;
				frmUserPick.ShowDialog();
				if(!frmUserPick.IsDialogOK) {
					return null;
				}
				Userod? userod=Userods.GetUser(frmUserPick.UserNumSelected);
				return userod==null ? null : new FrontDeskChoice(userod.UserNum,userod.UserName,userod.IsHidden);
			};
			return frontDeskWindowData;
		}
	}

	///<summary>Everything the window shows, read in one go on a background thread (the gallery passes fictional content).</summary>
	public sealed class FrontDeskContent {
		public string NotServedMessage { get; set; }="";
		public ApiPracticeTime PracticeTime { get; set; }=new ApiPracticeTime(TimeZoneInfo.Local,true);
		public FrontDeskList<FrontdeskDevice> Devices { get; set; }=new FrontDeskList<FrontdeskDevice>(new List<FrontdeskDevice>(),false);
		public FrontDeskList<FrontdeskPin> Pins { get; set; }=new FrontDeskList<FrontdeskPin>(new List<FrontdeskPin>(),false);
		public FrontDeskList<FrontdeskSession> Sessions { get; set; }=new FrontDeskList<FrontdeskSession>(new List<FrontdeskSession>(),false);
		///<summary>API-SET-1: the Settings tab's section of the settings catalog (part Frontdesk), or why it is not shown.</summary>
		public ApiSettingsSection? Settings { get; set; }

		///<summary>Reads the capabilities and, when the server serves the window, everything else. Synchronous: the window runs it on a background thread.
		///</summary>
		public static FrontDeskContent Read(ApiFrontDesk apiFrontDesk,string address) {
			FrontDeskContent frontDeskContent=new FrontDeskContent();
			SystemCapabilities systemCapabilities=apiFrontDesk.GetCapabilities();
			frontDeskContent.PracticeTime=ApiPracticeTime.FromName(systemCapabilities.TimeZone);
			if(!ApiRouting.IsServed(systemCapabilities,FrontDeskOperations.WindowOperationIds)) {
				frontDeskContent.NotServedMessage="The OpenPMS API at "+address+" does not offer Front Desk Devices.";
				return frontDeskContent;
			}
			frontDeskContent.Devices=apiFrontDesk.ListDevices();
			frontDeskContent.Pins=apiFrontDesk.ListPins();
			frontDeskContent.Sessions=apiFrontDesk.ListSessions();
			frontDeskContent.Settings=apiFrontDesk.GetSettings(systemCapabilities,address);
			return frontDeskContent;
		}
	}

	///<summary>Front Desk Devices (3.8): Devices, PINs, Open sessions and Settings. Security Admin (the menu shows it only to them; the API checks every
	///call). Reads everything when shown; each tab's Refresh reads its part again.</summary>
	public partial class FrmFrontDeskDevices:FrmODBase {
		private readonly FrontDeskWindowData _frontDeskWindowData;
		private FrontDeskContent _frontDeskContent=new FrontDeskContent();
		private ApiSettingsEditor? _apiSettingsEditor;
		private bool _isBusy;

		public FrmFrontDeskDevices():this(FrontDeskWindowData.ForThisComputer()) {
		}

		public FrmFrontDeskDevices(FrontDeskWindowData frontDeskWindowData) {
			_frontDeskWindowData=frontDeskWindowData;
			InitializeComponent();
			Load+=FrmFrontDeskDevices_Load;
			Shown+=FrmFrontDeskDevices_Shown;
			FormClosing+=FrmFrontDeskDevices_FormClosing;
			PreviewKeyDown+=FrmFrontDeskDevices_PreviewKeyDown;
			gridDevices.CellDoubleClick+=(sender,e) => butEditDevice_Click(sender,EventArgs.Empty);
			gridSettings.CellDoubleClick+=(sender,e) => butEditSetting_Click(sender,EventArgs.Empty);
		}

		private void FrmFrontDeskDevices_Load(object? sender,EventArgs e) {
			Lang.F(this);
			foreach(Label label in new[] { labelDevicesCut,labelPinsNote,labelSessionsNote,labelSettingsNote,labelSettingsMessage,labelStatus }) {
				label.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			}
			labelMessage.Visible=false;
			FillColumns();
			if(_frontDeskWindowData.ApiFrontDesk!=null) {
				labelStatus.Text="Asking the OpenPMS API...";
				SetBusy(true);
			}
		}

		private async void FrmFrontDeskDevices_Shown(object? sender,EventArgs e) {
			ApiFrontDesk? apiFrontDesk=_frontDeskWindowData.ApiFrontDesk;
			if(apiFrontDesk==null) {
				return;
			}
			string address=_frontDeskWindowData.Address;
			try {
				FrontDeskContent frontDeskContent=await System.Threading.Tasks.Task.Run(() => FrontDeskContent.Read(apiFrontDesk,address));
				SetBusy(false);
				ShowContent(frontDeskContent);
			}
			catch(ApiException ex) {
				SetBusy(false);
				ShowMessage(FrontDeskMessages.Get(ex,"device",address));
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				SetBusy(false);
				ApiLog.Write("Front Desk Devices could not be read: "+ex.GetType().Name);
				ShowMessage("Front Desk Devices could not be read: "+ex.Message);
			}
		}

		///<summary>The window says why it cannot work, in place of the tabs.</summary>
		public void ShowMessage(string message) {
			tabControl.Visible=false;
			labelMessage.Text=message;
			labelMessage.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
			labelMessage.Visible=true;
			labelStatus.Text="";
		}

		///<summary>Shows what was read (the gallery shows the states this way).</summary>
		public void ShowContent(FrontDeskContent frontDeskContent) {
			_frontDeskContent=frontDeskContent;
			if(frontDeskContent.NotServedMessage!="") {
				ShowMessage(frontDeskContent.NotServedMessage);
				return;
			}
			labelStatus.Text=frontDeskContent.PracticeTime.GetNote();
			FillDevices();
			FillPins();
			FillSessions();
			ShowSettings(frontDeskContent.Settings);
		}

		///<summary>API-SET-1: the Settings tab's section (read, reloaded or saved), or the reason it is not shown in place of the grid.</summary>
		private void ShowSettings(ApiSettingsSection? apiSettingsSection) {
			_frontDeskContent.Settings=apiSettingsSection;
			_apiSettingsEditor=null;
			bool isServed=apiSettingsSection!=null && apiSettingsSection.IsServed;
			if(isServed) {
				_apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection!,_frontDeskWindowData.GetReferences(),
					_frontDeskWindowData.FuncIsAuthorized);
			}
			gridSettings.Visible=isServed;
			butEditSetting.Visible=isServed;
			butSaveSettings.Visible=isServed;
			labelSettingsMessage.Visible=!isServed;
			labelSettingsMessage.Text=apiSettingsSection==null || isServed ? "" : apiSettingsSection.NotServedMessage;
			FillSettings();
		}

		public void SelectTab(int index) {
			tabControl.SelectedIndex=index;
		}

		private void FillColumns() {
			gridDevices.BeginUpdate();
			gridDevices.Columns.Clear();
			gridDevices.Columns.Add(new GridColumn("Name",150));
			if(_frontDeskWindowData.HasClinics) {
				gridDevices.Columns.Add(new GridColumn("Clinic",100));
			}
			gridDevices.Columns.Add(new GridColumn("Roles",190));
			gridDevices.Columns.Add(new GridColumn("State",100));
			gridDevices.Columns.Add(new GridColumn("Locked until",120));
			gridDevices.Columns.Add(new GridColumn("Last seen",120));
			gridDevices.Columns.Add(new GridColumn("Enrolled",85));
			gridDevices.EndUpdate();
			gridPins.BeginUpdate();
			gridPins.Columns.Clear();
			gridPins.Columns.Add(new GridColumn("Name",300));
			gridPins.Columns.Add(new GridColumn("Kind",100));
			gridPins.Columns.Add(new GridColumn("Active",70));
			gridPins.Columns.Add(new GridColumn("Set",140));
			gridPins.EndUpdate();
			gridSessions.BeginUpdate();
			gridSessions.Columns.Clear();
			gridSessions.Columns.Add(new GridColumn("Device",160));
			gridSessions.Columns.Add(new GridColumn("Kind",140));
			gridSessions.Columns.Add(new GridColumn("Who",200));
			gridSessions.Columns.Add(new GridColumn("Started",120));
			gridSessions.Columns.Add(new GridColumn("Last active",120));
			gridSessions.Columns.Add(new GridColumn("Ends",120));
			gridSessions.EndUpdate();
			ApiSettingsGridView.SetColumns(gridSettings,260,180);
		}

		private void FillDevices() {
			List<FrontdeskDevice> listDevices=_frontDeskContent.Devices.Items.Where(x => checkShowRevoked.Checked==true || x.State!="Revoked")
				.OrderBy(x => x.State=="Revoked").ThenBy(x => x.Name).ToList();
			gridDevices.BeginUpdate();
			gridDevices.ListGridRows.Clear();
			foreach(FrontdeskDevice frontdeskDevice in listDevices) {
				GridRow gridRow=new GridRow();
				foreach(string cell in FrontDeskText.GetDeviceCells(frontdeskDevice,_frontDeskContent.PracticeTime,_frontDeskWindowData.HasClinics,
					_frontDeskWindowData.ListClinics))
				{
					gridRow.Cells.Add(cell);
				}
				if(frontdeskDevice.State=="Revoked") {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				}
				if(frontdeskDevice.State=="Locked") {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.Danger);
				}
				gridRow.Tag=frontdeskDevice;
				gridDevices.ListGridRows.Add(gridRow);
			}
			gridDevices.EndUpdate();
			labelDevicesCut.Text=_frontDeskContent.Devices.IsCut ? "Only the first "+_frontDeskContent.Devices.Items.Count+" devices are listed." : "";
		}

		private void FillPins() {
			gridPins.BeginUpdate();
			gridPins.ListGridRows.Clear();
			foreach(FrontdeskPin frontdeskPin in _frontDeskContent.Pins.Items.OrderBy(x => !x.IsActive).ThenBy(x => x.Name)) {
				GridRow gridRow=new GridRow();
				foreach(string cell in FrontDeskText.GetPinCells(frontdeskPin,_frontDeskContent.PracticeTime)) {
					gridRow.Cells.Add(cell);
				}
				if(!frontdeskPin.IsActive) {
					gridRow.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
				}
				gridRow.Tag=frontdeskPin;
				gridPins.ListGridRows.Add(gridRow);
			}
			gridPins.EndUpdate();
			labelPinsNote.Text=_frontDeskContent.Pins.IsCut ? "Only the first "+_frontDeskContent.Pins.Items.Count+" PIN records are listed."
				: "A PIN is never shown here: Open PMS does not have it.";
		}

		private void FillSessions() {
			gridSessions.BeginUpdate();
			gridSessions.ListGridRows.Clear();
			foreach(FrontdeskSession frontdeskSession in _frontDeskContent.Sessions.Items.OrderBy(x => x.DateTimeStart)) {
				GridRow gridRow=new GridRow();
				foreach(string cell in FrontDeskText.GetSessionCells(frontdeskSession,_frontDeskContent.PracticeTime,_frontDeskContent.Devices.Items)) {
					gridRow.Cells.Add(cell);
				}
				gridRow.Tag=frontdeskSession;
				gridSessions.ListGridRows.Add(gridRow);
			}
			gridSessions.EndUpdate();
			labelSessionsNote.Text=_frontDeskContent.Sessions.IsCut ? "Only the first "+_frontDeskContent.Sessions.Items.Count+" sessions are listed."
				: "Disabling a PIN or revoking a device ends its sessions.";
		}

		private void FillSettings() {
			ApiSettingsGridView.Fill(gridSettings,_apiSettingsEditor);
			bool hasChanges=_apiSettingsEditor?.HasChanges??false;
			labelSettingsNote.Text=hasChanges ? "Changed settings are in bold; Save sends them." : "New values apply to sessions opened afterwards.";
		}

		private void SetBusy(bool isBusy) {
			_isBusy=isBusy;
			foreach(Button button in new[] { butNewDevice,butEditDevice,butUnlock,butRevoke,butRefreshDevices,butNewPinForUser,butDisablePin,butRefreshPins,
				butRefreshSessions,butEditSetting,butSaveSettings,butReloadSettings,butClose })
			{
				button.IsEnabled=!isBusy;
			}
		}

		///<summary>Runs a call on a background thread; a failure is said in a message (what: "device", "PIN", "settings"). Null when it failed.</summary>
		private async Task<T?> RunAsync<T>(Func<ApiFrontDesk,T> func,string what) where T:class {
			ApiFrontDesk? apiFrontDesk=_frontDeskWindowData.ApiFrontDesk;
			if(apiFrontDesk==null || _isBusy) {
				return null;
			}
			try {
				SetBusy(true);
				return await System.Threading.Tasks.Task.Run(() => func(apiFrontDesk));
			}
			catch(ApiException ex) {
				MsgBox.Show(this,FrontDeskMessages.Get(ex,what,_frontDeskWindowData.Address));
				return null;
			}
			finally {
				SetBusy(false);
			}
		}

		private async System.Threading.Tasks.Task RefreshDevicesAsync() {
			FrontDeskList<FrontdeskDevice>? frontDeskList=await RunAsync(x => x.ListDevices(),"device");
			if(frontDeskList!=null) {
				_frontDeskContent.Devices=frontDeskList;
				FillDevices();
			}
		}

		private async System.Threading.Tasks.Task RefreshPinsAsync() {
			FrontDeskList<FrontdeskPin>? frontDeskList=await RunAsync(x => x.ListPins(),"PIN");
			if(frontDeskList!=null) {
				_frontDeskContent.Pins=frontDeskList;
				FillPins();
			}
		}

		private async void butRefresh_Click(object? sender,EventArgs e) {
			try {
				if(sender==butRefreshDevices) {
					await RefreshDevicesAsync();
				}
				else if(sender==butRefreshPins) {
					await RefreshPinsAsync();
				}
				else if(sender==butRefreshSessions) {
					FrontDeskList<FrontdeskSession>? frontDeskList=await RunAsync(x => x.ListSessions(),"session");
					if(frontDeskList!=null) {
						_frontDeskContent.Sessions=frontDeskList;
						FillSessions();
					}
				}
				else if(sender==butReloadSettings) {
					if(_apiSettingsEditor!=null && _apiSettingsEditor.HasChanges
						&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Reload the settings? The changes not saved are lost."))
					{
						return;
					}
					string address=_frontDeskWindowData.Address;
					ApiSettingsSection? apiSettingsSection=await RunAsync(x => x.GetSettings(x.GetCapabilities(),address),"settings");
					if(apiSettingsSection!=null) {
						ShowSettings(apiSettingsSection);
					}
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Refresh",ex);
			}
		}

		private void ShowFailure(string what,Exception ex) {
			ApiLog.Write("Front Desk Devices, "+what+" failed: "+ex.GetType().Name);
			MsgBox.Show(this,what+" failed: "+ex.Message);
		}

		private void checkShowRevoked_Click(object? sender,EventArgs e) {
			FillDevices();
		}

		private FrontdeskDevice? GetSelectedDevice() {
			if(gridDevices.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"Select a device first.");
				return null;
			}
			return gridDevices.SelectedTag<FrontdeskDevice>();
		}

		private async void butNewDevice_Click(object? sender,EventArgs e) {
			try {
				ApiFrontDesk? apiFrontDesk=_frontDeskWindowData.ApiFrontDesk;
				if(_isBusy || apiFrontDesk==null) {
					return;
				}
				FrmFrontDeskEnroll frmFrontDeskEnroll=new FrmFrontDeskEnroll(_frontDeskWindowData,_frontDeskContent.PracticeTime,
					(name,clinicNum,listRoles) => apiFrontDesk.CreateEnrollCode(name,clinicNum,listRoles));
				frmFrontDeskEnroll.ShowDialog();
				await RefreshDevicesAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("New device",ex);
			}
		}

		private async void butEditDevice_Click(object? sender,EventArgs e) {
			try {
				FrontdeskDevice? frontdeskDeviceSelected=GetSelectedDevice();
				if(frontdeskDeviceSelected==null || _isBusy) {
					return;
				}
				if(frontdeskDeviceSelected.State=="Revoked") {
					MsgBox.Show(this,"A revoked device cannot be changed. Enroll the tablet again with a new code.");
					return;
				}
				long deviceNum=frontdeskDeviceSelected.DeviceNum;
				//Read alone first: its ETag goes back as If-Match (objects in a list have none).
				FrontdeskDevice? frontdeskDevice=await RunAsync(x => x.GetDevice(deviceNum),"device");
				if(frontdeskDevice==null) {
					return;
				}
				FrmFrontDeskDeviceEdit frmFrontDeskDeviceEdit=new FrmFrontDeskDeviceEdit(frontdeskDevice,_frontDeskWindowData);
				frmFrontDeskDeviceEdit.ShowDialog();
				FrontDeskDeviceChange? frontDeskDeviceChange=frmFrontDeskDeviceEdit.Change;
				if(!frmFrontDeskDeviceEdit.IsDialogOK || frontDeskDeviceChange==null) {
					return;
				}
				FrontdeskDevice? frontdeskDeviceSaved=await RunAsync(x => x.UpdateDevice(deviceNum,frontDeskDeviceChange.Name,frontDeskDeviceChange.ClinicNum,
					frontDeskDeviceChange.IsClinicCleared,frontDeskDeviceChange.Roles),"device");
				if(frontdeskDeviceSaved!=null) {
					await RefreshDevicesAsync();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Edit device",ex);
			}
		}

		private async void butUnlock_Click(object? sender,EventArgs e) {
			try {
				FrontdeskDevice? frontdeskDevice=GetSelectedDevice();
				if(frontdeskDevice==null || _isBusy) {
					return;
				}
				if(frontdeskDevice.State!="Locked") {
					MsgBox.Show(this,"This device is not locked.");
					return;
				}
				long deviceNum=frontdeskDevice.DeviceNum;
				if(await RunAsync(x => x.UnlockDevice(deviceNum),"device")!=null) {
					await RefreshDevicesAsync();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Unlock",ex);
			}
		}

		private async void butRevoke_Click(object? sender,EventArgs e) {
			try {
				FrontdeskDevice? frontdeskDevice=GetSelectedDevice();
				if(frontdeskDevice==null || _isBusy) {
					return;
				}
				if(frontdeskDevice.State=="Revoked") {
					MsgBox.Show(this,"This device is already revoked.");
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Revoke "+FrontDeskText.GetName(frontdeskDevice.Name)+"? It stops working at once, its "
					+"sessions end, and the tablet must be enrolled again with a new code."))
				{
					return;
				}
				long deviceNum=frontdeskDevice.DeviceNum;
				if(await RunAsync(x => x.RevokeDevice(deviceNum),"device")!=null) {
					await RefreshDevicesAsync();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Revoke",ex);
			}
		}

		private async void butNewPinForUser_Click(object? sender,EventArgs e) {
			try {
				ApiFrontDesk? apiFrontDesk=_frontDeskWindowData.ApiFrontDesk;
				if(_isBusy || apiFrontDesk==null) {
					return;
				}
				FrontDeskChoice? frontDeskChoice=_frontDeskWindowData.FuncPickUser(this);
				if(frontDeskChoice==null) {
					return;
				}
				if(frontDeskChoice.IsHidden) {
					MsgBox.Show(this,"A hidden user cannot have a PIN for the shared devices.");
					return;
				}
				FrontdeskPin? frontdeskPin=ApiFrontDesk.FindActiveStaffPin(_frontDeskContent.Pins.Items,frontDeskChoice.Num);
				FrontDeskPinWindowData frontDeskPinWindowData=new FrontDeskPinWindowData();
				frontDeskPinWindowData.IsSelf=false;
				frontDeskPinWindowData.Name=frontDeskChoice.Name;
				frontDeskPinWindowData.Address=_frontDeskWindowData.Address;
				frontDeskPinWindowData.State=new FrontDeskPinState { HasPin=frontdeskPin!=null,DateTimeSet=frontdeskPin?.DateTimeSet,
					PracticeTime=_frontDeskContent.PracticeTime };
				long userNum=frontDeskChoice.Num;
				frontDeskPinWindowData.FuncAssign=() => apiFrontDesk.AssignPin(userNum);
				FrmFrontDeskPin frmFrontDeskPin=new FrmFrontDeskPin(frontDeskPinWindowData);
				frmFrontDeskPin.ShowDialog();
				await RefreshPinsAsync();
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("New PIN",ex);
			}
		}

		private async void butDisablePin_Click(object? sender,EventArgs e) {
			try {
				if(_isBusy) {
					return;
				}
				if(gridPins.GetSelectedIndex()==-1) {
					MsgBox.Show(this,"Select a PIN first.");
					return;
				}
				FrontdeskPin frontdeskPin=gridPins.SelectedTag<FrontdeskPin>();
				if(!frontdeskPin.IsActive) {
					MsgBox.Show(this,"This PIN is already disabled.");
					return;
				}
				if(!MsgBox.Show(this,MsgBoxButtons.YesNo,"Disable the PIN of "+FrontDeskText.GetName(frontdeskPin.Name)+"? It stops working at once "
					+"and their sessions on the shared devices end."))
				{
					return;
				}
				long pinNum=frontdeskPin.PinNum;
				if(await RunAsync(x => x.DisablePin(pinNum),"PIN")!=null) {
					await RefreshPinsAsync();
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Disable PIN",ex);
			}
		}

		private void butEditSetting_Click(object? sender,EventArgs e) {
			if(_isBusy || _apiSettingsEditor==null) {
				return;
			}
			ApiSettingsGridView.EditSelected(this,gridSettings,_apiSettingsEditor);
			FillSettings();
		}

		///<summary>Sends the changed keys (updateSettingValues, with the ETag read) after checking the permissions they need; a refusal is said by the
		///settings' labels, a 412 asks to reload.</summary>
		private async void butSaveSettings_Click(object? sender,EventArgs e) {
			try {
				ApiSettingsEditor? apiSettingsEditor=_apiSettingsEditor;
				ApiSettingsSection? apiSettingsSection=_frontDeskContent.Settings;
				ApiFrontDesk? apiFrontDesk=_frontDeskWindowData.ApiFrontDesk;
				if(_isBusy || apiSettingsEditor==null || apiSettingsSection==null || apiFrontDesk==null) {
					return;
				}
				if(!apiSettingsEditor.HasChanges) {
					MsgBox.Show(this,"No setting was changed.");
					return;
				}
				string missing=apiSettingsEditor.GetMissingPermission(_frontDeskWindowData.FuncIsAuthorized);
				if(missing!="") {
					MsgBox.Show(this,missing);
					return;
				}
				System.Text.Json.Nodes.JsonObject jsonObjectChanges=apiSettingsEditor.GetChanges();
				ApiSettingsSection apiSettingsSectionSaved;
				SetBusy(true);
				try {
					apiSettingsSectionSaved=await System.Threading.Tasks.Task.Run(() => apiFrontDesk.UpdateSettings(jsonObjectChanges,apiSettingsSection.Entries));
				}
				catch(ApiException ex) {
					MsgBox.Show(this,apiSettingsEditor.GetSaveProblem(ex));
					return;
				}
				finally {
					SetBusy(false);
				}
				//The answer's values and its ETag (kept by the adapter): a second Save needs no reload.
				ShowSettings(apiSettingsSectionSaved);
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {
				ShowFailure("Save",ex);
			}
		}

		private void FrmFrontDeskDevices_FormClosing(object? sender,CancelEventArgs e) {
			if(_isBusy) {
				e.Cancel=true;
				return;
			}
			if(_apiSettingsEditor!=null && _apiSettingsEditor.HasChanges
				&& !MsgBox.Show(this,MsgBoxButtons.YesNo,"Close without saving the changed settings?"))
			{
				e.Cancel=true;
			}
		}

		private void FrmFrontDeskDevices_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,new EventArgs());
				return;
			}
			if(tabControl.SelectedIndex==0) {
				if(butNewDevice.IsAltKey(Key.N,e)) {
					butNewDevice_Click(this,new EventArgs());
				}
				else if(butEditDevice.IsAltKey(Key.E,e)) {
					butEditDevice_Click(this,new EventArgs());
				}
				else if(butUnlock.IsAltKey(Key.U,e)) {
					butUnlock_Click(this,new EventArgs());
				}
				else if(butRevoke.IsAltKey(Key.V,e)) {
					butRevoke_Click(this,new EventArgs());
				}
				else if(butRefreshDevices.IsAltKey(Key.R,e)) {
					butRefresh_Click(butRefreshDevices,new EventArgs());
				}
			}
			else if(tabControl.SelectedIndex==1) {
				if(butNewPinForUser.IsAltKey(Key.U,e)) {
					butNewPinForUser_Click(this,new EventArgs());
				}
				else if(butDisablePin.IsAltKey(Key.D,e)) {
					butDisablePin_Click(this,new EventArgs());
				}
				else if(butRefreshPins.IsAltKey(Key.R,e)) {
					butRefresh_Click(butRefreshPins,new EventArgs());
				}
			}
			else if(tabControl.SelectedIndex==2) {
				if(butRefreshSessions.IsAltKey(Key.R,e)) {
					butRefresh_Click(butRefreshSessions,new EventArgs());
				}
			}
			else if(tabControl.SelectedIndex==3) {
				if(butEditSetting.IsAltKey(Key.E,e)) {
					butEditSetting_Click(this,new EventArgs());
				}
				else if(butSaveSettings.IsAltKey(Key.S,e)) {
					butSaveSettings_Click(this,new EventArgs());
				}
				else if(butReloadSettings.IsAltKey(Key.L,e)) {
					butRefresh_Click(butReloadSettings,new EventArgs());
				}
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
