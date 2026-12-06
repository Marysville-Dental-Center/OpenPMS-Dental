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
	///already has a row of that permission; CallRecordingListen goes to no group. The rows are planned by the step's own rule
	///(ApiPermissionGrants.Plan) on the database's grouppermission rows; no step before it adds or removes a row of those source permissions. A
	///database whose ForkMigrationsApplied already holds the step's level gets nothing (the step runs once). migration-preview prints the plan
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

			///<summary>The number of planned rows of one permission.</summary>
			public int CountFor(EnumPermType permType) {
				return ListGrants.Count(x => x.PermType==permType);
			}

			///<summary>What migration-preview prints for the step.</summary>
			public List<string> Lines() {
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
				listLines.Add(step+" adds "+ListGrants.Count+" grouppermission row(s) (FKey 0, no date limit): "+string.Join("; ",listParts)
					+"; CallRecordingListen to no group. The adoption log says "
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
			plan.IsAlreadyApplied=HeadlessAdoption.ReadState(db,database).GetAppliedLevels().Contains(StepLevel.ToString(CultureInfo.InvariantCulture));
			List<(long UserGroupNum,int PermType)> listRows=db.Rows("SELECT UserGroupNum,PermType FROM `"+database+"`.grouppermission")
				.Select(x => (Convert.ToInt64(x[0],CultureInfo.InvariantCulture),Convert.ToInt32(x[1],CultureInfo.InvariantCulture))).ToList();
			foreach(EnumPermType permType in ApiPermissionGrants.ArrayPermTypes) {
				plan.DictSourceGroups[permType]=ApiPermissionGrants.GetSourceGroups(listRows,permType);
			}
			if(!plan.IsAlreadyApplied) {
				plan.ListGrants=ApiPermissionGrants.Plan(listRows);
			}
			return plan;
		}
	}
}
