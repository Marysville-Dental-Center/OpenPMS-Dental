// MA-ROUTE-LEDGER (docs/specs/api-ledger.md, 4.15 to 4.22): payment plans, their charges and production, templates and installment plans through the OpenPMS API against the fake one: the
// request, what the window's rows hold afterwards, a refusal, someone else's change. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;
using static OpenPmsApi.Tests.LedgerApiKit;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LedgerPayPlanTests {
		private const long PLAN=91;
		private const string WHOLE="GET /payplans/91/Whole";
		private LedgerApiKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new LedgerApiKit();
			_kit.ServePayPlans();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.PayPlan MakeDynamic(Action<B.PayPlan>? action=null) {
			B.PayPlan payPlan=new B.PayPlan { PatNum=5,Guarantor=6,PayPlanDate=new DateTime(2026,12,1),IsDynamic=true,ChargeFrequency=B.PayPlanFrequency.Monthly,PayAmt=50,DownPayment=20,
				DatePayPlanStart=new DateTime(2027,1,1),DynamicPayPlanTPOption=B.DynamicPayPlanTPOptions.AwaitComplete,Note="Terms",Signature="" };
			action?.Invoke(payPlan);
			return payPlan;
		}

		private static B.PayPlanCharge MakeCharge(long payPlanChargeNum,DateTime date,double principal,Action<B.PayPlanCharge>? action=null) {
			B.PayPlanCharge payPlanCharge=new B.PayPlanCharge { PayPlanChargeNum=payPlanChargeNum,PayPlanNum=PLAN,Guarantor=6,PatNum=5,ChargeDate=date,Principal=principal,Note="",ProvNum=2,ClinicNum=3,
				ChargeType=B.PayPlanChargeType.Debit,LinkType=B.PayPlanLinkType.Procedure,FKey=41 };
			action?.Invoke(payPlanCharge);
			return payPlanCharge;
		}

		private static B.PayPlanLink MakeLink(long payPlanLinkNum,long procNum,double amountOverride=0) {
			return new B.PayPlanLink { PayPlanLinkNum=payPlanLinkNum,PayPlanNum=payPlanLinkNum==0 ? 0 : PLAN,LinkType=B.PayPlanLinkType.Procedure,FKey=procNum,AmountOverride=amountOverride };
		}

		#region Dynamic plan
		[TestMethod]
		public void SaveDynamic_ANewPlan_SendsTermsAndProduction_AndNoCharge() {
			B.PayPlan payPlan=MakeDynamic();
			payPlan.IsNew=true;
			PayPlanToSave payPlanToSave=new PayPlanToSave(payPlan,null) { ListLinks=new List<B.PayPlanLink> { MakeLink(0,41),MakeLink(0,42,75) },IsLocked=true };
			payPlanToSave.ListAnswered.Add(PayPlanSaves.CodeCollectionsSuspended);
			PayPlanStored payPlanStored=PayPlanSaves.SaveDynamic(payPlanToSave,_kit.Yes);
			AssertJson("{'PatNum':5,'PayPlanDate':'2026-12-01','APR':0,'DownPayment':20,'DateInterestStart':null,'Note':'Terms','PlanCategory':0,'SheetDefNum':0,"
				+"'Answers':{'collections_suspended':'Yes'},'Guarantor':6,'DatePayPlanStart':'2027-01-01','ChargeFrequency':'Monthly','PayAmt':50,'DynamicPayPlanTPOption':'AwaitComplete',"
				+"'IsLocked':true,'Links':[{'LinkType':'Procedure','FKey':41,'AmountOverride':0},{'LinkType':'Procedure','FKey':42,'AmountOverride':75}]}",_kit.GetBody());
			_kit.AssertRequests("POST /payplans/SaveDynamic");
			Assert.AreNotEqual(0,payPlan.PayPlanNum);
			Assert.IsFalse(payPlan.IsNew);
			Assert.IsTrue(payPlan.IsLocked);
			Assert.AreEqual(2,payPlanStored.ListLinks.Count);
		}

		[TestMethod]
		public void SaveDynamic_AStoredPlan_TakesTheETag_AndSeesWhatOthersChanged() {
			B.PayPlan payPlanOld=MakeDynamic(x => { x.PayPlanNum=PLAN; x.IsClosed=true; });
			List<B.PayPlanLink> listLinks=new List<B.PayPlanLink> { MakeLink(921,41) };
			_kit.StorePayPlan(payPlanOld,new List<B.PayPlanCharge>(),listLinks);
			B.PayPlan payPlan=payPlanOld.Copy();
			payPlan.IsClosed=false;
			payPlan.PayAmt=60;
			PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual(PLAN,(long)body["PayPlanNum"]!);
			Assert.IsFalse((bool)body["IsClosed"]!,"Opened again.");
			Assert.AreEqual(921,(long)body["Links"]![0]!["PayPlanLinkNum"]!);
			_kit.AssertRequests(WHOLE,"POST /payplans/SaveDynamic");
			//someone else changed a term, or added production, which this save would take off again
			payPlanOld=payPlan.Copy();
			payPlan.PayAmt=70;
			_kit.GetWhole("payplans",PLAN)["PayPlan"]!["Note"]="Another";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes));
			_kit.GetWhole("payplans",PLAN)["PayPlan"]!["Note"]="Terms";
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().Add(ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlanLink>(),MakeLink(922,43)));
			ApiException apiException=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes));
			StringAssert.Contains(LedgerCalls.GetUserText(apiException),"payment plan");
			_kit.AssertRequests(WHOLE,WHOLE);
		}

		///<summary>The version is another one, and what is compared then has the overridden amounts too: the save wrote its own over a colleague's. Also when only the colleague changed one: the window's total and schedule are
		///without it.</summary>
		[TestMethod]
		public void SaveDynamic_AnOverrideThatSomebodyElseChanged_IsNotWrittenOver() {
			B.PayPlan payPlanOld=MakeDynamic(x => x.PayPlanNum=PLAN);
			List<B.PayPlanLink> listLinks=new List<B.PayPlanLink> { MakeLink(921,41,100),MakeLink(922,42) };
			_kit.StorePayPlan(payPlanOld,new List<B.PayPlanCharge>(),listLinks);
			string eTagShown=FakeSetupListsApi.ETagOf(_kit.GetWhole("payplans",PLAN));
			_kit.GetWhole("payplans",PLAN)["Links"]![0]!["AmountOverride"]=140;
			PayPlanToSave Make(double amountOverride) {
				B.PayPlan payPlan=payPlanOld.Copy();
				payPlan.Note="Typed here";
				return new PayPlanToSave(payPlan,payPlanOld) { ListLinks=new List<B.PayPlanLink> { MakeLink(921,41,amountOverride),MakeLink(922,42) },
					DictOverridesRead=new Dictionary<long,double> { [921]=100,[922]=0 },FuncDescribe=x => x.FKey==41 ? "D2740-Crown" : "",ETagShown=eTagShown };
			}
			foreach(double amountOverride in new double[] { 150,100,0 }) {
				ApiException apiException=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(Make(amountOverride),_kit.Yes));
				string text=LedgerCalls.GetUserText(apiException);
				StringAssert.Contains(text,"payment plan was changed on another computer");
				StringAssert.Contains(text,"- D2740-Crown, Amount Override: "+140m.ToString("n")+" now, "+((decimal)amountOverride).ToString("n")+" in this window");
				_kit.AssertRequests("POST /payplans/SaveDynamic",WHOLE);
			}
			Assert.AreEqual("Terms",(string?)_kit.GetWhole("payplans",PLAN)["PayPlan"]!["Note"]);
			//production taken off, which the save would bring back, and added, which it would take off
			_kit.GetWhole("payplans",PLAN)["Links"]![0]!["AmountOverride"]=100;
			JsonNode jsonNodeLink=_kit.GetWhole("payplans",PLAN)["Links"]![1]!;
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().RemoveAt(1);
			StringAssert.EndsWith(LedgerCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(Make(100),_kit.Yes))),"- Production: taken off the plan");
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().Add(jsonNodeLink);
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().Add(ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlanLink>(),MakeLink(923,43)));
			StringAssert.EndsWith(LedgerCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(Make(100),_kit.Yes))),"- Production: added to the plan");
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().RemoveAt(2);
			//both typed the same: nothing is lost
			_kit.GetWhole("payplans",PLAN)["Links"]![0]!["AmountOverride"]=140;
			_kit.TakeRequests();
			PayPlanSaves.SaveDynamic(Make(140),_kit.Yes);
			_kit.AssertRequests("POST /payplans/SaveDynamic",WHOLE,"POST /payplans/SaveDynamic");
			Assert.AreEqual(140,(double)_kit.GetWhole("payplans",PLAN)["Links"]![0]!["AmountOverride"]!);
		}

		///<summary>The window's own production, stored by its first save, was taken for a colleague's by the next one when the plan could not be read again in between: every Save was refused until the window was closed.</summary>
		[TestMethod]
		public void SaveDynamic_OfTheSameWindowAgain_KnowsTheProductionThatItHasStored() {
			B.PayPlan payPlanOld=MakeDynamic(x => x.PayPlanNum=PLAN);
			_kit.StorePayPlan(payPlanOld,new List<B.PayPlanCharge>(),new List<B.PayPlanLink> { MakeLink(921,41) });
			List<B.PayPlanLink> listLinks=new List<B.PayPlanLink> { MakeLink(921,41),MakeLink(0,42,75),MakeLink(0,43) };
			B.PayPlan payPlan=payPlanOld.Copy();
			PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes);
			CollectionAssert.AreEqual(_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().Select(x => (long)x!["PayPlanLinkNum"]!).ToArray(),listLinks.Select(x => x.PayPlanLinkNum).ToArray());
			Assert.AreEqual(921,listLinks[0].PayPlanLinkNum);
			Assert.IsTrue(listLinks.All(x => x.PayPlanLinkNum!=0 && x.PayPlanNum==PLAN));
			Assert.AreEqual(75,listLinks[1].AmountOverride);
			_kit.TakeRequests();
			payPlanOld=payPlan.Copy();
			payPlan.Note="Typed after it";
			PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes);
			_kit.AssertRequests(WHOLE,"POST /payplans/SaveDynamic");
			Assert.HasCount(3,_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray(),"No production twice.");
			//a colleague's is still told
			_kit.GetWhole("payplans",PLAN)["Links"]!.AsArray().Add(ApiRowValues.ToJson(ApiRowTables.Get<B.PayPlanLink>(),MakeLink(929,44)));
			payPlanOld=payPlan.Copy();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { ListLinks=listLinks },_kit.Yes));
		}

		///<summary>The first save was done, and its answer is lost: the same save goes again as it was, and is not taken for a colleague's change.</summary>
		[TestMethod]
		public void SaveDynamic_AfterNoAnswer_IsSentAgain_BeforeAnythingIsCompared() {
			B.PayPlan payPlanOld=MakeDynamic(x => x.PayPlanNum=PLAN);
			_kit.StorePayPlan(payPlanOld,new List<B.PayPlanCharge>(),new List<B.PayPlanLink> { MakeLink(921,41,100) });
			string eTagShown=FakeSetupListsApi.ETagOf(_kit.GetWhole("payplans",PLAN));
			B.PayPlan payPlan=payPlanOld.Copy();
			PayPlanToSave Make() => new PayPlanToSave(payPlan,payPlanOld) { ListLinks=new List<B.PayPlanLink> { MakeLink(921,41,150) },DictOverridesRead=new Dictionary<long,double> { [921]=100 },ETagShown=eTagShown };
			_kit.Api.CountAnswersToLose=10;
			Assert.ThrowsExactly<ApiUnavailableException>(() => PayPlanSaves.SaveDynamic(Make(),_kit.Yes));
			_kit.Api.CountAnswersToLose=0;
			_kit.TakeRequests();
			PayPlanSaves.SaveDynamic(Make(),_kit.Yes);
			_kit.AssertRequests("POST /payplans/SaveDynamic");
			Assert.AreEqual(150,(double)_kit.GetWhole("payplans",PLAN)["Links"]![0]!["AmountOverride"]!);
		}

		[TestMethod]
		public void Close_IsPartOfTheSave() {
			B.PayPlan payPlanOld=MakeDynamic(x => x.PayPlanNum=PLAN);
			_kit.StorePayPlan(payPlanOld,new List<B.PayPlanCharge>(),new List<B.PayPlanLink>());
			B.PayPlan payPlan=payPlanOld.Copy();
			PayPlanSaves.SaveDynamic(new PayPlanToSave(payPlan,payPlanOld) { IsClosing=true },_kit.Yes);
			Assert.IsTrue((bool)_kit.GetBody()["Close"]!);
			Assert.IsTrue(payPlan.IsClosed);
		}

		[TestMethod]
		public void RemoveProduction_KeepsWhatIsPaid_AndTakesOffWhatWasOnlyAdded() {
			B.PayPlan payPlan=MakeDynamic(x => x.PayPlanNum=PLAN);
			List<B.PayPlanLink> listLinks=new List<B.PayPlanLink> { MakeLink(921,41),MakeLink(922,42),MakeLink(0,43) };
			_kit.StorePayPlan(payPlan,new List<B.PayPlanCharge> { MakeCharge(931,new DateTime(2026,12,1),20) },listLinks.Take(2).ToList());
			_kit.ListLinkNumsPaid.Add(922);
			B.DynamicPaymentPlanModuleData data=new B.DynamicPaymentPlanModuleData { PayPlan=payPlan,ListPayPlanLinks=listLinks,
				ListPayPlanProductionEntries=listLinks.Select(x => new B.PayPlanProductionEntry { LinkedCredit=x,PriKey=x.FKey,LinkType=x.LinkType }).ToList() };
			data=B.PayPlanEdit.RemoveProductionFromDynamicPaymentPlan(data.ListPayPlanProductionEntries.ToList(),data);
			CollectionAssert.AreEqual(new long[] { 42 },data.ListPayPlanProductionEntries.Select(x => x.PriKey).ToArray());
			CollectionAssert.AreEqual(new long[] { 922 },data.ListPayPlanLinks.Select(x => x.PayPlanLinkNum).ToArray());
			AssertJson("{'PayPlanLinkNums':[921,922]}",_kit.GetBody());
			_kit.AssertRequests(WHOLE,"POST /payplans/91/RemoveProduction");
		}

		[TestMethod]
		public void Charges_AreChangedPostedDeletedAndZeroed_OneCallEach() {
			B.PayPlan payPlan=MakeDynamic(x => x.PayPlanNum=PLAN);
			B.PayPlanCharge payPlanChargeOld=MakeCharge(931,new DateTime(2026,12,1),20);
			_kit.StorePayPlan(payPlan,new List<B.PayPlanCharge> { payPlanChargeOld },new List<B.PayPlanLink>());
			_kit.Store("payplancharges",931,payPlanChargeOld);
			_kit.ServeUpdate(ApiOperations.UpdatePayPlanCharge,"payplancharges");
			B.PayPlanCharge payPlanCharge=payPlanChargeOld.Copy();
			payPlanCharge.Principal=25;
			payPlanCharge.ClinicNum=0;
			PayPlanSaves.UpdateCharge(payPlanCharge,payPlanChargeOld);
			AssertJson("{'Principal':25,'ClinicNum':null}",_kit.GetBody());
			_kit.AssertRequests("GET /payplancharges/931","PUT /payplancharges/931");
			PayPlanSaves.UpdateCharge(payPlanCharge,payPlanCharge.Copy());
			_kit.AssertRequests();
			//the next one, on another day
			B.PayPlanCharge payPlanChargeNext=MakeCharge(0,new DateTime(2027,1,1),50);
			B.PayPlanCharge payPlanChargeTyped=payPlanChargeNext.Copy();
			payPlanChargeTyped.ChargeDate=new DateTime(2026,12,24);
			payPlanChargeTyped.Principal=40;
			PayPlanSaves.IssueNext(payPlan,payPlanChargeTyped,payPlanChargeNext,new List<B.PayPlanCharge> { payPlanChargeOld });
			AssertJson("{'Principal':40,'ChargeDate':'2026-12-24'}",_kit.GetBody());
			_kit.AssertRequests(WHOLE,"POST /payplans/91/IssueNextCharge");
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.IssueNext(payPlan,payPlanChargeTyped,payPlanChargeNext,new List<B.PayPlanCharge>()),
				"Another charge was posted since: the next one is another.");
			_kit.TakeRequests();
			PayPlanSaves.ZeroCharges(payPlan,new DateTime(2026,12,1));
			AssertJson("{'PayPlanNum':91,'ChargeDate':'2026-12-01'}",_kit.GetBody());
			_kit.AssertRequests(WHOLE,"POST /payplancharges/Zero");
			//932 is paid
			_kit.Api.Serve(ApiOperations.DeletePayPlanCharges,call => new JsonObject { ["Deleted"]=new JsonArray(931),
				["NotDeleted"]=new JsonArray(new JsonObject { ["PayPlanChargeNum"]=932,["Reason"]="HasPayment" }) });
			List<B.PayPlanCharge> listNotDeleted=B.PayPlanCharges.DeleteDebitsWithoutPayments(new List<B.PayPlanCharge> { payPlanCharge,MakeCharge(932,new DateTime(2026,12,1),5) });
			CollectionAssert.AreEqual(new long[] { 932 },listNotDeleted.Select(x => x.PayPlanChargeNum).ToArray());
			AssertJson("{'PayPlanChargeNums':[931,932]}",_kit.GetBody());
			_kit.AssertRequests("POST /payplancharges/Delete");
		}
		#endregion Dynamic plan

		#region Insurance plan and older patient plan
		[TestMethod]
		public void SaveStatic_AnInsurancePlan_SendsItsCharges_AndNoCredit() {
			B.PayPlan payPlan=new B.PayPlan { PatNum=5,PlanNum=71,InsSubNum=72,PayPlanDate=new DateTime(2026,12,1),CompletedAmt=100,NumberOfPayments=2,PaySchedule=B.PaymentSchedule.BiWeekly,Note="" };
			PayPlanToSave payPlanToSave=new PayPlanToSave(payPlan,null) { ProvNum=2,ClinicNum=3,ListAdjustments=new List<B.Adjustment> { new B.Adjustment { AdjAmt=-10 } },IsNewSchedule=true,
				ListCharges=new List<B.PayPlanCharge> {
					MakeCharge(0,new DateTime(2027,1,1),20,x => { x.IsDownPayment=true; x.Note="Down Payment"; }),
					MakeCharge(0,new DateTime(2027,2,1),80,x => x.Interest=1.25),
					MakeCharge(0,new DateTime(2026,12,1),100,x => x.ChargeType=B.PayPlanChargeType.Credit) } };
			payPlanToSave.ListAnswered.Add(PayPlanSaves.CodeAmountsDiffer);
			PayPlanSaves.SaveStatic(payPlanToSave,_kit.Yes);
			AssertJson("{'PatNum':5,'PayPlanDate':'2026-12-01','APR':0,'DownPayment':0,'DateInterestStart':null,'Note':'','PlanCategory':0,'SheetDefNum':0,'Answers':{'amounts_differ':'Yes'},"
				+"'Guarantor':0,'PlanNum':71,'InsSubNum':72,'ProvNum':2,'ClinicNum':3,'PaySchedule':'BiWeekly','NumberOfPayments':2,'PayAmt':0,'CompletedAmt':100,'Charges':["
				+"{'ChargeType':'Debit','ChargeDate':'2027-01-01','Principal':20,'Interest':0,'IsDownPayment':true,'ProcNum':null},"
				+"{'ChargeType':'Debit','ChargeDate':'2027-02-01','Principal':80,'Interest':1.25,'Note':'','ProcNum':null}],"
				+"'Adjustments':[{'AdjAmt':-10}],'IsNewSchedule':true}",_kit.GetBody());
			_kit.AssertRequests("POST /payplans/SaveStatic");
			Assert.AreNotEqual(0,payPlan.PayPlanNum);
			Assert.AreEqual(B.PaymentSchedule.BiWeekly,payPlan.PaySchedule,"The answer does not have it: what was sent stays.");
		}

		///<summary>The credit of a procedure that is not completed has no date for the API, and the end of time in the program.</summary>
		[TestMethod]
		public void SaveStatic_AnOlderPatientPlan_KeepsItsCredits_AndIsNotSavedOverSomeoneElsesCharge() {
			B.PayPlan payPlanOld=new B.PayPlan { PayPlanNum=PLAN,PatNum=5,Guarantor=6,PayPlanDate=new DateTime(2026,12,1),CompletedAmt=0,PayAmt=50,Note="",Signature="" };
			List<B.PayPlanCharge> listCharges=new List<B.PayPlanCharge> { MakeCharge(931,new DateTime(2027,1,1),50,x => { x.LinkType=B.PayPlanLinkType.None; x.FKey=0; }),
				MakeCharge(932,DateTime.MaxValue.Date,50,x => { x.ChargeType=B.PayPlanChargeType.Credit; x.ProcNum=41; x.LinkType=B.PayPlanLinkType.None; x.FKey=0; }) };
			_kit.StorePayPlan(payPlanOld,listCharges,new List<B.PayPlanLink>());
			B.PayPlan payPlan=payPlanOld.Copy();
			PayPlanStored payPlanStored=PayPlanSaves.SaveStatic(new PayPlanToSave(payPlan,payPlanOld) { ProvNum=2,ListCharges=listCharges,ListChargesOld=listCharges },_kit.Yes);
			JsonObject body=_kit.GetBody();
			Assert.IsFalse(body.ContainsKey("CompletedAmt"),"A patient plan's is the API's.");
			Assert.IsNull(body["Charges"]![1]!["ChargeDate"]);
			Assert.AreEqual(DateTime.MaxValue.Date,payPlanStored.ListCharges.Single(x => x.ChargeType==B.PayPlanChargeType.Credit).ChargeDate);
			_kit.GetWhole("payplans",PLAN)["Charges"]!.AsArray().RemoveAt(0);
			_kit.TakeRequests();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveStatic(new PayPlanToSave(payPlan,payPlan.Copy()) { ProvNum=2,ListCharges=listCharges,ListChargesOld=listCharges },
				_kit.Yes));
			_kit.AssertRequests(WHOLE);
		}

		///<summary>The save puts one provider and one clinic on every charge. Compared with the charges as they were read, which can differ from each other and from the window's boxes.</summary>
		[TestMethod]
		public void SaveStatic_AProviderOrClinicThatSomebodyElseChanged_IsNotWrittenOver() {
			B.PayPlan payPlanOld=new B.PayPlan { PayPlanNum=PLAN,PatNum=5,Guarantor=6,PayPlanDate=new DateTime(2026,12,1),PayAmt=50,Note="",Signature="" };
			List<B.PayPlanCharge> listCharges=new List<B.PayPlanCharge> { MakeCharge(931,new DateTime(2027,1,1),50,x => { x.LinkType=B.PayPlanLinkType.None; x.FKey=0; }),
				MakeCharge(932,new DateTime(2027,2,1),50,x => { x.LinkType=B.PayPlanLinkType.None; x.FKey=0; x.ProvNum=4; }) };
			foreach((string member,long number,string word) in new[] { ("ProvNum",7L,"- Provider"),("ClinicNum",8L,"- Clinic") }) {
				_kit.StorePayPlan(payPlanOld,listCharges,new List<B.PayPlanLink>());
				string eTagShown=FakeSetupListsApi.ETagOf(_kit.GetWhole("payplans",PLAN));
				PayPlanToSave Make(long provNum,long clinicNum) => new PayPlanToSave(payPlanOld.Copy(),payPlanOld) { ProvNum=provNum,ClinicNum=clinicNum,ListCharges=listCharges,ListChargesOld=listCharges,ETagShown=eTagShown };
				foreach(B.PayPlanCharge payPlanCharge in listCharges) {
					_kit.GetWhole("payplans",PLAN)["Charges"]!.AsArray().Single(x => payPlanCharge.PayPlanChargeNum==(long)x!["PayPlanChargeNum"]!)![member]=number;
				}
				_kit.TakeRequests();
				ApiException apiException=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.SaveStatic(Make(2,3),_kit.Yes),member);
				StringAssert.EndsWith(LedgerCalls.GetUserText(apiException),word,member);
				_kit.AssertRequests("POST /payplans/SaveStatic",WHOLE);
				PayPlanSaves.SaveStatic(Make(member=="ProvNum" ? 7 : 2,member=="ClinicNum" ? 8 : 3),_kit.Yes);//the same here: nothing is lost
				_kit.AssertRequests("POST /payplans/SaveStatic",WHOLE,"POST /payplans/SaveStatic");
			}
			//something else of the plan's version is another, the charges as they were read
			_kit.StorePayPlan(payPlanOld,listCharges,new List<B.PayPlanLink>());
			PayPlanSaves.SaveStatic(new PayPlanToSave(payPlanOld.Copy(),payPlanOld) { ProvNum=2,ClinicNum=3,ListCharges=listCharges,ListChargesOld=listCharges,ETagShown="\"0000000000000000\"" },_kit.Yes);
		}
		#endregion Insurance plan and older patient plan

		#region Delete, sign, several plans
		[TestMethod]
		public void Delete_IsKnownByItsETag_AndAPlanNeverStoredIsNotAsked() {
			B.PayPlan payPlan=MakeDynamic(x => x.PayPlanNum=PLAN);
			_kit.StorePayPlan(payPlan,new List<B.PayPlanCharge>(),new List<B.PayPlanLink>());
			_kit.Api.RefusalNext=ProceduresApiKit.Refused(409,"has_payments","You cannot delete a payment plan with patient payments attached.  Unattach the payments first.");
			Assert.AreEqual("You cannot delete a payment plan with patient payments attached.  Unattach the payments first.",
				LedgerCalls.GetUserText(Assert.Throws<ApiException>(() => PayPlanSaves.Delete(payPlan,payPlan))));
			B.PayPlans.Delete(payPlan);
			_kit.AssertRequests(WHOLE,"DELETE /payplans/91",WHOLE,"DELETE /payplans/91");
			_kit.StorePayPlan(payPlan,new List<B.PayPlanCharge>(),new List<B.PayPlanLink>());
			PayPlanSaves.Delete(payPlan,payPlan,isCanceled:true);
			_kit.AssertRequests(WHOLE,"DELETE /payplans/91?Canceled=true");
			B.PayPlans.Delete(MakeDynamic());
			_kit.AssertRequests();
		}

		[TestMethod]
		public void Sign_SendsWhatWasDrawn_WithTheKeyTheSheetWasOpenedWith() {
			B.PayPlan payPlan=MakeDynamic(x => x.PayPlanNum=PLAN);
			_kit.StorePayPlan(payPlan,new List<B.PayPlanCharge>(),new List<B.PayPlanLink>());
			const string KEY="abcdefghijklmnop";
			_kit.Api.Documents["/payplans/91/Signature"]=new JsonObject { ["IsSigned"]=false,["Valid"]=null,["KeyText"]=Convert.ToBase64String(Encoding.ASCII.GetBytes(KEY)) };
			Assert.AreEqual(KEY,PayPlanSaves.ReadKeyData(PLAN));
			_kit.TakeRequests();
			B.TreatPlanSignBox signBox=new B.TreatPlanSignBox { FuncGetSignature=x => "drawn with "+x,FuncGetStrokes=() => (new List<List<PointF>> { new List<PointF> { new PointF(1,2.25f),new PointF(-3,4) } },
				new SizeF(362,79)) };
			PayPlanSaves.Sign(payPlan,signBox,KEY);
			AssertJson("{'KeyText':'YWJjZGVmZ2hpamtsbW5vcA==','Strokes':[[[1,2.2],[0,4]]],'BoxWidth':362,'BoxHeight':79}",_kit.GetBody());
			_kit.AssertRequests(WHOLE,"POST /payplans/91/Sign");
			Assert.AreEqual("drawn with "+KEY,payPlan.Signature);
			signBox.FuncGetIsTopaz=() => true;
			signBox.FuncGetSignature=x => "pad";
			PayPlanSaves.Sign(payPlan,signBox,KEY);
			AssertJson("{'Signature':'pad'}",_kit.GetBody()["Device"]);
			Assert.IsTrue(payPlan.SigIsTopaz);
			signBox.FuncGetSignature=x => "";
			PayPlanSaves.Sign(payPlan,signBox,KEY);
			AssertJson("{'Clear':true}",_kit.GetBody());
			Assert.AreEqual("",payPlan.Signature);
			//the plan changed since it was signed
			_kit.GetWhole("payplans",PLAN)["PayPlan"]!["PayAmt"]=55;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => PayPlanSaves.Sign(payPlan,signBox,KEY));
		}

		[TestMethod]
		public void ClosePaid_AsksAgainUntilTheEnd_AndOffsetReturnsWhatWasNot() {
			_kit.Api.Serve(ApiOperations.ClosePaidPayPlans,call => new JsonObject { ["PayPlanNums"]=call.Body["AfterPayPlanNum"]==null ? new JsonArray(1,2) : new JsonArray(7),
				["NextAfterPayPlanNum"]=call.Body["AfterPayPlanNum"]==null ? JsonValue.Create(5) : null,["Skipped"]=new JsonArray() });
			Assert.AreEqual(3,B.PayPlans.AutoClose(true,false));
			AssertJson("{'OlderPlans':true,'InsurancePlans':false,'AfterPayPlanNum':5}",_kit.GetBody());
			_kit.AssertRequests("POST /payplans/ClosePaid","POST /payplans/ClosePaid");
			_kit.Api.Serve(ApiOperations.OffsetOverchargedPayPlans,call => new JsonObject { ["Offset"]=new JsonArray(),
				["NotOffset"]=new JsonArray(new JsonObject { ["PayPlanNum"]=PLAN,["LinkType"]="Procedure",["FKey"]=41,["Reason"]="NotOvercharged" }) });
			OverchargedOffset offset=new OverchargedOffset();
			PayPlanSaves.OffsetOvercharged(new object(),new List<(long,B.PayPlanLinkType,long)> { (PLAN,B.PayPlanLinkType.Procedure,41) },offset);
			AssertJson("{'Items':[{'PayPlanNum':91,'LinkType':'Procedure','FKey':41}]}",_kit.GetBody());
			Assert.AreEqual("1 of the items got no offset: they are not overcharged any more, or their plan is being saved by someone else.",offset.GetText());
		}

		///<summary>The Fix button's items and the API's own rule: never more than 100 in a request.</summary>
		private static List<(long,B.PayPlanLinkType,long)> MakeItems(int count,int start=0) {
			return Enumerable.Range(start,count).Select(x => ((long)(x/3+1),B.PayPlanLinkType.Procedure,(long)(1000+x))).ToList();
		}

		///<summary>Serves the Fix as the API does: at most 100 items, each offset once. Returns the FKeys that have an offset. isRefused: asked with the number of the request, from 1.</summary>
		private List<long> ServeOffset(Func<int,bool>? isRefused=null) {
			List<long> listOffset=new List<long>();
			int countRequests=0;
			_kit.Api.Serve(ApiOperations.OffsetOverchargedPayPlans,call => {
				countRequests++;
				JsonArray jsonArrayItems=call.Body["Items"]!.AsArray();
				if(jsonArrayItems.Count<1 || jsonArrayItems.Count>100) {
					throw new FakeSetupListsApi.Refusal(400,"validation_failed","Items: 1 to 100.");
				}
				if(isRefused?.Invoke(countRequests)==true) {
					throw ProceduresApiKit.Refused(403,"forbidden","Not allowed.");
				}
				JsonArray jsonArrayNot=new JsonArray();
				foreach(JsonNode? item in jsonArrayItems) {
					if(listOffset.Contains((long)item!["FKey"]!)) {
						jsonArrayNot.Add(new JsonObject { ["PayPlanNum"]=(long)item["PayPlanNum"]!,["LinkType"]="Procedure",["FKey"]=(long)item["FKey"]!,["Reason"]="NotOvercharged" });
					}
					else {
						listOffset.Add((long)item["FKey"]!);
					}
				}
				return new JsonObject { ["Offset"]=new JsonArray(),["NotOffset"]=jsonArrayNot };
			});
			return listOffset;
		}

		[TestMethod]
		[DataRow(100,1)]
		[DataRow(101,2)]
		[DataRow(250,3)]
		public void Offset_SendsAtMostAHundredItems_EachRequestWithItsOwnKey(int count,int countRequests) {
			List<long> listOffset=ServeOffset();
			OverchargedOffset offset=new OverchargedOffset();
			PayPlanSaves.OffsetOvercharged(new object(),MakeItems(count),offset);
			CollectionAssert.AreEqual(Enumerable.Range(1000,count).Select(x => (long)x).ToList(),listOffset);
			Assert.AreEqual(countRequests,_kit.GetKeys().Distinct().Count());
			Assert.AreEqual((count,count,0),(offset.Count,offset.CountDone,offset.CountNotOffset));
			Assert.AreEqual("",offset.GetText());
		}

		[TestMethod]
		public void Offset_RefusedInTheMiddle_LeavesWhatWasDone_AndSaysHowMuch() {
			List<long> listOffset=ServeOffset(x => x==2);
			OverchargedOffset offset=new OverchargedOffset();
			object window=new object();
			Assert.Throws<ApiException>(() => PayPlanSaves.OffsetOvercharged(window,MakeItems(250),offset));
			Assert.AreEqual(100,listOffset.Count,"The third request isn't sent.");
			Assert.AreEqual("100 of the items were done before it stopped. The list shows what is still overcharged: click Fix again to go on.",offset.GetText());
			//Fix again, for the list that was read again
			offset=new OverchargedOffset();
			PayPlanSaves.OffsetOvercharged(window,MakeItems(150,100),offset);
			Assert.AreEqual(250,listOffset.Distinct().Count());
			Assert.AreEqual(250,listOffset.Count);
			Assert.AreEqual("",offset.GetText());
		}

		[TestMethod]
		public void Offset_RefusedAtOnce_SaysNothingMore() {
			ServeOffset(x => true);
			OverchargedOffset offset=new OverchargedOffset();
			Assert.Throws<ApiException>(() => PayPlanSaves.OffsetOvercharged(new object(),MakeItems(250),offset));
			Assert.AreEqual("",offset.GetText());
		}

		[TestMethod]
		public void Offset_WhoseAnswerWasLost_OffsetsNothingTwice() {
			List<long> listOffset=ServeOffset();
			OverchargedOffset offset=new OverchargedOffset();
			object window=new object();
			_kit.Api.CountAnswersToLose=10;//the transport tries some times itself
			Assert.Throws<ApiException>(() => PayPlanSaves.OffsetOvercharged(window,MakeItems(150),offset));
			_kit.Api.CountAnswersToLose=0;
			Assert.AreEqual(100,listOffset.Count,"It was done, and only the answer is missing.");
			Assert.AreEqual(0,offset.CountDone);
			//Fix again before the list could be read again: the same request, so the API answers what it did
			PayPlanSaves.OffsetOvercharged(window,MakeItems(150),offset);
			Assert.AreEqual(150,listOffset.Count);
			Assert.AreEqual((150,150,0),(offset.Count,offset.CountDone,offset.CountNotOffset));
			//and one of a list that has changed: worked out anew
			offset=new OverchargedOffset();
			PayPlanSaves.OffsetOvercharged(window,MakeItems(3,149),offset);
			Assert.AreEqual(152,listOffset.Distinct().Count());
			Assert.AreEqual("1 of the items got no offset: they are not overcharged any more, or their plan is being saved by someone else.",offset.GetText());
		}
		#endregion Delete, sign, several plans

		#region Templates, installment plans, and no direct write
		[TestMethod]
		public void TemplatesAndInstallmentPlans_ArePlainRows() {
			B.InstallmentPlan installmentPlan=new B.InstallmentPlan { PatNum=5,DateAgreement=new DateTime(2026,12,1),DateFirstPayment=new DateTime(2027,1,1),MonthlyPayment=25,APR=0,Note="" };
			ApiRowTable apiRowTable=ApiRowTables.Get<B.InstallmentPlan>();
			Assert.AreEqual("createInstallmentPlan",apiRowTable.Create!.OperationId);
			Assert.AreEqual("deleteInstallmentPlan",apiRowTable.Delete!.OperationId);
			Assert.AreEqual("updatePayPlanTemplate",ApiRowTables.Get<B.PayPlanTemplate>().Update!.OperationId);
			_kit.ServeCreate<B.InstallmentPlan>(apiRowTable.Create,"installmentplans");
			long installmentPlanNum=B.InstallmentPlans.Insert(installmentPlan);
			Assert.IsTrue(_kit.IsStored("installmentplans",installmentPlanNum));
			_kit.AssertRequests("POST /installmentplans");
			_kit.ServeCreate<B.PayPlanTemplate>(ApiRowTables.Get<B.PayPlanTemplate>().Create!,"payplantemplates");
			B.PayPlanTemplates.Insert(new B.PayPlanTemplate { PayPlanTemplateName="Example" });
			_kit.AssertRequests("POST /payplantemplates");
		}

		[TestMethod]
		public void Writers_ThatWouldWriteBesideTheApi_Stop() {
			B.PayPlan payPlan=MakeDynamic(x => x.PayPlanNum=PLAN);
			B.PayPlanCharge payPlanCharge=MakeCharge(931,DateTime.Today,5);
			AssertStops("PayPlans.Insert",() => B.PayPlans.Insert(payPlan));
			AssertStops("PayPlans.Update",() => B.PayPlans.Update(payPlan));
			AssertStops("PayPlans.UpdateTreatmentCompletedAmt",() => B.PayPlans.UpdateTreatmentCompletedAmt(new List<B.PayPlan> { payPlan }));
			AssertStops("PayPlanCharges.Insert",() => B.PayPlanCharges.Insert(payPlanCharge));
			AssertStops("PayPlanCharges.InsertMany",() => B.PayPlanCharges.InsertMany(new List<B.PayPlanCharge> { payPlanCharge }));
			AssertStops("PayPlanCharges.Update",() => B.PayPlanCharges.Update(payPlanCharge));
			AssertStops("PayPlanCharges.Sync",() => B.PayPlanCharges.Sync(new List<B.PayPlanCharge>(),PLAN));
			AssertStops("PayPlanCharges.Delete",() => B.PayPlanCharges.Delete(payPlanCharge));
			AssertStops("PayPlanCharges.DeleteForProc",() => B.PayPlanCharges.DeleteForProc(41));
			AssertStops("PayPlanPeriodsSkipped.MarkForCharges",() => B.PayPlanPeriodsSkipped.MarkForCharges(new List<long> { 931 }));
			AssertStops("PayPlanPeriodsSkipped.DeleteForPayPlan",() => B.PayPlanPeriodsSkipped.DeleteForPayPlan(PLAN));
			AssertStops("PayPlanLinks.Insert",() => B.PayPlanLinks.Insert(MakeLink(0,41)));
			AssertStops("PayPlanLinks.Sync",() => B.PayPlanLinks.Sync(new List<B.PayPlanLink>(),PLAN));
			AssertStops("PayPlanLinks.Delete",() => B.PayPlanLinks.Delete(921));
			_kit.AssertRequests();
		}
		#endregion Templates, installment plans, and no direct write
	}
}
