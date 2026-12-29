// The program's reports by the names that their windows give them, with their names in the OpenPMS API's listReportDefinitions (docs/port-notes/PRINT-LOG.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness {
	///<summary>For the line of a printed report. The windows of reports need not know about it: a report that is missing here, or whose name was translated, is entered by its name.</summary>
	public static class PrintedReports {
		///<summary>Blank for a report that the API doesn't have.</summary>
		public static string GetReport(string title) {
			return _dictReports.TryGetValue(title.Trim(),out string? report) ? report : "";
		}

		private static readonly IReadOnlyDictionary<string,string> _dictReports=new Dictionary<string,string>(StringComparer.Ordinal) {
			["Active Patients"]="ActivePatients",
			["Daily Adjustments"]="Adjustments",
			["AGING OF ACCOUNTS RECEIVABLE REPORT"]="AgingAR",
			["Appointments"]="Appointments",
			["Balance Sheet"]="BalanceSheet",
			["Birthdays"]="Birthdays",
			["Broken Appointments"]="BrokenAppointments",
			["Capitation Utilization"]="Capitation",
			["Claims Not Sent"]="ClaimsNotSent",
			["Custom Aging of Accounts Receivable"]="CustomAging",
			["Dental Sealant Measure"]="DentalSealantMeasure",
			["Discount Plan List"]="DiscountPlan",
			["Overcharged Payment Plans"]="DynamicPayPlanOvercharged",
			["Finance Charge Report"]="FinanceCharge",
			["General Ledger"]="GeneralLedger",
			["Hidden Payment Splits"]="HiddenPaySplits",
			["Insurance Pending Supplementals"]="InsPendingSupplementals",
			["Insurance Aging Report"]="InsuranceAging",
			["Insurance Overpaid"]="InsuranceOverpaid",
			["Insurance Plan List"]="InsurancePlans",
			["MonthlyP&IGoals"]="MonthlyProductionGoal",
			["Provider Payroll Transactional Detailed"]="NetProductionDetail",
			["Provider Payroll Transactional Detailed Today"]="NetProductionDetail",
			["New Patients"]="NewPatients",
			["PPO Write-offs"]="PPOWriteoffs",
			["Patient Portion Uncollected"]="PatPortionUncollected",
			["PaymentPlans"]="PaymentPlans",
			["Daily Payments"]="Payments",
			["Prescriptions"]="Prescriptions",
			["Presented Treatment Production"]="PresentedTreatmentProd",
			["Overpaid Procedures"]="ProcOverpaid",
			["Procedure Codes - Fee Schedules"]="ProcedureCodes",
			["Procedures"]="Procedures",
			["Procedures Not Billed to Insurance"]="ProcsNotBilled",
			["Production by Procedure"]="ProductionByProcedure",
			["DailyP&I"]="ProductionIncome",
			["MonthlyP&I"]="ProductionIncome",
			["AnnualP&I"]="ProductionIncome",
			["Provider P&I"]="ProductionIncome",
			["Profit & Loss Statement"]="ProfitLoss",
			["Provider Payroll P&I"]="ProviderPayroll",
			["Receivables Breakdown"]="ReceivablesBreakdown",
			["Referral Analysis"]="ReferralAnalysis",
			["Presented Procedure Totals"]="TreatmentPresentationStats",
			["UDS+ Dental Services"]="UdsPlus",
			["Unearned Allocation Report"]="UnearnedIncome",
			["Net Unearned Income Report"]="UnearnedIncome",
			["Line Item Unearned Income Report"]="UnearnedIncome",
			["Unearned Accounts Report"]="UnearnedIncome",
			["Daily Write-offs"]="Writeoffs",
		};
	}
}
