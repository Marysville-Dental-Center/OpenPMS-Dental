// Initial or Replacement of a claim's crowns, bridges and dentures (docs/specs/claim-prosthesis-choice.md; owner, 2026-12-11: "can we converge
// to electric claim only? it's the same prodcure. paper or electric is just the mechanism of how it's sent"). The procedure's own choice
// (procedurelog.Prosthesis, DateOriginalProsth, IsDateProsthEst) is the only record; the claim's value (Edit Claim's Crown, Bridge, or Denture,
// the paper claim form) is worked out from the claim's procedures here, and choosing it in Edit Claim writes the procedures. A claim made
// before this, whose own box says Initial or Replacement while a prosthesis procedure on it has no choice, keeps counting its box for that
// procedure until it is saved. No window or database here: the callers pass the procedures and a code lookup.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>The claim's Initial or Replacement as worked out from its procedures.</summary>
	public sealed class ClaimProsthesisValue {
		///<summary>"N" no prosthesis procedure on the claim, "I" every one initial, "R" any replacement, "" one not chosen yet.</summary>
		public string Code="";
		///<summary>For "R": the replacements' original date, the earliest when there are several; MinValue when none is entered.</summary>
		public DateTime DatePrior=DateTime.MinValue;
		///<summary>True when the claim holds a prosthesis procedure (Edit Claim offers Initial and Replacement, not No).</summary>
		public bool HasProsthesis;
	}

	public static class ClaimProsthesis {
		public const string CODE_NO="N";
		public const string CODE_INITIAL="I";
		public const string CODE_REPLACEMENT="R";

		///<summary>The claim's procedures (each once, payments skipped) from its claimprocs and the patient's procedures.</summary>
		public static List<Procedure> GetProcsOnClaim(IEnumerable<ClaimProc> listClaimProcsForClaim,IEnumerable<Procedure> listProceduresForPat) {
			HashSet<long> hashSetProcNums=new HashSet<long>(listClaimProcsForClaim.Where(x => x.ProcNum!=0).Select(x => x.ProcNum));
			return listProceduresForPat.Where(x => hashSetProcNums.Contains(x.ProcNum)).GroupBy(x => x.ProcNum).Select(x => x.First()).ToList();
		}

		///<summary>The claim's value worked out from its procedures. A prosthesis procedure with no choice of its own takes the claim's own
		///Initial or Replacement (a claim made before this; claim may be null).</summary>
		public static ClaimProsthesisValue GetValue(Claim? claim,IEnumerable<Procedure> listProcsOnClaim,Func<long,ProcedureCode> funcGetCode) {
			List<Procedure> listProsth=listProcsOnClaim.Where(x => IsProsth(x,funcGetCode)).Select(x => ForClaim(x,claim)).ToList();
			ClaimProsthesisValue claimProsthesisValue=new ClaimProsthesisValue { HasProsthesis=listProsth.Count>0 };
			if(listProsth.Count==0) {
				claimProsthesisValue.Code=CODE_NO;
				return claimProsthesisValue;
			}
			List<Procedure> listReplacements=listProsth.Where(x => x.Prosthesis==CODE_REPLACEMENT).ToList();
			if(listReplacements.Count>0) {
				claimProsthesisValue.Code=CODE_REPLACEMENT;
				List<DateTime> listDates=listReplacements.Select(x => x.DateOriginalProsth).Where(x => x.Year>1880).ToList();
				claimProsthesisValue.DatePrior=listDates.Count==0 ? DateTime.MinValue : listDates.Min();
				return claimProsthesisValue;
			}
			claimProsthesisValue.Code=listProsth.All(x => x.Prosthesis==CODE_INITIAL) ? CODE_INITIAL : "";
			return claimProsthesisValue;
		}

		///<summary>The procedure as the claim sends it: a prosthesis procedure with no choice of its own takes the claim's own Initial or
		///Replacement (and, for a replacement with no original date, the claim's prior date), on a copy; otherwise the procedure itself. The
		///procedure passed in is never changed.</summary>
		public static Procedure ForClaim(Procedure procedure,Claim? claim) {
			if(claim==null || procedure.Prosthesis!="" || (claim.IsProsthesis!=CODE_INITIAL && claim.IsProsthesis!=CODE_REPLACEMENT)) {
				return procedure;
			}
			Procedure procedureCopy=procedure.Copy();
			procedureCopy.Prosthesis=claim.IsProsthesis;
			if(claim.IsProsthesis==CODE_REPLACEMENT && procedureCopy.DateOriginalProsth.Year<1880) {
				procedureCopy.DateOriginalProsth=claim.PriorDate;
				procedureCopy.IsDateProsthEst=false;
			}
			return procedureCopy;
		}

		///<summary>ForClaim for a procedure whose code is a prosthesis; any other procedure is returned as it is.</summary>
		public static Procedure ForClaim(Procedure procedure,ProcedureCode procedureCode,Claim? claim) {
			return procedureCode.IsProsth ? ForClaim(procedure,claim) : procedure;
		}

		///<summary>The procedures Edit Claim's choice changes: every prosthesis procedure on the claim set to code ("I" or "R") and, for "R",
		///datePrior (MinValue leaves a procedure's own date). Returns (the changed copy, the procedure as it was) for each that changes.
		///isBlankOnly: only the procedures with no choice of their own (a claim made before this, saved without a new choice).</summary>
		public static List<(Procedure procedureNew,Procedure procedureOld)> GetChanges(IEnumerable<Procedure> listProcsOnClaim,Func<long,ProcedureCode> funcGetCode,
			string code,DateTime datePrior,bool isBlankOnly)
		{
			List<(Procedure,Procedure)> listChanges=new List<(Procedure,Procedure)>();
			if(code!=CODE_INITIAL && code!=CODE_REPLACEMENT) {
				return listChanges;
			}
			foreach(Procedure procedure in listProcsOnClaim.Where(x => IsProsth(x,funcGetCode))) {
				if(isBlankOnly && procedure.Prosthesis!="") {
					continue;
				}
				Procedure procedureNew=procedure.Copy();
				procedureNew.Prosthesis=code;
				if(code==CODE_INITIAL) {
					procedureNew.DateOriginalProsth=DateTime.MinValue;
					procedureNew.IsDateProsthEst=false;
				}
				else if(datePrior.Year>1880 && procedureNew.DateOriginalProsth.Date!=datePrior.Date) {
					procedureNew.DateOriginalProsth=datePrior;
					procedureNew.IsDateProsthEst=false;
				}
				if(procedureNew.Prosthesis!=procedure.Prosthesis || procedureNew.DateOriginalProsth!=procedure.DateOriginalProsth
					|| procedureNew.IsDateProsthEst!=procedure.IsDateProsthEst)
				{
					listChanges.Add((procedureNew,procedure));
				}
			}
			return listChanges;
		}

		///<summary>The electronic claim's message for a prosthesis procedure with no Initial or Replacement.</summary>
		public static string GetMessageMissing(ProcedureCode procedureCode) {
			return procedureCode.ProcCode+" needs Initial or Replacement: choose it in the claim's Crown, Bridge, or Denture or the procedure's "
				+"Prosthesis Replacement";
		}

		///<summary>The electronic claim's message for a replacement with no original date.</summary>
		public static string GetMessageMissingDate(ProcedureCode procedureCode) {
			return procedureCode.ProcCode+" is a replacement and needs its original date: enter the claim's Prior Date of Placement or the "
				+"procedure's Original date";
		}

		///<summary>A replacement without a date whose code isn't a prosthesis, as when the code was changed elsewhere. Its window doesn't show the choice, so nobody can enter the date; saving it takes the mark away.</summary>
		public static bool IsLeftover(Procedure procedure,ProcedureCode procedureCode) {
			return !procedureCode.IsProsth && procedure.Prosthesis==CODE_REPLACEMENT && procedure.DateOriginalProsth.Year<1880;
		}

		///<summary>The procedure as it is sent: without a mark that is left over, on a copy; otherwise the procedure itself.</summary>
		public static Procedure WithoutLeftover(Procedure procedure,ProcedureCode procedureCode) {
			if(!IsLeftover(procedure,procedureCode)) {
				return procedure;
			}
			Procedure procedureCopy=procedure.Copy();
			procedureCopy.Prosthesis="";
			return procedureCopy;
		}

		///<summary>The electronic claim's warning for a mark that is left over.</summary>
		public static string GetMessageLeftover(Procedure procedure,ProcedureCode procedureCode) {
			return procedureCode.ProcCode+(string.IsNullOrEmpty(procedure.ToothNum) ? "" : " #"+Tooth.Display(procedure.ToothNum))
				+" is marked as a replacement but isn't a prosthesis: it is sent without the mark. Open the procedure and save it to take the mark away";
		}

		private static bool IsProsth(Procedure procedure,Func<long,ProcedureCode> funcGetCode) {
			return funcGetCode(procedure.CodeNum)?.IsProsth??false;
		}
	}
}
