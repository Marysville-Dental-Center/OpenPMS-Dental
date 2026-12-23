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
		///<summary>The user has said already that another user's signature may go.</summary>
		public bool IsSignatureClearedConfirmed { get; set; }

		///<summary>Whether there is nothing to save.</summary>
		public bool IsEmpty => Note==null && ProcNums==null && ProcDate==null && ProvNum==null && !IsLocked && Signature==null && Signature2==null;
	}

	public static class GroupNotesApi {
		///<summary>Stores the group note a window made (its ProcNum is PROCNUM_UNSAVED until now), with its procedures. The practice's setting to join the
		///procedures' notes empties theirs. Its number and note are put into it.</summary>
		public static void Create(Procedure procedureGroup,List<long> listProcNums,bool isLocked,ProcNoteSignature? procNoteSignature) {
			ProcedureGroupNoteNew procedureGroupNoteNew=new ProcedureGroupNoteNew {
				PatNum=procedureGroup.PatNum,
				ProcNums=listProcNums,
				Note=procedureGroup.Note??"",
				ProcDate=DateOnly.FromDateTime(procedureGroup.ProcDate),
				ProvNum=procedureGroup.ProvNum,
				ClinicNum=procedureGroup.ClinicNum,
				IsLocked=isLocked ? true : (bool?)null,
				Signature=procNoteSignature,
			};
			TakeStored(procedureGroup,ProcedureCalls.Save<ProcedureGroupNote>(procedureGroup,ApiOperations.CreateProcedureGroupNote,
				ProcedureCalls.ToBody(procedureGroupNoteNew),isCreating:true).Value!);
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
				ProcedureCalls.Path("ProcNum",procedureGroup.ProcNum)).Value!);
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
