// READS-G10: whether this process may have written to the database since it was last asked, by the statements it sent. Asking the database itself (CHECKSUM TABLE over all tables) takes a tenth of a second after every read.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;

namespace ApiTrialTests.Reads {
	///<summary>In doubt it may have: for a statement without its text, one that names a word of writing anywhere (REPLACE() too), and one that is not through yet.</summary>
	public sealed class StatementWatch {
		private static readonly Regex _regexReading=new Regex(@"^\s*(SELECT|SHOW|CHECKSUM)\b",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private static readonly Regex _regexWriting=new Regex(@"\b(INSERT|UPDATE|DELETE|REPLACE|INTO|CREATE|DROP|ALTER|TRUNCATE|RENAME|CALL|EXECUTE|LOAD|DO|SET|OPTIMIZE|REPAIR)\b",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private int _countRunning;
		private int _countWrites;

		public static bool IsReading(string? statement) {
			return statement!=null && _regexReading.IsMatch(statement) && !_regexWriting.IsMatch(statement);
		}

		///<summary>What the driver says of a statement that is through (the name of the tag depends on its settings).</summary>
		public static string? GetText(Activity activity) {
			return (activity.GetTagItem("db.query.text")??activity.GetTagItem("db.statement")) as string;
		}

		public void Start() {
			Interlocked.Increment(ref _countRunning);
		}

		public void Stop(string? statement) {
			if(!IsReading(statement)) {
				Interlocked.Increment(ref _countWrites);//first: from here on it is not running any more
			}
			Interlocked.Decrement(ref _countRunning);
		}

		///<summary>Since this was last asked.</summary>
		public bool TakeMayHaveWritten() {
			bool isRunning=Volatile.Read(ref _countRunning)>0;//first: one that ends meanwhile is counted below
			return Interlocked.Exchange(ref _countWrites,0)>0 || isRunning;
		}
	}
}
