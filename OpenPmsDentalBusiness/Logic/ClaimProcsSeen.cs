// CLAIMS-MOVE (docs/specs/claims-move-program.md, "Somebody else changed the claim, and the payment is refused"): the times of the claim's
// procedures (SecDateTEdit) as Edit Claim shows them. The OpenPMS API compares them when it refuses a payment, and says when somebody else
// changed a row; what the window wrote itself must not count as that.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>Keeps SecDateTEdit of the rows a window shows as the window knows it: as read, or as its own last write left it.</summary>
	public static class ClaimProcsSeen {
		///<summary>A write of the window's own that may change the claim's rows: funcRead reads them before and after it, funcWrite makes it and says whether it was done. A row that it changed gets
		///its new time in listShown. A row that somebody else had changed before keeps the time the window read. Where the window cannot tell whose change it was (the write was refused or got no
		///answer, and the row is another now, or there are other rows now), the time is DateTime.MinValue: none is sent. funcIsReadLater, asked after a write that was done: true when the window closes
		///with it; the rows are then not read again, and actionReadLater gets what reads them, for a window that stays open after all.</summary>
		public static bool OwnWrite(IEnumerable<ClaimProc> listShown,Func<List<ClaimProc>> funcRead,Func<bool> funcWrite,Func<bool>? funcIsReadLater=null,Action<Action>? actionReadLater=null) {
			List<ClaimProc> listClaimProcsShown=listShown.ToList();
			Dictionary<long,DateTime> dictBefore=GetTimes(funcRead());
			bool isWritten;
			try {
				isWritten=funcWrite();
			}
			catch {
				listClaimProcsShown.ForEach(x => x.SecDateTEdit=DateTime.MinValue);
				throw;
			}
			if(isWritten && actionReadLater!=null && funcIsReadLater?.Invoke()==true) {
				actionReadLater(() => TakeAfter(listClaimProcsShown,dictBefore,GetTimes(funcRead()),isWritten:true));
				return true;
			}
			TakeAfter(listClaimProcsShown,dictBefore,GetTimes(funcRead()),isWritten);
			return isWritten;
		}

		private static void TakeAfter(List<ClaimProc> listClaimProcsShown,Dictionary<long,DateTime> dictBefore,Dictionary<long,DateTime> dictAfter,bool isWritten) {
			if(dictBefore.Count!=dictAfter.Count || dictBefore.Keys.Any(x => !dictAfter.ContainsKey(x))) {
				listClaimProcsShown.ForEach(x => x.SecDateTEdit=DateTime.MinValue);
				return;
			}
			foreach(ClaimProc claimProc in listClaimProcsShown) {
				if(!dictBefore.TryGetValue(claimProc.ClaimProcNum,out DateTime dateTimeBefore) || claimProc.SecDateTEdit!=dateTimeBefore) {
					continue;//somebody else deleted or changed it before this write
				}
				DateTime dateTimeAfter=dictAfter[claimProc.ClaimProcNum];
				if(dateTimeAfter!=dateTimeBefore) {
					claimProc.SecDateTEdit=isWritten ? dateTimeAfter : DateTime.MinValue;
				}
			}
		}

		private static Dictionary<long,DateTime> GetTimes(List<ClaimProc> listClaimProcs) {
			return listClaimProcs.GroupBy(x => x.ClaimProcNum).ToDictionary(x => x.Key,x => x.First().SecDateTEdit);
		}
	}
}
