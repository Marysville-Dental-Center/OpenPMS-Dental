// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md, "Entered again after no answer came"): what staff enter in the ledger, as the question "is this the same one?" knows it (EnteredAgain): payments, refunds,
// adjustments, repeating charges and Add Manual.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using Payment=OpenPmsDentalBusiness.Payment;
	using RepeatCharge=OpenPmsDentalBusiness.RepeatCharge;

	public static partial class EnteredAgain {
		#region What is entered
		public static ApiKeptEntry ForPayment(Payment payment,bool isCardRun) {
			decimal amount=ToAmount(payment.PayAmt);
			bool isTransfer=payment.PayType==0;
			return new ApiKeptEntry((isTransfer ? "transfer " : "payment ")+ToText(payment.PatNum),new[] { amount },isTransfer ? G("An income transfer for this patient")
				: string.Format(G("A payment of {0} for this patient"),ToShown(amount)),ApiOperations.SavePayment,isAsked:!isCardRun);
		}

		///<summary>Of the same payment: a refund of another one is another refund.</summary>
		public static ApiKeptEntry ForRefund(long payNumRefunded,Payment payment) {
			decimal amount=Math.Abs(ToAmount(payment.PayAmt));
			return new ApiKeptEntry("refund "+ToText(payNumRefunded),new[] { amount },string.Format(G("A refund of {0} for this patient"),ToShown(amount)),ApiOperations.RefundPayment);
		}

		public static ApiKeptEntry ForAdjustments(long patNum,IReadOnlyList<Adjustment> listAdjustments,ApiOperation apiOperation) {
			decimal[] arrayAmounts=listAdjustments.Select(x => ToAmount(x.AdjAmt)).ToArray();
			return new ApiKeptEntry("adjustment "+ToText(patNum),arrayAmounts,arrayAmounts.Length==1 ? string.Format(G("An adjustment of {0} for this patient"),ToShown(arrayAmounts[0]))
				: string.Format(G("A save of {0} adjustments, together {1}, for this patient"),arrayAmounts.Length,ToShown(arrayAmounts.Sum())),apiOperation);
		}

		public static ApiKeptEntry ForRepeatCharge(RepeatCharge repeatCharge) {
			decimal amount=ToAmount(repeatCharge.ChargeAmt);
			return new ApiKeptEntry("repeatcharge "+ToText(repeatCharge.PatNum),new[] { amount },string.Format(G("A new repeating charge of {0} for this patient"),ToShown(amount)),ApiOperations.SaveRepeatCharge);
		}

		///<summary>Add Manual, of the same repeating charge.</summary>
		public static ApiKeptEntry ForChargeNow(RepeatCharge repeatCharge) {
			decimal amount=ToAmount(repeatCharge.ChargeAmt);
			return new ApiKeptEntry("chargenow "+ToText(repeatCharge.RepeatChargeNum),new[] { amount },string.Format(G("A charge of {0}, added by Add Manual for this repeating charge,"),ToShown(amount)),
				ApiOperations.AddRepeatChargeNow);
		}

		private static decimal ToAmount(double amount) {
			return Math.Round((decimal)amount,2,MidpointRounding.AwayFromZero);
		}

		private static string ToText(long key) {
			return key.ToString(CultureInfo.InvariantCulture);
		}

		private static string ToShown(decimal amount) {
			return amount.ToString("n2");
		}
		#endregion What is entered

		///<summary>This one was saved by another button then, alone or with others: that save is sent once more, as it was, and what it made is the one that stays. Throws ApiSameEnteredException with it, and
		///ApiException when it was refused or got no answer again.</summary>
		internal static void KeepFirst(ApiSession apiSession,object savedOfWindow,ApiKeptSave apiKeptSave,ApiKeptEntry apiKeptEntry) {
			object saved=new object();
			apiSession.KeptSaves.Keep(saved,apiKeptSave);
			ApiOperation apiOperation=apiKeptSave.Entry!.Operation;
			List<Adjustment> listAdjustments;
			try {
				listAdjustments=AdjustmentSaves.ToAnswered(apiOperation,LedgerCalls.Save<JsonObject>(saved,apiOperation,apiKeptSave.Body.DeepClone(),isCreating:true,entry:apiKeptSave.Entry,
					funcIsThere:x => AdjustmentSaves.AreThere(apiOperation,x,apiKeptSave.Entry.Amounts.Count)).Value!);
			}
			catch(ApiException ex) when(ex.Code==MoneySaves.CodeChangedSince) {
				apiSession.KeptSaves.Keep(savedOfWindow,apiKeptSave);//the API refuses what this window saves with the first one's key: no press of it makes a second one
				apiSession.KeptSaves.NoteTold(apiKeptSave);
				throw;
			}
			Adjustment? adjustment=listAdjustments.Find(x => apiKeptEntry.Amounts.Contains(ToAmount(x.AdjAmt)))??listAdjustments.FirstOrDefault();
			if(adjustment==null) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(Adjustment.AdjNum));
			}
			throw new ApiSameEnteredException(new ApiException(apiOperation.OperationId,409,CodeEnteredAgain,"","It is there already."),new EnteredSince(EnteredKind.Adjustment,adjustment.AdjNum,0));
		}
	}
}
