// CH-AUTO-3 (docs/specs/clearinghouse-automation-program.md, part D): the rules of the attachment prompt, out of its window. Who is asked (the
// procedure's own provider, each procedure on its own: owner, 2026-12-16, "Provider only"), which pictures are ticked (the API's suggestions: the
// newest bitewing, periapical and panoramic of the procedure's teeth from the last 12 months, "Newest, last 12 months"), what the payers need in the
// specification's words (the primary's and the secondary's rules: "Both"), Save Draft and Complete, and what a refusal says. No database, no window:
// the caller gives the rows and the API client.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A procedure just completed, as the prompt checks it: its provider and whether insurance is billed for it.</summary>
	public sealed class ProcedureToAsk {
		public long ProcNum;
		public long PatNum;
		public long ProvNum;
		///<summary>An insurance estimate or claim line of the procedure that is billed (not a preauthorization, not Do Not Bill To Ins).</summary>
		public bool HasInsurance;
	}

	///<summary>One procedure in Attachments for the Claim: the procedure as the chart shows it, the API's read, and the choice being made.</summary>
	public sealed class ProcedureAttachmentsEntry {
		public long ProcNum;
		public long ProvNum;
		public DateTime ProcDate;
		public string ProcCode="";
		public string ToothText="";
		public string Descript="";
		///<summary>PROC-ATTACH-UX: what the procedure is on (a tooth, teeth, an area such as a quadrant, or none), and its key as stored ("tooth:3",
		///"teeth:2,3,4", "area:UR"; "" for none): procedures with the same key, date and provider that wait for the provider share a row.</summary>
		public ProcedurePlaceKind PlaceKind;
		public string PlaceKey="";
		///<summary>The API's read; null when it failed (ReadError says why).</summary>
		public ProcedureAttachments? Attachments;
		public string ETag="";
		public string ReadError="";
		///<summary>The images chosen now (the patient's DocNums), and the narrative typed.</summary>
		public List<long> ListDocNumsChosen=new List<long>();
		public string Narrative="";
		///<summary>The choice differs from what the API keeps (the suggestions too, until saved): Save Draft and Complete send it.</summary>
		public bool IsChanged;
		///<summary>The images the window started with (the API's, or the suggestions), for IsEdited.</summary>
		public List<long> ListDocNumsStart=new List<long>();

		public string State => Attachments?.State??"";

		///<summary>The user changed the choice since the window showed it (closing then asks whether to keep it as a draft).</summary>
		public bool IsEdited => Attachments!=null && (!new HashSet<long>(ListDocNumsStart).SetEquals(ListDocNumsChosen)
			|| ProcedureAttachmentsLogic.NormalizeNarrative(Attachments.Narrative)!=ProcedureAttachmentsLogic.NormalizeNarrative(Narrative));
	}

	///<summary>PROC-ATTACH-UX: what a procedure is on, as Attachments for the Claim groups and names it.</summary>
	public enum ProcedurePlaceKind {
		///<summary>The whole mouth, or nothing recorded.</summary>
		None,
		Tooth,
		///<summary>A range of teeth (a bridge, a partial denture).</summary>
		Teeth,
		///<summary>A quadrant, an arch or a sextant (the procedure's surface field holds it).</summary>
		Area,
	}

	public static class ProcedureAttachmentsLogic {
		#region Who is asked
		///<summary>The procedures to ask about now, in the order given: only those whose provider is the signed-in user's (userProvNum, 0 for a user
		///linked to no provider: none) and that are billed to insurance. Everyone else's completion is left to the work list.</summary>
		public static List<long> GetProcNumsToAsk(IEnumerable<ProcedureToAsk> listProcedures,long userProvNum) {
			if(userProvNum<=0) {
				return new List<long>();
			}
			return listProcedures.Where(x => x.ProvNum==userProvNum && x.HasInsurance).Select(x => x.ProcNum).Distinct().ToList();
		}

		///<summary>Whether the procedure's insurance lines bill it: an estimate or a claim line of a plan (not a preauthorization, an adjustment, a
		///supplemental payment or insurance history), not marked Do Not Bill To Ins.</summary>
		public static bool HasInsurance(IEnumerable<ClaimProc> listClaimProcsForProc) {
			return listClaimProcsForProc.Any(x => x.PlanNum>0 && !x.NoBillIns && (x.Status==ClaimProcStatus.Estimate || x.Status==ClaimProcStatus.NotReceived
				|| x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.CapEstimate || x.Status==ClaimProcStatus.CapComplete
				|| x.Status==ClaimProcStatus.CapClaim));
		}

		///<summary>Whether the window opens for these reads: at least one procedure waits for its provider (Needed or Draft).</summary>
		public static bool IsAnyWaiting(IEnumerable<ProcedureAttachments> listAttachments) {
			return listAttachments.Any(x => ProcedureAttachmentsClient.IsWaitingForProvider(x.State));
		}

		///<summary>Whether the signed-in user (userProvNum) may complete the entry: the procedure's provider, with something needed, and either not
		///yet completed or changed since.</summary>
		public static bool CanComplete(ProcedureAttachmentsEntry entry,long userProvNum) {
			if(entry.Attachments==null || userProvNum<=0 || userProvNum!=entry.Attachments.ProvNum) {
				return false;
			}
			if(entry.State==ProcedureAttachmentsClient.StateNotNeeded) {
				return false;
			}
			return entry.State!=ProcedureAttachmentsClient.StateCompleted || entry.IsChanged;
		}
		#endregion Who is asked

		#region Suggestions
		///<summary>The choice the window starts with: what the API keeps (a draft or a completion), else, while nothing is chosen (Needed), the
		///API's suggestions (SuggestedDocNums: the newest bitewing, periapical and panoramic of the procedure's teeth from the 12 months before it,
		///classified by the API from the picture's description, its mount's and its folder's name), so the window and the API agree. The program
		///classifies no picture itself.</summary>
		public static List<long> GetInitialChoice(ProcedureAttachments procedureAttachments) {
			if(procedureAttachments.DocNums.Count>0 || procedureAttachments.State!=ProcedureAttachmentsClient.StateNeeded) {
				return procedureAttachments.DocNums.Distinct().ToList();
			}
			return procedureAttachments.SuggestedDocNums.Distinct().ToList();
		}

		///<summary>Whether the choice differs from what the API keeps (the images as a set, the narrative trimmed).</summary>
		public static bool IsChanged(ProcedureAttachments procedureAttachments,IEnumerable<long> listDocNumsChosen,string narrative) {
			HashSet<long> hashSetKept=new HashSet<long>(procedureAttachments.DocNums);
			return !hashSetKept.SetEquals(listDocNumsChosen) || NormalizeNarrative(procedureAttachments.Narrative)!=NormalizeNarrative(narrative);
		}

		///<summary>PROC-ATTACH-UX: a narrative as compared: trimmed, its line breaks as "\r\n" (the program's text box gives "\n").</summary>
		public static string NormalizeNarrative(string? narrative) {
			return NormalizeLineBreaks(narrative).Trim();
		}

		///<summary>PROC-ATTACH-UX: the line breaks as "\r\n", the text otherwise as typed (what is sent).</summary>
		public static string NormalizeLineBreaks(string? text) {
			return (text??"").Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
		}
		#endregion Suggestions

		#region Words
		///<summary>What each payer needs for the code, in the specification's words (OpenPmsApiAttachmentRequirements.GetTypeName), one line per payer:
		///"Primary payer: radiographs, a narrative (recommended: photographs)". "Nothing" when no payer needs anything.</summary>
		public static string GetNeedsText(ProcedureAttachments procedureAttachments) {
			return GetNeedsText(new[] { procedureAttachments });
		}

		///<summary>PROC-ATTACH-UX: what each payer needs for the procedures of a row together (each payer's types of every procedure, once each).
		///</summary>
		public static string GetNeedsText(IEnumerable<ProcedureAttachments> listAttachments) {
			List<string> listLines=new List<string>();
			List<ProcedureAttachmentsRequirementsItem> listItems=listAttachments.SelectMany(x => x.Requirements).ToList();
			foreach(int ordinal in listItems.Select(x => x.Ordinal).Distinct().OrderBy(x => x)) {
				List<string> listRequiredTypes=listItems.Where(x => x.Ordinal==ordinal).SelectMany(x => x.Required).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
				List<string> listRequired=listRequiredTypes.Select(x => OpenPmsApiAttachmentRequirements.GetTypeName(x)).Distinct().ToList();
				List<string> listRecommended=listItems.Where(x => x.Ordinal==ordinal).SelectMany(x => x.Recommended??new List<string>())
					.Where(x => !listRequiredTypes.Contains(x,StringComparer.OrdinalIgnoreCase))
					.Select(x => OpenPmsApiAttachmentRequirements.GetTypeName(x)).Distinct().ToList();
				if(listRequired.Count==0 && listRecommended.Count==0) {
					continue;
				}
				string line=GetPayerName(ordinal)+": "+(listRequired.Count==0 ? "nothing required" : string.Join(", ",listRequired));
				if(listRecommended.Count>0) {
					line+=" (recommended: "+string.Join(", ",listRecommended)+")";
				}
				listLines.Add(line);
			}
			return listLines.Count==0 ? "Nothing" : string.Join("\r\n",listLines);
		}

		///<summary>The short form for the grid: the required types of every payer, once each ("radiographs, a narrative").</summary>
		public static string GetNeedsShort(ProcedureAttachments procedureAttachments) {
			return GetNeedsShort(new[] { procedureAttachments });
		}

		///<summary>PROC-ATTACH-UX: the short form for a row's procedures together.</summary>
		public static string GetNeedsShort(IEnumerable<ProcedureAttachments> listAttachments) {
			List<string> listTypes=listAttachments.SelectMany(x => x.Requirements).SelectMany(x => x.Required)
				.Select(x => OpenPmsApiAttachmentRequirements.GetTypeName(x)).Distinct().ToList();
			return string.Join(", ",listTypes);
		}

		///<summary>"Primary payer", "Secondary payer", or "Payer 3".</summary>
		public static string GetPayerName(int ordinal) {
			switch(ordinal) {
				case 1: return "Primary payer";
				case 2: return "Secondary payer";
				default: return "Payer "+ordinal.ToString(CultureInfo.InvariantCulture);
			}
		}

		///<summary>What is still missing ("radiographs, a narrative"), "" when nothing.</summary>
		public static string GetMissingText(IEnumerable<string> listMissing) {
			return string.Join(", ",listMissing.Select(x => OpenPmsApiAttachmentRequirements.GetTypeName(x)).Distinct());
		}

		///<summary>The state as the grid shows it.</summary>
		public static string GetStateText(ProcedureAttachmentsEntry entry) {
			if(entry.Attachments==null) {
				return "Not read";
			}
			string text;
			switch(entry.State) {
				case ProcedureAttachmentsClient.StateNotNeeded: text="Not needed"; break;
				case ProcedureAttachmentsClient.StateNeeded: text="Needed"; break;
				case ProcedureAttachmentsClient.StateDraft: text="Draft"; break;
				case ProcedureAttachmentsClient.StateCompleted: text="Completed"; break;
				default: text=entry.State; break;
			}
			return entry.IsChanged ? text+" (not saved)" : text;
		}

		///<summary>Why Complete is not offered to this user, "" when it is: another provider's procedure, or nothing to complete.</summary>
		public static string GetCompleteNotOfferedText(ProcedureAttachmentsEntry entry,long userProvNum,string providerName) {
			if(entry.Attachments==null) {
				return "";
			}
			if(userProvNum<=0 || userProvNum!=entry.Attachments.ProvNum) {
				return "Only "+(providerName=="" ? "the procedure's provider" : providerName+", the procedure's provider,")+" can complete them. Save Draft "
					+"keeps your choice for them.";
			}
			return "";
		}

		///<summary>A failed Save Draft or Complete in staff words: the API's own words for a refusal (403 not_procedure_provider, 409
		///attachments_missing with what is missing when it is known), the 412 message to open the window again, else the API's message.</summary>
		public static string GetFailureMessage(Exception ex,IEnumerable<string>? listMissing=null) {
			if(ex is ApiException apiException && apiException.Code==ProcedureAttachmentsClient.CodeAttachmentsMissing) {
				string missing=GetMissingText(listMissing??Array.Empty<string>());
				return missing=="" ? apiException.Message : apiException.Message+"\r\nStill missing: "+missing+".";
			}
			if(ex is ApiPreconditionFailedException) {
				return "These attachments were changed on another computer. Close this window and open it again to see the change.";
			}
			return OpenPmsApiClearinghouse.GetFailureMessage(ex);
		}

		///<summary>A key for one Complete (completeProcedureAttachments' Idempotency-Key, at most 80 characters).</summary>
		public static string MakeIdempotencyKey(long procNum) {
			return "opms-pa"+procNum.ToString(CultureInfo.InvariantCulture)+"-"+Guid.NewGuid().ToString("N");
		}
		#endregion Words

		#region Save Draft and Complete
		///<summary>Save Draft for one procedure (off the UI thread): its choice is sent when it differs from what the API keeps. "" when saved or
		///nothing to save, else the failure in staff words; the entry then keeps the choice unsaved.</summary>
		public static string SaveDraft(ProcedureAttachmentsClient procedureAttachmentsClient,ProcedureAttachmentsEntry entry) {
			if(entry.Attachments==null || !entry.IsChanged) {
				return "";
			}
			try {
				Apply(entry,procedureAttachmentsClient.Save(entry.ProcNum,entry.ListDocNumsChosen,entry.Narrative,entry.ETag));
				ApiLog.Write("CH-AUTO-3: the attachments of procedure "+entry.ProcNum+" were saved as a draft.");
				return "";
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-AUTO-3: the attachments of procedure "+entry.ProcNum+" could not be saved: "+ex.ToLogLine());
				return GetFailureMessage(ex);
			}
		}

		///<summary>Complete for one procedure (off the UI thread): the choice saved first when changed, then completed with the ETag of that save (or
		///of the read). "" when completed, else the failure in staff words: the API's refusal in its own words (403 not_procedure_provider), what is
		///still missing (409 attachments_missing, read again).</summary>
		public static string Complete(ProcedureAttachmentsClient procedureAttachmentsClient,ProcedureAttachmentsEntry entry) {
			if(entry.Attachments==null) {
				return "";
			}
			try {
				if(entry.IsChanged) {
					Apply(entry,procedureAttachmentsClient.Save(entry.ProcNum,entry.ListDocNumsChosen,entry.Narrative,entry.ETag));
				}
				Apply(entry,procedureAttachmentsClient.Complete(entry.ProcNum,entry.ETag,MakeIdempotencyKey(entry.ProcNum)));
				ApiLog.Write("CH-AUTO-3: the attachments of procedure "+entry.ProcNum+" were completed by its provider.");
				return "";
			}
			catch(ApiException ex) {
				ApiLog.Write("CH-AUTO-3: the attachments of procedure "+entry.ProcNum+" could not be completed: "+ex.ToLogLine());
				List<string>? listMissing=null;
				if(ex.Code==ProcedureAttachmentsClient.CodeAttachmentsMissing) {
					try {
						Apply(entry,procedureAttachmentsClient.Get(entry.ProcNum));
						listMissing=entry.Attachments?.Missing;
					}
					catch(ApiException exRead) {
						ApiLog.Write("CH-AUTO-3: the attachments of procedure "+entry.ProcNum+" could not be read again: "+exRead.ToLogLine());
					}
				}
				return GetFailureMessage(ex,listMissing);
			}
		}

		///<summary>The API's answer becomes what the entry is compared with; the choice on screen stays as it is.</summary>
		private static void Apply(ProcedureAttachmentsEntry entry,ProcedureAttachmentsRead procedureAttachmentsRead) {
			entry.Attachments=procedureAttachmentsRead.Value;
			entry.ETag=procedureAttachmentsRead.ETag;
			entry.ListDocNumsStart=entry.ListDocNumsChosen.ToList();
			entry.IsChanged=IsChanged(entry.Attachments,entry.ListDocNumsChosen,entry.Narrative);
		}
		#endregion Save Draft and Complete
	}
}
