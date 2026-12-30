// READS-APPT-LISTS (docs/port-notes/READS-APPT-LISTS.md): a patient's saved cards as the text of an e-mail or a statement names them, from the OpenPMS API's list of cards.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.VendorDirect;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CreditCardReads {
		///<summary>FALLBACK until getPatient says what a template needs of a patient (docs/port-notes/READS-APPT-LISTS.md). As CreditCards.GetMonthlyCardsOnFile, in the order in which the cards were entered. Throws ApiException, also for a user without the Account Module: the text must not say that there is no card.</summary>
		public static string GetMonthlyCardsOnFile(long patNum) {
			SavedCardList savedCardList=LedgerCalls.GetSession().Send<SavedCardList>(new ApiCall(ApiOperations.ListCreditCards) {
				Query=new[] { KeyValuePair.Create("PatNum",patNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			DateTime dateTimeNow=PracticeClock.FromApi(DateTimeOffset.Now);
			return string.Join(", ",savedCardList.Items.Where(x => IsMonthly(x,dateTimeNow)).OrderBy(x => x.CreditCardNum)
				.Select(x => CardNumberMask.Mask(x.CCNumberMasked??"")+" exp:"+(x.CCExpiration?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue).ToString("MM/yy")));
		}

		///<summary>Not one that was entered in the patient portal of XWeb.</summary>
		private static bool IsMonthly(SavedCard savedCard,DateTime dateTimeNow) {
			return (savedCard.DateStop==null || savedCard.DateStop.Value.Year<1880 || savedCard.DateStop.Value.ToDateTime(TimeOnly.MinValue)>dateTimeNow) && (savedCard.ChargeAmt??0)>0
				&& savedCard.CCSource!=nameof(CreditCardSource.XWeb) && savedCard.CCSource!=nameof(CreditCardSource.XWebPortalLogin);
		}
	}
}
