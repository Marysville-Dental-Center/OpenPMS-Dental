// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, section 5): the operations the ledger calls, which the server must list all before the area is served, and its features.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class LedgerOperations {
		///<summary>Where the capabilities list the area's feature, which says that the API does every write of it.</summary>
		public const string ResourcePath="/payments";
		public const string FeatureLedgerArea="LedgerArea";

		///<summary>The jobs the area's runs need besides its feature, as features of /workflow/jobs.</summary>
		public static readonly IReadOnlyList<(string path,string feature)> JobFeatures=new[] { (Workflow.BillingChargesClient.ResourcePath,AccountChargeRuns.FeatureFinanceCharges),
			(Workflow.BillingChargesClient.ResourcePath,AccountChargeRuns.FeatureLateCharges) };

		private static readonly ApiOperation[] _arrayOperations=new[] {
			//adjustments
			ApiOperations.GetAdjustment,ApiOperations.CreateAdjustment,ApiOperations.UpdateAdjustment,ApiOperations.DeleteAdjustment,ApiOperations.CreateAdjustments,
			ApiOperations.CreateSalesTaxAdjustments,
			//payments and splits
			ApiOperations.SavePayment,ApiOperations.GetPaymentWhole,ApiOperations.DeletePayment,ApiOperations.RefundPayment,ApiOperations.CreateIncomeTransfer,
			//deposits; an insurance payment's automatic deposit is the claims area's createClaimPayment and updateClaimPayment
			ApiOperations.SaveDeposit,ApiOperations.GetDepositWhole,ApiOperations.DeleteDeposit,
			//payment plans
			ApiOperations.GetPayPlanWhole,ApiOperations.SaveStaticPayPlan,ApiOperations.SaveDynamicPayPlan,ApiOperations.DeletePayPlan,ApiOperations.ClosePaidPayPlans,
			ApiOperations.RemovePayPlanProduction,ApiOperations.IssueNextPayPlanCharge,ApiOperations.GetPayPlanCharge,ApiOperations.UpdatePayPlanCharge,
			ApiOperations.DeletePayPlanCharges,ApiOperations.ZeroPayPlanCharges,ApiOperations.OffsetOverchargedPayPlans,ApiOperations.GetPayPlanSignature,ApiOperations.SignPayPlan,
			//repeating and recurring charges, finance, billing and late charges
			ApiOperations.GetRepeatCharge,ApiOperations.SaveRepeatCharge,ApiOperations.DeleteRepeatCharge,ApiOperations.AddRepeatChargeNow,ApiOperations.UpdateRepeatChargeAmounts,
			ApiOperations.DeletePendingRecurringCharge,ApiOperations.RunFinanceCharges,ApiOperations.UndoFinanceCharges,ApiOperations.RunLateCharges,ApiOperations.UndoLateCharges,
			ApiOperations.GetBillingChargeRun,ApiOperations.CancelWorkflowRun,
			//saves that stopped (unfinished-ledger-saves.md)
			ApiOperations.ListLedgerSaves,ApiOperations.SettleLedgerSave,
			//Database Maintenance
			ApiOperations.RunLedgerMaintenanceCheck,ApiOperations.DetachInvalidPayPlanPayments,ApiOperations.MoveConversionIncomeTransfers,
			//saved cards and card transactions, X-Charge's report; the terminals are plain rows
			ApiOperations.StartCardTransaction,ApiOperations.SendCardTransaction,ApiOperations.RecordCardTransactionResult,ApiOperations.SettleCardTransaction,ApiOperations.GetCardTransaction,
			ApiOperations.ListOpenCardApprovals,
			ApiOperations.ListCardTransactions,ApiOperations.GetCreditCard,ApiOperations.CreateCreditCard,ApiOperations.UpdateCreditCard,ApiOperations.DeleteCreditCard,ApiOperations.MoveCreditCard,
			ApiOperations.SetCreditCardOrder,ApiOperations.SetDefaultCardProcedures,ApiOperations.ImportXChargeTransactions,ApiOperations.OpenCareCreditPage,
		};

		///<summary>The operations the area's saves use; the server must list them all.</summary>
		public static IReadOnlyList<string> OperationIds { get; }=_arrayOperations.Select(x => x.OperationId).Distinct().ToArray();

		private static readonly HashSet<string> _hashSetOperationIds=new HashSet<string>(OperationIds,StringComparer.Ordinal);

		///<summary>Whether a refusal of the operation says why in the problem's detail, in the program's words, which are then shown to the user.</summary>
		public static bool IsDetailForUser(string operationId) {
			return _hashSetOperationIds.Contains(operationId) || operationId==ApiOperations.RunCardTransaction.OperationId || operationId==ApiOperations.LeaveCardTransaction.OperationId;
		}
	}
}
