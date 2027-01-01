// FB-2a (docs/specs/fb2-chart-notes-and-claims.md, sections 3.2, 3.4 and 8): the rules for typing a procedure's note in its row of the Chart
// module's Progress Notes list, saving it, and signing notes from Sign Note. They do what Procedure Info (FormProcEdit) does for the note and
// nothing else; the window parts (the merge window, the confirmation, the signature box) stay in the program.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsDentalBusiness {
	///<summary>Whether a procedure's note can be typed in its row, and if not, why.</summary>
	public enum ProcNoteEditState {
		///<summary>The note can be typed in the row.</summary>
		Editable,
		///<summary>The Chart is in audit mode: every note shows, none is edited.</summary>
		AuditMode,
		///<summary>Deleted or another status whose note is not typed in place.</summary>
		Status,
		///<summary>Locked: read-only, Append adds text.</summary>
		Locked,
		///<summary>Neither ProcedureNoteFull nor ProcedureNoteUser.</summary>
		NoNotePermission,
		///<summary>ProcedureNoteUser only, and the note is another user's signed note.</summary>
		OtherUsersSignedNote,
		///<summary>A completed procedure, without ProcCompleteNote (or, for EC and EO, the existing-procedure permission) at its date.</summary>
		CompletedNoteDate,
	}

	///<summary>What the rule for typing a note needs, read from the procedure and the user's permissions (ProcNoteEditing.GetRights) or set by a
	///test. No database or window.</summary>
	public class ProcNoteEditRights {
		public ProcStat ProcStatus;
		public bool IsLocked;
		public bool IsAuditMode;
		public bool HasNoteFull;
		public bool HasNoteUser;
		public long UserNumCur;
		public long UserNumNote;
		public bool IsSignatureBlank;
		///<summary>For C: ProcCompleteNote at the procedure's date. For EC and EO: the existing-procedure edit permission at its date. True for
		///other statuses.</summary>
		public bool HasCompletedNotePermission;
		///<summary>Design 3.6: a group note (one note for several procedures). Its rules are the Group Note window's: the note permission of its
		///procedures at its date (in HasCompletedNotePermission, GroupNotes.GetNotePermission), and a signed note edited only by its signer(s) or
		///with Group Note Edit Signed (GroupNoteSignatures.CanEditNoteText); the procedure note permissions do not apply to it.</summary>
		public bool IsGroupNote;
		public bool HasGroupNoteEditSigned;
		///<summary>A group note's second signer (co-signer), 0 for none.</summary>
		public long UserNumNote2;
		public bool IsSignature2Blank=true;
	}

	///<summary>The answer of ProcNoteEditing.CanEdit: the state and, when not editable, the reason shown in the row's tooltip.</summary>
	public class ProcNoteEditCheck {
		public ProcNoteEditState State;
		public string Reason="";
		public bool CanEdit => State==ProcNoteEditState.Editable;
		///<summary>A locked procedure's note can be appended to (FormProcNoteAppend), with the note permissions.</summary>
		public bool CanAppend;
	}

	///<summary>How a save of a typed note ended.</summary>
	public enum ProcNoteSaveStatus {
		///<summary>A new procnote row was written.</summary>
		Saved,
		///<summary>The draft equals the saved note: nothing written.</summary>
		NothingToSave,
		///<summary>Somebody else saved a newer note since the row loaded it: the program shows Procedure Note Merge and saves again.</summary>
		MergeNeeded,
		///<summary>The note can no longer be edited (another workstation locked or completed it, or a permission); Reason says why.</summary>
		Refused,
		///<summary>The note failed a check of Procedures.EntriesAreValid (Reason).</summary>
		Invalid,
		///<summary>The procedure was deleted by another workstation.</summary>
		Deleted,
	}

	///<summary>The result of ProcNoteEditing.Save.</summary>
	public class ProcNoteSaveResult {
		public ProcNoteSaveStatus Status;
		public string Reason="";
		///<summary>Refused: the save got no answer, so that it may have been done (ApiException.IsMaybeDone).</summary>
		public bool IsMaybeSaved;
		///<summary>The procedure as saved (Saved), or as it is now in the database (other states, null when Deleted).</summary>
		public Procedure? Procedure;
		///<summary>MergeNeeded: the newer note row.</summary>
		public ProcNote? ProcNoteNewer;
	}

	///<summary>One note of Sign Note and how its signing ended.</summary>
	public class ProcNoteSignResult {
		public long ProcNum;
		public bool IsSigned;
		///<summary>Why it was skipped, when not signed.</summary>
		public string Reason="";
	}

	///<summary>FB-2a: the chart note typed in its row and Sign Note. Procedure Info's rules for the note, in one place the Chart module and Sign Note
	///call; tested without a window (tests/FB2Tests).</summary>
	public static class ProcNoteEditing {
		private const string _lanSource="ProcNoteEditing";

		#region Rules (no database)
		///<summary>Whether the note can be typed in the row, as Procedure Info decides whether its note box is editable: audit mode; the status
		///(TP, C, EC, EO, R, Cn are typed in place; D is not); a locked procedure (read-only, Append); ProcedureNoteFull, or ProcedureNoteUser for
		///one's own or an unsigned note; a completed procedure's date permission.</summary>
		public static ProcNoteEditCheck CanEdit(ProcNoteEditRights rights) {
			ProcNoteEditCheck check=new ProcNoteEditCheck();
			bool hasNotePermission=rights.HasNoteFull
				|| (rights.HasNoteUser && (rights.UserNumNote==rights.UserNumCur || rights.IsSignatureBlank));
			if(rights.IsAuditMode) {
				return Refuse(check,ProcNoteEditState.AuditMode,"Audit mode: notes are read-only.");
			}
			if(!IsStatusTypedInPlace(rights.ProcStatus)) {
				return Refuse(check,ProcNoteEditState.Status,"This procedure's note is not edited here.");
			}
			if(rights.IsGroupNote) {
				return CanEditGroupNote(check,rights);
			}
			if(rights.IsLocked) {
				check.CanAppend=hasNotePermission;
				return Refuse(check,ProcNoteEditState.Locked,"Locked: use Append... to add to the note.");
			}
			if(!rights.HasNoteFull && !rights.HasNoteUser) {
				return Refuse(check,ProcNoteEditState.NoNotePermission,"You need the Procedure Note (full or user) permission to edit notes.");
			}
			if(!hasNotePermission) {
				return Refuse(check,ProcNoteEditState.OtherUsersSignedNote,"Signed by another user: you may edit only your own or unsigned notes.");
			}
			if(!rights.HasCompletedNotePermission) {
				return Refuse(check,ProcNoteEditState.CompletedNoteDate,"You need the completed procedure note permission for this procedure's date.");
			}
			check.State=ProcNoteEditState.Editable;
			return check;
		}

		///<summary>The Group Note window's rules (FormProcGroup's load): locked (read-only, Append), the note permission of its procedures at its
		///date, then a signed note only by its signer(s) or with Group Note Edit Signed. Audit mode and the status are checked by the caller.</summary>
		private static ProcNoteEditCheck CanEditGroupNote(ProcNoteEditCheck check,ProcNoteEditRights rights) {
			bool canEditText=GroupNoteSignatures.CanEditNoteText(rights.HasGroupNoteEditSigned,rights.UserNumCur,rights.UserNumNote,
				rights.IsSignatureBlank,rights.UserNumNote2,rights.IsSignature2Blank);
			if(rights.IsLocked) {
				check.CanAppend=rights.HasCompletedNotePermission && canEditText;
				return Refuse(check,ProcNoteEditState.Locked,"Locked: use Append... to add to the note.");
			}
			if(!rights.HasCompletedNotePermission) {
				return Refuse(check,ProcNoteEditState.CompletedNoteDate,"You need the note permission of this group note's procedures for its date.");
			}
			if(!canEditText) {
				return Refuse(check,ProcNoteEditState.OtherUsersSignedNote,"Signed by another user: you need Group Note Edit Signed to edit it.");
			}
			check.State=ProcNoteEditState.Editable;
			return check;
		}

		private static ProcNoteEditCheck Refuse(ProcNoteEditCheck check,ProcNoteEditState state,string reason) {
			check.State=state;
			check.Reason=Lans.g(_lanSource,reason);
			return check;
		}

		///<summary>The statuses whose note is typed in the row (section 3.2, "Which rows"): every status but deleted.</summary>
		public static bool IsStatusTypedInPlace(ProcStat procStat) {
			return procStat.In(ProcStat.TP,ProcStat.C,ProcStat.EC,ProcStat.EO,ProcStat.R,ProcStat.Cn,ProcStat.TPi);
		}

		///<summary>True when the draft differs from the saved note. Line breaks are compared as one kind: the note box gives \r\n, the database
		///stores \r\n, and a note read through another path may carry \n; a difference only in that is no edit and writes no row.</summary>
		public static bool IsSaveNeeded(string noteSaved,string draft) {
			return NormalizeLineBreaks(noteSaved)!=NormalizeLineBreaks(draft);
		}

		///<summary>TYPED-TEXT: a note was added to under the draft, for example by the default note of a procedure that the same user has just set complete: the draft with what was added at its end, on a new line. Null when
		///noteStored is not noteBegun, the note that the draft was begun from, with something after it: then Procedure Note Merge asks.</summary>
		public static string? AddToDraft(string noteBegun,string draft,string noteStored) {
			string begun=NormalizeLineBreaks(noteBegun).TrimEnd('\r','\n');
			string stored=NormalizeLineBreaks(noteStored);
			if(!stored.StartsWith(begun,StringComparison.Ordinal)) {
				return null;
			}
			string added=stored.Substring(begun.Length);
			if(begun!="" && added!="" && added[0]!='\r') {//the last word goes on
				return null;
			}
			return GroupNoteDefaultNotes.Append(draft,added.Trim('\r','\n'));
		}

		///<summary>\r\n for every line break, as the CRUD stores notes.</summary>
		public static string NormalizeLineBreaks(string? text) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			return text!.Replace("\r\n","\n").Replace("\r","\n").Replace("\n","\r\n");
		}

		///<summary>True when the note has Auto Note prompts left ([Prompt:"..."]).</summary>
		public static bool HasAutoNotePrompts(string note) {
			return Regex.IsMatch(note??"",Procedures.AutoNotePromptRegex);
		}

		///<summary>The note checks of Procedures.EntriesAreValid: 50 or more blank lines in a row. Empty when valid, else the reason.</summary>
		public static string GetNoteError(string note) {
			if(NormalizeLineBreaks(note).Contains(string.Concat(System.Linq.Enumerable.Repeat("\r\n",50)))) {
				return Lans.g(_lanSource,"The notes contain 50 or more consecutive blank lines. Probably unintentional and must be fixed.");
			}
			return "";
		}

		///<summary>Sets the typed note on procedure, as Procedure Info does when its note changes: the note (Procedures.SetNote, with the older
		///automatic merge when the office uses it), the editing user as the note's user, and the signature cleared (a signature signs the note's
		///text, so an edit clears it).</summary>
		public static void ApplyDraft(Procedure procedure,Procedure procedureOld,string draft,long userNum) {
			procedure.UserNum=userNum;
			procedure.Signature="";
			procedure.SigIsTopaz=false;
			Procedures.SetNote(procedure,procedureOld,NormalizeLineBreaks(draft));
			//A group note's second signature signs the same text: the Group Note window clears both when the text changes (26.1). A procedure
			//never has one.
			procedure.UserNum2=0;
			procedure.Signature2="";
			procedure.SigIsTopaz2=false;
		}

		///<summary>The users whose signature saving the edited note clears and who are not userNum: the signer, and a group note's second signer.
		///The program asks first and alerts them (SignatureCleared), as Procedure Info and the Group Note window do.</summary>
		public static List<long> GetOtherSignersCleared(Procedure procedureOld,long userNum) {
			List<long> listUserNums=new List<long>();
			if(IsOtherUsersSignatureCleared(procedureOld,userNum)) {
				listUserNums.Add(procedureOld.UserNum);
			}
			if(!string.IsNullOrEmpty(procedureOld.Signature2) && procedureOld.UserNum2!=0 && procedureOld.UserNum2!=userNum) {
				listUserNums.Add(procedureOld.UserNum2);
			}
			return listUserNums.Distinct().ToList();
		}

		///<summary>The Signed column for a note row (3.2, 3.6): "Unsigned" for a note nobody signed; the signer's name; for a group note with two
		///signatures both names. signatureText is the column as ChartModules fills it ("", "Signed", or "Signed: A, B" for a group note's second
		///signature); userName the note's user.</summary>
		public static string GetSignedColumnText(string signatureText,string userName) {
			if(string.IsNullOrEmpty(signatureText)) {
				return Lans.g("TableProg","Unsigned");
			}
			string signed=Lans.g("ChartModule","Signed");
			if(signatureText==signed) {
				return string.IsNullOrEmpty(userName) ? signatureText : userName;
			}
			if(signatureText.StartsWith(signed+": ",StringComparison.Ordinal)) {
				return signatureText.Substring(signed.Length+2);
			}
			return signatureText;
		}

		///<summary>True when saving clears another user's signature: Procedure Info then asks first and alerts that user (SignatureCleared).</summary>
		public static bool IsOtherUsersSignatureCleared(Procedure procedureOld,long userNum) {
			return !string.IsNullOrEmpty(procedureOld.Signature) && procedureOld.UserNum!=0 && procedureOld.UserNum!=userNum;
		}

		///<summary>Why a note cannot be signed in Sign Note, or empty when it can. canEdit is CanEdit's answer for the signer; canUserSign
		///Userods.CanUserSignNote; hasDraft an unsaved draft in its row.</summary>
		public static string GetSignRefusal(ProcNoteEditCheck canEdit,bool canUserSign,string note,bool isSigned,bool hasDraft,bool areSigsBlockedByPrompts) {
			if(!canUserSign) {
				return Lans.g(_lanSource,"Notes can only be signed by providers.");
			}
			if(hasDraft) {
				return Lans.g(_lanSource,"The note has unsaved changes in its row: save them first.");
			}
			if(!canEdit.CanEdit) {
				return canEdit.Reason;
			}
			if(isSigned) {
				return Lans.g(_lanSource,"Already signed.");
			}
			if(string.IsNullOrWhiteSpace(note)) {
				return Lans.g(_lanSource,"The note is empty.");
			}
			if(areSigsBlockedByPrompts && HasAutoNotePrompts(note)) {
				return Lans.g(_lanSource,"Remaining auto note prompts must be completed to sign this note. Use Edit Auto Note to resume.");
			}
			return "";
		}
		#endregion Rules (no database)

		#region With the database
		///<summary>The rights of the logged-on user over procedure's note, read silently (no message boxes), as Procedure Info reads them.</summary>
		///<param name="listProcStatsGroup">Of a group note: the statuses of what is attached to it, when the caller has them. Null: they are read.</param>
		public static ProcNoteEditRights GetRights(Procedure procedure,bool isAuditMode,List<ProcStat>? listProcStatsGroup=null) {
			ProcNoteEditRights rights=new ProcNoteEditRights {
				ProcStatus=procedure.ProcStatus,
				IsLocked=procedure.IsLocked,
				IsAuditMode=isAuditMode,
				HasNoteFull=Security.IsAuthorized(EnumPermType.ProcedureNoteFull,true),
				HasNoteUser=Security.IsAuthorized(EnumPermType.ProcedureNoteUser,true),
				UserNumCur=Security.CurUser?.UserNum??0,
				UserNumNote=procedure.UserNum,
				IsSignatureBlank=string.IsNullOrEmpty(procedure.Signature),
				HasCompletedNotePermission=true,
				UserNumNote2=procedure.UserNum2,
				IsSignature2Blank=string.IsNullOrEmpty(procedure.Signature2),
			};
			if(IsGroupNote(procedure)) {
				rights.IsGroupNote=true;
				rights.HasGroupNoteEditSigned=Security.IsAuthorized(EnumPermType.GroupNoteEditSigned,true);
				List<ProcStat> listProcStats=listProcStatsGroup??GetGroupProcStats(procedure.ProcNum);
				rights.HasCompletedNotePermission=Security.IsAuthorized(GroupNotes.GetNotePermission(listProcStats),
					GroupNotes.GetPermissionDate(procedure,listProcStats),true);
				return rights;
			}
			if(procedure.ProcStatus.In(ProcStat.C,ProcStat.EC,ProcStat.EO)) {
				DateTime dateForPerm=Procedures.GetDateForPermCheck(procedure);
				EnumPermType permType=EnumPermType.ProcCompleteNote;
				if(procedure.ProcStatus!=ProcStat.C) {//EC and EO: Procedure Info disables everything without the existing-procedure permission.
					permType=GroupPermissions.SwitchExistingPermissionIfNeeded(EnumPermType.ProcCompleteEdit,procedure);
				}
				rights.HasCompletedNotePermission=Security.IsAuthorized(permType,dateForPerm,true,true);
			}
			return rights;
		}

		///<summary>True for a group note (the group note code).</summary>
		public static bool IsGroupNote(Procedure procedure) {
			return procedure.CodeNum!=0 && procedure.CodeNum==ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
		}

		///<summary>The statuses of the procedures a group note is attached to (its note permission depends on them, GroupNotes).</summary>
		public static List<ProcStat> GetGroupProcStats(long procNumGroup) {
			if(ProcedureRows.IsOn()) {//READS-TP: the answer for the group note has them
				return (GroupNoteData.ReadNow(procNumGroup,0)?.ListProcedures??new List<Procedure>()).GroupBy(x => x.ProcNum).Select(x => x.First().ProcStatus).ToList();
			}
			List<long> listProcNums=ProcGroupItems.GetForGroup(procNumGroup).Select(x => x.ProcNum).ToList();
			if(listProcNums.Count==0) {
				return new List<ProcStat>();
			}
			return Procedures.GetManyProc(listProcNums,false).Select(x => x.ProcStatus).ToList();
		}

		///<summary>The procedure as it is now in the database with its newest note row (ProcNotes.GetNewestForProc: the latest entry time, then the
		///highest row number), or null when it was deleted. Procedures.GetOneProc with its note orders by entry time only, so two notes saved in the
		///same second could come back in either order; the merge check and this use the same newest row.</summary>
		public static Procedure? LoadProcedure(long procNum) {
			Procedure procedure=Procedures.GetOneProc(procNum,includeNote:false);
			if(procedure==null || procedure.ProcNum==0) {
				return null;
			}
			PutNote(procedure,ProcNotes.GetNewestForProc(procNum));
			return procedure;
		}

		private static void PutNote(Procedure procedure,ProcNote? procNote) {
			if(procNote!=null) {
				procedure.UserNum=procNote.UserNum;
				procedure.Note=procNote.Note;
				procedure.SigIsTopaz=procNote.SigIsTopaz;
				procedure.Signature=procNote.Signature;
				ProcNotes.CopySecondSignatureTo(procNote,procedure);
			}
		}

		///<summary>LoadProcedure for several, by their numbers: one that was deleted from the table is missing. Through the OpenPMS API they come at once, and their notes too.</summary>
		public static Dictionary<long,Procedure> LoadProcedures(List<long> listProcNums) {
			if(!ProcedureRows.IsOn()) {
				return listProcNums.Distinct().Select(LoadProcedure).OfType<Procedure>().ToDictionary(x => x.ProcNum);
			}
			List<Procedure> listProcedures=ProcedureRows.GetMany(listProcNums,hasNote:false);
			Dictionary<long,ProcNote> dictProcNotes=ProcedureRows.GetNewestNotes(listProcedures.Select(x => x.ProcNum));
			listProcedures.ForEach(x => PutNote(x,dictProcNotes.GetValueOrDefault(x.ProcNum)));
			return listProcedures.ToDictionary(x => x.ProcNum);
		}

		///<summary>CanEdit for the logged-on user.</summary>
		public static ProcNoteEditCheck CanEdit(Procedure procedure,bool isAuditMode,List<ProcStat>? listProcStatsGroup=null) {
			return CanEdit(GetRights(procedure,isAuditMode,listProcStatsGroup));
		}

		///<summary>Saves a note typed in its row. procNoteAtLoad is the newest procnote row when the row opened for typing (null when none). The
		///procedure is read again first, so only its note, user and signature change; the permissions are checked again against it; Procedure Note
		///Merge is asked for when another user saved a newer note (unless the office uses the older automatic merge); the note checks; then
		///Procedures.Update writes one new procnote row. The caller asked first when IsOtherUsersSignatureCleared, and raises the alert.</summary>
		///<param name="procNoteMergeSent">The user's choice in the merge window, for this save of its text (draft), when the procedures are routed: the API then writes the
		///merge's log line, and alerts the signers whose signature went.</param>
		public static ProcNoteSaveResult Save(long procNum,ProcNote? procNoteAtLoad,string draft,long userNum,bool isAuditMode,
			ProcNoteMergeSent? procNoteMergeSent=null)
		{
			ProcNoteSaveResult result=new ProcNoteSaveResult();
			if(ProceduresArea.IsOn()) {//MA-ROUTE-PROC: every check but audit mode, which only this window has, is the API's
				if(isAuditMode) {
					result.Status=ProcNoteSaveStatus.Refused;
					result.Reason=CanEdit(new ProcNoteEditRights { IsAuditMode=true }).Reason;
					return result;
				}
				return ProcedureNotesApi.Save(procNum,procNoteAtLoad,draft,procNoteMergeSent);
			}
			Procedure? procedureNow=LoadProcedure(procNum);
			if(procedureNow==null) {
				result.Status=ProcNoteSaveStatus.Deleted;
				result.Reason=Lans.g(_lanSource,"The procedure was deleted by another user.");
				return result;
			}
			result.Procedure=procedureNow;
			if(!IsSaveNeeded(procedureNow.Note,draft)) {//the database already holds this text (even if another user saved it)
				result.Status=ProcNoteSaveStatus.NothingToSave;
				return result;
			}
			ProcNoteEditCheck check=CanEdit(procedureNow,isAuditMode);
			if(!check.CanEdit) {
				result.Status=ProcNoteSaveStatus.Refused;
				result.Reason=check.Reason;
				return result;
			}
			string error=GetNoteError(draft);
			if(error!="") {
				result.Status=ProcNoteSaveStatus.Invalid;
				result.Reason=error;
				return result;
			}
			if(!ProcNoteMerges.IsAutoMergeOn()) {
				ProcNote procNoteNow=ProcNotes.GetNewestForProc(procNum);
				if(ProcNoteMerges.IsMergeNeeded(procNoteAtLoad,procNoteNow,isNoteRowWritten:true)) {
					result.Status=ProcNoteSaveStatus.MergeNeeded;
					result.ProcNoteNewer=procNoteNow;
					return result;
				}
			}
			Procedure procedureOld=procedureNow.Copy();
			Procedure procedure=procedureNow.Copy();
			ApplyDraft(procedure,procedureOld,draft,userNum);
			Procedures.Update(procedure,procedureOld);
			if(IsGroupNote(procedureOld)) {//the Group Note window logs who cleared a second signature (26.1)
				string logText=GroupNoteSignatures.AppendSecondSignatureLog("",
					GroupNoteSignatures.GetSecondSignatureLogPart(procedureOld,procedure,x => Userods.GetName(x)),procedure.ProcDate);
				if(logText!="") {
					SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,procedure.PatNum,logText,procedure.ProcNum,procedureOld.DateTStamp);
				}
			}
			result.Status=ProcNoteSaveStatus.Saved;
			result.Procedure=procedure;
			return result;
		}

		///<summary>Sign Note: signs each procedure's note as signer, with the same key data as Procedure Info (Procedures.GetSignatureKeyData, which
		///includes the signer). funcSign returns the encrypted signature and whether it is a Topaz one for the key data (the signature box does it).
		///Each note is read again first; one that cannot be signed (CanEdit for the logged-on user, CanUserSignNote, already signed, empty, open
		///prompts under ProcNoteSigsBlockedAutoNoteIncomplete, a draft in its row) is skipped with its reason. A signed note is a new procnote row
		///with the same text, the signer and the signature; nothing else of the procedure changes. apiSigner: through the OpenPMS API, the signer's sign-in there when it is
		///not the logged-on user (Change User).</summary>
		public static List<ProcNoteSignResult> Sign(List<long> listProcNums,Userod signer,Func<string,(string signature,bool isTopaz)> funcSign,
			Func<long,bool> funcHasDraft,Api.ApiSigner? apiSigner=null)
		{
			List<ProcNoteSignResult> listResults=new List<ProcNoteSignResult>();
			if(ProceduresArea.IsOn()) {
				return SignRouted(listProcNums,signer,funcSign,funcHasDraft,apiSigner);
			}
			bool canUserSign=Userods.CanUserSignNote(signer);
			bool areSigsBlockedByPrompts=PrefC.GetBool(PrefName.ProcNoteSigsBlockedAutoNoteIncomplete);
			for(int i=0;i<listProcNums.Count;i++) {
				ProcNoteSignResult signResult=new ProcNoteSignResult { ProcNum=listProcNums[i] };
				listResults.Add(signResult);
				Procedure? procedureNow=LoadProcedure(listProcNums[i]);
				if(procedureNow==null) {
					signResult.Reason=Lans.g(_lanSource,"The procedure was deleted by another user.");
					continue;
				}
				string refusal=GetSignRefusal(CanEdit(procedureNow,isAuditMode:false),canUserSign,procedureNow.Note,
					!string.IsNullOrEmpty(procedureNow.Signature),funcHasDraft(procedureNow.ProcNum),areSigsBlockedByPrompts);
				if(refusal=="" && IsGroupNote(procedureNow)) {//the co-signer may not sign the first signature too (26.1)
					refusal=Lans.g(_lanSource,GroupNoteSignatures.GetSignersError(signer.UserNum,false,procedureNow.UserNum2,
						string.IsNullOrEmpty(procedureNow.Signature2))??"");
				}
				if(refusal!="") {
					signResult.Reason=refusal;
					continue;
				}
				Procedure procedureOld=procedureNow.Copy();
				Procedure procedure=procedureNow.Copy();
				procedure.UserNum=signer.UserNum;
				string keyData=IsGroupNote(procedure)
					? GroupNotes.GetSignatureKey(procedure,ProcGroupItems.GetForGroup(procedure.ProcNum))//3.6: the Group Note window's key
					: Procedures.GetSignatureKeyData(procedure);
				(string signature,bool isTopaz)=funcSign(keyData);
				if(string.IsNullOrEmpty(signature)) {
					signResult.Reason=Lans.g(_lanSource,"The signature could not be saved.");
					continue;
				}
				procedure.Signature=signature;
				procedure.SigIsTopaz=isTopaz;
				Procedures.Update(procedure,procedureOld);
				signResult.IsSigned=true;
			}
			return listResults;
		}

		///<summary>MA-ROUTE-PROC: Sign through the OpenPMS API, which checks each note and signs those that may be. A refusal of the whole is every note's reason.
		///</summary>
		private static List<ProcNoteSignResult> SignRouted(List<long> listProcNums,Userod signer,Func<string,(string signature,bool isTopaz)> funcSign,
			Func<long,bool> funcHasDraft,Api.ApiSigner? apiSigner)
		{
			List<ProcNoteSignResult> listResults=listProcNums.Select(x => new ProcNoteSignResult { ProcNum=x,
				Reason=funcHasDraft(x) ? Lans.g(_lanSource,"The note has unsaved changes in its row: save them first.") : "" }).ToList();
			List<ProcNoteSignResult> listToSign=listResults.FindAll(x => x.Reason=="");
			string refusal="";
			List<ProcNoteSignResult> listSigned=new List<ProcNoteSignResult>();
			if(!ProcedureNotesApi.IsSigner(signer.UserNum,apiSigner)) {
				refusal=ProcedureNotesApi.GetTextOtherSigner();
			}
			else if(listToSign.Count>0) {
				try {
					ProceduresArea.IsRouted();
					listSigned=ProcedureNotesApi.SignAsStored(listToSign.Select(x => x.ProcNum).ToList(),funcSign,apiSigner:apiSigner);
				}
				catch(Api.ApiException ex) {
					refusal=ProcedureCalls.GetUserText(ex);
				}
			}
			foreach(ProcNoteSignResult signResult in listToSign) {
				ProcNoteSignResult? signResultApi=listSigned.Find(x => x.ProcNum==signResult.ProcNum);
				signResult.IsSigned=signResultApi?.IsSigned??false;
				signResult.Reason=signResultApi?.Reason??refusal;
			}
			return listResults;
		}
		#endregion With the database
	}
}
