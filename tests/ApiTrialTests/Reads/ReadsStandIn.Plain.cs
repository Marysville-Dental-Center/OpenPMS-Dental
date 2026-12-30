// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain reads of the stand-in: a row by its key, a patient's family, and the patients' list, which has no deleted ones and hides what the user may not see.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Data;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		private static readonly object _lockPreferences=new object();

		///<summary>Null for another operation.</summary>
		private JsonObject? AnswerPlain(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			FillPreferences(mySqlConnection);
			return FakeDatabaseRows.Answer(mySqlConnection,path,dictQuery,x => HasRight(mySqlConnection,x));
		}

		///<summary>A new Procedure asks for a preference, and the stand-in runs in the process of the test, which is connected to no database.</summary>
		private static void FillPreferences(MySqlConnection mySqlConnection) {
			lock(_lockPreferences) {
				if(!Prefs.DictIsNull()) {
					return;
				}
				using MySqlCommand mySqlCommand=new MySqlCommand("SELECT * FROM preference",mySqlConnection);
				using MySqlDataAdapter mySqlDataAdapter=new MySqlDataAdapter(mySqlCommand);
				using DataTable table=new DataTable("Pref");
				mySqlDataAdapter.Fill(table);
				Prefs.FillCacheFromTable(table);
			}
		}
	}
}
