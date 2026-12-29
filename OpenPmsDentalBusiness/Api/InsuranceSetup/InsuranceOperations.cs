// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 5): the operations insurance setup and fees call, which the server must list all before the area is
// served, and its feature.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class InsuranceOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/insplans";
		public const string FeatureInsuranceSetupArea="InsuranceSetupArea";
		///<summary>The API keeps Benefit.YearlyMaximum (docs/specs/yearly-maximum-mark.md, section 7).</summary>
		public const string FeatureYearlyMaximum="BenefitYearlyMaximum";

		///<summary>The area's rows (tools/api-client/rows.txt).</summary>
		public static IReadOnlyList<ApiRowTable> Tables { get; }=new[] { ApiRowTables.Get<InsPlan>(),ApiRowTables.Get<InsSub>(),ApiRowTables.Get<PatPlan>(),ApiRowTables.Get<Benefit>(),
			ApiRowTables.Get<SubstitutionLink>(),ApiRowTables.Get<Carrier>(),ApiRowTables.Get<Fee>(),ApiRowTables.Get<FeeSched>(),ApiRowTables.Get<FeeSchedGroup>(),ApiRowTables.Get<FeeSchedNote>(),
			ApiRowTables.Get<DiscountPlan>(),ApiRowTables.Get<DiscountPlanSub>(),ApiRowTables.Get<CovCat>(),ApiRowTables.Get<CovSpan>(),ApiRowTables.Get<InsFilingCode>(),
			ApiRowTables.Get<InsFilingCodeSubtype>(),ApiRowTables.Get<ElectID>(),ApiRowTables.Get<InsPending>(),ApiRowTables.Get<InsVerify>(),ApiRowTables.Get<ClaimFormItem>(),
			ApiRowTables.Get<ClaimForm>() };

		///<summary>What the area calls beside its plain rows.</summary>
		private static readonly ApiOperation[] _arrayOperations=new[] {
			//Plans, subscriptions and coverage
			ApiOperations.GetInsPlanEdit,ApiOperations.SaveInsPlanEdit,ApiOperations.AddPatientInsurance,ApiOperations.CancelNewInsPlanEdit,ApiOperations.CoverPatients,
			ApiOperations.AddSuperFamilyInsurance,ApiOperations.CopyCoverageToClone,ApiOperations.RepairInsSubPlan,
			ApiOperations.MergeInsPlans,ApiOperations.MoveInsPlanSubscribers,ApiOperations.GetInsPlanMoveRun,ApiOperations.HideUnusedInsPlans,ApiOperations.ChangeInsPlansFeeSched,
			ApiOperations.ChangeInsPlansPlanType,ApiOperations.SetAllInsPlans,ApiOperations.SetAllInsSubsAssignBen,
			//Carriers
			ApiOperations.FindOrCreateCarrier,ApiOperations.CombineCarriers,
			//Fees
			ApiOperations.SaveFees,ApiOperations.LogFeeWindowOpened,ApiOperations.StartFeeToolRun,ApiOperations.GetFeeToolRun,ApiOperations.CancelFeeToolRun,ApiOperations.SaveFeeSchedGroup,
			ApiOperations.ReorderFeeScheds,ApiOperations.CleanUpFeeScheds,ApiOperations.HideUnusedFeeScheds,ApiOperations.GenerateAllowedFeeScheds,
			//Discount plans, verification and the setup lists
			ApiOperations.SaveDiscountPlanSub,ApiOperations.DropDiscountPlanSub,ApiOperations.MergeDiscountPlans,
			ApiOperations.AssignInsVerifies,ApiOperations.VerifyInsVerify,ApiOperations.ClearExpiredInsVerifies,ApiOperations.SaveInsBlueBookRules,
			ApiOperations.ReorderCovCats,ApiOperations.ResetCovCats,ApiOperations.ReorderInsFilingCodes,ApiOperations.UpsertElectIDs,ApiOperations.MarkElectIDsMedicaid,
			ApiOperations.GetClaimFormWhole,ApiOperations.SaveClaimForm,ApiOperations.DeleteClaimForm,ApiOperations.ReassignClaimForm,
			ApiOperations.GetClearinghouseEdit,ApiOperations.SaveClearinghouse,ApiOperations.DeleteClearinghouse,
			//Imports and maintenance
			ApiOperations.ConvertInsPending,ApiOperations.ImportInsPlanMember,ApiOperations.ApplyTrojanPlan,ApiOperations.DropTrojanPlan,
			ApiOperations.ImportCanadianCarriers,ApiOperations.RunInsuranceMaintenanceCheck,
		};

		///<summary>The rows saved one by one: every operation of the first, and of the others only those the program calls.</summary>
		private static readonly ApiOperation[] _arrayOperationsOfRows=new[] { ApiRowTables.Get<Carrier>(),ApiRowTables.Get<Fee>(),ApiRowTables.Get<FeeSched>(),ApiRowTables.Get<FeeSchedNote>(),
			ApiRowTables.Get<CovCat>(),ApiRowTables.Get<CovSpan>(),ApiRowTables.Get<InsFilingCode>(),ApiRowTables.Get<InsFilingCodeSubtype>(),ApiRowTables.Get<ElectID>(),ApiRowTables.Get<InsPending>(),
			ApiRowTables.Get<DiscountPlan>() }.SelectMany(x => x.GetOperations())
			.Concat(new[] { ApiRowTables.Get<InsPlan>().Get!,ApiRowTables.Get<InsPlan>().Delete!,ApiRowTables.Get<InsSub>().Get!,ApiRowTables.Get<InsSub>().Delete!,
				ApiRowTables.Get<PatPlan>().Get!,ApiRowTables.Get<PatPlan>().Update!,ApiRowTables.Get<PatPlan>().Delete!,ApiRowTables.Get<FeeSchedGroup>().Get!,
				ApiRowTables.Get<FeeSchedGroup>().Delete! }).ToArray();

		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Concat(_arrayOperationsOfRows).Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words (the service's docs/core-writes.md), which are then
		///shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId);
		}
	}
}
