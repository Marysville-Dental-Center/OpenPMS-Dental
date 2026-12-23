// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, section 5): the operations insurance setup and fees call, which the server must list all before the area is
// served, its feature, and those the generated client does not have yet, written here as the specification has them (682c7be).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class InsuranceOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/insplans";
		public const string FeatureInsuranceSetupArea="InsuranceSetupArea";

		#region To be generated: tools/api-client/operations.txt does not name these yet
		public static ApiOperation AddSuperFamilyInsurance { get; }=Post("addSuperFamilyInsurance","/patplans/AddSuperFamilyPlan","");
		public static ApiOperation CopyCoverageToClone { get; }=Post("copyCoverageToClone","/patplans/CopyToClone","PatientEdit");
		public static ApiOperation MarkElectIDsMedicaid { get; }=Post("markElectIDsMedicaid","/electids/MarkMedicaid","CarrierEdit");
		public static ApiOperation GetInsPlanMoveRun { get; }=Get("getInsPlanMoveRun","/insplans/MoveRuns/{RunNum}","InsPlanChangeSubsc",typeof(InsPlanMoveRun));
		public static ApiOperation GetClaimFormWhole { get; }=Get("getClaimFormWhole","/claimforms/{ClaimFormNum}/Whole","");
		public static ApiOperation GetClearinghouseEdit { get; }=Get("getClearinghouseEdit","/clearinghouses/{ClearinghouseNum}/Edit","Setup");
		#endregion To be generated

		private static ApiOperation Post(string operationId,string path,string permission) {
			return new ApiOperation(operationId,"POST",path,"1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:permission,
				typeRequest:typeof(JsonObject),typeResponse:typeof(JsonObject));
		}

		private static ApiOperation Get(string operationId,string path,string permission,Type? typeResponse=null) {
			return new ApiOperation(operationId,"GET",path,"1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:permission,
				typeRequest:null,typeResponse:typeResponse??typeof(JsonObject));
		}

		///<summary>What the area calls beside its plain rows.</summary>
		private static readonly ApiOperation[] _arrayOperations=new[] {
			//Plans, subscriptions and coverage
			ApiOperations.GetInsPlanEdit,ApiOperations.SaveInsPlanEdit,ApiOperations.AddPatientInsurance,ApiOperations.CancelNewInsPlanEdit,ApiOperations.CoverPatients,
			AddSuperFamilyInsurance,CopyCoverageToClone,ApiOperations.RepairInsSubPlan,
			ApiOperations.MergeInsPlans,ApiOperations.MoveInsPlanSubscribers,GetInsPlanMoveRun,ApiOperations.HideUnusedInsPlans,ApiOperations.ChangeInsPlansFeeSched,
			ApiOperations.ChangeInsPlansPlanType,ApiOperations.SetAllInsPlans,ApiOperations.SetAllInsSubsAssignBen,
			//Carriers
			ApiOperations.FindOrCreateCarrier,ApiOperations.CombineCarriers,
			//Fees
			ApiOperations.SaveFees,ApiOperations.StartFeeToolRun,ApiOperations.GetFeeToolRun,ApiOperations.CancelFeeToolRun,ApiOperations.SaveFeeSchedGroup,
			ApiOperations.ReorderFeeScheds,ApiOperations.CleanUpFeeScheds,ApiOperations.HideUnusedFeeScheds,ApiOperations.GenerateAllowedFeeScheds,
			//Discount plans, verification and the setup lists
			ApiOperations.SaveDiscountPlanSub,ApiOperations.DropDiscountPlanSub,ApiOperations.MergeDiscountPlans,
			ApiOperations.AssignInsVerifies,ApiOperations.VerifyInsVerify,ApiOperations.ClearExpiredInsVerifies,ApiOperations.SaveInsBlueBookRules,
			ApiOperations.ReorderCovCats,ApiOperations.ResetCovCats,ApiOperations.ReorderInsFilingCodes,ApiOperations.UpsertElectIDs,MarkElectIDsMedicaid,
			GetClaimFormWhole,ApiOperations.SaveClaimForm,ApiOperations.DeleteClaimForm,ApiOperations.ReassignClaimForm,
			GetClearinghouseEdit,ApiOperations.SaveClearinghouse,ApiOperations.DeleteClearinghouse,
			//Imports and maintenance
			ApiOperations.ConvertInsPending,ApiOperations.ImportInsPlanMember,ApiOperations.ApplyTrojanPlan,ApiOperations.DropTrojanPlan,
			ApiOperations.ImportCanadianCarriers,ApiOperations.RunInsuranceMaintenanceCheck,
		};

		///<summary>The rows saved one by one: every operation of the first, and of the others only those the program calls.</summary>
		private static readonly ApiOperation[] _arrayOperationsOfRows=new[] { InsuranceTables.Carrier,InsuranceTables.Fee,InsuranceTables.FeeSched,InsuranceTables.FeeSchedNote,
			InsuranceTables.CovCat,InsuranceTables.CovSpan,InsuranceTables.InsFilingCode,InsuranceTables.InsFilingCodeSubtype,InsuranceTables.ElectID,InsuranceTables.InsPending,
			InsuranceTables.DiscountPlan }.SelectMany(x => x.GetOperations())
			.Concat(new[] { InsuranceTables.InsPlan.Get!,InsuranceTables.InsPlan.Delete!,InsuranceTables.InsSub.Get!,InsuranceTables.InsSub.Delete!,
				InsuranceTables.PatPlan.Get!,InsuranceTables.PatPlan.Update!,InsuranceTables.PatPlan.Delete!,InsuranceTables.FeeSchedGroup.Get!,
				InsuranceTables.FeeSchedGroup.Delete! }).ToArray();

		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Concat(_arrayOperationsOfRows).Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words (the service's docs/core-writes.md), which are then
		///shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId);
		}
	}
}
