// MA-ROUTE-1 (docs/specs/api-setup-lists-1.md, sections 4, 6.3, 6.4 and 11): the setup lists' records saved with their rows and the lists replaced whole,
// through the business classes against the fake API: the one request that goes out, what the window's objects hold afterwards, someone else's change, a
// question, a refusal and an answer lost. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SetupListsSavesTests {
		private SetupListsKit _kit=null!;
		private FakeSetupListsApi Lists => _kit.Lists;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SetupListsKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		///<summary>Serves a record with its rows (GET Whole, POST Save, DELETE): the save stores what is sent, gives new rows keys, and answers the record as stored.
		///</summary>
		private void ServeWhole(ApiOperation apiOperationSave,ApiOperation apiOperationDelete,string collection,string nameKey,string nameRows,string nameRowKey,string? place=null) {
			string PathOf(JsonNode? key) => collection+"/"+key!.ToJsonString()+"/Whole";
			Lists.Serve(apiOperationSave,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				jsonObject[nameKey]??=Lists.NextKey();
				if(place!=null) {
					jsonObject[place]=Documents.TryGetValue(PathOf(jsonObject[nameKey]),out JsonObject? stored) ? stored[place]!.DeepClone() : 4;
				}
				foreach(JsonNode? jsonNodeRow in jsonObject[nameRows]!.AsArray()) {
					jsonNodeRow![nameRowKey]??=Lists.NextKey();
				}
				Documents[PathOf(jsonObject[nameKey])]=jsonObject;
				return jsonObject;
			},call => call.Body[nameKey]==null ? "" : PathOf(call.Body[nameKey]));
			Lists.Serve(apiOperationDelete,call => {
				Documents.Remove(collection+"/"+call.Values[0]+"/Whole");
				return null;
			},call => collection+"/"+call.Values[0]+"/Whole");
		}

		private Dictionary<string,JsonObject> Documents => Lists.Documents;

		private static JsonArray Rows(params JsonObject[] arrayRows) {
			return new JsonArray(arrayRows);
		}

		private void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,_kit.TakeRequests());
		}

		private static void AssertChangedElsewhere(string what,Action action) {
			Assert.AreEqual("This "+what+" was changed on another computer. Close it and open it again to see the change.",
				Assert.ThrowsExactly<ApiPreconditionFailedException>(action).Message);
		}

		#region Letter merges
		[TestMethod]
		public void LetterMerge_NewThenEdited_OneSaveWithItsFields_AndDeletedWithThem() {
			ServeWhole(ApiOperations.SaveLetterMerge,ApiOperations.DeleteLetterMerge,"/lettermerges","LetterMergeNum","Fields","FieldNum");
			B.LetterMerge letterMerge=new B.LetterMerge { Description="Welcome",TemplateName="a.docx",DataFileName="a.txt",Category=3 };
			B.LetterMerges.SaveWithFields(letterMerge,null,new List<string> { "LName","FName" },new List<string>());
			Assert.IsTrue(letterMerge.LetterMergeNum>0);
			Assert.IsTrue(_kit.GetBody().ContainsKey("ImageFolder") && _kit.GetBody()["ImageFolder"]==null,"No image folder is null.");
			AssertRequests("POST /lettermerges/Save");
			string path="/lettermerges/"+letterMerge.LetterMergeNum+"/Whole";
			long keyLName=(long)Documents[path]["Fields"]![0]!["FieldNum"]!;
			B.LetterMerge letterMergeOld=SetupListsKit.Copy(letterMerge);
			letterMerge.Description="Welcome letter";
			//A field added last: those there keep their rows.
			B.LetterMerges.SaveWithFields(letterMerge,letterMergeOld,new List<string> { "LName","FName","Phone" },new List<string> { "FName","LName" });
			Assert.AreEqual(keyLName,(long?)_kit.GetBody()["Fields"]![0]!["FieldNum"]);
			Assert.IsNull(_kit.GetBody()["Fields"]![2]!["FieldNum"]);
			AssertRequests("GET "+path,"POST /lettermerges/Save");
			//One put before them: rows are read by their keys, so all are new, in the window's order.
			letterMergeOld=SetupListsKit.Copy(letterMerge);
			B.LetterMerges.SaveWithFields(letterMerge,letterMergeOld,new List<string> { "Birthdate","LName" },new List<string> { "LName","FName","Phone" });
			Assert.AreEqual("[{\"FieldName\":\"Birthdate\",\"FieldNum\":null},{\"FieldName\":\"LName\",\"FieldNum\":null}]",_kit.GetBody()["Fields"]!.ToJsonString());
			_kit.TakeRequests();
			//Nothing changed: read, not sent.
			B.LetterMerges.SaveWithFields(letterMerge,letterMerge,new List<string> { "Birthdate","LName" },new List<string> { "Birthdate","LName" });
			AssertRequests("GET "+path);
			AssertChangedElsewhere("letter merge",() => B.LetterMerges.SaveWithFields(letterMerge,letterMerge,new List<string> { "LName" },new List<string> { "LName","FName" }));
			AssertRequests("GET "+path);
			B.LetterMerges.Delete(letterMerge);
			AssertRequests("GET "+path,"DELETE /lettermerges/"+letterMerge.LetterMergeNum);
			Assert.IsFalse(Documents.ContainsKey(path));
		}
		#endregion Letter merges

		#region Pharmacies
		[TestMethod]
		public void Pharmacy_TheLinksOfClinicsTheUserCannotSee_Stay() {
			ServeWhole(ApiOperations.SavePharmacy,ApiOperations.DeletePharmacy,"/pharmacies","PharmacyNum","Clinics","PharmClinicNum");
			Documents["/pharmacies/5/Whole"]=new JsonObject { ["PharmacyNum"]=5,["PharmID"]="",["StoreName"]="Example Pharmacy",["DateTStamp"]="2026-12-01T08:00:00-08:00",
				["Clinics"]=Rows(new JsonObject { ["PharmClinicNum"]=21,["PharmacyNum"]=5,["ClinicNum"]=1 },new JsonObject { ["PharmClinicNum"]=22,["PharmacyNum"]=5,["ClinicNum"]=2 },
					new JsonObject { ["PharmClinicNum"]=23,["PharmacyNum"]=5,["ClinicNum"]=9 }) };
			B.Pharmacy pharmacyOld=new B.Pharmacy { PharmacyNum=5,StoreName="Example Pharmacy" };
			B.Pharmacy pharmacy=SetupListsKit.Copy(pharmacyOld);
			pharmacy.Phone="(555)555-0101";
			//The user sees clinics 1 to 3 and moves the pharmacy from 1 to 3; clinic 9 is not theirs to see.
			List<B.PharmClinic> listPharmClinicsOld=new List<B.PharmClinic> { new B.PharmClinic(5,1) { PharmClinicNum=21 },new B.PharmClinic(5,2) { PharmClinicNum=22 } };
			B.Pharmacies.SaveWithClinics(pharmacy,pharmacyOld,new List<long> { 2,3 },listPharmClinicsOld);
			JsonObject jsonObjectBody=_kit.GetBody();
			Assert.AreEqual("[{\"ClinicNum\":2,\"PharmClinicNum\":22},{\"ClinicNum\":9,\"PharmClinicNum\":23},{\"ClinicNum\":3,\"PharmClinicNum\":null}]",
				jsonObjectBody["Clinics"]!.ToJsonString());
			Assert.IsFalse(jsonObjectBody.ContainsKey("PharmID"),"The API's own to write.");
			AssertRequests("GET /pharmacies/5/Whole","POST /pharmacies/Save");
			AssertChangedElsewhere("pharmacy",() => B.Pharmacies.SaveWithClinics(pharmacy,pharmacyOld,new List<long>(),new List<B.PharmClinic> { new B.PharmClinic(5,2) }));
			B.Pharmacy pharmacyNew=new B.Pharmacy { StoreName="Second Example" };
			B.Pharmacies.SaveWithClinics(pharmacyNew,null,new List<long> { 0 },new List<B.PharmClinic>());
			Assert.IsTrue(pharmacyNew.PharmacyNum>0);
			Assert.AreEqual("[{\"ClinicNum\":null,\"PharmClinicNum\":null}]",_kit.GetBody()["Clinics"]!.ToJsonString(),"Headquarters.");
			B.Pharmacies.DeleteObject(5);
			Assert.IsFalse(Documents.ContainsKey("/pharmacies/5/Whole"));
		}
		#endregion Pharmacies

		#region Automation
		[TestMethod]
		public void Automation_WithItsConditions_TheNewKeysAreInTheWindowsRows() {
			ServeWhole(ApiOperations.SaveAutomation,ApiOperations.DeleteAutomation,"/automations","AutomationNum","Conditions","AutomationConditionNum");
			B.Automation automation=new B.Automation { Description="Consent",Autotrigger=B.EnumAutomationTrigger.ProcedureComplete,ProcCodes="D1110",
				AutoAction=B.AutomationAction.PopUp,MessageContent="Example" };
			List<B.AutomationCondition> listNew=new List<B.AutomationCondition> {
				new B.AutomationCondition { CompareField=B.AutoCondField.Age,Comparison=B.AutoCondComparison.LessThan,CompareString="18" } };
			B.Automations.SaveWithConditions(automation,true,listNew,new List<B.AutomationCondition>());
			Assert.IsTrue(automation.AutomationNum>0 && listNew[0].AutomationConditionNum>0);
			Assert.AreEqual(automation.AutomationNum,listNew[0].AutomationNum);
			AssertRequests("POST /automations/Save");
			B.Automation automationOld=automation.Copy();
			List<B.AutomationCondition> listOld=listNew.Select(x => x.Clone()).ToList();
			automation.MessageContent="Second example";
			listNew.Insert(0,new B.AutomationCondition { CompareField=B.AutoCondField.Gender,Comparison=B.AutoCondComparison.Equals,CompareString="F" });
			B.Automations.SaveWithConditions(automation,false,listNew,listOld,automationOld);
			Assert.AreEqual("Gender",(string)_kit.GetBody()["Conditions"]![0]!["CompareField"]!);
			Assert.IsTrue(listNew[0].AutomationConditionNum>listNew[1].AutomationConditionNum,"The new one's key, though it is first.");
			string path="/automations/"+automation.AutomationNum+"/Whole";
			AssertRequests("GET "+path,"POST /automations/Save");
			AssertChangedElsewhere("automation",() => B.Automations.SaveWithConditions(automation,false,new List<B.AutomationCondition>(),listOld,automationOld));
			_kit.TakeRequests();
			//The window deletes the conditions, then the automation: one request.
			B.AutomationConditions.DeleteByAutomationNum(automation.AutomationNum);
			B.Automations.Delete(automation);
			AssertRequests("GET "+path,"DELETE /automations/"+automation.AutomationNum);
		}

		[TestMethod]
		public void Automation_ChangedBetweenTheReadAndTheSave_IsTheApis412() {
			ServeWhole(ApiOperations.SaveAutomation,ApiOperations.DeleteAutomation,"/automations","AutomationNum","Conditions","AutomationConditionNum");
			B.Automation automation=new B.Automation { Description="Consent" };
			B.Automations.SaveWithConditions(automation,true,new List<B.AutomationCondition>(),new List<B.AutomationCondition>());
			B.Automation automationOld=automation.Copy();
			automation.Description="Changed";
			Lists.ActionBeforeWrite=() => Documents["/automations/"+automation.AutomationNum+"/Whole"]["Description"]="Changed elsewhere";
			AssertChangedElsewhere("automation",() => B.Automations.SaveWithConditions(automation,false,new List<B.AutomationCondition>(),new List<B.AutomationCondition>(),
				automationOld));
			Assert.AreEqual("Changed elsewhere",(string)Documents["/automations/"+automation.AutomationNum+"/Whole"]["Description"]!);
		}

		[TestMethod]
		public void ANewRecord_AnswerLost_SavedAgain_IsOneRecord_WithTheSameKey() {
			ServeWhole(ApiOperations.SaveAutomation,ApiOperations.DeleteAutomation,"/automations","AutomationNum","Conditions","AutomationConditionNum");
			B.Automation automation=new B.Automation { Description="Consent" };
			Lists.CountAnswersToLose=2;//the call and the transport's own second try
			Assert.ThrowsExactly<ApiUnavailableException>(() => B.Automations.SaveWithConditions(automation,true,new List<B.AutomationCondition>(),new List<B.AutomationCondition>()));
			Assert.AreEqual(0L,automation.AutomationNum);
			Lists.CountAnswersToLose=0;
			B.Automations.SaveWithConditions(automation,true,new List<B.AutomationCondition>(),new List<B.AutomationCondition>());
			Assert.AreEqual(1,Documents.Count);
			Assert.IsTrue(Documents.ContainsKey("/automations/"+automation.AutomationNum+"/Whole"));
			//An edit whose answer was lost goes again word for word, without reading its own change as someone else's.
			B.Automation automationOld=automation.Copy();
			automation.Description="Changed";
			Lists.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => B.Automations.SaveWithConditions(automation,false,new List<B.AutomationCondition>(),
				new List<B.AutomationCondition>(),automationOld));
			Lists.CountAnswersToLose=0;
			_kit.TakeRequests();
			B.Automations.SaveWithConditions(automation,false,new List<B.AutomationCondition>(),new List<B.AutomationCondition>(),automationOld);
			AssertRequests("POST /automations/Save");
		}
		#endregion Automation

		#region Chart views
		private static B.ChartView MakeChartView() {
			return new B.ChartView { Description="Hygiene",ItemOrder=int.MaxValue,ProcStatuses=B.ChartViewProcStat.TP|B.ChartViewProcStat.C,ObjectTypes=B.ChartViewObjs.All,
				DatesShowing=B.ChartViewDates.LastYear,ShowProcNotes=true };
		}

		[TestMethod]
		public void ChartView_WithItsColumns_InTheirOrder() {
			ServeWhole(ApiOperations.SaveChartView,ApiOperations.DeleteChartView,"/chartviews","ChartViewNum","DisplayFields","DisplayFieldNum","ItemOrder");
			B.ChartView chartView=MakeChartView();
			List<B.DisplayField> listDefault=new List<B.DisplayField> { new B.DisplayField("Date",70,B.DisplayFieldCategory.None),new B.DisplayField("Th",27,B.DisplayFieldCategory.None) };
			B.ChartViews.SaveWithDisplayFields(chartView,null,listDefault,listDefault);
			JsonObject jsonObjectBody=_kit.GetBody();
			Assert.AreEqual("[\"TP\",\"C\"]",jsonObjectBody["ProcStatuses"]!.ToJsonString());
			Assert.AreEqual(9,jsonObjectBody["ObjectTypes"]!.AsArray().Count,"All is every kind by its name.");
			Assert.IsFalse(jsonObjectBody.ContainsKey("ItemOrder"),"The API puts a new view last.");
			Assert.AreEqual(4,chartView.ItemOrder);
			AssertRequests("POST /chartviews/Save");
			string path="/chartviews/"+chartView.ChartViewNum+"/Whole";
			List<B.DisplayField> listOld=Documents[path]["DisplayFields"]!.AsArray().Select(x => new B.DisplayField((string)x!["InternalName"]!,(int)x["ColumnWidth"]!,
				B.DisplayFieldCategory.None) { DisplayFieldNum=(long)x["DisplayFieldNum"]! }).ToList();
			List<B.DisplayField> listNew=listOld.Select(x => x.Copy()).Reverse().ToList();
			listNew[0].Description="Tooth";
			B.ChartViews.SaveWithDisplayFields(chartView,chartView.Copy(),listNew,listOld);
			CollectionAssert.AreEqual(new[] { "Th","Date" },Documents[path]["DisplayFields"]!.AsArray().Select(x => (string)x!["InternalName"]!).ToList());
			Assert.AreEqual(listOld[1].DisplayFieldNum,(long)Documents[path]["DisplayFields"]![0]!["DisplayFieldNum"]!,"A column moved keeps its row.");
			//A row of the list in memory from the API, which is without the flags that nobody uses any more
			typeof(B.TableBase).GetMethod("SetColumnsNotKnown",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(chartView,new object[] { new[] { nameof(B.ChartView.OrionStatusFlags) } });
			B.ChartView chartViewOld=chartView.Copy();
			chartView.Description="Hygiene, all";
			B.ChartViews.SaveWithDisplayFields(chartView,chartViewOld,listNew,Documents[path]["DisplayFields"]!.AsArray().Select(x => new B.DisplayField((string)x!["InternalName"]!,(int)x["ColumnWidth"]!,
				B.DisplayFieldCategory.None) { DisplayFieldNum=(long)x["DisplayFieldNum"]!,Description=(string?)x["Description"]??"" }).ToList());
			Assert.AreEqual("Hygiene, all",(string?)Documents[path]["Description"]);
			_kit.TakeRequests();
			AssertChangedElsewhere("chart view",() => B.ChartViews.SaveWithDisplayFields(chartView,chartView.Copy(),listDefault,listOld));
			B.ChartViews.DeleteWithDisplayFields(chartView);
			Assert.IsFalse(Documents.ContainsKey(path));
		}

		[TestMethod]
		public void ChartView_ThatShowedTheDefaultColumns_IsNotReadAsChanged() {
			ServeWhole(ApiOperations.SaveChartView,ApiOperations.DeleteChartView,"/chartviews","ChartViewNum","DisplayFields","DisplayFieldNum","ItemOrder");
			Documents["/chartviews/5/Whole"]=new JsonObject { ["ChartViewNum"]=5,["Description"]="All",["ItemOrder"]=0,["ProcStatuses"]=new JsonArray(),["ObjectTypes"]=new JsonArray(),
				["DatesShowing"]="All",["DisplayFields"]=new JsonArray() };
			B.ChartView chartViewOld=new B.ChartView { ChartViewNum=5,Description="All" };
			B.ChartView chartView=chartViewOld.Copy();
			chartView.IsAudit=true;
			List<B.DisplayField> listDefault=new List<B.DisplayField> { new B.DisplayField("Date",70,B.DisplayFieldCategory.None) };//the program's own, without keys
			B.ChartViews.SaveWithDisplayFields(chartView,chartViewOld,listDefault,listDefault);
			Assert.IsTrue((bool)Documents["/chartviews/5/Whole"]["IsAudit"]!);
			Assert.AreEqual(1,Documents["/chartviews/5/Whole"]["DisplayFields"]!.AsArray().Count,"Saved as rows of the view, as the program does.");
		}

		[TestMethod]
		public void ChartViews_Moved_TheWholeOrderAndTheOneMoved_ARefusalMovesNothing() {
			Lists.Serve(ApiOperations.SetChartViewOrder,x => null);
			List<B.ChartView> listChartViews=new List<B.ChartView> { new B.ChartView { ChartViewNum=1,ItemOrder=0 },new B.ChartView { ChartViewNum=2,ItemOrder=1 },
				new B.ChartView { ChartViewNum=3,ItemOrder=2 } };
			B.ChartViews.Move(listChartViews,2,1);
			Assert.AreEqual("{\"ChartViewNums\":[1,3,2],\"MovedChartViewNum\":3}",_kit.GetBody().ToJsonString());
			CollectionAssert.AreEqual(new[] { "1 0","3 1","2 2" },listChartViews.Select(x => x.ChartViewNum+" "+x.ItemOrder).ToList());
			Lists.RefusalNext=new FakeSetupListsApi.Refusal(409,"list_changed","The chart views changed. Read them again.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => B.ChartViews.Move(listChartViews,0,1));
			Assert.AreEqual("The chart views changed. Read them again.",ex.Message);
			CollectionAssert.AreEqual(new[] { "1 0","3 1","2 2" },listChartViews.Select(x => x.ChartViewNum+" "+x.ItemOrder).ToList());
		}
		#endregion Chart views

		#region Quick paste
		private const string PATH_QUICK_PASTE="/quickpastecats/All";

		private void ServeQuickPaste() {
			Documents[PATH_QUICK_PASTE]=new JsonObject { ["Items"]=Rows(
				new JsonObject { ["QuickPasteCatNum"]=1,["Description"]="Exam",["ItemOrder"]=0,["DefaultForTypes"]="1,2",["Notes"]=Rows(
					new JsonObject { ["QuickPasteNoteNum"]=11,["QuickPasteCatNum"]=1,["ItemOrder"]=0,["Note"]="No caries",["Abbreviation"]="nc" },
					new JsonObject { ["QuickPasteNoteNum"]=12,["QuickPasteCatNum"]=1,["ItemOrder"]=0,["Note"]="Recall",["Abbreviation"]="" }) },
				new JsonObject { ["QuickPasteCatNum"]=2,["Description"]="Phone",["ItemOrder"]=1,["DefaultForTypes"]="",["Notes"]=new JsonArray() }) };
			Lists.Serve(ApiOperations.SetQuickPasteNotes,call => {
				List<string> listAbbreviations=call.Body["Items"]!.AsArray().SelectMany(x => x!["Notes"]!.AsArray()).Select(x => (string)x!["Abbreviation"]!).Where(x => x!="").ToList();
				if(listAbbreviations.Distinct().Count()!=listAbbreviations.Count && !call.Confirm.Contains("abbreviation_in_use")) {
					throw new FakeSetupListsApi.Refusal(409,"confirm_required","An abbreviation is used twice.",x => x["Reason"]="abbreviation_in_use");
				}
				return Documents[PATH_QUICK_PASTE]=call.Body.DeepClone().AsObject();
			},x => PATH_QUICK_PASTE);
		}

		private static List<B.QuickPasteCat> MakeCats() {
			return new List<B.QuickPasteCat> { new B.QuickPasteCat { QuickPasteCatNum=1,Description="Exam",ItemOrder=0,DefaultForTypes="1,2" },
				new B.QuickPasteCat { QuickPasteCatNum=2,Description="Phone",ItemOrder=1,DefaultForTypes="" } };
		}

		private static List<B.QuickPasteNote> MakeNotes() {
			//In another order than the API's: both have place 0. And one of no category, which an old version could leave.
			return new List<B.QuickPasteNote> { new B.QuickPasteNote { QuickPasteNoteNum=12,QuickPasteCatNum=1,Note="Recall",Abbreviation="" },
				new B.QuickPasteNote { QuickPasteNoteNum=11,QuickPasteCatNum=1,Note="No caries",Abbreviation="nc" },
				new B.QuickPasteNote { QuickPasteNoteNum=19,QuickPasteCatNum=0,Note="Lost",Abbreviation="" } };
		}

		[TestMethod]
		public void QuickPaste_CategoriesWithTheirNotes_InOneSave() {
			ServeQuickPaste();
			List<B.QuickPasteCat> listCats=MakeCats();
			List<B.QuickPasteNote> listNotes=MakeNotes();
			listCats.Reverse();
			listCats.Add(new B.QuickPasteCat { QuickPasteCatNum=-1,Description="Ortho",DefaultForTypes="" });
			listNotes.Add(new B.QuickPasteNote { QuickPasteCatNum=-1,Note="Wire",Abbreviation="wi" });
			listNotes[0].QuickPasteCatNum=2;//moved to another category
			Assert.IsTrue(B.QuickPasteCats.SaveWithNotes(listCats,MakeCats(),listNotes,MakeNotes()));
			JsonArray jsonArrayItems=_kit.GetBody()["Items"]!.AsArray();
			CollectionAssert.AreEqual(new[] { "Phone","Exam","Ortho" },jsonArrayItems.Select(x => (string)x!["Description"]!).ToList());
			Assert.AreEqual(12L,(long)jsonArrayItems[0]!["Notes"]![0]!["QuickPasteNoteNum"]!);
			Assert.AreEqual("{\"DefaultForTypes\":\"\",\"Description\":\"Ortho\",\"Notes\":[{\"Abbreviation\":\"wi\",\"Note\":\"Wire\",\"QuickPasteNoteNum\":null}],\"QuickPasteCatNum\":null}",
				jsonArrayItems[2]!.ToJsonString());
			Assert.IsFalse(_kit.GetBody().ToJsonString().Contains("Lost"),"A note of no category is neither read nor changed.");
			AssertRequests("GET "+PATH_QUICK_PASTE,"PUT /quickpastecats");
		}

		[TestMethod]
		public void QuickPaste_NothingChanged_NothingSent_AndSomeoneElsesChange_IsRefused() {
			ServeQuickPaste();
			List<B.QuickPasteNote> listNotes=MakeNotes();
			listNotes.Reverse();//as the API has them
			Assert.IsFalse(B.QuickPasteCats.SaveWithNotes(MakeCats(),MakeCats(),listNotes,MakeNotes()));
			AssertRequests("GET "+PATH_QUICK_PASTE);
			Documents[PATH_QUICK_PASTE]["Items"]![0]!["Notes"]![1]!["Note"]="Recall in 6 months";
			listNotes[1].Note="No caries today";
			AssertChangedElsewhere("list",() => B.QuickPasteCats.SaveWithNotes(MakeCats(),MakeCats(),listNotes,MakeNotes()));
			AssertRequests("GET "+PATH_QUICK_PASTE);
		}

		[TestMethod]
		public void QuickPaste_AnAbbreviationUsedTwice_WasAskedWhenItWasEntered_SoItIsConfirmed() {
			ServeQuickPaste();
			List<B.QuickPasteNote> listNotes=MakeNotes();
			listNotes[0].Abbreviation="nc";
			Assert.IsTrue(B.QuickPasteCats.SaveWithNotes(MakeCats(),MakeCats(),listNotes,MakeNotes()));
			List<RecordedRequest> listRequests=_kit.Server.GetRequests().Where(x => x.Method=="PUT").ToList();
			Assert.AreEqual(2,listRequests.Count);
			StringAssert.EndsWith(listRequests[1].PathAndQuery,"/quickpastecats?Confirm=abbreviation_in_use");
			Assert.AreEqual(listRequests[0].Body,listRequests[1].Body);
			Assert.AreNotEqual(listRequests[0].GetHeader("Idempotency-Key"),listRequests[1].GetHeader("Idempotency-Key"),"Another request.");
		}
		#endregion Quick paste

		#region Field links, display fields, reports
		[TestMethod]
		public void FieldDefLinks_TheWholeList_TheNewKeysByPlace() {
			const string path="/fielddeflinks/All";
			Documents[path]=new JsonObject { ["Items"]=Rows(
				new JsonObject { ["FieldDefLinkNum"]=1,["FieldDefNum"]=31,["FieldDefType"]="Patient",["FieldLocation"]="Account" },
				new JsonObject { ["FieldDefLinkNum"]=2,["FieldDefNum"]=32,["FieldDefType"]="Appointment",["FieldLocation"]="AppointmentEdit" }) };
			Lists.Serve(ApiOperations.ReplaceFieldDefLinks,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray()) {
					jsonNode!["FieldDefLinkNum"]??=Lists.NextKey();
				}
				return Documents[path]=jsonObject;
			},x => path);
			List<B.FieldDefLink> listOld=new List<B.FieldDefLink> {
				new B.FieldDefLink { FieldDefLinkNum=1,FieldDefNum=31,FieldDefType=B.FieldDefTypes.Patient,FieldLocation=B.FieldLocations.Account },
				new B.FieldDefLink { FieldDefLinkNum=2,FieldDefNum=32,FieldDefType=B.FieldDefTypes.Appointment,FieldLocation=B.FieldLocations.AppointmentEdit } };
			List<B.FieldDefLink> listNew=new List<B.FieldDefLink> { new B.FieldDefLink { FieldDefNum=31,FieldDefType=B.FieldDefTypes.Patient,FieldLocation=B.FieldLocations.Chart },
				listOld[1].Clone() };
			Assert.IsTrue(B.FieldDefLinks.Sync(listNew,listOld));
			Assert.IsTrue(listNew[0].FieldDefLinkNum>900);
			Assert.AreEqual(2L,listNew[1].FieldDefLinkNum);
			AssertRequests("GET "+path,"PUT /fielddeflinks");
			Assert.IsFalse(B.FieldDefLinks.Sync(listNew,listNew));
			_kit.TakeRequests();
			AssertChangedElsewhere("list",() => B.FieldDefLinks.Sync(new List<B.FieldDefLink>(),listOld));
		}

		[TestMethod]
		public void DisplayFields_OfACategory_TheRowsOrThatTheyAreTheDefault() {
			const string path="/displayfields/Categories/PatientSelect";
			Documents[path]=new JsonObject { ["Items"]=new JsonArray() };
			Lists.Serve(ApiOperations.SetDisplayFields,call => {
				Assert.AreEqual("PatientSelect",call.Values[0]);
				JsonArray jsonArray=(bool?)call.Body["IsDefault"]==true ? new JsonArray() : call.Body["Items"]!.DeepClone().AsArray();
				foreach(JsonNode? jsonNode in jsonArray) {
					jsonNode!["DisplayFieldNum"]=Lists.NextKey();
				}
				return Documents[path]=new JsonObject { ["Items"]=jsonArray };
			},x => path);
			List<B.DisplayField> listDefault=B.DisplayFields.GetDefaultList(B.DisplayFieldCategory.PatientSelect);
			List<B.DisplayField> listNew=B.DisplayFields.GetDefaultList(B.DisplayFieldCategory.PatientSelect);
			listNew.RemoveRange(2,listNew.Count-2);
			listNew[0].Description="Last";
			B.DisplayFields.SaveListForCategory(listNew,B.DisplayFieldCategory.PatientSelect,listDefault);
			Assert.AreEqual("Last",(string)_kit.GetBody()["Items"]![0]!["Description"]!);
			AssertRequests("GET "+path,"PUT /displayfields/Categories/PatientSelect");
			//Now it has rows of its own; back to the default leaves none.
			AssertChangedElsewhere("list",() => B.DisplayFields.SaveListForCategory(listDefault,B.DisplayFieldCategory.PatientSelect,listDefault));
			List<B.DisplayField> listOld=Documents[path]["Items"]!.AsArray().Select((x,i) => { listNew[i].DisplayFieldNum=(long)x!["DisplayFieldNum"]!; return listNew[i]; }).ToList();
			B.DisplayFields.SaveListForCategory(B.DisplayFields.GetDefaultList(B.DisplayFieldCategory.PatientSelect),B.DisplayFieldCategory.PatientSelect,listOld);
			Assert.AreEqual("{\"IsDefault\":true,\"Items\":[]}",_kit.GetBody().ToJsonString());
			Assert.AreEqual(0,Documents[path]["Items"]!.AsArray().Count);
		}

		[TestMethod]
		public void DisplayFields_OfTheCentralManager_AreNeverRouted() {
			Exception? exception=null;
			try {
				B.DisplayFields.SaveListForCategory(new List<B.DisplayField>(),B.DisplayFieldCategory.CEMTSearchPatients,new List<B.DisplayField>());
			}
			catch(Exception ex) {
				exception=ex;
			}
			Assert.IsNotNull(exception,"Its own database, which this suite does not have.");
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void DisplayReports_OnlyThoseThatChanged() {
			const string path="/displayreports/All";
			Documents[path]=new JsonObject { ["Items"]=Rows(
				new JsonObject { ["DisplayReportNum"]=1,["InternalName"]="ODToday",["Description"]="Today",["ItemOrder"]=0,["IsHidden"]=false,["IsVisibleInSubMenu"]=false },
				new JsonObject { ["DisplayReportNum"]=2,["InternalName"]="ODMonth",["Description"]="Month",["ItemOrder"]=1,["IsHidden"]=false,["IsVisibleInSubMenu"]=true },
				new JsonObject { ["DisplayReportNum"]=3,["InternalName"]="ODWebSchedAppointments",["Description"]="",["ItemOrder"]=2,["IsHidden"]=false,["IsVisibleInSubMenu"]=false }) };
			Lists.Serve(ApiOperations.SetDisplayReports,call => Documents[path].DeepClone(),x => path);
			List<B.DisplayReport> listOld=new List<B.DisplayReport> { new B.DisplayReport { DisplayReportNum=1,Description="Today",ItemOrder=0 },
				new B.DisplayReport { DisplayReportNum=2,Description="Month",ItemOrder=1,IsVisibleInSubMenu=true } };
			List<B.DisplayReport> listNew=listOld.Select(x => x.Copy()).ToList();
			Assert.IsFalse(B.DisplayReports.Sync(listNew,listOld));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			listNew[1].IsHidden=true;
			listNew[1].IsVisibleInSubMenu=false;
			Assert.IsTrue(B.DisplayReports.Sync(listNew,listOld));
			Assert.AreEqual("{\"Items\":[{\"Description\":\"Month\",\"DisplayReportNum\":2,\"IsHidden\":true,\"IsVisibleInSubMenu\":false,\"ItemOrder\":1}]}",
				_kit.GetBody().ToJsonString());
			listOld[0].Description="Yesterday";
			AssertChangedElsewhere("list",() => B.DisplayReports.Sync(listNew,listOld));
		}
		#endregion Field links, display fields, reports

		#region Graphic reports
		[TestMethod]
		public void DashboardGroup_ReplacedWhole_ANameWithASlash_IsOneSegment() {
			const string path="/dashboardlayouts/Groups/A%2FB%20Example";
			Documents[path]=new JsonObject { ["Items"]=Rows(new JsonObject { ["DashboardLayoutNum"]=5,["DashboardTabName"]="Practice",["DashboardTabOrder"]=0,["DashboardRows"]=2,
				["DashboardColumns"]=3,["Cells"]=Rows(new JsonObject { ["DashboardCellNum"]=51,["CellRow"]=0,["CellColumn"]=1,["CellType"]="IncomeGraph",["CellSettings"]="{}" }) }) };
			Lists.Serve(ApiOperations.SetDashboardGroup,call => {
				Assert.AreEqual("A/B Example",call.Values[0]);
				return new JsonObject { ["Items"]=new JsonArray() };
			},x => path);
			B.DashboardLayout dashboardLayoutOld=new B.DashboardLayout { DashboardLayoutNum=5,DashboardTabName="Practice",DashboardRows=2,DashboardColumns=3 };
			dashboardLayoutOld.Cells.Add(new B.DashboardCell { DashboardCellNum=51,CellColumn=1,CellType=B.DashboardCellType.IncomeGraph,CellSettings="{}" });
			B.DashboardLayout dashboardLayout=dashboardLayoutOld.Copy();
			dashboardLayout.Cells=new List<B.DashboardCell> { new B.DashboardCell { CellRow=1,CellType=B.DashboardCellType.ProductionGraph,CellSettings="{\"a\":1}" } };
			B.DashboardLayouts.SetDashboardLayout(new List<B.DashboardLayout> { dashboardLayout },"A/B Example",new List<B.DashboardLayout> { dashboardLayoutOld });
			JsonObject jsonObjectCell=_kit.GetBody()["Items"]![0]!["Cells"]![0]!.AsObject();
			Assert.AreEqual("{\"a\":1}",(string)jsonObjectCell["CellSettings"]!,"The program's own text, as it is.");
			Assert.AreEqual("ProductionGraph",(string)jsonObjectCell["CellType"]!);
			AssertRequests("GET "+path,"PUT "+path);
			Documents[path]["Items"]![0]!["DashboardLayoutNum"]=6;//saved elsewhere: new keys
			AssertChangedElsewhere("group",() => B.DashboardLayouts.SetDashboardLayout(new List<B.DashboardLayout>(),"A/B Example",new List<B.DashboardLayout> { dashboardLayoutOld }));
		}
		#endregion Graphic reports

		#region Required fields
		[TestMethod]
		public void RequiredFields_AddedAndRemoved_AllAtOnce() {
			Lists.Serve(ApiOperations.AddRequiredFields,x => new JsonObject { ["Items"]=new JsonArray() });
			Lists.Serve(ApiOperations.RemoveRequiredFields,x => null);
			B.RequiredFields.InsertMany(B.RequiredFieldType.PatientInfo,new List<B.RequiredFieldName> { B.RequiredFieldName.Birthdate,B.RequiredFieldName.MedicaidState });
			Assert.AreEqual("{\"FieldNames\":[\"Birthdate\",\"MedicaidState\"],\"FieldType\":\"PatientInfo\"}",_kit.GetBody().ToJsonString());
			B.RequiredFields.DeleteMany(new List<long> { 4,5 });
			Assert.AreEqual("{\"RequiredFieldNums\":[4,5]}",_kit.GetBody().ToJsonString());
			AssertRequests("POST /requiredfields/Add","POST /requiredfields/Remove");
		}

		[TestMethod]
		public void RequiredFieldConditions_OfOneType_ReplacedInOneSave_AndMovedToAnotherType() {
			const string pathBirthdate="/requiredfields/4/Conditions/Birthdate";
			const string pathGender="/requiredfields/4/Conditions/Gender";
			Documents[pathBirthdate]=new JsonObject { ["Items"]=Rows(new JsonObject { ["RequiredFieldConditionNum"]=41,["RequiredFieldNum"]=4,["ConditionType"]="Birthdate",
				["Operator"]="LessThan",["ConditionValue"]="18",["ConditionRelationship"]="None" }) };
			Documents[pathGender]=new JsonObject { ["Items"]=new JsonArray() };
			Lists.Serve(ApiOperations.SetRequiredFieldConditions,call => Documents["/requiredfields/4/Conditions/"+call.Values[1]]=call.Body.DeepClone().AsObject(),
				call => "/requiredfields/4/Conditions/"+call.Values[1]);
			List<B.RequiredFieldCondition> listOld=new List<B.RequiredFieldCondition> { new B.RequiredFieldCondition { RequiredFieldConditionNum=41,RequiredFieldNum=4,
				ConditionType=B.RequiredFieldName.Birthdate,Operator=B.ConditionOperator.LessThan,ConditionValue="18" } };
			List<B.RequiredFieldCondition> listNew=B.RequiredFieldConditions.GetRangeConditions(4,B.RequiredFieldName.Birthdate,"5",0,"18",1,0,out string problem);
			Assert.AreEqual("",problem);
			Lists.RefusalNext=new FakeSetupListsApi.Refusal(400,"validation_failed","The request is invalid.",x => x["errors"]=new JsonArray(
				new JsonObject { ["field"]="Items[0].ConditionValue",["code"]="invalid",["message"]="Please enter a valid integer." }));
			Assert.IsFalse(SetupListRefusal.TrySave(() => B.RequiredFieldConditions.SetConditions(4,B.RequiredFieldName.Birthdate,listNew,listOld),out string refusal));
			Assert.AreEqual("Please enter a valid integer.",refusal,"The field's words, not \"The request is invalid.\".");
			Assert.AreEqual(1,Documents[pathBirthdate]["Items"]!.AsArray().Count,"The stored condition is as it was.");
			_kit.TakeRequests();
			B.RequiredFieldConditions.SetConditions(4,B.RequiredFieldName.Birthdate,listNew,listOld);
			Assert.AreEqual("[{\"ConditionRelationship\":\"And\",\"ConditionValue\":\"5\",\"Operator\":\"GreaterThan\"},{\"ConditionRelationship\":\"And\",\"ConditionValue\":\"18\","
				+"\"Operator\":\"LessThan\"}]",_kit.GetBody()["Items"]!.ToJsonString());
			AssertRequests("GET "+pathBirthdate,"PUT "+pathBirthdate);
			//The window, opened for an age, now has a gender: the new condition first, then the old one goes.
			Documents[pathBirthdate]=new JsonObject { ["Items"]=Rows(new JsonObject { ["RequiredFieldConditionNum"]=41,["Operator"]="LessThan",["ConditionValue"]="18",
				["ConditionRelationship"]="None" }) };
			B.RequiredFieldConditions.SetConditions(4,B.RequiredFieldName.Gender,new List<B.RequiredFieldCondition> { new B.RequiredFieldCondition { RequiredFieldNum=4,
				ConditionType=B.RequiredFieldName.Gender,Operator=B.ConditionOperator.Equals,ConditionValue="Female" } },listOld);
			AssertRequests("GET "+pathGender,"PUT "+pathGender,"GET "+pathBirthdate,"PUT "+pathBirthdate);
			Assert.AreEqual(0,Documents[pathBirthdate]["Items"]!.AsArray().Count);
			AssertChangedElsewhere("condition",() => B.RequiredFieldConditions.SetConditions(4,B.RequiredFieldName.Birthdate,new List<B.RequiredFieldCondition>(),listOld));
		}
		#endregion Required fields
	}
}
