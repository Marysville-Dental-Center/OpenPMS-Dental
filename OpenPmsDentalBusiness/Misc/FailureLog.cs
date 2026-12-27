// What could not be read, saved or done where nobody can be told, or beside the message that tells it (SILENT-READS; docs/port-notes/SILENT-READS.md): the program's log, folder Failures.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public static class FailureLog {
		private const string LOG_FOLDER="Failures";

		///<summary>text: what was not done, with IDs only. Of the exception its kind and place, never its message: a database's can quote values. Never throws.</summary>
		public static void Write(string text,Exception? ex=null) {
			try {
				Logger.WriteLine(text+(ex==null ? "" : " ("+ex.GetType().Name+(ex.TargetSite==null ? "" : ", "+ex.TargetSite.Name)+")"),LOG_FOLDER);
			}
			catch(Exception exLog) when(exLog is System.IO.IOException || exLog is UnauthorizedAccessException) {
				exLog.DoNothing();//nowhere left to say it
			}
		}
	}
}
