// CH-AUTO-2 (docs/specs/clearinghouse-automation-program.md, part C): the Alerts window as the one work list, built and never shown, with no
// database: the For column (the provider's abbreviation or the user's name, blank for anyone), Mine made only when the window lists the API's
// alerts, Mine ticked keeping only the entries for the user or the user's provider (no program alert, no update notice), and Open's line naming the
// window the entry's Action opens. Fictional data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class AlertsWorkListTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static object Get(Form form,string name) {
			return form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name);
		}

		private static void Call(Form form,string name) {
			(form.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(form.GetType().Name,name)).Invoke(form,null);
		}

		///<summary>The window with one program alert, the update notice and the sample work list (ChAuto2Gallery's), as the user 7 linked to the
		///provider 3; isApi false: no API address (AlertListWorkflow null).</summary>
		private static void Check(bool isApi,Action<FormAlerts> actionCheck) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using FormAlerts form=new FormAlerts();
				form.ListAlertItems=new List<AlertItem> { new AlertItem { AlertItemNum=41,Type=AlertType.Generic,Description="Maintenance due" } };
				form.ListAlertReads=new List<AlertRead>();
				form.UpdateNotice="A new version is available.";
				if(isApi) {
					form.AlertListWorkflow=ChAuto2Gallery.MakeWorkflow();
					form.GetType().GetField("_listWorkflowAlerts",FLAGS)!.SetValue(form,ChAuto2Gallery.GetWorkList());
				}
				Call(form,"MakeCheckMine");
				Call(form,"FillGrid");
				actionCheck(form);
			});
		}

		[TestMethod]
		public void ForColumn_NamesTheProviderOrUser_BlankForAnyone() {
			Check(true,form => {
				GridOD gridMain=(GridOD)Get(form,"gridMain");
				int indexFor=gridMain.Columns.GetIndex("For");
				Assert.IsTrue(indexFor>0,"the For column");
				List<string> listFor=gridMain.ListGridRows.Select(x => x.Cells[indexFor].Text).ToList();
				Assert.AreEqual("",listFor[0],"the update notice names nobody");
				Assert.AreEqual("",listFor[1],"a program alert names nobody");
				CollectionAssert.Contains(listFor,"DrA");
				CollectionAssert.Contains(listFor,"Sam Rivera");
				Assert.AreEqual(2+ChAuto2Gallery.GetWorkList().Count,gridMain.ListGridRows.Count);
			});
		}

		[TestMethod]
		public void Mine_KeepsOnlyTheUsersEntries() {
			Check(true,form => {
				OpenPmsDental.UI.CheckBox checkMine=(OpenPmsDental.UI.CheckBox)Get(form,"_checkMine");
				Assert.AreEqual("Mine",checkMine.Text);
				checkMine.Checked=true;
				Call(form,"FillGrid");
				GridOD gridMain=(GridOD)Get(form,"gridMain");
				List<AlertListRow> listRows=(List<AlertListRow>)Get(form,"_listRows");
				Assert.IsTrue(listRows.Count>0);
				Assert.IsTrue(listRows.All(x => x.Kind==AlertListKind.Workflow),"no program alert, no update notice");
				Assert.IsTrue(listRows.All(x => x.For=="DrA" || x.For=="Sam Rivera" || x.For.Contains("Sam Rivera")),"only the user's or the provider's");
				Assert.AreEqual(ChAuto2Gallery.GetWorkList().Count(x => AlertList.IsMine(x,form.AlertListWorkflow!.Caller)),gridMain.ListGridRows.Count);
				checkMine.Checked=false;
				Call(form,"FillGrid");
				Assert.AreEqual(2+ChAuto2Gallery.GetWorkList().Count,gridMain.ListGridRows.Count,"unticked: everything again");
			});
		}

		[TestMethod]
		public void Mine_NotMadeWithoutTheApi() {
			Check(false,form => {
				Assert.IsNull(form.GetType().GetField("_checkMine",FLAGS)!.GetValue(form),"no API address: no workflow alerts, no Mine");
				GridOD gridMain=(GridOD)Get(form,"gridMain");
				Assert.AreEqual(2,gridMain.ListGridRows.Count);
			});
		}

		[TestMethod]
		public void Open_NamesTheWindowTheActionOpens() {
			Check(true,form => {
				GridOD gridMain=(GridOD)Get(form,"gridMain");
				List<AlertListRow> listRows=(List<AlertListRow>)Get(form,"_listRows");
				int index=listRows.FindIndex(x => x.WorkflowAlert?.Action==AlertList.ActionOpenEra);
				gridMain.SetSelected(index,true);
				Call(form,"UpdateButtons");
				Assert.IsTrue(((Control)Get(form,"butOpenForm")).Enabled);
				StringAssert.Contains(((Control)Get(form,"labelOpenForm")).Text,"the ERA");
				index=listRows.FindIndex(x => x.WorkflowAlert?.Action==AlertList.ActionOpenDelivery);
				gridMain.SetAll(false);
				gridMain.SetSelected(index,true);
				Call(form,"UpdateButtons");
				StringAssert.Contains(((Control)Get(form,"labelOpenForm")).Text,"Claims to Send,\r\nthe claim","ALERT-OPEN: a line after the comma");
				index=listRows.FindIndex(x => x.WorkflowAlert?.Action==AlertList.ActionCompleteAttachments);
				gridMain.SetAll(false);
				gridMain.SetSelected(index,true);
				Call(form,"UpdateButtons");
				Assert.IsTrue(((Control)Get(form,"butOpenForm")).Enabled,"a procedure waiting for its attachments opens CH-AUTO-3's window");
				StringAssert.Contains(((Control)Get(form,"labelOpenForm")).Text,"Attachments for the Claim");
			});
		}

		///<summary>ALERT-OPEN (docs/specs/alert-open-targets.md, "Tabs by what to do"): five tabs over the list, each named with its count of open
		///alerts; a tab lists only its rows (the one grid moves onto its page), All every row; Mine filters every tab.</summary>
		[TestMethod]
		public void Tabs_ListTheirRows_WithTheirCounts() {
			Check(true,form => {
				OpenPmsDental.UI.TabControl tabAlerts=(OpenPmsDental.UI.TabControl)Get(form,"tabAlerts");
				GridOD gridMain=(GridOD)Get(form,"gridMain");
				Assert.AreEqual(5,tabAlerts.TabPages.Count);
				Assert.IsFalse(gridMain.TitleVisible,"no empty title band over the list");
				List<AlertListRow> listRowsAll=(List<AlertListRow>)Get(form,"_listRowsAll");
				int[] arrayCounts=AlertList.GetTabCounts(listRowsAll);
				for(int i=0;i<5;i++) {
					Assert.AreEqual(AlertList.ListTabNames[i]+" ("+arrayCounts[i]+")",tabAlerts.TabPages[i].Text);
				}
				Assert.AreEqual(0,tabAlerts.SelectedIndex,"All first");
				Assert.AreEqual(listRowsAll.Count,gridMain.ListGridRows.Count,"All lists every row");
				foreach(AlertListTab alertListTab in new[] { AlertListTab.Claims,AlertListTab.PatientsAppointments,AlertListTab.Setup,AlertListTab.JobsSystem }) {
					tabAlerts.SelectedIndex=(int)alertListTab;
					Call(form,"FillGrid");//the window was never loaded, so the tab's change does not fill it here
					Assert.AreSame(tabAlerts.TabPages[(int)alertListTab],gridMain.Parent,"the grid on the selected tab's page");
					List<AlertListRow> listRows=(List<AlertListRow>)Get(form,"_listRows");
					Assert.AreEqual(listRowsAll.Count(x => AlertList.GetTab(x)==alertListTab),listRows.Count,alertListTab.ToString());
					Assert.IsTrue(listRows.All(x => AlertList.GetTab(x)==alertListTab),alertListTab.ToString());
					Assert.AreEqual(listRows.Count,gridMain.ListGridRows.Count);
				}
				Assert.IsTrue(listRowsAll.Any(x => AlertList.GetTab(x)==AlertListTab.Claims),"the sample has claims");
				//Mine on the Claims tab: only the user's claims' entries
				tabAlerts.SelectedIndex=(int)AlertListTab.Claims;
				OpenPmsDental.UI.CheckBox checkMine=(OpenPmsDental.UI.CheckBox)Get(form,"_checkMine");
				checkMine.Checked=true;
				Call(form,"FillGrid");
				List<AlertListRow> listMine=(List<AlertListRow>)Get(form,"_listRows");
				Assert.IsTrue(listMine.All(x => x.Kind==AlertListKind.Workflow && AlertList.GetTab(x)==AlertListTab.Claims));
				Assert.AreEqual(ChAuto2Gallery.GetWorkList().Count(x => AlertList.IsMine(x,form.AlertListWorkflow!.Caller)
					&& AlertList.GetTab(AlertList.GetOpenTarget(x).Kind)==AlertListTab.Claims),listMine.Count);
				checkMine.Checked=false;
			});
		}

		///<summary>READS-L5: an open window's line about the event stream comes and goes with the stream; what else the line says stays.</summary>
		[TestMethod]
		public void LineOfTheStream_ComesAndGoes_AnyOtherStays() {
			Check(true,form => {
				Label labelWorkflow=(Label)Get(form,"labelWorkflow");
				string line="Changes made on other computers may not show by themselves.";
				string lineNow=line;
				form.AlertListWorkflow.FuncLineStream=() => lineNow;
				form.GetType().GetField("_isLoaded",FLAGS)!.SetValue(form,true);
				labelWorkflow.Text="";
				form.RefreshLineStream();
				Assert.AreEqual(line,labelWorkflow.Text);
				lineNow="";
				form.RefreshLineStream();
				Assert.AreEqual("",labelWorkflow.Text);
				labelWorkflow.Text="The alerts could not be read.";
				lineNow=line;
				form.RefreshLineStream();
				Assert.AreEqual("The alerts could not be read.",labelWorkflow.Text);
			});
		}

		///<summary>ALERT-OPEN: every window an alert's Open names fits the line under Open at 100% and 150%: each part after a comma on its own line
		///(never broken inside a name), "Window to open:" above, all within the label's size; the program's own windows within the label too (a
		///long name may wrap between its words, as before).</summary>
		[TestMethod]
		public void WindowToOpen_EveryWindowName_FitsAt100And150() {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				using FormAlerts form=new FormAlerts();
				Label labelOpenForm=(Label)Get(form,"labelOpenForm");
				List<string> listWorkflow=Enum.GetValues(typeof(AlertOpenKind)).Cast<AlertOpenKind>().Where(x => x!=AlertOpenKind.None)
					.SelectMany(x => new[] { new AlertOpenTarget(x,1,0).WindowName,new AlertOpenTarget(x,0,0).WindowName }).Distinct().ToList();
				List<string> listProgram=Enum.GetValues(typeof(FormType)).Cast<FormType>().Where(x => x!=FormType.None).Select(x => x.GetDescription())
					.Distinct().ToList();
				List<string> listProblems=new List<string>();
				foreach(float scale in new[] { 1f,1.5f }) {
					using System.Drawing.Font font=new System.Drawing.Font(labelOpenForm.Font.FontFamily,labelOpenForm.Font.Size*scale,labelOpenForm.Font.Style);
					int width=(int)Math.Floor(labelOpenForm.Width*scale);
					int height=(int)Math.Floor(labelOpenForm.Height*scale);
					TextFormatFlags textFormatFlags=TextFormatFlags.WordBreak|TextFormatFlags.TextBoxControl|TextFormatFlags.HorizontalCenter;
					foreach(string window in listWorkflow.Concat(listProgram)) {
						bool isWorkflow=listWorkflow.Contains(window);
						string text="Window to open:\r\n"+(isWorkflow ? AlertList.GetWindowLines(window) : window);
						if(isWorkflow) {
							foreach(string line in text.Split(new[] { "\r\n" },StringSplitOptions.None)) {
								int widthLine=TextRenderer.MeasureText(line,font,new System.Drawing.Size(int.MaxValue,int.MaxValue),TextFormatFlags.NoPadding).Width;
								if(widthLine>width) {
									listProblems.Add(scale*100+"%: \""+line+"\" is "+widthLine+" wide, the label "+width);
								}
							}
						}
						int heightText=TextRenderer.MeasureText(text,font,new System.Drawing.Size(width,int.MaxValue),textFormatFlags).Height;
						if(heightText>height) {
							listProblems.Add(scale*100+"%: \""+window+"\" needs "+heightText+" high, the label "+height);
						}
					}
				}
				Assert.AreEqual("",string.Join(Environment.NewLine,listProblems));
			});
		}
	}
}
