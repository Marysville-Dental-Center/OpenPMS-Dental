// READS-PAYMENTS, piece P3 (docs/port-notes/READS-PAYMENTS.md): Edit Credit Card read through the OpenPMS API: from the answer of the window that opened it, or by a question of its own in the background.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormCreditCardEdit {
		private ApiDialog<ApiListQuestion,SavedCards>? _apiDialog;
		///<summary>The patient's cards and payment plans. Null while they are read from the database, and until the answer is there.</summary>
		public SavedCards? SavedCardsRead { get; set; }

		///<summary>False: the window can be filled now.</summary>
		private bool Reads_Open() {
			if(!LedgerL.IsReadThroughApi || SavedCardsRead!=null) {
				return false;
			}
			_apiDialog=new ApiDialog<ApiListQuestion,SavedCards>(this,butSave.Parent!,LayoutManager,"Edit Credit Card",SavedCards.Read,Reads_Fill,() => SavedCardsRead=_apiDialog!.Data,
				Lan.g(this,"The card cannot be shown now."),Lan.g(this,"The card has been deleted."));
			_apiDialog.Ask(SavedCards.Ask(_patient.PatNum));
			return true;
		}

		private bool Reads_Fill() {
			SavedCardsRead=_apiDialog!.Data;
			Fill();
			return true;
		}

		///<summary>The API never gives a token. Before a card company is told of a change or a deletion, the card's own row is read for it. False when the card is gone, which is said.</summary>
		private bool Reads_LoadTokens() {
			if(SavedCardsRead==null || !SavedCardsRead.HasToken(CreditCardCur)) {
				return true;
			}
			CreditCard? creditCard=CreditCards.GetOne(CreditCardCur.CreditCardNum);//FALLBACK until showCreditCardXChargeToken is for whoever may change a card, and AtProcessor is said for the cards of every company
			if(creditCard==null) {
				MsgBox.Show(this,"This card no longer exists.");
				return false;
			}
			CreditCardCur.XChargeToken=creditCard.XChargeToken;
			CreditCardCur.PayConnectToken=creditCard.PayConnectToken;
			CreditCardCur.PayConnectTokenExp=creditCard.PayConnectTokenExp;
			CreditCardCur.PaySimpleToken=creditCard.PaySimpleToken;
			return true;
		}
	}
}
