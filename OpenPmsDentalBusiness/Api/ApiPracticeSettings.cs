// CRM-1b, the first section of package API-SET (docs/specs/openpms-api-mode.md 3.10; docs/specs/crm.md 12.15, answer 5): Setup > OpenPMS API >
// Practice settings reads and saves the settings the OpenPMS API keeps for the practice, one section per part the server serves. Its first section is
// Communication (getCommSettings, updateCommSettings): the inbox's wait colours, the closed items' days, how often texts are read, the practice's lead
// sources and the users left out of the CRM. The program keeps no copy; each is read and saved with its ETag. No window, no database.
// UI-ORG-1 (docs/specs/ui-organization.md #3; owner, 2026-12-02, answer 3): the Communication section is edited in Setup > CRM (FrmCrmSettings), the
// CRM's setup home; Setup > OpenPMS API > Practice settings keeps the sections of the API's other parts as API-SET adds them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDentalBusiness.Api {
	///<summary>What the window shows, read in one go on a background thread (the gallery passes fictional content).</summary>
	public sealed class ApiPracticeSettingsContent {
		///<summary>Why nothing is shown ("" when the server serves a section).</summary>
		public string NotServedMessage { get; set; }="";
		///<summary>The communication settings with their ETag, or null when the server does not serve them.</summary>
		public CommVersioned<CommSettings>? Comm { get; set; }
	}

	public static class ApiPracticeSettings {
		///<summary>UI-ORG-1 (owner, 2026-12-02: "Hide until API-SET (Recommended)"): how many sections Setup > OpenPMS API > Practice settings edits. None
		///until API-SET adds its first (forms, online scheduling, patient self-service); while none, the menu item, and Setup > OpenPMS API with it (its
		///only item), is hidden.</summary>
		public const int CountSections=0;

		///<summary>Whether Setup > OpenPMS API > Practice settings is shown: an API address on this computer and a section to edit.</summary>
		public static bool IsMenuShown(bool hasAddress,int countSections) {
			return hasAddress && countSections>0;
		}

		///<summary>The Communication section's operations: the server must list both.</summary>
		public static IReadOnlyList<string> CommOperationIds { get; }=Array.AsReadOnly(new[] {
			ApiOperations.GetCommSettings.OperationId,ApiOperations.UpdateCommSettings.OperationId });

		///<summary>Reads the capabilities and each section the server serves. Synchronous: the window runs it on a background thread. Throws ApiException.
		///</summary>
		public static ApiPracticeSettingsContent Read(Func<ApiSession> funcSession,ApiETags apiETags,string address) {
			ApiPracticeSettingsContent apiPracticeSettingsContent=new ApiPracticeSettingsContent();
			SystemCapabilities systemCapabilities=funcSession().Send<SystemCapabilities>(new ApiCall(ApiOperations.GetCapabilities)).Value!;
			if(!ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion) || !ApiRouting.IsServed(systemCapabilities,CommOperationIds)) {
				apiPracticeSettingsContent.NotServedMessage="The OpenPMS API at "+address+" does not offer the communication settings this version of Open PMS "
					+"edits.";
				return apiPracticeSettingsContent;
			}
			apiPracticeSettingsContent.Comm=new CommClient(funcSession,apiETags).GetSettings();
			return apiPracticeSettingsContent;
		}

		///<summary>Saves the Communication section's changed fields (and those set back to no value) with eTag, the settings' as the window read them. A 412
		///is worded for the setting; a 400 or 422 carries the field errors. Returns the settings as saved, with their new ETag.</summary>
		public static CommVersioned<CommSettings> SaveComm(Func<ApiSession> funcSession,ApiETags apiETags,ApiSettingsEditor apiSettingsEditor,string eTag) {
			CommSettings commSettingsChanges=apiSettingsEditor.GetChangesAs<CommSettings>(out List<string> listNullFields);
			return new CommClient(funcSession,apiETags).UpdateSettings(commSettingsChanges,eTag,listNullFields);
		}
	}
}
