// The gallery of FB-3 (docs/specs/fb3-revisions.md, section 10): the staff's second round, drawn at 100% and 150% on DocScreenshots' fictional
// practice in a scratch database (DocScreenshotDb). FB-3's own members are reached by name (reflection), so this file also builds on main before
// FB-3, where it draws the before pictures and skips what did not exist.
// Pictures: a group note opened by a click (the box its own lines, Unsaved in Signed); the Chart's right-click menu on a procedure and on a group
// note; Procedure Info for a planned and a completed procedure; the tooth chart at today's size with its grip, larger, at its largest, and with a
// module beside Chart; Family with one plan, two plans, and Account beside it; Tx Plan with two procedures selected and the visits of a button as
// priorities; Edit Procedure Button with codes, abbreviations and visits, and Visit of selected.
// Opt-in: OPMS_FB3_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB3Gallery {
		public const string VARIABLE_FOLDER="OPMS_FB3_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestMethod]
		public void Gallery_FB3_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-3 pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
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
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					List<Procedure> listProcedures=Procedures.Refresh(patNum);
					long procNumGroup=FB2aScreenshots.InsertGroupNote(listProcedures.FindAll(x => x.ProcStatus==ProcStat.C && x.ProcDate==new DateTime(2025,12,9)));
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							//FB-3a
							Save(folder,"fb3a-group-note-click"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,controlChart => OpenGroupNoteAtClick(controlChart,procNumGroup)));
							long procNumProcedure=listProcedures.First(x => x.ProcStatus==ProcStat.C).ProcNum;
							Save(folder,"fb3a-menu-procedure"+suffix,listSaved,listFailed,() => DrawChartWithMenu(patNum,scale,procNumProcedure));
							Save(folder,"fb3a-menu-group-note"+suffix,listSaved,listFailed,() => DrawChartWithMenu(patNum,scale,procNumGroup));
							Patient patient=Patients.GetPat(patNum);
							Family family=Patients.GetFamily(patNum);
							Procedure procedurePlanned=Procedures.Refresh(patNum).First(x => x.ProcStatus==ProcStat.TP);
							Procedure procedureComplete=Procedures.Refresh(patNum).First(x => x.ProcStatus==ProcStat.C);
							Save(folder,"fb3a-procedure-info-planned"+suffix,listSaved,listFailed,
								() => DrawDialogAt(new FormProcEdit(procedurePlanned,patient.Copy(),family),scale));
							Save(folder,"fb3a-procedure-info-complete"+suffix,listSaved,listFailed,
								() => DrawDialogAt(new FormProcEdit(procedureComplete,patient.Copy(),family),scale));
							//FB-3b
							foreach((string name,double ratio,bool isHeld) state in new[] { ("today",1.0,false),("larger",1.35,false),("largest",3.0,false),("beside",1.35,true) }) {
								Save(folder,"fb3b-tooth-chart-"+state.name+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,controlChart => SetToothChartSize(controlChart,state.ratio,state.isHeld)));
							}
							//FB-3d
							Save(folder,"fb3d-tp-two-selected"+suffix,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.TreatPlan,new ControlTreat(),control => {
								((ControlTreat)control).InitializeOnStartup();
								((ControlTreat)control).ModuleSelected(patNum);
							},scale,control => SelectTreatPlanRows(control,2)));
							//FB-3c, one plan
							Save(folder,"fb3c-family-one-plan"+suffix,listSaved,listFailed,() => DrawFamily(patNum,scale));
						}
						//FB-3c, two plans; Family with Account beside it
						InsertSecondPlan(patNum);
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							Save(folder,"fb3c-family-two-plans"+suffix,listSaved,listFailed,() => DrawFamily(patNum,scale));
							Size sizeArea=scale==1f ? new Size(1869,990) : new Size(2829,1490);
							Save(folder,"fb3c-family-account"+suffix,listSaved,listFailed,() => ModuleWindowsGallery.DrawRightSide(EnumModuleType.Family,new ControlFamily(),
								control => {
									((ControlFamily)control).InitializeOnStartup();
									((ControlFamily)control).ModuleSelected(patNum);
								},EnumModuleType.Account,new ControlAccount(),control => {
									((ControlAccount)control).InitializeOnStartup();
									((ControlAccount)control).ModuleSelected(patNum);
								},sizeArea,scale));
						}
						//FB-3e: a button with visits, and the plan they make
						ProcButton procButton=InsertImplantButton(out bool hasVisits);
						long patNumVisits=InsertVisitsPatient(docSampleData,hasVisits);
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							Save(folder,"fb3e-button-visits"+suffix,listSaved,listFailed,
								() => DrawDialogAt(new FormProcButtonEdit(procButton),scale,form => SelectButtonCodes(form,new[] { 0,1 })));
							Save(folder,"fb3e-tp-visits"+suffix,listSaved,listFailed,() => DocScreenshots.DrawModule(EnumModuleType.TreatPlan,new ControlTreat(),control => {
								((ControlTreat)control).InitializeOnStartup();
								((ControlTreat)control).ModuleSelected(patNumVisits);
							},scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				try {
					DocScreenshotDb.Drop(dbName);
				}
				catch(Exception) {
					//A failed drop leaves it on the local server: drop docs_screens_* by hand.
				}
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			File.WriteAllLines(Path.Combine(folder,"fb3-gallery-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			//The how-to guides' pictures (docs/how-to), under docs/screenshots' names.
			foreach((string from,string to) in new[] { ("fb3a-group-note-click-100","howto-group-note-in-row"),("fb3b-tooth-chart-larger-100","howto-tooth-chart-resize"),
				("fb3d-tp-two-selected-100","howto-tp-delete"),("fb3e-button-visits-100","howto-button-visits"),("fb3e-tp-visits-100","howto-tp-visits") })
			{
				string pathFrom=Path.Combine(folder,from+".png");
				if(File.Exists(pathFrom)) {
					File.Copy(pathFrom,Path.Combine(folder,to+".png"),overwrite:true);
				}
			}
		}

		internal static void Save(string folder,string name,List<string> listSaved,List<string> listFailed,Func<Bitmap> funcDraw) {
			File.AppendAllText(Path.Combine(folder,"fb3-gallery-progress.txt"),DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" "+name+Environment.NewLine);
			//A dialog shown while drawing (a message box) would wait for a click forever: closed after 20 seconds, with its text in the progress file.
			using System.Threading.Timer timer=new System.Threading.Timer(state => CloseDialogs(folder,name),null,20000,5000);
			try {
				DocScreenshots.Save(folder,name,listSaved,listFailed,funcDraw);
			}
			finally {
				FB2aScreenshots.ClearMainWindowStandIn();
			}
		}

		///<summary>Each visible top-level window of this process: its title and its children's text go to the progress file, then it is closed.</summary>
		private static void CloseDialogs(string folder,string name) {
			uint processId=(uint)System.Diagnostics.Process.GetCurrentProcess().Id;
			EnumWindows((hwnd,lParam) => {
				GetWindowThreadProcessId(hwnd,out uint processIdWindow);
				if(processIdWindow!=processId || !IsWindowVisible(hwnd)) {
					return true;
				}
				StringBuilder stringBuilderText=new StringBuilder(GetText(hwnd));
				EnumChildWindows(hwnd,(hwndChild,lParamChild) => {
					string text=GetText(hwndChild);
					if(text.Length>0) {
						stringBuilderText.Append(" | "+text);
					}
					return true;
				},IntPtr.Zero);
				File.AppendAllText(Path.Combine(folder,"fb3-gallery-progress.txt"),"  closed while drawing "+name+": "+stringBuilderText+Environment.NewLine);
				PostMessage(hwnd,0x0010,IntPtr.Zero,IntPtr.Zero);//WM_CLOSE
				return true;
			},IntPtr.Zero);
		}

		private static string GetText(IntPtr hwnd) {
			StringBuilder stringBuilder=new StringBuilder(512);
			GetWindowText(hwnd,stringBuilder,stringBuilder.Capacity);
			return stringBuilder.ToString();
		}

		private delegate bool EnumWindowsProc(IntPtr hWnd,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern bool EnumChildWindows(IntPtr hWndParent,EnumWindowsProc lpEnumFunc,IntPtr lParam);
		[DllImport("user32.dll")]
		private static extern uint GetWindowThreadProcessId(IntPtr hWnd,out uint lpdwProcessId);
		[DllImport("user32.dll",CharSet=CharSet.Unicode)]
		private static extern int GetWindowText(IntPtr hWnd,StringBuilder lpString,int nMaxCount);
		[DllImport("user32.dll")]
		private static extern bool IsWindowVisible(IntPtr hWnd);
		[DllImport("user32.dll")]
		private static extern bool PostMessage(IntPtr hWnd,uint msg,IntPtr wParam,IntPtr lParam);

		#region Chart
		///<summary>The Chart module of the patient at the scale; actionBeforeCapture runs after the module is filled.</summary>
		internal static Bitmap DrawChart(long patNum,float scale,Action<ControlChart> actionBeforeCapture) {
			return DocScreenshots.DrawModule(EnumModuleType.Chart,new ControlChart(),control => {
				ControlChart controlChart=(ControlChart)control;
				controlChart.Pd=new PatientData();
				FB2aScreenshots.SetMainWindowStandIn();
				controlChart.InitializeOnStartup();
				GridOld gridProg=GetGridProg(controlChart);
				EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
				eventInfoPage?.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,
					typeof(FB2aScreenshots).GetMethod(nameof(FB2aScreenshots.OnPageChanged),BindingFlags.Static|BindingFlags.NonPublic)));
				controlChart.ModuleSelected(patNum);
			},scale,control => actionBeforeCapture((ControlChart)control));
		}

		internal static GridOld GetGridProg(ControlChart controlChart) {
			return (GridOld)typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(controlChart);
		}

		///<summary>The group note opened by a click in the middle of its note (FB-3a; before FB-3a the note opened by its row), and a few words typed
		///at the end, so its Signed cell says Unsaved.</summary>
		internal static void OpenGroupNoteAtClick(ControlChart controlChart,long procNumGroup) {
			MethodInfo methodInfoOpen=typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS);
			if(methodInfoOpen==null) {
				return;
			}
			GridOld gridProg=GetGridProg(controlChart);
			int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
			gridProg.SetAll(false);
			gridProg.SetSelected(rowIndex,true);
			object[] arrayArgs=new object[methodInfoOpen.GetParameters().Length];
			arrayArgs[0]=rowIndex;
			if(arrayArgs.Length>1) {
				Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
				arrayArgs[1]=new Point(rectangleNote.Left+rectangleNote.Width/3,rectangleNote.Top+rectangleNote.Height/2);
			}
			methodInfoOpen.Invoke(controlChart,arrayArgs);
			DocScreenshots.Settle();
			if(typeof(ControlChart).GetField("_textNoteRow",FLAGS).GetValue(controlChart) is RichTextBox textNoteRow) {
				textNoteRow.AppendText(" BP 118/76.");
				typeof(ControlChart).GetMethod("NoteRow_Layout",FLAGS)?.Invoke(controlChart,null);
			}
		}

		///<summary>The Chart with its right-click menu on the procedure's row, the menu drawn where it opens.</summary>
		internal static Bitmap DrawChartWithMenu(long patNum,float scale,long procNum) {
			Bitmap bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmapModule=DrawChart(patNum,scale,controlChart => {
				GridOld gridProg=GetGridProg(controlChart);
				int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNum });
				gridProg.SetAll(false);
				gridProg.SetSelected(rowIndex,true);
				ContextMenuStrip contextMenuStrip=gridProg.ContextMenuStrip;
				Rectangle rectangleRow=gridProg.GetRowNoteBounds(rowIndex,0);
				Point pointInGrid=new Point(gridProg.Width/3,rectangleRow.Top-rectangleRow.Height/2);
				contextMenuStrip.Show(gridProg,pointInGrid);
				Application.DoEvents();
				try {
					bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				}
				finally {
					contextMenuStrip.Close();
				}
				Point pointGrid=DesignSheetWindows.GetBoundsIn(gridProg,controlChart.Parent).Location;
				pointMenu=new Point(pointGrid.X+pointInGrid.X,pointGrid.Y+pointInGrid.Y);
			});
			if(bitmapMenu==null) {
				return bitmapModule;
			}
			using(bitmapMenu)
			using(Graphics g=Graphics.FromImage(bitmapModule)) {
				g.DrawImage(bitmapMenu,pointMenu.X,pointMenu.Y,bitmapMenu.Width,bitmapMenu.Height);
			}
			return bitmapModule;
		}

		///<summary>FB-3b: the tooth chart at a ratio of its layout size, or held to it while a module is beside Chart (no grip).</summary>
		internal static void SetToothChartSize(ControlChart controlChart,double ratio,bool isHeld) {
			FieldInfo fieldInfoRatio=typeof(ControlChart).GetField("_ratioToothChart",FLAGS);
			if(fieldInfoRatio==null) {
				return;
			}
			typeof(ControlChart).GetField("_userNumToothChart",FLAGS).SetValue(controlChart,Security.CurUser?.UserNum??0);
			fieldInfoRatio.SetValue(controlChart,ratio);
			typeof(ControlChart).GetField("_isToothChartHeld",FLAGS).SetValue(controlChart,isHeld);
			controlChart.LayoutControls();
		}
		#endregion Chart

		#region Family and Tx Plan
		private static Bitmap DrawFamily(long patNum,float scale) {
			return DocScreenshots.DrawModule(EnumModuleType.Family,new ControlFamily(),control => {
				((ControlFamily)control).InitializeOnStartup();
				((ControlFamily)control).ModuleSelected(patNum);
			},scale);
		}

		///<summary>A second plan of another fictional carrier for the patient (the Secondary column).</summary>
		private static void InsertSecondPlan(long patNum) {
			Carrier carrier=new Carrier { CarrierName="Example Mutual Dental",Address="2 Example Way",City="Springfield",State="OR",Zip="97000",Phone="555-0170" };
			Carriers.Insert(carrier);
			InsPlan insPlan=new InsPlan { CarrierNum=carrier.CarrierNum,GroupName="Example Union Local",GroupNum="EX-2002",PlanType="",IsMedical=false };
			InsPlans.Insert(insPlan);
			InsSub insSub=new InsSub { PlanNum=insPlan.PlanNum,Subscriber=patNum,SubscriberID="EXM0002002",ReleaseInfo=true,AssignBen=true };
			InsSubs.Insert(insSub);
			PatPlans.Insert(new PatPlan { PatNum=patNum,InsSubNum=insSub.InsSubNum,Ordinal=2,Relationship=Relat.Self });
		}

		private static void SelectTreatPlanRows(UserControl control,int count) {
			GridOD gridMain=(GridOD)typeof(ControlTreat).GetField("gridMain",FLAGS).GetValue(control);
			gridMain.SetAll(false);
			int selected=0;
			for(int i=0;i<gridMain.ListGridRows.Count && selected<count;i++) {
				if(gridMain.ListGridRows[i].Tag is ProcTP) {
					gridMain.SetSelected(i,true);
					selected++;
				}
			}
		}
		#endregion Family and Tx Plan

		#region Procedure buttons
		private static readonly (string code,int visit)[] _arrayImplantCodes={ ("D7140",1),("D7953",1),("D6010",2),("D6056",3),("D6065",4) };
		private static readonly (string code,int visit)[] _arrayCrownCodes={ ("D2950",1),("D2740",2) };
		///<summary>Plain abbreviations and descriptions of this gallery's own for the implant codes (the new database names them by code only).</summary>
		///<summary>Fictional fees of the plan (the new database has no fees for these codes).</summary>
		private static readonly Dictionary<string,double> _dictFees=new Dictionary<string,double> {
			{ "D7140",210 },{ "D7953",480 },{ "D6010",2100 },{ "D6056",650 },{ "D6065",1450 },{ "D2950",305 },{ "D2740",1260 },
		};
		private static readonly Dictionary<string,(string abbr,string descript)> _dictImplantCodes=new Dictionary<string,(string abbr,string descript)> {
			{ "D7140",("Ext","Extraction") },
			{ "D7953",("Graft","Bone graft, socket") },
			{ "D6010",("Implant","Implant, surgical placement") },
			{ "D6056",("Abut","Abutment, prefabricated") },
			{ "D6065",("ImpCr","Crown on implant, ceramic") },
		};

		///<summary>The Implant button: its five codes, each with its visit when this build keeps visits (FB-3e).</summary>
		private static ProcButton InsertImplantButton(out bool hasVisits) {
			ProcButton procButton=new ProcButton { Description="Implant",Category=Defs.GetDefsForCategory(DefCat.ProcButtonCats,true).First().DefNum,
				ItemOrder=ProcButtons.GetCount() };
			ProcButtons.Insert(procButton);
			foreach(KeyValuePair<string,(string abbr,string descript)> pair in _dictImplantCodes) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(pair.Key);
				procedureCode.AbbrDesc=pair.Value.abbr;
				procedureCode.Descript=pair.Value.descript;
				ProcedureCodes.Update(procedureCode);
			}
			Cache.Refresh(InvalidType.ProcCodes);
			Type typeVisits=typeof(ProcButtons).Assembly.GetType("OpenPmsDentalBusiness.ProcButtonItemVisits");
			Type typeVisit=typeof(ProcButtons).Assembly.GetType("OpenPmsDentalBusiness.ProcButtonItemVisit");
			hasVisits=typeVisits!=null;
			IList listVisits=hasVisits ? (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(typeVisit)) : null;
			for(int i=0;i<_arrayImplantCodes.Length;i++) {
				ProcButtonItem procButtonItem=new ProcButtonItem { ProcButtonNum=procButton.ProcButtonNum,CodeNum=ProcedureCodes.GetCodeNum(_arrayImplantCodes[i].code),ItemOrder=i+1 };
				ProcButtonItems.Insert(procButtonItem);
				if(hasVisits) {
					object visit=Activator.CreateInstance(typeVisit);
					typeVisit.GetField("ProcButtonItemNum").SetValue(visit,procButtonItem.ProcButtonItemNum);
					typeVisit.GetField("Visit").SetValue(visit,_arrayImplantCodes[i].visit);
					listVisits.Add(visit);
				}
			}
			if(hasVisits) {
				typeVisits.GetMethod("InsertMany").Invoke(null,new object[] { listVisits });
			}
			ProcButtonItems.RefreshCache();
			return procButton;
		}

		///<summary>A fictional patient planned for an implant (visits 1 to 4) and then a crown (visits 1 and 2 of its button, so 5 and 6), the
		///priorities as the Chart gives them (ProcButtonVisits); before FB-3e, every procedure without a priority, as the Priority box left them.</summary>
		private static long InsertVisitsPatient(DocSampleData docSampleData,bool hasVisits) {
			Patient patientSelected=Patients.GetPat(docSampleData.PatNumSelected);
			Patient patient=new Patient { LName="Example",FName="Morgan",Birthdate=new DateTime(1971,4,9),Gender=PatientGender.Female,
				PatStatus=PatientStatus.Patient,PriProv=patientSelected.PriProv,HmPhone="555-0172",BillingType=patientSelected.BillingType,
				ClinicNum=patientSelected.ClinicNum };
			Patients.Insert(patient,false);
			Patient patientOld=patient.Copy();
			patient.Guarantor=patient.PatNum;
			Patients.Update(patient,patientOld);
			List<Def> listDefsPriority=Defs.GetDefsForCategory(DefCat.TxPriorities,true);
			if(hasVisits) {
				Type typeVisits=typeof(ProcButtons).Assembly.GetType("OpenPmsDentalBusiness.ProcButtonItemVisits");
				listDefsPriority=(List<Def>)typeVisits.GetMethod("AddPrioritiesUpTo").Invoke(null,new object[] { 6 });
			}
			int lastVisit=0;
			foreach((string code,int visit)[] arrayCodes in new[] { _arrayImplantCodes,_arrayCrownCodes }) {
				int lastAfter=lastVisit;
				foreach((string code,int visit) item in arrayCodes) {
					long priorityNum=hasVisits ? listDefsPriority[lastVisit+item.visit-1].DefNum : 0;
					lastAfter=Math.Max(lastAfter,lastVisit+item.visit);
					ProcedureCode procedureCode=ProcedureCodes.GetProcCode(ProcedureCodes.GetCodeNum(item.code));
					Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=procedureCode.CodeNum,ProcStatus=ProcStat.TP,ToothNum="19",
						ProvNum=patient.PriProv,DateTP=DateTime.Today,ProcDate=DateTime.Today,Priority=priorityNum,
						ProcFee=_dictFees[item.code],ClinicNum=patient.ClinicNum };
					Procedures.Insert(procedure);
				}
				lastVisit=lastAfter;
			}
			TreatPlans.AuditPlans(patient.PatNum,TreatPlanType.Insurance);
			return patient.PatNum;
		}

		private static void SelectButtonCodes(FormODBase form,int[] arrayRows) {
			if(typeof(FormProcButtonEdit).GetField("gridCodes",FLAGS)?.GetValue(form) is GridOD gridCodes) {
				gridCodes.SetAll(false);
				foreach(int row in arrayRows) {
					gridCodes.SetSelected(row,true);
				}
				if(typeof(FormProcButtonEdit).GetField("comboVisitOfSelected",FLAGS)?.GetValue(form) is OpenPmsDental.UI.ComboBox comboBox) {
					comboBox.SelectedIndex=1;
				}
			}
		}
		#endregion Procedure buttons

		///<summary>A dialog with its Load run at the scale (FormODBase's layout manager, as WindowBuilder.LayOutAt lays a window out, then the fonts
		///Windows scales, the text of its lists, grids and tabs painted at the scale's dpi), never shown: its client area.</summary>
		internal static Bitmap DrawDialogAt(FormODBase formODBase,float scale,Action<FormODBase> actionBeforeCapture=null) {
			if(scale==1f) {
				return DocScreenshots.DrawDialog(formODBase,actionBeforeCapture);
			}
			return DesignSheetWindows.DrawAtDpi(scale,() => DocScreenshots.DrawDialog(formODBase,form => {
				LayoutManagerForms layoutManager=form.GetLayoutManager();
				layoutManager.SetScaleMS(scale);
				int widthBorder=(int)Math.Round(8+(5*(layoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
				form.Bounds=new Rectangle(form.Left,form.Top,layoutManager.Scale(layoutManager.SizeClientOriginal.Width)+widthBorder*2,
					layoutManager.Scale(layoutManager.SizeClientOriginal.Height)+widthBorder+layoutManager.GetHeightTitleBar());
				layoutManager.LayoutFormBoundsAndFonts(form);
				Size sizeClient=new Size(layoutManager.Scale(layoutManager.SizeClientOriginal.Width),layoutManager.Scale(layoutManager.SizeClientOriginal.Height));
				Control panelClient=form.PanelClient;
				if(panelClient!=null && (panelClient.Width<sizeClient.Width || panelClient.Height<sizeClient.Height)) {
					panelClient.Size=new Size(Math.Max(panelClient.Width,sizeClient.Width),Math.Max(panelClient.Height,sizeClient.Height));
					layoutManager.LayoutControlBoundsAndFonts(panelClient);
				}
				DocScreenshots.Settle();
				//The fonts Windows scales on a 150% screen (labels, buttons, check boxes), as the UI gallery draws them (GridStyleGallery).
				GridStyleGallery.ScaleFontsAsWindowsDoes(panelClient??form,scale);
				DocScreenshots.Settle();
				actionBeforeCapture?.Invoke(form);
			}));
		}
	}
}
