// API-PERMS: the four fork-only permissions of the OpenPMS API's features (owner decision of 2026-11-29, docs/specs/openpms-api-permissions.md):
// their numbers, range and wording, where the security tree shows them, and the upgrade grant rule of fork migration step 2026112801 on
// synthetic rows. No database; the tree is checked in its source (a WinForms control).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace RegistryTests {
	[TestClass]
	public class ApiPermissionTests {
		private static readonly EnumPermType[] _arrayApiPerms={ EnumPermType.CommContacts,EnumPermType.CallRecordingListen,EnumPermType.WorkflowSetup,
			EnumPermType.AnalyticsDrillDown,EnumPermType.SpeechDictate,EnumPermType.PredeterminationDecide,EnumPermType.PatientServicesSetup,
			EnumPermType.EmailMessageDelete,EnumPermType.ImageShare };

		[TestMethod]
		public void Values_AreStable_InTheOpenPmsApiRange() {
			//Released numbers: a change here is a change of a stored value.
			Assert.AreEqual(10200,(int)EnumPermType.CommContacts);
			Assert.AreEqual(10201,(int)EnumPermType.CallRecordingListen);
			Assert.AreEqual(10202,(int)EnumPermType.WorkflowSetup);
			Assert.AreEqual(10203,(int)EnumPermType.AnalyticsDrillDown);
			Assert.AreEqual(10204,(int)EnumPermType.SpeechDictate);//SCRIBE-1
			Assert.AreEqual(10205,(int)EnumPermType.PredeterminationDecide);//PREDET-2
			Assert.AreEqual(10206,(int)EnumPermType.PatientServicesSetup);
			Assert.AreEqual(10207,(int)EnumPermType.EmailMessageDelete);
			Assert.AreEqual(10208,(int)EnumPermType.ImageShare);
			ForkEnumRange range=ForkEnums.ListRanges.Single(x => x.Feature==ForkEnums.FEATURE_OPENPMS_API && !x.IsTinyInt);//CH-API added its tinyint range
			Assert.IsFalse(range.IsTinyInt);
			Assert.AreEqual(10200,range.First);
			Assert.AreEqual(10249,range.Last);
			foreach(EnumPermType permType in _arrayApiPerms) {
				Assert.IsTrue(ForkEnums.IsForkOnly(permType),permType.ToString());
				Assert.IsTrue(range.Contains((int)permType),permType+" is in 10200-10249.");
				Assert.AreEqual(ForkEnums.FEATURE_OPENPMS_API,ForkEnums.GetFeature(permType));
				Assert.IsTrue((int)permType<=short.MaxValue,"grouppermission.PermType and securitylog.PermType are smallint(6).");
				Assert.AreEqual(1,Enum.GetNames(typeof(EnumPermType)).Count(x => Convert.ToInt32(Enum.Parse(typeof(EnumPermType),x))==(int)permType),
					"No other name shares "+(int)permType+".");
			}
			string text=File.ReadAllText(TestPaths.GetRepoFile("docs","port-notes","FORK-ENUMS.md"));
			StringAssert.Contains(text,"| 10200-10249 | OpenPMS API ");
		}

		[TestMethod]
		public void Permissions_AreGrantable_InTheAuditTrailFilter_WithoutDates() {
			Assert.AreEqual("Communication Contacts, Notes and Inbox",EnumPermType.CommContacts.GetDescription());
			Assert.AreEqual("Listen to Call Recordings",EnumPermType.CallRecordingListen.GetDescription());
			Assert.AreEqual("Workflow Setup",EnumPermType.WorkflowSetup.GetDescription());
			Assert.AreEqual("Analytics Drill Down",EnumPermType.AnalyticsDrillDown.GetDescription());
			Assert.AreEqual("Dictate",EnumPermType.SpeechDictate.GetDescription());
			Assert.AreEqual("Patient Services Setup",EnumPermType.PatientServicesSetup.GetDescription());
			Assert.AreEqual("Predetermination Decision",EnumPermType.PredeterminationDecide.GetDescription());
			Assert.AreEqual("Email Delete",EnumPermType.EmailMessageDelete.GetDescription());
			Assert.AreEqual("Share Images With Patients",EnumPermType.ImageShare.GetDescription());
			foreach(EnumPermType permType in _arrayApiPerms) {
				Assert.IsFalse(GroupPermissions.IsReserved(permType),permType+" is not HQ-only: Set All grants it and the tree shows it.");
				Assert.IsTrue(GroupPermissions.HasAuditTrail(permType),permType+" is not audit-trail-only and belongs in the audit trail filter.");
				Assert.IsFalse(GroupPermissions.PermTakesDates(permType),permType+" takes no date limit.");
				Assert.IsFalse(GroupPermissions.DoesPermissionTreatZeroFKeyAsAll(permType),permType+" has no FKey.");
			}
		}

		#region Security tree
		private static string GetFillTreeSource() {
			string source=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDental","User Controls","UserControlSecurityTree.cs"));
			int start=source.IndexOf("public void FillTreePermissionsInitial()");
			int end=source.IndexOf("public void FillTreePerm()");
			Assert.IsTrue(start>0 && end>start,"FillTreePermissionsInitial not found.");
			return source.Substring(start,end-start);
		}

		private static string GetRegion(string source,string regionName) {
			int start=source.IndexOf("#region "+regionName);
			Assert.IsTrue(start>=0,"Region '"+regionName+"' not found.");
			int end=source.IndexOf("#endregion",start);
			return source.Substring(start,end-start);
		}

		[TestMethod]
		public void SecurityTree_ShowsEachOnce_BesideItsArea() {
			string source=GetFillTreeSource();
			List<string> listOrder=Regex.Matches(source,@"SetNode\(EnumPermType\.(\w+)\)").Cast<Match>().Select(x => x.Groups[1].Value).ToList();
			foreach(EnumPermType permType in _arrayApiPerms) {
				Assert.AreEqual(1,listOrder.Count(x => x==permType.ToString()),permType+" must appear exactly once in the tree.");
			}
			//Main Toolbar: contacts right after Commlog Edit, recordings as its child, right after it.
			AssertFollows(listOrder,EnumPermType.CommlogEdit,EnumPermType.CommContacts);
			AssertFollows(listOrder,EnumPermType.CommContacts,EnumPermType.CallRecordingListen);
			string toolbar=GetRegion(source,"Main Toolbar");
			StringAssert.Contains(toolbar,"node2=SetNode(EnumPermType.CommContacts);\r\n\t\t\t\tnode.Nodes.Add(node2);".Replace("\r\n",NewLineOf(source)));
			StringAssert.Contains(toolbar,"node3=SetNode(EnumPermType.CallRecordingListen);\r\n\t\t\t\t\tnode2.Nodes.Add(node3);".Replace("\r\n",NewLineOf(source)),
				"Recordings sit under the contacts node.");
			//Main Toolbar: deleting an e-mail right after Email Send, beside it: neither needs the other.
			AssertFollows(listOrder,EnumPermType.EmailSend,EnumPermType.EmailMessageDelete);
			StringAssert.Contains(toolbar,"node2=SetNode(EnumPermType.EmailMessageDelete);\r\n\t\t\t\tnode.Nodes.Add(node2);".Replace("\r\n",NewLineOf(source)));
			//Main Menu > Workflow. That of Open Dental's hosted services is not shown: nothing asks for it.
			AssertFollows(listOrder,EnumPermType.Zoom,EnumPermType.WorkflowSetup);
			StringAssert.Contains(GetRegion(source,"Workflow"),"EnumPermType.WorkflowSetup");
			Assert.IsFalse(listOrder.Contains(EnumPermType.EServicesSetup.ToString()));
			//Main Menu > Reports: the drill-down right after User Query Admin.
			AssertFollows(listOrder,EnumPermType.UserQueryAdmin,EnumPermType.AnalyticsDrillDown);
			StringAssert.Contains(GetRegion(source,"Reports"),"EnumPermType.AnalyticsDrillDown");
			//Main Menu > Setup: patient services between Dental School's last and Schedules, a child of Setup.
			AssertFollows(listOrder,EnumPermType.AdminDentalEvaluations,EnumPermType.PatientServicesSetup);
			AssertFollows(listOrder,EnumPermType.PatientServicesSetup,EnumPermType.Schedules);
			//Treatment Plan module: the predetermination decision after Treatment Plan Sign, a child of the module (PREDET-2).
			AssertFollows(listOrder,EnumPermType.TreatPlanSign,EnumPermType.PredeterminationDecide);
			StringAssert.Contains(GetRegion(source,"Treat Plan Module"),"node2=SetNode(EnumPermType.PredeterminationDecide);");
			//Chart module: dictation after the procedure permissions, a child of the module (SCRIBE-1).
			AssertFollows(listOrder,EnumPermType.ProcCompleteEditMisc,EnumPermType.SpeechDictate);
			StringAssert.Contains(GetRegion(source,"Chart Module"),"node2=SetNode(EnumPermType.SpeechDictate);");
			//Imaging module: sharing with the patient, the last of the module's.
			AssertFollows(listOrder,EnumPermType.ImageAdjustPresets,EnumPermType.ImageShare);
			StringAssert.Contains(GetRegion(source,"Imaging Module"),"node2=SetNode(EnumPermType.ImageShare);");
			StringAssert.Contains(source,"node3=SetNode(EnumPermType.PatientServicesSetup);\r\n\t\t\t\t\tnode2.Nodes.Add(node3);".Replace("\r\n",NewLineOf(source)));
		}

		private static string NewLineOf(string source) {
			return source.Contains("\r\n") ? "\r\n" : "\n";
		}

		private static void AssertFollows(List<string> listOrder,EnumPermType permTypeBefore,EnumPermType permTypeAfter) {
			int idx=listOrder.IndexOf(permTypeBefore.ToString());
			Assert.IsTrue(idx>=0 && idx+1<listOrder.Count,permTypeBefore+" not found in the tree.");
			Assert.AreEqual(permTypeAfter.ToString(),listOrder[idx+1],permTypeAfter+" should come right after "+permTypeBefore+".");
		}
		#endregion Security tree

		#region Upgrade grants
		[TestMethod]
		public void GrantRules_AreTheProposedMapping_AndNeverGrantRecordings() {
			CollectionAssert.AreEqual(new[] { EnumPermType.CommContacts,EnumPermType.WorkflowSetup,EnumPermType.AnalyticsDrillDown },
				ApiPermissionGrants.ArrayPermTypes);
			CollectionAssert.AreEqual(new[] { EnumPermType.CommlogCreate,EnumPermType.CommlogEdit },
				ApiPermissionGrants.ArrayRules.Single(x => x.PermType==EnumPermType.CommContacts).ArraySourcePermTypes);
			CollectionAssert.AreEqual(new[] { EnumPermType.EServicesSetup },
				ApiPermissionGrants.ArrayRules.Single(x => x.PermType==EnumPermType.WorkflowSetup).ArraySourcePermTypes);
			CollectionAssert.AreEqual(new[] { EnumPermType.UserQuery },
				ApiPermissionGrants.ArrayRules.Single(x => x.PermType==EnumPermType.AnalyticsDrillDown).ArraySourcePermTypes);
			Assert.IsFalse(ApiPermissionGrants.ArrayPermTypes.Contains(EnumPermType.SpeechDictate),"SCRIBE-1: no upgrade grant; the administrator grants it.");
			Assert.IsFalse(ApiPermissionGrants.ArrayPermTypes.Contains(EnumPermType.ImageShare),"Nobody can show images to patients by the update; the administrator grants it.");
			Assert.IsFalse(ApiPermissionGrants.ArrayPermTypes.Contains(EnumPermType.CallRecordingListen),
				"Recordings are not granted by their stand-in: step 2026120520 gives them to the Security Admin groups.");
			Assert.AreEqual(193,(int)EnumPermType.CommlogCreate);
			Assert.AreEqual(43,(int)EnumPermType.CommlogEdit);
			Assert.AreEqual(91,(int)EnumPermType.EServicesSetup);
			Assert.AreEqual(19,(int)EnumPermType.UserQuery);
		}

		[TestMethod]
		public void GrantPlan_GivesEachGroupWhatItsStandInsCall_Once() {
			List<(long UserGroupNum,int PermType)> listRows=new List<(long,int)> {
				(30,(int)EnumPermType.CommlogCreate),
				(30,(int)EnumPermType.CommlogEdit),//both stand-ins: still one grant
				(30,(int)EnumPermType.UserQuery),
				(40,(int)EnumPermType.CommlogEdit),
				(40,(int)EnumPermType.CommContacts),//has it already
				(50,(int)EnumPermType.EServicesSetup),
				(50,(int)EnumPermType.ChanSpy),//the API's old stand-in of recordings: no grant
				(60,(int)EnumPermType.SecurityAdmin),
				(60,(int)EnumPermType.Setup),
				(20,(int)EnumPermType.UserQuery),
				(20,(int)EnumPermType.UserQuery),
			};
			List<ApiPermissionGrants.Grant> listGrants=ApiPermissionGrants.Plan(listRows);
			CollectionAssert.AreEqual(new[] { "30:CommContacts","50:WorkflowSetup","20:AnalyticsDrillDown","30:AnalyticsDrillDown" },
				listGrants.Select(x => x.UserGroupNum+":"+x.PermType).ToArray(),"Rule order, then UserGroupNum order; nothing for group 40's contacts or for 60.");
			Assert.IsFalse(listGrants.Any(x => x.PermType==EnumPermType.CallRecordingListen));
			listRows.AddRange(listGrants.Select(x => (x.UserGroupNum,(int)x.PermType)));
			Assert.AreEqual(0,ApiPermissionGrants.Plan(listRows).Count,"A second plan on the granted rows is empty.");
			Assert.AreEqual(0,ApiPermissionGrants.Plan(new List<(long,int)>()).Count);
			CollectionAssert.AreEqual(new long[] { 30,40 },ApiPermissionGrants.GetSourceGroups(listRows,EnumPermType.CommContacts));
			Assert.AreEqual("Granted CommContacts to 2 user group(s) with CommlogCreate or CommlogEdit",ApiPermissionGrants.Describe(EnumPermType.CommContacts,2));
			Assert.AreEqual("Granted WorkflowSetup to 1 user group(s) with EServicesSetup",ApiPermissionGrants.Describe(EnumPermType.WorkflowSetup,1));
			Assert.AreEqual("Granted AnalyticsDrillDown to 3 user group(s) with UserQuery",ApiPermissionGrants.Describe(EnumPermType.AnalyticsDrillDown,3));
		}

		[TestMethod]
		public void GrantStep_HasItsDatedLevel_AndIsDocumented() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=listSteps.OfType<SqlForkMigrationStep>().Single(x => x.Level==ApiPermissionGrants.LEVEL);
			Assert.AreEqual(2026112801,step.Level);
			Assert.AreEqual("2026112801_api_permission_grants.sql",step.FileName,"A SQL step since SQL-3.");
			Assert.AreEqual(1,listSteps.Count(x => x.Level==2026112801),"No C# step keeps the level.");
			ForkMigrationRunner.ValidateStep(step);
			Assert.AreEqual(0,listSteps.Count(x => x.Level>2026112801 && x.Level<=2026112809),"2026112802 to 2026112809 are kept for this feature.");
			string readme=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md"));
			StringAssert.Contains(readme,"| 2026112801 | `db/migrations/2026112801_api_permission_grants.sql`");
			string spec=File.ReadAllText(TestPaths.GetRepoFile("docs","specs","openpms-api-permissions.md"));
			StringAssert.Contains(spec,"Step **2026112801**");
		}

		///<summary>Owner, 2026-12-05: the Admin group gets Listen to Call Recordings by default. Step 2026120520 gives it to every user group with
		///Security Admin that has no row of it, once, FKey 0 and no date limit; nothing to the other groups, also not to a group with ChanSpy.</summary>
		[TestMethod]
		public void ListenGrant_GoesToEachSecurityAdminGroup_Once() {
			Assert.AreEqual(EnumPermType.CallRecordingListen,CallRecordingListenGrant.PERM_TYPE);
			Assert.AreEqual(EnumPermType.SecurityAdmin,CallRecordingListenGrant.SOURCE_PERM_TYPE);
			Assert.AreEqual(24,(int)EnumPermType.SecurityAdmin);
			List<(long UserGroupNum,int PermType)> listRows=new List<(long,int)> {
				(70,(int)EnumPermType.SecurityAdmin),
				(70,(int)EnumPermType.SecurityAdmin),//two rows: still one grant
				(10,(int)EnumPermType.SecurityAdmin),
				(10,(int)EnumPermType.Setup),
				(40,(int)EnumPermType.SecurityAdmin),
				(40,(int)EnumPermType.CallRecordingListen),//has it already
				(50,(int)EnumPermType.ChanSpy),//the API's old stand-in of recordings: no grant
				(60,(int)EnumPermType.CommlogEdit),
			};
			List<ApiPermissionGrants.Grant> listGrants=CallRecordingListenGrant.Plan(listRows);
			CollectionAssert.AreEqual(new[] { "10:CallRecordingListen","70:CallRecordingListen" },
				listGrants.Select(x => x.UserGroupNum+":"+x.PermType).ToArray(),"UserGroupNum order; nothing for group 40, which has it, or 50 and 60.");
			CollectionAssert.AreEqual(new long[] { 10,40,70 },CallRecordingListenGrant.GetSourceGroups(listRows));
			listRows.AddRange(listGrants.Select(x => (x.UserGroupNum,(int)x.PermType)));
			Assert.AreEqual(0,CallRecordingListenGrant.Plan(listRows).Count,"A second plan on the granted rows is empty.");
			Assert.AreEqual(0,CallRecordingListenGrant.Plan(new List<(long,int)>()).Count);
			Assert.AreEqual("Granted CallRecordingListen to 2 user group(s) with SecurityAdmin",CallRecordingListenGrant.Describe(2));
		}

		[TestMethod]
		public void ListenGrantStep_HasItsDatedLevel_AndIsDocumented() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=listSteps.OfType<SqlForkMigrationStep>().Single(x => x.Level==CallRecordingListenGrant.LEVEL);
			Assert.AreEqual(2026120520,step.Level);
			Assert.AreEqual("2026120520_call_recording_listen_admin.sql",step.FileName);
			Assert.AreEqual("Listen to Call Recordings for the user groups with Security Admin",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			Assert.AreEqual(1,listSteps.Count(x => x.Level==2026120520));
			CollectionAssert.AreEqual(new[] { CallRecordingListenGrant.Describe(3) },
				step.ListLogFormats.Select(x => x.Replace(SqlForkMigrationStep.LOG_ROWS_PLACEHOLDER,"3")).ToList());
			string readme=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md"));
			StringAssert.Contains(readme,"| 2026120520 | `db/migrations/2026120520_call_recording_listen_admin.sql`");
			string spec=File.ReadAllText(TestPaths.GetRepoFile("docs","specs","openpms-api-permissions.md"));
			StringAssert.Contains(spec,"Step **2026120520**");
		}

		///<summary>Owner, 2026-12-07: Patient Services Setup goes to the groups that hold Setup. Step 2026120701 gives it to every user group with
		///Setup that has no row of it, once, FKey 0 and no date limit; nothing to the other groups, also not to a group with eServices Setup only.</summary>
		[TestMethod]
		public void PatientServicesGrant_GoesToEachSetupGroup_Once() {
			Assert.AreEqual(EnumPermType.PatientServicesSetup,PatientServicesSetupGrant.PERM_TYPE);
			Assert.AreEqual(EnumPermType.Setup,PatientServicesSetupGrant.SOURCE_PERM_TYPE);
			Assert.AreEqual(8,(int)EnumPermType.Setup);
			List<(long UserGroupNum,int PermType)> listRows=new List<(long,int)> {
				(70,(int)EnumPermType.Setup),
				(70,(int)EnumPermType.Setup),//two rows: still one grant
				(10,(int)EnumPermType.Setup),
				(10,(int)EnumPermType.SecurityAdmin),
				(40,(int)EnumPermType.Setup),
				(40,(int)EnumPermType.PatientServicesSetup),//has it already
				(50,(int)EnumPermType.EServicesSetup),//Open Dental's eServices: no grant
				(60,(int)EnumPermType.SecurityAdmin),
			};
			List<ApiPermissionGrants.Grant> listGrants=PatientServicesSetupGrant.Plan(listRows);
			CollectionAssert.AreEqual(new[] { "10:PatientServicesSetup","70:PatientServicesSetup" },
				listGrants.Select(x => x.UserGroupNum+":"+x.PermType).ToArray(),"UserGroupNum order; nothing for group 40, which has it, or 50 and 60.");
			CollectionAssert.AreEqual(new long[] { 10,40,70 },PatientServicesSetupGrant.GetSourceGroups(listRows));
			listRows.AddRange(listGrants.Select(x => (x.UserGroupNum,(int)x.PermType)));
			Assert.AreEqual(0,PatientServicesSetupGrant.Plan(listRows).Count,"A second plan on the granted rows is empty.");
			Assert.AreEqual(0,PatientServicesSetupGrant.Plan(new List<(long,int)>()).Count);
			Assert.AreEqual("Granted PatientServicesSetup to 2 user group(s) with Setup",PatientServicesSetupGrant.Describe(2));
			Assert.IsFalse(ApiPermissionGrants.ArrayPermTypes.Contains(EnumPermType.PatientServicesSetup),"Step 2026112801 does not grant it.");
		}

		[TestMethod]
		public void PatientServicesGrantStep_HasItsDatedLevel_AndIsDocumented() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=listSteps.OfType<SqlForkMigrationStep>().Single(x => x.Level==PatientServicesSetupGrant.LEVEL);
			Assert.AreEqual(2026120701,step.Level);
			Assert.AreEqual("2026120701_patient_services_setup.sql",step.FileName);
			Assert.AreEqual("Patient Services Setup for the user groups with Setup",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			Assert.AreEqual(1,listSteps.Count(x => x.Level==2026120701));
			CollectionAssert.AreEqual(new[] { PatientServicesSetupGrant.Describe(3) },
				step.ListLogFormats.Select(x => x.Replace(SqlForkMigrationStep.LOG_ROWS_PLACEHOLDER,"3")).ToList());
			string readme=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md"));
			StringAssert.Contains(readme,"| 2026120701 | `db/migrations/2026120701_patient_services_setup.sql`");
			string spec=File.ReadAllText(TestPaths.GetRepoFile("docs","specs","openpms-api-permissions.md"));
			StringAssert.Contains(spec,"Step **2026120701**");
		}

		///<summary>Owner, 2026-12-27: deleting an e-mail asks a permission of its own, and nobody loses it with the update: step 2026122701 gives it to
		///every user group that has no row of it, once, FKey 0 and no date limit.</summary>
		[TestMethod]
		public void EmailDeleteGrant_GoesToEveryGroup_Once() {
			Assert.AreEqual(EnumPermType.EmailMessageDelete,EmailMessageDeleteGrant.PERM_TYPE);
			List<(long UserGroupNum,int PermType)> listRows=new List<(long,int)> {
				(10,(int)EnumPermType.CommContacts),
				(40,(int)EnumPermType.EmailMessageDelete),//has it already
				(90,(int)EnumPermType.EmailMessageDelete),//a group that is gone
			};
			List<long> listUserGroupNums=new List<long> { 70,10,40,50 };
			List<ApiPermissionGrants.Grant> listGrants=EmailMessageDeleteGrant.Plan(listUserGroupNums,listRows);
			CollectionAssert.AreEqual(new[] { "10:EmailMessageDelete","50:EmailMessageDelete","70:EmailMessageDelete" },
				listGrants.Select(x => x.UserGroupNum+":"+x.PermType).ToArray(),"UserGroupNum order, also a group without any permission; nothing for 40.");
			listRows.AddRange(listGrants.Select(x => (x.UserGroupNum,(int)x.PermType)));
			Assert.AreEqual(0,EmailMessageDeleteGrant.Plan(listUserGroupNums,listRows).Count,"A second plan on the granted rows is empty.");
			Assert.AreEqual("Granted EmailMessageDelete to 2 user group(s), all that did not have it",EmailMessageDeleteGrant.Describe(2));
		}

		[TestMethod]
		public void EmailDeleteGrantStep_HasItsDatedLevel_AndIsDocumented() {
			List<ForkMigrationStep> listSteps=ForkMigrationRunner.GetSteps();
			SqlForkMigrationStep step=listSteps.OfType<SqlForkMigrationStep>().Single(x => x.Level==EmailMessageDeleteGrant.LEVEL);
			Assert.AreEqual(2026122701,step.Level);
			Assert.AreEqual("2026122701_email_message_delete.sql",step.FileName);
			Assert.AreEqual("Email Delete for every user group",step.Name);
			ForkMigrationRunner.ValidateStep(step);
			Assert.AreEqual(1,listSteps.Count(x => x.Level==2026122701));
			CollectionAssert.AreEqual(new[] { EmailMessageDeleteGrant.Describe(3) },
				step.ListLogFormats.Select(x => x.Replace(SqlForkMigrationStep.LOG_ROWS_PLACEHOLDER,"3")).ToList());
			string readme=File.ReadAllText(TestPaths.GetRepoFile("OpenPmsDentalBusiness","Misc","ForkMigrations","README.md"));
			StringAssert.Contains(readme,"| 2026122701 | `db/migrations/2026122701_email_message_delete.sql`");
			string spec=File.ReadAllText(TestPaths.GetRepoFile("docs","specs","openpms-api-permissions.md"));
			StringAssert.Contains(spec,"Step **2026122701**");
		}
		#endregion Upgrade grants
	}
}
