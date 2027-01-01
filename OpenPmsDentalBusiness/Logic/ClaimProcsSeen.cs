// CLAIMS-MOVE (docs/specs/claims-move-program.md, "Somebody else changed the claim, and the payment is refused"): the times of the claim's
// procedures (SecDateTEdit) as Edit Claim shows them. The OpenPMS API compares them when it refuses a payment, and says when somebody else
// changed a row; what the window wrote itself must not count as that.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>Keeps SecDateTEdit of the rows a window shows as the window knows it: as read, or as its own last write left it.</summary>
	public static class ClaimProcsSeen {
		///<summary>The columns of a row, without what is only the program's.</summary>
		private static readonly FieldInfo[] _arrayColumns=typeof(ClaimProc).GetFields(BindingFlags.Public|BindingFlags.Instance)
			.Where(x => x.GetCustomAttribute<CrudColumnAttribute>()?.IsNotDbColumn!=true).ToArray();

		///<summary>A write of the window's own that may change the claim's rows: funcRead reads them before and after it, funcWrite makes it and says whether it was done. A row that it changed gets
		///its new time in listShown, with the values that the write left: with the new time alone, a value from before the write would pass for the one that is stored, and the next save would write it back. A row that somebody else had changed before keeps the time the window read. Where the window cannot tell whose change it was (the write was refused or got no
		///answer, and the row is another now, or there are other rows now), the time is DateTime.MinValue: none is sent. claimRowsKnown: takes the same, for the save of the claim. funcIsReadLater, asked after a write that was done: true when the window closes
		///with it; the rows are then not read again, and actionReadLater gets what reads them, for a window that stays open after all.</summary>
		public static bool OwnWrite(IEnumerable<ClaimProc> listShown,Func<List<ClaimProc>> funcRead,Func<bool> funcWrite,Func<bool>? funcIsReadLater=null,Action<Action>? actionReadLater=null,
			ClaimRowsKnown? claimRowsKnown=null)
		{
			List<ClaimProc> listClaimProcsShown=listShown.ToList();
			Dictionary<long,DateTime> dictBefore=GetTimes(funcRead());
			void Take(bool isDone) {
				List<ClaimProc> listAfter=funcRead();
				Dictionary<long,DateTime> dictAfter=GetTimes(listAfter);
				if(isDone) {
					claimRowsKnown?.TakeOwnWrite(dictBefore,dictAfter);
				}
				if(TakeAfter(listClaimProcsShown,dictBefore,listAfter,dictAfter,isDone) && claimRowsKnown!=null) {
					claimRowsKnown.IsShownOlder=true;
				}
			}
			bool isWritten;
			try {
				isWritten=funcWrite();
			}
			catch {
				listClaimProcsShown.ForEach(x => x.SecDateTEdit=DateTime.MinValue);
				throw;
			}
			if(isWritten && actionReadLater!=null && funcIsReadLater?.Invoke()==true) {
				actionReadLater(() => Take(isDone:true));
				return true;
			}
			Take(isWritten);
			return isWritten;
		}

		///<summary>True when a row got another value than it was shown with.</summary>
		private static bool TakeAfter(List<ClaimProc> listClaimProcsShown,Dictionary<long,DateTime> dictBefore,List<ClaimProc> listAfter,Dictionary<long,DateTime> dictAfter,bool isWritten) {
			if(dictBefore.Count!=dictAfter.Count || dictBefore.Keys.Any(x => !dictAfter.ContainsKey(x))) {
				listClaimProcsShown.ForEach(x => x.SecDateTEdit=DateTime.MinValue);
				return false;
			}
			bool isOther=false;
			foreach(ClaimProc claimProc in listClaimProcsShown) {
				if(!dictBefore.TryGetValue(claimProc.ClaimProcNum,out DateTime dateTimeBefore) || claimProc.SecDateTEdit!=dateTimeBefore) {
					continue;//somebody else deleted or changed it before this write
				}
				DateTime dateTimeAfter=dictAfter[claimProc.ClaimProcNum];
				if(dateTimeAfter==dateTimeBefore) {
					continue;
				}
				if(!isWritten) {
					claimProc.SecDateTEdit=DateTime.MinValue;
					continue;
				}
				ClaimProc claimProcAfter=listAfter.First(x => x.ClaimProcNum==claimProc.ClaimProcNum);
				foreach(FieldInfo fieldInfo in _arrayColumns) {
					object? value=fieldInfo.GetValue(claimProcAfter);
					isOther|=fieldInfo.Name!=nameof(ClaimProc.SecDateTEdit) && !Equals(value,fieldInfo.GetValue(claimProc));
					fieldInfo.SetValue(claimProc,value);
				}
			}
			return isOther;
		}

		internal static Dictionary<long,DateTime> GetTimes(IEnumerable<ClaimProc> listClaimProcs) {
			return listClaimProcs.GroupBy(x => x.ClaimProcNum).ToDictionary(x => x.Key,x => x.First().SecDateTEdit);
		}
	}

	///<summary>The claim's rows, with their times, as Edit Claim read them last or as its own writes left them. Its save must not go when the stored ones are others: it would write what the window shows over
	///them, such as Mark All Received over a payment that arrived meanwhile.</summary>
	public sealed class ClaimRowsKnown {
		private Dictionary<long,DateTime> _dictTimes=new Dictionary<long,DateTime>();

		///<summary>The last save was not sent, or was refused, because the rows or the claim are not as they were read. The window reads them again.</summary>
		public bool IsSaveRefused { get; set; }

		///<summary>A write of the window's own left other values in its rows than are drawn. The window draws them again when it stays open.</summary>
		public bool IsShownOlder { get; set; }

		///<summary>listClaimProcs: every row of the claim, as the window has just read them.</summary>
		public void Read(IEnumerable<ClaimProc> listClaimProcs) {
			_dictTimes=ClaimProcsSeen.GetTimes(listClaimProcs);
		}

		///<summary>After a write of the window's own: a row that was as known before it is known as the write left it, new or gone too. One that somebody else had changed before stays unknown.</summary>
		internal void TakeOwnWrite(Dictionary<long,DateTime> dictBefore,Dictionary<long,DateTime> dictAfter) {
			foreach(long claimProcNum in _dictTimes.Keys.Union(dictBefore.Keys).Union(dictAfter.Keys).ToList()) {
				if(Get(_dictTimes,claimProcNum)!=Get(dictBefore,claimProcNum)) {
					continue;
				}
				if(dictAfter.TryGetValue(claimProcNum,out DateTime dateTimeAfter)) {
					_dictTimes[claimProcNum]=dateTimeAfter;
				}
				else {
					_dictTimes.Remove(claimProcNum);
				}
			}
		}

		public bool IsChanged(IEnumerable<ClaimProc> listClaimProcsNow) {
			Dictionary<long,DateTime> dictNow=ClaimProcsSeen.GetTimes(listClaimProcsNow);
			return dictNow.Count!=_dictTimes.Count || dictNow.Any(x => Get(_dictTimes,x.Key)!=x.Value);
		}

		///<summary>Whether one of these rows is not stored as the window read it last.</summary>
		public bool IsChanged(IEnumerable<ClaimProc> listClaimProcsNow,IEnumerable<long> listClaimProcNums) {
			Dictionary<long,DateTime> dictNow=ClaimProcsSeen.GetTimes(listClaimProcsNow);
			return listClaimProcNums.Any(x => Get(dictNow,x)!=Get(_dictTimes,x));
		}

		///<summary>Whether there is a payment that the window has not read.</summary>
		public bool HasNewPayment(IEnumerable<ClaimProc> listClaimProcsNow) {
			return listClaimProcsNow.Any(x => x.InsPayAmt!=0 && !_dictTimes.ContainsKey(x.ClaimProcNum));
		}

		///<summary>Null: not a row that the window read.</summary>
		public DateTime? GetTime(long claimProcNum) {
			return Get(_dictTimes,claimProcNum);
		}

		private static DateTime? Get(Dictionary<long,DateTime> dictTimes,long claimProcNum) {
			return dictTimes.TryGetValue(claimProcNum,out DateTime dateTime) ? dateTime : (DateTime?)null;
		}
	}
}
