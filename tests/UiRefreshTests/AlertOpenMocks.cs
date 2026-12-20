// The mocks of ALERT-OPEN's tabs (docs/specs/alert-open-targets.md, "Tabs by what to do") for the owner's review before the build: the Alerts
// window as it is with a mixed list (claims, an appointment and a patient, two setup alerts, a job run, a maintenance reminder, one program
// alert), then with the program's own tab control put over the grid by this test (All selected; Setup selected, its line under Open and its
// details with their line breaks), at 100% and 150%. FormAlerts itself is not changed. The new parts are outlined in orange and explained in a
// band marked "MOCK: NOT BUILT". No database (the window needs none); nothing is shown. Opt-in: OPMS_ALERTOPEN_MOCKS names the folder.
// Fictional values only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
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
	public class AlertOpenMocks {
		private const string VARIABLE_FOLDER="OPMS_ALERTOPEN_MOCKS";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly Color _colorCallout=Color.FromArgb(232,112,0);
		private static readonly DateTimeOffset _dateTimeNow=new DateTimeOffset(2026,12,19,16,30,0,TimeSpan.Zero);

		///<summary>The tabs of the design, in their order.</summary>
		private enum EnumMockTab {
			All,
			Claims,
			PatientsAppointments,
			Setup,
			JobsSystem,
		}

		private static readonly string[] _arrayTabNames={ "All","Claims","Patients and appointments","Setup","Jobs and system" };

		[TestMethod]
		public void Mocks_AlertOpen_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the ALERT-OPEN mocks.");
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					NoDatabaseGuard.Install();
					try {
						DesignSheetWindows.IsGridPaintedAtDpi=true;
						DesignSheetWindows.IsTabControlPaintedAtDpi=true;
						foreach(float scale in new[] { 1f,1.5f }) {
							DesignSheetWindows.PaintDpiScale=scale;
							string suffix=scale==1f ? "" : "-150";
							DocScreenshots.Save(folder,"alertopen-before"+suffix,listSaved,listFailed,() => DrawBefore(scale));
							DocScreenshots.Save(folder,"alertopen-all-after"+suffix,listSaved,listFailed,() => DrawAll(scale));
							DocScreenshots.Save(folder,"alertopen-setup-after"+suffix,listSaved,listFailed,() => DrawSetup(scale));
						}
					}
					finally {
						DesignSheetWindows.IsGridPaintedAtDpi=false;
						DesignSheetWindows.IsTabControlPaintedAtDpi=false;
						DesignSheetWindows.PaintDpiScale=1f;
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
			}
			File.WriteAllLines(Path.Combine(folder,"alertopen-mocks-failed.txt"),listFailed);
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual(6,listSaved.Count);
		}

		#region Pictures
		///<summary>Today's window: the whole mixed list, the failed delivery selected.</summary>
		private static Bitmap DrawBefore(float scale) {
			FormAlerts form=MakeForm(GetProgramAlerts(),GetWorkflowAlerts().Select(x => x.Alert).ToList());
			return FB3Gallery.DrawDialogAt(form,scale,formShown => Select((FormAlerts)formShown,1));
		}

		///<summary>All selected: the tabs with their counts over the same list, the same row selected; Mine unchanged.</summary>
		private static Bitmap DrawAll(float scale) {
			FormAlerts form=MakeForm(GetProgramAlerts(),GetWorkflowAlerts().Select(x => x.Alert).ToList());
			List<Rectangle> listRectangles=new List<Rectangle>();
			using Bitmap bitmapWindow=FB3Gallery.DrawDialogAt(form,scale,formShown => {
				FormAlerts formAlerts=(OpenPmsDental.FormAlerts)formShown;
				Select(formAlerts,1);
				OpenPmsDental.UI.TabControl tabControl=AddTabs(formAlerts,EnumMockTab.All);
				Control root=formAlerts.PanelClient??(Control)formAlerts;
				listRectangles.Add(GetStripRectangle(root,tabControl));
				listRectangles.Add(ToRoot(root,(Control)Get(formAlerts,"_checkMine")));
			});
			return DrawWithBand(bitmapWindow,listRectangles,scale,new[] {
				"1  Tabs over the list, by what to do: All, Claims, Patients and appointments, Setup, Jobs and system. Each counts its open alerts;",
				"   All is first and is selected when the window opens. An acknowledged alert (W203, Read \"Ack\") is listed but not counted.",
				"   An alert is on the tab of the window its Open opens; one with no Open button is on Jobs and system.",
				"2  Mine stays a check box and filters every tab. The buttons, the line under Open and the details act on the selected tab's rows." });
		}

		///<summary>Setup selected: only the setup alerts, the aging one selected, the line under Open naming the window OpenSetup opens and the
		///details with the alert's line breaks.</summary>
		private static Bitmap DrawSetup(float scale) {
			List<(EnumMockTab Tab,WorkflowAlert Alert)> listAlerts=GetWorkflowAlerts();
			FormAlerts form=MakeForm(new List<AlertItem>(),listAlerts.Where(x => x.Tab==EnumMockTab.Setup).Select(x => x.Alert).ToList());
			List<Rectangle> listRectangles=new List<Rectangle>();
			using Bitmap bitmapWindow=FB3Gallery.DrawDialogAt(form,scale,formShown => {
				FormAlerts formAlerts=(OpenPmsDental.FormAlerts)formShown;
				Select(formAlerts,0);
				//What the build shows for OpenSetup (SetupWindow PreferencesAccount): Open enabled, the window named, the details' line breaks kept.
				((Control)Get(formAlerts,"butOpenForm")).Enabled=true;
				Control labelOpenForm=(Control)Get(formAlerts,"labelOpenForm");
				labelOpenForm.Text="Window to open:\r\nPreferences, Account - General";
				Control textDetail=(Control)Get(formAlerts,"textDetail");
				WorkflowAlert workflowAlertAging=listAlerts.First(x => x.Tab==EnumMockTab.Setup).Alert;
				string detail=workflowAlertAging.Detail??"";
				textDetail.Text=textDetail.Text.Replace(WorkflowView.Clean(detail,2000),detail.Replace("\n","\r\n"));
				OpenPmsDental.UI.TabControl tabControl=AddTabs(formAlerts,EnumMockTab.Setup);
				Control root=formAlerts.PanelClient??(Control)formAlerts;
				Rectangle rectangleTab=tabControl.GetTabRect((int)EnumMockTab.Setup);
				rectangleTab.Offset(ToRoot(root,tabControl).Location);
				listRectangles.Add(rectangleTab);
				listRectangles.Add(ToRoot(root,labelOpenForm));
				listRectangles.Add(ToRoot(root,textDetail));
				DocScreenshots.Settle();
			});
			return DrawWithBand(bitmapWindow,listRectangles,scale,new[] {
				"1  The Setup tab: only the alerts whose Open opens a setup window (OpenSetup's windows, a program link's setup).",
				"2  The line under Open names the window OpenSetup opens, here Preferences on its Account - General page (SetupWindow PreferencesAccount).",
				"3  The details keep the alert's line breaks: the step to take, then why, each on its own line (today they run together)." });
		}
		#endregion Pictures

		#region The window
		///<summary>The window as the main window hands it over, for the user 7 linked to the provider 3 (DOC1); its read of the API's alerts gives
		///listWorkflowAlerts.</summary>
		private static FormAlerts MakeForm(List<AlertItem> listAlertItems,List<WorkflowAlert> listWorkflowAlerts) {
			AlertRecipientCaller alertRecipientCaller=new AlertRecipientCaller(7,new long[0],x => true) {
				ProvNum=3,
				FuncProviderAbbr=x => x==3 ? "DOC1" : x==4 ? "DOC2" : "",
				FuncUserName=x => x==7 ? "Sam Rivera" : x==8 ? "Jordan Lee" : "",
			};
			FormAlerts form=new FormAlerts();
			form.ListAlertItems=listAlertItems;
			form.ListAlertReads=new List<AlertRead>();
			form.AlertListWorkflow=new AlertListWorkflow {
				Access=new WorkflowAccess(new HashSet<string>(ApiOperations.All.Select(x => x.OperationId)),x => true),
				Time=WorkflowTime.Utc,
				FuncUserName=x => x==7 ? "Sam Rivera" : "Jordan Lee",
				Caller=alertRecipientCaller,
				FuncRead=() => {
					AlertWorkflowRead alertWorkflowRead=new AlertWorkflowRead();
					alertWorkflowRead.ListAlerts.AddRange(listWorkflowAlerts);
					return alertWorkflowRead;
				},
			};
			return form;
		}

		///<summary>Waits for the window's read of the API's alerts (started by Load) to be shown, then selects the row as a click does.</summary>
		private static void Select(FormAlerts form,int index) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while((bool)Get(form,"_isReadingWorkflow") && stopwatch.Elapsed<TimeSpan.FromSeconds(20)) {
				Application.DoEvents();
				Thread.Sleep(20);
			}
			DocScreenshots.Settle();
			form.FillGrid();//the rows measured again at the scale (Load filled them at 100%)
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			gridMain.SetAll(false);
			gridMain.SetSelected(index,true);
			form.GetType().GetField("_gridNum",FLAGS)!.SetValue(form,index);
			form.GetType().GetMethod("UpdateButtons",FLAGS)!.Invoke(form,null);
			DocScreenshots.Settle();
		}

		///<summary>The program's tab control in the grid's place, its tabs with their counts, the selected one chosen; the grid moved onto the
		///selected tab's page. Everything else stays where it is: the window keeps its size.</summary>
		private static OpenPmsDental.UI.TabControl AddTabs(FormAlerts form,EnumMockTab mockTabSelected) {
			LayoutManagerForms layoutManager=form.GetLayoutManager();
			GridOD gridMain=(GridOD)Get(form,"gridMain");
			Control parent=gridMain.Parent!;
			OpenPmsDental.UI.TabControl tabControl=new OpenPmsDental.UI.TabControl { Name="tabAlerts",Bounds=gridMain.Bounds,Anchor=gridMain.Anchor };
			layoutManager.Add(tabControl,parent);
			Dictionary<EnumMockTab,int> dictCounts=GetCounts();
			for(int i=0;i<_arrayTabNames.Length;i++) {
				string text=_arrayTabNames[i]+" ("+dictCounts[(EnumMockTab)i].ToString(CultureInfo.InvariantCulture)+")";
				layoutManager.Add(new OpenPmsDental.UI.TabPage(text) { Name="tabPage"+((EnumMockTab)i).ToString() },tabControl);
			}
			tabControl.SelectedIndex=(int)mockTabSelected;
			tabControl.LayoutTabs();
			DocScreenshots.Settle();
			Rectangle rectanglePage=tabControl.TabPages[(int)mockTabSelected].Bounds;
			rectanglePage.Offset(tabControl.Location);
			layoutManager.Move(gridMain,rectanglePage);
			gridMain.BringToFront();
			DocScreenshots.Settle();
			Rectangle rectangleLastTab=tabControl.GetTabRect(_arrayTabNames.Length-1);
			Assert.IsTrue(rectangleLastTab.Right<=tabControl.Width,"the tabs fit over the grid");
			return tabControl;
		}

		///<summary>The open alerts of each tab (the program's alert counts; an acknowledged workflow alert does not).</summary>
		private static Dictionary<EnumMockTab,int> GetCounts() {
			Dictionary<EnumMockTab,int> dictCounts=Enum.GetValues(typeof(EnumMockTab)).Cast<EnumMockTab>().ToDictionary(x => x,x => 0);
			List<EnumMockTab> listTabsOpen=GetWorkflowAlerts().Where(x => x.Alert.State=="Open").Select(x => x.Tab).ToList();
			listTabsOpen.AddRange(GetProgramAlerts().Select(x => EnumMockTab.PatientsAppointments));//the radiology orders' list
			foreach(EnumMockTab mockTab in listTabsOpen) {
				dictCounts[mockTab]++;
				dictCounts[EnumMockTab.All]++;
			}
			return dictCounts;
		}
		#endregion The window

		#region Sample alerts
		///<summary>One program alert: radiology orders waiting (its window, the radiology order list, is on Patients and appointments).</summary>
		private static List<AlertItem> GetProgramAlerts() {
			return new List<AlertItem> {
				new AlertItem { AlertItemNum=51,Type=AlertType.RadiologyProcedures,Description="2 orders wait for approval",
					Actions=ActionType.MarkAsRead|ActionType.OpenForm,FormToOpen=FormType.FormRadOrderList },
			};
		}

		///<summary>The API's alerts as listWorkflowAlerts gives them, each with the tab the design puts it on.</summary>
		private static List<(EnumMockTab Tab,WorkflowAlert Alert)> GetWorkflowAlerts() {
			WorkflowAlert workflowAlertEra=Entry(203,"era_not_posted.44","Post the ERA from Example Dental Plan","OpenEra",new WorkflowAlertActionKeys { EtransNum=44 });
			workflowAlertEra.State="Acknowledged";
			workflowAlertEra.DateTimeAcknowledged=_dateTimeNow.AddMinutes(-40);
			workflowAlertEra.AcknowledgedByUserNum=8;
			return new List<(EnumMockTab,WorkflowAlert)> {
				(EnumMockTab.Claims,Entry(201,"clearinghouse_delivery.31","Claim delivery failed: send it again from Claims to Send","OpenDelivery",
					new WorkflowAlertActionKeys { DeliveryNum=31,ClaimNum=12,PatNum=5 },severity:"Error",provNum:3)),
				(EnumMockTab.Claims,Entry(202,"clearinghouse_mailing.9","Print and mail the claim: the payer takes no electronic claims","OpenMailing",
					new WorkflowAlertActionKeys { MailingNum=9,ClaimNum=14,PatNum=6 })),
				(EnumMockTab.Claims,workflowAlertEra),
				(EnumMockTab.PatientsAppointments,Entry(204,"insurance_check.appointment.77","Check the patient's insurance before the visit on 12/21/2026",
					"OpenAppointment",new WorkflowAlertActionKeys { PatNum=5 },userNum:7)),
				(EnumMockTab.PatientsAppointments,Entry(205,"email_bounced.6","Correct the patient's e-mail address: messages to it are returned",
					"OpenPatient",new WorkflowAlertActionKeys { PatNum=6 })),
				(EnumMockTab.Setup,Entry(206,"aging_not_run","Set the automated aging time: aging did not run last night","OpenSetup",
					new WorkflowAlertActionKeys(),severity:"Error",
					detail:"In Preferences, Account - General, set Aging time to a time the server is on.\nBalances were last aged on 12/17/2026.")),
				(EnumMockTab.Setup,Entry(207,"clearinghouse_login_refused","Check the clearinghouse's login: it refused the connection","OpenSetup",
					new WorkflowAlertActionKeys())),
				(EnumMockTab.JobsSystem,Entry(208,"job_run_failed.recall_sync","Look at the job's run: Recall Sync failed",null,null,
					resource:"workflow/runs/55",jobNum:4)),
				(EnumMockTab.JobsSystem,Entry(209,"maintenance_due.12","Maintenance due 12/22/2026: compressor filter",null,null,resource:"maintitems/12")),
			};
		}

		private static WorkflowAlert Entry(long alertNum,string code,string title,string? action,WorkflowAlertActionKeys? workflowAlertActionKeys,
			string severity="Warning",long? provNum=null,long? userNum=null,string detail="",string? resource=null,long? jobNum=null)
		{
			return new WorkflowAlert { AlertNum=alertNum,Kind="NeedsPerson",Severity=severity,State="Open",Code=code,Source="workflow",Title=title,
				Detail=detail,Action=action,ActionKeys=workflowAlertActionKeys,Resource=resource,JobNum=jobNum,
				For=provNum==null && userNum==null ? null : new WorkflowAlertFor { ProvNum=provNum,UserNum=userNum },
				Occurrences=1,DateTimeRaised=_dateTimeNow.AddMinutes(-10*(alertNum-200)-30) };
		}
		#endregion Sample alerts

		#region Drawing
		///<summary>The window's picture with the rectangles outlined and numbered, and the band under it, at the scale.</summary>
		internal static Bitmap DrawWithBand(Bitmap bitmapWindow,List<Rectangle> listRectangles,float scale,string[] arrayLines) {
			using Font fontBand=new Font("Segoe UI",9.5f*scale);
			using Font fontTitle=new Font("Segoe UI",10f*scale,FontStyle.Bold);
			using Font fontNumber=new Font("Segoe UI",9f*scale,FontStyle.Bold);
			int pad=(int)Math.Round(8*scale);
			int heightTitle=(int)Math.Round(22*scale);
			int heightLine=(int)Math.Round(19*scale);
			int widthText;
			using(Bitmap bitmapMeasure=new Bitmap(1,1))
			using(Graphics graphicsMeasure=Graphics.FromImage(bitmapMeasure)) {
				graphicsMeasure.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
				widthText=(int)Math.Ceiling(arrayLines.Max(x => graphicsMeasure.MeasureString(x,fontBand).Width));
			}
			int heightBand=pad+heightTitle+arrayLines.Length*heightLine+pad;
			Bitmap bitmap=new Bitmap(Math.Max(bitmapWindow.Width,widthText+2*pad),bitmapWindow.Height+heightBand,PixelFormat.Format24bppRgb);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(Color.White);
			g.DrawImage(bitmapWindow,0,0,bitmapWindow.Width,bitmapWindow.Height);
			g.SmoothingMode=SmoothingMode.AntiAlias;
			using Pen pen=new Pen(_colorCallout,2.5f*scale);
			using SolidBrush brush=new SolidBrush(_colorCallout);
			int sizeNumber=(int)Math.Round(18*scale);
			for(int i=0;i<listRectangles.Count;i++) {
				Rectangle rectangle=Rectangle.Inflate(listRectangles[i],(int)Math.Round(3*scale),(int)Math.Round(3*scale));
				g.DrawRectangle(pen,rectangle);
				Rectangle rectangleNumber=new Rectangle(rectangle.Right-sizeNumber/2,rectangle.Top-sizeNumber/2,sizeNumber,sizeNumber);
				g.FillEllipse(brush,rectangleNumber);
				using StringFormat stringFormat=new StringFormat { Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center };
				g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
				g.DrawString((i+1).ToString(CultureInfo.InvariantCulture),fontNumber,Brushes.White,rectangleNumber,stringFormat);
			}
			g.SmoothingMode=SmoothingMode.None;
			int yBand=bitmapWindow.Height;
			using SolidBrush brushBand=new SolidBrush(Color.FromArgb(255,244,229));
			g.FillRectangle(brushBand,0,yBand,bitmap.Width,heightBand);
			g.FillRectangle(brush,0,yBand,bitmap.Width,(int)Math.Round(3*scale));
			//The band's text in GDI+ with grey anti-aliasing: GDI's ClearType on a picture smears it.
			g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
			g.DrawString("MOCK: NOT BUILT",fontTitle,brush,pad,yBand+pad);
			using SolidBrush brushText=new SolidBrush(Color.FromArgb(40,40,40));
			for(int i=0;i<arrayLines.Length;i++) {
				g.DrawString(arrayLines[i],fontBand,brushText,pad,yBand+pad+heightTitle+i*heightLine);
			}
			return bitmap;
		}

		///<summary>The tab strip's tabs, in root's coordinates.</summary>
		private static Rectangle GetStripRectangle(Control root,OpenPmsDental.UI.TabControl tabControl) {
			Rectangle rectangle=tabControl.GetTabRect(0);
			for(int i=1;i<tabControl.TabPages.Count;i++) {
				rectangle=Rectangle.Union(rectangle,tabControl.GetTabRect(i));
			}
			rectangle.Offset(ToRoot(root,tabControl).Location);
			return rectangle;
		}

		private static Rectangle ToRoot(Control root,Control control) {
			return root.RectangleToClient(control.Parent!.RectangleToScreen(control.Bounds));
		}

		private static object Get(Form form,string name) {
			return form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name);
		}
		#endregion Drawing
	}
}
