// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation {
	///<summary>What the fork migration's OpenPMS API permission grant step (db/migrations/2026112801_api_permission_grants.sql, API-PERMS) changes when adoption runs it, worked
	///out before adoption and read-only: every user group with Commlog Create or Commlog Edit gets CommContacts, every user group with eServices Setup
	///gets WorkflowSetup, every user group with User Query gets AnalyticsDrillDown, one grouppermission row each (FKey 0, no date limit), unless it
	///already has a row of that permission. And what step 2026120520 (db/migrations/2026120520_call_recording_listen_admin.sql) changes: every
	///user group with Security Admin gets CallRecordingListen, one row (FKey 0, no date limit), unless it already has one. And what step
	///2026120701 (db/migrations/2026120701_patient_services_setup.sql, API-SET) changes: every user group with Setup gets PatientServicesSetup,
	///one row (FKey 0, no date limit), unless it already has one. And what step 2026122701 (db/migrations/2026122701_email_message_delete.sql) changes:
	///every user group gets EmailMessageDelete, one row (FKey 0, no date limit), unless it already has one. The rows are planned by the steps' own rules
	///(ApiPermissionGrants.Plan, CallRecordingListenGrant.Plan, PatientServicesSetupGrant.Plan, EmailMessageDeleteGrant.Plan) on the database's
	///grouppermission rows and user groups; no step before them adds or removes a row of their source permissions or a user group, and none grants what
	///another reads. A database whose ForkMigrationsApplied already
	///holds a step's level gets nothing from that step (each runs once). migration-preview prints the plan
	///(runbook step 0.2), and adopt's row check (AdoptionRowCheck) holds the adopted copy to the plan made from the original. Reads grouppermission
	///and the ForkMigrationsApplied preference.</summary>
	public static class ApiPermissionGrantPlan {
		///<summary>Level of the step, for messages.</summary>
		public static long StepLevel {
			get { return ApiPermissionGrants.LEVEL; }
		}

		public class Plan {
			///<summary>False when the database has no grouppermission table; then nothing is planned.</summary>
			public bool HasTable;
			///<summary>True when the step already ran on the database (its level is in ForkMigrationsApplied); then it changes nothing.</summary>
			public bool IsAlreadyApplied;
			///<summary>For each granted permission (ApiPermissionGrants.ArrayPermTypes), the user groups that hold one of its source permissions, in
			///UserGroupNum order.</summary>
			public Dictionary<EnumPermType,List<long>> DictSourceGroups=new Dictionary<EnumPermType,List<long>>();
			///<summary>The rows the step inserts, in its order.</summary>
			public List<ApiPermissionGrants.Grant> ListGrants=new List<ApiPermissionGrants.Grant>();
			///<summary>True when step 2026120520 already ran on the database; then it changes nothing.</summary>
			public bool IsListenAlreadyApplied;
			///<summary>The user groups that hold Security Admin, in UserGroupNum order.</summary>
			public List<long> ListAdminGroups=new List<long>();
			///<summary>The CallRecordingListen rows step 2026120520 inserts, in its order.</summary>
			public List<ApiPermissionGrants.Grant> ListListenGrants=new List<ApiPermissionGrants.Grant>();
			///<summary>True when step 2026120701 already ran on the database; then it changes nothing.</summary>
			public bool IsPatientServicesAlreadyApplied;
			///<summary>The user groups that hold Setup, in UserGroupNum order.</summary>
			public List<long> ListSetupGroups=new List<long>();
			///<summary>The PatientServicesSetup rows step 2026120701 inserts, in its order.</summary>
			public List<ApiPermissionGrants.Grant> ListPatientServicesGrants=new List<ApiPermissionGrants.Grant>();
			///<summary>True when step 2026122701 already ran on the database; then it changes nothing.</summary>
			public bool IsEmailDeleteAlreadyApplied;
			///<summary>Every user group.</summary>
			public List<long> ListUserGroups=new List<long>();
			///<summary>The EmailMessageDelete rows step 2026122701 inserts, in its order.</summary>
			public List<ApiPermissionGrants.Grant> ListEmailDeleteGrants=new List<ApiPermissionGrants.Grant>();

			///<summary>The number of planned rows of one permission.</summary>
			public int CountFor(EnumPermType permType) {
				return ListGrants.Count(x => x.PermType==permType);
			}

			///<summary>What migration-preview prints for the four steps.</summary>
			public List<string> Lines() {
				List<string> listLines=LinesStandIns();
				listLines.Add(LineListen());
				listLines.Add(LinePatientServices());
				listLines.Add(LineEmailDelete());
				return listLines;
			}

			///<summary>What migration-preview prints for step 2026122701.</summary>
			private string LineEmailDelete() {
				string step="Step "+EmailMessageDeleteGrant.LEVEL+" (Email Delete)";
				if(IsEmailDeleteAlreadyApplied) {
					return step+" changes nothing: it already ran on this database.";
				}
				if(ListEmailDeleteGrants.Count==0) {
					return step+" changes nothing: "+(ListUserGroups.Count==0 ? "there is no user group." : "each user group has Email Delete already.");
				}
				return step+" adds "+ListEmailDeleteGrants.Count+" forkgrouppermission row(s) (FKey 0, no date limit): "+EmailMessageDeleteGrant.PERM_TYPE+" to "
					+ListEmailDeleteGrants.Count+" of the "+ListUserGroups.Count+" user group(s) (user group "
					+string.Join(", ",ListEmailDeleteGrants.Select(x => x.UserGroupNum))+"). The adoption log says \""
					+EmailMessageDeleteGrant.Describe(ListEmailDeleteGrants.Count)+"\"; adopt's row check (step 4) requires exactly these rows.";
			}

			///<summary>What migration-preview prints for step 2026120701.</summary>
			private string LinePatientServices() {
				string step="Step "+PatientServicesSetupGrant.LEVEL+" (Patient Services Setup)";
				if(!HasTable) {
					return step+" changes nothing: there is no grouppermission table.";
				}
				if(IsPatientServicesAlreadyApplied) {
					return step+" changes nothing: it already ran on this database.";
				}
				if(ListPatientServicesGrants.Count==0) {
					return step+" changes nothing: "+(ListSetupGroups.Count==0 ? "no user group has Setup."
						: "each user group with Setup has Patient Services Setup already.");
				}
				return step+" adds "+ListPatientServicesGrants.Count+" forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step "+ForkPermissionTables.LEVEL+" moves them): "+PatientServicesSetupGrant.PERM_TYPE+" to "
					+ListPatientServicesGrants.Count+" of the "+ListSetupGroups.Count+" user group(s) with "+PatientServicesSetupGrant.SOURCE_PERM_TYPE+" (user group "
					+string.Join(", ",ListPatientServicesGrants.Select(x => x.UserGroupNum))+"). The adoption log says \""
					+PatientServicesSetupGrant.Describe(ListPatientServicesGrants.Count)+"\"; adopt's row check (step 4) requires exactly these rows.";
			}

			///<summary>What migration-preview prints for step 2026120520.</summary>
			private string LineListen() {
				string step="Step "+CallRecordingListenGrant.LEVEL+" (Listen to Call Recordings)";
				if(!HasTable) {
					return step+" changes nothing: there is no grouppermission table.";
				}
				if(IsListenAlreadyApplied) {
					return step+" changes nothing: it already ran on this database.";
				}
				if(ListListenGrants.Count==0) {
					return step+" changes nothing: "+(ListAdminGroups.Count==0 ? "no user group has Security Admin."
						: "each user group with Security Admin has Listen to Call Recordings already.");
				}
				return step+" adds "+ListListenGrants.Count+" forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step "+ForkPermissionTables.LEVEL+" moves them): "+CallRecordingListenGrant.PERM_TYPE+" to "
					+ListListenGrants.Count+" of the "+ListAdminGroups.Count+" user group(s) with "+CallRecordingListenGrant.SOURCE_PERM_TYPE+" (user group "
					+string.Join(", ",ListListenGrants.Select(x => x.UserGroupNum))+"). The adoption log says \""+CallRecordingListenGrant.Describe(ListListenGrants.Count)
					+"\"; adopt's row check (step 4) requires exactly these rows.";
			}

			///<summary>What migration-preview prints for step 2026112801.</summary>
			private List<string> LinesStandIns() {
				string step="Step "+StepLevel+" (OpenPMS API permissions)";
				List<string> listLines=new List<string>();
				if(!HasTable) {
					listLines.Add(step+" changes nothing: there is no grouppermission table.");
					return listLines;
				}
				if(IsAlreadyApplied) {
					listLines.Add(step+" changes nothing: it already ran on this database.");
					return listLines;
				}
				if(ListGrants.Count==0) {
					int countSourceGroups=DictSourceGroups.Values.SelectMany(x => x).Distinct().Count();
					listLines.Add(step+" changes nothing: "+(countSourceGroups==0
						? "no user group has Commlog Create, Commlog Edit, eServices Setup or User Query."
						: "each user group with Commlog Create, Commlog Edit, eServices Setup or User Query has its new permission already."));
					return listLines;
				}
				List<string> listParts=ApiPermissionGrants.ArrayPermTypes.Where(x => CountFor(x)>0)
					.Select(x => x+" to "+CountFor(x)+" of the "+(DictSourceGroups.TryGetValue(x,out List<long> listGroups) ? listGroups.Count : 0)
						+" user group(s) with "+string.Join(" or ",ApiPermissionGrants.ArrayRules.First(y => y.PermType==x).ArraySourcePermTypes)
						+" (user group "+string.Join(", ",ListGrants.Where(y => y.PermType==x).Select(y => y.UserGroupNum))+")")
					.ToList();
				listLines.Add(step+" adds "+ListGrants.Count+" forkgrouppermission row(s) (FKey 0, no date limit; written into grouppermission, step "+ForkPermissionTables.LEVEL+" moves them): "+string.Join("; ",listParts)
					+". The adoption log says "
					+string.Join(" and ",ApiPermissionGrants.ArrayPermTypes.Where(x => CountFor(x)>0).Select(x => "\""+ApiPermissionGrants.Describe(x,CountFor(x))+"\""))
					+"; adopt's row check (step 4) requires exactly these rows.");
				return listLines;
			}
		}

		///<summary>The plan for a database on this server.</summary>
		public static Plan Make(Db db,string database) {
			LocalOnly.EnsureSafeIdentifier(database);
			Plan plan=new Plan();
			if(!Migration26_1Plan.HasTable(db,database,"grouppermission")) {
				return plan;
			}
			plan.HasTable=true;
			var appliedLevels=HeadlessAdoption.ReadState(db,database).GetAppliedLevels();
			plan.IsAlreadyApplied=appliedLevels.Contains(StepLevel.ToString(CultureInfo.InvariantCulture));
			plan.IsListenAlreadyApplied=appliedLevels.Contains(CallRecordingListenGrant.LEVEL.ToString(CultureInfo.InvariantCulture));
			plan.IsPatientServicesAlreadyApplied=appliedLevels.Contains(PatientServicesSetupGrant.LEVEL.ToString(CultureInfo.InvariantCulture));
			List<(long UserGroupNum,int PermType)> listRows=db.Rows("SELECT UserGroupNum,PermType FROM `"+database+"`.grouppermission")
				.Select(x => (Convert.ToInt64(x[0],CultureInfo.InvariantCulture),Convert.ToInt32(x[1],CultureInfo.InvariantCulture))).ToList();
			foreach(EnumPermType permType in ApiPermissionGrants.ArrayPermTypes) {
				plan.DictSourceGroups[permType]=ApiPermissionGrants.GetSourceGroups(listRows,permType);
			}
			if(!plan.IsAlreadyApplied) {
				plan.ListGrants=ApiPermissionGrants.Plan(listRows);
			}
			plan.ListAdminGroups=CallRecordingListenGrant.GetSourceGroups(listRows);
			if(!plan.IsListenAlreadyApplied) {
				plan.ListListenGrants=CallRecordingListenGrant.Plan(listRows);
			}
			plan.ListSetupGroups=PatientServicesSetupGrant.GetSourceGroups(listRows);
			if(!plan.IsPatientServicesAlreadyApplied) {
				plan.ListPatientServicesGrants=PatientServicesSetupGrant.Plan(listRows);
			}
			plan.IsEmailDeleteAlreadyApplied=appliedLevels.Contains(EmailMessageDeleteGrant.LEVEL.ToString(CultureInfo.InvariantCulture));
			plan.ListUserGroups=db.Rows("SELECT UserGroupNum FROM `"+database+"`.usergroup ORDER BY UserGroupNum")
				.Select(x => Convert.ToInt64(x[0],CultureInfo.InvariantCulture)).ToList();
			if(!plan.IsEmailDeleteAlreadyApplied) {
				plan.ListEmailDeleteGrants=EmailMessageDeleteGrant.Plan(plan.ListUserGroups,listRows);
			}
			return plan;
		}
	}
}
