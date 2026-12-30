// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain reads of the stand-in: a row by its key, a patient's family, and the patients' list, which has no deleted ones and hides what the user may not see.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		///<summary>Null for another operation.</summary>
		private JsonObject? AnswerPlain(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			return FakeDatabaseRows.Answer(mySqlConnection,path,dictQuery,x => HasRight(mySqlConnection,x));
		}
	}
}
