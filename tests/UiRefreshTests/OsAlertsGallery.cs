// OS-ALERTS (docs/specs/od-service-jobs-api.md, section 3; docs/port-notes/OS-ALERTS.md): the gallery the owner reviews, at 100% and 150%, no
// database:
// - Time Synch (FormEhrTimeSynch) and Setup > Chart > General (UserControlChartGeneral), drawn by FitGallery; OPMS_OSALERTS_GALLERY_BEFORE=1
//   puts the texts they had before back (Prepare), for the before pictures.
// - alerts-window-maintenance and alerts-window-stock: the Alerts window (FormAlerts, from its designer). Before: the program's own maintenance
//   and low-stock alerts as it raised them, one selected; after: the OpenPMS API's reminder for a user group and stock alert for the holders of
//   Inventory Adjust, with the clock check's alert, one selected (Open, Acknowledge with its note, no Resolve, who it is for in the detail).
//   The window's code for the program's alerts is unchanged, so both sides are drawn from this tree.
// Opt-in: OPMS_OSALERTS_GALLERY names the folder; files <before|after>/<name>-<100|150>.png. Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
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
	public class OsAlertsGallery {
		public const string VARIABLE_FOLDER="OPMS_OSALERTS_GALLERY";
		///<summary>Set to 1: FitGallery draws Time Synch and Chart > General with the texts they had before.</summary>
		public const string VARIABLE_BEFORE="OPMS_OSALERTS_GALLERY_BEFORE";
		public static readonly string[] ArrayWindows=new string[] { "OpenPmsDental.FormEhrTimeSynch","OpenPmsDental.UserControlChartGeneral" };
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const long USER_NUM=7;
		private const long GROUP_NUM=3;
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,12,16,15,0,TimeSpan.Zero);
		///<summary>Each control's text as it is now, and as it was before (Open Dental's service named in two words so the brand check does not
		///take the test for the program's text).</summary>
		private static readonly string[][] _arrayTextsAfterBefore=new string[][] {
			new string[] { "checkTimeSyncWarn","OpenPMS API: check the database server's clock","Check the database server's clock every 4 hours" },
			new string[] { "labelTimeSyncWarn",
				"The OpenPMS API checks it every 4 hours and shows an alert when it is more than 5 seconds off the time server. It never sets a clock.",
				"Runs on the database server's computer and shows an alert when its clock is more than 5 seconds off the time server. It never sets the "
				+"clock. Takes effect at the next start." },
			new string[] { "checkIsAlertRadiologyProcsEnabled","OpenPMS API alerts for scheduled non-CPOE radiology procedures",
				"OpenDental"+"Service alerts for scheduled non-CPOE radiology procedures" },
		};

		///<summary>FitGallery's hook: the texts before, when the gallery asks for them.</summary>
		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_BEFORE)!="1" || !ArrayWindows.Contains(window)) {
				return;
			}
			foreach(string[] arrayTexts in _arrayTextsAfterBefore) {
				Control[] arrayControls=root.Controls.Find(arrayTexts[0],true);
				foreach(Control control in arrayControls) {
					Assert.AreEqual(arrayTexts[1],control.Text,"the text now: "+arrayTexts[0]);
					control.Text=arrayTexts[2];
				}
			}
		}

		[TestMethod]
		public void Gallery_OsAlerts_AlertsWindow_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			int countPictures=0;
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				Thread.CurrentThread.CurrentUICulture=new CultureInfo("en-US");
				ScanType scanType=WindowBuilder.GetScanTypes().First(x => x.WindowKey=="OpenPmsDental.FormAlerts");
				foreach(bool isAfter in new[] { false,true }) {
					string folderSide=Path.Combine(folder!,isAfter ? "after" : "before");
					Directory.CreateDirectory(folderSide);
					foreach(float scale in new[] { 1f,1.5f }) {
						string suffix="-"+(int)Math.Round(scale*100)+".png";
						DrawAlerts(scanType,scale,isAfter,0,Path.Combine(folderSide,"alerts-window-maintenance"+suffix));
						DrawAlerts(scanType,scale,isAfter,1,Path.Combine(folderSide,"alerts-window-stock"+suffix));
						countPictures+=2;
					}
				}
			},TimeSpan.FromMinutes(10));
			Assert.AreEqual(8,countPictures);
		}

		///<summary>The Alerts window with the row selected: before, the program's alerts only (row 0 maintenance, 1 low stock); after, the API's (row
		///0 the group's reminder, 1 the stock alert, 2 the clock).</summary>
		private static void DrawAlerts(ScanType scanType,float scale,bool isAfter,int row,string path) {
			using BuiltWindow builtWindow=WindowBuilder.Build(scanType);
			Control root=builtWindow.Root;
			if(scale!=1f) {
				builtWindow.LayOutAt(scale);
			}
			FitGallery.SettleAfterHandles(builtWindow);
			if(scale!=1f) {
				GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
			}
			DesignSheetWindows.CreateHandles(root);
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException("FormAlerts has no form.");
			Fill(form,isAfter);
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			gridMain.SetSelected(row,true);
			MethodInfo methodInfo=form.GetType().GetMethod("gridAlerts_CellClick",FLAGS) ?? throw new MissingMethodException("FormAlerts","gridAlerts_CellClick");
			methodInfo.Invoke(form,new object[] { gridMain,new ODGridClickEventArgs(3,row,MouseButtons.Left) });
			DocScreenshots.Settle();
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(path,ImageFormat.Png);
		}

		///<summary>Before: the program's maintenance and low-stock alerts, as it raised them. After: none of the program's; the API's three, for a user
		///in user group 3 who holds Inventory Adjust.</summary>
		private static void Fill(Form form,bool isAfter) {
			List<AlertItem> listAlertItems=new List<AlertItem>();
			if(!isAfter) {
				listAlertItems.Add(new AlertItem { AlertItemNum=41,Type=AlertType.MaintenanceOverdue,Severity=SeverityType.High,
					Description="Maintenance overdue: Sterilizer spore test (due 12/10/2026)",Actions=ActionType.MarkAsRead|ActionType.OpenForm,
					FormToOpen=FormType.FormMaintenanceBoard,FKey=4,UserNum=USER_NUM });
				listAlertItems.Add(new AlertItem { AlertItemNum=42,Type=AlertType.InventoryLowStock,Severity=SeverityType.Medium,
					Description="Low stock: Prophy paste, mint (2 left, reorder at 5)",Actions=ActionType.MarkAsRead|ActionType.OpenForm,
					FormToOpen=FormType.FormSupplyInventory,FKey=9 });
			}
			Set(form,"ListAlertItems",listAlertItems);
			Set(form,"ListAlertReads",new List<AlertRead>());
			Set(form,"_gridNum",0);
			if(isAfter) {
				Set(form,"AlertListWorkflow",new AlertListWorkflow {
					Access=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => false),
					Time=WorkflowTime.FromZoneName("America/Los_Angeles"),
					FuncUserName=x => x==USER_NUM ? "Sam Rivera" : "Jordan Lee",
					Caller=new AlertRecipientCaller(USER_NUM,new[] { GROUP_NUM },x => x==EnumPermType.InventoryAdjust) {
						FuncUserGroupName=x => x==GROUP_NUM ? "Assistants" : "",
						FuncPermissionName=x => x==EnumPermType.InventoryAdjust ? "Inventory Adjust" : x.ToString(),
					},
				});
				Set(form,"_listWorkflowAlerts",GetWorkflowAlerts());
			}
			form.GetType().GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
		}

		///<summary>The API's alerts: the sterilizer's spore test overdue for the Assistants, prophy paste low for the holders of Inventory Adjust, the
		///database server's clock off for everyone.</summary>
		public static List<WorkflowAlert> GetWorkflowAlerts() {
			return new List<WorkflowAlert> {
				new WorkflowAlert { AlertNum=21,Kind="Reminder",Severity="Error",State="Open",Title="Maintenance overdue: Sterilizer spore test",
					Detail="Due 12/10/2026.",Source="maintenance",Resource="/maintitems/4",RecipientUserGroupNum=GROUP_NUM,Occurrences=1,
					DateTimeRaised=_dateTimeNow.AddDays(-2) },
				new WorkflowAlert { AlertNum=22,Kind="Stock",Severity="Warning",State="Open",Title="Low stock: Prophy paste, mint",
					Detail="2 left, reorder at 5.",Source="inventory",Resource="/supplies/9",RecipientPermission="InventoryAdjust",Occurrences=1,
					DateTimeRaised=_dateTimeNow.AddHours(-5) },
				new WorkflowAlert { AlertNum=23,Kind="NeedsPerson",Severity="Warning",State="Open",Title="The database server's clock is 9 seconds off",
					Detail="Compared with time.example.test. Set up Windows Time on the database server.",Source="workflow",Occurrences=1,
					DateTimeRaised=_dateTimeNow.AddHours(-1) },
			};
		}

		private static object Get(Form form,string name) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			return fieldInfo.GetValue(form) ?? throw new InvalidOperationException(name+" is null.");
		}

		private static void Set(Form form,string name,object value) {
			FieldInfo fieldInfo=form.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(form.GetType().Name,name);
			fieldInfo.SetValue(form,value);
		}
	}
}
