// READS-L1 (docs/port-notes/READS-L1.md, "A postcard mailing"): postcards by the OpenPMS API, against a stand-in: who gets a card, a large mailing in parts, a price that holds, and that nothing is bought
// twice, also when an answer is lost. Synthetic data only; the vendor is not asked.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using OpenPmsDentalBusiness.PostcardMania;
using PostcardOrder=OpenPmsDentalBusiness.Api.PostcardOrder;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PostcardCallsTests {
		private const string KEY="synthetic-key-1";
		private const string SECRET="synthetic-secret-1";
		private const string URL="https://editor.example.com/d/synthetic-token-1";
		private const string REASON="Synthetic reason of the vendor.";
		private const string ORDER="POST /postcards/Orders";
		private const string ESTIMATE="POST /postcards/Estimate";
		private AreaKit _kit=null!;
		private int _countEstimates;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Ledger);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
			_countEstimates=0;
			_kit.TakeRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsReadRoutedOverride=null;
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			foreach(string secret in new[] { KEY,SECRET,URL,REASON,"Doe" }) {
				Assert.IsFalse(listLog.Any(x => x.Contains(secret)),"In the log: "+secret);
			}
		}

		private static FakeSetupListsApi.Refusal Refuse(int status,string code,string reason="",string detail="Synthetic detail.") {
			return new FakeSetupListsApi.Refusal(status,code,"The API's title.",x => {
				x["detail"]=detail;
				if(reason!="") {
					x["Reason"]=reason;
				}
			});
		}

		private static PatientInfo MakePatient(long patNum,string address="",string zip="40299") {
			return new PatientInfo { PatNum=patNum,FName="Pat"+patNum,LName="Doe",Name="Doe, Pat"+patNum,Address=address=="" ? patNum+" Sample St" : address,Address2="",City="Louisville",State="KY",Zip=zip,Country="" };
		}

		private static PostcardMailing MakeMailing(params long[][] arrayParts) {
			return new PostcardMailing(3,77,"FirstClass",new DateTime(2027,1,11),false,arrayParts.Select(x => x.ToList()).ToList());
		}

		private void ServeEstimates(DateTimeOffset? expiresAt=null) {
			_kit.Api.Serve(ApiOperations.EstimatePostcards,call => new JsonObject { ["EstimateID"]="estimate-"+(++_countEstimates),["EstimatedTotal"]=12.5m,["Environment"]="Production",
				["ExpiresAt"]=(expiresAt??DateTimeOffset.UtcNow.AddMinutes(60)).ToString("yyyy-MM-ddTHH:mm:ssZ"),
				["LineItems"]=new JsonArray(new JsonObject { ["Name"]="Postcard",["Quantity"]=call.Body["PatNums"]!.AsArray().Count,["Price"]=0.5m,["LineTotal"]=12.5m }),
				["Recipients"]=MakeRecipients(call.Body["PatNums"]!.AsArray().Count) });
		}

		private static JsonObject MakeRecipients(int count,JsonObject? check=null) {
			JsonObject jsonObject=new JsonObject { ["Recipients"]=count,["OutsideUS"]=1,["IncompleteAddress"]=2,["SharedCard"]=0 };
			if(check!=null) {
				jsonObject["Check"]=check;
			}
			return jsonObject;
		}

		private static JsonObject MakeOrder(string state,long num=5,string? message=null) {
			return new JsonObject { ["PostcardOrderNum"]=num,["State"]=state,["Reference"]="ops-3-20261229120000-abcdef",["StartedAt"]="2026-12-29T17:00:00Z",["UserNum"]=7,["ClinicNum"]=3,["DesignID"]=77,
				["MailClass"]="FirstClass",["MailDate"]="2027-01-11",["Recipients"]=2,["EstimatedTotal"]=12.5m,["Environment"]="Production",["OrderID"]=state=="Placed" ? 900+num : (long?)null,
				["BatchID"]=state=="Placed" ? 40 : (int?)null,["Message"]=message };
		}

		private static JsonObject MakeCheck(string state,int countChecked=0,string? code=null,params long[] arrayInvalid) {
			return new JsonObject { ["CheckID"]="check-1",["State"]=state,["Addresses"]=2,["Checked"]=countChecked,["ValidAddresses"]=countChecked-arrayInvalid.Length,["InvalidAddresses"]=arrayInvalid.Length,
				["InvalidPatNums"]=new JsonArray(arrayInvalid.Select(x => (JsonNode?)x).ToArray()),["Code"]=code };
		}

		private int Count(string request) {
			return _kit.Server.GetRequests().Count(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)==request);
		}

		#region The account and its designs
		[TestMethod]
		public void WhileTheServerDoesNotAskTheVendor_TheProgramGoesOnAsBefore() {
			_kit.Api.Serve(ApiOperations.ListPostcardDesigns,call => throw Refuse(409,"not_by_server"));
			_kit.Api.Serve(ApiOperations.TestPostcardAccount,call => throw Refuse(409,"not_by_server"));
			Assert.IsTrue(PostcardCalls.IsOn());
			Assert.IsNull(PostcardCalls.GetDesigns(3));
			Assert.IsNull(PostcardCalls.TestAccount(3,KEY,SECRET,"Sandbox",""));
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			Assert.IsFalse(PostcardCalls.IsOn(),"In this build.");
		}

		[TestMethod]
		public void Designs_AreShownAsTheVendorsOwn() {
			_kit.Api.Serve(ApiOperations.ListPostcardDesigns,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["DesignID"]=77,["Name"]="Spring recall",["SizeLabel"]="6 x 9",
				["MailClasses"]=new JsonArray("Standard"),["ProofFront"]="https://proofs.example.com/77.png",["IsUpload"]=false,["UnfilledFields"]=new JsonArray("offer") }) });
			PcmDesign pcmDesign=PostcardCalls.GetDesigns(3)!.Single();
			Assert.AreEqual("Spring recall (6 x 9)",pcmDesign.ToString());
			CollectionAssert.AreEqual(new[] { "offer" },pcmDesign.GetMandatoryCustomFields());
			CollectionAssert.AreEqual(new[] { "GET /postcards/Designs?ClinicNum=3" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.OpenPostcardDesign,call => new JsonObject { ["DesignID"]=78,["Url"]=URL });
			Assert.AreEqual(78,PostcardCalls.OpenDesign(3,77).DesignID);
			LedgerApiKit.AssertJson("{'ClinicNum':3,'DesignID':77}",_kit.GetBody());
			Assert.AreEqual(URL,PostcardCalls.MakeDesign(3,"New","69").Url);
			LedgerApiKit.AssertJson("{'ClinicNum':3,'Name':'New','Size':'69'}",_kit.GetBody());
		}

		///<summary>What was not typed is left out: the server takes the stored one.</summary>
		[TestMethod]
		public void TheTestOfAnAccount_SendsOnlyWhatWasTyped() {
			_kit.Api.Serve(ApiOperations.TestPostcardAccount,call => new JsonObject { ["Environment"]="Sandbox",["MoneyOnAccount"]=20.25m });
			Assert.AreEqual(20.25m,PostcardCalls.TestAccount(3,null,SECRET,"Sandbox","office")!.MoneyOnAccount);
			LedgerApiKit.AssertJson("{'ApiSecret':'"+SECRET+"','ChildReference':'office','ClinicNum':3,'Environment':'Sandbox'}",_kit.GetBody());
		}

		///<summary>Staff read what to do; the vendor's own reason is shown and stands in no log.</summary>
		[TestMethod]
		public void ARefusal_IsSaidInWords() {
			foreach((int status,string code,string words) in new[] { (409,"not_configured","No API key and secret are set up"),(422,"credentials_refused","rejected the API key"),
				(422,"vendor_refused",REASON),(502,"link_unreachable","could not reach the postcard service"),(503,"postcards_busy","is busy"),(409,"agreement_missing","business associate agreement") })
			{
				_kit.Api.Serve(ApiOperations.ListPostcardOrders,call => throw Refuse(status,code,detail:code=="vendor_refused" ? REASON : "Synthetic detail."));
				PostcardManiaException postcardManiaException=Assert.ThrowsExactly<PostcardManiaException>(() => PostcardCalls.GetOrders(3,false));
				StringAssert.Contains(postcardManiaException.Message,words,code);
				Assert.IsNull(postcardManiaException.InnerException,"The progress window would show that one's words.");
			}
		}
		#endregion The account and its designs

		#region Who gets a card
		///<summary>A household in two parts would get two cards.</summary>
		[TestMethod]
		public void ALargeMailing_IsSplit_WithEachHouseholdInOnePart() {
			List<PatientInfo> listPatientInfos=new List<PatientInfo> { MakePatient(1,"10 Main St"),MakePatient(2),MakePatient(3),MakePatient(4,"10  MAIN st"),MakePatient(4,"10  MAIN st"),MakePatient(5,"x",zip:""),
				MakePatient(6,"x",zip:"") };
			List<List<long>> listParts=PostcardMailing.Split(listPatientInfos,isOneCardPerHousehold:true,maxPatients:3);
			Assert.AreEqual("1,4,2|3,5,6",string.Join("|",listParts.Select(x => string.Join(",",x))),"Each once, and no household of those without a whole address.");
			listParts=PostcardMailing.Split(listPatientInfos,isOneCardPerHousehold:false,maxPatients:3);
			Assert.AreEqual("1,2,3|4,5,6",string.Join("|",listParts.Select(x => string.Join(",",x))));
			Assert.IsEmpty(PostcardMailing.Split(new List<PatientInfo>(),true));
		}

		[TestMethod]
		public void TheCards_AreCountedByTheServer_WithoutTheVendor() {
			_kit.Api.Serve(ApiOperations.CheckPostcardRecipients,call => MakeRecipients(call.Body["PatNums"]!.AsArray().Count));
			PostcardRecipients postcardRecipients=PostcardCalls.GetRecipients(3,new List<List<long>> { new List<long> { 1,2 },new List<long> { 3 } },true);
			Assert.AreEqual((3,2,4),(postcardRecipients.Recipients,postcardRecipients.OutsideUS,postcardRecipients.IncompleteAddress));
			LedgerApiKit.AssertJson("{'ClinicNum':3,'IsAskingVendor':false,'IsOneCardPerHousehold':true,'PatNums':[3]}",_kit.GetBody());
		}

		[TestMethod]
		public void TheCheckOfTheAddresses_IsAskedForUntilItIsDone_AndBegunAgainWhenItIsGone() {
			Queue<Func<JsonObject>> queueAnswers=new Queue<Func<JsonObject>>(new Func<JsonObject>[] { () => throw Refuse(404,"run_gone"),() => MakeCheck("Running",1),() => MakeCheck("Done",2,null,8) });
			_kit.Api.Serve(ApiOperations.CheckPostcardRecipients,call => MakeRecipients(2,MakeCheck("Running")));
			_kit.Api.Serve(ApiOperations.GetPostcardCheck,call => queueAnswers.Dequeue()());
			List<string> listProgress=new List<string>();
			int countWaits=0;
			PostcardVerifyResult postcardVerifyResult=PostcardCalls.CheckAddresses(3,new List<List<long>> { new List<long> { 7,8 } },false,out List<long> listPatNumsInvalid,
				(countChecked,countAll) => listProgress.Add(countChecked+"/"+countAll),x => countWaits++);
			Assert.AreEqual((1,1),(postcardVerifyResult.CountValid,postcardVerifyResult.CountInvalid));
			CollectionAssert.AreEqual(new[] { 8L },listPatNumsInvalid);
			CollectionAssert.AreEqual(new[] { "1/2" },listProgress);
			Assert.AreEqual(1,countWaits);
			CollectionAssert.AreEqual(new[] { "POST /postcards/Recipients","GET /postcards/RecipientCheck?CheckID=check-1","POST /postcards/Recipients","GET /postcards/RecipientCheck?CheckID=check-1",
				"GET /postcards/RecipientCheck?CheckID=check-1" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.GetPostcardCheck,call => MakeCheck("Failed",1,"link_unreachable"));
			StringAssert.Contains(Assert.ThrowsExactly<PostcardManiaException>(() => PostcardCalls.CheckAddresses(3,new List<List<long>> { new List<long> { 7,8 } },false,out _,null,x => { })).Message,
				"could not reach the postcard service");
		}
		#endregion Who gets a card

		#region Orders
		[TestMethod]
		public void AMailingInParts_HasOneSum_AndOneOrderForEach() {
			ServeEstimates();
			long num=0;
			_kit.Api.Serve(ApiOperations.OrderPostcards,call => MakeOrder("Placed",++num));
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 },new long[] { 3 });
			Assert.IsFalse(postcardMailing.HasEstimate(DateTimeOffset.Now));
			postcardMailing.GetEstimate(DateTimeOffset.Now);
			Assert.IsTrue(postcardMailing.HasEstimate(DateTimeOffset.Now));
			Assert.IsFalse(postcardMailing.HasEstimate(DateTimeOffset.Now.AddMinutes(56)),"The user still has to read it.");
			Assert.AreEqual((25m,3,false),(postcardMailing.GetTotal(),postcardMailing.CountRecipients(),postcardMailing.IsSandbox()));
			LedgerApiKit.AssertJson("{'ClinicNum':3,'DesignID':77,'IsOneCardPerHousehold':false,'MailClass':'FirstClass','MailDate':'2027-01-11','PatNums':[3]}",_kit.GetBody());
			_kit.TakeRequests();
			Assert.AreEqual(PostcardOrdered.All,postcardMailing.Order());
			CollectionAssert.AreEqual(new[] { ORDER,ORDER },_kit.TakeRequests());
			Assert.AreEqual("Placed: order 901, batch 40, 2 recipients",postcardMailing.Parts[0].Message);
			Assert.IsNull(postcardMailing.Stopped);
			Assert.AreEqual(PostcardOrdered.All,postcardMailing.Order());
			Assert.IsEmpty(_kit.TakeRequests(),"What is with the vendor is not ordered again.");
		}

		///<summary>The next part is not ordered after one that isn't known. The same one asked for again is the same estimate, which buys once.</summary>
		[TestMethod]
		public void AnOrderInDoubt_StopsTheMailing_AndIsNotPricedAgain() {
			ServeEstimates();
			string state="InDoubt";
			_kit.Api.Serve(ApiOperations.OrderPostcards,call => MakeOrder(state,call.Body["EstimateID"]!.GetValue<string>()=="estimate-1" ? 1 : 2));
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 },new long[] { 3 });
			postcardMailing.GetEstimate(DateTimeOffset.Now);
			_kit.TakeRequests();
			Assert.AreEqual(PostcardOrdered.Stopped,postcardMailing.Order());
			Assert.AreEqual(PostcardOutcome.InDoubt,postcardMailing.Stopped!.Outcome);
			StringAssert.Contains(postcardMailing.Stopped.Message,"Don't order this mailing again.");
			CollectionAssert.AreEqual(new[] { ORDER },_kit.TakeRequests());
			postcardMailing.GetEstimate(DateTimeOffset.Now,isAnew:true);
			CollectionAssert.AreEqual(new[] { ESTIMATE },_kit.TakeRequests(),"Only the part that was not ordered yet.");
			state="Placed";
			Assert.AreEqual(PostcardOrdered.All,postcardMailing.Order());
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			state="Something new";
			PostcardMailing postcardMailingNew=MakeMailing(new long[] { 1 });
			postcardMailingNew.GetEstimate(DateTimeOffset.Now);
			postcardMailingNew.Order();
			Assert.AreEqual(PostcardOutcome.InDoubt,postcardMailingNew.Parts[0].Outcome,"Never as not placed.");
		}

		///<summary>The answer to an order is lost: the same request goes again, with the same key.</summary>
		[TestMethod]
		public void ALostAnswer_IsNoSecondOrder() {
			ServeEstimates();
			int countBought=0;
			_kit.Api.Serve(ApiOperations.OrderPostcards,call => MakeOrder("Placed",++countBought));
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 });
			postcardMailing.GetEstimate(DateTimeOffset.Now);
			_kit.Api.CountAnswersToLose=100;
			Assert.AreEqual(PostcardOrdered.Stopped,postcardMailing.Order());
			Assert.IsTrue(postcardMailing.IsNoAnswer());
			StringAssert.Contains(postcardMailing.Stopped!.Message,"it is never ordered twice");
			_kit.Api.CountAnswersToLose=0;
			Assert.IsTrue(postcardMailing.HasEstimate(DateTimeOffset.Now.AddDays(1)),"It is not priced anew: that would be another order.");
			Assert.AreEqual(PostcardOrdered.All,postcardMailing.Order());
			Assert.AreEqual(1,countBought);
			Assert.AreEqual(1,_kit.Server.GetRequests().Where(x => x.PathAndQuery.EndsWith("/postcards/Orders")).Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			Assert.IsFalse(postcardMailing.IsNoAnswer());
		}

		[TestMethod]
		public void WhatTheServerRefuses_IsNotOrdered_AndIsPricedAnew() {
			ServeEstimates();
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 });
			foreach((Func<JsonNode?> func,string words,bool isPriceKept) in new (Func<JsonNode?>,string,bool)[] { (() => throw Refuse(409,"mailing_changed"),"was changed meanwhile",false),
				(() => throw Refuse(409,"estimate_ended"),"no longer valid",false),(() => MakeOrder("Refused",message:REASON),REASON,false),(() => throw Refuse(502,"link_unreachable"),"could not reach",true) })
			{
				_kit.Api.Serve(ApiOperations.OrderPostcards,call => func());
				postcardMailing.GetEstimate(DateTimeOffset.Now);
				Assert.AreEqual(PostcardOrdered.Stopped,postcardMailing.Order());
				StringAssert.Contains(postcardMailing.Stopped!.Message,words);
				Assert.AreEqual(PostcardOutcome.NotPlaced,postcardMailing.Stopped.Outcome,words);
				Assert.AreEqual(isPriceKept,postcardMailing.HasEstimate(DateTimeOffset.Now),words);
			}
		}

		[TestMethod]
		public void AnotherOrderInDoubt_IsAskedAboutFirst() {
			ServeEstimates();
			_kit.Api.Serve(ApiOperations.OrderPostcards,call => call.Body["Confirm"]==null ? throw Refuse(409,"confirm_required","order_in_doubt") : MakeOrder("Placed"));
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 });
			postcardMailing.GetEstimate(DateTimeOffset.Now);
			Assert.AreEqual(PostcardOrdered.AskOtherInDoubt,postcardMailing.Order());
			Assert.AreEqual(PostcardOrdered.All,postcardMailing.Order(isOtherInDoubt:true));
			LedgerApiKit.AssertJson("{'Confirm':['order_in_doubt'],'EstimateID':'estimate-1'}",_kit.GetBody());
		}

		[TestMethod]
		public void AnotherMailing_IsNotTheSame() {
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 });
			Assert.IsTrue(postcardMailing.IsSame(MakeMailing(new long[] { 1,2 })));
			Assert.IsFalse(postcardMailing.IsSame(MakeMailing(new long[] { 1,3 })));
			Assert.IsFalse(postcardMailing.IsSame(MakeMailing(new long[] { 1 },new long[] { 2 })));
			Assert.IsFalse(postcardMailing.IsSame(new PostcardMailing(3,77,"FirstClass",new DateTime(2027,1,12),false,new List<List<long>> { new List<long> { 1,2 } })));
			Assert.IsFalse(postcardMailing.IsSame(new PostcardMailing(3,77,"FirstClass",new DateTime(2027,1,11),true,new List<List<long>> { new List<long> { 1,2 } })));
		}

		///<summary>Settled by a person: the mailing knows it, and can be ordered anew.</summary>
		[TestMethod]
		public void TheQuestionAboutAnOrderInDoubt() {
			ServeEstimates();
			_kit.Api.Serve(ApiOperations.OrderPostcards,call => MakeOrder("InDoubt"));
			PostcardMailing postcardMailing=MakeMailing(new long[] { 1,2 });
			postcardMailing.GetEstimate(DateTimeOffset.Now);
			postcardMailing.Order();
			PostcardOrder postcardOrder=postcardMailing.Stopped!.Order!;
			int countRuns=0;
			PostcardOrderQuestion postcardOrderQuestion=new PostcardOrderQuestion(postcardOrder,x => { countRuns++; x(); });
			Assert.IsTrue(postcardOrderQuestion.GetFacts().Any(x => x.text=="ops-3-20261229120000-abcdef"),"A person looks for it in the portal.");
			_kit.Api.Serve(ApiOperations.ResolvePostcardOrder,call => throw Refuse(409,"send_again_not_offered"));
			postcardOrderQuestion.SendAnswer2();
			LedgerApiKit.AssertJson("{'Outcome':'SendAgain','PostcardOrderNum':5}",_kit.GetBody());
			StringAssert.Contains(postcardOrderQuestion.Said,"Look for it in the vendor's portal.");
			Assert.AreSame(postcardOrderQuestion,postcardOrderQuestion.Next,"The question stays.");
			_kit.Api.Serve(ApiOperations.ResolvePostcardOrder,call => MakeOrder("Refused"));
			postcardOrderQuestion.SendAnswer1("",null,0,null);
			LedgerApiKit.AssertJson("{'Outcome':'NotPlaced','PostcardOrderNum':5}",_kit.GetBody());
			Assert.AreEqual((null,"",2),(postcardOrderQuestion.Next,postcardOrderQuestion.Said,countRuns));
			postcardMailing.Take(postcardOrderQuestion.Answered!);
			Assert.AreEqual(PostcardOutcome.NotPlaced,postcardMailing.Parts[0].Outcome);
			Assert.IsFalse(postcardMailing.HasEstimate(DateTimeOffset.Now));
			_kit.Api.Serve(ApiOperations.ResolvePostcardOrder,call => throw Refuse(409,"not_in_doubt"));
			Assert.IsNull(PostcardCalls.Resolve(new object(),5,PostcardCalls.OutcomeLook));
		}

		///<summary>The vendor's word after a cancel counts, not that the call went through.</summary>
		[TestMethod]
		public void ACancel_TellsWhatTheVendorSaysNow() {
			_kit.Api.Serve(ApiOperations.CancelPostcardOrder,call => new JsonObject { ["OrderID"]=901,["OrderDate"]="2026-12-29",["Status"]="Processing",["DesignID"]=77,["BatchID"]=null,["Reference"]=null,
				["IsCancelable"]=false });
			PcmOrder pcmOrder=PostcardCalls.CancelOrder(3,new PcmOrder { OrderID=901 });
			Assert.AreEqual("Processing",pcmOrder.Status);
			Assert.AreEqual(new DateTime(2026,12,29).ToShortDateString(),pcmOrder.OrderDate);
			LedgerApiKit.AssertJson("{'ClinicNum':3,'OrderID':901}",_kit.GetBody());
			_kit.Api.Serve(ApiOperations.CancelPostcardOrder,call => throw Refuse(409,"too_late"));
			StringAssert.Contains(Assert.ThrowsExactly<PostcardManiaException>(() => PostcardCalls.CancelOrder(3,new PcmOrder { OrderID=901 })).Message,"can no longer be canceled");
		}
		#endregion Orders
	}
}
