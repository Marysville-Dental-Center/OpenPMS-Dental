// MA-ROUTE-PROC (docs/specs/api-procedures.md, sections 5 and 7): the procedures area through the OpenPMS API: whether it is routed, the operations its
// saves call, and those the generated client does not have yet, written here as the specification has them (b6429d1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Procs {
	///<summary>The procedures area (ApiArea.Procedures): procedures, their notes, group notes, multi-visit groups, orthodontic cases, procedure codes and code
	///groups. Its estimates are written by the API inside each save, whoever sends the claims.</summary>
	public static class ProceduresArea {
		///<summary>Where the capabilities list the area's feature, which says the API does every write of it.</summary>
		public const string ResourcePath="/procedurelogs";
		public const string FeatureProceduresArea="ProceduresArea";

		#region To be generated: tools/api-client/operations.txt does not name these yet
		public static ApiOperation InvalidateProcedure { get; }=new ApiOperation("invalidateProcedure","POST","/procedurelogs/{ProcNum}/Invalidate","1.0",needsToken:true,
			takesIdempotencyKey:true,requiresIfMatch:true,permission:"ProcCompleteStatusEdit,ProcExistingEdit",typeRequest:null,typeResponse:null);
		public static ApiOperation GetProcedureNoteSignatureKey { get; }=new ApiOperation("getProcedureNoteSignatureKey","GET","/procedurelogs/{ProcNum}/SignatureKey","1.0",
			needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"ProcedureNoteFull,ProcedureNoteUser",typeRequest:null,
			typeResponse:typeof(JsonObject));
		public static ApiOperation GetOrthoCase { get; }=new ApiOperation("getOrthoCase","GET","/orthocases/{OrthoCaseNum}","1.0",needsToken:true,takesIdempotencyKey:false,
			requiresIfMatch:false,permission:"AccountModule,ChartModule",typeRequest:null,typeResponse:typeof(ApiOrthoCase));
		public static ApiOperation GetAppointment { get; }=new ApiOperation("getAppointment","GET","/appointments/{AptNum}","1.0",needsToken:true,takesIdempotencyKey:false,
			requiresIfMatch:false,permission:"AppointmentsModule",typeRequest:null,typeResponse:typeof(JsonObject));
		#endregion To be generated

		///<summary>What the area calls beside its plain rows; the server must list them all.</summary>
		private static readonly ApiOperation[] _arrayOperations=new[] {
			ProcedureTables.Procedure.Get!,ApiOperations.SaveProcedure,ApiOperations.CreateProcedures,ApiOperations.DeleteProcedure,InvalidateProcedure,
			ApiOperations.ChangeProcedureStatuses,GetAppointment,ApiOperations.CompleteAppointment,ApiOperations.DeleteProcedures,ApiOperations.UpdateProcedures,ApiOperations.SaveProcedureNote,
			ApiOperations.SignProcedureNotes,GetProcedureNoteSignatureKey,
			ApiOperations.SetProceduresCpoe,ApiOperations.LockProcedures,
			ApiOperations.CreateProcedureGroupNote,ApiOperations.UpdateProcedureGroupNote,ApiOperations.DeleteProcedureGroupNote,
			ApiOperations.GroupProcMultiVisits,ApiOperations.UngroupProcMultiVisits,
			ApiOperations.DiscountProcedures,ApiOperations.UpdateTreatPlanFees,
			GetOrthoCase,ApiOperations.SaveOrthoCase,ApiOperations.ActivateOrthoCase,ApiOperations.DeleteOrthoCase,
			ApiOperations.ResetCodeGroups,ApiOperations.ApplyProcedureCodeImport,ApiOperations.ClearTCodes,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Concat(new[] { ProcedureTables.Code,ProcedureTables.ProcCodeNote }
			.SelectMany(x => x.GetOperations())).Concat(new[] { ProcedureTables.CodeGroup.GetAll!,ProcedureTables.CodeGroup.ReplaceAll! })
			.Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words (the service's docs/core-writes.md), which are then
		///shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId);
		}

		///<summary>Whether the area is saved through the API in this build, without asking whether it answers now: for a window that opens, and for what is not
		///a save. A save asks IsRouted.</summary>
		public static bool IsOn() {
			return ApiRouting.FuncIsRoutedOverride!=null ? ApiRouting.FuncIsRoutedOverride(ApiArea.Procedures)
				: ApiRouting.AreasInThisBuild.Contains(ApiArea.Procedures);
		}

		///<summary>Whether a save goes to the API. Throws ApiAreaUnavailableException when it cannot be used: nothing is then written directly.</summary>
		public static bool IsRouted() {
			return ApiRouting.IsRouted(ApiArea.Procedures);
		}

		///<summary>First in a writer that no routed path calls (Procedures.Insert, Update, Delete, ...): were it called, it would write beside the API, so it stops
		///and names itself.</summary>
		public static void CheckDirect(string method) {
			if(IsOn()) {
				throw new InvalidOperationException(method+" writes the database, and procedures are saved through the OpenPMS API.");
			}
		}
	}
}
