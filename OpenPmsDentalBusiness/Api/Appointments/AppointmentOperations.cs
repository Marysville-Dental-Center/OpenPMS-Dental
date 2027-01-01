// MA-ROUTE-APPT (docs/specs/api-appointments.md, sections 5 and 7): the appointments area through the OpenPMS API: its feature, and the operations its saves
// call.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AppointmentsArea {
	public static class AppointmentOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/appointments";
		public const string FeatureAppointmentsArea="AppointmentsArea";

		///<summary>The area's plain rows and lists saved whole.</summary>
		private static readonly Lazy<ApiRowTable[]> _lazyTables=new Lazy<ApiRowTable[]>(() => new[] { ApiRowTables.Get<AppointmentRule>() });

		private static readonly Lazy<string[]> _lazyOperationIds=new Lazy<string[]>(() => new[] {
			//One appointment
			ApiOperations.GetAppointment,ApiOperations.GetAppointmentEdit,ApiOperations.SaveAppointmentEdit,ApiOperations.CancelNewAppointment,ApiOperations.CancelUnsavedAppointment,
			ApiOperations.MoveAppointment,
			ApiOperations.SchedulePlannedAppointment,ApiOperations.CreateRecallAppointment,ApiOperations.CreateFamilyRecallAppointments,ApiOperations.BreakAppointment,ApiOperations.UnscheduleAppointment,
			ApiOperations.ResizeAppointment,ApiOperations.ChangeAppointmentProvider,ApiOperations.SetAppointmentType,ApiOperations.SetAppointmentField,
			ApiOperations.ConfirmAppointment,ApiOperations.CompleteAppointment,
			//Several
			ApiOperations.DeleteAppointments,ApiOperations.ConfirmAppointments,ApiOperations.SetAppointmentsPriority,ApiOperations.LockAllAppointmentTimes,
			ApiOperations.SetPlannedAppointmentsDone,ApiOperations.ReorderPlannedAppointments,ApiOperations.SyncAppointmentInsPlans,
			ApiOperations.RefreshAppointmentDescriptions,
			//Hours and blockouts
			ApiOperations.GetScheduleDay,ApiOperations.SaveScheduleDay,ApiOperations.ClearSchedules,ApiOperations.CopySchedules,ApiOperations.GetScheduleBlock,ApiOperations.CreateBlockout,
			ApiOperations.UpdateBlockout,ApiOperations.MoveBlockout,ApiOperations.DeleteBlockout,ApiOperations.LogBlockoutCopied,ApiOperations.ClearBlockouts,
			ApiOperations.CopyBlockouts,ApiOperations.RemoveProvidersFromSchedule,ApiOperations.DeleteEmployee,
			//Views, operatories, types and laboratories
			ApiOperations.GetApptViewWhole,ApiOperations.SaveApptView,ApiOperations.CopyApptView,ApiOperations.DeleteApptView,ApiOperations.ReorderApptViews,
			ApiOperations.SetUserApptView,ApiRowTables.Get<Operatory>().GetAll!,ApiRowTables.Get<Operatory>().ReplaceAll!,ApiRowTables.Get(typeof(AppointmentType)).GetAll!,
			ApiRowTables.Get(typeof(AppointmentType)).ReplaceAll!,ApiOperations.GetLabCaseWhole,ApiOperations.SaveLabCase,ApiOperations.DeleteLabCase,
			ApiOperations.AttachLabCases,ApiOperations.GetLaboratoryWhole,ApiOperations.SaveLaboratory,ApiOperations.DeleteLaboratory,
			//Tools
			ApiOperations.MergeOperatories,ApiOperations.UpdateOperatoryAppointmentProviders,ApiOperations.RunAppointmentsMaintenanceCheck,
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
