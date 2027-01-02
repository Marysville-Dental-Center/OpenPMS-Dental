// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): where a recorded visit starts and shows in the program's
// windows, at 100% and 150%: Edit Appointment, the Chart's Print menu and Medical, before (the practice records no visits, which looks as the program did)
// and after; and the red bar on real windows: the main window maximised with the Chart, a window and a message over it, the program's WPF window, each state
// of the bar, the bar on the screen when every window is minimised, and the bar in the title of a window that fills the screen. The windows with bars are
// real ones, nearly transparent, printed by Windows and put together where they stood. Drawn on DocScreenshots' fictional practice in a scratch database.
// The Record Visit window and the review are drawn by tests/OpenPmsApiTests/VisitWindowGallery.cs. Opt-in: OPMS_VISITS_GALLERY names the folder (run it alone).
// Synthetic data only.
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
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class VisitGallery {
		public const string VARIABLE_FOLDER="OPMS_VISITS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const double _opacity=0.012;
		private static readonly VisitBarButton[] _arrayRecording={ VisitBarButton.Stop,VisitBarButton.Pause };

		private static VisitIndicator Indicator(string patientName,bool isPaused=false,string notice="") {
			return new VisitIndicator(true,1,patientName,new TimeSpan(0,12,41),isPaused,notice);
		}

		[TestMethod]
		public void Gallery_VisitsInTheProgram_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=(CultureInfo)new CultureInfo("en-US",false).Clone();
			cultureInfo.DateTimeFormat.ShortDatePattern="MM/dd/yyyy";
			CultureInfo? cultureInfoDefaultBefore=CultureInfo.DefaultThreadCurrentCulture;
			CultureInfo.DefaultThreadCurrentCulture=cultureInfo;
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					DocSampleData docSampleData=DocSampleData.Insert();
					long appointmentTypeNum=MakeTodaysConsultation(docSampleData.AptNumSelected);
					foreach(string side in new[] { "before","after","bars" }) {
						Directory.CreateDirectory(Path.Combine(folder!,side));
					}
					foreach(float scale in new[] { 1f,1.5f }) {
						DrawBeforeAndAfter(folder!,docSampleData,appointmentTypeNum,scale,listSaved,listFailed);
					}
					foreach(float scale in new[] { 1f,1.5f }) {
						DrawBars(folder!,docSampleData,scale,listSaved);
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.IsTrue(listSaved.Count>0);
		}

		///<summary>Record Visit is for today's appointment.</summary>
		private static long MakeTodaysConsultation(long aptNum) {
			long appointmentTypeNum=OpenPmsDentalBusiness.Crud.AppointmentTypeCrud.Insert(new AppointmentType { AppointmentTypeName="Consultation" });
			AppointmentTypes.RefreshCache();
			Appointment appointment=Appointments.GetOneApt(aptNum);
			appointment.AppointmentTypeNum=appointmentTypeNum;
			appointment.AptDateTime=DateTime.Today.AddHours(9);
			appointment.AptStatus=ApptStatus.Scheduled;
			OpenPmsDentalBusiness.Crud.AppointmentCrud.Update(appointment);
			return appointmentTypeNum;
		}

		#region Where it starts and shows
		private static void DrawBeforeAndAfter(string folder,DocSampleData docSampleData,long appointmentTypeNum,float scale,List<string> listSaved,List<string> listFailed) {
			long patNum=docSampleData.PatNumSelected;
			FormOpenDental.PatNumCur=patNum;
			Patient patient=Patients.GetPat(patNum);
			using Form formMain=new Form();
			DesignSheetWindows.IsPrintingWithoutChildren=true;
			try {
				foreach(bool isAfter in new[] { false,true }) {
					string Name(string name) {
						return (isAfter ? "after/" : "before/")+name+"-"+(scale==1f ? "100" : "150");
					}
					using VisitStage visitStage=new VisitStage(formMain,isAfter,appointmentTypeNum);
					FB3Gallery.Save(folder,Name("edit-appointment"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
						new FormApptEdit(docSampleData.AptNumSelected) { FuncDocumentWindows=() => visitStage.Windows,FuncDictationHost=() => visitStage.Host },scale));
					FB3Gallery.Save(folder,Name("medical"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
						new FormMedical(PatientNotes.Refresh(patNum,patient.Guarantor),patient) { FuncDictationHost=() => visitStage.Host },scale,form => ShowAnswer(form)));
					Prefs.UpdateBool(PrefName.ShowFeatureEhr,true);//with Decision Support beside Save (PARITY-WEB)
					FB3Gallery.Save(folder,Name("medical-ehr"),listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
						new FormMedical(PatientNotes.Refresh(patNum,patient.Guarantor),patient) { FuncDictationHost=() => visitStage.Host },scale,form => ShowAnswer(form)));
					Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);
					FB3Gallery.Save(folder,Name("chart-print-menu"),listSaved,listFailed,() => DrawChart(patNum,scale,visitStage,isAfter));
				}
			}
			finally {
				DesignSheetWindows.IsPrintingWithoutChildren=false;
			}
		}

		///<summary>The line as the OpenPMS API's answer gives it.</summary>
		private static void ShowAnswer(FormODBase formODBase) {
			if(typeof(FormMedical).GetField("_labelVisitConsent",FLAGS)!.GetValue(formODBase) is Label label) {
				label.Text=VisitConsent.FromAnswers(new[] { new SpeechConsent { ConsentNum=1,PatNum=1,Agreed=true,ConsentTextVersion=3,UserNum=1,
					DateTimeRecorded=new DateTimeOffset(2026,12,3,17,41,0,TimeSpan.Zero) } },1,3).GetLine("Alex",CultureInfo.GetCultureInfo("en-US"),TimeZoneInfo.Utc);
				((Control)typeof(FormMedical).GetField("_butVisitConsent",FLAGS)!.GetValue(formODBase)!).Visible=true;
			}
		}

		private static Bitmap DrawChart(long patNum,float scale,VisitStage visitStage,bool isAfter) {
			Bitmap? bitmapMenu=null;
			Point pointMenu=Point.Empty;
			Bitmap bitmapModule=FB3Gallery.DrawChart(patNum,scale,controlChart => {
				controlChart.StartVisits(visitStage.Host);
				controlChart.StartVisitSummary(visitStage.Windows);
				controlChart.LayoutToolBar();
				ToolBarOD toolBarOD=(ToolBarOD)typeof(ControlChart).GetField("ToolBarMain",FLAGS)!.GetValue(controlChart)!;
				ODToolBarButton toolBarButton=toolBarOD.Buttons["Print"];
				ContextMenuStrip contextMenuStrip=toolBarButton.ContextMenuStripDropDown;
				contextMenuStrip.Show(toolBarOD,new Point(0,toolBarOD.Height));
				Application.DoEvents();
				try {
					Assert.AreEqual(isAfter,contextMenuStrip.Items["menuItemRecordVisit"]!.Visible);
					bitmapMenu=new Bitmap(contextMenuStrip.Width,contextMenuStrip.Height,PixelFormat.Format24bppRgb);
					contextMenuStrip.DrawToBitmap(bitmapMenu,new Rectangle(Point.Empty,bitmapMenu.Size));
				}
				finally {
					contextMenuStrip.Close();
				}
				Rectangle rectangle=DesignSheetWindows.GetBoundsIn(toolBarOD,controlChart.Parent);
				pointMenu=new Point(rectangle.Left+toolBarButton.Bounds.Left,rectangle.Bottom);
			});
			using(bitmapMenu!)
			using(Graphics g=Graphics.FromImage(bitmapModule)) {
				g.DrawImage(bitmapMenu!,pointMenu.X,pointMenu.Y,bitmapMenu!.Width,bitmapMenu.Height);
			}
			return bitmapModule;
		}
		#endregion Where it starts and shows

		#region The red bar
		private static void DrawBars(string folder,DocSampleData docSampleData,float scale,List<string> listSaved) {
			long patNum=docSampleData.PatNumSelected;
			Patient patient=Patients.GetPat(patNum);
			string patientName=patient.GetNameFL();
			string suffix="-"+(scale==1f ? "100" : "150");
			VisitBar.OpacityForTests=3;
			VisitBars.ScaleForTests=scale;
			List<IntPtr> listHandles=new List<IntPtr>();
			VisitBars.FuncIsWindowForTests=listHandles.Contains;
			VisitBars visitBars=new VisitBars(x => Assert.Fail(x));
			List<Form> listForms=new List<Form>();
			T Open<T>(T form,Rectangle rectangle) where T:Form {
				form.Opacity=_opacity;
				form.StartPosition=FormStartPosition.Manual;
				form.ShowInTaskbar=false;
				form.Location=rectangle.Location;
				form.Show();
				ScaleTo(form,scale);
				if(!rectangle.Size.IsEmpty) {
					form.Bounds=rectangle;
				}
				DocScreenshots.Settle();
				listHandles.Add(form.Handle);
				listForms.Add(form);
				return form;
			}
			void CloseAll() {
				visitBars.Show(VisitIndicator.None,Array.Empty<VisitBarButton>());
				foreach(Form form in listForms) {
					form.Close();
					form.Dispose();
				}
				listForms.Clear();
				listHandles.Clear();
			}
			void Save(string name,Rectangle rectangleCrop=default) {
				DocScreenshots.Settle();
				string path=Path.Combine(folder,"bars/"+name+suffix+".png");
				using Bitmap bitmap=Compose(visitBars,listForms,rectangleCrop);
				bitmap.Save(path,ImageFormat.Png);
				listSaved.Add(path);
			}
			try {
				Rectangle area=System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
				//The main window: as it is, and while a visit is recorded; maximised, so it gives up the bar's height.
				MainStage mainStage=new MainStage(patNum);
				Rectangle rectangleMain=new Rectangle(area.Left,area.Top,Math.Min(area.Width,S(1440,scale)),Math.Min(area.Height,S(880,scale)));
				Open(mainStage,rectangleMain);
				for(int i=0;i<60;i++) {//the tooth chart draws in its own time
					Application.DoEvents();
					Thread.Sleep(20);
				}
				Save("main-window-nothing-recorded",rectangleMain);
				visitBars.Show(Indicator(patientName),_arrayRecording);
				Save("main-window-recording",rectangleMain);
				//A window and a message over it, each with its own.
				Open(new FormMedical(PatientNotes.Refresh(patNum,patient.Guarantor),patient) { FuncDictationHost=() => null },
					new Rectangle(area.Left+S(260,scale),area.Top+S(140,scale),0,0));
				Open(new CodeBase.MsgBoxCopyPaste("The appointment was saved.") { Text="Message" },
					new Rectangle(area.Left+S(760,scale),area.Top+S(420,scale),S(360,scale),S(180,scale)));
				visitBars.Show(Indicator(patientName),_arrayRecording);
				Save("windows-over-each-other",rectangleMain);
				Assert.AreEqual("",visitBars.Look());
				CloseAll();
				if(scale==1f) {//one of the program's WPF windows; its content takes the screen's own scale alone
					FrmMyDictations frmMyDictations=new FrmMyDictations(new MyDictationsUi());
					frmMyDictations.Show();
					FormFrame formFrame=(FormFrame)typeof(FrmODBase).GetField("_formFrame",FLAGS)!.GetValue(frmMyDictations)!;
					formFrame.Opacity=_opacity;
					listForms.Add(formFrame);
					listHandles.Add(formFrame.Handle);
					visitBars.Show(Indicator(patientName),_arrayRecording);
					for(int i=0;i<30;i++) {
						FrmODBase.DoEvents();
						Thread.Sleep(20);
					}
					Save("wpf-window");
					CloseAll();
				}
				//The states of the bar.
				foreach((string name,VisitIndicator visitIndicator,VisitBarButton[] arrayButtons) in new[] {
					("state-1-did-everyone-agree",Indicator(patientName,notice:VisitTexts.AskEveryone),new[] { VisitBarButton.Stop,VisitBarButton.Answer }),
					("state-2-recording",Indicator(patientName),_arrayRecording),
					("state-3-paused",Indicator(patientName,true,VisitTexts.Paused),new[] { VisitBarButton.Stop,VisitBarButton.Resume }),
					("state-4-line-to-say",Indicator(patientName,notice:VisitTexts.SayLine+"We're recording again."),_arrayRecording),
					("state-5-other-patient",Indicator(patientName,notice:VisitTexts.AskOtherPatient),new[] { VisitBarButton.Stop,VisitBarButton.KeepRecording }),
					("state-6-limit-near",Indicator(patientName,notice:VisitTexts.GetLimitNear(60,new TimeSpan(0,4,12))),_arrayRecording),
					("state-7-another-window-without-its-bar",Indicator(patientName,true,VisitTexts.GetNotShown("Example Window")),new[] { VisitBarButton.Stop }),
					("state-8-long-name",Indicator("Alexandria \"Alexandra\" Example-Sampleton-Placeholder III",notice:VisitTexts.NoSound),_arrayRecording),
					("state-9-recorded-by-another-copy",VisitIndicator.Elsewhere,Array.Empty<VisitBarButton>()) })
				{
					Form form=Open(new HostFormOD(new Size(1000,300)) { Text="Edit Procedure - "+patientName },new Rectangle(area.Left+60,area.Top+80,0,0));
					visitBars.Show(visitIndicator,arrayButtons);
					Save(name,new Rectangle(form.Left-8,form.Top-S(44,scale),form.Width+16,S(100,scale)));
					CloseAll();
				}
				//Narrower than the bar's text and buttons.
				Open(new CodeBase.MsgBoxCopyPaste("Saved.") { Text="Message" },new Rectangle(area.Left+S(100,scale),area.Top+S(100,scale),S(260,scale),S(160,scale)));
				visitBars.Show(Indicator(patientName),_arrayRecording);
				Save("narrow-window");
				CloseAll();
				//It fills the screen and has a smallest size: in its title bar.
				Form formFull=Open(new HostFormOD(new Size(900,600)) { Text="A window as high as the screen" },Rectangle.Empty);
				formFull.Bounds=new Rectangle(area.Left+40,area.Top,S(980,scale),area.Height);
				formFull.MinimumSize=formFull.Size;
				DocScreenshots.Settle();
				visitBars.Show(Indicator(patientName),_arrayRecording);
				visitBars.Show(Indicator(patientName),_arrayRecording);
				Save("window-as-high-as-the-screen",new Rectangle(area.Left,area.Top,S(1100,scale),S(220,scale)));
				CloseAll();
				//Every window minimised: on the screen itself.
				Form formMinimized=Open(new HostFormOD(new Size(600,400)) { Text="Minimised" },Rectangle.Empty);
				visitBars.Show(Indicator(patientName),_arrayRecording);
				formMinimized.WindowState=FormWindowState.Minimized;
				DocScreenshots.Settle();
				visitBars.Look();
				Thread.Sleep(600);
				visitBars.Look();
				Assert.IsNotNull(visitBars.BarOnScreen);
				Save("every-window-minimised",new Rectangle(area.Left,area.Top,area.Width,S(160,scale)));
				CloseAll();
			}
			finally {
				CloseAll();
				visitBars.Dispose();
				VisitBars.FuncIsWindowForTests=null;
				VisitBars.ScaleForTests=0;
				VisitBar.OpacityForTests=255;
			}
		}

		private static int S(int value,float scale) {
			return (int)Math.Round(value*scale);
		}

		///<summary>As Windows would on a screen of this scale.</summary>
		private static void ScaleTo(Form form,float scale) {
			if(scale==1f) {
				return;
			}
			if(form is FormODBase formODBase) {
				LayoutManagerForms layoutManager=formODBase.GetLayoutManager();
				layoutManager.SetScaleMS(scale);
				int widthBorder=(int)Math.Round(8+(5*(layoutManager.GetScaleMS()-1)),MidpointRounding.AwayFromZero);
				form.Size=new Size(layoutManager.Scale(layoutManager.SizeClientOriginal.Width)+widthBorder*2,
					layoutManager.Scale(layoutManager.SizeClientOriginal.Height)+widthBorder+layoutManager.GetHeightTitleBar());
				layoutManager.LayoutFormBoundsAndFonts(formODBase);
			}
		}

		///<summary>The main window's place: the Chart of the patient in a frame of the program's own.</summary>
		private sealed class MainStage:FormODBase {
			public MainStage(long patNum) {
				Text="Open PMS - Dental";
				ClientSize=new Size(1424,846);
				ControlChart controlChart=new ControlChart { Name="controlChart",Bounds=new Rectangle(0,0,1424,846),
					Anchor=AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right };
				Controls.Add(controlChart);
				InitializeLayoutManager();
				Shown+=(sender,e) => {
					controlChart.Pd=new PatientData();
					FB2aScreenshots.SetMainWindowStandIn();
					controlChart.InitializeOnStartup();
					controlChart.ModuleSelected(patNum);
				};
			}
		}

		///<summary>The windows and their bars as Windows prints each, put where they stand, in the order they were opened. rectangleCrop empty: around them.</summary>
		private static Bitmap Compose(VisitBars visitBars,List<Form> listForms,Rectangle rectangleCrop) {
			List<(Bitmap bitmap,Rectangle rectangle)> listParts=new List<(Bitmap,Rectangle)>();
			foreach(Form form in listForms.Where(x => x.WindowState!=FormWindowState.Minimized)) {
				listParts.Add(Print(form.Handle));
				VisitBar? visitBar=visitBars.Find(form.Handle);
				if(visitBar!=null) {
					listParts.Add(Print(visitBar.Handle));
				}
			}
			if(visitBars.BarOnScreen!=null) {
				listParts.Add(Print(visitBars.BarOnScreen.Handle));
			}
			if(rectangleCrop.IsEmpty) {
				rectangleCrop=listParts.Select(x => x.rectangle).Aggregate(Rectangle.Union);
				rectangleCrop.Inflate(12,12);
			}
			Bitmap bitmapAll=new Bitmap(rectangleCrop.Width,rectangleCrop.Height,PixelFormat.Format24bppRgb);
			using Graphics g=Graphics.FromImage(bitmapAll);
			g.Clear(UiTheme.SubtlePressed);
			foreach((Bitmap bitmap,Rectangle rectangle) in listParts) {
				g.DrawImage(bitmap,rectangle.X-rectangleCrop.X,rectangle.Y-rectangleCrop.Y,rectangle.Width,rectangle.Height);
				bitmap.Dispose();
			}
			return bitmapAll;
		}

		private static (Bitmap bitmap,Rectangle rectangle) Print(IntPtr handle) {
			NativeMethods.GetWindowRect(handle,out NativeMethods.RECT rect);
			Rectangle rectangle=Rectangle.FromLTRB(rect.Left,rect.Top,rect.Right,rect.Bottom);
			using Bitmap bitmap=new Bitmap(rectangle.Width,rectangle.Height,PixelFormat.Format32bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				IntPtr hdc=g.GetHdc();
				try {
					NativeMethods.PrintWindow(handle,hdc,2);//PW_RENDERFULLCONTENT
				}
				finally {
					g.ReleaseHdc(hdc);
				}
			}
			Rectangle rectangleSeen=rectangle;
			if(NativeMethods.DwmGetWindowAttribute(handle,9,out NativeMethods.RECT rectSeen,Marshal.SizeOf<NativeMethods.RECT>())==0) {
				rectangleSeen=Rectangle.Intersect(rectangle,Rectangle.FromLTRB(rectSeen.Left,rectSeen.Top,rectSeen.Right,rectSeen.Bottom));
			}
			return (bitmap.Clone(new Rectangle(rectangleSeen.X-rectangle.X,rectangleSeen.Y-rectangle.Y,rectangleSeen.Width,rectangleSeen.Height),PixelFormat.Format24bppRgb),rectangleSeen);
		}

		private static class NativeMethods {
			[StructLayout(LayoutKind.Sequential)]
			internal struct RECT {
				internal int Left;
				internal int Top;
				internal int Right;
				internal int Bottom;
			}

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool GetWindowRect(IntPtr hWnd,out RECT lpRect);

			[DllImport("user32.dll")]
			[return: MarshalAs(UnmanagedType.Bool)]
			internal static extern bool PrintWindow(IntPtr hWnd,IntPtr hdcBlt,uint nFlags);

			[DllImport("dwmapi.dll")]
			internal static extern int DwmGetWindowAttribute(IntPtr hwnd,int dwAttribute,out RECT pvAttribute,int cbAttribute);
		}
		#endregion The red bar
	}
}
