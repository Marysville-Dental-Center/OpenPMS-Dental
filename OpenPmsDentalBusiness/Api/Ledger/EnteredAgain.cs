// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): something that staff entered got no answer, its window was closed, and one of the same amount is entered for the same patient. The program can't know
// whether it is the same one, so it asks before it saves, and never decides by itself: with a new key the same one would be there twice, and with the old key another one would not be there at all. One home for
// the question, its words and its answers, for the ledger's saves and the claims'.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static partial class EnteredAgain {
		private const string LAN="EnteredAgain";
		///<summary>The question's code. The program's own: the API never asks it. Shown with buttons of these words, and Cancel (ClaimsApiQuestionL.AskLabels), which is null.</summary>
		public const string CodeEnteredAgain="entered_again";
		public const string ChoiceSame="Same";
		public const string ChoiceOther="Other";

		///<summary>Asks about each entry without an answer that this one may be. Returns the one that it is, whose key it is saved with; null when there is none, or it is another one. When the user goes no further,
		///it throws ApiConfirmDeclinedException, with nothing sent. saved: what the window saves; it is not asked about again when it is another one. signature: what is saved now,
		///for a save that is known by less than its whole content and sends the first one again word for word: when the two differ, the question says so.</summary>
		internal static ApiKeptSave? Ask(ApiSession apiSession,object saved,ApiKeptEntry apiKeptEntry,Func<ApiQuestion,string?> funcAsk,string? signature=null) {
			HashSet<string> hashSetAsked=new HashSet<string>(StringComparer.Ordinal);
			foreach((ApiKeptSave apiKeptSave,DateTimeOffset dateTime) in apiSession.KeptSaves.GetUnanswered(saved,apiKeptEntry)) {
				if(!hashSetAsked.Add(apiKeptSave.IdempotencyKey)) {
					continue;//the same one, sent again with something else changed
				}
				string? value=funcAsk(MakeQuestion(apiKeptSave.Entry!,dateTime,isOneOfSeveral:apiKeptSave.Entry!.Amounts.Count>1 && apiKeptEntry.Amounts.Count==1,
					isChangedSince:signature!=null && apiKeptSave.Signature!=signature));
				if(value==ChoiceSame) {
					return apiKeptSave;
				}
				if(value!=ChoiceOther) {
					throw new ApiConfirmDeclinedException(new ApiException(apiKeptEntry.Operation.OperationId,409,CodeEnteredAgain,"","Not answered."));
				}
				apiSession.KeptSaves.NoteOther(saved,apiKeptSave);
			}
			return null;
		}

		///<summary>apiKeptEntry: what got no answer. dateTimeTried: when, of its first try. isOneOfSeveral: that save made several, and what is entered now may be one of them. isChangedSince: what is saved now has another content,
		///and the first one is kept as it was.</summary>
		public static ApiQuestion MakeQuestion(ApiKeptEntry apiKeptEntry,DateTimeOffset dateTimeTried,bool isOneOfSeveral=false,bool isChangedSince=false) {
			DateTime dateTime=PracticeClock.FromApi(dateTimeTried);//staff read it on the practice's clock
			string time=(dateTime.Date==PracticeClock.GetNow().Date ? "" : dateTime.ToShortDateString()+" ")+dateTime.ToShortTimeString();
			return new ApiQuestion(CodeEnteredAgain,string.Format(G("{0} got no answer at {1}."),apiKeptEntry.Text,time)+" "+(isOneOfSeveral ? G("Is this one of them?") : G("Is this the same one?"))+"\r\n\r\n"
				+(isOneOfSeveral ? G("If it is, nothing more is saved, and the first ones are kept.") : G("If it is, it is saved only when the first one is not there."))+" "
				+(isChangedSince ? G("It is kept as it was at the first try: what was changed since then is not in it.")+" " : "")
				+(apiKeptEntry.TextUnsure!="" ? apiKeptEntry.TextUnsure : G("If you aren't sure, choose Cancel and look at the account.")),
				new[] { (isOneOfSeveral ? G("One of Them: Don't Save Again") : G("Same One: Keep One"),ChoiceSame),(G("Another One: Save It Too"),ChoiceOther) });
		}

		///<summary>Staff said that it is the same one, and the first is there otherwise than this window has it.</summary>
		internal static ApiException MakeDifferent(ApiException apiException) {
			return new ApiException(apiException.OperationId,apiException.Status,apiException.Code,apiException.RequestId,
				G("The first one is there, as it was entered then. What is in this window differs from it, and was not saved. Close this window without saving, and change the one that is there."),null,apiException);
		}

		private static string G(string text) {
			return Lans.g(LAN,text);
		}
	}
}
