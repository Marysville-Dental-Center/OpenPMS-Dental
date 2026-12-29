// PAYER-FREQ (docs/specs/payer-history-frequencies.md, section 1.5): why a Treatment Plan row's insurance is $0 for a frequency limit. The
// program's own limit (the estimate's note holds "Frequency Limitation") gives " - Frequency Limitation"; the OpenPMS API's override for a
// limit the program cannot hold (InsEstTotalOverride 0, its remark "Frequency limit 2 per 3 years, last 03/04/2025, per the payer") gives
// " - " and the remark's short form, the text before its first comma. One reason per row, the first plan's (primary, then secondary); the
// description cell's tooltip holds each plan's whole note. Computes nothing: the estimates and Show Max/Ded are as before. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>The reason on a Treatment Plan row (Suffix, added to its description) and its description cell's tooltip; both empty for none.</summary>
	public sealed class TpFrequencyReason {
		public string Suffix { get; }
		public string ToolTip { get; }

		public TpFrequencyReason(string suffix,string toolTip) {
			Suffix=suffix;
			ToolTip=toolTip;
		}

		///<summary>The note the program writes into the estimate (Procedures.ComputeEstimates), as the row's discount-plan reason says it.</summary>
		public const string NoteProgram="Frequency Limitation";
		///<summary>The start of the OpenPMS API's override remark (agreed with the API: "Frequency limit 2 per 3 years, last 03/04/2025, per the
		///payer", "Frequency limit 1 per lifetime, ...", "Frequency limit 2 per benefit year, ...").</summary>
		public const string NoteApiStart="Frequency limit ";

		public static readonly TpFrequencyReason None=new TpFrequencyReason("","");

		///<summary>The plan's reason: its short text for the row and its whole note for the tooltip, or null when its estimate is not $0 for a limit.
		///The program's: the note holds "Frequency Limitation" and no override other than $0 (the row then shows the override or $0, as
		///TreatmentPlanModules computes it). The API's: an override of $0 with its remark.</summary>
		public static (string Short,string Note)? GetPlanReason(ClaimProc? claimProc) {
			if(claimProc==null) {
				return null;
			}
			string estimateNote=claimProc.EstimateNote??"";
			bool isOverrideNoneOrZero=claimProc.InsEstTotalOverride==-1 || claimProc.InsEstTotalOverride==0;
			if(estimateNote.Contains(NoteProgram) && isOverrideNoneOrZero) {
				return (NoteProgram,estimateNote.Trim());
			}
			if(claimProc.InsEstTotalOverride!=0) {
				return null;
			}
			//The API's note may be in the estimate's note (as the API's session described it, beside the program's own notes) or in the remark;
			//the estimate's note first. Within it, the API's text starts at "Frequency limit "; the short form ends at the next comma.
			int indexStart=estimateNote.IndexOf(NoteApiStart,StringComparison.Ordinal);
			if(indexStart>=0) {
				string textApi=estimateNote.Substring(indexStart).Trim();
				return (GetShort(textApi),estimateNote.Trim());
			}
			//The API writes its reason as the first line of the remark, before any remark already there (the API's frequency checks, 2026-12-20): only that line.
			string remarks=(claimProc.Remarks??"").TrimStart();
			int indexLineEnd=remarks.IndexOfAny(new[] { '\r','\n' });
			string lineFirst=(indexLineEnd<0 ? remarks : remarks.Substring(0,indexLineEnd)).Trim();
			if(lineFirst.StartsWith(NoteApiStart,StringComparison.Ordinal)) {
				return (GetShort(lineFirst),lineFirst);
			}
			return null;
		}

		///<summary>The text before the first comma, or all of it.</summary>
		private static string GetShort(string text) {
			int indexComma=text.IndexOf(',');
			return (indexComma<0 ? text : text.Substring(0,indexComma)).Trim();
		}

		///<summary>The row's reason from its primary and secondary estimates (either null when the patient has no such plan). translate: the
		///program's words in the user's language (Lans.g), the API's as it wrote them.</summary>
		///<summary>True when a frequency limit set this estimate to $0 (an override of 0 with the program's or the API's note). The Treatment
		///Plan shows $0 for it whether or not Ins Max and Deduct are used (owner, 2026-12-20).</summary>
		public static bool IsZeroForFrequency(ClaimProc? claimProc) {
			return claimProc!=null && claimProc.InsEstTotalOverride==0 && GetPlanReason(claimProc)!=null;
		}

		///<summary>True when the program's frequency limit made the estimate $0 and somebody typed another in. What was typed counts, whether or not Ins Max and Deduct are used.</summary>
		public static bool IsTypedOverLimit(ClaimProc? claimProc) {
			return claimProc!=null && claimProc.InsEstTotalOverride!=-1 && (claimProc.EstimateNote??"").Contains(NoteProgram);
		}

		public static TpFrequencyReason Get(ClaimProc? claimProcPri,ClaimProc? claimProcSec,Func<string,string>? translate=null) {
			return Make(GetPlanReason(claimProcPri),GetPlanReason(claimProcSec),translate);
		}

		///<summary>READS-TP: the same from the notes that the OpenPMS API gives with an estimate that a limit made $0; null for another.</summary>
		public static TpFrequencyReason GetFromNotes(string? notePri,string? noteSec,Func<string,string>? translate=null) {
			static (string Short,string Note)? GetReason(string? note) {
				if(note==null) {
					return null;
				}
				int indexStart=Math.Max(0,note.IndexOf(NoteApiStart,StringComparison.Ordinal));
				return (note.Contains(NoteProgram) ? NoteProgram : GetShort(note.Substring(indexStart)),note.Trim());
			}
			return Make(GetReason(notePri),GetReason(noteSec),translate);
		}

		private static TpFrequencyReason Make((string Short,string Note)? reasonPri,(string Short,string Note)? reasonSec,Func<string,string>? translate) {
			translate??=(x => x);
			(string Short,string Note)? reasonRow=reasonPri??reasonSec;
			if(reasonRow==null) {
				return None;
			}
			string Words((string Short,string Note) reason,bool isShort) {
				string text=isShort ? reason.Short : reason.Note;
				return text==NoteProgram ? translate(NoteProgram) : text;
			}
			List<string> listLines=new List<string>();
			if(reasonPri!=null) {
				listLines.Add(translate("Primary:")+" "+Words(reasonPri.Value,false));
			}
			if(reasonSec!=null) {
				listLines.Add(translate("Secondary:")+" "+Words(reasonSec.Value,false));
			}
			return new TpFrequencyReason(" - "+Words(reasonRow.Value,true),string.Join("\r\n",listLines));
		}
	}
}
