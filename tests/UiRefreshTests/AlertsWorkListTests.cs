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
				StringAssert.Contains(((Control)Get(form,"labelOpenForm")).Text,"Claims to Send, the claim");
				index=listRows.FindIndex(x => x.WorkflowAlert?.Action==AlertList.ActionCompleteAttachments);
				gridMain.SetAll(false);
				gridMain.SetSelected(index,true);
				Call(form,"UpdateButtons");
				Assert.IsTrue(((Control)Get(form,"butOpenForm")).Enabled,"a procedure waiting for its attachments opens CH-AUTO-3's window");
				StringAssert.Contains(((Control)Get(form,"labelOpenForm")).Text,"Attachments for the Claim");
			});
		}
	}
}
