// The card windows (docs/specs/api-card-windows.md): what the state of a card transaction means. State alone decides; ResultCode only chooses the words.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
namespace OpenPmsDentalBusiness.Api.Ledger {
	public enum CardStateKind {
		///<summary>Not at its end: it is sent, or approved and being written.</summary>
		Waiting,
		///<summary>Not run, and it can be: the terminal is busy, or its screen isn't clear.</summary>
		NotRun,
		///<summary>Approved, and what the server does with it is done, or a person has to do it.</summary>
		Approved,
		///<summary>Nothing was charged, voided or given back.</summary>
		NotDone,
		///<summary>Nobody knows. Also a state that this version of the program doesn't know, and none at all: never read as a decline.</summary>
		InDoubt,
	}

	public static class CardStates {
		public const string Prepared="Prepared";
		public const string Sent="Sent";
		public const string InDoubt="InDoubt";
		public const string NotCharged="NotCharged";
		public const string CodeDuplicate="Duplicate";

		public static CardStateKind Get(CardTransaction? cardTransaction) {
			switch(cardTransaction?.State) {
				case Sent:
					return CardStateKind.Waiting;
				case Prepared:
					return CardStateKind.NotRun;
				case CardOutcome.Approved:
					return cardTransaction.AccountState==CardTransactionCalls.AccountStateUnfinished ? CardStateKind.Waiting : CardStateKind.Approved;
				case CardOutcome.Declined:
				case CardOutcome.NotSent:
				case NotCharged:
					return CardStateKind.NotDone;
				default:
					return CardStateKind.InDoubt;
			}
		}

		///<summary>Whether another card may be offered after it. Not after a refusal because there was one of the same card and amount before: that one may have gone through.</summary>
		public static bool CanTryAgain(CardTransaction? cardTransaction) {
			CardStateKind cardStateKind=Get(cardTransaction);
			return cardStateKind==CardStateKind.NotRun || (cardStateKind==CardStateKind.NotDone && cardTransaction!.ResultCode!=CodeDuplicate);
		}
	}
}
