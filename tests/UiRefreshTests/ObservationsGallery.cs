// The gallery of SCRIBE-2b (docs/port-notes/SCRIBE-2b.md): the Chart before and after, the Dictation tab in every state with what waits drawn on the tooth chart, the pickers
// and the question asked when the patient is left, at 100% and 150% and at the Chart's smallest size, on DocScreenshots' fictional practice in a scratch database. The words
// are the test's; no microphone and no API. The tooth chart is drawn as it is on screen: in a window off the screen, since it draws nothing in a window never shown.
// Setup > Chart > Dictation, Words is drawn by tests/OpenPmsApiTests/DictationSetupGallery.cs. Opt-in: OPMS_OBSERVATIONS_GALLERY names the folder. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class ObservationsGallery {
		public const string VARIABLE_FOLDER="OPMS_OBSERVATIONS_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly Size _sizeSmall=new Size(1024,700);

		private static readonly string[] _arrayExam={ "missing one, sixteen, seventeen and thirty-two","existing crown on fourteen, done here","MO amalgam on three",
			"root canal and crown on thirty","watch nineteen occlusal" };

		private static readonly (string Name,Action<ObservationStage> Prepare)[] _arrayStates={
			("tab-empty",x => { }),
			("tab-first-words",x => x.Start()),
			("tab-listening",x => {
				x.Start();
				x.Say(_arrayExam);
			}),
			("tab-to-check",x => {
				x.Start();
				x.Say("missing one and sixteen","crown on fourteen","veneer on eight","amalgam on five","implant at nineteen","three MO caries, plan composite","and the other one there",
					"PFM bridge from twenty eight to thirty");
				x.Select("19");
			}),
			("tab-also-missing",x => {
				x.Start();
				x.Say("crown on fourteen","implant at nineteen");
				x.Select("19");
				x.Choose("Also mark #19 missing");
			}),
			("tab-bridge-material",x => {
				x.Start();
				x.Say("bridge from three to five with pontic on four","crown on fourteen");
				x.Select("3");
			}),
			("tab-code-picked",x => {
				x.Start();
				x.Say("crown on fourteen","veneer on eight");
				x.Select("8");
				x.Tab.LineSelectedNow!.SetCode(ProcedureCodes.GetCodeNum("D2962"));
				x.Tab.SelectLine("");
				x.Select("8");
				Invoke(x.Chart,"Observations_Show");
			}),
			("tab-waiting-for-more",x => {
				x.Start();
				x.Say("crown on fourteen","existing crown on");
			}),
			("tab-not-understood",x => {
				x.Start();
				x.Say("crown on fourteen","not really sure about that one");
			}),
			("tab-taken-back",x => {
				x.Start();
				x.Say("crown on fourteen","crown on fifteen","undo");
			}),
			("tab-corrected-after-adding",x => {
				x.Start();
				x.Say("crown on fourteen");
				typeof(ObservationItems).GetMethod("SetSaved",FLAGS)!.Invoke(x.Session.Exam!.Items,new object[] { x.Session.Exam.Items.ListItems[0] });//as Add to Chart leaves the list
				x.Say("crown on five","undo","undo");
			}),
			("tab-paused",x => {
				x.Start();
				x.Say("crown on fourteen");
				x.Click("butPause");
			}),
			("tab-slow",x => {
				x.Start();
				x.Say("crown on fourteen");
				x.Stage.SpeakAndWait("MO amalgam on three",x.Session,4);
			}),
			("tab-computer-off",x => {
				x.Start();
				x.Say("crown on fourteen","MO amalgam on three");
				x.Stage.Speak("(offline)");
				x.Pump(() => !x.Session.IsOn);
			}),
			("tab-stopped-to-check",x => {
				x.Start();
				x.Say(_arrayExam);
				x.Say("implant at nineteen");
				x.Stop();
			}),
			("tab-adding-failed",x => {
				x.Start();
				x.Say("crown on fourteen","MO amalgam on three");
				x.Stop();
				DictatedExam dictatedExam=x.Session.Exam!;
				typeof(ObservationItems).GetMethod("SetSaveError",FLAGS)!.Invoke(dictatedExam.Items,new object[] { 1,"It could not be saved. Try again." });
				Invoke(x.Chart,"Observations_Show");
			}),
		};

		private static void Invoke(ControlChart controlChart,string name) {
			typeof(ControlChart).GetMethod(name,FLAGS)!.Invoke(controlChart,null);
		}

		[TestMethod]
		public void Gallery_Observations_At100And150() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the pictures.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			//The tooth chart is drawn by WPF, which draws nothing in a session without a display unless it is told to.
			AppContext.SetSwitch("Switch.System.Windows.Media.ShouldRenderEvenWhenNoDisplayDevicesAreAvailable",true);
			System.Windows.Media.RenderOptions.ProcessRenderMode=System.Windows.Interop.RenderMode.SoftwareOnly;//as the program does
			string only=Environment.GetEnvironmentVariable(VARIABLE_FOLDER+"_ONLY")??"";
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			List<string> listProblems=new List<string>();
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
					long patNum=docSampleData.PatNumSelected;
					FormOpenDental.PatNumCur=patNum;
					SetCodes();
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix=scale==1f ? "-100" : "-150";
							Save("chart-before"+suffix,() => Draw(patNum,scale,null,null,DocScreenshots.SizeMain));
							Save("chart-after"+suffix,() => Draw(patNum,scale,x => { },null,DocScreenshots.SizeMain,isTabOpen:false));
							foreach((string name,Action<ObservationStage> prepare) in _arrayStates) {
								Save(name+suffix,() => Draw(patNum,scale,prepare,x => listProblems.AddRange(GetProblems(x,name+suffix)),DocScreenshots.SizeMain));
							}
							foreach(string name in new[] { "tab-listening","tab-to-check" }) {
								Save("small-"+name+suffix,() => Draw(patNum,scale,_arrayStates.First(x => x.Name==name).Prepare,x => listProblems.AddRange(GetProblems(x,"small-"+name+suffix)),
									_sizeSmall));
							}
							Save("pick-tooth"+suffix,() => FB3Gallery.DrawDialogAt(new FormToothPicker("14",null,ToothNumberingNomenclature.Universal,isOneTooth:true),scale));
							Save("pick-surfaces"+suffix,() => FB3Gallery.DrawDialogAt(new FormSurfacePicker("MO","3",ToothNumberingNomenclature.Universal),scale));
							Save("leave-question"+suffix,() => FB3Gallery.DrawDialogAt(new FormDictationLeave(ObservationTexts.GetLeaveQuestion("Alex Example",7,5,isAnythingLost:true),
								"Stay with This Patient",canAdd:true),scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
						FB2aScreenshots.ClearMainWindowStandIn();
					}
				},TimeSpan.FromMinutes(40));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				CultureInfo.DefaultThreadCurrentCulture=cultureInfoDefaultBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual(0,listFailed.Count,string.Join("; ",listFailed));
			Assert.AreEqual("",string.Join("\n",listProblems));

			void Save(string name,Func<Bitmap> funcDraw) {
				if(only=="" || only.Split(',').Contains(name)) {
					FB3Gallery.Save(folder,name,listSaved,listFailed,funcDraw);
				}
			}
		}

		///<summary>What the exam's words are charted with: the practice's codes described in plain words of this test's own, and its choices for the words.</summary>
		private static void SetCodes() {
			foreach((string procCode,string description,TreatmentArea treatmentArea,ToothPaintingType paintType) in new[] {
				("D2140","Filling, silver, one surface",TreatmentArea.Surf,ToothPaintingType.FillingDark),("D2150","Filling, silver, two surfaces",TreatmentArea.Surf,ToothPaintingType.FillingDark),
				("D2160","Filling, silver, three surfaces",TreatmentArea.Surf,ToothPaintingType.FillingDark),("D2740","Crown, ceramic",TreatmentArea.Tooth,ToothPaintingType.CrownLight),
				("D2750","Crown, porcelain on gold",TreatmentArea.Tooth,ToothPaintingType.CrownDark),("D2962","Veneer, made by the lab",TreatmentArea.Tooth,ToothPaintingType.Veneer),
				("D3330","Root canal, molar",TreatmentArea.Tooth,ToothPaintingType.RCT),("D6010","Implant",TreatmentArea.Tooth,ToothPaintingType.Implant),
				("D6240","Pontic, porcelain on gold",TreatmentArea.Tooth,ToothPaintingType.BridgeDark),("D6750","Bridge crown, porcelain on gold",TreatmentArea.Tooth,ToothPaintingType.CrownDark) })
			{
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(procCode);
				Assert.AreNotEqual(0L,procedureCode.CodeNum,procCode);
				procedureCode.Descript=description;
				procedureCode.TreatArea=treatmentArea;
				procedureCode.PaintType=paintType;
				procedureCode.ProcCat=ProcedureCodes.GetProcCode("D2391").ProcCat;//some are in a hidden category of the new database
				ProcedureCodes.Update(procedureCode);
			}
			Cache.Refresh(InvalidType.ProcCodes);
			WorkCodeChoices.Save(WorkCodeChoices.Parse("Amalgam|1|||=D2140;Amalgam|2|||=D2150;Amalgam|3|||=D2160;Crown||||=D2740;RootCanal||Molar||=D3330;Implant||||=D6010;PonticPfm||||=D6240;"
				+"BridgeRetainerPfm||||=D6750",out _));
		}

		///<summary>The Chart with the tab as prepare left it (null: a practice without dictation), and the tooth chart as it is on the screen.</summary>
		internal static Bitmap Draw(long patNum,float scale,Action<ObservationStage>? prepare,Action<ObservationStage>? check,Size sizeMain,bool isTabOpen=true,Action<ControlChart>? actionBeforeCapture=null) {
			Rectangle rectangleTeeth=Rectangle.Empty;
			Bitmap? bitmapTeeth=null;
			ObservationStage? observationStage=null;
			Bitmap bitmap=DocScreenshots.DrawModule(EnumModuleType.Chart,new ControlChart(),control => {
				ControlChart controlChart=(ControlChart)control;
				controlChart.Pd=new PatientData();
				FB2aScreenshots.SetMainWindowStandIn();
				controlChart.InitializeOnStartup();
				OpenPmsDental.UI.GridOld gridProg=FB3Gallery.GetGridProg(controlChart);
				EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged")!;
				eventInfoPage.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType!,
					typeof(FB2aScreenshots).GetMethod(nameof(FB2aScreenshots.OnPageChanged),BindingFlags.Static|BindingFlags.NonPublic)!));
				dynamic toothChartWrapper=typeof(ControlChart).GetField("toothChartWrapper",FLAGS)!.GetValue(controlChart)!;
				if(!Draws3D()) {
					toothChartWrapper.DrawMode=OpenPmsDentalBusiness.DrawingMode.Simple2D;
				}
				if(prepare!=null) {
					observationStage=new ObservationStage(controlChart);
				}
				controlChart.ModuleSelected(patNum);
				if(observationStage!=null && isTabOpen) {
					observationStage.Open();
				}
			},scale,control => {
				ControlChart controlChart=(ControlChart)control;
				if(observationStage!=null) {
					prepare!(observationStage);
					observationStage.Tab.ShowLevel(0.35f);
					DocScreenshots.Settle();
					check?.Invoke(observationStage);
				}
				if(actionBeforeCapture!=null) {
					actionBeforeCapture(controlChart);
					DocScreenshots.Settle();
				}
				Control toothChartWrapper=(Control)typeof(ControlChart).GetField("toothChartWrapper",FLAGS)!.GetValue(controlChart)!;
				rectangleTeeth=DesignSheetWindows.GetBoundsIn(toothChartWrapper,controlChart.Parent);
				bitmapTeeth=Draws3D() ? DrawTeeth(toothChartWrapper) : null;
			},sizeMain,isShown:true);
			observationStage?.Dispose();
			if(bitmapTeeth!=null) {
				using(bitmapTeeth)
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.DrawImage(bitmapTeeth,rectangleTeeth);
				}
			}
			return bitmap;
		}

		///<summary>Whether WPF draws in three dimensions here. In a session without a display it does not, whatever it is told: the pictures then show the program's own simple
		///tooth chart (Setup > Computers), which every computer without 3D shows.</summary>
		private static bool Draws3D() {
			System.Windows.Media.Media3D.MeshGeometry3D meshGeometry3D=new System.Windows.Media.Media3D.MeshGeometry3D {
				Positions=System.Windows.Media.Media3D.Point3DCollection.Parse("-9,-9,0 9,-9,0 0,9,0"),TriangleIndices=System.Windows.Media.Int32Collection.Parse("0 1 2") };
			System.Windows.Controls.Viewport3D viewport3D=new System.Windows.Controls.Viewport3D { Width=16,Height=16,
				Camera=new System.Windows.Media.Media3D.OrthographicCamera(new System.Windows.Media.Media3D.Point3D(0,0,5),new System.Windows.Media.Media3D.Vector3D(0,0,-1),
					new System.Windows.Media.Media3D.Vector3D(0,1,0),4) };
			viewport3D.Children.Add(new System.Windows.Media.Media3D.ModelVisual3D { Content=new System.Windows.Media.Media3D.GeometryModel3D(meshGeometry3D,
				new System.Windows.Media.Media3D.EmissiveMaterial(System.Windows.Media.Brushes.Red)) });
			viewport3D.Measure(new System.Windows.Size(16,16));
			viewport3D.Arrange(new System.Windows.Rect(0,0,16,16));
			System.Windows.Media.Imaging.RenderTargetBitmap renderTargetBitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(16,16,96,96,System.Windows.Media.PixelFormats.Pbgra32);
			renderTargetBitmap.Render(viewport3D);
			byte[] arrayPixels=new byte[16*16*4];
			renderTargetBitmap.CopyPixels(arrayPixels,16*4,0);
			return arrayPixels.Any(x => x!=0);
		}

		///<summary>The picture the tooth chart shows on the screen, made in a window far off it.</summary>
		private static Bitmap DrawTeeth(Control toothChartWrapper) {
			dynamic imageHost=((dynamic)toothChartWrapper).ImageHostWpf;//SparksToothChart is not one of this project's references
			Control controlParent=toothChartWrapper.Parent!;
			Rectangle rectangle=toothChartWrapper.Bounds;
			using Form formShown=ProgressRingTests.ShowWindowOffScreen();
			formShown.Size=new Size(rectangle.Width+10,rectangle.Height+10);
			toothChartWrapper.Parent=formShown;
			toothChartWrapper.Bounds=new Rectangle(0,0,rectangle.Width,rectangle.Height);
			try {
				Stopwatch stopwatch=Stopwatch.StartNew();
				toothChartWrapper.Invalidate();
				Application.DoEvents();
				int countBefore=imageHost.CountImagesReceived;
				toothChartWrapper.Invalidate();
				while((imageHost.CountImagesReceived==countBefore || imageHost.IsRenderInFlight) && stopwatch.Elapsed<TimeSpan.FromSeconds(30)) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
				return imageHost.GetBitmapShown();
			}
			finally {
				toothChartWrapper.Parent=controlParent;
				toothChartWrapper.Bounds=rectangle;
			}
		}

		///<summary>What of the tab is cut, covered, or outside it.</summary>
		internal static IEnumerable<string> GetProblems(ObservationStage observationStage,string name) {
			ChartDictationControl tab=observationStage.Tab;
			foreach(PerioVoiceText perioVoiceText in tab.BandTexts.Where(x => x.IsCut || x.SizeFont<9)) {
				yield return name+": the band's text is cut or too small: "+perioVoiceText.Text+" ("+perioVoiceText.SizeFont+")";
			}
			List<Control> listControls=tab.Controls.Cast<Control>().Where(x => GetIsShown(x) && x.Name!="labelEmpty").ToList();
			foreach(Control control in listControls) {
				if(!tab.ClientRectangle.Contains(control.Bounds)) {
					yield return name+": outside the tab: "+control.Name+" "+control.Bounds+" of "+tab.ClientRectangle;
				}
				foreach(Control controlOther in listControls.Where(x => x!=control && string.CompareOrdinal(x.Name,control.Name)>0 && x.Bounds.IntersectsWith(control.Bounds))) {
					yield return name+": "+control.Name+" "+control.Bounds+" is over "+controlOther.Name+" "+controlOther.Bounds;
				}
			}
		}

		///<summary>Whether a control would be shown, in a window that is not.</summary>
		private static bool GetIsShown(Control control) {
			return (bool)typeof(Control).GetMethod("GetState",FLAGS)!.Invoke(control,new[] { Enum.ToObject(typeof(Control).GetMethod("GetState",FLAGS)!.GetParameters()[0].ParameterType,2) })!;
		}
	}
}
