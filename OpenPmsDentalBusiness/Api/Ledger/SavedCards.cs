// READS-PAYMENTS, piece P3 (docs/port-notes/READS-PAYMENTS.md): a patient's saved cards through the OpenPMS API, for Credit Card Manage and Edit Credit Card: the cards in their order, which card company has a
// token for each (never the token), and the payment plans that a recurring charge may pay.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	///<summary>Immutable. The rows have no tokens (CardTokens).</summary>
	public sealed class SavedCards {
		private readonly Dictionary<long,SavedCard> _dictSavedCards;
		///<summary>As CreditCards.Refresh has them: without those of the portal's web pages, the default one first.</summary>
		public List<CreditCard> ListCreditCards { get; }
		///<summary>As CreditCards.RefreshAll.</summary>
		public List<CreditCard> ListAll { get; }
		///<summary>The plans that a recurring charge may pay and those that a card pays now, by date: total cost and the patient's name.</summary>
		public List<(long payPlanNum,string text)> ListPayPlans { get; }

		public SavedCards(SavedCardList savedCardList) {
			_dictSavedCards=savedCardList.Items.GroupBy(x => x.CreditCardNum).ToDictionary(x => x.Key,x => x.First());
			ListAll=savedCardList.Items.Select(x => ToRow(x,ApiOperations.ListCreditCards)).ToList();
			List<CreditCardSource> listSourcesOfPortal=CreditCards.GetCreditCardSourcesForOnlinePayments();
			ListCreditCards=ListAll.FindAll(x => x.CCSource==CreditCardSource.EdgeExpressCNP || !listSourcesOfPortal.Contains(x.CCSource));
			Dictionary<long,PatientNames> dictNames=(savedCardList.Patients??new List<PatientNames>()).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First());
			ListPayPlans=(savedCardList.PayPlans??new List<AccountPayPlan>()).Where(x => x.PayPlanNum>0).Select(x => (x.PayPlanNum!.Value,((double)(x.TotalCost??0)).ToStringNetFx("F")+"  "
				+(dictNames.TryGetValue(x.PatNum,out PatientNames? patientNames) ? Patients.GetNameFL(patientNames.LName,patientNames.FName,patientNames.Preferred,patientNames.MiddleI) : ""))).ToList();
		}

		private static CreditCard ToRow(SavedCard savedCard,ApiOperation apiOperation) {
			CreditCard creditCard=CreditCardSaves.ToCreditCard(savedCard);
			creditCard.ClinicNum=savedCard.ClinicNum??0;
			creditCard.ItemOrder=savedCard.ItemOrder;
			creditCard.XChargeToken=creditCard.PayConnectToken=creditCard.PaySimpleToken="";
			creditCard.CCSource=Enum.TryParse(savedCard.CCSource,out CreditCardSource creditCardSource) && Enum.IsDefined(creditCardSource) ? creditCardSource
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(savedCard.CCSource));
			return creditCard;
		}

		///<summary>One card by its number, without its tokens; null when it is gone. Waits for the API; throws ApiException.</summary>
		public static CreditCard? ReadOne(long creditCardNum) {
			try {
				return ToRow(LedgerCalls.Read<SavedCard>(ApiOperations.GetCreditCard,LedgerCalls.Path("CreditCardNum",creditCardNum)).Value!,ApiOperations.GetCreditCard);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
		}

		///<summary>The patient's cards now, for a window that needs them at once. Waits for the API; throws ApiException.</summary>
		public static SavedCards ReadNow(long patNum) {
			ApiListQuestion apiListQuestion=Ask(patNum);
			return Read(apiListQuestion,LedgerCalls.ReadNow(apiListQuestion.MakeCall()));
		}

		public static ApiListQuestion Ask(long patNum) {
			return new ApiListQuestion(ApiOperations.ListCreditCards,new (string,string?)[] { ("PatNum",ProcedureCalls.ToText(patNum)),("WithPayPlans","true") });
		}

		public static SavedCards Read(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			try {
				return new SavedCards(jsonObject.Deserialize<SavedCardList>(ApiJson.Options)!);
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.ListCreditCards.OperationId,"a card");//the reason could quote a value
			}
		}

		public bool HasToken(CreditCard creditCard) {
			return _dictSavedCards.TryGetValue(creditCard.CreditCardNum,out SavedCard? savedCard) && savedCard.HasToken;
		}

		///<summary>Another saved card has the same token.</summary>
		public bool IsTokenShared(CreditCard creditCard) {
			return _dictSavedCards.TryGetValue(creditCard.CreditCardNum,out SavedCard? savedCard) && savedCard.IsTokenShared==true;
		}

		///<summary>For X-Charge, Global Payments or X-Web, which share a column.</summary>
		public bool HasXChargeToken(CreditCard creditCard) {
			return HasTokenFor(creditCard,"XCharge","GlobalPaymentsV1","GlobalPaymentsV2","XWeb");
		}

		///<summary>X-Charge's program holds the card itself.</summary>
		public bool IsHeldByXCharge(CreditCard creditCard) {
			return HasTokenFor(creditCard,"XCharge");
		}

		public bool HasPayConnectToken(CreditCard creditCard) {
			return HasTokenFor(creditCard,"PayConnect");
		}

		public bool HasPaySimpleToken(CreditCard creditCard) {
			return HasTokenFor(creditCard,"PaySimple");
		}

		private bool HasTokenFor(CreditCard creditCard,params string[] arrayCompanies) {
			return _dictSavedCards.TryGetValue(creditCard.CreditCardNum,out SavedCard? savedCard) && savedCard.TokensFor?.Any(x => arrayCompanies.Contains(x))==true;
		}

		///<summary>As CreditCards.ProcLinkedToCard: another card that is charged now has the procedure.</summary>
		public bool IsProcLinkedToOtherCard(string procCode,long creditCardNum) {
			return ListAll.Exists(x => x.CreditCardNum!=creditCardNum && x.DateStart.Year>1880 && x.DateStart<=DateTime.Today && (x.DateStop.Year<1880 || x.DateStop>=DateTime.Today)
				&& x.Procedures.Split(',').Contains(procCode));
		}
	}
}
