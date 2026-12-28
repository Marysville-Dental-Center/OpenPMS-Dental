// The rights of trial.allbutnamed in a run of refusals (docs/specs/api-trial.md, 4.11): those of the administrator without the ones that the operation asks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using System.Linq;
using MySqlConnector;
using OpenPmsDentalBusiness;

namespace ApiTrialTests {
	public static class RefusalRights {
		///<summary>Both tables of rights, with the first key of the rows made here: no row of the start has one of these.</summary>
		private static readonly (string Table,string Key,long KeyFirst)[] _arrayTables=new[] { ("grouppermission","GroupPermNum",6004000L),("forkgrouppermission","ForkGroupPermNum",6040000L) };
		private const string EVERY="*";

		public static string[] Split(string permissions) {
			return permissions.Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
		}

		///<summary>For Set. An operation that asks none is tried without any.</summary>
		public static string AllBut(string permissions) {
			return permissions=="" ? "" : EVERY+permissions;
		}

		///<summary>By the names that the specification has.</summary>
		public static int[] GetNumbers(string permissions) {
			return Split(permissions).Select(x => Enum.TryParse(x,out EnumPermType permType) && Enum.IsDefined(typeof(EnumPermType),permType) ? (int)permType
				: throw new InvalidOperationException("The program has no right "+x+".")).ToArray();
		}

		///<summary>Gives the group of trial.nopermission, which has nobody else in it, these rights, with * before them every right but these, and with "" none. The service reads them with each request.</summary>
		public static void Set(TrialDatabaseAddress trialDatabaseAddress,string rights) {
			bool isAllBut=rights.StartsWith(EVERY,StringComparison.Ordinal);
			int[] arrayNumbers=GetNumbers(isAllBut ? rights.Substring(EVERY.Length) : rights);
			TrialGuard.CheckDatabase(trialDatabaseAddress);
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open();
			const string GROUP_OF="(SELECT MIN(a.UserGroupNum) FROM usergroupattach a INNER JOIN userod u ON u.UserNum=a.UserNum WHERE u.UserName=";
			foreach((string table,string key,long keyFirst) in _arrayTables) {
				using MySqlCommand mySqlCommand=mySqlConnection.CreateCommand();
				mySqlCommand.CommandText="DELETE FROM "+table+" WHERE UserGroupNum="+GROUP_OF+"@user)";
				mySqlCommand.Parameters.AddWithValue("@user",TrialUser.NoPermission);
				mySqlCommand.ExecuteNonQuery();
				if(arrayNumbers.Length==0) {
					continue;
				}
				mySqlCommand.CommandText="INSERT INTO "+table+" ("+key+",NewerDate,NewerDays,UserGroupNum,PermType,FKey) SELECT @first+PermType,NewerDate,NewerDays,"+GROUP_OF+"@user),PermType,FKey FROM "+table
					+" WHERE UserGroupNum="+GROUP_OF+"@administrator) AND PermType "+(isAllBut ? "NOT " : "")+"IN ("+string.Join(",",arrayNumbers.Select(x => x.ToString(CultureInfo.InvariantCulture)))+")";
				mySqlCommand.Parameters.AddWithValue("@first",keyFirst);
				mySqlCommand.Parameters.AddWithValue("@administrator",TrialUser.Administrator);
				mySqlCommand.ExecuteNonQuery();
			}
		}
	}
}
