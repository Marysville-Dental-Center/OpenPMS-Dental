// The paid amounts of an ERA that cannot be read (X835.ListNotRead, SVC03 and CLP04): what they are worth when the claim's own amount can be read, and else whether staff entered them
// (docs/port-notes/B-ERA.md, "A paid amount that can't be read"). The OpenPMS API decides the same way, by the table of cases in tests/BERATests/EraAmountMissingTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	public static class EraPaidNotRead {
		///<summary>True when nothing of the ERA says what the lines that cannot be read paid, or what a claim without lines did. Then only a row that staff entered settles it.</summary>
		public static bool IsUnknown(List<Hx835_Claim> listLoops) {
			return listLoops.Any(x => x.InsPaidNotRead!="") && (listLoops.All(x => x.ListProcs.Count==0) || listLoops.Any(x => x.ListProcs.Any(y => y.InsPaidNotRead!="")));
		}

		///<summary>What the lines whose amount cannot be read paid together: the claim's payment without the lines that can be read, never below 0. 0 when it is unknown.</summary>
		public static decimal GetWorth(List<Hx835_Claim> listLoops) {
			List<Hx835_Proc> listProcs=listLoops.SelectMany(x => x.ListProcs).ToList();
			if(listLoops.Any(x => x.InsPaidNotRead!="") || !listProcs.Any(x => x.InsPaidNotRead!="")) {
				return 0;
			}
			return Math.Max(0,listLoops.Sum(x => x.InsPaid)-listProcs.Sum(x => x.InsPaid));
		}

		///<summary>For IsUnknown: true when staff entered each amount that cannot be read, whatever they entered, 0 too. By a received row of the line's procedure, one for each line, or by a total row on the claim with
		///money in it: the payment window also makes one for a deductible, an allowed amount or a write-off alone, and staff empty it, so that 0.00 there says nothing of these lines.
		///listRowsClaim, eraRowsSplitOff: with the rows that wait. funcIsEntered: received, and entered from this ERA claim or by hand. listRowsTaken: the rows of those procedures, whose money is not
		///for the other lines. A total row is for all of them.</summary>
		public static bool AreEntered(List<Hx835_Claim> listLoops,List<Hx835_ShortClaimProc> listRowsClaim,Func<EraRowsSplitOff> funcGetRowsSplitOff,Func<Hx835_ShortClaimProc,bool> funcIsEntered,
			out List<Hx835_ShortClaimProc> listRowsTaken)
		{
			listRowsTaken=new List<Hx835_ShortClaimProc>();
			List<Hx835_Proc> listProcs=listLoops.SelectMany(x => x.ListProcs).ToList();
			if(listProcs.Count==0) {
				return listRowsClaim.Any(funcIsEntered);
			}
			bool hasTotalOnClaim=listRowsClaim.Any(x => x.ProcNum==0 && x.InsPayAmt>0 && funcIsEntered(x));
			EraRowsSplitOff eraRowsSplitOff=funcGetRowsSplitOff();
			List<Hx835_ShortClaimProc> listRowsNumbered=listRowsClaim.Concat(eraRowsSplitOff.ListNamed).ToList();
			List<Hx835_ShortClaimProc> listRowsAlike=listRowsClaim.Concat(eraRowsSplitOff.ListAlike).ToList();
			List<Hx835_ShortClaimProc> listRowsEntered=listRowsNumbered.Concat(eraRowsSplitOff.ListAlike).Where(funcIsEntered).GroupBy(x => x.ClaimProcNum).Select(x => x.First()).ToList();
			HashSet<long> hashSetProcNumsUsed=EraLinesWithoutRow.GetProcNumsNamed(listLoops);
			List<Hx835_ShortClaimProc> listTotalsSplitOff=listRowsEntered.FindAll(x => x.ProcNum==0 && !listRowsClaim.Any(y => y.ClaimProcNum==x.ClaimProcNum));
			bool IsEntered(Hx835_ShortClaimProc rowOfProc) {
				return listRowsEntered.Any(x => x.ProcNum==rowOfProc.ProcNum) || listTotalsSplitOff.Any(x => x.ClaimNum==rowOfProc.ClaimNum);//Staff entered the claim that was split off itself, 0 too.
			}
			List<long> listProcNumsTaken=new List<long>();
			int countWithoutProc=0;
			//A line that can be read takes its procedure first: of two procedures alike with one row, the other line is the one that waits.
			foreach(Hx835_Proc hx835_Proc in listProcs.OrderBy(x => listRowsNumbered.Any(y => y.ProcNum!=0 && y.ProcNum==x.ProcNum) ? 0 : 1).ThenBy(x => x.InsPaidNotRead!="" ? 1 : 0)) {
				Hx835_ShortClaimProc? row=listRowsNumbered.Find(x => x.ProcNum!=0 && x.ProcNum==hx835_Proc.ProcNum);
				if(row==null) {
					row=listRowsAlike.Where(x => x.ProcNum!=0 && x.CodeSent==hx835_Proc.ProcCodeBilled && (decimal)x.FeeBilled==hx835_Proc.ProcFee && !hashSetProcNumsUsed.Contains(x.ProcNum))
						.OrderBy(x => IsEntered(x) ? 0 : 1).FirstOrDefault();
				}
				if(row!=null) {
					hashSetProcNumsUsed.Add(row.ProcNum);
				}
				if(hx835_Proc.InsPaidNotRead=="") {
					continue;
				}
				if(row==null) {
					countWithoutProc++;
					continue;
				}
				if(!hasTotalOnClaim && !IsEntered(row)) {
					return false;
				}
				listProcNumsTaken.Add(row.ProcNum);//Also beside a total row: what is in the line's own row is its own.
			}
			//A line that fits no procedure was entered in the total row, or on a procedure that no other line is for.
			if(hasTotalOnClaim) {
				countWithoutProc=0;
			}
			List<long> listProcNumsLeft=listRowsEntered.Select(x => x.ProcNum).Where(x => x!=0 && !hashSetProcNumsUsed.Contains(x)).Distinct().ToList();
			if(listProcNumsLeft.Count<countWithoutProc) {
				return false;
			}
			listProcNumsTaken.AddRange(listProcNumsLeft.Take(countWithoutProc));
			listRowsTaken=listRowsEntered.FindAll(x => listProcNumsTaken.Contains(x.ProcNum));
			return true;
		}
	}
}
