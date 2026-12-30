// MA-ROUTE-INS (docs/specs/api-insurance-setup.md): insurance setup once it is routed: the area, the tables, the writers that may not write beside the API, and Edit
// Insurance Plan's save. Each test looks at the request that goes out, what the program's objects hold afterwards, and a refusal. No database exists in this suite, so a
// routed writer that touches one fails; with the area off the API is never asked. Fictional patients and carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceRouteTests {
		private const string EDIT="/insplans/5/Edit";
		private InsuranceKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new InsuranceKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region The area
		[TestMethod]
		public void TheArea_IsOff_WithItsFeatureAndOperations() {
			CollectionAssert.DoesNotContain(ApiRouting.AreasInThisBuild.ToList(),ApiArea.InsuranceSetup,"Switched on with patients, in a later release.");
			Assert.AreEqual(("/insplans","InsuranceSetupArea"),ApiRouting.GetFeature(ApiArea.InsuranceSetup));
			List<string> listOperationIds=ApiRouting.GetOperationIds(ApiArea.InsuranceSetup).ToList();
			CollectionAssert.AllItemsAreUnique(listOperationIds);
			CollectionAssert.IsSubsetOf(new[] { "getInsPlanEdit","saveInsPlanEdit","addPatientInsurance","deletePatPlan","updateCarrier","mergeInsPlans","saveFees","startFeeToolRun","saveClearinghouse",
				"importInsPlanMember","runInsuranceMaintenanceCheck" },listOperationIds);
			foreach(string operationId in new[] { "createInsPlan","updateInsPlan","updateInsVerify","createDiscountPlanSub" }) {
				CollectionAssert.DoesNotContain(listOperationIds,operationId,"No save of the program uses it.");
			}
		}

		[TestMethod]
		public void WithTheAreaOff_TheProgramWritesItself_AndNeverAsksTheApi() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			foreach((string name,Action action) in new (string,Action)[] {
				("carrier",() => Carriers.Insert(new Carrier { CarrierName="Example Dental" })),
				("fee",() => Fees.Insert(new Fee { FeeSched=1,CodeNum=2,Amount=5 },false)),
				("coverage",() => PatPlans.Insert(new PatPlan { PatNum=10 })),
				("benefit",() => Benefits.Insert(new Benefit())),
				("claim form",() => ClaimForms.Delete(new ClaimForm { ClaimFormNum=5 })),
				("clearinghouse",() => Clearinghouses.Insert(new Clearinghouse())),
				("pending",() => InsPendings.Insert(new InsPending { PatNum=10 })),
				("move",() => InsSubs.MoveSubscribers(1,2)),
				("fee schedule",() => FeeScheds.Update(new FeeSched { FeeSchedNum=1 },new FeeSched())) })
			{
				InsuranceKit.AssertTouchesTheDatabase(action,name);
			}
			_kit.AssertRequests();
		}

		///<summary>What only an operation of a whole save may write is refused before anything is sent or written.</summary>
		[TestMethod]
		public void WritersOfAWholeSave_AreRefused_AndNothingIsSent() {
			InsPlan insPlan=new InsPlan { PlanNum=1 };
			(string,Action)[] arrayWriters=new (string,Action)[] {
				("InsPlans.Insert",() => InsPlans.Insert(insPlan)),("InsPlans.Update",() => InsPlans.Update(insPlan)),("InsPlans.Delete",() => InsPlans.Delete(insPlan)),
				("InsSubs.Insert",() => InsSubs.Insert(new InsSub())),("InsSubs.Update",() => InsSubs.Update(new InsSub())),("InsSubs.Delete",() => InsSubs.Delete(1)),
				("InsSubs.ChangePlanNum",() => InsSubs.ChangePlanNum(1,2)),
				("PatPlans.Insert",() => PatPlans.Insert(new PatPlan())),("PatPlans.Update",() => PatPlans.Update(new PatPlan(),new PatPlan())),("PatPlans.SetOrdinal",() => PatPlans.SetOrdinal(1,1)),
				("PatPlans.DeleteNonContiguous",() => PatPlans.DeleteNonContiguous(1)),
				("Benefits.Insert",() => Benefits.Insert(new Benefit())),("Benefits.Update",() => Benefits.Update(new Benefit(),new Benefit())),("Benefits.Delete",() => Benefits.Delete(new Benefit())),
				("Benefits.DeleteForPlan",() => Benefits.DeleteForPlan(1)),
				("SubstitutionLinks.InsertMany",() => SubstitutionLinks.InsertMany(new List<SubstitutionLink> { new SubstitutionLink() })),
				("Patients.SetHasIns",() => Patients.SetHasIns(10)),
				("Fees.InsertMany",() => Fees.InsertMany(new List<Fee> { new Fee() })),("Fees.DeleteFees",() => Fees.DeleteFees(1,0,0)),
				("FeeSchedGroups.Insert",() => FeeSchedGroups.Insert(new FeeSchedGroup())),("CovSpans.DeleteForCat",() => CovSpans.DeleteForCat(1)),
				("CovCats.SetSpansToDefault",() => CovCats.SetSpansToDefault()),
				("DiscountPlanSubs.Insert",() => DiscountPlanSubs.Insert(new DiscountPlanSub())),("DiscountPlanSubs.Delete",() => DiscountPlanSubs.Delete(1)),
				("InsVerifies.Update",() => InsVerifies.Update(new InsVerify())),("InsVerifies.Upsert",() => InsVerifies.Upsert(1,VerifyTypes.InsuranceBenefit)),
				("ClaimFormItems.Insert",() => ClaimFormItems.Insert(new ClaimFormItem())),
				("Clearinghouses.Insert",() => Clearinghouses.Insert(new Clearinghouse())),("Clearinghouses.Update",() => Clearinghouses.Update(new Clearinghouse(),new Clearinghouse())),
				("InsPendings.DeleteForPatient",() => InsPendings.DeleteForPatient(10)),
				("FeeL.SaveAllowedFeesFromClaimPayment",() => OpenPmsDental.FeeL.SaveAllowedFeesFromClaimPayment(new List<OpenPmsDentalBusiness.ClaimProc>(),new List<InsPlan>())),
				("TrojanQueries.UpdatePlan",() => TrojanQueries.UpdatePlan(new TrojanObject(),1,false)) };
			foreach((string name,Action action) in arrayWriters) {
				InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(action,name);
				StringAssert.StartsWith(ex.Message,name+" ");
			}
			_kit.AssertRequests();
		}

		///<summary>An import that writes itself while only one of the two areas is on does so until it is over.</summary>
		[TestMethod]
		public void KeepDirect_WritesItself_UntilItIsOver() {
			using(InsuranceCalls.KeepDirect()) {
				Assert.IsFalse(InsuranceCalls.IsOn());
				Assert.IsFalse(System.Threading.Tasks.Task.Run(() => InsuranceCalls.IsRouted()).Result,"What it starts, too.");
				InsuranceKit.AssertTouchesTheDatabase(() => PatPlans.Insert(new PatPlan()));
			}
			Assert.IsTrue(InsuranceCalls.IsRouted());
			_kit.AssertRequests();
		}
		#endregion The area

		#region Edit Insurance Plan
		private static InsPlan MakePlan() {
			return InsuranceKit.Filled(new InsPlan { PlanNum=5,GroupName="Example Works",GroupNum="100",CarrierNum=3,EmployerNum=2,PlanType="",FeeSched=4,SecUserNumEntry=8 });
		}

		private static Benefit MakeBenefit(long benefitNum,int percent) {
			return InsuranceKit.Filled(new Benefit { BenefitNum=benefitNum,PlanNum=5,BenefitType=InsBenefitType.CoInsurance,CovCatNum=6,Percent=percent,MonetaryAmt=-1,
				TimePeriod=BenefitTimePeriod.CalendarYear });
		}

		///<summary>The window's request, everything as it was loaded, and the same as what the API has stored.</summary>
		private InsPlanEditRequest MakeEdit() {
			InsPlanEditRequest request=new InsPlanEditRequest { Plan=MakePlan(),PlanOriginal=MakePlan(),CanEditPlan=true,EmployerName="Example Works",
				Sub=InsuranceKit.Filled(new InsSub { InsSubNum=7,PlanNum=5,Subscriber=10,SubscriberID="A1" }),
				PatPlan=InsuranceKit.Filled(new PatPlan { PatPlanNum=9,PatNum=10,Ordinal=1,InsSubNum=7 }),
				ListBenefits=new List<Benefit> { MakeBenefit(20,80) },ListBenefitsOriginal=new List<Benefit> { MakeBenefit(20,80) } };
			request.SubOld=request.Sub.Copy();
			request.PatPlanOld=request.PatPlan.Copy();
			_kit.Lists.Documents[EDIT]=ToEdit(request);
			_kit.Lists.Serve(ApiOperations.SaveInsPlanEdit,call => new JsonObject { ["Edit"]=_kit.Lists.Documents[EDIT].DeepClone(),["SetBillingType"]=41,
				["Warnings"]=new JsonArray("A synthetic warning.") },call => EDIT);
			return request;
		}

		private static JsonObject ToEdit(InsPlanEditRequest request) {
			return new JsonObject { ["Plan"]=InsuranceKit.ToJson(request.Plan.Copy()),["InsSub"]=InsuranceKit.ToJson(request.Sub!.Copy()),["PatPlan"]=request.PatPlan==null ? null : InsuranceKit.ToJson(request.PatPlan.Copy()),
				["Benefits"]=InsPlanEditCalls.ToJson(request.ListBenefits),["SubstitutionLinks"]=new JsonArray() };
		}

		private JsonObject SaveAndTakeBody(InsPlanEditRequest request) {
			InsPlanEditCalls.Save(request,x => throw new AssertFailedException("Nothing was to be asked."));
			JsonObject body=JsonNode.Parse(_kit.GetBody())!.AsObject();
			_kit.AssertRequests("GET /insplans/5/Edit?PatPlanNum=9","POST /insplans/Save");
			return body;
		}

		///<summary>From Plans for Family, a subscription can be opened that covers nobody: the subscription is named, and saved with the plan. It was refused as changed elsewhere.</summary>
		[TestMethod]
		public void PlanSave_OfASubscriptionWithoutACoverage_NamesTheSubscription() {
			InsPlanEditRequest request=MakeEdit();
			request.PatPlan=null;
			request.PatPlanOld=null;
			_kit.Lists.Documents[EDIT]=ToEdit(request);
			request.Sub!.SubscriberID="B2";
			InsPlanEditCalls.Save(request,x => throw new AssertFailedException("Nothing was to be asked."));
			JsonObject body=JsonNode.Parse(_kit.GetBody())!.AsObject();
			_kit.AssertRequests("GET /insplans/5/Edit?InsSubNum=7","POST /insplans/Save");
			Assert.AreEqual((5L,7L,"{\"SubscriberID\":\"B2\"}"),((long)body["PlanNum"]!,(long)body["InsSubNum"]!,body["InsSub"]!.ToJsonString()));
			Assert.IsFalse(body.ContainsKey("PatPlanNum") || body.ContainsKey("PatPlan"),"The API takes one of the two.");
			//With a coverage, only the coverage.
			request=MakeEdit();
			request.Sub!.SubscriberID="B2";
			Assert.IsFalse(SaveAndTakeBody(request).ContainsKey("InsSubNum"));
			//From the list of plans: neither.
			request=MakeEdit();
			request.Sub=null;
			request.SubOld=null;
			request.PatPlan=null;
			request.PatPlanOld=null;
			request.Plan.GroupNum="200";
			InsPlanEditCalls.Save(request,x => true);
			body=JsonNode.Parse(_kit.GetBody())!.AsObject();
			_kit.AssertRequests("GET /insplans/5/Edit","POST /insplans/Save");
			Assert.IsFalse(body.ContainsKey("PatPlanNum") || body.ContainsKey("InsSubNum"));
		}

		///<summary>Whether a limit uses up the yearly maximum goes along as soon as the API keeps it. One that does not know the member would refuse the save.</summary>
		[TestMethod]
		public void PlanSave_SendsYearlyMaximum_WhenTheApiKeepsIt() {
			Benefit makeLimit(EnumYearlyMaximum yearlyMaximum) => InsuranceKit.Filled(new Benefit { BenefitNum=20,PlanNum=5,BenefitType=InsBenefitType.Limitations,CodeGroupNum=6,Percent=-1,MonetaryAmt=900,
				TimePeriod=BenefitTimePeriod.CalendarYear,YearlyMaximum=yearlyMaximum });
			InsPlanEditRequest makeEdit() {
				InsPlanEditRequest request=MakeEdit();
				request.ListBenefits=new List<Benefit> { makeLimit(EnumYearlyMaximum.Undecided),MakeBenefit(21,80) };
				request.ListBenefitsOriginal=new List<Benefit> { makeLimit(EnumYearlyMaximum.Undecided),MakeBenefit(21,80) };
				_kit.Lists.Documents[EDIT]=ToEdit(request);
				request.ListBenefits[0]=makeLimit(EnumYearlyMaximum.Separate);
				return request;
			}
			Assert.IsFalse(InsuranceCalls.IsYearlyMaximumKept(),"The server of this test doesn't list the feature.");
			Assert.IsFalse(SaveAndTakeBody(makeEdit()).ContainsKey("Benefits"),"Nothing else was changed.");
			InsuranceCalls.FuncIsYearlyMaximumKeptOverride=() => true;
			try {
				JsonArray benefits=SaveAndTakeBody(makeEdit())["Benefits"]!.AsArray();
				Assert.AreEqual("Separate Undecided",string.Join(" ",benefits.Select(x => (string?)x!["YearlyMaximum"])));
			}
			finally {
				InsuranceCalls.FuncIsYearlyMaximumKeptOverride=null;
			}
		}

		///<summary>The decision goes with every benefit of the list, also one that nobody touched: the API never has to guess what a client that leaves it out meant.</summary>
		[TestMethod]
		public void PlanSave_AMarkedLimit_SendsItsDecision_KeptOrChanged() {
			Benefit benefit=InsuranceKit.Filled(new Benefit { BenefitNum=20,PlanNum=5,BenefitType=InsBenefitType.Limitations,CodeGroupNum=6,Percent=-1,MonetaryAmt=900,TimePeriod=BenefitTimePeriod.CalendarYear,
				YearlyMaximum=EnumYearlyMaximum.Separate });
			InsuranceCalls.FuncIsYearlyMaximumKeptOverride=() => true;
			try {
				foreach((string what,string expected,Action<Benefit> change) in new (string,string,Action<Benefit>)[] { ("another amount","Separate",x => x.MonetaryAmt=800),("another code group","Separate",x => x.CodeGroupNum=7),
					("another period","Separate",x => x.TimePeriod=BenefitTimePeriod.Lifetime),("decided the other way","Counts",x => x.YearlyMaximum=EnumYearlyMaximum.Counts),
					("not decided any more","Undecided",x => x.YearlyMaximum=EnumYearlyMaximum.Undecided) })
				{
					InsPlanEditRequest request=MakeEdit();
					request.ListBenefits=new List<Benefit> { benefit.Copy() };
					request.ListBenefitsOriginal=new List<Benefit> { benefit.Copy() };
					_kit.Lists.Documents[EDIT]=ToEdit(request);
					change(request.ListBenefits[0]);
					Assert.AreEqual(expected,(string?)SaveAndTakeBody(request)["Benefits"]!.AsArray().Single()!["YearlyMaximum"],what);
				}
			}
			finally {
				InsuranceCalls.FuncIsYearlyMaximumKeptOverride=null;
			}
		}

		///<summary>A marked limit that becomes another kind of row loses its mark in the same save: the API refuses it with yearly_maximum_is_set otherwise, and with not_a_limit when the mark is sent along.</summary>
		[TestMethod]
		public void PlanSave_AMarkedLimitThatBecomesAnotherKindOfRow_IsUndecided() {
			Benefit benefit=InsuranceKit.Filled(new Benefit { BenefitNum=20,PlanNum=5,BenefitType=InsBenefitType.Limitations,CodeGroupNum=6,Percent=-1,MonetaryAmt=900,TimePeriod=BenefitTimePeriod.CalendarYear,
				YearlyMaximum=EnumYearlyMaximum.Separate });
			InsuranceCalls.FuncIsYearlyMaximumKeptOverride=() => true;
			try {
				foreach((string what,Action<Benefit> change) in new (string,Action<Benefit>)[] { ("a deductible",x => x.BenefitType=InsBenefitType.Deductible),("no amount",x => x.MonetaryAmt=-1),
					("a frequency",x => { x.MonetaryAmt=-1; x.QuantityQualifier=BenefitQuantity.Years; x.Quantity=5; }),("the yearly maximum itself",x => x.CodeGroupNum=0),
					("a period that is neither a year nor a life",x => x.TimePeriod=BenefitTimePeriod.NumberInLast12Months) })
				{
					InsPlanEditRequest request=MakeEdit();
					request.ListBenefits=new List<Benefit> { benefit.Copy() };
					request.ListBenefitsOriginal=new List<Benefit> { benefit.Copy() };
					_kit.Lists.Documents[EDIT]=ToEdit(request);
					change(request.ListBenefits[0]);
					JsonNode jsonNodeBenefit=SaveAndTakeBody(request)["Benefits"]!.AsArray().Single()!;
					Assert.AreEqual((20L,"Undecided"),((long)jsonNodeBenefit["BenefitNum"]!,(string?)jsonNodeBenefit["YearlyMaximum"]),what);
				}
			}
			finally {
				InsuranceCalls.FuncIsYearlyMaximumKeptOverride=null;
			}
		}

		///<summary>An answer without the member, from an API that does not keep it yet: undecided, the box is grey and nothing is sent. The table is not asked: this test has no database, so a query would throw.</summary>
		[TestMethod]
		public void AnAnswerWithoutYearlyMaximum_IsUndecided() {
			Benefit benefit=InsuranceKit.Filled(new Benefit { BenefitNum=20,PlanNum=5,BenefitType=InsBenefitType.Limitations,CodeGroupNum=6,Percent=-1,MonetaryAmt=900,TimePeriod=BenefitTimePeriod.CalendarYear });
			JsonObject jsonObject=InsuranceKit.ToJson(benefit);
			Assert.IsFalse(jsonObject.ContainsKey("YearlyMaximum"));
			EnumYearlyMaximum read() => ((Benefit)ApiRowValues.FromRead(ApiRowTables.Get<Benefit>(),jsonObject,"listBenefits")).YearlyMaximum;
			Assert.AreEqual(EnumYearlyMaximum.Undecided,read());
			Assert.IsFalse(InsuranceCalls.IsYearlyMaximumKept(),"The box is grey.");
			Assert.IsFalse(InsPlanEditCalls.ToJson(new List<Benefit> { benefit })[0]!.AsObject().ContainsKey("YearlyMaximum"));
			foreach(EnumYearlyMaximum yearlyMaximum in Enum.GetValues<EnumYearlyMaximum>()) {
				jsonObject["YearlyMaximum"]=yearlyMaximum.ToString();
				Assert.AreEqual(yearlyMaximum,read());
			}
		}

		[TestMethod]
		public void PlanSave_SendsOnlyWhatChanged_InOneRequest_AndTakesOverWhatIsStored() {
			InsPlanEditRequest request=MakeEdit();
			request.Plan.GroupNum="200";
			request.Plan.CarrierNum=0;//a carrier typed is found or made by the API
			request.CarrierTyped=new Carrier { CarrierName="Example Dental",Phone="(555)555-0140" };
			request.Sub!.SubscriberID="B2";
			request.ListBenefits=new List<Benefit> { MakeBenefit(20,70),MakeBenefit(0,50) };
			request.DateBenefitsVerified=new DateTime(2026,12,1);
			request.IsForAll=true;
			JsonObject body=SaveAndTakeBody(request);
			Assert.AreEqual("{\"GroupNum\":\"200\"}",body["Plan"]!.ToJsonString());
			Assert.AreEqual("{\"SubscriberID\":\"B2\"}",body["InsSub"]!.ToJsonString());
			Assert.IsNull(body["PatPlan"],"Unchanged.");
			Assert.AreEqual("Example Dental",(string?)body["Carrier"]!["CarrierName"]);
			Assert.AreEqual((true,"2026-12-01",5L,9L),((bool)body["ForAll"]!,(string?)body["DateBenefitsVerified"],(long)body["PlanNum"]!,(long)body["PatPlanNum"]!));
			JsonArray benefits=body["Benefits"]!.AsArray();
			Assert.AreEqual((2,20L,70,50),(benefits.Count,(long)benefits[0]!["BenefitNum"]!,(int)benefits[0]!["Percent"]!,(int)benefits[1]!["Percent"]!));
			Assert.IsNull(benefits[1]!["BenefitNum"]);
			Assert.IsNull(benefits[0]!["MonetaryAmt"],"None, which the program keeps as -1.");
			Assert.AreEqual((3L,"100"),(request.Plan.CarrierNum,request.Plan.GroupNum),"The plan as the API answered it.");
			request=MakeEdit();
			InsPlanEditResult insPlanEditResult=InsPlanEditCalls.Save(request,x => true);
			Assert.AreEqual((41L,"A synthetic warning."),(insPlanEditResult.BillingType,insPlanEditResult.ListWarnings.Single()));
			string window=System.IO.File.ReadAllText(System.IO.Path.Combine(FrontDeskTests.FindRoot(),"OpenPmsDental","Forms","FormInsPlan.Routed.cs"));
			Assert.IsFalse(window.Contains("SaveBillingTypeOfPlan") || window.Contains("Patients.Update"),"The save gave the patient the plan's billing type: the window saves it no second time.");
			body=JsonNode.Parse(_kit.GetBody())!.AsObject();
			Assert.IsFalse(new[] { "Plan","InsSub","PatPlan","Benefits","SubstitutionLinks" }.Any(x => body.ContainsKey(x)),"Nothing was changed: only the plan's window says it is done.");
		}

		///<summary>A carrier picked and then typed over: the new one takes the fields the window does not show from the one picked, so that goes along.</summary>
		[TestMethod]
		public void PlanSave_ANewCarrier_NamesTheOneShownBefore() {
			InsPlanEditRequest request=MakeEdit();
			request.CarrierTyped=new Carrier { CarrierName="Example Dental",Address="2 Test St" };
			request.CarrierNumShown=30;
			Assert.AreEqual("{\"CarrierNum\":30}",SaveAndTakeBody(request)["Plan"]!.ToJsonString());
			request=MakeEdit();
			request.CarrierTyped=new Carrier { CarrierName="Example Dental",Address="2 Test St" };
			request.CarrierNumShown=3;
			Assert.IsFalse(SaveAndTakeBody(request).ContainsKey("Plan"),"The plan's own.");
		}

		///<summary>"Blank Plan" starts the subscription's own plan over: no carrier was shown, so a new one takes nothing from the old, and the one it had must be named when it
		///is chosen again.</summary>
		[TestMethod]
		public void PlanSave_AfterBlankPlan_SaysSo_AndAlwaysNamesTheCarrier() {
			InsPlanEditRequest request=MakeEdit();
			request.IsBlankPlan=true;
			request.CarrierNumShown=3;
			JsonObject body=SaveAndTakeBody(request);
			Assert.IsTrue((bool)body["IsBlankPlan"]!);
			Assert.AreEqual(3L,(long)body["Plan"]!["CarrierNum"]!,"The stored one, chosen again.");
			request=MakeEdit();
			request.IsBlankPlan=true;
			request.CarrierTyped=new Carrier { CarrierName="Example Dental",Address="2 Test St" };
			body=SaveAndTakeBody(request);
			Assert.AreEqual("Example Dental",(string?)body["Carrier"]!["CarrierName"]);
			Assert.IsFalse(body.ContainsKey("Plan"));
			request=MakeEdit();
			request.IsBlankPlan=true;
			request.CarrierTyped=new Carrier { CarrierName="Example Dental",Address="2 Test St" };
			request.CarrierNumShown=3;
			Assert.AreEqual("{\"CarrierNum\":3}",SaveAndTakeBody(request)["Plan"]!.ToJsonString(),"Picked after Blank Plan, then typed over: the new one is made from it.");
			Assert.IsFalse(SaveAndTakeBody(MakeEdit()).ContainsKey("IsBlankPlan"));
		}

		///<summary>A family that joins a super family has one audit entry for its new coverage, which the operation that made it wrote.</summary>
		[TestMethod]
		public void PlanSave_CoverageLoggedAlready_SaysSo_ForNewCoverageAlone() {
			InsPlanEditRequest request=MakeEdit();
			request.IsNewPatPlan=true;
			Assert.IsFalse(SaveAndTakeBody(request).ContainsKey("CoverageLogged"));
			request=MakeEdit();
			request.IsNewPatPlan=true;
			request.IsCoverageLogged=true;
			Assert.IsTrue((bool)SaveAndTakeBody(request)["CoverageLogged"]!);
			request=MakeEdit();
			request.IsCoverageLogged=true;
			Assert.IsFalse(SaveAndTakeBody(request).ContainsKey("CoverageLogged"));
		}

		[TestMethod]
		public void PlanSave_WithoutTheRightToEditThePlan_SendsNothingOfIt() {
			InsPlanEditRequest request=MakeEdit();
			request.CanEditPlan=false;
			request.PatPlan!.IsPending=true;
			JsonObject body=SaveAndTakeBody(request);
			Assert.AreEqual("{\"IsPending\":true}",body["PatPlan"]!.ToJsonString());
			Assert.IsFalse(new[] { "Plan","Benefits","EmployerName" }.Any(x => body.ContainsKey(x)));
		}

		[TestMethod]
		public void PlanSave_ChangedElsewhere_IsRefused_BeforeAnythingIsSent() {
			InsPlanEditRequest request=MakeEdit();
			request.Plan.GroupNum="200";
			_kit.Lists.Documents[EDIT]["Plan"]!["PlanNote"]="Written elsewhere.";
			Assert.AreEqual(InsPlanEditCalls.TextChanged,Assert.ThrowsExactly<ApiPreconditionFailedException>(() => InsPlanEditCalls.Save(request,x => true)).Message);
			_kit.AssertRequests("GET /insplans/5/Edit?PatPlanNum=9");
			request=MakeEdit();
			request.Plan.GroupNum="200";
			_kit.Lists.Documents[EDIT]["Benefits"]![0]!["Percent"]=60;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => InsPlanEditCalls.Save(request,x => true));
			_kit.AssertRequests("GET /insplans/5/Edit?PatPlanNum=9");
			//Between the read and the save: the API's own 412, in the same words.
			request=MakeEdit();
			request.Plan.GroupNum="200";
			_kit.Lists.ActionBeforeWrite=() => _kit.Lists.Documents[EDIT]["Plan"]!["PlanNote"]="Written elsewhere.";
			Assert.AreEqual(InsPlanEditCalls.TextChanged,Assert.ThrowsExactly<ApiPreconditionFailedException>(() => InsPlanEditCalls.Save(request,x => true)).Message);
			Assert.AreEqual("200",request.Plan.GroupNum,"Still what was typed.");
			Assert.IsFalse(string.Join("\n",_kit.ListLog).Contains("Written elsewhere"),"No value in the log.");
		}

		[TestMethod]
		public void PlanSave_AQuestion_IsAskedOnce_AndNoStopsTheSave() {
			InsPlanEditRequest request=MakeEdit();
			request.Plan.CarrierNum=30;
			_kit.Lists.RefusalNext=InsuranceKit.Question(InsPlanEditCalls.CodeReceivedClaims,"There are received claims. Continue?");
			List<string> listAsked=new List<string>();
			ApiException ex=Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => InsPlanEditCalls.Save(request,x => { listAsked.Add(x.Text); return false; }));
			Assert.AreEqual("There are received claims. Continue?",listAsked.Single());
			Assert.AreEqual("",InsuranceCalls.GetUserText(ex),"The user stopped it: nothing more to say.");
			_kit.Lists.RefusalNext=InsuranceKit.Question(InsPlanEditCalls.CodeReceivedClaims,"There are received claims. Continue?");
			InsPlanEditCalls.Save(request,x => true);
			Assert.AreEqual("Yes",(string?)JsonNode.Parse(_kit.GetBody())!["Answers"]![InsPlanEditCalls.CodeReceivedClaims]);
			//What the window asked itself goes with the first request.
			_kit.TakeRequests();
			request=MakeEdit();
			request.Plan.CarrierNum=30;
			request.Answers[InsPlanEditCalls.CodeBlueBookDeleted]="Yes";
			Assert.AreEqual("{\"blue_book_deleted\":\"Yes\"}",SaveAndTakeBody(request)["Answers"]!.ToJsonString());
		}

		[TestMethod]
		public void PlanSave_ALostAnswer_IsSentAgainWithItsKey() {
			InsPlanEditRequest request=MakeEdit();
			request.Plan.GroupNum="200";
			_kit.Lists.CountAnswersToLose=1;
			try {
				InsPlanEditCalls.Save(request,x => true);
			}
			catch(ApiException) {
				InsPlanEditCalls.Save(request,x => true);//Save pressed again
			}
			List<string> listKeys=_kit.Server.GetRequests().Where(x => x.Method=="POST").Select(x => x.GetHeader("Idempotency-Key")).ToList();
			Assert.AreEqual(2,listKeys.Count);
			Assert.AreEqual(1,listKeys.Distinct().Count(),"One save, however often it was sent.");
		}

		///<summary>"Blank Plan" in the window starts the plan over, without who entered it.</summary>
		[TestMethod]
		public void PlanSave_AfterBlankPlan_ClearsTheFields() {
			InsPlanEditRequest request=MakeEdit();
			request.Plan=InsuranceKit.Filled(new InsPlan { PlanNum=5 });
			JsonObject plan=SaveAndTakeBody(request)["Plan"]!.AsObject();
			Assert.AreEqual(("",""),((string?)plan["GroupName"],(string?)plan["GroupNum"]));
			Assert.IsTrue(plan.ContainsKey("FeeSched") && plan["FeeSched"]==null);
			Assert.IsFalse(plan.ContainsKey("SecUserNumEntry"));
		}

		[TestMethod]
		public void AddInsurance_AndItsCancel() {
			JsonObject edit=ToEdit(MakeEdit());
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.AddPatientInsurance,edit.ToJsonString());
			InsuranceAdded insuranceAdded=InsPlanEditCalls.Add(new object(),10,10,0);
			Assert.AreEqual((5L,7L,9L),(insuranceAdded.InsPlan.PlanNum,insuranceAdded.InsSub.InsSubNum,insuranceAdded.PatPlan.PatPlanNum));
			Assert.AreEqual("{\"PatNum\":10,\"Subscriber\":10}",InsuranceKit.Sorted(listBodies[0]));
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.CancelNewInsPlanEdit);
			InsPlanEditCalls.CancelNew(9,isNewPlan:true);
			Assert.AreEqual("{\"IsNewPlan\":true}",_kit.GetBody());
			_kit.AssertRequests("POST /patplans/9/CancelNew");
			_kit.Lists.RefusalNext=InsuranceKit.Refused(409,"in_use","A claim was made with this insurance.");
			ApplicationException ex=Assert.Throws<ApplicationException>(() => InsPlanEditCalls.CancelNew(9,isNewPlan:true));
			InsuranceKit.AssertSays("A claim was made with this insurance.",ex);
			_kit.TakeRequests();
			_kit.Lists.RefusalNext=InsuranceKit.NotThere();
			InsPlanEditCalls.CancelNew(9,isNewPlan:true);//Somebody else has deleted it: no "Not found" for staff.
			_kit.AssertRequests("POST /patplans/9/CancelNew");
		}

		///<summary>The guarantor's plan is deleted while a family member gets it.</summary>
		[TestMethod]
		public void AddInsurance_OfASubscriptionThatIsGone_IsSaidInTheProgramsWords() {
			_kit.Serve(ApiOperations.AddPatientInsurance);
			_kit.Lists.RefusalNext=InsuranceKit.NotThere("InsSubNum");
			ApiException ex=Assert.Throws<ApiException>(() => InsPlanEditCalls.Add(new object(),10,11,7));
			string text=InsuranceCalls.GetUserText(ex);
			StringAssert.Contains(text,"This plan was removed by another user and no longer exists.");
			Assert.IsFalse(text.Contains("not there"),text);
			_kit.Lists.RefusalNext=InsuranceKit.NotThere("PatNum");
			ex=Assert.Throws<ApiException>(() => InsPlanEditCalls.Add(new object(),10,11,7));
			Assert.IsFalse(InsuranceCalls.GetUserText(ex).Contains("This plan was removed"),"Another field's refusal keeps its own words.");
		}
		#endregion Edit Insurance Plan

		///<summary>Staff read the program's own refusals, which name what is in the way: the program checks before it sends anything.</summary>
		[TestMethod]
		public void ProgramsOwnChecks_ComeBeforeTheRequest() {
			InsuranceCalls.IsCheckFirstSkipped=false;
			foreach((string what,Action action) in new (string,Action)[] { ("carrier",() => Carriers.Delete(InsuranceKit.Filled(new Carrier { CarrierNum=3 }))),
				("fee",() => Fees.Insert(new Fee { FeeSched=4,CodeNum=1,Amount=10 })),("subscription",() => InsSubs.DeleteAndUpdateAppts(7)),
				("plan",() => InsPlans.DeleteAndUpdateAppts(InsuranceKit.Filled(new InsPlan { PlanNum=5 }))),("subscribers",() => InsSubs.MoveSubscribers(5,6)) })
			{
				InsuranceKit.AssertTouchesTheDatabase(action,what);
				Assert.AreEqual(0,_kit.TakeRequests().Count,what+": sent before it was checked.");
			}
			ApplicationException ex=Assert.Throws<ApplicationException>(() => CovSpans.Insert(new CovSpan { CovCatNum=2,FromCode="D2",ToCode="D1" }));
			StringAssert.StartsWith(ex.Message,"From Code must be less than To Code.");
			_kit.AssertRequests();
		}
	}
}
