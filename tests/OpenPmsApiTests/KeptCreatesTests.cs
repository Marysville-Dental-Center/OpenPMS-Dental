// API-ROWS (docs/port-notes/API-ROWS.md): a window's new record whose answer was lost is there once when Save is pressed again, also when it was changed in between. The e-mail setup, Electronic Billing's accounts,
// the recalls and a statement, against the fake API, which answers a key as the service does. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Email;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class KeptCreatesTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.ListPartsExtra.Add(FakeRecallsApi.MakePart());
			_server.Email=new FakeEmailApi();
			_server.Statements=new FakeStatementsApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			_server.IsReplaying=true;
			ApiConnection.ETags.Clear();
			ApiEmail.FuncGetSessionOverride=() => _session;
			ApiStatements.FuncGetSessionOverride=() => _session;
			ApiRecalls.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Email || x==ApiArea.Statements || x==ApiArea.Recalls;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiEmail.FuncGetSessionOverride=null;
			ApiStatements.FuncGetSessionOverride=null;
			ApiRecalls.FuncGetSessionOverride=null;
			ApiConnection.ETags.Clear();
			_transport.Dispose();
			_server.Dispose();
		}

		///<summary>The save is carried out, and its answer never comes.</summary>
		private void Lose(Action action) {
			_server.CountAnswersToLose=10;//the transport's own tries too
			Assert.ThrowsExactly<ApiUnavailableException>(action);
			_server.CountAnswersToLose=0;
		}

		private static string? Never(ApiQuestion apiQuestion) {
			throw new AssertFailedException("Asked: "+apiQuestion.Text);
		}

		#region E-mail setup
		///<summary>Save, the answer is lost, Save again: with the same content, and with something changed in between. One record, with what the window has.</summary>
		private void SaveAgain(string resource,Action actionInsert,Action actionChange,Func<long> funcGetNum,string column,string value) {
			foreach(bool isChanged in new[] { false,true }) {
				_server.Email!.DictSetup.Clear();
				Lose(actionInsert);
				if(isChanged) {
					actionChange();
				}
				actionInsert();
				Assert.AreEqual(1,_server.Email!.DictSetup.Count,resource+", changed: "+isChanged);
				Assert.AreEqual(resource+"/"+funcGetNum(),_server.Email!.DictSetup.Keys.Single());
				if(isChanged) {
					Assert.AreEqual(value,(string?)_server.Email!.DictSetup.Values.Single()[column],resource);
				}
				actionInsert();//an answered one is over
				Assert.AreEqual(2,_server.Email!.DictSetup.Count,resource);
			}
		}

		[TestMethod]
		public void AddressTemplateAndAutograph_SavedAgainAfterALostAnswer_AreThereOnce() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="Your visit",BodyText="See you soon.",TemplateType=B.EmailType.Regular };
			SaveAgain("emailtemplates",() => B.EmailTemplates.Insert(emailTemplate),() => emailTemplate.Subject="Tomorrow",() => emailTemplate.EmailTemplateNum,"Subject","Tomorrow");
			B.EmailAutograph emailAutograph=new B.EmailAutograph { Description="Front desk",EmailAddress="",AutographText="Example Dental Office" };
			SaveAgain("emailautographs",() => B.EmailAutographs.Insert(emailAutograph),() => emailAutograph.AutographText="Another text",() => emailAutograph.EmailAutographNum,"AutographText","Another text");
			B.EmailAddress emailAddress=new B.EmailAddress { EmailUsername="frontdesk@example.com",SMTPserver="smtp.example.com",ServerPort=587 };
			SaveAgain("emailaddresses",() => ApiEmail.InsertAddress(emailAddress),() => emailAddress.SMTPserver="mail.example.com",() => emailAddress.EmailAddressNum,"SMTPserver","mail.example.com");
		}

		///<summary>The first content is there, and the change got no answer either: the next Save goes on from there.</summary>
		[TestMethod]
		public void Template_TheChangeGetsNoAnswerEither_IsStillThereOnce() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="Your visit",BodyText="See you soon.",TemplateType=B.EmailType.Regular };
			Lose(() => B.EmailTemplates.Insert(emailTemplate));
			emailTemplate.Subject="Tomorrow";
			_server.FuncRaw=x => x.Method=="PUT" ? new FakeRawAnswer { IsAnswerLost=true } : null;
			Assert.Throws<ApiException>(() => B.EmailTemplates.Insert(emailTemplate));
			_server.FuncRaw=null;
			emailTemplate.Subject="Next week";
			B.EmailTemplates.Insert(emailTemplate);
			Assert.AreEqual("Next week",(string?)_server.Email!.DictSetup.Values.Single()["Subject"]);
		}

		///<summary>What is written to patients keeps an emoji, at the first try and at the one after a lost answer.</summary>
		[TestMethod]
		public void AnEmoji_GoesAsItWasTyped() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="See you soon \U0001F600",BodyText="Until then.",TemplateType=B.EmailType.Regular };
			Lose(() => B.EmailTemplates.Insert(emailTemplate));
			B.EmailTemplates.Insert(emailTemplate);
			Assert.AreEqual("See you soon \U0001F600",(string?)_server.Email!.DictSetup.Values.Single()["Subject"]);
		}

		///<summary>The change is stored, its answer is lost too, and the first text is typed again: what the window has is stored.</summary>
		[TestMethod]
		public void Template_TheFirstTextTypedAgain_AfterAChangeWithoutAnAnswer_IsStored() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="Your visit",BodyText="See you soon.",TemplateType=B.EmailType.Regular };
			Lose(() => B.EmailTemplates.Insert(emailTemplate));
			emailTemplate.Subject="Tomorrow";
			_server.FuncRaw=x => {
				if(x.Method=="PUT") {
					_server.CountAnswersToLose=1;//of this try and of each one after it
				}
				return null;
			};
			Assert.Throws<ApiException>(() => B.EmailTemplates.Insert(emailTemplate));
			_server.FuncRaw=null;
			_server.CountAnswersToLose=0;
			Assert.AreEqual("Tomorrow",(string?)_server.Email!.DictSetup.Values.Single()["Subject"]);
			emailTemplate.Subject="Your visit";
			B.EmailTemplates.Insert(emailTemplate);
			Assert.AreEqual("Your visit",(string?)_server.Email!.DictSetup.Values.Single()["Subject"]);
		}

		///<summary>The first try never got there, and its text would be refused: staff have corrected it, and read nothing of the old one.</summary>
		[TestMethod]
		public void Template_CorrectedAfterALostTry_WhoseFirstTextIsRefused_IsSavedAtOnce() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="Wrong",BodyText="See you soon.",TemplateType=B.EmailType.Regular };
			_server.FuncRaw=x => x.Method=="POST" ? new FakeRawAnswer { IsAnswerLost=true } : null;
			Assert.ThrowsExactly<ApiUnavailableException>(() => B.EmailTemplates.Insert(emailTemplate));
			_server.FuncRaw=x => x.Method=="POST" && x.Body.Contains("Wrong",StringComparison.Ordinal) ? new FakeRawAnswer { Status=422,ContentType="application/problem+json",
				Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Refused\",\"status\":422,\"code\":\"validation_failed\"}") } : null;
			emailTemplate.Subject="Right";
			B.EmailTemplates.Insert(emailTemplate);
			_server.FuncRaw=null;
			Assert.AreEqual("Right",(string?)_server.Email!.DictSetup.Values.Single()["Subject"]);
		}

		///<summary>An answer with a record that is gone is never taken for a save.</summary>
		[TestMethod]
		public void Template_DeletedSinceOnAnotherComputer_IsSaid_AndTheNextSaveMakesIt() {
			B.EmailTemplate emailTemplate=new B.EmailTemplate { Description="Reminder",Subject="Your visit",BodyText="See you soon.",TemplateType=B.EmailType.Regular };
			Lose(() => B.EmailTemplates.Insert(emailTemplate));
			_server.Email!.DictSetup.Clear();
			Assert.AreEqual(MoneySaves.CodeDeletedSince,Assert.ThrowsExactly<ApiException>(() => B.EmailTemplates.Insert(emailTemplate)).Code);
			B.EmailTemplates.Insert(emailTemplate);
			Assert.AreEqual("emailtemplates/"+emailTemplate.EmailTemplateNum,_server.Email!.DictSetup.Keys.Single());
		}

		[TestMethod]
		public void TemplateFile_SavedAgainAfterALostAnswer_IsThereOnce() {
			List<B.EmailAttach> listOld=new List<B.EmailAttach>();
			List<B.EmailAttach> listNew=new[] { "first.pdf","second.pdf" }.Select(x => new B.EmailAttach { DisplayedFileName=x,ActualFileName="Out/"+x }).ToList();
			Lose(() => B.EmailAttaches.SyncOfTemplate(12,listNew,listOld));
			B.EmailAttaches.SyncOfTemplate(12,listNew,listOld);
			Assert.AreEqual("first.pdf,second.pdf",string.Join(",",_server.Email!.DictAttaches.Values.Select(x => x.DisplayedFileName).OrderBy(x => x,StringComparer.Ordinal)));
		}

		[TestMethod]
		public void Draft_SavedAgainAfterALostAnswer_IsThereOnce_WithWhatWasTypedSince() {
			B.EmailMessage emailMessage=new B.EmailMessage { PatNum=4001,ToAddress="pat.example@example.com",FromAddress="frontdesk@example.com",Subject="Your visit",BodyText="See you soon.",
				SentOrReceived=B.EmailSentOrReceived.Neither,MsgType=B.EmailMessageSource.Manual };
			Lose(() => ApiEmail.InsertMessage(emailMessage));
			emailMessage.BodyText="See you tomorrow.";
			ApiEmail.InsertMessage(emailMessage);
			EmailMessage emailMessageStored=_server.Email!.DictMessages.Values.Single();
			Assert.AreEqual("See you tomorrow.",emailMessageStored.BodyText);
			Assert.AreEqual(emailMessageStored.EmailMessageNum,emailMessage.EmailMessageNum);
		}

		///<summary>The text of a message that is no draft can't be changed any more: staff are told, and nothing is lost without a word.</summary>
		[TestMethod]
		public void AMessageThatIsNoDraft_ChangedAfterALostAnswer_IsRefused() {
			B.EmailMessage emailMessage=new B.EmailMessage { PatNum=4001,ToAddress="pat.example@example.com",FromAddress="frontdesk@example.com",Subject="Your visit",BodyText="See you soon.",
				SentOrReceived=B.EmailSentOrReceived.WebMailSent,MsgType=B.EmailMessageSource.WebMail };
			Lose(() => ApiEmail.InsertMessage(emailMessage));
			emailMessage.BodyText="See you tomorrow.";
			Assert.AreEqual("idempotency_mismatch",Assert.ThrowsExactly<ApiException>(() => ApiEmail.InsertMessage(emailMessage)).Code);
			Assert.AreEqual("See you soon.",_server.Email!.DictMessages.Values.Single().BodyText);
		}
		#endregion E-mail setup

		#region Electronic Billing
		private static B.Ebill MakeEbill(long clinicNum,string account) {
			return new B.Ebill { ClinicNum=clinicNum,ClientAcctNumber=account,PracticeAddress=B.EbillAddress.PracticePhysical,RemitAddress=B.EbillAddress.PracticeBilling };
		}

		[TestMethod]
		public void Ebill_SavedAgainAfterALostAnswer_IsThereOnce_WithWhatWasTypedSince() {
			foreach(bool isChanged in new[] { false,true }) {
				_server.Statements!.DictEbills.Clear();
				List<B.Ebill> listOld=new List<B.Ebill>();
				List<B.Ebill> listNew=new List<B.Ebill> { MakeEbill(0,"ACCT-1"),MakeEbill(3,"ACCT-3") };
				Lose(() => B.Ebills.Sync(listNew,listOld));
				if(isChanged) {
					listNew[0].ClientAcctNumber="ACCT-2";
				}
				Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
				Assert.AreEqual((isChanged ? "ACCT-2" : "ACCT-1")+",ACCT-3",string.Join(",",_server.Statements!.DictEbills.Values.OrderBy(x => x.ClinicNum).Select(x => x.ClientAcctNumber)));
				CollectionAssert.AreEquivalent(_server.Statements!.DictEbills.Keys.ToList(),listNew.Select(x => x.EbillNum).ToList());
				Assert.IsFalse(B.Ebills.Sync(listNew,listOld),"Save again has nothing to do.");
			}
		}

		///<summary>An account that was taken away on another computer too: Save goes through, and the others are saved.</summary>
		[TestMethod]
		public void Ebill_DeletedOnAnotherComputer_IsNoStop() {
			List<B.Ebill> listOld=new List<B.Ebill>();
			List<B.Ebill> listNew=new List<B.Ebill> { MakeEbill(3,"ACCT-3"),MakeEbill(4,"ACCT-4"),MakeEbill(5,"ACCT-5") };
			B.Ebills.Sync(listNew,listOld);
			_server.Statements!.DictEbills.Remove(listNew[0].EbillNum);
			listNew.RemoveRange(0,2);
			Assert.IsTrue(B.Ebills.Sync(listNew,listOld));
			Assert.AreEqual(listNew.Single().EbillNum,_server.Statements!.DictEbills.Keys.Single());
			Assert.IsFalse(B.Ebills.Sync(listNew,listOld));
		}
		#endregion Electronic Billing

		#region Recalls
		private static B.Recall MakeRecall() {
			return new B.Recall { PatNum=501,RecallTypeNum=3,DateDue=new DateTime(2027,1,15),RecallInterval=new B.Interval(0,3,0,0),Note="" };
		}

		[TestMethod]
		public void Recall_OfTheSameWindow_IsThereOnce_AndNobodyIsAsked() {
			B.Recall recall=MakeRecall();
			Lose(() => B.Recalls.Insert(recall,Never));
			recall.Note="Call in the morning";
			B.Recalls.Insert(recall,Never);
			Recall recallStored=_server.Recalls.DictRecalls.Values.Single();
			Assert.AreEqual("Call in the morning",recallStored.Note);
			Assert.AreEqual(recallStored.RecallNum,recall.RecallNum);
		}

		///<summary>The window was closed, or the Perio button is pressed again: only staff know whether it is the same one.</summary>
		[TestMethod]
		public void Recall_OfAnotherWindow_IsAskedAbout_AndIsThereOnceOrTwiceAsStaffSay() {
			foreach((string? answer,int count) in new (string?,int)[] { (EnteredAgain.ChoiceSame,1),(EnteredAgain.ChoiceOther,2),(null,1) }) {
				_server.Recalls.DictRecalls.Clear();
				List<ApiQuestion> listQuestions=new List<ApiQuestion>();
				string? Ask(ApiQuestion apiQuestion) {
					listQuestions.Add(apiQuestion);
					return answer;
				}
				Lose(() => B.Recalls.Insert(MakeRecall(),Never));
				if(answer==null) {
					Assert.AreEqual(EnteredAgain.CodeEnteredAgain,Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => B.Recalls.Insert(MakeRecall(),Ask)).Code);
				}
				else {
					B.Recall recall=MakeRecall();
					B.Recalls.Insert(recall,Ask);
					Assert.IsTrue(_server.Recalls.DictRecalls.ContainsKey(recall.RecallNum));
				}
				Assert.AreEqual(count,_server.Recalls.DictRecalls.Count,"Answer: "+answer);
				string text=listQuestions.Single().Text;
				StringAssert.StartsWith(text,"A new recall for this patient got no answer at ");
				StringAssert.Contains(text,"choose Cancel and look at the patient's recalls.");
				if(answer!=EnteredAgain.ChoiceSame) {//the first one still has no answer: it ends here
					B.Recalls.Insert(MakeRecall(),x => EnteredAgain.ChoiceSame);
					Assert.AreEqual(count,_server.Recalls.DictRecalls.Count,"Answer: "+answer);
				}
			}
		}

		///<summary>Two that were both answered are two, and another recall is no question.</summary>
		[TestMethod]
		public void Recall_AfterAnAnswer_OrAnotherOne_IsNew() {
			B.Recalls.Insert(MakeRecall(),Never);
			B.Recalls.Insert(MakeRecall(),Never);
			Assert.AreEqual(2,_server.Recalls.DictRecalls.Count);
			Lose(() => B.Recalls.Insert(MakeRecall(),Never));
			B.Recall recall=MakeRecall();
			recall.RecallTypeNum=1;
			B.Recalls.Insert(recall,Never);
			Assert.AreEqual(4,_server.Recalls.DictRecalls.Count);
		}

		[TestMethod]
		public void Recall_TheFirstOneWasDeletedSince_IsSaid_AndTheNextPressMakesANewOne() {
			B.Recall recall=MakeRecall();
			Lose(() => B.Recalls.Insert(recall,Never));
			_server.Recalls.DictRecalls.Clear();
			Assert.AreEqual(MoneySaves.CodeDeletedSince,Assert.ThrowsExactly<ApiException>(() => B.Recalls.Insert(recall,Never)).Code);
			B.Recalls.Insert(recall,Never);
			Assert.AreEqual(recall.RecallNum,_server.Recalls.DictRecalls.Keys.Single());
		}
		#endregion Recalls

		#region A click without a row of its own
		///<summary>Each press of a statement button makes a row anew: the same as the last one that got no answer is there once; two that were answered are two.</summary>
		[TestMethod]
		public void Statement_PressedAgainAfterALostAnswer_IsThereOnce() {
			Lose(() => B.Statements.Insert(MakeStatement()));
			B.Statements.Insert(MakeStatement());
			Assert.AreEqual(1,_server.Statements!.DictStatements.Count);
			B.Statements.Insert(MakeStatement());
			Assert.AreEqual(2,_server.Statements!.DictStatements.Count);
		}

		private static B.Statement MakeStatement() {
			return new B.Statement { PatNum=5001,DateSent=new DateTime(2026,12,12),DateRangeFrom=new DateTime(2026,11,1),DateRangeTo=new DateTime(2026,12,12),Note="Thank you.",NoteBold="",
				Mode_=B.StatementMode.InPerson,SinglePatient=true,StatementType=B.StmtType.NotSet,EmailSubject="",EmailBody="" };
		}

		///<summary>Staff find the one without an answer, delete it, here or on another computer, and press again: a new one is made.</summary>
		[TestMethod]
		public void Statement_DeletedInBetween_IsMadeAnew() {
			foreach(bool isHere in new[] { true,false }) {
				_server.Statements!.DictStatements.Clear();
				Lose(() => B.Statements.Insert(MakeStatement()));
				long statementNumFirst=_server.Statements!.DictStatements.Keys.Single();
				if(isHere) {
					ApiStatements.Delete(new[] { statementNumFirst },"WhenPermitted",ApiStatements.FromBillingList);
				}
				else {
					_server.Statements!.DictStatements.Clear();
				}
				B.Statement statement=MakeStatement();
				B.Statements.Insert(statement);
				Assert.AreEqual(statement.StatementNum,_server.Statements!.DictStatements.Keys.Single(),"Here: "+isHere);
				Assert.AreNotEqual(statementNumFirst,statement.StatementNum,"Here: "+isHere);
			}
		}

		///<summary>Create List got no answer, the statements that it made are deleted, and Create List is pressed again: another run, though nothing can be looked up of the first.</summary>
		[TestMethod]
		public void BillingList_AfterADelete_IsMadeAnew() {
			WorkflowStatementBillingOptions workflowStatementBillingOptions=new WorkflowStatementBillingOptions();
			Lose(() => ApiStatements.CreateBillingStatements(workflowStatementBillingOptions));
			long runNumFirst=_server.Statements!.DictRuns.Keys.Single();
			Statement statement=_server.Statements!.Add(5001);
			ApiStatements.Delete(new[] { statement.StatementNum!.Value },"WhenPermitted",ApiStatements.FromBillingList);
			Assert.AreNotEqual(runNumFirst,ApiStatements.CreateBillingStatements(workflowStatementBillingOptions).RunNum);
			Assert.AreEqual(2,_server.Statements!.DictRuns.Count);
		}

		///<summary>The program cancels a report's run by itself, at any moment. That takes nothing away that is stored.</summary>
		[TestMethod]
		public void Statement_AReportCancelledInBetween_ChangesNothing() {
			Lose(() => B.Statements.Insert(MakeStatement()));
			_server.FuncRaw=x => x.PathAndQuery.Contains("/reportruns/",StringComparison.Ordinal) ? new FakeRawAnswer { Status=204 } : null;
			_session.Send<ApiEmpty>(new ApiCall(ApiOperations.CancelReportRun) { PathTexts=new Dictionary<string,string> { ["RunId"]="run1" } });
			_server.FuncRaw=null;
			B.Statements.Insert(MakeStatement());
			Assert.AreEqual(1,_server.Statements!.DictStatements.Count);
		}

		///<summary>Whether the first one is there could not be looked up: it is said, and the press after it still makes no second one.</summary>
		[TestMethod]
		public void Statement_ThatCouldNotBeLookedUp_IsNotMadeTwice() {
			Lose(() => B.Statements.Insert(MakeStatement()));
			_server.FuncRaw=x => x.Method=="GET" ? new FakeRawAnswer { IsAnswerLost=true } : null;
			Assert.Throws<ApiException>(() => B.Statements.Insert(MakeStatement()));
			_server.FuncRaw=null;
			B.Statements.Insert(MakeStatement());
			Assert.AreEqual(1,_server.Statements!.DictStatements.Count);
		}
		#endregion A click without a row of its own
	}
}
