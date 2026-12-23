// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.9 and 4.5): procedures' notes through the OpenPMS API: a note saved or added to a locked one
// (saveProcedureNote), and notes signed as they are (signProcedureNotes). The API checks who may, asks about a newer note, alerts the signers whose signature
// went and writes the merge's log line.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What the user chose in the merge window for a newer note: sent with the save, so that the API writes the merge's log line. Immutable.</summary>
	public sealed class ProcNoteMergeSent {
		///<summary>The newest note row when the note was opened, 0 for none.</summary>
		public long ProcNoteNumSeen { get; }
		///<summary>The newer note the choice was made for.</summary>
		public long ProcNoteNumMerged { get; }
		public ProcNoteMergeChoice MergeChoice { get; }

		public ProcNoteMergeSent(long procNoteNumSeen,long procNoteNumMerged,ProcNoteMergeChoice procNoteMergeChoice) {
			ProcNoteNumSeen=procNoteNumSeen;
			ProcNoteNumMerged=procNoteNumMerged;
			MergeChoice=procNoteMergeChoice;
		}
	}

	public static class ProcedureNotesApi {
		private const string LAN="ProcNoteEditing";
		///<summary>Tests only: reads the newer note instead of the database.</summary>
		public static Func<long,ProcNote?>? FuncReadNewestOverride { get; set; }

		///<summary>ProcNoteEditing.Save through the API. The caller has asked already whether another user's signature may go. A refusal is returned, never thrown:
		///the row keeps what was typed.</summary>
		public static ProcNoteSaveResult Save(long procNum,ProcNote? procNoteAtLoad,string draft,ProcNoteMergeSent? procNoteMergeSent) {
			ProcNoteSaveResult result=new ProcNoteSaveResult();
			SaveProcedureNoteRequest saveProcedureNoteRequest=new SaveProcedureNoteRequest {
				Note=draft,
				ProcNoteNumSeen=procNoteMergeSent?.ProcNoteNumSeen??procNoteAtLoad?.ProcNoteNum??0,
				MergeChoice=procNoteMergeSent?.MergeChoice.ToString(),
				ProcNoteNumMerged=procNoteMergeSent?.ProcNoteNumMerged,
				ConfirmSignaturesCleared=true,
			};
			if(procNoteMergeSent?.MergeChoice==ProcNoteMergeChoice.SaveMerged) {
				saveProcedureNoteRequest.NoteMerged=draft;//put together, and read by the user, in the merge window
			}
			ProcNoteSaved procNoteSaved;
			try {
				ProceduresArea.IsRouted();//throws when the API cannot be used
				procNoteSaved=Send(new object(),procNum,saveProcedureNoteRequest);
			}
			catch(ApiException ex) when(ex.Question?.Code==ProcedureCalls.CodeNoteMerge) {
				ProcNote? procNoteNewer=(FuncReadNewestOverride??ProcNotes.GetNewestForProc)(procNum);
				result.Status=procNoteNewer==null ? ProcNoteSaveStatus.Refused : ProcNoteSaveStatus.MergeNeeded;
				result.Reason=ex.Question.Text;
				result.ProcNoteNewer=procNoteNewer;
				return result;
			}
			catch(ApiException ex) {
				result.Status=ex.Status==404 ? ProcNoteSaveStatus.Deleted : ex.Status==400 ? ProcNoteSaveStatus.Invalid : ProcNoteSaveStatus.Refused;
				result.Reason=ex.Status==404 ? Lans.g(LAN,"The procedure was deleted by another user.") : ProcedureCalls.GetUserText(ex);
				return result;
			}
			result.Status=procNoteSaved.Saved ? ProcNoteSaveStatus.Saved : ProcNoteSaveStatus.NothingToSave;
			result.Procedure=ToProcedure(procNum,procNoteSaved.ProcNote);
			return result;
		}

		///<summary>Adds text to a locked note: the API writes the line with the time and the user above it. saved: the window's own object, for a try whose answer
		///was lost. Returns the note as it is now. Throws ApiException.</summary>
		public static Procedure Append(object saved,long procNum,string text,ProcNoteSignature? procNoteSignature) {
			ProcNoteSaved procNoteSaved=Send(saved,procNum,new SaveProcedureNoteRequest { Note=text,AppendNote=true,Signature=procNoteSignature });
			return ToProcedure(procNum,procNoteSaved.ProcNote);
		}

		private static ProcNoteSaved Send(object saved,long procNum,SaveProcedureNoteRequest saveProcedureNoteRequest) {
			return ProcedureCalls.Save<ProcNoteSaved>(saved,ApiOperations.SaveProcedureNote,ProcedureCalls.ToBody(saveProcedureNoteRequest),null,
				ProcedureCalls.Path("ProcNum",procNum)).Value!;
		}

		private static Procedure ToProcedure(long procNum,ApiProcNote? apiProcNote) {
			return new Procedure { ProcNum=procNum,PatNum=apiProcNote?.PatNum??0,Note=apiProcNote?.Note??"",UserNum=apiProcNote?.UserNum??0,
				Signature=apiProcNote?.Signature??"",SigIsTopaz=apiProcNote?.SigIsTopaz??false,UserNum2=apiProcNote?.UserNum2??0,
				Signature2=apiProcNote?.Signature2??"",SigIsTopaz2=apiProcNote?.SigIsTopaz2??false };
		}

		#region Signatures
		///<summary>Whether userNum may sign here: the API stores a signature as the signed-in user's, so another user signs in to the program first.</summary>
		public static bool IsSigner(long userNum) {
			return userNum==(Security.CurUser?.UserNum??0);
		}

		public static string GetTextOtherSigner() {
			return Lans.g(LAN,"Only the user logged on to the program can sign here. Another user logs on first.");
		}

		///<summary>The pen strokes of a signature drawn in the box, as the API takes them; null when nothing is drawn, or when it is no drawing (a Topaz pad's or a
		///digital signature), which is made with SignAsStored.</summary>
		public static ProcNoteSignature? ToSignature(OpenPmsDental.UI.SignatureBoxWrapper signatureBoxWrapper) {
			List<List<PointF>>? listStrokes=signatureBoxWrapper.GetStrokes(out SizeF sizeBox);
			if(listStrokes==null || listStrokes.Count==0) {
				return null;
			}
			return new ProcNoteSignature {
				Strokes=listStrokes.Select(x => x.Select(y => new List<decimal> { ToCoordinate(y.X),ToCoordinate(y.Y) }).ToList()).ToList(),
				BoxWidth=(decimal)sizeBox.Width,BoxHeight=(decimal)sizeBox.Height,
			};
		}

		///<summary>A point just outside the box, which a pen can reach, is on its edge.</summary>
		private static decimal ToCoordinate(float value) {
			return Math.Round((decimal)Math.Clamp(value,0f,100000f),1);
		}

		///<summary>Signs the newest note of each procedure as it is stored, by a signature this computer encrypts with the note's key text (a Topaz pad's, a digital
		///one, or one drawing for many notes). funcSign: the encrypted signature for a key text and whether it is a Topaz one. box 2: a group note's second
		///signature. Returns for each whether it was signed, or why not, as ProcNoteEditing.Sign does. Throws when the API cannot be used.</summary>
		public static List<ProcNoteSignResult> SignAsStored(List<long> listProcNums,Func<string,(string signature,bool isTopaz)> funcSign,int box=1) {
			List<ProcNoteSignResult> listResults=listProcNums.Distinct().Select(x => new ProcNoteSignResult { ProcNum=x }).ToList();
			SignProcedureNotesRequest signProcedureNotesRequest=new SignProcedureNotesRequest { Signatures=new List<SignProcedureNotesRequestSignaturesItem>(),
				Box=box==1 ? (int?)null : box };
			foreach(ProcNoteSignResult signResult in listResults) {
				JsonObject jsonObjectKey;
				try {
					jsonObjectKey=ProcedureCalls.Send<JsonObject>(new ApiCall(ProceduresArea.GetProcedureNoteSignatureKey) {
						PathValues=ProcedureCalls.Path("ProcNum",signResult.ProcNum),
						Query=box==1 ? null : new[] { new KeyValuePair<string,string>("Box",ProcedureCalls.ToText(box)) } }).Value!;
				}
				catch(ApiException ex) when(ex.Status==404 || ex.Status==409) {
					signResult.Reason=ex.Status==404 ? Lans.g(LAN,"The procedure was deleted by another user.") : ProcedureCalls.GetUserText(ex);
					continue;
				}
				string keyText=(string?)jsonObjectKey["KeyText"]??"";
				(string signature,bool isTopaz)=funcSign(keyText);
				if(string.IsNullOrEmpty(signature)) {
					signResult.Reason=Lans.g(LAN,"The signature could not be saved.");
					continue;
				}
				signProcedureNotesRequest.ProcNums.Add(signResult.ProcNum);
				signProcedureNotesRequest.Signatures.Add(new SignProcedureNotesRequestSignaturesItem { ProcNum=signResult.ProcNum,
					ProcNoteNum=SetupListsApi.GetLong(jsonObjectKey["ProcNoteNum"]),Signature=signature,SigIsTopaz=isTopaz });
			}
			if(signProcedureNotesRequest.ProcNums.Count==0) {
				return listResults;
			}
			ProcNotesSigned procNotesSigned=ProcedureCalls.Save<ProcNotesSigned>(new object(),ApiOperations.SignProcedureNotes,
				ProcedureCalls.ToBody(signProcedureNotesRequest)).Value!;
			foreach(ProcNoteSignResult signResult in listResults.Where(x => signProcedureNotesRequest.ProcNums.Contains(x.ProcNum))) {
				ProcNotesSignedSkippedItem? procNotesSignedSkippedItem=procNotesSigned.Skipped.Find(x => x.ProcNum==signResult.ProcNum);
				signResult.IsSigned=procNotesSignedSkippedItem==null;
				signResult.Reason=procNotesSignedSkippedItem?.Detail??"";
			}
			return listResults;
		}
		#endregion Signatures
	}
}
