// MA-ROUTE-PROC (docs/specs/api-procedures.md, 3.9, 3.10 and 4.4): group notes (createProcedureGroupNote, updateProcedureGroupNote,
// deleteProcedureGroupNote) and multi-visit groups (groupProcMultiVisits, ungroupProcMultiVisits) through the OpenPMS API. The API writes the links before it
// seals a signature over their numbers, empties the notes copied into a new group note, asks about a newer note, alerts and logs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>What the Group Note window saves. Null: not changed.</summary>
	public sealed class GroupNoteSave {
		public string? Note { get; set; }
		///<summary>The attached procedures, all of them.</summary>
		public List<long>? ProcNums { get; set; }
		public DateTime? ProcDate { get; set; }
		public long? ProvNum { get; set; }
		public bool IsLocked { get; set; }
		///<summary>A signature with no strokes removes the one there is.</summary>
		public ProcNoteSignature? Signature { get; set; }
		public ProcNoteSignature? Signature2 { get; set; }
		public long? ProcNoteNumSeen { get; set; }
		public ProcNoteMergeSent? ProcNoteMergeSent { get; set; }
		///<summary>Who makes each signature, null for the signed-in user (Change User).</summary>
		public ApiSigner? Signer { get; set; }
		public ApiSigner? Signer2 { get; set; }
		///<summary>As the window opened with it: its ETag goes with the save (ETags), and a date, provider or lock changed elsewhere since refuses it. Null: not
		///checked.</summary>
		public Procedure? ProcedureGroupOld { get; set; }
		///<summary>The user has said already that another user's signature may go.</summary>
		public bool IsSignatureClearedConfirmed { get; set; }

		///<summary>Whether there is nothing to save.</summary>
		public bool IsEmpty => Note==null && ProcNums==null && ProcDate==null && ProvNum==null && !IsLocked && Signature==null && Signature2==null;
	}

	public static class GroupNotesApi {
		///<summary>Stores the group note a window made (its ProcNum is PROCNUM_UNSAVED until now), with its procedures and signatures. With the practice's setting to join
		///the procedures' notes, listProcNumsJoined are those whose notes went into it: theirs are emptied, of those still attached and not signed. Its number and note
		///are put into it. apiSigner, apiSigner2: who makes each signature, null for the signed-in user. listProcNumsAtOpen: the procedures its window opened with, so that a
		///date, provider or procedure changed since is in the Audit Trail. funcAskAgain: asked whether it is the same one as a group note with the same text for the same procedures, whose window got no answer
		///and was closed. That one is kept as it was, with its signature.</summary>
		public static void Create(Procedure procedureGroup,List<long> listProcNums,List<long> listProcNumsJoined,bool isLocked,ProcNoteSignature? procNoteSignature,
			ProcNoteSignature? procNoteSignature2=null,ApiSigner? apiSigner=null,ApiSigner? apiSigner2=null,List<long>? listProcNumsAtOpen=null,Func<ApiQuestion,string?>? funcAskAgain=null)
		{
			ProcedureGroupNoteNew procedureGroupNoteNew=new ProcedureGroupNoteNew {
				PatNum=procedureGroup.PatNum,
				ProcNums=listProcNums,
				ProcNumsJoined=listProcNumsJoined,
				ProcNumsAtOpen=listProcNumsAtOpen,
				Note=procedureGroup.Note??"",
				ProcDate=DateOnly.FromDateTime(procedureGroup.ProcDate),
				ProvNum=procedureGroup.ProvNum,
				ClinicNum=procedureGroup.ClinicNum,
				IsLocked=isLocked ? true : (bool?)null,
				Signature=procNoteSignature,
			};
			JsonObject body=ProcedureCalls.ToBody(procedureGroupNoteNew);
			if(procNoteSignature2!=null) {
				body["Signature2"]=ProcedureCalls.ToBody(procNoteSignature2);
			}
			TakeStored(procedureGroup,ProcedureCalls.Save<ProcedureGroupNote>(procedureGroup,ApiOperations.CreateProcedureGroupNote,body,isCreating:true,
				apiSigner:apiSigner,apiSigner2:apiSigner2,funcTextOfClick:() => Lans.g("EnteredAgain","The group note for these procedures"),
				funcIsThere:x => ProcedureSaves.IsThere(x.ProcNum),funcAskAgain:funcAskAgain,
				keyOfClick:ProcedureCalls.ToText(procedureGroup.PatNum)+" "+string.Join(",",listProcNums.OrderBy(x => x).Select(ProcedureCalls.ToText))+" "+procedureGroup.Note).Value!);
		}

		///<summary>Saves what the Group Note window changed.</summary>
		public static void Save(Procedure procedureGroup,GroupNoteSave groupNoteSave,Func<ApiQuestion,string?>? funcAsk) {
			if(groupNoteSave.IsEmpty) {
				return;
			}
			ProcNoteMergeSent? procNoteMergeSent=groupNoteSave.ProcNoteMergeSent;
			ProcedureGroupNoteSave procedureGroupNoteSave=new ProcedureGroupNoteSave {
				Note=groupNoteSave.Note,
				ProcNums=groupNoteSave.ProcNums,
				ProcDate=groupNoteSave.ProcDate==null ? (DateOnly?)null : DateOnly.FromDateTime(groupNoteSave.ProcDate.Value),
				ProvNum=groupNoteSave.ProvNum,
				IsLocked=groupNoteSave.IsLocked ? true : (bool?)null,
				Signature=groupNoteSave.Signature,
				ProcNoteNumSeen=procNoteMergeSent?.ProcNoteNumSeen??groupNoteSave.ProcNoteNumSeen,
				MergeChoice=procNoteMergeSent?.MergeChoice.ToString(),
				ProcNoteNumMerged=procNoteMergeSent?.ProcNoteNumMerged,
				NoteMerged=procNoteMergeSent?.MergeChoice==ProcNoteMergeChoice.SaveMerged ? groupNoteSave.Note : null,
				ConfirmSignaturesCleared=groupNoteSave.IsSignatureClearedConfirmed ? true : (bool?)null,
			};
			JsonObject body=ProcedureCalls.ToBody(procedureGroupNoteSave);
			if(groupNoteSave.Signature2!=null) {
				body["Signature2"]=ProcedureCalls.ToBody(groupNoteSave.Signature2);
			}
			TakeStored(procedureGroup,ProcedureCalls.Save<ProcedureGroupNote>(procedureGroup,ApiOperations.UpdateProcedureGroupNote,body,funcAsk,
				ProcedureCalls.Path("ProcNum",procedureGroup.ProcNum),() => {
					if(groupNoteSave.ProcedureGroupOld!=null) {
						body["ETags"]=new JsonObject { [ProcedureCalls.ToText(procedureGroup.ProcNum)]=ProcedureSaves.ReadETag(procedureGroup,groupNoteSave.ProcedureGroupOld,body) };
					}
					return "";
				},apiSigner:groupNoteSave.Signer,apiSigner2:groupNoteSave.Signer2).Value!);
		}

		///<summary>Deletes the group note with its links, or invalidates a locked one.</summary>
		public static void Delete(long procNum,bool isInvalidating) {
			Dictionary<string,long> dictPath=ProcedureCalls.Path("ProcNum",procNum);
			ApiResponse<JsonObject> apiResponse=ProcedureCalls.Send<JsonObject>(new ApiCall(ApiRowTables.Get<Procedure>().Get!) { PathValues=dictPath });
			if(apiResponse.ETag=="") {
				throw ApiRowValues.MakeInvalidAnswer(ApiRowTables.Get<Procedure>().Get!.OperationId,"its ETag");
			}
			ProcedureCalls.Send<ApiEmpty>(new ApiCall(ApiOperations.DeleteProcedureGroupNote) { PathValues=dictPath,IfMatch=apiResponse.ETag,
				Query=isInvalidating ? new[] { new KeyValuePair<string,string>("Invalidate","true") } : null });
		}

		private static void TakeStored(Procedure procedureGroup,ProcedureGroupNote procedureGroupNote) {
			procedureGroup.ProcNum=procedureGroupNote.ProcNum;
			procedureGroup.ProvNum=procedureGroupNote.ProvNum??0;
			procedureGroup.ClinicNum=procedureGroupNote.ClinicNum??0;
			procedureGroup.ProcDate=procedureGroupNote.ProcDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			procedureGroup.IsLocked=procedureGroupNote.IsLocked??false;
			procedureGroup.Note=procedureGroupNote.Note;
			procedureGroup.UserNum=procedureGroupNote.UserNum??0;
			procedureGroup.UserNum2=procedureGroupNote.UserNum2??0;
			procedureGroup.IsNew=false;
		}

		#region Multi-visit groups
		///<summary>Makes one group of the procedures (two at least, in none yet), and tells the claims.</summary>
		public static void Group(List<Procedure> listProcedures) {
			ProcedureCalls.Save<ProcMultiVisitGroup>(listProcedures,ApiOperations.GroupProcMultiVisits,
				ProcedureCalls.ToBody(new ProcMultiVisitProcs { ProcNums=listProcedures.Select(x => x.ProcNum).ToList() }));
			ProcedureSaves.RefreshMultiVisits();
		}

		///<summary>Takes procedures out of their group; the group ends when one would be left.</summary>
		public static void Ungroup(List<long> listProcNums) {
			ProcedureCalls.Save<ProcMultiVisitGroup>(new object(),ApiOperations.UngroupProcMultiVisits,
				ProcedureCalls.ToBody(new ProcMultiVisitProcs { ProcNums=listProcNums }));
			ProcedureSaves.RefreshMultiVisits();
		}
		#endregion Multi-visit groups
	}
}
