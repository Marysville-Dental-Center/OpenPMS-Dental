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

	///<summary>A signature that a Topaz pad or the digital signature made, encrypted on this computer with the key text the note will have.</summary>
	public sealed class ProcNoteSignatureMade {
		public string KeyText { get; }
		public string Signature { get; }
		public bool IsTopaz { get; }

		public ProcNoteSignatureMade(string keyText,string signature,bool isTopaz) {
			KeyText=keyText;
			Signature=signature;
			IsTopaz=isTopaz;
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

		///<summary>Adds text to a locked note as the signed-in user: the API writes the line with the time and the user above it. saved: the window's own object, for a try
		///whose answer was lost. Returns the note as it is now. Throws ApiException.</summary>
		public static Procedure Append(object saved,long procNum,string text,ProcNoteSignature? procNoteSignature) {
			ProcNoteSaved procNoteSaved=Send(saved,procNum,new SaveProcedureNoteRequest { Note=text,AppendNote=true,Signature=procNoteSignature });
			return ToProcedure(procNum,procNoteSaved.ProcNote);
		}

		///<summary>As Append, signed with a signature this computer encrypts (a pad's, or a digital one) with the key text of the note as it will be, which the API gives and
		///takes back for 15 minutes. A note that changed in between is refused (signature_stale). funcSign: as SignAsStored's.</summary>
		public static Procedure AppendSigned(object saved,long procNum,string text,Func<string,(string signature,bool isTopaz)> funcSign) {
			JsonObject jsonObjectKey=ProcedureCalls.Send<JsonObject>(new ApiCall(ApiOperations.GetAppendedNoteSignatureKey) { PathValues=ProcedureCalls.Path("ProcNum",procNum),
				Body=new JsonObject { ["Note"]=text } }).Value!;
			(string signature,bool isTopaz)=funcSign((string?)jsonObjectKey["KeyText"]??"");
			if(string.IsNullOrEmpty(signature)) {
				throw new ApiException(ApiOperations.GetAppendedNoteSignatureKey.OperationId,0,"no_signature","",Lans.g(LAN,"The signature could not be saved."));
			}
			JsonObject body=ProcedureCalls.ToBody(new SaveProcedureNoteRequest { Note=text,AppendNote=true,ProcNoteNumSeen=SetupListsApi.GetLong(jsonObjectKey["ProcNoteNum"]),
				DeviceSignature=new ProcNoteDeviceSignature { Signature=signature,SigIsTopaz=isTopaz } });
			body["AppendedAt"]=jsonObjectKey["AppendedAt"]?.DeepClone();
			//A try whose answer was lost made another key text and signature: its Idempotency-Key goes with this one, so that the text is never added twice.
			ProcNoteSaved procNoteSaved=ProcedureCalls.Save<ProcNoteSaved>(saved,ApiOperations.SaveProcedureNote,body,null,ProcedureCalls.Path("ProcNum",procNum),
				isCreating:true).Value!;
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
		///<summary>Whether a note or signature of userNum can be sent: the signed-in user's, or that of who signed in with Change User (apiSigner).</summary>
		public static bool IsSigner(long userNum,ApiSigner? apiSigner) {
			return userNum==(apiSigner?.UserNum??Security.CurUser?.UserNum??0);
		}

		public static string GetTextOtherSigner() {
			return Lans.g(LAN,"The user who signs is not signed in to the OpenPMS API. Click Change User and sign in again.");
		}

		///<summary>A signature box that was emptied: the API takes the signature away and keeps the text.</summary>
		public static ProcNoteSignature MakeEmptied() {
			return new ProcNoteSignature();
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

		///<summary>The key text a note will have once it is stored, for a signature that this computer encrypts while its window is still open: the text as the save stores it.</summary>
		public static string GetKeyTextToStore(string note,long userNum) {
			return Procedures.GetSignatureKeyData(new Procedure { Note=DataConnectionBase.SOut.StringNote(note),UserNum=userNum });
		}

		///<summary>Puts a signature made before the procedure was stored (GetKeyTextToStore) on the note row that the save wrote. Not signed when the note was stored with another
		///key than the one signed: a signature never goes on a text it was not made for. apiSigner: who signs, null for the signed-in user. Does not throw for a refusal.</summary>
		public static ProcNoteSignResult SignAsMade(long procNum,ProcNoteSignatureMade procNoteSignatureMade,ApiSigner? apiSigner,bool isLocked) {
			bool isOtherText=false;
			ProcNoteSignResult procNoteSignResult;
			try {
				procNoteSignResult=SignAsStored(new List<long> { procNum },keyText => {
					isOtherText=keyText!=procNoteSignatureMade.KeyText;
					return isOtherText ? ("",false) : (procNoteSignatureMade.Signature,procNoteSignatureMade.IsTopaz);
				},apiSigner:apiSigner,isSameSave:true,isLocked:isLocked)[0];
			}
			catch(ApiException ex) {
				return new ProcNoteSignResult { ProcNum=procNum,Reason=ProcedureCalls.GetUserText(ex) };
			}
			if(isOtherText) {
				procNoteSignResult.Reason=Lans.g(LAN,"The note was stored with another text than the one signed.");
			}
			return procNoteSignResult;
		}

		///<summary>Signs the newest note of each procedure as it is stored, by a signature this computer encrypts with the note's key text (a Topaz pad's, a digital
		///one, or one drawing for many notes). funcSign: the encrypted signature for a key text and whether it is a Topaz one. box 2: a group note's second
		///signature. apiSigner: who signs, null for the signed-in user. isSameSave: the notes were stored a moment ago by the same save, whose rows take the signatures. isLocked:
		///each completed procedure is locked as it is signed. Returns for each whether it was signed, or why not, as ProcNoteEditing.Sign does. Throws when the
		///API cannot be used.</summary>
		public static List<ProcNoteSignResult> SignAsStored(List<long> listProcNums,Func<string,(string signature,bool isTopaz)> funcSign,int box=1,ApiSigner? apiSigner=null,
			bool isSameSave=false,bool isLocked=false)
		{
			List<ProcNoteSignResult> listResults=listProcNums.Distinct().Select(x => new ProcNoteSignResult { ProcNum=x }).ToList();
			SignProcedureNotesRequest signProcedureNotesRequest=new SignProcedureNotesRequest { Signatures=new List<SignProcedureNotesRequestSignaturesItem>(),
				Box=box==1 ? (int?)null : box,IsSameSave=isSameSave ? true : (bool?)null,IsLocked=isLocked ? true : (bool?)null };
			foreach(ProcNoteSignResult signResult in listResults) {
				JsonObject jsonObjectKey;
				try {
					ApiCall apiCall=new ApiCall(ApiOperations.GetProcedureNoteSignatureKey) { PathValues=ProcedureCalls.Path("ProcNum",signResult.ProcNum),
						Query=box==1 ? null : new[] { new KeyValuePair<string,string>("Box",ProcedureCalls.ToText(box)) } };
					ApiSigner.Put(apiCall,apiSigner);
					jsonObjectKey=ProcedureCalls.Send<JsonObject>(apiCall).Value!;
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
				ProcedureCalls.ToBody(signProcedureNotesRequest),apiSigner:apiSigner).Value!;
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
