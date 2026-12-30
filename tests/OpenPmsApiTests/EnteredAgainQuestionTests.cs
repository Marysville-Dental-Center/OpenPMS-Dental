// MA-ROUTE-LEDGER (docs/specs/unfinished-ledger-saves.md): the question whether what is entered now is the same as what got no answer before: when it is asked, its words, and what each button answers.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EnteredAgainQuestionTests {
		private static ApiKeptEntry MakeEntry(string key="payment 5",params decimal[] arrayAmounts) {
			return new ApiKeptEntry(key,arrayAmounts.Length==0 ? new[] { 100m } : arrayAmounts,"A payment of 100.00 for this patient",ApiOperations.SavePayment);
		}

		private static ApiKeptSave MakeSave(ApiKeptEntry apiKeptEntry,string signature="save") {
			return new ApiKeptSave(signature,"",new JsonObject(),entry:apiKeptEntry);
		}

		[TestMethod]
		public void TheQuestion_SaysWhatAndWhen_AndEachButtonWhatItDoes() {
			DateTime dateTime=DateTime.Today.AddMinutes(30);
			ApiQuestion apiQuestion=EnteredAgain.MakeQuestion(MakeEntry(),new DateTimeOffset(dateTime));
			StringAssert.StartsWith(apiQuestion.Text,"A payment of 100.00 for this patient got no answer at "+dateTime.ToShortTimeString()+". Is this the same one?\r\n");
			StringAssert.EndsWith(apiQuestion.Text,"choose Cancel and look at the account.");
			CollectionAssert.AreEqual(new[] { "Same One: Keep One=Same","Another One: Save It Too=Other" },apiQuestion.Choices.Select(x => x.label+"="+x.value).ToArray());
			dateTime=dateTime.AddDays(-1);
			apiQuestion=EnteredAgain.MakeQuestion(MakeEntry(),new DateTimeOffset(dateTime));
			StringAssert.Contains(apiQuestion.Text,"at "+dateTime.ToShortDateString()+" "+dateTime.ToShortTimeString()+".","Yesterday's has its date.");
			apiQuestion=EnteredAgain.MakeQuestion(MakeEntry(),DateTimeOffset.Now,isOneOfSeveral:true);
			StringAssert.Contains(apiQuestion.Text,"Is this one of them?");
			Assert.AreEqual("One of Them: Don't Save Again",apiQuestion.Choices[0].label);
		}

		///<summary>Cancel is the default button: pressing Enter decides nothing.</summary>
		[TestMethod]
		public void TheButtons_AnswerTheQuestion_AndCancelIsTheDefault() {
			try {
				foreach((DialogResult dialogResult,string? value) in new (DialogResult,string?)[] { (DialogResult.Yes,EnteredAgain.ChoiceSame),(DialogResult.No,EnteredAgain.ChoiceOther),(DialogResult.Cancel,null) }) {
					ClaimsApiQuestionL.FuncShowOverride=(text,messageBoxButtons,arrayLabels,messageBoxDefaultButton) => {
						Assert.AreEqual(MessageBoxButtons.YesNoCancel,messageBoxButtons);
						CollectionAssert.AreEqual(new[] { "Same One: Keep One","Another One: Save It Too","Cancel" },arrayLabels);
						Assert.AreEqual(MessageBoxDefaultButton.Button3,messageBoxDefaultButton);
						return dialogResult;
					};
					Assert.AreEqual(value,ClaimsApiQuestionL.Ask(EnteredAgain.MakeQuestion(MakeEntry(),DateTimeOffset.Now)));
				}
			}
			finally {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
		}

		///<summary>Only while the end of the first one is not known, and only for the same kind and amount.</summary>
		[TestMethod]
		public void AnEntry_IsFound_UntilItsEndIsKnown() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			ApiKeptSaves apiKeptSaves=new ApiKeptSaves(manualTimeProvider);
			object saved=new object[1];
			int Count(ApiKeptEntry apiKeptEntry) => apiKeptSaves.GetUnanswered(saved,apiKeptEntry).Count;
			ApiKeptSave apiKeptSave=MakeSave(MakeEntry());
			Assert.AreEqual(0,Count(MakeEntry()));
			DateTimeOffset dateTimeFirst=manualTimeProvider.GetUtcNow();
			apiKeptSaves.NoteMoney(apiKeptSave,isSettled:false);
			manualTimeProvider.Advance(TimeSpan.FromMinutes(5));
			apiKeptSaves.NoteMoney(apiKeptSave,isSettled:false);
			Assert.AreEqual(dateTimeFirst,apiKeptSaves.GetUnanswered(saved,MakeEntry()).Single().dateTime,"Of the first try.");
			Assert.AreEqual(0,Count(MakeEntry(key:"payment 6")));
			Assert.AreEqual(0,Count(MakeEntry(arrayAmounts:101m)));
			Assert.AreEqual(1,Count(MakeEntry(arrayAmounts:new[] { 100m,50m })),"One of several.");
			apiKeptSaves.NoteOther(saved,apiKeptSave);
			Assert.AreEqual(0,Count(MakeEntry()));
			Assert.AreEqual(1,apiKeptSaves.GetUnanswered(new object[1],MakeEntry()).Count,"Another window's is asked about.");
			saved=new object[1];
			ApiKeptSave apiKeptSaveSecond=MakeSave(MakeEntry());
			apiKeptSaves.NoteMoney(apiKeptSaveSecond,isSettled:false);
			Assert.AreEqual(2,Count(MakeEntry()));
			apiKeptSaves.NoteMoney(apiKeptSave,isSettled:true);
			Assert.AreSame(apiKeptSaveSecond,apiKeptSaves.GetUnanswered(saved,MakeEntry()).Single().apiKeptSave);
			manualTimeProvider.Advance(TimeSpan.FromHours(23));
			Assert.AreEqual(0,Count(MakeEntry()),"The API forgets a key after 24 hours.");
		}
	}
}
