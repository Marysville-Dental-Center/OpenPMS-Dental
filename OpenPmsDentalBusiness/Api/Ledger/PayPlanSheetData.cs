// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md): what the sheet of a payment plan shows beside the sums of its window, read through the OpenPMS API: the plan with its charges and payments in one
// answer, and the saved cards only for a sheet that names them. It goes with the sheet as a parameter; without it the sheet reads the same from the database (SheetFiller, SheetDataTableUtil).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using PayPlan=OpenPmsDentalBusiness.PayPlan;//the API has a class of its own by this name

	public sealed class PayPlanSheetData {
		private const string PARAMETER="payPlanSheetData";
		private const string FIELD_CARDS="ccNumberMaskedWithExp";
		///<summary>As it is stored.</summary>
		public PayPlanEditData PlanData { get; }
		public Patient PatientGuarantor { get; }
		///<summary>Those that pay the plan, of the patient and of the plan's guarantor. Empty when the sheet has no field for them.</summary>
		public List<CreditCard> ListCreditCards { get; }

		private PayPlanSheetData(PayPlanEditData payPlanEditData,List<CreditCard> listCreditCards) {
			PlanData=payPlanEditData;
			PatientGuarantor=payPlanEditData.GetPatient(payPlanEditData.Patient.Guarantor)??new Patient();
			ListCreditCards=listCreditCards;
		}

		///<summary>Reads what the sheet needs and gives it to the sheet. payPlan: stored. Waits for the answers. Throws ApiException.</summary>
		public static void AddTo(Sheet sheet,PayPlan payPlan) {
			PayPlanEditData payPlanEditData=PayPlanEditData.Read(PayPlanEditQuestion.For(payPlan));
			List<CreditCard> listCreditCards=new List<CreditCard>();
			if(sheet.SheetFields.Any(x => x.FieldName==FIELD_CARDS)) {
				foreach(long patNum in new[] { payPlan.PatNum,payPlan.Guarantor }.Where(x => x>0).Distinct()) {
					ApiListQuestion apiListQuestion=SavedCards.Ask(patNum);
					listCreditCards.AddRange(SavedCards.Read(apiListQuestion,LedgerCalls.ReadNow(apiListQuestion.MakeCall())).ListAll.Where(x => x.PayPlanNum==payPlan.PayPlanNum));
				}
			}
			sheet.Parameters.Add(new SheetParameter(false,PARAMETER) { ParamValue=new PayPlanSheetData(payPlanEditData,listCreditCards.OrderBy(x => x.CreditCardNum).ToList()) });
		}

		///<summary>Null: the sheet reads from the database.</summary>
		public static PayPlanSheetData? Of(Sheet sheet) {
			return sheet.Parameters.Find(x => x.ParamName==PARAMETER)?.ParamValue as PayPlanSheetData;
		}
	}
}
