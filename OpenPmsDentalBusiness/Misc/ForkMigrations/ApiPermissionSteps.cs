// OpenPMS API permissions (docs/specs/openpms-api-permissions.md): the step that gives the new fork-only permissions CommContacts, WorkflowSetup
// and AnalyticsDrillDown to the user groups that hold the Open Dental permissions the API used as their stand-ins (level 2026112801 of this
// feature's range 2026112801 to 2026112809). CallRecordingListen gets no upgrade grant. No schema change: grouppermission rows only.
// Licensed under the GNU General Public License, version 2 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace OpenPmsDentalBusiness.ForkMigrations.FeatureSteps {
	///<summary>OpenPMS API permissions: the upgrade grants of the four permissions the owner added on 2026-11-29. Plan works out the grouppermission
	///rows to insert without writing; the step (ApiPermissionGrantStep) inserts them, and AdoptionValidation's migration-preview and adopt's row
	///check (ApiPermissionGrantPlan) use Plan too, so the three never disagree.</summary>
	public static class ApiPermissionGrants {
		///<summary>One upgrade grant: the permission given, and the permissions of which a user group must hold at least one row to get it.</summary>
		public class Rule {
			public readonly EnumPermType PermType;
			public readonly EnumPermType[] ArraySourcePermTypes;

			public Rule(EnumPermType permType,params EnumPermType[] arraySourcePermTypes) {
				PermType=permType;
				ArraySourcePermTypes=arraySourcePermTypes;
			}
		}

		///<summary>The upgrade grants, in the order they are inserted: CommContacts to the groups with CommlogCreate or CommlogEdit, WorkflowSetup to
		///the groups with EServicesSetup, AnalyticsDrillDown to the groups with UserQuery. CallRecordingListen has no rule: an administrator grants it
		///deliberately.</summary>
		public static readonly Rule[] ArrayRules={
			new Rule(EnumPermType.CommContacts,EnumPermType.CommlogCreate,EnumPermType.CommlogEdit),
			new Rule(EnumPermType.WorkflowSetup,EnumPermType.EServicesSetup),
			new Rule(EnumPermType.AnalyticsDrillDown,EnumPermType.UserQuery),
		};

		///<summary>The permissions granted, in the order of ArrayRules.</summary>
		public static readonly EnumPermType[] ArrayPermTypes=ArrayRules.Select(x => x.PermType).ToArray();

		///<summary>One grouppermission row to insert: FKey 0, NewerDate 0001-01-01, NewerDays 0, as the other grant steps write theirs.</summary>
		public class Grant {
			public long UserGroupNum;
			public EnumPermType PermType;
		}

		///<summary>The rows to insert, given every grouppermission row of the database as (UserGroupNum, PermType): for each rule in order, each user
		///group, in UserGroupNum order, that has a row of one of the rule's source permissions (whatever that row's FKey or date limits) and no row of
		///the rule's permission. Nothing for any other group, and nothing when every such group has it already.</summary>
		public static List<Grant> Plan(List<(long UserGroupNum,int PermType)> listRows) {
			List<Grant> listGrants=new List<Grant>();
			HashSet<(long,int)> setExisting=new HashSet<(long,int)>(listRows.Select(x => (x.UserGroupNum,x.PermType)));
			foreach(Rule rule in ArrayRules) {
				HashSet<int> setSources=new HashSet<int>(rule.ArraySourcePermTypes.Select(x => (int)x));
				List<long> listUserGroupNums=listRows.Where(x => setSources.Contains(x.PermType)).Select(x => x.UserGroupNum).Distinct().OrderBy(x => x)
					.ToList();
				foreach(long userGroupNum in listUserGroupNums) {
					if(setExisting.Contains((userGroupNum,(int)rule.PermType))) {
						continue;
					}
					listGrants.Add(new Grant { UserGroupNum=userGroupNum,PermType=rule.PermType });
				}
			}
			return listGrants;
		}

		///<summary>The user groups that hold a source permission of the rule of permType, in UserGroupNum order (for messages).</summary>
		public static List<long> GetSourceGroups(List<(long UserGroupNum,int PermType)> listRows,EnumPermType permType) {
			Rule rule=ArrayRules.First(x => x.PermType==permType);
			HashSet<int> setSources=new HashSet<int>(rule.ArraySourcePermTypes.Select(x => (int)x));
			return listRows.Where(x => setSources.Contains(x.PermType)).Select(x => x.UserGroupNum).Distinct().OrderBy(x => x).ToList();
		}

		///<summary>Every grouppermission row of the connected database as (UserGroupNum, PermType), read straight from the table (not the cache).
		///</summary>
		public static List<(long UserGroupNum,int PermType)> ReadRows() {
			DataTable table=DataCore.GetTable("SELECT UserGroupNum,PermType FROM grouppermission");
			return table.Select().Select(x => (PIn.Long(x[0].ToString()),PIn.Int(x[1].ToString()))).ToList();
		}

		///<summary>The log line of one permission's grants, as the step logs it: "Granted CommContacts to 2 user group(s) with CommlogCreate or
		///CommlogEdit".</summary>
		public static string Describe(EnumPermType permType,int count) {
			Rule rule=ArrayRules.First(x => x.PermType==permType);
			return "Granted "+permType+" to "+count+" user group(s) with "+string.Join(" or ",rule.ArraySourcePermTypes.Select(x => x.ToString()));
		}

		///<summary>Inserts the planned rows into the connected database. Returns one log line per permission granted (Describe); none when no row was
		///missing.</summary>
		public static List<string> Run() {
			List<Grant> listGrants=Plan(ReadRows());
			foreach(Grant grant in listGrants) {
				DataCore.NonQ("INSERT INTO grouppermission (NewerDate,NewerDays,UserGroupNum,PermType,FKey) VALUES('0001-01-01',0,"
					+POut.Long(grant.UserGroupNum)+","+POut.Int((int)grant.PermType)+",0)");
			}
			return ArrayPermTypes.Select(x => (permType:x,count:listGrants.Count(y => y.PermType==x)))
				.Where(x => x.count>0)
				.Select(x => Describe(x.permType,x.count))
				.ToList();
		}
	}

	///<summary>OpenPMS API permissions: gives CommContacts, WorkflowSetup and AnalyticsDrillDown to the user groups that hold their stand-ins
	///(ApiPermissionGrants), inserting only the rows that are missing and changing nothing else. Once per database: the runner runs it once, and a
	///forced rerun (RunAll) of a database whose ForkMigrationsApplied already holds this level skips it, so a grant an administrator removed since is
	///not given back. On the same rows a second run inserts nothing.</summary>
	[ForkMigration(2026112801,"OpenPMS API permissions: grant Communication Contacts, Workflow Setup and Analytics Drill Down to the groups with their stand-ins")]
	public class ApiPermissionGrantStep:ForkMigrationStep {
		public override void Apply(ForkMigrationContext context) {
			if(ForkMigrationRunner.GetAppliedLevels().Contains(Level)) {
				return;
			}
			foreach(string change in ApiPermissionGrants.Run()) {
				context.Log(change);
			}
		}
	}
}
