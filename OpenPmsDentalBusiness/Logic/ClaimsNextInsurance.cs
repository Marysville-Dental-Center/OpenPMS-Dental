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
		///Returns what funcSend returned (null when a question was cancelled).</summary>
		public static T? SendAsking<T>(Func<Func<ApiQuestion,string?>,T?> funcSend,Func<ApiQuestion,string?>? funcAsk=null,
			Action<IReadOnlyList<long>>? actionPrint=null) where T:class
		{
			Func<ApiQuestion,string?> funcAskUsed=funcAsk??FuncAskProgram??(apiQuestion => null);
			List<long> listClaimNumsToPrint=new List<long>();
			T? result=funcSend(apiQuestion => {
				string? value=funcAskUsed(apiQuestion);
				if(IsNextInsuranceQuestion(apiQuestion)) {
					listClaimNumsToPrint.Clear();
					if(value==ChoicePrint) {
						listClaimNumsToPrint.AddRange(apiQuestion.ClaimNums);
					}
				}
				return value;
			});
			if(result==null || listClaimNumsToPrint.Count==0) {
				return result;
			}
			Action<IReadOnlyList<long>>? actionPrintUsed=actionPrint??ActionPrintProgram;
			if(actionPrintUsed==null) {
				ApiLog.Write("CLAIMS-MOVE: "+listClaimNumsToPrint.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)
					+" claims of the next insurance were set waiting to send to be printed; nothing here prints them.");
				return result;
			}
			actionPrintUsed(listClaimNumsToPrint);
			return result;
		}
	}
}
