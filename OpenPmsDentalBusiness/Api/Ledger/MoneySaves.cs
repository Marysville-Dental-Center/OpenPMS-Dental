// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md, "What every window says"): a save of money that the server may still be finishing. The server notes each one before its first write and finishes
// by itself what was cut off, in about a minute; what it can't finish is in Card Transactions, under To settle, with an alert. One home for what staff read meanwhile, so that nothing is entered twice.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class MoneySaves {
		private const string LAN="MoneySaves";
		private const string CodeInProgress="idempotency_in_progress";

		///<summary>Those of the claims area. The ledger's are LedgerOperations'.</summary>
		private static readonly HashSet<string> _hashSetClaims=new HashSet<string>(StringComparer.Ordinal) { ApiOperations.ReceiveClaimPayment.OperationId,ApiOperations.ReceiveEraClaim.OperationId,
			ApiOperations.SplitClaim.OperationId,ApiOperations.SplitEraClaim.OperationId,ApiOperations.AutoProcessEra.OperationId,ApiOperations.FinalizeEraPayment.OperationId,
			ApiOperations.CreateClaimPayment.OperationId,ApiOperations.CreateClaimPaymentBatch.OperationId,ApiOperations.UpdateClaimPayment.OperationId,ApiOperations.SaveTransaction.OperationId,
			ApiOperations.DeleteTransaction.OperationId,ApiOperations.PostCanadianEob.OperationId };

		///<summary>What runs a card, or says how that ended: the windows have words of their own for a server that failed there (CardStates), and only an answer that never came is told here.</summary>
		private static readonly HashSet<string> _hashSetCards=new HashSet<string>(StringComparer.Ordinal) { ApiOperations.StartCardTransaction.OperationId,ApiOperations.SendCardTransaction.OperationId,
			ApiOperations.RunCardTransaction.OperationId,ApiOperations.LeaveCardTransaction.OperationId,ApiOperations.RecordCardTransactionResult.OperationId,ApiOperations.SettleCardTransaction.OperationId,
			ApiOperations.OpenCareCreditPage.OperationId };

		///<summary>Another save has to end first (save_unfinished), of the same claim, family or payment plan. Nothing of this one was written.</summary>
		public static bool IsAnotherUnfinished(int status,string code) {
			return status==409 && (code=="save_unfinished" || code=="split_unfinished" || code=="plan_unfinished");
		}

		///<summary>What staff read for it, in every window (ApiTransport).</summary>
		public static string GetTextOfAnother(string code) {
			return (code=="split_unfinished" ? G("An earlier split of this claim is not finished yet, so nothing was saved now.")
				: code=="plan_unfinished" ? G("An earlier save of this payment plan is not finished yet, so nothing was saved now.")
				: G("An earlier save is not finished yet, so nothing was saved now."))+"\r\n\r\n"
				+G("The server finishes it by itself in about a minute. Look again then, before you enter anything: it may be the same entry.")+" "+G("One that the server could not finish is in Card "
				+"Transactions, under To settle, and an alert says what to do.");
		}

		///<summary>Whether this save itself may be done, or done in part, and the server may still be at it: no answer came, the server failed, or an earlier try of it still runs. Not when the API said
		///that it saved and only its answer can't be read.</summary>
		public static bool IsMaybeUnfinished(ApiException apiException) {
			return (_hashSetClaims.Contains(apiException.OperationId) || LedgerOperations.IsDetailForUser(apiException.OperationId)) && IsMaybeUnfinishedSave(apiException);
		}

		///<summary>As IsMaybeUnfinished, for a call that is known to be of the ledger.</summary>
		internal static bool IsMaybeUnfinishedSave(ApiException apiException) {
			if(_hashSetCards.Contains(apiException.OperationId)) {
				return apiException is ApiUnavailableException apiUnavailableException && apiUnavailableException.MayHaveReachedApi;
			}
			return apiException.IsOfSave && !apiException.IsMaybeSaved && (apiException.IsMaybeDone || apiException.Code==CodeInProgress);
		}

		///<summary>The API looked at this very save and refused it, so nothing of it is there: with its key, one that was done would have been answered. Anything else says nothing of an earlier try with the same key:
		///it never went out, the sign-in or the right was missing, or another save had the record.</summary>
		internal static bool IsRefused(ApiException apiException) {
			return Array.IndexOf(_arrayStatusRefused,apiException.Status)>=0 && !apiException.IsRecordBusy && !apiException.IsMaybeSaved && !IsAnotherUnfinished(apiException.Status,apiException.Code)
				&& apiException.Code!=CodeInProgress;
		}

		private static readonly int[] _arrayStatusRefused={ 400,404,409,412,422 };

		///<summary>What staff read for it. isAskingAgain: with the question whether to try again now, which sends the same save (TryAgain); else the window's button does that.</summary>
		public static string GetText(ApiException apiException,bool isAskingAgain=false) {
			string text=apiException.Code==LedgerCalls.CodeSaveStopped ? G("This was saved only in part.") : apiException is ApiUnavailableException
				? G("The OpenPMS API did not answer, and it may still be finishing this save.") : G("The server may still be finishing this save.");
			text+=" "+G("Don't enter it again.")+"\r\n\r\n";
			text+=isAskingAgain ? G("Try it once more now? It is the same save: nothing is saved twice.")+" "+G("Or choose No, and look again in a minute: it is done then.")
				: G("Press the same button once more: nothing is saved twice.")+" "+G("Or close the window, and look again in a minute: it is done then.");
			return text+" "+G("One that the server could not finish is in Card Transactions, under To settle, and an alert says what to do. It can take a minute until it is listed there.")+" "
				+G("If it is neither done nor listed, nothing was saved.");
		}

		///<summary>Tells staff that a save was the same as an earlier one without an answer (GetTextOfEarlier). Set by the program; null in tests.</summary>
		public static Action<string>? ActionTellEarlier { get; set; }

		///<summary>A new window sent what an earlier one had sent without an answer: it went as that one, so it is there once. That may not be what was meant: it can have been deleted since, or a second one was.</summary>
		public static string GetTextOfEarlier() {
			return G("This was the same save as one that got no answer before, so it went as that one: it is done once, not twice.")+"\r\n\r\n"
				+G("Look whether it is there. If somebody deleted or changed it since then, or if you meant another one, enter it once more.");
		}

		///<summary>What was saved at an earlier try is not there any more: the key of that try is over, nothing was saved now, and the same again is a new save.</summary>
		public const string CodeDeletedSince="deleted_since";
		///<summary>What was saved at an earlier try is there, and somebody has changed it since: the key of that try stays, so that the same again makes no second one, however often it is pressed.</summary>
		public const string CodeChangedSince="changed_since";
		private const string CODE_NOT_LOOKED_UP="not_looked_up";

		///<summary>After a success that went with the key of an earlier try without an answer, and before anybody believes it: the API answers an old key as it did the first time, also when the record was deleted since,
		///here or on another computer. apiOperation: the save's. funcIsThere reads the record. Throws ApiException with CodeDeletedSince when it is gone (404 too): the caller then ends the key. With CodeChangedSince, from funcIsThere, when it is there and is not as it was sent: the key stays. When it can't be read
		///now, it throws as for a save without an answer: the key stays, and the same button tries again. A reading that is refused for another reason tells nothing, and the save is taken as done.</summary>
		public static void CheckStillThere(ApiOperation apiOperation,Func<bool> funcIsThere) {
			bool isThere;
			try {
				isThere=funcIsThere();
			}
			catch(ApiException ex) when(ex.Code==CodeDeletedSince || ex.Code==CodeChangedSince) {//funcIsThere has more to say of it (MakeDeletedSince, MakeChangedSince)
				throw;
			}
			catch(ApiException ex) when(ex.Status==404) {
				isThere=false;
			}
			catch(ApiException ex) when(IsNotReadNow(ex)) {
				throw MakeNotLookedUp(apiOperation,ex);
			}
			catch(ApiException ex) {
				ApiLog.Write("What "+apiOperation.OperationId+" saved at an earlier try may not be read: "+ex.ToLogLine());
				return;
			}
			catch(System.Data.Common.DbException ex) {
				throw MakeNotLookedUp(apiOperation,ex);
			}
			if(isThere) {
				return;
			}
			throw MakeDeletedSince(apiOperation);
		}

		///<summary>A reading that can work a moment later. Any other refusal comes again however often it is asked.</summary>
		internal static bool IsNotReadNow(ApiException apiException) {
			return apiException is ApiUnavailableException || apiException.Status==0 || apiException.Status>=500 || apiException.Status==401 || apiException.Status==408 || apiException.Status==429;
		}

		///<summary>What tells the new payment from an older one could not be read, so the payment was not sent. With the reading's own operation: nothing of a save may be done.</summary>
		internal static ApiException MakeNotReadBefore(ApiException apiException) {
			return new ApiException(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,G("The claim could not be read just now, so nothing was saved. Press the same button again.")
				+"\r\n\r\n"+apiException.Message,null,apiException);
		}

		///<summary>isPartThere: some of its rows are there, and some not.</summary>
		public static ApiException MakeDeletedSince(ApiOperation apiOperation,bool isPartThere=false) {
			ApiLog.Write("What "+apiOperation.OperationId+" saved at an earlier try is not there any more"+(isPartThere ? ", but for a part of it" : "")+": its key is over.");
			return new ApiException(apiOperation.OperationId,409,CodeDeletedSince,"",G("This was saved at an earlier try, whose answer did not arrive, and it has been deleted since then. Nothing was saved now.")
				+(isPartThere ? " "+G("Part of it is still there.") : "")+"\r\n\r\n"+G("Look at what is there. To enter it again, press the button once more."));
		}

		///<summary>textNow: what it says now, in staff's words.</summary>
		public static ApiException MakeChangedSince(ApiOperation apiOperation,string textNow) {
			ApiLog.Write("What "+apiOperation.OperationId+" saved at an earlier try was changed since: nothing is sent again.");
			return new ApiException(apiOperation.OperationId,409,CodeChangedSince,"",G("This was saved at an earlier try, whose answer did not arrive, and somebody has changed it since then. It is there. Nothing was saved now.")
				+(textNow=="" ? "" : "\r\n"+G("It says now:")+" "+textNow)+"\r\n\r\n"+G("Close the window, and open it from the list, the claim or the account to see it."));
		}

		private static ApiException MakeNotLookedUp(ApiOperation apiOperation,Exception exception) {
			return new ApiException(apiOperation.OperationId,503,CODE_NOT_LOOKED_UP,"",G("It was not possible to look whether this is saved."),null,exception);
		}

		///<summary>A payment that was not sent, or refused, since the claim is not as the window showed it: the payment that is there now may be the same one. The window shows the claim again after it.</summary>
		public static ApiException MakeClaimChanged(string requestId="") {
			return ApiPreconditionFailedException.WithMessage(ApiOperations.ReceiveClaimPayment.OperationId,CodeClaimChanged,requestId,
				G("The claim was changed after this window read it, so nothing was saved now. The window shows it as it is now. Look at its payments: this one may be there already."));
		}

		///<summary>The program's own, of MakeClaimChanged.</summary>
		public const string CodeClaimChanged="claim_changed_since_read";

		///<summary>For a window that has closed what was typed in by the time it is saved, and so has no button to press again: the same save is sent again as often as the user says so. funcSend sends it
		///with what it was sent with before (its Idempotency-Key); funcAskAgain shows the text and returns whether to try again. Null: not asked.</summary>
		public static T TryAgain<T>(Func<T> funcSend,Func<string,bool>? funcAskAgain) {
			while(true) {
				try {
					return funcSend();
				}
				catch(ApiException ex) when(funcAskAgain!=null && IsMaybeUnfinished(ex)) {
					ApiLog.Write("A save of money may be unfinished: "+ex.ToLogLine());
					if(!funcAskAgain(GetText(ex,isAskingAgain:true))) {
						throw;
					}
				}
			}
		}

		private static string G(string text) {
			return Lans.g(LAN,text);
		}
	}
}
