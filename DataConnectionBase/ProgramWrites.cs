// SPEED step 2 (docs/specs/speed.md, section 3, row 2): whether this program may have changed what a module shows, so that a module loads again after a window closed
// without saving only when it has to.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Text.RegularExpressions;
using System.Threading;

namespace DataConnectionBase {
	///<summary>Counts what this program changed: commands to the database that changed rows and changing calls to the OpenPMS API, on any thread. Every program on the database has
	///one database and one count, so it is the process's own. A caller keeps Count when a window opens and compares when it closes: equal means that nothing was written.</summary>
	public static class ProgramWrites {
		private static long _count;
		///<summary>What the program writes for itself while staff only look: signals (each comes with the write it tells of), logs, and that this computer is on.</summary>
		private static readonly Regex _regexOwnNotes=new Regex(@"^\s*(INSERT\s+INTO|UPDATE|DELETE\s+FROM)\s+`?(signalod|securitylog|securityloghash|computer|activeinstance)\b",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);

		public static long Count => Interlocked.Read(ref _count);

		///<summary>Something changed, or news of another computer was lost or met before its signal: what is shown may be old.</summary>
		public static void Note() {
			Interlocked.Increment(ref _count);
		}

		///<summary>After a command to the database (DataConnection.NonQ).</summary>
		internal static void NoteCommand(string command,long rowsChanged) {
			if(rowsChanged>0 && !_regexOwnNotes.IsMatch(command)) {
				Note();
			}
		}
	}
}
