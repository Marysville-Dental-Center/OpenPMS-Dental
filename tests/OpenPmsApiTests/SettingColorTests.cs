// A setting that is a colour, and one whose permission the user lacks (docs/specs/api-practice-settings.md, sections 3.1 and 3.2): the values, Setup > CRM,
// Edit Setting and the Workflow window's form. No database. The gallery at 100% and 150% is opt-in: OPMS_COLOR_GALLERY names the folder; before/ holds
// the same settings as a server without the format gives them. Fictional settings and colours.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Media;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SettingColorTests {
		private const string KeyHead="Comm.Email.HeadColor";
		private const string KeyLink="Comm.Email.LinkColor";
		private static readonly string[] _arrayStates={ "crm-settings","crm-settings-changed","crm-settings-no-permission","edit-color","edit-color-empty","edit-color-not-a-color",
			"edit-color-no-permission","edit-list-no-permission","workflow-settings","color-window" };

		private static ApiSettingsEditor Editor(Action<FakeSettingsApi>? actionMore=null,Func<EnumPermType,bool>? funcIsAuthorized=null,
			string? textFormat=ApiSettingColor.FormatName)
		{
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddColors("Comm","Email","Setup",textFormat);
			actionMore?.Invoke(fakeSettingsApi);
			return ApiSettingsEditor.FromSection(fakeSettingsApi.MakeSection("Comm"),ApiSettingReferences.None,funcIsAuthorized);
		}

		#region The value
		[TestMethod]
		public void AColor_IsTypedInEitherCase_AndSentInOneForm() {
			ApiSettingsEditor apiSettingsEditor=Editor();
			ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(KeyHead);
			Assert.AreEqual(ApiSettingKind.Color,apiSettingRow.Kind);
			Assert.AreEqual("#1f4e79",apiSettingsEditor.GetValueText(apiSettingRow));
			Assert.AreEqual("Type as #rrggbb, or pick one; default #1f4e79.",apiSettingsEditor.GetHint(apiSettingRow));
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyHead," #1F4E79 "));
			Assert.IsFalse(apiSettingsEditor.HasChanges,"The stored color in capitals is no change.");
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyHead,"#AB12cd"));
			Assert.AreEqual("{\""+KeyHead+"\":\"#ab12cd\"}",apiSettingsEditor.GetChanges().ToJsonString());
		}

		[TestMethod]
		[DataRow("red")]
		[DataRow("1f4e79")]
		[DataRow("#1f4e7")]
		[DataRow("#1f4e790")]
		[DataRow("#ff1f4e79")]
		[DataRow("#1f4g79")]
		[DataRow("# 1f4e7")]
		[DataRow("#1f4e7\u0663")]
		[DataRow("")]
		public void ATextThatIsNotAColor_IsRefused_AndTheOldValueStays(string text) {
			ApiSettingsEditor apiSettingsEditor=Editor();
			Assert.AreEqual("Color of the heading: "+ApiSettingColor.Problem,apiSettingsEditor.SetValue(KeyHead,text));
			Assert.AreEqual("#1f4e79",apiSettingsEditor.GetEditText(apiSettingsEditor.GetRow(KeyHead)));
			Assert.IsFalse(apiSettingsEditor.HasChanges);
		}

		[TestMethod]
		public void AnEmptyColor_OnlyWhereTheEntryMayBeEmpty() {
			ApiSettingsEditor apiSettingsEditor=Editor(x => x.SetValue("Comm",KeyLink,JsonValue.Create("#3182ce")));
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyLink,""));
			Assert.AreEqual("{\""+KeyLink+"\":null}",apiSettingsEditor.GetChanges().ToJsonString());
		}

		[TestMethod]
		public void AStoredValueThatIsNotAColor_IsShown_KeptAndCanBeCorrected() {
			ApiSettingsEditor apiSettingsEditor=Editor(x => x.SetValue("Comm",KeyHead,JsonValue.Create("dark blue")));
			ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(KeyHead);
			Assert.AreEqual(ApiSettingKind.Color,apiSettingRow.Kind);
			Assert.AreEqual("dark blue",apiSettingsEditor.GetValueText(apiSettingRow));
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyHead,"dark blue"),"OK without a change.");
			Assert.IsFalse(apiSettingsEditor.HasChanges);
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyHead,"#000080"));
			Assert.IsTrue(apiSettingsEditor.HasChanges);
		}

		[TestMethod]
		[DataRow(null)]
		[DataRow("Markdown")]
		[DataRow("color")]
		public void AnotherFormatOrNone_IsAPlainText(string? textFormat) {
			ApiSettingsEditor apiSettingsEditor=Editor(textFormat:textFormat);
			Assert.AreEqual(ApiSettingKind.Text,apiSettingsEditor.GetRow(KeyHead).Kind);
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyHead,"Navy"));
		}
		#endregion The value

		#region The permission
		[TestMethod]
		public void WithoutItsPermission_ASettingIsReadOnly_WithTheReason_AndTheOthersAreNot() {
			ApiSettingsEditor apiSettingsEditor=Editor(x => x.AddEntry(new SystemSetting { Part="Comm",Group="Email",Key="Comm.Other",Label="Other",Type="Integer",Kind="Setting",
				Permission="SecurityAdmin",Order=200 },JsonValue.Create(3L)),x => x==EnumPermType.SecurityAdmin);
			ApiSettingRow apiSettingRow=apiSettingsEditor.GetRow(KeyHead);
			Assert.IsTrue(apiSettingRow.IsReadOnly && apiSettingRow.IsPermissionMissing);
			Assert.AreEqual("Changing it needs the permission Setup.",apiSettingRow.ReadOnlyReason);
			Assert.AreEqual("Color of the heading is shown only. Changing it needs the permission Setup.",apiSettingsEditor.SetValue(KeyHead,"#000000"));
			Assert.AreEqual("#1f4e79",apiSettingsEditor.GetEditText(apiSettingRow),"Its value can be read.");
			Assert.AreEqual("",apiSettingsEditor.SetValue("Comm.Other","4"));
			Assert.AreEqual("{\"Comm.Other\":4}",apiSettingsEditor.GetChanges().ToJsonString());
			Assert.AreEqual("",apiSettingsEditor.GetMissingPermission(x => x==EnumPermType.SecurityAdmin),"Nothing is refused at Save any more.");
		}

		[TestMethod]
		public void APermissionThatThisBuildDoesNotHave_CountsAsMissing() {
			ApiSettingsEditor apiSettingsEditor=Editor(x => x.AddEntry(new SystemSetting { Part="Comm",Group="Email",Key="Comm.Other",Label="Other",Type="Boolean",Kind="Setting",
				Permission="SomethingNewer",Order=200 },JsonValue.Create(true)),x => true);
			Assert.AreEqual("Changing it needs the permission SomethingNewer.",apiSettingsEditor.GetRow("Comm.Other").ReadOnlyReason);
			Assert.IsFalse(apiSettingsEditor.GetRow(KeyHead).IsReadOnly);
		}

		///<summary>A section whose answer has no value for Comm.Email.HeadColor, as the API sends it to a user who may not read it, or where the default holds.</summary>
		private static ApiSettingsSection SectionWithoutTheValue(string part,string group,string? readPermission) {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddColors(part,group,"Setup");
			ApiSettingsSection apiSettingsSection=fakeSettingsApi.MakeSection(part);
			apiSettingsSection.Entries.Single(x => x.Key==part+".Email.HeadColor").ReadPermission=readPermission;
			apiSettingsSection.Values.Remove(part+".Email.HeadColor");
			return apiSettingsSection;
		}

		[TestMethod]
		public void AnEntryThatTheUserMayNotRead_IsNotListed_AndNeverSent() {
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(SectionWithoutTheValue("Comm","Email","SecurityAdmin"),ApiSettingReferences.None,x => x==EnumPermType.Setup);
			Assert.IsNull(apiSettingsEditor.FindRow(KeyHead),"Its default is not the practice's value.");
			Assert.AreEqual("",apiSettingsEditor.SetValue(KeyLink,"#000000"));
			Assert.AreEqual("{\""+KeyLink+"\":\"#000000\"}",apiSettingsEditor.GetChanges().ToJsonString());
			//A group of which nothing may be read has no heading.
			ApiSettingsSection apiSettingsSection=SectionWithoutTheValue("Comm","Email colors","SecurityAdmin");
			apiSettingsSection.Entries.RemoveAll(x => x.Group=="Email colors" && x.Key!=KeyHead);
			Assert.IsFalse(ApiSettingsEditor.FromSection(apiSettingsSection,ApiSettingReferences.None,x => false).Groups.Contains("Email colors"));
			//The Workflow window's form.
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(ApiSettingsEditor.FromSection(SectionWithoutTheValue("Workflow","","SecurityAdmin"),
				ApiSettingReferences.None),null,x => x!="SecurityAdmin");
			WorkflowForm workflowForm=new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,WorkflowTime.Utc);
			Assert.IsNull(workflowForm.GetField("HeadColor"));
			Assert.IsNotNull(workflowForm.GetField("LinkColor"));
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
			Assert.AreEqual("{}",jsonObjectChanges.ToJsonString());
		}

		[TestMethod]
		[DataRow(null)]
		[DataRow("Setup")]
		public void AnEntryThatTheUserMayRead_WithoutAValue_HasItsDefault(string? readPermission) {
			ApiSettingsEditor apiSettingsEditor=ApiSettingsEditor.FromSection(SectionWithoutTheValue("Comm","Email",readPermission),ApiSettingReferences.None,x => x==EnumPermType.Setup);
			Assert.AreEqual("#1f4e79",apiSettingsEditor.GetValueText(apiSettingsEditor.GetRow(KeyHead)));
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(ApiSettingsEditor.FromSection(SectionWithoutTheValue("Workflow","",readPermission),
				ApiSettingReferences.None),null,x => x=="Setup");
			Assert.AreEqual("#1f4e79",new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,WorkflowTime.Utc).GetField("HeadColor")!.Text);
		}
		#endregion The permission

		#region The Workflow window's form
		private static (WorkflowSettingsCatalog,WorkflowForm) Form(JsonNode? jsonNodeHead,bool isAllowed=true) {
			FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
			fakeSettingsApi.AddColors("Workflow","","WorkflowSetup");
			fakeSettingsApi.SetValue("Workflow","Workflow.Email.HeadColor",jsonNodeHead);
			WorkflowSettingsCatalog workflowSettingsCatalog=new WorkflowSettingsCatalog(ApiSettingsEditor.FromSection(fakeSettingsApi.MakeSection("Workflow"),ApiSettingReferences.None),null,
				x => isAllowed);
			return (workflowSettingsCatalog,new WorkflowForm(workflowSettingsCatalog.Schema,workflowSettingsCatalog.Value,WorkflowTime.Utc));
		}

		[TestMethod]
		public void InTheWorkflowForm_AColorIsCheckedAndSentTheSameWay() {
			(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm)=Form(JsonValue.Create("#1f4e79"));
			WorkflowField workflowField=workflowForm.GetField("HeadColor")!;
			Assert.AreEqual(WorkflowFieldKind.Color,workflowField.Kind);
			Assert.AreEqual("#1f4e79",workflowSettingsCatalog.GetDefaultText(workflowField));
			workflowField.IsChanged=true;
			foreach((string text,string json) in new[] { ("#1F4E79","{}"),("#AB12CD","{\"Workflow.Email.HeadColor\":\"#ab12cd\"}") }) {
				workflowField.Text=text;
				Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
				Assert.AreEqual(json,jsonObjectChanges.ToJsonString());
			}
			foreach(string text in new[] { "","blue" }) {
				workflowField.Text=text;
				Assert.IsFalse(workflowSettingsCatalog.TryGetChanges(workflowForm,out _,out List<string> listProblems));
				Assert.AreEqual("Color of the heading: "+ApiSettingColor.Problem,listProblems.Single());
			}
		}

		[TestMethod]
		public void InTheWorkflowForm_AStoredValueThatIsNotAColor_DoesNotStopTheOthers() {
			(WorkflowSettingsCatalog workflowSettingsCatalog,WorkflowForm workflowForm)=Form(JsonValue.Create("dark blue"));
			WorkflowField workflowField=workflowForm.GetField("LinkColor")!;
			workflowField.Text="#3182ce";
			workflowField.IsChanged=true;
			Assert.IsTrue(workflowSettingsCatalog.TryGetChanges(workflowForm,out JsonObject jsonObjectChanges,out _));
			Assert.AreEqual("{\"Workflow.Email.LinkColor\":\"#3182ce\"}",jsonObjectChanges.ToJsonString());
		}
		#endregion The Workflow window's form

		#region The windows
		[TestMethod]
		public void TheColorBox_ShowsTheColor_AndPicksOne() {
			WpfGalleryKit.RunSta(() => {
				SettingColorBox settingColorBox=new SettingColorBox { TextDefault="#1f4e79" };
				List<Color> listOpened=new List<Color>();
				Color? colorPicked=null;
				settingColorBox.FuncPick=x => {
					listOpened.Add(x);
					return colorPicked;
				};
				Assert.IsNull(settingColorBox.ColorShown);
				settingColorBox.Pick();//Cancel
				Assert.AreEqual("",settingColorBox.Text);
				colorPicked=Color.FromArgb(128,0xAB,0x12,0xCD);
				settingColorBox.Pick();
				Assert.AreEqual("#ab12cd",settingColorBox.Text,"Without the transparency that the color window can give.");
				settingColorBox.Pick();
				CollectionAssert.AreEqual(new List<Color> { Color.FromRgb(0x1F,0x4E,0x79),Color.FromRgb(0x1F,0x4E,0x79),Color.FromRgb(0xAB,0x12,0xCD) },listOpened,
					"It opens on the default, then on the color there is.");
				settingColorBox.Text="not a color";
				Assert.IsNull(settingColorBox.ColorShown);
				settingColorBox.ReadOnly=true;
				settingColorBox.Pick();
				Assert.AreEqual("not a color",settingColorBox.Text);
			});
		}

		[TestMethod]
		public void TheList_HasTheColorBeforeItsValue_OnlyInASectionWithColors() {
			WpfGalleryKit.RunSta(() => {
				WpfControls.UI.Grid grid=new WpfControls.UI.Grid();
				ApiSettingsGridView.SetColumns(grid,230,160);
				ApiSettingsGridView.Fill(grid,Editor());
				ApiSettingsGridView.Fill(grid,Editor());//as after an edit
				Assert.AreEqual(4,grid.Columns.Count);
				WpfControls.UI.GridRow gridRow=grid.ListGridRows.Single(x => x.Cells[0].Text=="Color of the heading");
				Assert.AreEqual(Color.FromRgb(0x1F,0x4E,0x79),gridRow.Cells[1].ColorBackG);
				Assert.AreEqual("#1f4e79",gridRow.Cells[2].Text);
				Assert.AreEqual(Colors.Transparent,grid.ListGridRows.Single(x => x.Cells[0].Text=="Color of a link").Cells[1].ColorBackG,"None is set.");
				Assert.IsTrue(grid.ListGridRows.All(x => x.Cells.Count==4));
				ApiSettingsGridView.Fill(grid,Editor(textFormat:null));
				Assert.AreEqual(3,grid.Columns.Count);
				Assert.IsTrue(grid.ListGridRows.All(x => x.Cells.Count==3));
			});
		}

		[TestMethod]
		public void LayoutAudit_Colors_ControlsInside_NoOverlap_NoTextCut() {
			List<string> listProblems=new List<string>();
			using WorkflowHarness workflowHarness=MakeHarness(ApiSettingColor.FormatName);
			WpfGalleryKit.RunSta(() => {
				foreach(string state in _arrayStates.Where(x => x!="color-window")) {
					FrameworkElement frm=Create(state,workflowHarness,ApiSettingColor.FormatName);
					listProblems.AddRange(WpfGalleryKit.Audit(frm).Select(x => state+": "+x));
				}
			});
			Assert.AreEqual("",string.Join(" | ",listProblems));
		}

		[TestMethod]
		public void Gallery_Colors_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_COLOR_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_COLOR_GALLERY names the folder.");
			}
			foreach((string side,string? textFormat) in new (string,string?)[] { ("before",null),("after",ApiSettingColor.FormatName) }) {
				Directory.CreateDirectory(Path.Combine(folder!,side));
				using WorkflowHarness workflowHarness=MakeHarness(textFormat);
				WpfGalleryKit.RunSta(() => {
					if(!WpfGalleryKit.RendersWpf()) {
						Assert.Inconclusive("WPF draws nothing in this session (disconnected or locked).");
					}
					foreach(string state in _arrayStates) {
						if(side=="before" && state!="crm-settings" && state!="edit-color" && state!="workflow-settings") {
							continue;
						}
						foreach(float scale in new[] { 1f,1.5f }) {
							WpfGalleryKit.Render(Create(state,workflowHarness,textFormat),Path.Combine(folder!,side,state+"-"+(int)Math.Round(scale*100)+".png"),scale);
						}
					}
				});
			}
		}

		private static WorkflowHarness MakeHarness(string? textFormat) {
			WorkflowHarness workflowHarness=new WorkflowHarness();
			workflowHarness.Server.Settings.AddColors("Workflow","E-mail colors","WorkflowSetup",textFormat);
			return workflowHarness;
		}

		private static FrameworkElement Create(string state,WorkflowHarness workflowHarness,string? textFormat) {
			if(state=="workflow-settings") {
				return WorkflowWindowGallery.CreateColorsWindow(workflowHarness);
			}
			if(state=="color-window") {
				return new WpfControls.UI.FrmColorDialog { Color=Color.FromRgb(0x1F,0x4E,0x79) };
			}
			bool isAllowed=!state.EndsWith("-no-permission",StringComparison.Ordinal);
			Action<FakeSettingsApi> actionMore=x => {
				x.SetValue("Comm","Comm.LeadSources",new JsonArray("Website","A friend","Insurance directory"));
				if(state=="edit-color-not-a-color") {
					x.SetValue("Comm",KeyHead,JsonValue.Create("dark blue"));
				}
			};
			if(state.StartsWith("crm-settings",StringComparison.Ordinal)) {
				FakeSettingsApi fakeSettingsApi=new FakeSettingsApi();
				fakeSettingsApi.AddColors("Comm","Email","Setup",textFormat);
				actionMore(fakeSettingsApi);
				FrmCrmSettings frmCrmSettings=new FrmCrmSettings(60,10,(x,y) => false,new ApiSettingsWindowData { Address="api.example.com",FuncIsAuthorized=x => isAllowed },
					fakeSettingsApi.MakeSection("Comm"));
				frmCrmSettings.Height=520;//every row in view
				WpfGalleryKit.RaiseLoad(frmCrmSettings);
				if(state=="crm-settings-changed") {
					WpfControls.UI.Grid grid=(WpfControls.UI.Grid)frmCrmSettings.FindName("gridSettings");
					ApiSettingsEditor apiSettingsEditorChanged=Editor(actionMore);
					apiSettingsEditorChanged.SetValue(KeyHead,"#7a1fa2");
					ApiSettingsGridView.Fill(grid,apiSettingsEditorChanged);
				}
				return frmCrmSettings;
			}
			ApiSettingsEditor apiSettingsEditor=Editor(actionMore,x => isAllowed,textFormat);
			FrmApiSettingEdit frmApiSettingEdit=new FrmApiSettingEdit(apiSettingsEditor,apiSettingsEditor.GetRow(state=="edit-color-empty" ? KeyLink
				: state=="edit-list-no-permission" ? "Comm.LeadSources" : KeyHead));
			WpfGalleryKit.RaiseLoad(frmApiSettingEdit);
			return frmApiSettingEdit;
		}
		#endregion The windows
	}
}
