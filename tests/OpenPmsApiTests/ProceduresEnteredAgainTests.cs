// MA-ROUTE-PROC (docs/port-notes/API-ROWS.md): a click in the Chart, a quick charge of the Account and Quick Add of an appointment whose answer was lost, and the same click again: staff are asked whether it is the
// same one, as Payment asks, and it is there once or twice as they say. Two clicks that were answered are two. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProceduresEnteredAgainTests {
		private ProceduresApiKit _kit=null!;
		private readonly List<ApiQuestion> _listQuestions=new List<ApiQuestion>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ProceduresApiKit();
			_kit.ServeCreate();
			B.ProcedureCodes.FillCacheFromTable(B.Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=31,ProcCode="Z0001" } },"ProcedureCode"));
		}

		[TestCleanup]
		public void TestCleanup() {
			B.ProcedureCodes.ClearCache();
			_kit.Dispose();
		}

		#region The rig
		private delegate ProceduresEntered Enter(Func<ApiQuestion,string?> funcAsk,params string[] arrayTeeth);

		private static B.Procedure Make(string toothNum) {
			return ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,x => x.ToothNum=toothNum);
		}

		///<summary>A click makes its rows anew each time, one for each tooth.</summary>
		private static ProceduresEntered Click(Func<ApiQuestion,string?> funcAsk,params string[] arrayTeeth) {
			return ProcedureSaves.EnterClick(5,arrayTeeth.Select(Make).ToList(),null,x => null,(x,procedure) => funcAsk(x));
		}

		private static ProceduresEntered Charge(Func<ApiQuestion,string?> funcAsk,params string[] arrayTeeth) {
			return ProcedureSaves.CreateQuickCharges(arrayTeeth.Select(x => {
				B.Procedure procedure=Make(x);
				procedure.ProcStatus=B.ProcStat.C;
				return new ProcedureSave(procedure,procedure.Copy()) { IsQuickAdd=true };
			}).ToList(),(x,procedure) => funcAsk(x));
		}

		private static ProceduresEntered QuickAdd(Func<ApiQuestion,string?> funcAsk,params string[] arrayTeeth) {
			ProceduresEntered proceduresEntered=new ProceduresEntered();
			proceduresEntered.Entered.AddRange(arrayTeeth.Select(Make));
			AppointmentProcedures.Add(5,proceduresEntered.Entered,new DateTime(2026,12,28),null,funcAsk);
			return proceduresEntered;
		}

		private Func<ApiQuestion,string?> Answer(string? value) {
			return x => {
				_listQuestions.Add(x);
				return value;
			};
		}

		private static string? Never(ApiQuestion apiQuestion) {
			throw new AssertFailedException("Asked: "+apiQuestion.Text);
		}

		///<summary>It is carried out, and its answer never comes. One quick charge by itself is then among the refused, everything else throws.</summary>
		private void Lose(Func<ProceduresEntered> func) {
			_kit.Api.CountAnswersToLose=10;//the transport's own tries too
			try {
				Assert.AreEqual(typeof(ApiUnavailableException),func().Refused.Single().apiException.GetType());
			}
			catch(ApiUnavailableException) {
				//as wanted
			}
			finally {
				_kit.Api.CountAnswersToLose=0;
			}
		}

		///<summary>Each way of entering, with one procedure and with two.</summary>
		private void ForEach(Action<Enter,string[],string> action) {
			foreach((string name,Enter enter) in new (string,Enter)[] { ("click",Click),("quick charge",Charge),("Quick Add",QuickAdd) }) {
				foreach(string[] arrayTeeth in new[] { new[] { "3" },new[] { "3","4" } }) {
					_kit.Api.Documents.Clear();
					_listQuestions.Clear();
					action(enter,arrayTeeth,name+" of "+arrayTeeth.Length);
				}
			}
		}

		private int CountStored() {
			return _kit.Api.Documents.Count;
		}
		#endregion The rig

		[TestMethod]
		public void TheSameClick_AfterALostAnswer_IsTheSameOne_AndIsThereOnce() {
			ForEach((enter,arrayTeeth,name) => {
				Lose(() => enter(Never,arrayTeeth));
				Assert.AreEqual(arrayTeeth.Length,CountStored(),name);
				ProceduresEntered proceduresEntered=enter(Answer(EnteredAgain.ChoiceSame),arrayTeeth);
				Assert.AreEqual(arrayTeeth.Length,CountStored(),name);
				CollectionAssert.AreEquivalent(_kit.Api.Documents.Keys.ToList(),proceduresEntered.Entered.Select(x => ProceduresApiKit.PathOf(x.ProcNum)).ToList(),name);
				ApiQuestion apiQuestion=_listQuestions.Single();
				Assert.AreEqual(EnteredAgain.CodeEnteredAgain,apiQuestion.Code);
				StringAssert.StartsWith(apiQuestion.Text,"The entry of Z0001 #3",name);
				Assert.AreEqual(arrayTeeth.Length>1,apiQuestion.Text.Contains("Z0001 #4",StringComparison.Ordinal),name);
				StringAssert.Contains(apiQuestion.Text," for this patient got no answer at ");
				StringAssert.Contains(apiQuestion.Text,"choose Cancel and look at the Chart or the account.");
				enter(Never,arrayTeeth);//answered: the next one is another one
				Assert.AreEqual(2*arrayTeeth.Length,CountStored(),name);
			});
		}

		///<summary>Two films of the same code, two charges on purpose.</summary>
		[TestMethod]
		public void TwoClicksThatWereAnswered_AreTwo_AndNobodyIsAsked() {
			ForEach((enter,arrayTeeth,name) => {
				enter(Never,arrayTeeth);
				enter(Never,arrayTeeth);
				Assert.AreEqual(2*arrayTeeth.Length,CountStored(),name);
			});
		}

		[TestMethod]
		public void AnotherTooth_AfterALostAnswer_IsAnotherOne_AndNobodyIsAsked() {
			ForEach((enter,arrayTeeth,name) => {
				Lose(() => enter(Never,arrayTeeth));
				enter(Never,"14");
				Assert.AreEqual(arrayTeeth.Length+1,CountStored(),name);
				enter(Answer(EnteredAgain.ChoiceSame),arrayTeeth);//what came between does not make it another one
				Assert.AreEqual(arrayTeeth.Length+1,CountStored(),name);
			});
		}

		[TestMethod]
		public void AnotherOne_IsSavedToo() {
			ForEach((enter,arrayTeeth,name) => {
				Lose(() => enter(Never,arrayTeeth));
				enter(Answer(EnteredAgain.ChoiceOther),arrayTeeth);
				Assert.AreEqual(2*arrayTeeth.Length,CountStored(),name);
				Assert.AreEqual(1,_listQuestions.Count,name);
				enter(Answer(EnteredAgain.ChoiceSame),arrayTeeth);//ends the first one
				Assert.AreEqual(2*arrayTeeth.Length,CountStored(),name);
			});
		}

		///<summary>Cancel: nothing is sent, neither together nor one by one, and it is asked again the next time.</summary>
		[TestMethod]
		public void Cancel_EntersNothing() {
			ForEach((enter,arrayTeeth,name) => {
				Lose(() => enter(Never,arrayTeeth));
				_kit.TakeRequests();
				Assert.AreEqual(EnteredAgain.CodeEnteredAgain,Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => enter(Answer(null),arrayTeeth)).Code,name);
				_kit.AssertRequests();
				Assert.AreEqual(1,_listQuestions.Count,name);
				enter(Answer(EnteredAgain.ChoiceSame),arrayTeeth);
				Assert.AreEqual(2,_listQuestions.Count,name);
				Assert.AreEqual(arrayTeeth.Length,CountStored(),name);
			});
		}

		///<summary>The click is refused as a whole, so its procedures go one by one, and the second of them is one that got no answer before. Cancel there: the first one is entered, and shows.</summary>
		[TestMethod]
		public void Cancel_AtALaterOneOfTheClick_ShowsWhatWasEnteredBefore() {
			_kit.ServeCreate(call => {
				if(call.Body["Entries"]!.AsArray().Count>1) {
					throw ProceduresApiKit.Refused(422,"validation_failed","One of them can't be entered.");
				}
			});
			Lose(() => Click(Never,"4"));
			ProceduresEntered proceduresEntered=Click(Answer(null),"3","4","5");
			Assert.AreEqual("3",proceduresEntered.Entered.Single().ToothNum);
			Assert.IsTrue(proceduresEntered.Entered.Single().ProcNum>0);
			Assert.AreEqual(1,_listQuestions.Count);
			Assert.AreEqual(2,CountStored(),"The one without an answer, and the first of the click.");
		}

		///<summary>The API answers a key as the first time, also when the procedure was deleted since. Staff are told, and the next click enters it.</summary>
		[TestMethod]
		public void TheFirstOneWasDeletedSince_IsSaid_AndTheNextClickEntersIt() {
			ForEach((enter,arrayTeeth,name) => {
				Lose(() => enter(Never,arrayTeeth));
				_kit.Api.Documents.Values.Last()["ProcStatus"]=nameof(B.ProcStat.D);
				ApiException apiException;
				try {
					apiException=enter(Answer(EnteredAgain.ChoiceSame),arrayTeeth).Refused.First().apiException;
				}
				catch(ApiException ex) {
					apiException=ex;
				}
				Assert.AreEqual(MoneySaves.CodeDeletedSince,apiException.Code,name);
				Assert.AreEqual(arrayTeeth.Length,CountStored(),name);
				enter(Never,arrayTeeth);
				Assert.AreEqual(2*arrayTeeth.Length,CountStored(),name);
			});
		}

		///<summary>A save asks for no name, and a code that this computer doesn't know stops neither the save nor the question.</summary>
		[TestMethod]
		public void ACodeThatIsNotKnownHere_IsLeftOutOfTheQuestion() {
			ProceduresEntered ClickUnknown(Func<ApiQuestion,string?> funcAsk,string toothNum) {
				B.Procedure procedure=Make(toothNum);
				procedure.CodeNum=32;
				procedure.Surf="";
				return ProcedureSaves.EnterClick(5,new List<B.Procedure> { procedure },null,x => null,(x,procedureAsked) => funcAsk(x));
			}
			foreach((string toothNum,string text) in new[] { ("3","The entry of #3 for this patient got no answer at "),("","The entry of procedures for this patient got no answer at ") }) {
				_kit.Api.Documents.Clear();
				_listQuestions.Clear();
				Lose(() => ClickUnknown(Never,toothNum));
				ClickUnknown(Answer(EnteredAgain.ChoiceSame),toothNum);
				StringAssert.StartsWith(_listQuestions.Single().Text,text);
				Assert.AreEqual(1,CountStored());
			}
		}

		///<summary>The Chart and the Account show it with the buttons of the Payment window, Cancel the default.</summary>
		[TestMethod]
		public void TheQuestion_HasTheButtonsOfThePaymentWindow() {
			ApiQuestion apiQuestion=EnteredAgain.MakeQuestion(new ApiKeptEntry("a",new[] { 0m },"The entry of Z0001 for this patient",ApiOperations.CreateProcedures),DateTimeOffset.UtcNow);
			try {
				foreach((DialogResult dialogResult,string? answer) in new (DialogResult,string?)[] { (DialogResult.Yes,EnteredAgain.ChoiceSame),(DialogResult.No,EnteredAgain.ChoiceOther),(DialogResult.Cancel,null) }) {
					ClaimsApiQuestionL.FuncShowOverride=(text,messageBoxButtons,arrayLabels,messageBoxDefaultButton) => {
						Assert.AreEqual("Same One: Keep One|Another One: Save It Too|Cancel "+MessageBoxDefaultButton.Button3,string.Join("|",arrayLabels!)+" "+messageBoxDefaultButton);
						return dialogResult;
					};
					Assert.AreEqual(answer,ProceduresQuestionL.For(new B.Patient { PatNum=5 },x => Make("3"))(apiQuestion));
				}
			}
			finally {
				ClaimsApiQuestionL.FuncShowOverride=null;
			}
		}
	}
}
