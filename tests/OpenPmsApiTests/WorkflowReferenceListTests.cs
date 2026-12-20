// SEAT-DATE-3 (docs/specs/seat-date-claims.md, section 6): a ReferenceList entry of the settings catalog in Workflow Setup without a window or a
// database: Edit Setting's filter (what is checked stays checked while the filter hides it, the value in the list's order), the row's one-line
// summary, the form's field of a known kind (the records' numbers, nothing sent unless changed, the records picked sent and saved by the fake API),
// a Derived one shown by its names read only, and a kind this build does not know, or a value of another shape, read only and never sent.
// Fictional carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class WorkflowReferenceListTests {
		public const string Key="Workflow.SeatDate.Carriers";

		///<summary>Fictional carriers, in the program's order (by name); one hidden.</summary>
		public static ApiSettingReferences Carriers() {
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> {
				["Carrier"]=new List<ApiSettingChoice> {
					new ApiSettingChoice(5,"Contoso Dental"),
					new ApiSettingChoice(7,"Fabrikam Benefits"),
					new ApiSettingChoice(9,"Northwind Dental Plan",isHidden:true),
					new ApiSettingChoice(12,"Tailspin Mutual"),
				},
			});
		}

		public static SystemSetting MakeEntry(string referenceKind="Carrier",string kind="Setting") {
			SystemSetting systemSetting=new SystemSetting { Part="Workflow",Group="Claims dated on the seat",Key=Key,Label="Carriers listed",
				Type="ReferenceList",ReferenceKind=referenceKind,Kind=kind,Permission="WorkflowSetup",Order=2,
				Default=JsonDocument.Parse("[]").RootElement.Clone() };
			if(kind=="Derived") {
				systemSetting.Permission="";
				systemSetting.Value=JsonDocument.Parse("[12,5]").RootElement.Clone();
			}
			return systemSetting;
		}

		private static (WorkflowSettingsCatalog catalog,WorkflowForm form,WorkflowField field) Build(FakeSettingsApi fakeSettingsApi,bool isAllowed=true) {
			ApiSettingsEditor apiSettingsEditor=new ApiSettingsEditor(fakeSettingsApi.GetCatalog("Workflow"),fakeSettingsApi.GetValues("Workflow"),Carriers());
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(apiSettingsEditor,null,x => isAllowed);
			WorkflowForm workflowForm=new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,WorkflowTime.Utc);
			return (workflowSettingsCatalog,workflowForm,workflowForm.ListFields.Single(x => x.Name=="Carriers"));
		}

		private static FakeSettingsApi Fake(JsonNode? value,string referenceKind="Carrier") {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddEntry(MakeEntry(referenceKind),value);
			return fakeSettingsApi;
		}

		[TestMethod]
		public void Filter_ShowsWhatHoldsTheText_KeepsTheHiddenChecks_ValueInTheListsOrder() {
			ApiSettingOptionFilter apiSettingOptionFilter=new ApiSettingOptionFilter(new List<ApiSettingOption> {
				new ApiSettingOption("5","Contoso Dental",false),
				new ApiSettingOption("7","Fabrikam Benefits",false),
				new ApiSettingOption("12","Tailspin Mutual",true),
			});
			Assert.AreEqual(3,apiSettingOptionFilter.GetShown("").Count);
			List<ApiSettingOption> listShown=apiSettingOptionFilter.GetShown("  dental ");
			Assert.AreEqual("Contoso Dental",string.Join("|",listShown.Select(x => x.Text)),"Case ignored, spaces around the filter ignored.");
			apiSettingOptionFilter.SetSelected("5",true);
			apiSettingOptionFilter.SetSelected("99",true);//not in the list: ignored
			Assert.AreEqual("5,12",apiSettingOptionFilter.GetValueText(),"Tailspin Mutual stays checked while the filter hides it.");
			Assert.AreEqual(2,apiSettingOptionFilter.CountSelected);
			Assert.IsTrue(apiSettingOptionFilter.GetShown("").Single(x => x.Value=="12").IsSelected);
			Assert.AreEqual(0,apiSettingOptionFilter.GetShown("Payer").Count);
			apiSettingOptionFilter.SetSelected("12",false);
			Assert.AreEqual("5",apiSettingOptionFilter.GetValueText());
		}

		[TestMethod]
		public void Summary_NamesWhileTheyFit_ThenAndMore_ThenACount() {
			List<string> listNames=new List<string> { "Contoso Dental","Fabrikam Benefits","Tailspin Mutual" };
			Assert.AreEqual("None",ApiSettingOptionFilter.GetSummary(new List<string>()));
			Assert.AreEqual("Contoso Dental, Fabrikam Benefits, Tailspin Mutual",ApiSettingOptionFilter.GetSummary(listNames));
			Assert.AreEqual("Contoso Dental and 2 more",ApiSettingOptionFilter.GetSummary(listNames,x => x.Length<=26));
			Assert.AreEqual("3 chosen",ApiSettingOptionFilter.GetSummary(listNames,x => x.Length<=10));
		}

		[TestMethod]
		public void KnownKind_AFieldOfItsOwn_NothingSentUnlessChanged_ThePickedSentAndSaved() {
			FakeSettingsApi fakeSettingsApi=Fake(JsonNode.Parse("[12,404]"));
			(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm,WorkflowField workflowField)=Build(fakeSettingsApi);
			Assert.AreEqual(WorkflowFieldKind.ReferenceList,workflowField.Kind);
			Assert.IsTrue(workflowField.IsEditable);
			Assert.AreEqual("Carrier",workflowField.Reference);
			CollectionAssert.AreEqual(new List<long> { 12,404 },workflowField.ListNums);
			CollectionAssert.AreEqual(new List<string> { "Tailspin Mutual","Carrier 404" },workflowSettingsCatalog.GetNames(workflowField),
				"A carrier this computer does not have is named by its number.");
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectNone,out List<string> listProblemsNone),string.Join(" | ",listProblemsNone));
			Assert.AreEqual(0,jsonObjectNone.Count,"Not edited: nothing sent.");
			//Cancelled: nothing changes.
			Assert.IsFalse(workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => false));
			Assert.IsFalse(workflowField.IsChanged);
			//Edit Setting as the user leaves it: the visible carriers and the ones the row names, filtered, Contoso and Fabrikam checked, Tailspin not.
			bool isChanged=workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => {
				List<ApiSettingOption> listOptions=editor.GetOptions(row);
				Assert.AreEqual("Contoso Dental|Fabrikam Benefits|Tailspin Mutual|Carrier 404",string.Join("|",listOptions.Select(x => x.Text)),
					"The hidden carrier is offered only when the row names it.");
				Assert.AreEqual("12,404",string.Join(",",listOptions.Where(x => x.IsSelected).Select(x => x.Value)));
				ApiSettingOptionFilter apiSettingOptionFilter=new ApiSettingOptionFilter(listOptions);
				foreach(ApiSettingOption apiSettingOption in apiSettingOptionFilter.GetShown("n")) {
					apiSettingOptionFilter.SetSelected(apiSettingOption.Value,apiSettingOption.Value!="12");
				}
				Assert.AreEqual("",editor.SetValue(row.Key,apiSettingOptionFilter.GetValueText()));
				return true;
			});
			Assert.IsTrue(isChanged);
			Assert.IsTrue(workflowField.IsChanged);
			CollectionAssert.AreEqual(new List<long> { 5,7,404 },workflowField.ListNums,"In the list's order; 404, not shown by the filter, kept.");
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out List<string> listProblems),string.Join(" | ",listProblems));
			Assert.AreEqual("{\""+Key+"\":[5,7,404]}",jsonObjectChanges.ToJsonString());
			//A second edit starts from what the first left.
			workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => {
				Assert.AreEqual("5,7,404",string.Join(",",editor.GetOptions(row).Where(x => x.IsSelected).Select(x => x.Value)));
				return false;
			});
			//The fake API takes the change.
			using ApiTestKitRig rig=new ApiTestKitRig();
			rig.Server.Settings.AddEntry(MakeEntry(),JsonNode.Parse("[12,404]"));
			ApiSettingsSection apiSettingsSection=rig.Read("Workflow");
			rig.Client.SaveValues("Workflow",jsonObjectChanges,apiSettingsSection.ETag,apiSettingsSection.Entries);
			Assert.AreEqual("[5,7,404]",rig.Server.Settings.GetValue("Workflow",Key)!.ToJsonString());
		}

		[TestMethod]
		public void WithoutThePermission_ShownByName_NotChanged() {
			(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm,WorkflowField workflowField)=Build(Fake(JsonNode.Parse("[12]")),isAllowed:false);
			Assert.AreEqual(WorkflowFieldKind.ReferenceList,workflowField.Kind);
			Assert.IsFalse(workflowField.IsEditable);
			Assert.AreEqual("Tailspin Mutual",workflowSettingsCatalog.GetNames(workflowField).Single());
			Assert.IsFalse(workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => { Assert.Fail("Not opened."); return true; }));
		}

		[TestMethod]
		public void Derived_KnownKind_ShownByName_ReadOnly() {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddEntry(MakeEntry(kind:"Derived"));
			(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm,WorkflowField workflowField)=Build(fakeSettingsApi);
			Assert.AreEqual(WorkflowFieldKind.ReferenceList,workflowField.Kind);
			Assert.IsFalse(workflowField.IsEditable);
			CollectionAssert.AreEqual(new List<string> { "Tailspin Mutual","Contoso Dental" },workflowSettingsCatalog.GetNames(workflowField));
			Assert.IsFalse(workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => true));
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
			Assert.AreEqual(0,jsonObjectChanges.Count);
		}

		[TestMethod]
		public void UnknownKind_OrAValueOfAnotherShape_ReadOnly_NeverSent() {
			foreach((string referenceKind,string json) in new[] { ("Payer","[12]"),("Definition","[12]"),("Carrier","[\"Contoso Dental\"]") }) {
				(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm,WorkflowField workflowField)=Build(Fake(JsonNode.Parse(json),referenceKind));
				Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowField.Kind,referenceKind+" "+json);
				Assert.IsFalse(workflowField.IsEditable,referenceKind+" "+json);
				Assert.AreEqual(json,workflowField.Text,"Shown as it came.");
				Assert.IsFalse(workflowSettingsCatalog.EditReferenceList(workflowField,(editor,row) => { Assert.Fail("Not opened."); return true; }));
				Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
				Assert.AreEqual(0,jsonObjectChanges.Count,referenceKind+" "+json);
			}
		}
	}
}
