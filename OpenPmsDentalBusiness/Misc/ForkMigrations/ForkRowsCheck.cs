// No rows of the program's own left behind in Open Dental's tables (docs/specs/fork-rows.md, package FORK-ROWS, section 6): the check the tests
// and the adoption row check (tools/AdoptionValidation/AdoptionRowCheck.cs) share. Plain SQL, so it runs over the program's connection and over
// the adoption tools' own.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using OpenPmsDentalBusiness.ForkMigrations.FeatureSteps;

namespace OpenPmsDentalBusiness.ForkMigrations {
	///<summary>After step 2026121241: no grouppermission row holds one of the program's permissions (PermType 10000 and up, ForkEnums.FIRST_VALUE),
	///and every forkgrouppermission row does. From FORK-ROWS-2 it also holds documentmisc to no row of the release channel's types 100 to 103 (not
	///yet: during FORK-ROWS-1 the program still writes them for releases before FORK-ROWS). Not a Database Maintenance method, so it adds no
	///databasemaintenance row (section 1.3).</summary>
	public static class ForkRowsCheck {
		///<summary>Counts grouppermission rows of the program's own permissions. {0} is the database prefix ("" or "`name`.").</summary>
		public const string SQL_OD_ROWS_OF_FORK_PERMISSIONS="SELECT COUNT(*) FROM {0}grouppermission WHERE PermType>={1}";
		///<summary>Counts forkgrouppermission rows of Open Dental's permissions.</summary>
		public const string SQL_FORK_ROWS_OF_OD_PERMISSIONS="SELECT COUNT(*) FROM {0}forkgrouppermission WHERE PermType<{1}";

		///<summary>The problems found, each a sentence that names the table and the row count, never a value; empty when the database is clean.
		///funcCount runs one SELECT COUNT(*) and returns its number; database, when not empty, qualifies every table (a safe identifier the caller
		///checked), else the connection's database is read. A database without forkgrouppermission is a problem: step 2026121241 creates it.</summary>
		public static List<string> GetProblems(Func<string,long> funcCount,string database="") {
			List<string> listProblems=new List<string>();
			string prefix=string.IsNullOrEmpty(database) ? "" : "`"+database+"`.";
			string schema=string.IsNullOrEmpty(database) ? "DATABASE()" : "'"+database+"'";
			string first=ForkEnums.FIRST_VALUE.ToString(CultureInfo.InvariantCulture);
			long countOd=funcCount(string.Format(CultureInfo.InvariantCulture,SQL_OD_ROWS_OF_FORK_PERMISSIONS,prefix,first));
			if(countOd>0) {
				listProblems.Add(countOd+" grouppermission row(s) grant one of the program's own permissions (PermType "+first+" and up); they belong in "
					+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+" (step "+ForkPermissionTables.LEVEL+" moves them).");
			}
			long countTable=funcCount("SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA="+schema+" AND TABLE_NAME='"
				+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+"'");
			if(countTable==0) {
				listProblems.Add("The table "+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+" is missing (step "+ForkPermissionTables.LEVEL+" creates it).");
				return listProblems;
			}
			long countFork=funcCount(string.Format(CultureInfo.InvariantCulture,SQL_FORK_ROWS_OF_OD_PERMISSIONS,prefix,first));
			if(countFork>0) {
				listProblems.Add(countFork+" "+ForkPermissionTables.TABLE_FORK_GROUP_PERMISSION+" row(s) grant a permission that is kept in grouppermission (PermType "
					+"below "+first+"); only the program's own are kept there.");
			}
			return listProblems;
		}

		///<summary>GetProblems over the program's connection (the current database).</summary>
		public static List<string> GetProblems() {
			Meth.NoCheckMiddleTierRole();
			return GetProblems(command => PIn.Long(Db.GetCount(command)));
		}
	}
}
