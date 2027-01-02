// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, sections 3.3 to 3.7 and S4 to S12): coverage, subscriptions, carriers and the tools for many plans once insurance setup
// is routed, against the fake API: the request, the rows afterwards, a refusal. Fictional patients and carriers only.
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

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsurancePlanToolsTests {
		private InsuranceKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new InsuranceKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			PlanTools.FuncIsNewSubscriptionsOverride=null;
			_kit.Dispose();
		}

		[TestMethod]
		public void Coverage_IsDropped_AndItsFieldsSaved() {
			PatPlan patPlan=_kit.Add(new PatPlan { PatNum=10,Ordinal=1,InsSubNum=7 });
			patPlan.OrthoAutoNextClaimDate=new DateTime(2027,1,1);
			PatPlans.Update(patPlan);
			Assert.AreEqual("{\"OrthoAutoNextClaimDate\":\"2027-01-01\"}",_kit.GetBody());
			patPlan.Ordinal=2;//two coverages at one position: this one gives way
			PatPlans.Update(patPlan);
			Assert.AreEqual("{\"Ordinal\":2}",_kit.GetBody(),"What a change of anything else would do, estimates and edit log, the API leaves out for these two alone.");
			_kit.TakeRequests();
			patPlan.OrthoAutoNextClaimDate=new DateTime(2027,2,1);
			PatPlans.Update(patPlan);
			string path="/patplans/"+patPlan.PatPlanNum;
			_kit.AssertRequests("GET "+path,"PUT "+path);
			PatPlans.Delete(patPlan.PatPlanNum);
			_kit.AssertRequests("GET "+path,"DELETE "+path);
			Assert.IsNull(_kit.Get<PatPlan>(patPlan.PatPlanNum));
			PatPlans.Delete(patPlan.PatPlanNum);//gone already: nothing to do
			_kit.AssertRequests("GET "+path);
		}

		[TestMethod]
		public void SubscriptionInUse_IsRefusedAsBefore_AndStays() {
			InsSub insSub=_kit.Add(new InsSub { PlanNum=5,Subscriber=10 });
			_kit.Rows.DictInUse[insSub.InsSubNum]=new JsonArray(new JsonObject { ["kind"]="Claim",["num"]=81,["text"]="claim 81" });
			Assert.Throws<ApplicationException>(() => InsSubs.DeleteAndUpdateAppts(insSub.InsSubNum));
			Assert.IsNotNull(_kit.Get<InsSub>(insSub.InsSubNum));
			_kit.Rows.DictInUse.Clear();
			InsSubs.DeleteAndUpdateAppts(insSub.InsSubNum);
			Assert.IsNull(_kit.Get<InsSub>(insSub.InsSubNum));
			InsPlan insPlan=_kit.Add(new InsPlan { CarrierNum=3 });
			InsPlans.DeleteAndUpdateAppts(insPlan);
			Assert.IsNull(_kit.Get<InsPlan>(insPlan.PlanNum));
		}

		///<summary>The entry of the audit trail is on the patient whose window it was, and on none from the list of plans.</summary>
		[TestMethod]
		public void DeletedPlanOrSubscription_SaysWhoseWindowItWas() {
			InsSub insSub=_kit.Add(new InsSub { PlanNum=5,Subscriber=10 });
			InsSubs.DeleteAndUpdateAppts(insSub.InsSubNum,11);
			Assert.AreEqual("DELETE /inssubs/"+insSub.InsSubNum+"?PatNum=11",_kit.TakeRequests().Last());
			InsPlan insPlan=_kit.Add(new InsPlan { CarrierNum=3 });
			InsPlans.DeleteAndUpdateAppts(insPlan,11);
			Assert.AreEqual("DELETE /insplans/"+insPlan.PlanNum+"?PatNum=11",_kit.TakeRequests().Last());
			insPlan=_kit.Add(new InsPlan { CarrierNum=3 });
			InsPlans.DeleteAndUpdateAppts(insPlan);
			Assert.AreEqual("DELETE /insplans/"+insPlan.PlanNum+"?PatNum=0",_kit.TakeRequests().Last());
		}

		///<summary>Done while the program reads: with the API away the read goes on, and it is done at the next.</summary>
		[TestMethod]
		public void Repair_IsQuiet_WhenTheApiRefuses() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.RepairInsSubPlan,"{\"Result\":\"Deleted\"}");
			CoverageCalls.Repair(7);
			_kit.AssertRequests("POST /inssubs/7/RepairPlan");
			_kit.Lists.RefusalNext=InsuranceKit.Refused(403,"forbidden","");
			CoverageCalls.Repair(7);
			Assert.AreEqual(1,listBodies.Count);
		}

		[TestMethod]
		public void Clone_AndSuperFamily_ByTheirOperations() {
			_kit.Serve(ApiOperations.CopyCoverageToClone,"{\"Changed\":true,\"Lines\":[\"Coverage added\",\"Coverage dropped\"]}");
			PatientClonePatPlanChanges patientClonePatPlanChanges=CoverageCalls.CopyToClone(10,11);
			Assert.AreEqual((true,"Coverage added\r\nCoverage dropped\r\n"),(patientClonePatPlanChanges.PatPlansChanged,patientClonePatPlanChanges.StrDataUpdated));
			Assert.AreEqual("{\"PatNum\":10,\"PatNumClone\":11}",_kit.GetBody());
			_kit.Serve(ApiOperations.AddSuperFamilyInsurance,"{\"PatNumsNeedingID\":[12],\"Added\":[{\"PatNum\":11,\"PatPlanNum\":31},{\"PatNum\":12,\"PatPlanNum\":32}]}");
			CollectionAssert.AreEqual(new[] { 32L },CoverageCalls.AddSuperFamilyInsurance(10));
			Assert.AreEqual("{\"Guarantor\":10}",_kit.GetBody());
		}

		[TestMethod]
		public void Cover_ANewPlan_OrOneThatIsThere() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.CoverPatients,"{\"CarrierNum\":3,\"InsSubNum\":7,\"IsCarrierCreated\":false,\"IsInsSubCreated\":true,\"IsPlanCreated\":true,"
				+"\"PatPlanNums\":[31],\"PlanNum\":5}");
			CoverRequest coverRequest=new CoverRequest { Source=CoverageCalls.SourceAddFamily,CarrierName="Example Dental",GroupNum="100",Subscriber=10,SubscriberID="A1",
				ListPatients=new List<CoverPatient> { new CoverPatient { PatNum=10,Relationship="Self",Ordinal=1 } } };
			Assert.AreEqual(5,CoverageCalls.Cover(coverRequest,coverRequest).PlanNum);
			Assert.AreEqual(("Example Dental","100","AddFamily"),((string?)listBodies[0]["NewPlan"]!["CarrierName"],(string?)listBodies[0]["NewPlan"]!["GroupNum"],(string?)listBodies[0]["Source"]));
			Assert.IsNull(listBodies[0]["PlanNum"]);
			coverRequest=new CoverRequest { PlanNum=5,InsSubNum=7,Subscriber=10,ListPatients=coverRequest.ListPatients };
			CoverageCalls.Cover(coverRequest,coverRequest);
			Assert.AreEqual((5L,7L,"Sheet"),((long)listBodies[1]["PlanNum"]!,(long)listBodies[1]["InsSubNum"]!,(string?)listBodies[1]["Source"]));
			Assert.IsNull(listBodies[1]["NewPlan"]);
		}

		[TestMethod]
		public void Carrier_IsAddedChangedAndDeleted() {
			Carrier carrier=InsuranceKit.Filled(new Carrier { CarrierName="Example Dental",Phone="(555)555-0140" });
			Assert.AreEqual(Carriers.Insert(carrier),carrier.CarrierNum);
			Assert.AreNotEqual(0,carrier.CarrierNum);
			Carrier carrierOld=carrier.Copy();
			carrier.City="Sampletown";
			Carriers.Update(carrier,carrierOld);
			Assert.AreEqual("{\"City\":\"Sampletown\"}",_kit.GetBody());
			_kit.Rows.ChangeElsewhere(ApiRowTables.Get<Carrier>(),carrier.CarrierNum,"City","Othertown");
			carrierOld=carrier.Copy();
			carrier.City="Newtown";
			Assert.Throws<ApplicationException>(() => Carriers.Update(carrier,carrierOld),"Changed elsewhere.");
			_kit.Rows.DictInUse[carrier.CarrierNum]=new JsonArray(new JsonObject { ["kind"]="InsPlan",["num"]=5,["text"]="plan 5" });
			Assert.Throws<ApplicationException>(() => Carriers.Delete(carrier));
			_kit.Rows.DictInUse.Clear();
			Carriers.Delete(carrier);
			Assert.IsNull(_kit.Get<Carrier>(carrier.CarrierNum));
		}

		[TestMethod]
		public void Carrier_IsFoundOrMade_AndCarriersAreCombined() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.FindOrCreateCarrier,InsuranceKit.ToJson(new Carrier { CarrierNum=33,CarrierName="Example Dental" }).ToJsonString());
			Assert.AreEqual(33,Carriers.GetIdentical(new Carrier { CarrierName="Example Dental" },new Carrier { CarrierNum=3 }).CarrierNum);
			Assert.AreEqual((true,3L,"Example Dental"),((bool)listBodies[0]["Create"]!,(long)listBodies[0]["FromCarrierNum"]!,(string?)listBodies[0]["CarrierName"]));
			//A carrier the API kept is told with its reason
			_kit.Serve(ApiOperations.CombineCarriers,"{\"CarrierNum\":3,\"DeletedCarrierNums\":[4],\"PlansMoved\":2,\"Refused\":[{\"CarrierNum\":5,\"Code\":\"in_use\",\"Reason\":\"Its claim history is in use.\"}]}");
			Action<string>? actionWas=ClaimsOutsideRouted.ActionShowProgram;
			List<string> listShown=new List<string>();
			ClaimsOutsideRouted.ActionShowProgram=listShown.Add;
			try {
				Carriers.Combine(new List<long> { 3,4,5 },3);
			}
			finally {
				ClaimsOutsideRouted.ActionShowProgram=actionWas;
			}
			Assert.AreEqual("{\"CarrierNums\":[4,5]}",_kit.GetBody());
			Assert.AreEqual("Its claim history is in use.",listShown.Single());
			foreach(string field in new[] { "","CarrierNums" }) {
				_kit.Lists.RefusalNext=InsuranceKit.NotThere(field);
				InsuranceKit.AssertGone("carriers",Assert.Throws<ApplicationException>(() => Carriers.Combine(new List<long> { 3,4 },3)));
			}
		}

		[TestMethod]
		public void PlanTools_SendTheirPlans_AndSayHowMany() {
			_kit.Serve(ApiOperations.ChangeInsPlansFeeSched,"{\"Count\":2}");
			Assert.AreEqual(2,InsPlans.ChangeFeeScheds(new List<long> { 5,6 },4,FeeScheduleType.OutNetwork,disableBlueBook:true,enableBlueBook:false));
			Assert.AreEqual("{\"FeeSchedNum\":4,\"FeeSchedType\":\"OutNetwork\",\"IsBlueBookEnabled\":false,\"PlanNums\":[5,6]}",InsuranceKit.Sorted(_kit.GetBody()));
			_kit.Serve(ApiOperations.ChangeInsPlansPlanType,"{\"Count\":1}");
			Assert.AreEqual(1,InsPlans.ChangeInsPlanTypes(new List<long> { 5 },"p",false));
			_kit.Serve(ApiOperations.SetAllInsPlans,"{\"Count\":9}");
			Assert.AreEqual(9,InsPlans.SetAllPlansToShowUCR());
			Assert.AreEqual("{\"ClaimsUseUCR\":true}",_kit.GetBody());
			DatabaseMaintenances.UpdateInsurancePlanType("Category");
			Assert.AreEqual("{\"PlanType\":\"\"}",_kit.GetBody());
			_kit.Serve(ApiOperations.SetAllInsSubsAssignBen,"{\"Count\":4}");
			Assert.AreEqual(4,InsSubs.SetAllSubsAssignBen(true));
			_kit.Lists.RefusalNext=InsuranceKit.Refused(422,"validation_failed","This fee schedule is hidden.");
			ApplicationException ex=Assert.Throws<ApplicationException>(() => InsPlans.ChangeFeeScheds(new List<long> { 5 },4,FeeScheduleType.Normal,false,false));
			InsuranceKit.AssertSays("This fee schedule is hidden.",ex);
		}

		[TestMethod]
		public void Merge_SaysWhichPlansStayed_AndAStopIsNoSuccess() {
			_kit.Serve(ApiOperations.MergeInsPlans,"{\"PlanNum\":5,\"MergedPlanNums\":[6],\"Refused\":[{\"PlanNum\":7,\"Reason\":\"Plan 7 changed.\"}]}");
			List<InsPlan> listInsPlans=new[] { 5,6,7 }.Select(x => new InsPlan { PlanNum=x }).ToList();
			InsPlanMergeResult insPlanMergeResult=InsPlans.Merge(new List<InsPlan> { listInsPlans[2],listInsPlans[0],listInsPlans[1] },listInsPlans[0]);
			Assert.AreEqual("[7,6]",JsonNode.Parse(_kit.GetBody())!["PlanNums"]!.ToJsonString(),"As they were selected: the audit trail names them so.");
			insPlanMergeResult=InsPlans.Merge(listInsPlans,listInsPlans[0]);
			Assert.AreEqual("{\"PlanNums\":[6,7],\"Answers\":{\"blue_book_rows_deleted\":\"Yes\"}}",_kit.GetBody());
			Assert.AreEqual((6L,"Plan 7 changed."),(insPlanMergeResult.ListPlanNumsMerged.Single(),insPlanMergeResult.ListErrors.Single()));
			_kit.Lists.RefusalNext=InsuranceKit.Refused(409,"conflict","Another merge is running.");
			insPlanMergeResult=InsPlans.Merge(listInsPlans,listInsPlans[0]);
			InsuranceKit.AssertSays("Another merge is running.",insPlanMergeResult.ExceptionStopped);
			foreach(string field in new[] { "","PlanNums" }) {
				_kit.Lists.RefusalNext=InsuranceKit.NotThere(field);
				InsuranceKit.AssertGone("plans",InsPlans.Merge(listInsPlans,listInsPlans[0]).ExceptionStopped);
			}
		}

		[TestMethod]
		public void MoveSubscribers_IsFollowedToItsEnd() {
			PlanTools.FuncIsNewSubscriptionsOverride=() => true;
			string Run(string state,int moved,string message="") => "{\"Done\":"+moved+",\"Message\":\""+message+"\",\"RunNum\":61,\"State\":\""+state+"\",\"SubscribersMoved\":"+moved+",\"Total\":3}";
			_kit.Serve(ApiOperations.MoveInsPlanSubscribers,Run("Running",0));
			_kit.Lists.Documents["/insplans/MoveRuns/61"]=JsonNode.Parse(Run("Done",3))!.AsObject();
			Assert.AreEqual(3,InsSubs.MoveSubscribers(5,6));
			Assert.AreEqual("{\"IntoPlanNum\":6}",_kit.GetBody());
			_kit.AssertRequests("POST /insplans/5/MoveSubscribers","GET /insplans/MoveRuns/61");
			_kit.Lists.Documents["/insplans/MoveRuns/61"]=JsonNode.Parse(Run("Failed",1,"Stopped after one."))!.AsObject();
			ApplicationException ex=Assert.Throws<ApplicationException>(() => InsSubs.MoveSubscribers(5,6));
			Assert.AreEqual("Stopped after one.",InsuranceCalls.GetUserText(ex));
		}

		///<summary>Server 1.0.0 gives somebody who had the other plan before the old subscription back, with the day on which it ended. Such a server is asked for nothing.</summary>
		[TestMethod]
		public void MoveSubscribers_OnlyWhereEverybodyGetsANewSubscription() {
			_kit.Serve(ApiOperations.MoveInsPlanSubscribers);
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			SystemPart systemPart=new SystemPart { Name="insurance",Enabled=true };
			systemCapabilities.Parts.Add(systemPart);
			SystemPartResourcesItem systemPartResourcesItem=new SystemPartResourcesItem { Path="/insplans/{PlanNum}/MoveSubscribers",Operations=new List<string>(),Features=new List<string>() };
			systemPart.Resources.Add(systemPartResourcesItem);
			StringAssert.StartsWith(PlanTools.GetProblemOfMove(null),"This version of the OpenPMS API can give a subscriber an old coverage back that has ended.");
			Assert.AreNotEqual("",PlanTools.GetProblemOfMove(systemCapabilities));
			systemPartResourcesItem.Features.Add("NewSubscriptions");
			Assert.AreEqual("",PlanTools.GetProblemOfMove(systemCapabilities));
			PlanTools.FuncIsNewSubscriptionsOverride=() => false;
			_kit.TakeRequests();
			StringAssert.Contains(Assert.Throws<ApplicationException>(() => InsSubs.MoveSubscribers(5,6)).Message,"Nothing was moved.");
			_kit.AssertRequests();
		}
	}
}
