// MA-ROUTE-TP (docs/specs/api-treatment-plans.md, section 5): the operations the treatment plans area calls, which the server must list all before the area is
// served, and its feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TreatPlansArea {
	public static class TreatPlanOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/treatplans";
		public const string FeatureTreatmentPlansArea="TreatmentPlansArea";

		private static readonly ApiOperation[] _arrayOperations=new[] {
			ApiOperations.ListTreatPlans,ApiOperations.SynchronizeTreatPlans,ApiOperations.CreateTreatPlan,ApiOperations.SaveTreatPlanEdit,ApiOperations.UpdateTreatPlan,
			ApiOperations.DeleteTreatPlan,ApiOperations.SetTreatPlanPriorities,ApiOperations.ReplaceTreatPlanNotes,ApiOperations.SaveTreatPlan,ApiOperations.SignTreatPlan,
			ApiOperations.RunTreatPlansMaintenanceCheck,ApiRowTables.Get<TreatPlan>().Get!,
			ApiRowTables.Get<ProcTP>().Get!,ApiRowTables.Get<ProcTP>().Update!,ApiRowTables.Get<ProcTP>().Delete!,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words (the service's docs/core-writes.md), which are then
		///shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId);
		}
	}
}
