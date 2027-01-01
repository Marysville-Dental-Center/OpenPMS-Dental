// TYPED-TEXT (docs/port-notes/LOST-CHANGES.md): the notes that the modules save by themselves. One that is not saved goes back into its box, or is shown; it is never saved in another user's sign-in, and never shown
// to another user. Without a database: the box is a window's, the save is the test's. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientNoteTests {
		private const string NOTE="Half a sentence";
		private const string NOTE_OF="Family Financial Notes, Example, Ann";
		private readonly List<string> _listShown=new List<string>();
		private readonly List<string> _listAsked=new List<string>();
		private readonly ManualResetEventSlim _manualResetEventSlim=new ManualResetEventSlim();
		private PatientsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new PatientsKit();
			PatientNoteL.IsLogOffForced=false;
			PatientNoteL.ActionShowOverride=_listShown.Add;
			ChangedElsewhereL.FuncAskOverride=x => {
				_listAsked.Add(x);
				return false;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			_manualResetEventSlim.Set();
			BackgroundSaves.Shared.WaitForClosing(TimeSpan.FromSeconds(30));
			ChangedElsewhereL.FuncAskOverride=null;
			PatientNoteL.ActionShowOverride=null;
			PatientNoteL.IsLogOffForced=false;
			_kit.Dispose();
			_manualResetEventSlim.Dispose();
		}

		#region Helpers
		private static ApiException Refused() {
			return new ApiException(ApiOperations.UpdatePatientNote.OperationId,403,"permission_denied","","You may not do this.");
		}

		private static ApiFieldsChangedException ChangedElsewhere() {
			return new ApiFieldsChangedException(ApiOperations.UpdatePatientNote,"note",new[] { KeyValuePair.Create("FamFinancial",(JsonNode?)"Of somebody else") },() => { });
		}

		private static void WithBox(Action<Control> action) {
			WindowRig.Run(() => {
				using Form form=new Form { ShowInTaskbar=false,Opacity=0 };
				form.Show();
				action(form);
			});
		}

		///<summary>Until nothing is under way, and its window has heard of it.</summary>
		private static void Finish() {
			DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
			while(BackgroundSaves.Shared.IsBusy()) {
				Assert.IsTrue(DateTime.Now<dateTimeEnd,"The saves do not end.");
				Application.DoEvents();
				Thread.Sleep(5);
			}
			Application.DoEvents();
		}

		private static void SignIn(long userNum) {
			B.Security.CurUser=new B.Userod { UserNum=userNum,UserName="Synthetic" };
			PatientNoteL.TellWaiting();
		}
		#endregion Helpers

		[TestMethod]
		public void RefusedInTheBackground_TheBoxTakesTheNoteBack_ElseItIsShown() {
			WithBox(control => {
				bool isBoxThere=true;
				int countPutBack=0;
				bool PutBack() {
					countPutBack++;
					return isBoxThere;
				}
				PatientNoteL.Save(control,EnumNoteSave.Unasked,NOTE,() => throw Refused(),PutBack,NOTE_OF);
				Finish();
				Assert.AreEqual(1,countPutBack);
				Assert.AreEqual(0,_listShown.Count,"it is in its box");
				isBoxThere=false;
				PatientNoteL.Save(control,EnumNoteSave.Unasked,NOTE,() => throw Refused(),PutBack,NOTE_OF);
				Finish();
				Assert.AreEqual(2,countPutBack);
				StringAssert.Contains(_listShown[0],NOTE_OF);
				StringAssert.EndsWith(_listShown[0],NOTE);
				//The box goes to another patient while something is under way: the note is not for that box
				isBoxThere=true;
				BackgroundSaves.Shared.Run(() => _manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				PatientNoteL.Save(control,EnumNoteSave.BoxReplaced,NOTE,() => throw Refused(),PutBack,NOTE_OF);
				_manualResetEventSlim.Set();
				Finish();
				Assert.AreEqual(2,countPutBack);
				Assert.AreEqual(2,_listShown.Count);
			});
		}

		///<summary>The user logs off while a note waits for its turn: it is not saved in the next user's session, and only its own user reads it, once.</summary>
		[TestMethod]
		public void LoggedOffBeforeItsTurn_ItIsNotSavedForAnother_AndWaitsForItsOwnUser() {
			WithBox(control => {
				int countPutBack=0;
				int countSaved=0;
				BackgroundSaves.Shared.Run(() => _manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				PatientNoteL.Save(control,EnumNoteSave.Unasked,NOTE,() => {
					ApiConnection.GetSession();//as each call of a save does; a session of a sign-in that has ended is refused before anything is sent
					countSaved++;
				},() => {
					countPutBack++;
					return true;
				},NOTE_OF);
				ApiConnection.EndSession();
				B.Security.CurUser=null;
				_manualResetEventSlim.Set();
				Finish();
				Assert.AreEqual(0,countSaved);
				Assert.AreEqual(0,countPutBack,"the box is the next user's");
				Assert.AreEqual(0,_listShown.Count,"nothing shows at the log-on window");
				SignIn(78);
				Assert.AreEqual(0,_listShown.Count,"another user never reads it");
				SignIn(77);
				Assert.AreEqual(1,_listShown.Count);
				StringAssert.Contains(_listShown[0],NOTE_OF);
				StringAssert.EndsWith(_listShown[0],NOTE);
				SignIn(77);
				Assert.AreEqual(1,_listShown.Count,"once");
			});
		}

		///<summary>The program logs off by itself: no question and no message box stands in its way.</summary>
		[TestMethod]
		public void AForcedLogOff_AsksAndShowsNothing_AndTheTextWaits() {
			WithBox(control => {
				PatientNoteL.IsLogOffForced=true;
				PatientNoteL.Save(control,EnumNoteSave.BoxReplaced,NOTE,() => throw ChangedElsewhere(),() => true,NOTE_OF);
				PatientNoteL.Save(control,EnumNoteSave.BoxLeft,"Another note",() => throw Refused(),() => true);
				PatientNoteL.Tell("A draft");
				Assert.AreEqual(0,_listAsked.Count);
				Assert.AreEqual(0,_listShown.Count);
				SignIn(78);
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				Assert.AreEqual(1,_listShown.Count,"all in one window");
				StringAssert.Contains(_listShown[0],NOTE);
				StringAssert.Contains(_listShown[0],"Another note");
				StringAssert.Contains(_listShown[0],"A draft");
				PatientNoteL.Tell("Not forced any more");
				Assert.AreEqual("Not forced any more",_listShown[1]);
			});
		}

		///<summary>The server took the save and its answer was lost: the note may be there, and "not saved" had it entered twice. What never went out was not saved.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void AForcedLogOff_SaysWhetherANoteMayHaveBeenSaved() {
			_kit.Server.FuncRaw=x => x.Method=="GET" ? null : new FakeRawAnswer { IsAnswerLost=true };
			WithBox(control => {
				PatientNoteL.IsLogOffForced=true;
				PatientNoteL.Save(control,EnumNoteSave.BoxLeft,NOTE,
					() => OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride!().Send<ApiEmpty>(new ApiCall(ApiOperations.LogPrinting) { Body=new JsonObject() }),() => true,NOTE_OF);
				SignIn(77);
				StringAssert.Contains(_listShown[0],"This note may have been saved, or not.");
				Assert.IsFalse(_listShown[0].Contains("not saved"),_listShown[0]);
				PatientNoteL.IsLogOffForced=true;
				PatientNoteL.Save(control,EnumNoteSave.BoxLeft,NOTE,() => throw new ApiUnavailableException("updatePatientNote",ApiException.GetNotAvailableText()),() => true,NOTE_OF);
				SignIn(77);
				StringAssert.Contains(_listShown[1],"This note was not saved:");
			});
		}

		///<summary>A payment window whose last save got no answer, when the program logs off by itself: its question kept the user signed in, or was closed and nobody heard of it.</summary>
		[TestMethod]
		public void ALedgerWindowWithoutAnAnswer_AtAForcedLogOff_AsksNothing_AndItsUserIsTold() {
			List<string> listTexts=WindowRig.Run(() => {
				using Form form=new Form { Text="Payment",ShowInTaskbar=false,Opacity=0 };
				form.Show();
				PatientNoteL.IsLogOffForced=true;
				Assert.IsTrue(LedgerL.IsCloseConfirmed(form,false,"Example, Ann"),"nothing is unfinished");
				Assert.IsTrue(LedgerL.IsCloseConfirmed(form,true,"Example, Ann"),"it closes");
				SignIn(78);
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				StringAssert.Contains(_listShown[0],"Payment, Example, Ann\r\nThe last save got no answer");
				Assert.AreEqual(1,_listShown.Count);
			},PressNo);
			Assert.AreEqual(0,listTexts.Count,"no question");
		}

		[TestMethod]
		public void ALedgerWindowsQuestion_ThatALogOffCloses_IsTold_AndANoIsNot() {
			WindowRig.Run(() => {
				using Form form=new Form { Text="Payment",ShowInTaskbar=false,Opacity=0 };
				form.Show();
				Assert.IsFalse(LedgerL.IsCloseConfirmed(form,true));
				SignIn(77);
				Assert.AreEqual(0,_listShown.Count,"No: the user is there, and goes on in the window");
			},PressNo);
			WindowRig.Run(() => {
				using Form form=new Form { Text="Payment",ShowInTaskbar=false,Opacity=0 };
				form.Show();
				Assert.IsFalse(LedgerL.IsCloseConfirmed(form,true));
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				StringAssert.Contains(_listShown[0],"Payment\r\nThe last save got no answer");
			},form => {
				PatientNoteL.IsLogOffForced=true;//and then it is closed
				return PressNo(form);
			});
		}

		private static bool PressNo(Form form) {
			IButtonControl? button=form.Controls.OfType<IButtonControl>().FirstOrDefault(x => ((Control)x).Text.Replace("&","")=="No");
			if(button==null) {
				return false;
			}
			form.BeginInvoke(new Action(button.PerformClick));
			return true;
		}

		///<summary>The user went away while the question stood on the screen, and the program logged them off, which closes it: nobody has answered it, so the typed text is not dropped, and the next user has nothing of it.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AQuestionThatALogOffCloses_IsNoAnswer(bool isNextUserThere) {
			ChangedElsewhereL.FuncAskOverride=x => {
				if(isNextUserThere) {//Windows was locked: the log-off and the next sign-in ran inside the question's own loop
					ApiConnection.EndSession();
					SignIn(78);
				}
				else {
					PatientNoteL.IsLogOffForced=true;
				}
				return false;
			};
			WithBox(control => {
				bool isLeft=false;
				PatientNoteL.Save(control,EnumNoteSave.BoxLeft,NOTE,() => throw ChangedElsewhere(),() => throw new InvalidOperationException("The box is not the user's any more."),NOTE_OF,actionLeft:x => isLeft=true);
				Assert.IsFalse(isLeft);
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				StringAssert.Contains(_listShown[0],NOTE_OF);
				StringAssert.EndsWith(_listShown[0],NOTE);
			});
		}

		///<summary>What is shown to be copied is closed by the log-off, perhaps before anybody read it: it comes again.</summary>
		///<summary>The API is away and the program closes: a note that waits for an answer would be gone without a word.</summary>
		[TestMethod]
		public void WithoutAnAnswer_WhenTheProgramCloses_TheNoteIsShownOnce() {
			WithBox(control => {
				PatientNoteL.TellUnderWay();
				Assert.AreEqual(0,_listShown.Count,"nothing is under way");
				PatientNoteL.Save(control,EnumNoteSave.Unasked,"Saved",() => { },() => true,"Another note");
				Finish();
				BackgroundSaves.Shared.Run(() => _manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				PatientNoteL.Save(control,EnumNoteSave.Unasked,"Half",() => throw Refused(),() => false,NOTE_OF);
				PatientNoteL.Save(control,EnumNoteSave.BoxReplaced,NOTE,() => throw Refused(),() => false,NOTE_OF);
				PatientNoteL.TellUnderWay();
				Assert.AreEqual(1,_listShown.Count);
				StringAssert.EndsWith(_listShown[0],"open again.\r\n\r\n"+NOTE_OF+":\r\n\r\n"+NOTE,"what was typed last, and nothing that was saved");
				_manualResetEventSlim.Set();
				Finish();
				Assert.AreEqual(1,_listShown.Count,"once");
			});
		}

		///<summary>Another user is signed in when the program closes, and the note of the one before still waits for its answer.</summary>
		[TestMethod]
		public void WithoutAnAnswer_WhenAnotherUserClosesTheProgram_TheNoteIsNotShownToThem() {
			WithBox(control => {
				BackgroundSaves.Shared.Run(() => _manualResetEventSlim.Wait(TimeSpan.FromSeconds(30)));
				PatientNoteL.Save(control,EnumNoteSave.Unasked,NOTE,() => { },() => false,NOTE_OF);
				SignIn(78);
				PatientNoteL.TellUnderWay();
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				StringAssert.EndsWith(_listShown[0],NOTE);
			});
		}

		[TestMethod]
		public void ATextThatALogOffCloses_IsShownAgain() {
			PatientNoteL.ActionShowOverride=null;
			List<string> listTitles=WindowRig.Run(() => {
				PatientNoteL.Tell(NOTE);
				SignIn(78);
				PatientNoteL.ActionShowOverride=_listShown.Add;
				SignIn(78);
				Assert.AreEqual(0,_listShown.Count);
				SignIn(77);
				StringAssert.EndsWith(_listShown[0],NOTE);
			},form => {
				PatientNoteL.IsLogOffForced=true;//and then it is closed
				return false;
			});
			Assert.AreEqual(1,listTitles.Count);
		}

		[TestMethod]
		public void ChangedElsewhere_WithoutYes_TheNoteStaysOrTheCallerHearsOfIt() {
			WithBox(control => {
				int countPutBack=0;
				bool PutBack() {
					countPutBack++;
					return true;
				}
				PatientNoteL.Save(control,EnumNoteSave.BoxLeft,NOTE,() => throw ChangedElsewhere(),PutBack);
				Assert.AreEqual(1,countPutBack);
				StringAssert.Contains(_listAsked[0],"Of somebody else");
				StringAssert.Contains(_listAsked[0],NOTE);
				ApiFieldsChangedException? exLeft=null;
				PatientNoteL.Save(control,EnumNoteSave.BoxReplaced,NOTE,() => throw ChangedElsewhere(),PutBack,actionLeft:x => exLeft=x);
				Assert.IsNotNull(exLeft);
				Assert.AreEqual(1,countPutBack);
				Assert.AreEqual(2,_listAsked.Count);
				Assert.AreEqual(0,_listShown.Count,"both texts were in the question");
			});
		}
	}
}
