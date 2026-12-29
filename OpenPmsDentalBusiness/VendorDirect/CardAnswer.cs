// What the answer to a card transaction says, one rule for every processor: PayConnect, PaySimple, X-Web and Global Payments V1 and V2, at the desk and in recurring charges. A sale, a
// refund or a void without a clear answer is "not known": it is never recorded as declined, as not charged or as not voided, and the card is not run again by itself.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Net;
using System.Xml;
using CodeBase;

namespace OpenPmsDentalBusiness.VendorDirect {
	///<summary>What is known of a card transaction that was not approved.</summary>
	public enum CardAnswerKind {
		///<summary>The request never left this computer. Nothing was done.</summary>
		NotSent,
		///<summary>The processor has said no. Nothing was done.</summary>
		Refused,
		///<summary>It was sent, and no answer says what became of it. It may or may not have gone through.</summary>
		Unknown,
	}

	///<summary>The one rule of what counts as a processor's no.</summary>
	public static class CardAnswer {
		///<summary>An HTTP status other than 2xx. Only a 4xx is a no: the processor looked at the request and did not carry it out. A redirect, a timeout (408), a conflict with the same
		///transaction (409), too many requests (429) and any error of the processor's own (5xx) say nothing about the transaction.</summary>
		public static CardAnswerKind OfStatus(int httpStatus) {
			if(httpStatus<400 || httpStatus>499) {
				return CardAnswerKind.Unknown;
			}
			return httpStatus==408 || httpStatus==409 || httpStatus==429 ? CardAnswerKind.Unknown : CardAnswerKind.Refused;
		}

		///<summary>True for an HTTP status that is neither a success nor a no.</summary>
		public static bool IsUnknownStatus(int httpStatus) {
			return (httpStatus<200 || httpStatus>299) && OfStatus(httpStatus)==CardAnswerKind.Unknown;
		}

		///<summary>What a call that failed leaves. Null for an error of this program that says nothing about sending (a missing setting, a refused argument): the caller knows it.</summary>
		public static CardAnswerKind? OfException(Exception? exception) {
			for(Exception? ex=exception;ex!=null;ex=ex.InnerException) {
				if(ex is CardAnswerUnknownException) {
					return CardAnswerKind.Unknown;
				}
				if(ex is WebException webException && webException.Response is HttpWebResponse httpWebResponse) {
					return OfStatus((int)httpWebResponse.StatusCode);
				}
				if(ex is WebException || ex is IOException || ex is XmlException) {
					return PayConnect2.ClassifyFailure(ex)==PayConnect2.PayConnectRequestOutcome.NotSent ? CardAnswerKind.NotSent : CardAnswerKind.Unknown;
				}
			}
			return null;
		}

		///<summary>True for a code of X-Web or Global Payments V1 that is neither an approval nor a no: a part of the amount was approved (007), it is still running (102), or a code that
		///this program does not know.</summary>
		public static bool IsUnknownCode(XWebResponseCodes xWebResponseCode) {
			return xWebResponseCode==XWebResponseCodes.PartialApproval || xWebResponseCode==XWebResponseCodes.Pending || xWebResponseCode==XWebResponseCodes.Undefined;
		}

		///<summary>Throws for an answer of X-Web or Global Payments V1 that does not say what became of the transaction.</summary>
		public static void ThrowIfUnknown(XWebResponse xWebResponse) {
			if(!IsUnknownCode(xWebResponse.XWebResponseCode)) {
				return;
			}
			string text;
			if(xWebResponse.XWebResponseCode==XWebResponseCodes.PartialApproval) {
				text=Lans.g("CardAnswer","The card processor approved only a part of the amount");
				if(xWebResponse.Amount!=0) {
					text+=" ("+Math.Abs(xWebResponse.Amount).ToStringNetFx("c")+")";
				}
			}
			else if(xWebResponse.XWebResponseCode==XWebResponseCodes.Pending) {
				text=Lans.g("CardAnswer","The card processor has not finished this transaction");
			}
			else {
				text=Lans.g("CardAnswer","The card processor sent an answer this program does not know")+" ("+xWebResponse.ResponseCode+")";
			}
			if(!string.IsNullOrEmpty(xWebResponse.TransactionID)) {
				text+=", "+Lans.g("CardAnswer","transaction")+" "+xWebResponse.TransactionID;
			}
			throw new CardAnswerUnknownException(text+". "+Lans.g("CardAnswer","The transaction may or may not have gone through."));
		}
	}

	///<summary>A card transaction was sent, and the answer does not say what became of it. The message is translated and can be shown.</summary>
	public class CardAnswerUnknownException:ODException {
		public CardAnswerUnknownException(string message,Exception? innerException=null) : base(message,innerException) {
		}
	}
}
