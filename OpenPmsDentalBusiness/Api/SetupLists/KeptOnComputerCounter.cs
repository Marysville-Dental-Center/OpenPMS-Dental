// KEPT-HERE (docs/port-notes/MA-ROUTE-LEDGER.md and MA-ROUTE-ACCT.md): what this computer keeps for the OpenPMS API, which does not have it yet: answers of a card company and punches of the time clock. The
// computer's heartbeat says how many there are, so that the API can tell somebody when they stay here: whoever could send them may never sign in on this computer again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>The members CardAnswersKept, ClockPunchesKept and KeptBy of recordComputerHeartbeat. Each Windows account has its own in its profile, which no other can read, and the server counts by computer and account: 0 closes
	///only this account's alert. Said only to a server that lists KeptOnComputer on /computers: another one refuses the whole heartbeat.</summary>
	public sealed class KeptOnComputerCounter {
		private const string CARD_ANSWERS="CardAnswersKept";
		private const string CLOCK_PUNCHES="ClockPunchesKept";
		private const string KEPT_BY="KeptBy";
		private const int KEPT_BY_MAX=255;
		private readonly Func<string> _funcGetAccount;
		private readonly List<(string name,Func<List<DateTime>> funcGetTimes)> _listKinds;
		private readonly object _lock=new object();
		///<summary>The kinds of which the server knows that there are none. Not at the start: the program may have stopped before it said so.</summary>
		private readonly HashSet<string> _hashSetNoneTold=new HashSet<string>(StringComparer.Ordinal);
		private HashSet<string> _hashSetNoneNow=new HashSet<string>(StringComparer.Ordinal);
		///<summary>As the server's capabilities said when somebody was signed in last. While nobody is, they are not known.</summary>
		private bool _isServed;

		///<summary>The functions give the time of each that is kept, and the Windows account; they are for the tests.</summary>
		public KeptOnComputerCounter(Func<List<DateTime>>? funcGetCardAnswers=null,Func<List<DateTime>>? funcGetPunches=null,Func<string>? funcGetAccount=null) {
			_funcGetAccount=funcGetAccount??GetAccount;
			_listKinds=new List<(string,Func<List<DateTime>>)> {
				(CARD_ANSWERS,funcGetCardAnswers??(() => CardResultsKept.GetTimesKept())),
				(CLOCK_PUNCHES,funcGetPunches??(() => Punches.ForThisComputer().GetTimesKept())),
			};
		}

		///<summary>The Windows account that this program runs under, as staff know it: EXAMPLE\frontdesk. As Windows itself has it, not as somebody typed it at the sign-in: the server would take another spelling
		///for another account.</summary>
		private static string GetAccount() {
			return Environment.UserDomainName+"\\"+Environment.UserName;
		}

		///<summary>The members for this heartbeat. Count 0 says once that there are none any more; then the member is left out, which says nothing. Never throws.</summary>
		public Dictionary<string,JsonNode> Make(SystemCapabilities? systemCapabilities) {
			Dictionary<string,JsonNode> dictMembers=new Dictionary<string,JsonNode>();
			lock(_lock) {
				_hashSetNoneNow.Clear();
				if(systemCapabilities!=null) {
					_isServed=ApiRouting.IsFeatureServed(systemCapabilities,"/computers","KeptOnComputer");
				}
				if(!_isServed) {
					return dictMembers;
				}
				foreach((string name,Func<List<DateTime>> funcGetTimes) in _listKinds) {
					List<DateTime> listTimes;
					try {
						listTimes=funcGetTimes();
					}
					catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
						ApiLog.Write("KEPT-HERE: "+name+" could not be counted: "+ex.GetType().Name);
						continue;//nothing is said of them
					}
					if(listTimes.Count==0) {
						_hashSetNoneNow.Add(name);
						if(!_hashSetNoneTold.Contains(name)) {
							dictMembers.Add(name,new JsonObject { ["Count"]=0 });
						}
						continue;
					}
					_hashSetNoneTold.Remove(name);
					JsonObject jsonObject=new JsonObject { ["Count"]=listTimes.Count };
					//Files of the first builds have no time.
					if(listTimes.Where(x => x.Year>1880).OrderBy(x => x).Select(x => PracticeClock.ToApiOrByThisComputer(x)).FirstOrDefault() is DateTimeOffset dateTimeOldest) {
						jsonObject["Oldest"]=dateTimeOldest;
					}
					dictMembers.Add(name,jsonObject);
				}
				if(dictMembers.Count>0) {
					dictMembers.Add(KEPT_BY,JsonValue.Create(ApiTransport.CleanText(_funcGetAccount(),KEPT_BY_MAX))!);
				}
			}
			return dictMembers;
		}

		///<summary>The heartbeat was answered.</summary>
		public void Answered() {
			lock(_lock) {
				_hashSetNoneTold.UnionWith(_hashSetNoneNow);
			}
		}
	}
}
