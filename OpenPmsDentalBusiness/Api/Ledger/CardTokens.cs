// READS-PAYMENTS, piece P10 (docs/port-notes/READS-PAYMENTS.md): a saved card is run without its row from the database: the OpenPMS API gives its token with the start of the transaction and at no other
// time. Until then the card has a mark in the token's place, so that whatever asks whether a card has a token gets the answer it always got.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CardTokens {
		///<summary>No card company's token: there is one, and it comes with the start. Never stored and never sent.</summary>
		public const string ON_FILE="TOKEN-COMES-WITH-THE-START";

		public static bool IsOnFile(string? token) {
			return token==ON_FILE;
		}

		///<summary>A copy of the card with the mark for each company that has a token for it.</summary>
		public static CreditCard Mark(CreditCard creditCard,SavedCards savedCards) {
			CreditCard creditCardMarked=creditCard.Copy();
			creditCardMarked.XChargeToken=savedCards.HasXChargeToken(creditCard) ? ON_FILE : "";
			creditCardMarked.PayConnectToken=savedCards.HasPayConnectToken(creditCard) ? ON_FILE : "";
			creditCardMarked.PaySimpleToken=savedCards.HasPaySimpleToken(creditCard) ? ON_FILE : "";
			return creditCardMarked;
		}

		///<summary>Just after the start of a transaction that the program sends: the token for its company, in the place of the mark. False when the answer has none: then the card can't be run. A card without
		///a mark stays as it is, and a void goes without the card.</summary>
		public static bool TryTake(CreditCard creditCard,CardRun cardRun) {
			string token=cardRun.Card?.Token??"";
			switch(cardRun.Start.Source) {
				case CreditCardSource.PayConnect:
					if(!IsOnFile(creditCard.PayConnectToken)) {
						return true;
					}
					if(token!="") {
						creditCard.PayConnectToken=token;
						creditCard.PayConnectTokenExp=cardRun.Card!.TokenExpiration?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
					}
					break;
				case CreditCardSource.PaySimple:
				case CreditCardSource.PaySimpleACH:
					if(!IsOnFile(creditCard.PaySimpleToken)) {
						return true;
					}
					if(token!="") {
						creditCard.PaySimpleToken=token;
						return true;
					}
					if(cardRun.Start.Kind==CardKinds.Refund) {
						return true;//PaySimple gives back by the number of the payment
					}
					if(creditCard.IsPaySimpleACH()!=(cardRun.Start.Source==CreditCardSource.PaySimpleACH)) {//a bank account's number was typed while a card is chosen, or the other way round
						creditCard.PaySimpleToken="";
						return true;
					}
					break;
				default://X-Charge, Global Payments and X-Web share a column
					if(!IsOnFile(creditCard.XChargeToken)) {
						return true;
					}
					if(token!="") {
						creditCard.XChargeToken=token;
					}
					break;
			}
			return token!="" || cardRun.Start.Kind==CardKinds.Void;
		}

		///<summary>What was made ready for the card company before the start, with the token in the place of the mark. "" for a mark that nothing has replaced.</summary>
		public static string Fill(string text,string? token) {
			return text.Replace(ON_FILE,IsOnFile(token) ? "" : token??"",StringComparison.Ordinal);
		}

		///<summary>The token that a result is recorded with, "" for none: that of the company that was asked. A card can have those of two.</summary>
		public static string GetForResult(CreditCard creditCard) {
			foreach(string token in new[] { creditCard.XChargeToken,creditCard.PayConnectToken,creditCard.PaySimpleToken }) {
				if(!string.IsNullOrEmpty(token) && !IsOnFile(token)) {
					return token;
				}
			}
			return "";
		}
	}
}
