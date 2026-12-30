// Somebody else changes a record while a window shows it (docs/port-notes/LOST-CHANGES.md): the save sends what the window changed and nothing else, so their change stays; when both changed the same, nothing is
// saved before the user has seen it. And the window's own saves, one after the other, are never taken for somebody else's. Against the fake API, without a database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ChangedElsewhereTests {
		private const long RECALL=901;
		private const long STATEMENT=902;

		[TestCleanup]
		public void TestCleanup() {
			ChangedElsewhereL.FuncAskOverride=null;
			ApiRecalls.FuncGetSessionOverride=null;
			ApiStatements.FuncGetSessionOverride=null;
		}

		private static void AssertConflict(Action action,params string[] arrayNames) {
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(action);
			CollectionAssert.AreEqual(arrayNames,ex.Stored.Select(x => x.Key).ToList());
		}

		#region Recall
		///<summary>The rows of the kit, with recalls and statements routed as well.</summary>
		private static ClinicalKit MakeKit(ApiArea apiArea) {
			ClinicalKit kit=new ClinicalKit();
			ApiRecalls.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
			ApiStatements.FuncGetSessionOverride=ApiRows.FuncGetSessionOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==apiArea;
			return kit;
		}

		///<summary>An update that changes the fields sent.</summary>
		private static List<JsonObject> ServeUpdate(FakeSetupListsApi api,ApiOperation apiOperation,string path) {
			List<JsonObject> listBodies=new List<JsonObject>();
			api.Serve(apiOperation,call => {
				listBodies.Add(call.Body.DeepClone().AsObject());
				JsonObject jsonObject=api.Documents[path].DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in call.Body.Where(x => x.Key!="IsSinceBalZero")) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				if(call.Body.ContainsKey("IsSinceBalZero")) {
					jsonObject["DateRangeFrom"]="2026-10-05";
				}
				api.Documents[path]=jsonObject;
				return jsonObject.DeepClone();
			},call => path);
			return listBodies;
		}

		private static string SortedJson(JsonObject jsonObject) {
			return new JsonObject(jsonObject.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => new KeyValuePair<string,JsonNode?>(x.Key,x.Value?.DeepClone()))).ToJsonString();
		}

		private static JsonObject MakeRecall() {
			return new JsonObject { ["RecallNum"]=RECALL,["PatNum"]=5,["RecallTypeNum"]=1,["DateDue"]="2027-01-15",["DateDueCalc"]="2027-01-15",["RecallInterval"]=new JsonObject { ["Years"]=0,["Months"]=6,["Weeks"]=0,["Days"]=1 },
				["RecallStatus"]=null,["Note"]="Line one\nline two",["IsDisabled"]=false,["DisableUntilBalance"]=0,["DisableUntilDate"]=null,["Priority"]="Normal",["TimePatternOverride"]="" };
		}

		private static B.Recall ReadRecall(ClinicalKit kit) {
			return ApiRecalls.ToDb(System.Text.Json.JsonSerializer.Deserialize<Recall>(kit.Api.Documents["/recalls/"+RECALL].ToJsonString(),ApiJson.Options)!);
		}

		[TestMethod]
		public void Recall_OnlyWhatChangedIsSaved_AndTheSameChangedElsewhereIsAskedAbout() {
			using ClinicalKit kit=MakeKit(ApiArea.Recalls);
			string path="/recalls/"+RECALL;
			kit.Api.Documents[path]=MakeRecall();
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiOperations.UpdateRecall,path);
			B.Recall recallOld=ReadRecall(kit);
			B.Recall recall=recallOld.Copy();
			recall.Note="Line one\r\nline two";//as a text box writes it back
			Assert.IsFalse(B.Recalls.Update(recall,recallOld),"Nothing was changed.");
			Assert.AreEqual(0,kit.TakeRequests().Count);
			//The server's nightly work, and somebody at the desk
			kit.Api.Documents[path]["DateDue"]="2027-02-01";
			kit.Api.Documents[path]["RecallStatus"]=42;
			recall.Note="Prefers mornings";
			Assert.IsTrue(B.Recalls.Update(recall,recallOld));
			Assert.AreEqual("{\"Note\":\"Prefers mornings\"}",listBodies.Single().ToJsonString());
			Assert.AreEqual((new DateTime(2027,2,1),42L),(ReadRecall(kit).DateDue,ReadRecall(kit).RecallStatus),"Theirs stay.");
			//The window saves again: its own note is no change of somebody else's
			recall.Note="Prefers late mornings";
			recall.RecallInterval.Months=7;
			Assert.IsTrue(B.Recalls.Update(recall,recallOld));
			Assert.AreEqual("{\"Note\":\"Prefers late mornings\",\"RecallInterval\":{\"Days\":1,\"Months\":7,\"Weeks\":0,\"Years\":0}}",SortedJson(listBodies.Last()));
			//Both change the note
			kit.Api.Documents[path]["Note"]="Moved away";
			recall.Note="Call in May";
			kit.Api.Documents[path]["DateDue"]="2027-02-02";
			recall.DateDue=DateTime.MinValue;
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => B.Recalls.Update(recall,recallOld));
			Assert.AreEqual("DateDue,Note",string.Join(",",ex.Stored.Select(x => x.Key).OrderBy(x => x,StringComparer.Ordinal)));
			Assert.AreEqual(2,listBodies.Count,"Nothing is sent.");
			//Somebody entered the same: nothing to ask
			kit.Api.Documents[path]["Note"]="Call in May";
			kit.Api.Documents[path]["DateDue"]=null;
			Assert.IsTrue(B.Recalls.Update(recall,recallOld));
			Assert.AreEqual(2,listBodies.Count);
		}

		///<summary>Changed between the read and the save: read again, and when it was another field, saved.</summary>
		[TestMethod]
		public void Recall_ChangedBetweenTheReadAndTheSave() {
			using ClinicalKit kit=MakeKit(ApiArea.Recalls);
			string path="/recalls/"+RECALL;
			kit.Api.Documents[path]=MakeRecall();
			ServeUpdate(kit.Api,ApiOperations.UpdateRecall,path);
			B.Recall recallOld=ReadRecall(kit);
			B.Recall recall=recallOld.Copy();
			recall.Note="Prefers mornings";
			kit.Api.ActionBeforeWrite=() => kit.Api.Documents[path]["RecallStatus"]=42;
			Assert.IsTrue(B.Recalls.Update(recall,recallOld));
			CollectionAssert.AreEqual(new[] { "GET "+path,"PUT "+path,"GET "+path,"PUT "+path },kit.TakeRequests());
			Assert.AreEqual((42L,"Prefers mornings"),(ReadRecall(kit).RecallStatus,ReadRecall(kit).Note));
			recall.Note="Another";
			kit.Api.ActionBeforeWrite=() => kit.Api.Documents[path]["Note"]="Theirs";
			AssertConflict(() => B.Recalls.Update(recall,recallOld),"Note");
		}
		#endregion Recall

		#region The question
		[TestMethod]
		public void TheQuestion_ShowsWhatIsStored_YesSavesOverIt_NoSavesNothing() {
			using ClinicalKit kit=MakeKit(ApiArea.Recalls);
			string path="/recalls/"+RECALL;
			kit.Api.Documents[path]=MakeRecall();
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiOperations.UpdateRecall,path);
			B.Recall recallOld=ReadRecall(kit);
			B.Recall recall=recallOld.Copy();
			recall.Note="Mine";
			recall.DateDue=new DateTime(2027,3,1);
			recall.RecallStatus=7;
			kit.Api.Documents[path]["Note"]="Theirs";
			kit.Api.Documents[path]["DateDue"]="2027-02-01";
			kit.Api.Documents[path]["RecallStatus"]=42;
			List<string> listAsked=new List<string>();
			bool isYes=false;
			ChangedElsewhereL.FuncAskOverride=text => {
				listAsked.Add(text);
				return isYes;
			};
			bool Save() => ChangedElsewhereL.TrySave(null,() => B.Recalls.Update(recall,recallOld),(name,value) => name=="RecallStatus" ? "Left message" : null);
			Assert.IsFalse(Save());
			StringAssert.Contains(listAsked.Single(),"Due date: "+new DateTime(2027,2,1).ToShortDateString()+"\r\n");
			StringAssert.Contains(listAsked[0],"Status: Left message\r\n");
			StringAssert.Contains(listAsked[0],"Note: Theirs\r\n");
			Assert.AreEqual(0,listBodies.Count);
			Assert.AreEqual("Mine",recall.Note,"What was typed is still there.");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => ChangedElsewhereL.Save(null,() => B.Recalls.Update(recall,recallOld)));
			isYes=true;
			listAsked.Clear();
			Assert.IsTrue(Save());
			Assert.AreEqual(1,listAsked.Count);
			Assert.AreEqual(("Mine",7L,new DateTime(2027,3,1)),(ReadRecall(kit).Note,ReadRecall(kit).RecallStatus,ReadRecall(kit).DateDue));
			Assert.IsFalse(string.Join("\n",kit.ListLog).Contains("Theirs"),"No value goes into the log.");
		}

		///<summary>The question about one field, as the user reads it.</summary>
		private static string Ask(string name,JsonNode? stored,Func<string,JsonNode?,string?>? funcGetText=null) {
			string asked="";
			ChangedElsewhereL.FuncAskOverride=text => {
				asked=text;
				return false;
			};
			Assert.IsFalse(ChangedElsewhereL.TrySave(null,() => throw new ApiFieldsChangedException(ApiOperations.UpdateRecall,"test",new[] { KeyValuePair.Create(name,stored) },() => { }),funcGetText));
			return asked;
		}

		///<summary>An amount of money is what the user needs to answer. Every double column of these tables is one; the number of a record is not.</summary>
		[TestMethod]
		public void TheQuestion_ShowsAmountsOfMoney_AndNoNumbersOfRecords() {
			System.Globalization.CultureInfo cultureInfo=System.Globalization.CultureInfo.CurrentCulture;
			try {
				System.Globalization.CultureInfo.CurrentCulture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
				List<string> listAmounts=new[] { typeof(B.PatPlan),typeof(B.Recall),typeof(B.Statement),typeof(B.Reactivation),typeof(B.FeeSchedGroup),typeof(B.TreatPlan) }.SelectMany(x => x.GetFields())
					.Where(x => x.FieldType==typeof(double)).Select(x => x.Name).ToList();
				Assert.AreEqual("BalTotal,DisableUntilBalance,InsEst,OrthoAutoFeeBilledOverride",string.Join(",",listAmounts.OrderBy(x => x,StringComparer.Ordinal)));
				foreach(string name in listAmounts) {
					StringAssert.Contains(Ask(name,JsonNode.Parse("1234.5")),": $1,234.50\r\n",name);
				}
				StringAssert.Contains(Ask("OrthoAutoFeeBilledOverride",JsonValue.Create(125m)),"\r\nFee: $125.00\r\n");
				StringAssert.Contains(Ask("OrthoAutoFeeBilledOverride",JsonNode.Parse("0")),"\r\nFee: $0.00\r\n");
				StringAssert.Contains(Ask("DisableUntilBalance",JsonNode.Parse("0")),"\r\nDisable until balance: (none)\r\n");
				string asked=Ask("FeeSchedNum",JsonNode.Parse("4711"));
				StringAssert.Contains(asked,"\r\nFee schedule\r\n");
				Assert.IsFalse(asked.Contains("4711"));
				//Auto Ortho: -1 stands for the plan's own fee
				string AskFee(string json) => Ask("OrthoAutoFeeBilledOverride",JsonNode.Parse(json),(name,value) => ChangedElsewhereL.GetTextOfOrthoFee(name,value,150));
				StringAssert.Contains(AskFee("-1"),"\r\nFee: Use Default Fee ($150.00)\r\n");
				StringAssert.Contains(AskFee("99"),"\r\nFee: $99.00\r\n");
			}
			finally {
				System.Globalization.CultureInfo.CurrentCulture=cultureInfo;
			}
		}
		#endregion The question

		#region Statement
		private static JsonObject MakeStatement() {
			return new JsonObject { ["StatementNum"]=STATEMENT,["PatNum"]=5,["SuperFamily"]=0,["DateSent"]="2026-12-01",["DateRangeFrom"]="2026-11-01",["DateRangeTo"]=null,["Note"]="Thank you",["NoteBold"]="",
				["Mode_"]="Mail",["HidePayment"]=false,["SinglePatient"]=false,["Intermingled"]=true,["IsSent"]=false,["DocNum"]=0,["IsReceipt"]=false,["IsInvoice"]=false,["IsInvoiceCopy"]=false,["EmailSubject"]="",
				["EmailBody"]="",["StatementType"]="NotSet",["SmsSendStatus"]="DoNotSend",["LimitedCustomFamily"]="None",["ShowTransSinceBalZero"]=false,["IsServiceDateView"]=false,["BalTotal"]=10,["InsEst"]=0,
				["IsBalValid"]=true };
		}

		[TestMethod]
		public void Statement_SentMeanwhile_StaysSent() {
			using ClinicalKit kit=MakeKit(ApiArea.Statements);
			string path="/statements/"+STATEMENT;
			kit.Api.Documents[path]=MakeStatement();
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiOperations.UpdateStatement,path);
			B.Statement statementOld=ApiStatements.Get(STATEMENT);
			B.Statement statement=SetupListsL.Copy(statementOld);
			kit.Api.Documents[path]["IsSent"]=true;//the billing run
			kit.Api.Documents[path]["DateSent"]="2026-12-30";
			statement.Note="Second notice";
			statement.DateRangeTo=new DateTime(2200,1,1);//the window's way to say: no last day
			Assert.IsTrue(B.Statements.Update(statement,statementOld));
			Assert.AreEqual("{\"Note\":\"Second notice\"}",listBodies.Single().ToJsonString());
			Assert.AreEqual((true,new DateTime(2026,12,30)),(ApiStatements.Get(STATEMENT).IsSent,ApiStatements.Get(STATEMENT).DateSent));
			//The last day is entered, where none was: whatever stands for none is no change of somebody else's
			statement.DateRangeTo=new DateTime(2026,12,31);
			Assert.IsTrue(B.Statements.Update(statement,statementOld));
			Assert.AreEqual("{\"DateRangeTo\":\"2026-12-31\"}",listBodies.Last().ToJsonString());
			kit.Api.Documents[path]["Note"]="Theirs";
			statement.Note="Third notice";
			AssertConflict(() => B.Statements.Update(statement,statementOld),"Note");
		}

		///<summary>"Since the balance was zero": the first day is the API's to work out, at every save, and is never taken for a change.</summary>
		[TestMethod]
		public void Statement_SinceBalZero_IsWorkedOutAgain_AndIsNoConflict() {
			using ClinicalKit kit=MakeKit(ApiArea.Statements);
			string path="/statements/"+STATEMENT;
			kit.Api.Documents[path]=MakeStatement();
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiOperations.UpdateStatement,path);
			B.Statement statementOld=ApiStatements.Get(STATEMENT);
			B.Statement statement=SetupListsL.Copy(statementOld);
			statement.ShowTransSinceBalZero=true;
			statement.DateRangeFrom=new DateTime(2026,9,9);
			Assert.IsTrue(ApiStatements.Update(statement,statementOld,isSinceBalZero:true));
			Assert.AreEqual("{\"IsSinceBalZero\":true,\"ShowTransSinceBalZero\":true}",SortedJson(listBodies.Last()));
			Assert.AreEqual((new DateTime(2026,10,5),new DateTime(2026,10,5)),(statement.DateRangeFrom,statementOld.DateRangeFrom));
			kit.Api.Documents[path]["DateRangeFrom"]="2026-08-08";//another computer worked it out as well
			Assert.IsTrue(ApiStatements.Update(statement,statementOld,isSinceBalZero:true));
			Assert.AreEqual("{\"IsSinceBalZero\":true}",listBodies.Last().ToJsonString());
			statement.ShowTransSinceBalZero=false;
			statement.DateRangeFrom=new DateTime(2026,7,7);
			Assert.IsTrue(ApiStatements.Update(statement,statementOld));
			Assert.AreEqual("{\"DateRangeFrom\":\"2026-07-07\",\"ShowTransSinceBalZero\":false}",SortedJson(listBodies.Last()));
		}
		#endregion Statement

		#region Plain rows
		[TestMethod]
		public void AutoOrtho_LeavesTheRestOfTheCoverage_AsItIsNow() {
			using ClinicalKit kit=MakeKit(ApiArea.InsuranceSetup);
			B.PatPlan patPlanOld=new B.PatPlan { PatPlanNum=61,PatNum=5,InsSubNum=7,Ordinal=1,PatID="",Relationship=B.Relat.Self,OrthoAutoFeeBilledOverride=-1 };
			kit.Store(patPlanOld);
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiRowTables.Get<B.PatPlan>().Update!,"/patplans/61");
			kit.Api.Documents["/patplans/61"]["Ordinal"]=2;//since the Account read it
			kit.Api.Documents["/patplans/61"]["IsPending"]=true;
			B.PatPlan patPlan=patPlanOld.Copy();
			patPlan.OrthoAutoFeeBilledOverride=125.5;
			B.PatPlans.UpdateAutoOrtho(patPlan,patPlanOld);
			Assert.AreEqual("{\"OrthoAutoFeeBilledOverride\":125.5}",listBodies.Single().ToJsonString());
			Assert.AreEqual((2,true),((int)kit.Api.Documents["/patplans/61"]["Ordinal"]!,(bool)kit.Api.Documents["/patplans/61"]["IsPending"]!));
			patPlan.OrthoAutoFeeBilledOverride=130;
			B.PatPlans.UpdateAutoOrtho(patPlan,patPlanOld);//once more in the same window
			Assert.AreEqual(2,listBodies.Count);
			kit.Api.Documents["/patplans/61"]["OrthoAutoFeeBilledOverride"]=99;
			patPlan.OrthoAutoFeeBilledOverride=131;
			AssertConflict(() => B.PatPlans.UpdateAutoOrtho(patPlan,patPlanOld),"OrthoAutoFeeBilledOverride");
		}

		[TestMethod]
		public void Reactivation_NoteOfSomebodyElse_Stays() {
			using ClinicalKit kit=MakeKit(ApiArea.Patients);
			B.Reactivation reactivationOld=new B.Reactivation { ReactivationNum=62,PatNum=5,ReactivationNote="Called",ReactivationStatus=3 };
			kit.Store(reactivationOld);
			List<JsonObject> listBodies=ServeUpdate(kit.Api,ApiRowTables.Get<B.Reactivation>().Update!,"/reactivations/62");
			kit.Api.Documents["/reactivations/62"]["ReactivationNote"]="Called twice";
			B.Reactivation reactivation=ReactivationCopy(reactivationOld);
			reactivation.DoNotContact=true;
			B.Reactivations.Update(reactivation,reactivationOld);
			Assert.AreEqual("{\"DoNotContact\":true}",listBodies.Single().ToJsonString());
			Assert.AreEqual("Called twice",(string?)kit.Api.Documents["/reactivations/62"]["ReactivationNote"]);
			reactivation.ReactivationNote="Mine";
			AssertConflict(() => B.Reactivations.Update(reactivation,reactivationOld),"ReactivationNote");
		}

		private static B.Reactivation ReactivationCopy(B.Reactivation reactivation) {
			return SetupListsL.Copy(reactivation);
		}

		///<summary>After the window of what was not performed, only the link is taken over; what somebody else changed of the exam still stops the save, and the window's own Delete does not.</summary>
		[TestMethod]
		public void VitalSigns_AfterTheNotPerformedWindow() {
			using ClinicalKit kit=new ClinicalKit();
			B.Vitalsign vitalsignOld=new B.Vitalsign { VitalsignNum=72,PatNum=5,DateTaken=new DateTime(2026,3,4),Height=70,Weight=180,EhrNotPerformedNum=4,Documentation="",HeightExamCode="",WeightExamCode="",WeightCode="",
				BMIExamCode="" };
			kit.Store(vitalsignOld);
			kit.Api.Serve(ApiOperations.SaveVitalsign,call => kit.Api.Documents["/vitalsigns/72"].DeepClone(),call => "/vitalsigns/72");
			B.Vitalsign ReadVitalsign() => (B.Vitalsign)ApiRowValues.FromJson(ApiRowTables.Get<B.Vitalsign>(),kit.Api.Documents["/vitalsigns/72"],"test");
			B.Vitalsign vitalsign=vitalsignOld.Copy();
			kit.Api.Documents["/vitalsigns/72"]["EhrNotPerformedNum"]=null;//deleted in its window
			vitalsign.EhrNotPerformedNum=0;
			HealthSaves.TakeNotPerformedLink(vitalsignOld,ReadVitalsign());
			HealthSaves.SaveVitalsign(vitalsign.Copy(),vitalsignOld,false,0,false);
			kit.Api.Documents["/vitalsigns/72"]["Weight"]=JsonNode.Parse("190");
			HealthSaves.TakeNotPerformedLink(vitalsignOld,ReadVitalsign());
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => HealthSaves.SaveVitalsign(vitalsign.Copy(),vitalsignOld,false,0,false));
		}

		[TestMethod]
		public void FeeScheduleGroup_ClinicAddedElsewhere_IsNotTakenOut() {
			using ClinicalKit kit=MakeKit(ApiArea.InsuranceSetup);
			B.FeeSchedGroup feeSchedGroup=new B.FeeSchedGroup { FeeSchedGroupNum=81,Description="North",FeeSchedNum=4,ClinicNums="1,2" };
			kit.Store(feeSchedGroup);
			kit.Api.Serve(ApiOperations.SaveFeeSchedGroup,call => {
				JsonObject jsonObject=kit.Api.Documents["/feeschedgroups/81"].DeepClone().AsObject();
				jsonObject["Description"]=call.Body["Description"]!.DeepClone();
				jsonObject["ClinicNums"]=string.Join(",",call.Body["ClinicNums"]!.AsArray().Select(x => (long)x!));
				kit.Api.Documents["/feeschedgroups/81"]=jsonObject;
				return jsonObject.DeepClone();
			},call => "/feeschedgroups/81");
			FeeCalls.SaveGroup(feeSchedGroup,"North side",4,new List<long> { 2,1,3 },0);
			FeeCalls.SaveGroup(feeSchedGroup,"North side",4,new List<long> { 1,2 },0);//the list's own object, opened again
			kit.Api.Documents["/feeschedgroups/81"]["ClinicNums"]="1,2,5";
			AssertConflict(() => FeeCalls.SaveGroup(feeSchedGroup,"North",4,new List<long> { 1 },0),"ClinicNums");
			ChangedElsewhereL.FuncAskOverride=_ => true;
			ChangedElsewhereL.Save(null,() => FeeCalls.SaveGroup(feeSchedGroup,"North",4,new List<long> { 1 },0));
			Assert.AreEqual("1",(string?)kit.Api.Documents["/feeschedgroups/81"]["ClinicNums"]);
		}
		#endregion Plain rows

		#region Adjustment
		[TestMethod]
		public void AddExistingAdjustment_LeavesItsAmountAndNote_AsTheyAreNow() {
			using LedgerApiKit kit=new LedgerApiKit();
			B.Adjustment adjustmentPicked=new B.Adjustment { AdjNum=81,AdjDate=new DateTime(2026,12,1),AdjAmt=-25.5,PatNum=5,AdjType=31,ProvNum=2,AdjNote="Courtesy",ProcDate=new DateTime(2026,11,30) };
			kit.Store("adjustments",81,adjustmentPicked);
			kit.ServeUpdate(ApiOperations.UpdateAdjustment,"adjustments");
			kit.GetStored("adjustments",81)["AdjAmt"]=-40;//since the picker showed it
			kit.GetStored("adjustments",81)["AdjNote"]="Corrected";
			B.Adjustment adjustment=adjustmentPicked.Clone();
			adjustment.ProcNum=41;
			adjustment.ProcDate=new DateTime(2026,12,5);
			B.Adjustments.UpdateChanged(adjustment,adjustmentPicked);
			JsonObject jsonObjectStored=kit.GetStored("adjustments",81);
			Assert.AreEqual(("-40","Corrected",41L),(jsonObjectStored["AdjAmt"]!.ToJsonString(),(string?)jsonObjectStored["AdjNote"],(long)jsonObjectStored["ProcNum"]!));
			Assert.AreEqual(-40.0,adjustment.AdjAmt,"The window has it as it is stored.");
			//Cancel puts it back
			B.Adjustment adjustmentBack=adjustment.Clone();
			adjustmentBack.ProcNum=0;
			adjustmentBack.ProcDate=adjustmentPicked.ProcDate;
			B.Adjustments.UpdateChanged(adjustmentBack,adjustment);
			Assert.AreEqual(0L,(long?)kit.GetStored("adjustments",81)["ProcNum"]??0);
			//On another procedure by now
			kit.GetStored("adjustments",81)["ProcNum"]=77L;
			B.Adjustment adjustmentAgain=adjustmentPicked.Clone();
			adjustmentAgain.ProcNum=41;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.Adjustments.UpdateChanged(adjustmentAgain,adjustmentPicked));
			Assert.AreEqual(77L,(long)kit.GetStored("adjustments",81)["ProcNum"]!);
		}
		#endregion Adjustment

		#region The note under a treatment plan
		[TestMethod]
		public void NoteUnderThePlan_AnotherNoteSince_IsAskedAbout_AndAnythingElseIsNot() {
			using TreatPlansApiKit kit=new TreatPlansApiKit();
			(B.TreatPlan treatPlanShown,B.TreatPlan _)=kit.Open(B.TreatPlanStatus.Active);
			kit.ServePlan(ApiOperations.UpdateTreatPlan);
			kit.Change("Heading","Option B");
			kit.Change("Note","Two crowns.\nSecond line.");//other line ends are no other note
			Assert.AreEqual("",B.TreatPlans.UpdateNote(treatPlanShown,"First of mine."));
			treatPlanShown.Note="First of mine.";//as the module keeps it
			Assert.AreEqual("",B.TreatPlans.UpdateNote(treatPlanShown,"Second of mine."),"The module's own note is no change of somebody else's.");
			treatPlanShown.Note="Second of mine.";
			Assert.AreEqual("Option B",kit.GetStored().Heading);
			kit.Change("Note","Theirs.");
			AssertConflict(() => B.TreatPlans.UpdateNote(treatPlanShown,"Third of mine."),"Note");
			Assert.AreEqual("Theirs.",kit.GetStored().Note);
			string asked="";
			ChangedElsewhereL.FuncAskOverride=text => {
				asked=text;
				return true;
			};
			Assert.IsTrue(ChangedElsewhereL.TrySave(null,() => B.TreatPlans.UpdateNote(treatPlanShown,"Third of mine."),entered:"Third of mine."));
			StringAssert.Contains(asked,"Theirs.");
			StringAssert.Contains(asked,"Third of mine.");
			Assert.AreEqual("Third of mine.",kit.GetStored().Note);
		}
		#endregion The note under a treatment plan

		#region No new ones
		///<summary>Who saves a row without the row as it was read: what somebody else changed since would be changed back. Right only for a row that was read just before, or a list that one person sets up. A new
		///one takes the update with two rows, or ChangedFields.</summary>
		private static readonly string[] _arrayFilesWithoutOldRow={
			"Allergies.cs","AllergyDefs.cs","CoverageCalls.cs","CovCats.cs","CovSpans.cs","DiscountPlans.cs","DiseaseDefs.cs","Diseases.cs","DrawingSaves.cs","DrugManufacturers.cs","DrugUnits.cs","EduResources.cs",
			"EhrAmendments.cs","EhrAptObses.cs","EhrCarePlans.cs","EhrMeasureEvents.cs","EhrNotPerformeds.cs","EhrProvKeys.cs","EhrTriggers.cs","ElectIDs.cs","Encounters.cs","FamilyHealths.cs","FeeSchedNotes.cs",
			"FeeScheds.cs","Fees.cs","InsFilingCodeSubtypes.cs","InsFilingCodes.cs","InsPendings.cs","InstallmentPlans.cs","Interventions.cs","LabPanels.cs","LabResults.cs","MedicalOrders.cs","MedicationPats.cs",
			"Medications.cs","OrthoHardwareSpecs.cs","OrthoHardwares.cs","OrthoRxs.cs","PayPeriods.cs","PayPlanTemplates.cs","PayTerminals.cs","PayorTypes.cs","Popups.cs","Questions.cs","Reactivations.cs",
			"ReminderRules.cs","ReqStudents.cs","RxPats.cs","SchoolClasses.cs","SchoolCourses.cs","SupplyNeededs.cs","TimeCardRules.cs","ToothInitials.cs","VaccineDefs.cs",
		};

		[TestMethod]
		public void NoNewSave_WithoutTheRowAsItWasRead() {
			string root=FrontDeskTests.FindRoot();
			List<string> listFound=new List<string>();
			foreach(string path in new[] { "OpenPmsDentalBusiness","OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(Path.DirectorySeparatorChar+"obj"+Path.DirectorySeparatorChar)))
			{
				string text=File.ReadAllText(path);
				int count=Regex.Matches(text,@"(?<!\w)(ApiRows|Rows<\w+>\(\))\.Update\(\w+\)").Count;
				for(int i=0;i<count;i++) {
					listFound.Add(Path.GetFileName(path));
				}
				Assert.IsFalse(Regex.IsMatch(text,@"Api(Recalls|Statements)\.Update\(\w+\)") && !Path.GetFileName(path).StartsWith("Recalls.") && !Path.GetFileName(path).StartsWith("Statements."),
					path+": a recall or a statement is saved with the row as it was read.");
			}
			CollectionAssert.AreEqual(_arrayFilesWithoutOldRow.OrderBy(x => x,StringComparer.Ordinal).ToList(),listFound.OrderBy(x => x,StringComparer.Ordinal).ToList(),
				"Found:\r\n"+string.Join("\r\n",listFound.OrderBy(x => x,StringComparer.Ordinal)));
		}
		#endregion No new ones
	}
}
