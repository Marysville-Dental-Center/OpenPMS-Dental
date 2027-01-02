// The log of sharing images with patients: what failed and the record's number. Never a name or a patient's words, nor a server's text, which may quote them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Globalization;
using CodeBase;

namespace OpenPmsDental.ImageShares {
	internal static class ShareLog {
		public static void Write(string what,Exception exception,long num) {
			Logger.WriteLine(what+" (#"+num.ToString(CultureInfo.InvariantCulture)+"): "+exception.GetType().Name,"ImageShares");
		}
	}
}
