// MA-ROUTE-APPT (docs/specs/api-appointments.md, sections 5 and 7): the appointments area through the OpenPMS API: its feature, the operations its saves call, and
// the reads the generated client does not have yet, written here as the specification has them (682c7be).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/appointments";
		public const string FeatureAppointmentsArea="AppointmentsArea";

		#region To be generated: tools/api-client/operations.txt does not name these yet
		public static ApiOperation GetScheduleDay { get; }=new ApiOperation("getScheduleDay","GET","/schedules/Day","1.0",needsToken:true,takesIdempotencyKey:false,
			requiresIfMatch:false,permission:"AppointmentsModule,Schedules",typeRequest:null,typeResponse:typeof(JsonObject));
		public static ApiOperation GetScheduleBlock { get; }=new ApiOperation("getScheduleBlock","GET","/schedules/{ScheduleNum}/Block","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,Schedules",typeRequest:null,typeResponse:typeof(JsonObject));
		public static ApiOperation GetApptViewWhole { get; }=new ApiOperation("getApptViewWhole","GET","/apptviews/{ApptViewNum}/Whole","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject));
		public static ApiOperation GetLabCaseWhole { get; }=new ApiOperation("getLabCaseWhole","GET","/labcases/{LabCaseNum}/Whole","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"AppointmentsModule,ChartModule,TPModule",typeRequest:null,typeResponse:typeof(JsonObject));
		public static ApiOperation GetLaboratoryWhole { get; }=new ApiOperation("getLaboratoryWhole","GET","/laboratories/{LaboratoryNum}/Whole","1.0",needsToken:true,
			takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:null,typeResponse:typeof(JsonObject));
		#endregion To be generated

		///<summary>The area's plain rows and lists saved whole.</summary>
		private static readonly Lazy<ApiRowTable[]> _lazyTables=new Lazy<ApiRowTable[]>(() => new[] { AppointmentTables.AppointmentRule });

		private static readonly Lazy<string[]> _lazyOperationIds=new Lazy<string[]>(() => new[] {
			//One appointment
			ApiOperations.GetAppointment,ApiOperations.SaveAppointmentEdit,ApiOperations.CancelNewAppointment,ApiOperations.MoveAppointment,
			ApiOperations.SchedulePlannedAppointment,ApiOperations.CreateRecallAppointment,ApiOperations.BreakAppointment,ApiOperations.UnscheduleAppointment,
			ApiOperations.ResizeAppointment,ApiOperations.ChangeAppointmentProvider,ApiOperations.SetAppointmentType,ApiOperations.SetAppointmentField,
			ApiOperations.ConfirmAppointment,ApiOperations.CompleteAppointment,
			//Several
			ApiOperations.DeleteAppointments,ApiOperations.ConfirmAppointments,ApiOperations.SetAppointmentsPriority,ApiOperations.LockAllAppointmentTimes,
			ApiOperations.SetPlannedAppointmentsDone,ApiOperations.ReorderPlannedAppointments,ApiOperations.SyncAppointmentInsPlans,
			ApiOperations.RefreshAppointmentDescriptions,
			//Hours and blockouts
			GetScheduleDay,ApiOperations.SaveScheduleDay,ApiOperations.ClearSchedules,ApiOperations.CopySchedules,GetScheduleBlock,ApiOperations.CreateBlockout,
			ApiOperations.UpdateBlockout,ApiOperations.MoveBlockout,ApiOperations.DeleteBlockout,ApiOperations.LogBlockoutCopied,ApiOperations.ClearBlockouts,
			ApiOperations.CopyBlockouts,
			//Views, operatories, types and laboratories
			GetApptViewWhole,ApiOperations.SaveApptView,ApiOperations.CopyApptView,ApiOperations.DeleteApptView,ApiOperations.ReorderApptViews,
			ApiOperations.SetUserApptView,AppointmentTables.Operatory.GetAll!,AppointmentTables.Operatory.ReplaceAll!,ApiRowTables.Get(typeof(AppointmentType)).GetAll!,
			ApiRowTables.Get(typeof(AppointmentType)).ReplaceAll!,GetLabCaseWhole,ApiOperations.SaveLabCase,ApiOperations.DeleteLabCase,
			ApiOperations.AttachLabCases,GetLaboratoryWhole,ApiOperations.SaveLaboratory,ApiOperations.DeleteLaboratory,
		}.Concat(_lazyTables.Value.SelectMany(x => x.GetOperations())).Select(x => x.OperationId).Distinct().ToArray());

		private static readonly Lazy<HashSet<string>> _lazyWithWords=new Lazy<HashSet<string>>(() => new HashSet<string>(OperationIds,StringComparer.Ordinal));

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds => _lazyOperationIds.Value;

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words, which are then shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _lazyWithWords.Value.Contains(operationId);
		}
	}
}
