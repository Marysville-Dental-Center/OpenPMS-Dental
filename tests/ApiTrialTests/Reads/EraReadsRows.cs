// READS-G10: the made-up rows for the ERAs and the claims that they pay (EraWindowReads, ClaimPartReads). They stand in tools/ApiTrial/read-rows.sql, so that the trial's start and the scratch databases of the tests have the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;

namespace ApiTrialTests.Reads {
	public static class EraReadsRows {
		private const string START="-- ERA-ROWS:";
		private const string END="-- ERA-ROWS-END";

		public static string GetSql() {
			string path=RepoFile.Find("tools","ApiTrial","read-rows.sql");
			string sql=File.ReadAllText(path);
			int start=sql.IndexOf(START,StringComparison.Ordinal);
			int end=sql.IndexOf(END,StringComparison.Ordinal);
			if(start<0 || end<start) {
				throw new InvalidOperationException(path+" has no lines between \""+START+"\" and \""+END+"\".");
			}
			return "\n"+sql.Substring(start,end-start);
		}
	}
}
