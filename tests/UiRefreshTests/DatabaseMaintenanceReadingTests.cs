// READS-SETUP (docs/port-notes/READS-SETUP.md, Database Maintenance): the window as it is read through the OpenPMS API: Save beside Print, and the Runs tab. Built, never shown; no database. With
// OPMS_DBM_GALLERY it also draws both pages, filled, at 100% and 150% into that folder. Synthetic data only.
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
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class DatabaseMaintenanceReadingTests {
		public const string VARIABLE_FOLDER="OPMS_DBM_GALLERY";
		private const string WINDOW="OpenPmsDental.FormDatabaseMaintenance";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		[DataRow(1f)]
		[DataRow(1.5f)]
		public void SaveStandsBesidePrint_AndTheRunsHaveTheirTab(float scale) {
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				FitGallery.SetGalleryFont("program");
				Thread.CurrentThread.CurrentCulture=new CultureInfo("en-US");
				using BuiltWindow builtWindow=WindowBuilder.Build(new ScanType { Type=typeof(OpenPmsDental.FormDatabaseMaintenance),Assembly="OpenPmsDental",WindowKey=WINDOW,Kind=BuildKind.LayoutManagerWindow });
				Control root=builtWindow.Root;
				if(scale!=1f) {
					builtWindow.LayOutAt(scale);
				}
				Form form=root as Form ?? root.FindForm()!;
				AssertEveryLineIsSeen(form);//also as the window is while the program reads the database itself
				Call(form,"Reading_MakeControls");
				FillChecks(form);
				ODDateRangePicker dateRangeRuns=(ODDateRangePicker)Get(form,"_dateRangeRuns");
				Assert.AreEqual((DateTime.Today.AddDays(-30),DateTime.Today),(dateRangeRuns.GetDateTimeFrom(),dateRangeRuns.GetDateTimeTo().Date),"The last weeks, before the tab is shown for the first time.");
				OpenPmsDentalBusiness.Userods.FillCacheFromTable(OpenPmsDentalBusiness.Crud.UserodCrud.ListToTable(new List<OpenPmsDentalBusiness.Userod> {
					new OpenPmsDentalBusiness.Userod { UserNum=7,UserName="Example" } },"Userod"));
				Call(form,"ShowRuns",new List<MaintenanceRun> { MakeRun("DatesNoZeros","Check","Done",0),MakeRun("ProcedurelogNotCompletedAttachedToReceivedClaimprocOrPaySplitOrAdj","Fix","Done",12),
					MakeRun("ClaimWriteoffSum","Fix","NotFinished",null),MakeRun("PaymentAmtNotMatchPaySplitTotal","Check","Failed",null) });
				OpenPmsDentalBusiness.Userods.ClearCache();
				FitGallery.SettleAfterHandles(builtWindow);
				if(scale!=1f) {
					GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
				}
				DesignSheetWindows.CreateHandles(root);
				Control butPrint=Get(form,"butPrint");
				Control butSave=Get(form,"_butSaveResults");
				Control butCheck=Get(form,"butCheck");
				Assert.IsTrue(butSave.Left>=butPrint.Right && butSave.Right<butCheck.Left,"Save "+butSave.Bounds+" between Print "+butPrint.Bounds+" and Check "+butCheck.Bounds);
				Assert.AreEqual((butPrint.Top,butPrint.Height),(butSave.Top,butSave.Height));
				Assert.IsTrue(TextRenderer.MeasureText(butSave.Text,butSave.Font).Width<=butSave.Width);
				Control tabRuns=Get(form,"_tabRuns");
				foreach(Control control in tabRuns.Controls) {
					Assert.IsTrue(control.Left>=0 && control.Right<=tabRuns.ClientSize.Width && control.Bottom<=tabRuns.ClientSize.Height,control.Name+" "+control.Bounds+" in "+tabRuns.ClientSize);
				}
				Assert.IsTrue(Get(form,"_gridRuns").Height>200*scale);
				Control butWeek=Get(Get(form,"_dateRangeRuns"),"butWeekNext");
				Assert.IsTrue(butWeek.Width>=33*scale-1,"The dates grow with the window: "+butWeek.Bounds);
				TextBox textChecks=(TextBox)Get(form,"textChecks");
				Assert.IsFalse(textChecks.Text.Contains("RepairLog"),"The program writes no such file any more.");
				AssertEveryLineIsSeen(form);
				string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
				if(string.IsNullOrEmpty(folder)) {
					return;
				}
				Directory.CreateDirectory(folder);
				Save(root,folder,"checks",scale);
				OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)Get(form,"tabControlDBM");
				ApiRouting.FuncIsReadRoutedOverride=x => false;
				OpenPmsDental.InsuranceL.ActionShowOverride=x => { };//the click asks the service, and there is none
				try {
					GridStyleGallery.SelectTab(tabControl,(OpenPmsDental.UI.TabPage)tabRuns,scale);
				}
				finally {
					OpenPmsDental.InsuranceL.ActionShowOverride=null;
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
				Save(root,folder,"runs",scale);
			});
		}

		///<summary>The text above the checks has four lines, and that beside None two; the last ones were cut, the second at 150%.</summary>
		private static void AssertEveryLineIsSeen(Form form) {
			TextBox textNoneChecks=(TextBox)Get(form,"textNoneChecks");
			Assert.IsTrue(2*TextRenderer.MeasureText("Ag",textNoneChecks.Font).Height<=textNoneChecks.Height && textNoneChecks.Bottom<=Get(form,"butCheck").Top,"Both lines beside None are seen: "+textNoneChecks.Bounds);
			TextBox textChecks=(TextBox)Get(form,"textChecks");
			Assert.AreEqual(4,textChecks.Lines.Length);
			int height=4*TextRenderer.MeasureText("Ag",textChecks.Font).Height;
			Assert.IsTrue(height<=textChecks.Height && textChecks.Bottom<=Get(form,"gridMain").Top,"Every line is seen: "+height+" in "+textChecks.Bounds+", grid "+Get(form,"gridMain").Bounds);
		}

		///<summary>The first page as after a check: every check that the window lists outside Canada, some with a result.</summary>
		private static void FillChecks(Form form) {
			List<MethodInfo> listMethodInfos=typeof(DatabaseMaintenances).GetMethods().Where(x => x.GetCustomAttribute<DbmMethodAttr>()?.IsCanada==false).OrderBy(x => x.Name,StringComparer.Ordinal).ToList();
			Set(form,"_listMethodInfosAll",listMethodInfos);
			Set(form,"_listDatabaseMaintenances",listMethodInfos.ConvertAll(x => new DatabaseMaintenance { MethodName=x.Name }));
			Call(form,"FillGrid");
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			Assert.AreEqual(listMethodInfos.Count,gridMain.ListGridRows.Count);
			gridMain.BeginUpdate();
			for(int i=0;i<6;i++) {
				gridMain.ListGridRows[i].Cells[3].Text=i==2 ? "3 found. They need a person: double click to see them." : i==4 ? "Not checked: the server could not reach the database." : "0 found.";
			}
			gridMain.EndUpdate();
		}

		private static MaintenanceRun MakeRun(string check,string mode,string outcome,int? numberFound) {
			return new MaintenanceRun { Check=check,Mode=mode,Outcome=outcome,NumberFound=numberFound,StartedAt=new DateTimeOffset(2026,12,29,10,5,7,TimeSpan.FromHours(-8)),UserNum=7,
				ProblemCode=outcome=="Failed" ? "database_unavailable" : null };
		}

		private static void Save(Control root,string folder,string name,float scale) {
			using Bitmap bitmap=DesignSheetWindows.Capture(root,Rectangle.Empty);
			bitmap.Save(Path.Combine(folder,"dbm-"+name+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
		}

		private static Control Get(object target,string name) {
			return (Control)(target.GetType().GetField(name,FLAGS)?.GetValue(target) ?? throw new MissingFieldException(target.GetType().Name,name));
		}

		private static void Set(object target,string name,object value) {
			(target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name)).SetValue(target,value);
		}

		private static void Call(object target,string name,params object[] arrayArgs) {
			(target.GetType().GetMethod(name,FLAGS) ?? throw new MissingMethodException(target.GetType().Name,name)).Invoke(target,arrayArgs);
		}
	}
}
