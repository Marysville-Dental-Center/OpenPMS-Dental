// ANS-ACCESS (docs/port-notes/ANS-ACCESS.md): the database server's clock as a TimeProvider, for a rule that must not depend on the clock of the computer it runs on.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness {
	///<summary>GetLocalNow is the server's own date and time (NOW()); its zone is not known here, so it is given as UTC.</summary>
	public sealed class DatabaseTime:TimeProvider {
		public static readonly DatabaseTime Instance=new DatabaseTime();

		private DatabaseTime() {
		}

		public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;

		public override DateTimeOffset GetUtcNow() {
			return new DateTimeOffset(DateTime.SpecifyKind(MiscData.GetNowDateTime(),DateTimeKind.Unspecified),TimeSpan.Zero);
		}
	}
}
