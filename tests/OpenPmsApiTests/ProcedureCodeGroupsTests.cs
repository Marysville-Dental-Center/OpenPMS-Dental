// SEAT-DATE-3 (docs/specs/seat-date-claims.md, sections 6 and 8): the editor of the setting type ProcedureCodeGroups without a window or a
// database: the round trip of the API's value through the grid's rows (unchanged groups exactly as they came, members this build does not know
// kept), the checks before a save (a name given and unique, codes and ranges well formed, both ends of one length, a preparation code in one group
// only, the limits), the picker's codes added, the row's summary, the settings row of the catalog (its kind, value text, a value of another
// shape read only, SetValue), the Workflow window's form field (its kind, nothing sent unless changed, the new groups sent), and the API's field
// errors under their group, also from the fake API's 422. Synthetic data only: the program's own no-fee codes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProcedureCodeGroupsTests {
		public const string Key="Workflow.SeatDate.CodeGroups";

		///<summary>Three fictional groups, written with the program's no-fee codes; the second has a member this build does not know.</summary>
		public const string ValueJson="[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122-N4126\"],\"SeatCodes\":[\"N4118\",\"N4119\",\"N4136\"]},"
			+"{\"Name\":\"Veneers\",\"PrepCodes\":[\"N4106\"],\"SeatCodes\":[\"N4108\"],\"Note\":\"kept\"},"
			+"{\"Name\":\"Bridges\",\"PrepCodes\":[\"N4120\",\"N4121\"],\"SeatCodes\":[\"N4127\"]}]";

		///<summary>The catalog entry as the specification describes it (Workflow Setup changes it).</summary>
		public static SystemSetting MakeEntry(int order=20) {
			return new SystemSetting { Part="Workflow",Group="Claims dated on the seat",Key=Key,Label="Seat codes and the preparation codes they release",
				Type="ProcedureCodeGroups",Kind="Setting",Permission="WorkflowSetup",Order=order,
				Description="Procedures with a preparation code wait for a seat code of the same group.",
				Default=JsonDocument.Parse(ValueJson).RootElement.Clone() };
		}

		private static ApiSettingsEditor Editor(FakeSettingsApi fakeSettingsApi) {
			return new ApiSettingsEditor(fakeSettingsApi.GetCatalog("Workflow"),fakeSettingsApi.GetValues("Workflow"),ApiSettingReferences.None);
		}

		private static FakeSettingsApi FakeWithGroups(string json=ValueJson) {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddEntry(MakeEntry(),JsonNode.Parse(json));
			return fakeSettingsApi;
		}

		[TestMethod]
		public void RoundTrip_Unchanged_ExactlyAsItCame() {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=ProcedureCodeGroupsEditor.FromValue(JsonNode.Parse(ValueJson));
			Assert.AreEqual(3,procedureCodeGroupsEditor.Rows.Count);
			Assert.AreEqual("Crowns",procedureCodeGroupsEditor.Rows[0].Name);
			Assert.AreEqual("N4122-N4126",procedureCodeGroupsEditor.Rows[0].PrepCodesText);
			Assert.AreEqual("N4118, N4119, N4136",procedureCodeGroupsEditor.Rows[0].SeatCodesText);
			Assert.AreEqual("N4120, N4121",procedureCodeGroupsEditor.Rows[2].PrepCodesText);
			Assert.IsTrue(procedureCodeGroupsEditor.TryBuild(out JsonArray jsonArray,out List<ProcedureCodeGroupProblem> listProblems),
				string.Join(" | ",listProblems));
			Assert.AreEqual(JsonNode.Parse(ValueJson)!.ToJsonString(),jsonArray.ToJsonString());
		}

		[TestMethod]
		public void RoundTrip_Edited_CodesParsed_UnknownMembersKept_NewGroupAdded() {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=ProcedureCodeGroupsEditor.FromValue(JsonNode.Parse(ValueJson));
			procedureCodeGroupsEditor.Rows[1].PrepCodesText=" N4106 ;N4106,\r\nN4123 - N4124 ";//a repeat dropped, spaces around the dash removed
			procedureCodeGroupsEditor.Rows[0].PrepCodesText="N4125-N4126";
			int index=procedureCodeGroupsEditor.Add();
			procedureCodeGroupsEditor.Rows[index].Name="  Posts  ";
			procedureCodeGroupsEditor.Rows[index].PrepCodesText="N4122";
			procedureCodeGroupsEditor.Rows[index].SeatCodesText="N4108";
			Assert.IsTrue(procedureCodeGroupsEditor.TryBuild(out JsonArray jsonArray,out List<ProcedureCodeGroupProblem> listProblems),
				string.Join(" | ",listProblems));
			Assert.AreEqual(4,jsonArray.Count);
			Assert.AreEqual("[\"N4106\",\"N4123-N4124\"]",jsonArray[1]!["PrepCodes"]!.ToJsonString());
			Assert.AreEqual("kept",jsonArray[1]!["Note"]!.GetValue<string>(),"A member this build does not know is kept.");
			Assert.AreEqual("{\"Name\":\"Posts\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4108\"]}",jsonArray[3]!.ToJsonString());
			procedureCodeGroupsEditor.Delete(3);
			procedureCodeGroupsEditor.Delete(9);//out of range: nothing
			Assert.AreEqual(3,procedureCodeGroupsEditor.Rows.Count);
		}

		[TestMethod]
		public void Check_NamesCodesRangesAndOneGroupOnly_EachUnderItsGroup() {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=new ProcedureCodeGroupsEditor();
			void Add(string name,string prep,string seat) {
				int index=procedureCodeGroupsEditor.Add();
				procedureCodeGroupsEditor.Rows[index].Name=name;
				procedureCodeGroupsEditor.Rows[index].PrepCodesText=prep;
				procedureCodeGroupsEditor.Rows[index].SeatCodesText=seat;
			}
			Add("Crowns","N4122-N4126","N4118");
			Add("","N4106","N4108");//row 2: no name
			Add("crowns","N4124","N4119");//row 3: the name again (case aside) and a code inside Crowns' range
			Add("Veneers","N4126-N4122, N412-N4126, N41 06, N4106-, 1234567890123456","N4118-N4119, N4108");
			Add("Posts","","");
			List<ProcedureCodeGroupProblem> listProblems=procedureCodeGroupsEditor.Check();
			string Texts(int index) {
				return string.Join(" | ",listProblems.Where(x => x.GroupIndex==index).Select(x => x.Text));
			}
			Assert.AreEqual("",Texts(0),"The first group is fine.");
			Assert.AreEqual("A name is needed.",Texts(1));
			Assert.AreEqual("Row 2",listProblems.First(x => x.GroupIndex==1).GroupName,"A group without a name is named by its row.");
			StringAssert.Contains(Texts(2),"Row 1 has the same name.");
			StringAssert.Contains(Texts(2),"\"N4124\" is also in the preparation codes of Crowns (\"N4122-N4126\"); a code may be in one group only.");
			string veneers=Texts(3);
			StringAssert.Contains(veneers,"\"N4126-N4122\": the first code of the range comes after the last.");
			StringAssert.Contains(veneers,"\"N412-N4126\": both ends of a range need the same number of characters.");
			StringAssert.Contains(veneers,"\"N41 06\" is not a code or a range");
			StringAssert.Contains(veneers,"\"N4106-\" is not a code or a range");
			StringAssert.Contains(veneers,"\"1234567890123456\" is longer than a code (15 characters).");
			StringAssert.Contains(veneers,"\"N4118-N4119\": a seat code is one code, not a range.");
			Assert.IsFalse(veneers.Contains("also in"),"A range that is not well formed is not compared with the others.");
			Assert.AreEqual("A preparation code is needed. | A seat code is needed.",Texts(4));
			Assert.IsFalse(procedureCodeGroupsEditor.TryBuild(out JsonArray _,out List<ProcedureCodeGroupProblem> listProblemsBuild));
			Assert.AreEqual(listProblems.Count,listProblemsBuild.Count);
			string text=ProcedureCodeGroupsEditor.GetProblemText(listProblems);
			string[] arrayLines=text.Split(Environment.NewLine);
			Assert.AreEqual(4,arrayLines.Length,"One line per group with problems, in the groups' order.");
			StringAssert.StartsWith(arrayLines[0],"Row 2: A name is needed.");
			StringAssert.StartsWith(arrayLines[1],"crowns: ");
			StringAssert.StartsWith(arrayLines[3],"Posts: A preparation code is needed. A seat code is needed.");
		}

		[TestMethod]
		public void Check_Limits_AndOverlapOnlyBetweenCodesOfOneLength() {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=new ProcedureCodeGroupsEditor();
			int index=procedureCodeGroupsEditor.Add();
			procedureCodeGroupsEditor.Rows[index].Name=new string('x',101);
			procedureCodeGroupsEditor.Rows[index].PrepCodesText=string.Join(",",Enumerable.Range(0,201).Select(x => "N"+x.ToString("0000")));
			procedureCodeGroupsEditor.Rows[index].SeatCodesText=string.Join(",",Enumerable.Range(0,51).Select(x => "S"+x.ToString("000")));
			List<string> listTexts=procedureCodeGroupsEditor.Check().Select(x => x.Text).ToList();
			CollectionAssert.Contains(listTexts,"The name is longer than 100 characters.");
			CollectionAssert.Contains(listTexts,"At most 200 preparation codes and ranges.");
			CollectionAssert.Contains(listTexts,"At most 50 seat codes.");
			//Ranges of different lengths never hold each other's codes: no overlap between N4122-N4126 and N41220.
			ProcedureCodeGroupsEditor procedureCodeGroupsEditorLengths=ProcedureCodeGroupsEditor.FromValue(JsonNode.Parse(
				"[{\"Name\":\"A\",\"PrepCodes\":[\"N4122-N4126\"],\"SeatCodes\":[\"N4118\"]},{\"Name\":\"B\",\"PrepCodes\":[\"N41220\",\"N4127-N4130\"],\"SeatCodes\":[\"N4118\"]}]"));
			Assert.AreEqual(0,procedureCodeGroupsEditorLengths.Check().Count,"A seat code may be in two groups; ranges side by side do not overlap.");
		}

		[TestMethod]
		public void AddCodes_PickedCodesAfterTheListed_NoneTwice() {
			ProcedureCodeGroupsEditor procedureCodeGroupsEditor=ProcedureCodeGroupsEditor.FromValue(JsonNode.Parse(ValueJson));
			string text=procedureCodeGroupsEditor.AddCodes(0,ProcedureCodeGroupColumn.PrepCodes,new[] { "N4124","N4106"," N4127 ","" });
			Assert.AreEqual("N4122-N4126, N4106, N4127",text,"N4124 is inside the range already; blanks are left out.");
			Assert.AreEqual(text,procedureCodeGroupsEditor.Rows[0].PrepCodesText);
			Assert.AreEqual("N4118, N4119, N4136",procedureCodeGroupsEditor.AddCodes(0,ProcedureCodeGroupColumn.SeatCodes,new[] { "N4119" }));
			Assert.AreEqual("Crowns",procedureCodeGroupsEditor.AddCodes(0,ProcedureCodeGroupColumn.Name,new[] { "N4119" }),"Codes are not added to the name.");
		}

		[TestMethod]
		public void Summary_CountAndNames_AsManyAsFit() {
			Assert.AreEqual("No groups",ProcedureCodeGroupsEditor.GetSummary(new List<string>()));
			Assert.AreEqual("1 group: Crowns",ProcedureCodeGroupsEditor.GetSummary(new List<string> { "Crowns" }));
			List<string> listNames=ProcedureCodeGroupsEditor.GetNames(JsonNode.Parse(ValueJson));
			CollectionAssert.AreEqual(new[] { "Crowns","Veneers","Bridges" },listNames);
			Assert.AreEqual("3 groups: Crowns, Veneers, Bridges",ProcedureCodeGroupsEditor.GetSummary(listNames));
			Assert.AreEqual("3 groups: Crowns, ...",ProcedureCodeGroupsEditor.GetSummary(listNames,x => x.Length<=24));
			Assert.AreEqual("3 groups",ProcedureCodeGroupsEditor.GetSummary(listNames,x => x.Length<=10));
			Assert.AreEqual("2 groups: (no name), Crowns",ProcedureCodeGroupsEditor.GetSummary(new List<string> { "","Crowns" }));
		}

		[TestMethod]
		public void IsValue_OnlyGroupsOfTheSpecificationsShape() {
			Assert.IsTrue(ProcedureCodeGroupsEditor.IsValue(JsonNode.Parse(ValueJson)));
			Assert.IsTrue(ProcedureCodeGroupsEditor.IsValue(new JsonArray()));
			Assert.IsFalse(ProcedureCodeGroupsEditor.IsValue(null));
			Assert.IsFalse(ProcedureCodeGroupsEditor.IsValue(JsonNode.Parse("[\"N4118\"]")));
			Assert.IsFalse(ProcedureCodeGroupsEditor.IsValue(JsonNode.Parse("[{\"Name\":\"A\",\"PrepCodes\":[\"N4122\"]}]")),"SeatCodes missing.");
			Assert.IsFalse(ProcedureCodeGroupsEditor.IsValue(JsonNode.Parse("[{\"Name\":\"A\",\"PrepCodes\":[4122],\"SeatCodes\":[]}]")),"A code is a text.");
			Assert.IsFalse(ProcedureCodeGroupsEditor.IsValue(JsonNode.Parse("{\"Name\":\"A\"}")));
		}

		[TestMethod]
		public void SettingsRow_KindSummarySetValueAndChanges() {
			ApiSettingsEditor apiSettingsEditor=Editor(FakeWithGroups());
			ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(Key);
			Assert.AreEqual(ApiSettingKind.ProcedureCodeGroups,apiSettingRow.Kind);
			Assert.AreEqual(ApiSettingKind.ProcedureCodeGroups,ApiSettingsEditor.GetKind("ProcedureCodeGroups","","",0,ApiSettingReferences.None));
			Assert.AreEqual("3 groups: Crowns, Veneers, Bridges",apiSettingsEditor.GetValueText(apiSettingRow));
			Assert.AreEqual("3 groups: Crowns, Veneers, Bridges",apiSettingsEditor.GetDefaultText(apiSettingRow));
			Assert.AreEqual(JsonNode.Parse(ValueJson)!.ToJsonString(),apiSettingsEditor.GetEditText(apiSettingRow));
			Assert.IsFalse(apiSettingsEditor.HasChanges);
			string problem=apiSettingsEditor.SetValue(Key,"[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]},"
				+"{\"Name\":\"Veneers\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4108\"]}]");
			StringAssert.StartsWith(problem,apiSettingRow.Label+":"+Environment.NewLine+"Veneers: \"N4122\" is also in the preparation codes of Crowns");
			Assert.IsFalse(apiSettingsEditor.HasChanges,"Refused: the value kept.");
			StringAssert.Contains(apiSettingsEditor.SetValue(Key,"{\"Name\":\"Crowns\"}"),"not a list of code groups");
			StringAssert.Contains(apiSettingsEditor.SetValue(Key,"[{"),"not a list of code groups");
			Assert.AreEqual("",apiSettingsEditor.SetValue(Key,"[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]}]"));
			Assert.AreEqual("1 group: Crowns",apiSettingsEditor.GetValueText(apiSettingRow));
			JsonObject jsonObjectChanges=apiSettingsEditor.GetChanges();
			Assert.AreEqual("{\""+Key+"\":[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]}]}",jsonObjectChanges.ToJsonString());
			CollectionAssert.AreEqual(new[] { "WorkflowSetup" },apiSettingsEditor.GetPermissionsNeeded());
		}

		[TestMethod]
		public void SettingsRow_AValueOfAnotherShape_ReadOnly_ShownAsItCame() {
			ApiSettingsEditor apiSettingsEditor=Editor(FakeWithGroups("[\"N4118\"]"));
			ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(Key);
			Assert.AreEqual(ApiSettingKind.ReadOnly,apiSettingRow.Kind);
			Assert.AreEqual("Its value is not what the catalog describes; it is kept as it is.",apiSettingRow.ReadOnlyReason);
			Assert.AreEqual("[\"N4118\"]",apiSettingsEditor.GetValueText(apiSettingRow));
		}

		[TestMethod]
		public void FieldErrors_UnderTheirGroup_TheKeyAloneUnderTheSetting() {
			List<string> listNames=ProcedureCodeGroupsEditor.GetNames(JsonNode.Parse(ValueJson));
			List<ApiFieldError> listFieldErrors=new List<ApiFieldError> {
				new ApiFieldError("Values."+Key+"[2].PrepCodes[1]","N4121 is also a preparation code of Crowns.","invalid_setting_value"),
				new ApiFieldError(Key+"[0].Name","Too long.","invalid_setting_value"),
				new ApiFieldError("Values."+Key,"Some groups cannot be saved.","invalid_setting_value"),
				new ApiFieldError("Values."+Key+"[7].SeatCodes","No such code.","invalid_setting_value"),
				new ApiFieldError("Values.Workflow.SeatDate.NotBookedDays","Out of range.","invalid_setting_value"),
			};
			List<ProcedureCodeGroupProblem> listProblems=ProcedureCodeGroupsEditor.GetFieldErrors(Key,listNames,listFieldErrors);
			Assert.AreEqual(4,listProblems.Count,"The other key's error is not about the groups.");
			Assert.AreEqual(2,listProblems[0].GroupIndex);
			Assert.AreEqual("Bridges: Preparation codes: N4121 is also a preparation code of Crowns.",listProblems[0].ToString());
			Assert.AreEqual("Crowns: Name: Too long.",listProblems[1].ToString());
			Assert.AreEqual(-1,listProblems[2].GroupIndex);
			Assert.AreEqual("Row 8: Seat codes: No such code.",listProblems[3].ToString(),"An index past the groups sent is named by its row.");
			Assert.AreEqual("Some groups cannot be saved."+Environment.NewLine+"Crowns: Name: Too long."+Environment.NewLine
				+"Bridges: Preparation codes: N4121 is also a preparation code of Crowns."+Environment.NewLine+"Row 8: Seat codes: No such code.",
				ProcedureCodeGroupsEditor.GetProblemText(listProblems));
		}

		[TestMethod]
		public void Save_Refused422_PrepCodeInTwoGroups_TheLaterGroupNamed_InTheSavesProblem() {
			using ApiTestKitRig rig=new ApiTestKitRig();
			rig.Server.Settings.AddEntry(MakeEntry(),JsonNode.Parse(ValueJson));
			ApiSettingsSection apiSettingsSection=rig.Read("Workflow");
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None);
			//The fake API compares the texts; the program's check compares the ranges, so this one is sent as the program would not send it.
			string json="[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]},{\"Name\":\"Veneers\",\"PrepCodes\":[\"N4106\"],\"SeatCodes\":[\"N4108\"]},"
				+"{\"Name\":\"Bridges\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4127\"]}]";
			typeof(ApiSettingRow).GetProperty("Value",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
				.SetValue(apiSettingsEditor.GetRow(Key),JsonNode.Parse(json));
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => rig.Client.SaveValues("Workflow",apiSettingsEditor.GetChanges(),
				apiSettingsSection.ETag,apiSettingsSection.Entries));
			Assert.AreEqual(422,apiException.Status);
			Assert.AreEqual(1,apiException.FieldErrors.Count);
			Assert.AreEqual("Values."+Key+"[2].PrepCodes",apiException.FieldErrors[0].Field,
				"A code in two groups names the later group, counted from 0 (OpenPMS-Dental-API 24eb89d).");
			Assert.AreEqual(apiSettingsEditor.GetRow(Key).Label+":"+Environment.NewLine+"Bridges: Preparation codes: N4122 is also a preparation code of Crowns.",
				apiSettingsEditor.GetSaveProblem(apiException),"Under the later group (Bridges), not the earlier one (Crowns).");
		}

		[TestMethod]
		public void WorkflowForm_CodeGroupsField_SentOnlyWhenChanged() {
			FakeSettingsApi fakeSettingsApi=FakeWithGroups();
			ApiSettingsEditor apiSettingsEditor=Editor(fakeSettingsApi);
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(apiSettingsEditor,null,x => true);
			Assert.IsTrue(workflowSettingsCatalog.CanEdit);
			WorkflowForm workflowForm=new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,WorkflowTime.Utc);
			WorkflowField workflowField=workflowForm.ListFields.Single(x => x.Name=="CodeGroups");
			Assert.AreEqual(WorkflowFieldKind.ProcedureCodeGroups,workflowField.Kind);
			Assert.IsTrue(workflowField.IsEditable);
			Assert.AreEqual(3,workflowField.ListRows.Count);
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectNone,out List<string> listProblemsNone),
				string.Join(" | ",listProblemsNone));
			Assert.AreEqual(0,jsonObjectNone.Count,"Not edited: nothing sent.");
			workflowField.ListRows=new List<JsonObject> { JsonNode.Parse("{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]}")!.AsObject() };
			workflowField.IsChanged=true;
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out List<string> listProblems),string.Join(" | ",listProblems));
			Assert.AreEqual("{\""+Key+"\":[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122\"],\"SeatCodes\":[\"N4118\"]}]}",jsonObjectChanges.ToJsonString());
			//Without the permission, or with a value of another shape: shown, not changed.
			WorkflowSettingsCatalog workflowSettingsCatalogNotAllowed=new WorkflowSettingsCatalog(Editor(fakeSettingsApi),null,x => false);
			WorkflowForm workflowFormNotAllowed=new WorkflowForm(workflowSettingsCatalogNotAllowed.Schema,workflowSettingsCatalogNotAllowed.Value,WorkflowTime.Utc);
			WorkflowField workflowFieldNotAllowed=workflowFormNotAllowed.ListFields.Single(x => x.Name=="CodeGroups");
			Assert.AreEqual(WorkflowFieldKind.ProcedureCodeGroups,workflowFieldNotAllowed.Kind);
			Assert.IsFalse(workflowFieldNotAllowed.IsEditable);
			WorkflowSettingsCatalog workflowSettingsCatalogShape=new WorkflowSettingsCatalog(Editor(FakeWithGroups("[\"N4118\"]")),null,x => true);
			WorkflowForm workflowFormShape=new WorkflowForm(workflowSettingsCatalogShape.Schema,workflowSettingsCatalogShape.Value,WorkflowTime.Utc);
			Assert.AreEqual(WorkflowFieldKind.ReadOnlyJson,workflowFormShape.ListFields.Single(x => x.Name=="CodeGroups").Kind);
		}
	}

	///<summary>A fake API and a session on it, for the code groups' save.</summary>
	public sealed class ApiTestKitRig:IDisposable {
		public FakeApiServer Server { get; }
		public ApiTransport Transport { get; }
		public ApiSession Session { get; }
		public ApiETags ETags { get; }=new ApiETags();
		public ApiSettingsClient Client { get; }
		public List<string> ListLog { get; }=new List<string>();

		public ApiTestKitRig() {
			Server=ApiTestKit.StartServer();
			Transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			Session=ApiSession.Open(Transport,TimeProvider.System,7,ApiAuthMethod.Password,"WS-EXAMPLE");
			Client=new ApiSettingsClient(() => Session,ETags);
		}

		public ApiSettingsSection Read(string part) {
			return ApiSettingsClient.Read(() => Session,ETags,part,"api.example.com");
		}

		public void Dispose() {
			Transport.Dispose();
			Server.Dispose();
		}
	}
}
