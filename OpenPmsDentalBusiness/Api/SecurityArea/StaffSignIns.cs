// SIGNIN-1 (docs/specs/windows-accounts-window.md): when staff signed in last, from the sessions that the OpenPMS API keeps (listAuthSessions), for Windows Accounts.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.SecurityArea {
	public static class StaffSignIns {
		///<summary>By UserNum, only of those of whom the service has a session. For somebody with Security Admin, and for a background thread: two small questions for each user, as the service answers the newest
		///session first. Throws ApiException.</summary>
		public static Dictionary<long,DateTime> GetLast(IEnumerable<long> enumerableUserNums) {
			Dictionary<long,DateTime> dictLast=new Dictionary<long,DateTime>();
			foreach(long userNum in enumerableUserNums.Where(x => x>0).Distinct()) {
				List<AuthSession> listSessions=new[] { "Active","Ended" }.SelectMany(x => Read(userNum,x)).ToList();
				if(listSessions.Count>0) {
					dictLast[userNum]=PracticeClock.FromApi(listSessions.Max(x => x.DateTimeStart));
				}
			}
			return dictLast;
		}

		private static List<AuthSession> Read(long userNum,string state) {
			return SetupListCalls.Send<AuthSessionList>(new ApiCall(ApiOperations.ListAuthSessions) { Query=new[] {
				KeyValuePair.Create("UserNum",userNum.ToString(CultureInfo.InvariantCulture)),KeyValuePair.Create("Kind","Staff"),KeyValuePair.Create("State",state),KeyValuePair.Create("Limit","1") } }).Value!.Items;
		}
	}
}
