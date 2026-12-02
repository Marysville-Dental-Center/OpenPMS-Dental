// CRM-1b, the first section of package API-SET: Setup > OpenPMS API > Practice settings (docs/specs/openpms-api-mode.md 3.10; docs/specs/crm.md 12.15,
// answer 5): the settings the OpenPMS API keeps for the practice, one section per part the server serves.
// UI-ORG-1 (docs/specs/ui-organization.md #3; owner, 2026-12-02, answer 3: "Move to Setup > CRM"): its first section, Communication, moved to Setup >
// CRM (FrmCrmSettings), the CRM's setup home, which saves those values to the API as this window did. This window keeps the sections of the API's
// other front ends (forms, online scheduling, patient self-service; API-SET adds them, 3.10) and until then says where the communication settings
// are. ApiPracticeSettingsWindowData, the API's reads and saves for the window that edits them, stays here and serves Setup > CRM.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using WpfControls.UI;

namespace OpenPmsDental {
	///<summary>What a window of the API's practice settings needs from the program: the API's address (for messages), the practice's users, and the
	///reads and saves (the signed-in user's session in the program; fictional in the gallery). Setup > CRM uses it for the Communication settings.
	///</summary>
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
		///<summary>What the window says while no section of the API's other parts is built (UI-ORG-1).</summary>
		public const string TextNoSection="This version of Open PMS edits none of the OpenPMS API's other parts' settings yet (forms, online scheduling, "
			+"patient self-service); they come here as each is added. The CRM's communication settings (the inbox's colours, lead sources, the users left "
			+"out) are in Setup > CRM.";

		public FrmApiPracticeSettings() {
			InitializeComponent();
			Load+=FrmApiPracticeSettings_Load;
			PreviewKeyDown+=FrmApiPracticeSettings_PreviewKeyDown;
		}

		private void FrmApiPracticeSettings_Load(object? sender,EventArgs e) {
			Lang.F(this);
			labelIntro.ColorText=UiTheme.GetColorWpf(EnumUiColor.TextSecondary);
			labelMessage.Text=TextNoSection;
		}

		private void FrmApiPracticeSettings_PreviewKeyDown(object sender,KeyEventArgs e) {
			if(butClose.IsAltKey(Key.C,e)) {
				butClose_Click(this,EventArgs.Empty);
			}
		}

		private void butClose_Click(object? sender,EventArgs e) {
			Close();
		}
	}
}
