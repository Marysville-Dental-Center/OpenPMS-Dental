// CLAIMS-MOVE-5 follow-up (docs/specs/claims-move-program.md, section 8, G15): the program's question after a claim is received
// (ClaimL.PromptForPrimaryOrSecondaryClaim) with the claims area served by the OpenPMS API. The API's sendClaims and markClaimsPrinted receive a
// sent or printed claim as no payment and ask it before anything is written (next_insurance_claims, or primary_claims after a medical claim);
// a Print answer leaves the claims it names for the program to print and mark printed without asking again, as the program prints them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDentalBusiness {
	public static class ClaimsNextInsurance {
		///<summary>The question after a received claim: the next insurance's claims (the program's PromptForPrimaryOrSecondaryClaim, true).</summary>
		public const string CodeNextInsuranceClaims="next_insurance_claims";
		///<summary>The same after a medical claim: the primary claims (PromptForPrimaryOrSecondaryClaim, false).</summary>
		public const string CodePrimaryClaims="primary_claims";
		public const string ChoiceWaitingToSend="WaitingToSend";
		public const string ChoiceSend="Send";
		public const string ChoicePrint="Print";
		public const string ChoiceDoNothing="DoNothing";

		///<summary>The program's asker for the API's questions (ClaimsApiQuestionL.Ask), set once at start-up as CrashReport.FuncAppState is; null
		///where no one can be asked (a question is then cancelled: nothing is written).</summary>
		public static Func<ApiQuestion,string?>? FuncAskProgram { get; set; }
		///<summary>The program's print of the claims a Print answer named (ClaimL, as PromptForPrimaryOrSecondaryClaim prints them, each marked
		///printed through markClaimsPrinted without asking again), set once at start-up; null leaves them waiting to send, logged.</summary>
		public static Action<IReadOnlyList<long>>? ActionPrintProgram { get; set; }

		///<summary>LEGACY-SEND, slice LS-4: the program's send of the claims a Send answer named, through its own connections (ClaimL), set once at start-up; null leaves them waiting to send,
		///logged. Only asked while the program sends: the API sends them itself otherwise.</summary>
		public static Action<IReadOnlyList<long>>? ActionSendProgram { get; set; }

		public static bool IsNextInsuranceQuestion(ApiQuestion apiQuestion) {
			return apiQuestion.Code==CodeNextInsuranceClaims || apiQuestion.Code==CodePrimaryClaims;
		}

		///<summary>The answer to a next insurance question that staff closed with Cancel: the program's Cancel does nothing, so Do nothing; when the
		///practice forces the status (no Do nothing offered) the claims are set waiting to send, the choice the force-status preference asks for
		///(a deviation: the program's Cancel would leave them as they are).</summary>
		public static string GetCancelAnswer(ApiQuestion apiQuestion) {
			if(apiQuestion.Choices.Any(x => x.value==ChoiceDoNothing)) {
				return ChoiceDoNothing;
			}
			return ChoiceWaitingToSend;
		}

		///<summary>Sends a request of the area that may ask the next insurance question: funcSend gets the asker to pass to the question loop
		///(funcAsk, else the program's, else none). A Print answer's claims are printed after the request succeeded (actionPrint, else the program's).
		///LEGACY-SEND: so are a Send answer's claims sent by the program, while it sends (ApiClaims.IsProgramSendingForApi): the API only sets them waiting then.
		///Returns what funcSend returned (null when a question was cancelled).</summary>
		public static T? SendAsking<T>(Func<Func<ApiQuestion,string?>,T?> funcSend,Func<ApiQuestion,string?>? funcAsk=null,
			Action<IReadOnlyList<long>>? actionPrint=null) where T:class
		{
			Func<ApiQuestion,string?> funcAskUsed=funcAsk??FuncAskProgram??(apiQuestion => null);
			NextInsuranceAnswer nextInsuranceAnswer=new NextInsuranceAnswer(actionPrint);
			T? result=funcSend(apiQuestion => nextInsuranceAnswer.Ask(apiQuestion,funcAskUsed));
			if(result!=null) {
				nextInsuranceAnswer.CarryOut();
			}
			return result;
		}

		///<summary>What the program does of an answer, once the API set the claims waiting: prints or sends them. Nothing for any other answer.</summary>
		public static void CarryOut(string? answer,IReadOnlyList<long> listClaimNums,Action<IReadOnlyList<long>>? actionPrint=null) {
			if(listClaimNums.Count==0 || (answer!=ChoicePrint && answer!=ChoiceSend)) {
				return;
			}
			Action<IReadOnlyList<long>>? action=answer==ChoicePrint ? actionPrint??ActionPrintProgram : ActionSendProgram;
			if(action==null) {
				ApiLog.Write("CLAIMS-MOVE: "+listClaimNums.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" claims of the next insurance were set waiting to send to be "+(answer==ChoicePrint ? "printed; nothing here prints them." : "sent; nothing here sends them."));
				return;
			}
			action(listClaimNums);
		}
	}

	///<summary>What staff answered to the next insurance's question of one request, for what the program does once the request succeeded.</summary>
	public sealed class NextInsuranceAnswer {
		private readonly Action<IReadOnlyList<long>>? _actionPrint;
		private readonly List<long> _listClaimNumsToPrint=new List<long>();
		private readonly List<long> _listClaimNumsToSend=new List<long>();

		///<summary>actionPrint: in place of the program's print.</summary>
		public NextInsuranceAnswer(Action<IReadOnlyList<long>>? actionPrint) {
			_actionPrint=actionPrint;
		}

		public string? Ask(ApiQuestion apiQuestion,Func<ApiQuestion,string?> funcAsk) {
			string? value=funcAsk(apiQuestion);
			if(ClaimsNextInsurance.IsNextInsuranceQuestion(apiQuestion)) {
				_listClaimNumsToPrint.Clear();
				_listClaimNumsToSend.Clear();
				if(value==ClaimsNextInsurance.ChoicePrint) {
					_listClaimNumsToPrint.AddRange(apiQuestion.ClaimNums);
				}
				else if(value==ClaimsNextInsurance.ChoiceSend && ApiClaims.IsProgramSendingForApi()) {
					_listClaimNumsToSend.AddRange(apiQuestion.ClaimNums);
				}
			}
			return value;
		}

		public void CarryOut() {
			ClaimsNextInsurance.CarryOut(ClaimsNextInsurance.ChoicePrint,_listClaimNumsToPrint,_actionPrint);
			ClaimsNextInsurance.CarryOut(ClaimsNextInsurance.ChoiceSend,_listClaimNumsToSend);
		}
	}
}
