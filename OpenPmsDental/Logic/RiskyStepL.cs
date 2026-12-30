// A step that is risky for the whole practice (docs/port-notes/RISKY-STEPS.md; owner, 2026-12-24): it needs Security Admin, then the window says what it does and asks Yes or No.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	public static class RiskyStepL {
		///<summary>True when the user has Security Admin (else the usual message says so) and answers Yes to the warning; No is the default. warning: what the step does, and the question, in English (translated here).</summary>
		public static bool Confirm(string warning) {
			return Security.IsAuthorized(EnumPermType.SecurityAdmin) && ConfirmWarning(warning);
		}

		///<summary>The warning alone, for a window that opens with Security Admin only.</summary>
		public static bool ConfirmWarning(string warning) {
			return MessageBox.Show(Lan.g(nameof(RiskyStepL),warning),"",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>Before the only administrator who gets in with a Windows account loses the account, or stops being a shown administrator (WindowsAccountList.IsLastAdmin).</summary>
		public static bool ConfirmLastAdmin() {
			return ConfirmWarning("This is the only administrator who can sign in with a Windows account. After this change nobody can let people in any more, and only the practice's server can help.\r\n\r\n"
				+"First link another administrator to a Windows account, in Security, Windows Accounts.\r\n\r\nGo on all the same?");
		}

		///<summary>Before a user group loses Security Admin and no administrator who gets in with a Windows account is left (WindowsAccountList.IsGroupOfLastAdmins).</summary>
		public static bool ConfirmGroupOfLastAdmins() {
			return ConfirmWarning("Only administrators of this user group can sign in with a Windows account. Without this permission of the group nobody can let people in any more, and only the practice's "
				+"server can help.\r\n\r\nFirst link an administrator of another group to a Windows account, in Security, Windows Accounts.\r\n\r\nGo on all the same?");
		}

		///<summary>For a step no other line of the Audit Trail names.</summary>
		public static void Log(string text) {
			SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,0,text);
		}

		///<summary>A step of Database Maintenance. step: its name for the OpenPMS API, which writes the sentence; text: the program's own.</summary>
		public static void LogMaintenance(string step,string text,int? count=null) {
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.Enter(new OpenPmsDentalBusiness.Api.ApiAuditLine { Kind="MaintenanceStep",Step=step,Count=count },() => Log("Database Maintenance: "+text));
		}

		#region Clinics, in Show Features and in the Setup Wizard
		public static bool ConfirmClinics(bool isOn) {
			if(isOn) {
				return Confirm("Turning clinics on changes the whole program on every computer: schedules, reports, fees, setup windows and what each user can see are then by clinic, and everything entered so far belongs to no "
					+"clinic until it is assigned to one.\r\n\r\nTurn clinics on?");
			}
			return Confirm("Turning clinics off changes the whole program on every computer: the clinics, and the settings, schedules and user limits made for each of them, are no longer used.\r\n\r\nTurn clinics off?");
		}

		///<summary>Saves and logs it. True when it was changed; the caller then signals InvalidType.Prefs.</summary>
		public static bool UpdateClinics(bool isOn) {
			bool isOnOld=PrefC.HasClinicsEnabled;
			if(!Prefs.UpdateBool(PrefName.EasyNoClinics,!isOn)) {
				return false;
			}
			OdOptions.LogChange(EnumPermType.SecurityAdmin,"Clinics",PrefName.EasyNoClinics.ToString(),OdOptions.GetOnOff(isOnOld),OdOptions.GetOnOff(isOn));
			return true;
		}
		#endregion Clinics, in Show Features and in the Setup Wizard

		///<summary>Database Maintenance, in both of its windows: fixes that are not safe while the database is replicated.</summary>
		public static bool ConfirmReplicationUnsafe() {
			if(!Confirm("At least one selected fix is not safe while the database is replicated: the servers can end up with different data, which can stop the replication and cost records. Stop the replication first.\r\n\r\n"
				+"Run these fixes anyway?"))
			{
				return false;
			}
			LogMaintenance("ReplicationUnsafeFixesAllowed","fixes that are not safe with replication were allowed.");
			return true;
		}
	}
}
