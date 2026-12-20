// SEAT-DATE-3 (docs/specs/seat-date-claims.md, sections 6 and 8): Workflow Setup's Settings with the claims dated on the seat as the fake API's
// catalog serves them (the group "Claims dated on the seat", its code groups a summary with Edit...), and the code groups window: the groups, and
// what is wrong listed under the grid by group. The layout audit runs everywhere; the gallery at 100% and 150% (OPMS_SEATDATE3_GALLERY) is opt-in
// and needs a connected desktop. The window is reached by reflection, so this file also builds on a tree without it (the before pictures: the
// Settings only). Fictional data only: the program's own no-fee codes.
// The carriers listed (a ReferenceList of Carrier): the row shows their names with Edit..., which opens Edit Setting with its filter box over the
// carriers (carriers-edit, and carriers-filtered with "dental" typed); on a tree without the filter, Edit Setting as it was. Fictional carriers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	public partial class WorkflowWindowGallery {
		private static readonly string[] _arraySeatDateStates={ "settings-seat-date","code-groups","code-groups-problems","code-groups-view","carriers-edit",
			"carriers-filtered" };
		private const string SeatDateGroupsJson="[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122-N4126\"],\"SeatCodes\":[\"N4118\",\"N4119\",\"N4136\"]},"
			+"{\"Name\":\"Bridges\",\"PrepCodes\":[\"N4120\",\"N4121\"],\"SeatCodes\":[\"N4127\"]},"
			+"{\"Name\":\"Veneers\",\"PrepCodes\":[\"N4106\"],\"SeatCodes\":[\"N4108\"]}]";
		///<summary>What a user typed that the window refuses: a range's ends of two lengths, a name twice, a preparation code in two groups.</summary>
		private const string SeatDateGroupsWrongJson="[{\"Name\":\"Crowns\",\"PrepCodes\":[\"N4122-N412\"],\"SeatCodes\":[\"N4118\",\"N4119\",\"N4136\"]},"
			+"{\"Name\":\"Bridges\",\"PrepCodes\":[\"N4120\",\"N4121\"],\"SeatCodes\":[\"N4127\"]},"
			+"{\"Name\":\"Veneers\",\"PrepCodes\":[\"N4106\",\"N4120\"],\"SeatCodes\":[\"N4108\"]},"
			+"{\"Name\":\"bridges\",\"PrepCodes\":[\"N4123\"],\"SeatCodes\":[\"N4127\"]}]";

		[TestMethod]
		public void LayoutAudit_SeatDateCodeGroups_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			AddSeatDateEntries(workflowHarness);
			WorkflowGalleryKit.RunSta(() => {
				foreach(string state in _arraySeatDateStates) {
					FrameworkElement? frm=CreateSeatDateWindow(state,workflowHarness);
					if(frm==null) {
						Assert.Fail("The code groups window is missing.");
					}
					listProblems.AddRange(WorkflowGalleryKit.Audit(frm!).Select(x => state+": "+x));
					List<FrameworkElement> listElements=WorkflowGalleryKit.Descendants(frm!).OfType<FrameworkElement>().ToList();
					switch(state) {
						case "settings-seat-date":
							//The row: the summary of its groups, and Edit... (Workflow Setup may change it).
							WpfControls.UI.Label labelSummary=listElements.OfType<WpfControls.UI.Label>().Single(x => x.Text.StartsWith("3 groups:",StringComparison.Ordinal));
							Assert.AreEqual("3 groups: Crowns, Bridges, Veneers",labelSummary.Text);
							Assert.IsTrue(listElements.OfType<WpfControls.UI.Button>().Any(x => x.Text=="Edit..." && x.Visibility==Visibility.Visible),"Edit... beside it.");
							//The carriers listed by their names, Edit... beside them; the carriers recognised (Derived) by name, read only.
							Assert.IsTrue(listElements.OfType<WpfControls.UI.Label>().Any(x => x.Text=="Tailspin Mutual, Contoso Dental"),"The carriers by name.");
							Assert.IsTrue(listElements.OfType<WpfControls.UI.Label>().Any(x => x.Text=="Tailspin Mutual"),"The carriers recognised by name.");
							Assert.AreEqual(2,listElements.OfType<WpfControls.UI.Button>().Count(x => x.Text=="Edit..." && x.IsEnabled),
								"Edit... for the carriers and the code groups; the carriers recognised are not changed here.");
							break;
						case "carriers-edit":
						case "carriers-filtered":
							WpfControls.UI.ListBox listBox=listElements.OfType<WpfControls.UI.ListBox>().Single(x => x.Name=="listValues");
							WpfControls.UI.TextBox textFilter=listElements.OfType<WpfControls.UI.TextBox>().Single(x => x.Name=="textFilter");
							Assert.AreEqual(Visibility.Visible,textFilter.Visibility);
							Assert.AreEqual(state=="carriers-edit" ? 3 : 1,listBox.Items.Count,"The visible carriers (the hidden one is not named), filtered.");
							Assert.AreEqual(state=="carriers-edit" ? 2 : 1,listBox.SelectedIndices.Count);
							break;
						case "code-groups":
						case "code-groups-view":
							WpfControls.UI.Grid grid=listElements.OfType<WpfControls.UI.Grid>().Single(x => x.Name=="gridGroups");
							Assert.AreEqual(3,grid.ListGridRows.Count);
							Assert.AreEqual("N4118, N4119, N4136",grid.ListGridRows[0].Cells[2].Text);
							Assert.AreEqual(state=="code-groups",grid.Columns[1].IsEditable,"Typed in place unless shown only.");
							Assert.AreEqual(state=="code-groups",listElements.OfType<WpfControls.UI.Button>().Single(x => x.Name=="butOK").Visibility==Visibility.Visible);
							break;
						case "code-groups-problems":
							WpfControls.UI.Label labelProblems=listElements.OfType<WpfControls.UI.Label>().Single(x => x.Name=="labelProblems");
							string[] arrayLines=labelProblems.Text.Split(Environment.NewLine);
							Assert.AreEqual(3,arrayLines.Length,labelProblems.Text);
							StringAssert.StartsWith(arrayLines[0],"Crowns: \"N4122-N412\": both ends of a range need the same number of characters.");
							StringAssert.StartsWith(arrayLines[1],"Veneers: \"N4120\" is also in the preparation codes of Bridges");
							StringAssert.StartsWith(arrayLines[2],"bridges: Row 2 has the same name.");
							break;
					}
				}
			});
			if(listProblems.Count>0) {
				Assert.Fail(listProblems.Count+" layout problem(s): "+string.Join(" | ",listProblems));
			}
		}

		[TestMethod]
		public void Gallery_SeatDateCodeGroups_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_SEATDATE3_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_SEATDATE3_GALLERY names the folder for the code groups pictures.");
			}
			Directory.CreateDirectory(folder!);
			using WorkflowHarness workflowHarness=new WorkflowHarness();
			AddSeatDateEntries(workflowHarness);
			WorkflowGalleryKit.RunSta(() => {
				WorkflowGalleryKit.ThrowIfNotDrawing();
				foreach(string state in _arraySeatDateStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						FrameworkElement? frm=CreateSeatDateWindow(state,workflowHarness);
						if(frm==null) {
							continue;//the before tree: no code groups window
						}
						WorkflowGalleryKit.Render(frm,Path.Combine(folder!,"seat-date-"+state+"-"+(int)Math.Round(scale*100)+".png"),scale);
					}
				}
			});
		}

		///<summary>The five entries of the claims dated on the seat in the fake API's Workflow part, as the specification lists them (OpenPMS-Dental-API
		///3a34a92, SystemSettingsPart), with fictional labels.</summary>
		private static void AddSeatDateEntries(WorkflowHarness workflowHarness) {
			const string group="Claims dated on the seat";
			FakeSettingsApi fakeSettingsApi=workflowHarness.Server.Settings;
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Workflow",Group=group,Key="Workflow.SeatDate.Payers",Label="Claims that wait for the seat",
				Type="Choice",Kind="Setting",Permission="WorkflowSetup",Order=1,Default=JsonDocument.Parse("\"Recognised\"").RootElement.Clone(),
				Choices=new List<SystemSettingChoicesItem> { new SystemSettingChoicesItem { Value="Recognised",Label="The payers recognised, and the carriers listed" },
					new SystemSettingChoicesItem { Value="Listed",Label="Only the carriers listed" },new SystemSettingChoicesItem { Value="Off",Label="None" } } },
				JsonValue.Create("Recognised"));
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Workflow",Group=group,Key="Workflow.SeatDate.Carriers",Label="Carriers listed",
				Type="ReferenceList",ReferenceKind="Carrier",Kind="Setting",Permission="WorkflowSetup",Order=2,Default=JsonDocument.Parse("[]").RootElement.Clone() },
				JsonNode.Parse("[12,5]"));
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Workflow",Group=group,Key="Workflow.SeatDate.RecognisedCarriers",Label="Carriers recognised",
				Type="ReferenceList",ReferenceKind="Carrier",Kind="Derived",Order=3,Value=JsonDocument.Parse("[12]").RootElement.Clone() });
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Workflow",Group=group,Key="Workflow.SeatDate.CodeGroups",Label="Code groups",
				Type="ProcedureCodeGroups",Kind="Setting",Permission="WorkflowSetup",Order=4,
				Description="Procedures with a group's preparation codes wait for one of its seat codes.",
				Default=JsonDocument.Parse(SeatDateGroupsJson).RootElement.Clone() },JsonNode.Parse(SeatDateGroupsJson));
			fakeSettingsApi.AddEntry(new SystemSetting { Part="Workflow",Group=group,Key="Workflow.SeatDate.NotBookedDays",Label="Alert when no seat is booked after",
				Type="Integer",Kind="Setting",Permission="WorkflowSetup",Order=5,Minimum=1,Maximum=365,Unit="days",
				Default=JsonDocument.Parse("14").RootElement.Clone() },JsonValue.Create(14L));
		}

		///<summary>Fictional carriers, in the program's order (by name); one hidden. The task priorities too: the program reads every category
		///from the database, and one the lists do not name is shown read only.</summary>
		private static ApiSettingReferences SeatDateCarriers() {
			return ApiSettingReferences.FromLists(new Dictionary<string,List<ApiSettingChoice>> {
				["Carrier"]=new List<ApiSettingChoice> { new ApiSettingChoice(5,"Contoso Dental"),new ApiSettingChoice(7,"Fabrikam Benefits"),
					new ApiSettingChoice(9,"Northwind Dental Plan",isHidden:true),new ApiSettingChoice(12,"Tailspin Mutual") },
				["Definition:TaskPriorities"]=new List<ApiSettingChoice> { new ApiSettingChoice(21,"High"),new ApiSettingChoice(22,"Normal") },
			});
		}

		private static FrameworkElement? CreateSeatDateWindow(string state,WorkflowHarness workflowHarness) {
			WorkflowWindowContext workflowWindowContext=CreateContext(workflowHarness,isSetup:true);
			workflowWindowContext.Part=WorkflowPart.Setup;
			//The records the catalog's entries name (a tree before SEAT-DATE-3's ReferenceList has no such property).
			typeof(WorkflowWindowContext).GetProperty("References")?.SetValue(workflowWindowContext,SeatDateCarriers());
			if(state=="carriers-edit" || state=="carriers-filtered") {
				FakeSettingsApi fakeSettingsApi=workflowHarness.Server.Settings;
				ApiSettingsEditor apiSettingsEditor=new ApiSettingsEditor(fakeSettingsApi.GetCatalog("Workflow"),fakeSettingsApi.GetValues("Workflow"),SeatDateCarriers());
				FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow("Workflow.SeatDate.Carriers"));
				WorkflowGalleryKit.RaiseLoad(frmApiSettingEdit);
				if(state=="carriers-filtered") {
					//The window's own field (its visual tree is not built until it is laid out).
					WpfControls.UI.TextBox? textFilter=typeof(FrmApiSettingEdit).GetField("textFilter",BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public)
						?.GetValue(frmApiSettingEdit) as WpfControls.UI.TextBox;
					if(textFilter==null) {
						return null;//the before tree: no filter
					}
					textFilter.Text="dental";
				}
				return frmApiSettingEdit;
			}
			if(state=="settings-seat-date") {
				WorkflowLoader workflowLoader=workflowWindowContext.FuncCreateLoader();
				FrmWorkflow frmWorkflow=new FrmWorkflow(workflowWindowContext);
				WorkflowGalleryKit.RaiseLoad(frmWorkflow);
				frmWorkflow.SelectTab(WorkflowTab.Settings);
				WorkflowGalleryKit.LayOut(frmWorkflow);
				frmWorkflow.ShowSettings(workflowLoader.LoadSettings(null));
				frmWorkflow.ShowSection("Alert task");
				return frmWorkflow;
			}
			Type? typeWindow=typeof(FrmWorkflow).Assembly.GetType("OpenPmsDental.FrmProcedureCodeGroups");
			Type? typeEditor=typeof(ApiSettingsEditor).Assembly.GetType("OpenPmsDentalBusiness.Api.ProcedureCodeGroupsEditor");
			if(typeWindow==null || typeEditor==null) {
				return null;
			}
			string json=state=="code-groups-problems" ? SeatDateGroupsWrongJson : SeatDateGroupsJson;
			object? listProblems=null;
			if(state=="code-groups-problems") {
				//What OK finds: ProcedureCodeGroupsEditor.FromValue(value).Check().
				object editor=typeEditor.GetMethod("FromValue")!.Invoke(null,new object?[] { JsonNode.Parse(json) })!;
				listProblems=typeEditor.GetMethod("Check")!.Invoke(editor,null);
			}
			Func<List<string>> funcPickCodes=() => new List<string>();
			FrameworkElement frm=(FrameworkElement)Activator.CreateInstance(typeWindow,"Code groups",JsonNode.Parse(json),state!="code-groups-view",funcPickCodes,
				listProblems)!;
			WorkflowGalleryKit.RaiseLoad(frm);
			return frm;
		}
	}
}
