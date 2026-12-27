// SETTINGS-PLACES (docs/port-notes/SETTINGS-PLACES.md): a setting is in one place, the window of its subject. Pages of Preferences that staff may look on for it have a line with a button that opens
// that window; the buttons open it with the permission and the Audit Trail line of its entry in the menu.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class SettingsWindowL {
		///<summary>The Accounting window (Manage module), Setup > Open PMS - Dental.</summary>
		public static void ShowAccountingSetup() {
			if(!AccountingAccess.IsEditAllowed()) {
				return;
			}
			using FormAccountingSetup formAccountingSetup=new FormAccountingSetup();
			formAccountingSetup.ShowDialog();
		}

		///<summary>Account > Allocations. The window itself says who may change its settings.</summary>
		public static void ShowAllocations() {
			using FormAllocationsSetup formAllocationsSetup=new FormAllocationsSetup();
			formAllocationsSetup.ShowDialog();
		}

		///<summary>The Defaults of the Billing window (Manage module), which needs the Billing permission.</summary>
		public static void ShowBillingDefaults() {
			if(!Security.IsAuthorized(EnumPermType.Billing)) {
				return;
			}
			using FormBillingDefaults formBillingDefaults=new FormBillingDefaults();
			formBillingDefaults.ShowDialog();
		}

		///<summary>Family / Insurance > Clearinghouses.</summary>
		public static void ShowClearinghouses() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormClearinghouses formClearinghouses=new FormClearinghouses();
			formClearinghouses.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Clearinghouses");
		}

		///<summary>Advanced Setup > Data Paths. The window itself says who may change its settings, and writes the Audit Trail.</summary>
		public static void ShowDataPaths() {
			using FormPath formPath=new FormPath();
			formPath.ShowDialog();
		}

		///<summary>Users and Security > Security, Global Security Settings.</summary>
		public static void ShowGlobalSecurity() {
			if(!Security.IsAuthorized(EnumPermType.SecurityAdmin)) {
				return;
			}
			using FormGlobalSecurity formGlobalSecurity=new FormGlobalSecurity();
			formGlobalSecurity.ShowDialog();
		}

		///<summary>Appointments > Recall.</summary>
		public static void ShowRecall() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormRecallSetup formRecallSetup=new FormRecallSetup();
			formRecallSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Recall");
		}

		///<summary>Manage > Reports, on the tab of the reporting server.</summary>
		public static void ShowReportServer() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormReportSetup formReportSetup=new FormReportSetup(0,false);
			formReportSetup.IsReportServerShown=true;
			formReportSetup.ShowDialog();
		}

		///<summary>Advanced Setup > Show Features. The main window lays out what depends on them when Preferences closes.</summary>
		public static void ShowFeatures() {
			if(!Security.IsAuthorized(EnumPermType.ShowFeatures)) {
				return;
			}
			using FormShowFeatures formShowFeatures=new FormShowFeatures();
			formShowFeatures.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.ShowFeatures,0,"Show Features");
		}

		///<summary>Manage > Tasks. True when it was saved: the main window then starts the task list anew.</summary>
		public static bool ShowTasks() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return false;
			}
			using FormTaskPreferences formTaskPreferences=new FormTaskPreferences();
			if(formTaskPreferences.ShowDialog()!=System.Windows.Forms.DialogResult.OK) {
				return false;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Task");
			return true;
		}

		///<summary>Manage > Time Cards.</summary>
		public static void ShowTimeCards() {
			if(!Security.IsAuthorized(EnumPermType.Setup)) {
				return;
			}
			using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
			formTimeCardSetup.ShowDialog();
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Time Card Setup");
		}
	}
}
