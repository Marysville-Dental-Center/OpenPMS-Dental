// FORK-ROWS (docs/specs/fork-rows.md, sections 2 and 4) without a database: each permission's grants go to one table by ForkEnums.IsForkOnly,
// Sync splits its lists by that rule, none of the program's permissions takes a date limit (forkgrouppermission keeps the columns, but they stay
// 0), and the release table's part types map one to one onto the documentmisc types of the rows step 2026121242 copies.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.ForkMigrations;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace FORKROWSTests {
	[TestClass]
	public class RoutingTests {
		[TestMethod]
		public void EveryPermission_HasOneTable_ByIsForkOnly() {
			List<EnumPermType> listPermTypes=Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Distinct().ToList();
			Assert.IsTrue(listPermTypes.Count(x => ForkEnums.IsForkOnly(x))>=10,"The program has its own permissions.");
			foreach(EnumPermType permType in listPermTypes) {
				bool isFork=(int)permType>=ForkEnums.FIRST_VALUE;
				Assert.AreEqual(isFork,ForkEnums.IsForkOnly(permType),permType.ToString());
				Assert.AreEqual(isFork,GroupPermissions.IsInForkTable(permType),permType.ToString());
				Assert.AreEqual(isFork ? "forkgrouppermission" : "grouppermission",GroupPermissions.GetTableName(permType),permType.ToString());
			}
			Assert.AreEqual(ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION,GroupPermissions.TABLE_FORK_GROUP_PERMISSION);
			Assert.AreEqual("grouppermission",GroupPermissions.GetTableName(EnumPermType.SecurityAdmin));
			Assert.AreEqual("forkgrouppermission",GroupPermissions.GetTableName(EnumPermType.InventoryAdjust));
		}

		///<summary>No permission of the program's own takes a date limit, so a grant in forkgrouppermission always has NewerDate 0001-01-01 and
		///NewerDays 0, as the grant steps write them; the columns are kept so a grant reads the same from either table.</summary>
		[TestMethod]
		public void NoPermissionOfTheProgram_TakesDates() {
			foreach(EnumPermType permType in Enum.GetValues(typeof(EnumPermType)).Cast<EnumPermType>().Where(x => ForkEnums.IsForkOnly(x))) {
				Assert.IsFalse(GroupPermissions.PermTakesDates(permType),permType.ToString());
			}
		}

		[TestMethod]
		public void SplitByTable_KeepsTheOrderOfEachKind() {
			List<GroupPermission> listGroupPermissions=new List<GroupPermission> {
				new GroupPermission { GroupPermNum=1,UserGroupNum=7,PermType=EnumPermType.AppointmentEdit },
				new GroupPermission { GroupPermNum=2,UserGroupNum=7,PermType=EnumPermType.MaintenanceSetup },
				new GroupPermission { GroupPermNum=3,UserGroupNum=8,PermType=EnumPermType.Setup },
				new GroupPermission { GroupPermNum=4,UserGroupNum=8,PermType=EnumPermType.InventoryAdjust },
			};
			GroupPermissions.SplitByTable(listGroupPermissions,out List<GroupPermission> listOd,out List<GroupPermission> listFork);
			CollectionAssert.AreEqual(new long[] { 1,3 },listOd.Select(x => x.GroupPermNum).ToArray());
			CollectionAssert.AreEqual(new long[] { 2,4 },listFork.Select(x => x.GroupPermNum).ToArray());
			GroupPermissions.SplitByTable(new List<GroupPermission>(),out listOd,out listFork);
			Assert.AreEqual(0,listOd.Count+listFork.Count);
		}

		[TestMethod]
		public void ForkGroupPermission_CarriesEveryColumn_BothWays() {
			GroupPermission groupPermission=new GroupPermission { GroupPermNum=41,NewerDate=new DateTime(2026,1,2),NewerDays=0,UserGroupNum=9,
				PermType=EnumPermType.CommContacts,FKey=5 };
			ForkGroupPermission forkGroupPermission=ForkGroupPermission.FromGroupPermission(groupPermission);
			Assert.AreEqual(41,forkGroupPermission.ForkGroupPermNum);
			Assert.AreEqual(new DateTime(2026,1,2),forkGroupPermission.NewerDate);
			Assert.AreEqual(9,forkGroupPermission.UserGroupNum);
			Assert.AreEqual(EnumPermType.CommContacts,forkGroupPermission.PermType);
			Assert.AreEqual(5,forkGroupPermission.FKey);
			GroupPermission groupPermissionBack=forkGroupPermission.ToGroupPermission();
			Assert.AreEqual(groupPermission.GroupPermNum,groupPermissionBack.GroupPermNum);
			Assert.AreEqual(groupPermission.NewerDate,groupPermissionBack.NewerDate);
			Assert.AreEqual(groupPermission.NewerDays,groupPermissionBack.NewerDays);
			Assert.AreEqual(groupPermission.UserGroupNum,groupPermissionBack.UserGroupNum);
			Assert.AreEqual(groupPermission.PermType,groupPermissionBack.PermType);
			Assert.AreEqual(groupPermission.FKey,groupPermissionBack.FKey);
			ForkGroupPermission forkGroupPermissionCopy=forkGroupPermission.Copy();
			Assert.AreNotSame(forkGroupPermission,forkGroupPermissionCopy);
			Assert.AreEqual(forkGroupPermission.FKey,forkGroupPermissionCopy.FKey);
		}

		[TestMethod]
		public void ReleasePartTypes_MapOneToOne_OntoTheDocumentMiscTypes() {
			//4 and 5 (UPDATE-SVC: the manifest's signature and the release key) are never in documentmisc.
			CollectionAssert.AreEqual(new[] { 0,1,2,3,4,5 },Enum.GetValues(typeof(ForkReleasePartType)).Cast<int>().ToArray());
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.ProgramManifestSignature));
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.ReleaseKey));
			Assert.AreEqual(DocumentMiscType.ForkReleaseManifest,ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.ProgramManifest));
			Assert.AreEqual(DocumentMiscType.ForkReleaseSegment,ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.ProgramSegment));
			Assert.AreEqual(DocumentMiscType.ForkRuntimeManifest,ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.RuntimeManifest));
			Assert.AreEqual(DocumentMiscType.ForkRuntimeSegment,ForkReleaseParts.GetDocumentMiscType(ForkReleasePartType.RuntimeSegment));
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ForkReleaseParts.GetDocumentMiscType((ForkReleasePartType)9));
			Assert.AreEqual(ForkReleasePartType.ProgramManifest,ForkReleaseParts.GetManifestType(isRuntime:false));
			Assert.AreEqual(ForkReleasePartType.RuntimeManifest,ForkReleaseParts.GetManifestType(isRuntime:true));
			Assert.AreEqual(ForkReleasePartType.ProgramSegment,ForkReleaseParts.GetSegmentType(isRuntime:false));
			Assert.AreEqual(ForkReleasePartType.RuntimeSegment,ForkReleaseParts.GetSegmentType(isRuntime:true));
			Assert.IsFalse(ForkReleaseParts.IsRuntime(ForkReleasePartType.ProgramSegment));
			Assert.IsTrue(ForkReleaseParts.IsRuntime(ForkReleasePartType.RuntimeManifest));
		}

		///<summary>Step 2026121242 copies each documentmisc type into the part type ForkReleaseParts maps it to, the runtime part first and each
		///manifest after its segments, as the program publishes.</summary>
		[TestMethod]
		public void ReleaseStep_CopiesEachTypeIntoItsPartType_InPublishOrder() {
			string sql=File.ReadAllText(ForkRowsDb.FindRepoFile(Path.Combine("db","migrations",ForkReleaseTables.SQL_FILE_NAME)));
			List<(int partType,int docMiscType)> listCopies=Regex.Matches(sql,@"SELECT (\d),FileName,DateCreated,RawBase64 FROM documentmisc WHERE DocMiscType=(\d+) ")
				.Cast<Match>().Select(x => (int.Parse(x.Groups[1].Value),int.Parse(x.Groups[2].Value))).ToList();
			CollectionAssert.AreEqual(new[] { 3,2,1,0 },listCopies.Select(x => x.partType).ToArray(),"Runtime segments, runtime manifest, program segments, program manifest.");
			foreach((int partType,int docMiscType) in listCopies) {
				Assert.AreEqual((int)ForkReleaseParts.GetDocumentMiscType((ForkReleasePartType)partType),docMiscType);
			}
		}
	}
}
