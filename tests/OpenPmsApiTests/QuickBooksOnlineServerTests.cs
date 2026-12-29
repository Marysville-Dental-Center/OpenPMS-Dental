// READS-L1 (docs/specs/api-quickbooks-online.md): QuickBooks Online through the OpenPMS API, against a stand-in: connecting, what a send's outcome means, never two deposits by a lost answer, and the
// question about one in doubt. Synthetic data only; nothing is asked of Intuit.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Qbo;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class QuickBooksOnlineServerTests {
		private const string CODE="synthetic-code-1";
		private const string STATE="synthetic-state-1";
		private const string MEMO="Tuesday";
		private const string SEND="POST /deposits/21/SendToQuickBooksOnline";
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServeDeposits();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			foreach(string secret in new[] { CODE,STATE,MEMO }) {
				Assert.IsFalse(listLog.Any(x => x.Contains(secret)),"In the log: "+secret);
			}
		}

		private static FakeSetupListsApi.Refusal Refuse(int status,string code,string reason="",Action<JsonObject>? action=null) {
			return new FakeSetupListsApi.Refusal(status,code,"The API's title.",x => {
				if(reason!="") {
					x["Reason"]=reason;
				}
				action?.Invoke(x);
			});
		}

		#region The connection
		private static JsonObject MakeConnection(string state="Connected") {
			return new JsonObject { ["State"]=state,["CompanyName"]="Sample Dental LLC",["Environment"]="Sandbox",["ExpiresAt"]="2027-04-01T12:00:00Z" };
		}

		private void ServeSignIn(string url="https://appcenter.intuit.com/connect/oauth2?client_id=x&state="+STATE) {
			_kit.Api.Serve(ApiOperations.StartQuickBooksOnlineSignIn,call => new JsonObject { ["AuthorizeUrl"]=url,["State"]=STATE,["RedirectUri"]="http://localhost:8123/callback",["RelayPort"]=null,
				["ExpiresAt"]="2026-12-29T12:30:00Z" });
			_kit.Api.Serve(ApiOperations.CancelQuickBooksOnlineSignIn,call => null);
		}

		[TestMethod]
		public void WhileTheServerDoesNotAskIntuit_TheProgramGoesOnAsBefore() {
			_kit.Api.Serve(ApiOperations.GetQuickBooksOnline,call => throw Refuse(409,"not_by_server"));
			Assert.IsTrue(QuickBooksOnlineCalls.IsOn());
			Assert.IsNull(QuickBooksOnlineCalls.GetConnection());
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(QuickBooksOnlineCalls.IsOn(),"In this build.");
		}

		///<summary>The window for the browser's answer is lower without the two boxes for code and company; its button stays under the address.</summary>
		[TestMethod]
		public void TheWindowForTheAddress_KeepsItsButton() {
			BPROCTests.WindowRig.Run(() => {
				using OpenPmsDental.FormQuickBooksOnlineAuthorization form=new OpenPmsDental.FormQuickBooksOnlineAuthorization(null,isAddressOnly:true) { Opacity=0,ShowInTaskbar=false };
				form.Show();
				System.Windows.Forms.Control butOK=BPROCTests.WindowRig.Get<System.Windows.Forms.Control>(form,"butOK");
				Assert.IsTrue(butOK.Top>=BPROCTests.WindowRig.Get<System.Windows.Forms.Control>(form,"textAddress").Bottom && butOK.Bottom<=butOK.Parent!.ClientSize.Height,
					butOK.Bounds+" in "+butOK.Parent!.ClientSize);
			});
		}

		[TestMethod]
		public void Connecting_HandsOnWhatTheBrowserBrought_AndAsksAboutAnotherCompany() {
			ServeSignIn();
			_kit.Api.Serve(ApiOperations.CompleteQuickBooksOnlineSignIn,call => call.Body["Confirm"]==null
				? throw Refuse(409,"confirm_required","different_company",x => x["CompanyName"]="Other Example LLC") : MakeConnection());
			QboAuthRequest qboAuthRequest=QuickBooksOnlineCalls.StartSignIn(QboEnvironment.Sandbox,"client-1");
			Assert.IsTrue(qboAuthRequest.UsesLoopback);
			Assert.AreEqual(8123,qboAuthRequest.LoopbackPort);
			QboAuthorizationResult qboAuthorizationResult=QboRedirectParser.Parse("http://localhost:8123/callback?code="+CODE+"&state="+STATE+"&realmId=123456");
			qboAuthorizationResult.Validate(qboAuthRequest);
			Assert.ThrowsExactly<QboAuthException>(() => QboRedirectParser.Parse("http://localhost:8123/callback?code="+CODE+"&state=another&realmId=123456").Validate(qboAuthRequest));
			Assert.IsNull(QuickBooksOnlineCalls.CompleteSignIn(qboAuthRequest,qboAuthorizationResult,false,out string otherCompany));
			Assert.AreEqual("Other Example LLC",otherCompany);
			_kit.TakeRequests();
			Assert.AreEqual("Sample Dental LLC",QuickBooksOnlineCalls.CompleteSignIn(qboAuthRequest,qboAuthorizationResult,true,out otherCompany)!.CompanyName);
			LedgerApiKit.AssertJson("{'State':'"+STATE+"','Code':'"+CODE+"','RealmID':'123456','Confirm':['different_company']}",_kit.GetBody());
			_kit.TakeRequests();
			QuickBooksOnlineCalls.CancelSignIn(qboAuthRequest);
			_kit.AssertRequests("POST /quickbooksonline/CancelSignIn");
		}

		[TestMethod]
		public void APageThatIsNotIntuits_IsNotOpened() {
			foreach(string url in new[] { "https://intuit.example.com/connect","http://appcenter.intuit.com/connect","file:///C:/x.exe","" }) {
				ServeSignIn(url);
				Assert.Throws<ApiException>(() => QuickBooksOnlineCalls.StartSignIn(QboEnvironment.Production,"client-1"),url);
			}
		}
		#endregion The connection

		#region Sending
		private static B.Deposit MakeDeposit() {
			return new B.Deposit { DepositNum=21,DateDeposit=new DateTime(2026,12,2),BankAccountInfo="",Memo=MEMO,Batch="",Amount=320.5 };
		}

		private static QuickBooksOnlineDeposit MakeSend() {
			return new QuickBooksOnlineDeposit { DepositAccountID="35",IncomeAccountID="79",ClassID="4",DateDeposit=new DateTime(2026,12,3),Memo=MEMO };
		}

		private static JsonObject MakeAnswer(string state,string? message=null) {
			return new JsonObject { ["DepositNum"]=21,["State"]=state,["StartedAt"]="2026-12-29T12:00:00Z",["UserNum"]=7,["QuickBooksID"]=null,["IsClassMissing"]=state=="Sent",["Message"]=message,["IntuitTid"]=null };
		}

		private QuickBooksOnlineDeposit Send(Func<FakeSetupListsApi.Call,JsonNode?> funcAnswer) {
			B.Deposit deposit=MakeDeposit();
			_kit.StoreDeposit(deposit);
			_kit.Api.Serve(ApiOperations.SendDepositToQuickBooksOnline,call => funcAnswer(call),call => "/deposits/21/Whole");
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=MakeSend();
			quickBooksOnlineDeposit.Send(deposit);
			return quickBooksOnlineDeposit;
		}

		[TestMethod]
		public void ASend_HasTheScreensDateMemoAndAccounts() {
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=Send(call => MakeAnswer("Sent"));
			Assert.AreEqual(QuickBooksOnlineOutcome.Sent,quickBooksOnlineDeposit.Outcome);
			Assert.IsTrue(quickBooksOnlineDeposit.IsClassMissing);
			LedgerApiKit.AssertJson("{'DepositAccountID':'35','IncomeAccountID':'79','DateDeposit':'2026-12-03','Memo':'"+MEMO+"','ClassID':'4'}",_kit.GetBody());
			_kit.AssertRequests("GET /deposits/21/Whole",SEND);
		}

		[TestMethod]
		public void OnlyAClearNo_IsNotSent() {
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=Send(call => MakeAnswer("Refused","Intuit's reason."));
			Assert.AreEqual(QuickBooksOnlineOutcome.NotSent,quickBooksOnlineDeposit.Outcome);
			Assert.AreEqual("Intuit's reason.",quickBooksOnlineDeposit.Message);
			foreach((string code,int status) in new[] { ("quickbooks_not_connected",409),("quickbooks_reconnect_needed",409),("credentials_refused",422),("link_unreachable",502),("quickbooks_busy",503),
				("account_not_offered",422),("amount_not_positive",422) })
			{
				quickBooksOnlineDeposit=Send(call => throw Refuse(status,code));
				Assert.AreEqual(QuickBooksOnlineOutcome.NotSent,quickBooksOnlineDeposit.Outcome,code);
				Assert.AreNotEqual("",quickBooksOnlineDeposit.Message,code);
				Assert.AreNotEqual("The API's title.",quickBooksOnlineDeposit.Message,code);
			}
			Assert.AreEqual(QuickBooksOnlineOutcome.Sending,Send(call => MakeAnswer("Sending")).Outcome);
			Assert.AreEqual(QuickBooksOnlineOutcome.Sending,Send(call => throw Refuse(409,"send_in_progress")).Outcome);
			Assert.AreEqual(QuickBooksOnlineOutcome.InDoubt,Send(call => MakeAnswer("InDoubt")).Outcome);
			Assert.AreEqual(QuickBooksOnlineOutcome.InDoubt,Send(call => MakeAnswer("SomethingNew")).Outcome,"A state that this version doesn't know.");
			Assert.AreEqual(QuickBooksOnlineOutcome.InDoubt,Send(call => throw Refuse(409,"quickbooks_send_in_doubt")).Outcome);
			Assert.AreEqual(QuickBooksOnlineOutcome.NotByServer,Send(call => throw Refuse(409,"not_by_server")).Outcome);
		}

		///<summary>The server failed on the way: the same button sends the very same request, with its key, so that there is never a second deposit.</summary>
		[TestMethod]
		public void AfterALostAnswer_TheSameRequestGoesAgain() {
			bool isFailing=true;
			B.Deposit deposit=MakeDeposit();
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=Send(call => isFailing ? throw Refuse(500,"internal") : MakeAnswer("Sent"));
			Assert.AreEqual(QuickBooksOnlineOutcome.NoAnswer,quickBooksOnlineDeposit.Outcome);
			StringAssert.Contains(quickBooksOnlineDeposit.Message,"never sent twice");
			isFailing=false;
			quickBooksOnlineDeposit.Send(deposit);
			Assert.AreEqual(QuickBooksOnlineOutcome.Sent,quickBooksOnlineDeposit.Outcome);
			Assert.AreEqual(1,_kit.GetKeys().Distinct().Count());
		}

		[TestMethod]
		public void OneThatWasSentAlready_IsAskedAbout_AndGoesWithTheAnswer() {
			QuickBooksOnlineDeposit quickBooksOnlineDeposit=Send(call => call.Body["Confirm"]==null ? throw Refuse(409,"confirm_required","already_sent") : MakeAnswer("Sent"));
			Assert.AreEqual(QuickBooksOnlineOutcome.AskAgain,quickBooksOnlineDeposit.Outcome);
			quickBooksOnlineDeposit.IsAgain=true;
			quickBooksOnlineDeposit.Send(MakeDeposit());
			Assert.AreEqual(QuickBooksOnlineOutcome.Sent,quickBooksOnlineDeposit.Outcome);
			Assert.AreEqual(2,_kit.GetKeys().Distinct().Count(),"The answered request is another one.");
		}
		#endregion Sending

		#region In doubt
		private static JsonObject MakeFound(string id,bool isSinceSend) {
			return new JsonObject { ["ID"]=id,["CreatedAt"]="2026-12-29T12:00:05Z",["TotalAmt"]=320.5,["AccountName"]="Checking",["Memo"]="Slip",["IsSinceSend"]=isSinceSend };
		}

		private QuickBooksOnlineQuestion? Read(params JsonObject[] arrayFound) {
			_kit.Api.Serve(ApiOperations.ResolveDepositQuickBooksOnlineSend,call => MakeAnswer("Sent"));
			JsonObject jsonObject=MakeAnswer("InDoubt");
			jsonObject["Found"]=new JsonArray(arrayFound);
			_kit.Api.Documents["/deposits/21/QuickBooksOnlineSend"]=jsonObject;
			return QuickBooksOnlineQuestion.Read(MakeDeposit());
		}

		[TestMethod]
		public void APersonsAnswer_NamesTheDepositOnlyWhenItCanBeButOne() {
			QuickBooksOnlineQuestion quickBooksOnlineQuestion=Read(MakeFound("900",true),MakeFound("800",false))!;
			string facts=string.Join("\n",quickBooksOnlineQuestion.GetFacts().Select(x => x.text));
			StringAssert.Contains(facts,"Checking, Slip");
			StringAssert.Contains(facts,"another deposit");
			quickBooksOnlineQuestion.SendAnswer1("",null,0,null);
			Assert.IsTrue(quickBooksOnlineQuestion.IsThere);
			LedgerApiKit.AssertJson("{'Outcome':'Created','QuickBooksID':'900'}",_kit.GetBody());
			quickBooksOnlineQuestion=Read(MakeFound("900",true),MakeFound("901",true))!;
			quickBooksOnlineQuestion.SendAnswer1("",null,0,null);
			LedgerApiKit.AssertJson("{'Outcome':'Created'}",_kit.GetBody());
			quickBooksOnlineQuestion=Read()!;
			StringAssert.Contains(string.Join("\n",quickBooksOnlineQuestion.GetFacts().Select(x => x.text)),"No deposit of this day and amount.");
			quickBooksOnlineQuestion.SendAnswer2();
			Assert.IsFalse(quickBooksOnlineQuestion.IsThere);
			LedgerApiKit.AssertJson("{'Outcome':'NotCreated'}",_kit.GetBody());
		}

		[TestMethod]
		public void OneThatIsNoLongerInDoubt_IsNotAskedAbout() {
			Assert.IsNull(QuickBooksOnlineQuestion.Read(MakeDeposit()),"404");
			_kit.Api.Documents["/deposits/21/QuickBooksOnlineSend"]=MakeAnswer("Sent");
			Assert.IsNull(QuickBooksOnlineQuestion.Read(MakeDeposit()));
		}

		[TestMethod]
		public void Delete_OfOneInDoubt_AsksFirst() {
			B.Deposit deposit=MakeDeposit();
			_kit.StoreDeposit(deposit);
			_kit.Api.Serve(ApiOperations.DeleteDeposit,call => {
				if(!call.Confirm.Contains("send_in_doubt")) {
					throw Refuse(409,"confirm_required","send_in_doubt");
				}
				return null;
			},call => "/deposits/21/Whole");
			Assert.Throws<OpenPmsDentalBusiness.Api.SetupLists.ApiConfirmDeclinedException>(() => DepositSaves.Delete(deposit,deposit,() => false));
			DepositSaves.Delete(deposit,deposit,() => true);
			Assert.AreEqual("DELETE /deposits/21?Confirm=send_in_doubt",_kit.TakeRequests().Last());
			_kit.Api.Serve(ApiOperations.DeleteDeposit,call => throw Refuse(409,"send_in_progress"),call => "/deposits/21/Whole");
			ApiException apiException=Assert.Throws<ApiException>(() => DepositSaves.Delete(deposit,deposit));
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"still sending");
		}
		#endregion In doubt
	}
}
