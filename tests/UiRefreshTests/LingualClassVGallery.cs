// Gallery G-LINGUAL-V, the surface buttons (docs/specs/lingual-class-v.md; package LINGUAL-V; owner, 2026-12-22): the Chart's Enter Treatment
// surface buttons and Edit Procedure's surface panel, with V labelled B5 and the new L5 beside L. The windows are built as the other galleries
// build them (WindowBuilder: the designer's controls, no database). States: b5 (the facial Class V chosen) and l5 (the lingual Class V chosen).
// The before pictures were drawn from the program before this package, with L chosen. Second, on DocScreenshots' fictional practice in a scratch
// database (DocScreenshotDb), the Chart and Edit Procedure of a patient with planned fillings: a lingual Class V on #19 (L5), facial Class Vs on
// #30 (B5) and #8 (F5); these are also the how-to guide's pictures. Opt-in: OPMS_LINGUAL_V_GALLERY names the folder. Files
// lcv-<chart|procedit>-<b5|l5>-<100|150>.png and lcv-module-chart-<100|150>.png, lcv-module-procedit-<100|150>.png. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;
using UiRefreshTests.TextFit;

namespace UiRefreshTests {
	[TestClass]
	public class LingualClassVGallery {
		public const string VARIABLE_FOLDER="OPMS_LINGUAL_V_GALLERY";

		///<summary>Picture, window, the surface text box, and the controls cropped.</summary>
		private static readonly (string Picture,string Window,string TextBox,string[] ArrayCrop)[] _arrayPictures={
			("chart","OpenPmsDental.ControlChart","textSurf",new[] { "textSurf","butBF","butV","butM","butOI","butD","butL","butL5" }),
			("procedit","OpenPmsDental.FormProcEdit","textSurfaces",new[] { "labelSurfaces","textSurfaces","panelSurfaces" }),
		};

		[TestMethod]
		public void Gallery_LingualClassV_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for gallery G-LINGUAL-V.");
			}
			Directory.CreateDirectory(folder);
			int countPictures=0;
			List<string> listFailed=new List<string>();
			StaRunner.Run(() => {
				NoDatabaseGuard.Install();
				DesignSheetWindows.IsPrintingWithoutChildren=true;
				List<ScanType> listScanTypes=WindowBuilder.GetScanTypes();
				foreach(var picture in _arrayPictures) {
					ScanType scanType=listScanTypes.FirstOrDefault(x => x.WindowKey==picture.Window);
					if(scanType==null) {
						listFailed.Add(picture.Window+": not a scanned type");
						continue;
					}
					foreach(string state in new[] { "b5","l5" }) {
						foreach(float scale in new float[] { 1f,1.5f }) {
							FitGallery.SetGalleryFont("program");
							try {
								using(BuiltWindow builtWindow=WindowBuilder.Build(scanType)) {
									Control rootBuilt=builtWindow.Root;
									foreach(string name in picture.ArrayCrop) {//Edit Procedure shows its surfaces only for a surface procedure, as a filling is
										Control control=FindByName(rootBuilt,name);
										if(control!=null) {
											control.Visible=true;
										}
									}
									Control butPressed=FindByName(rootBuilt,state=="b5" ? "butV" : "butL5");
									SetChosen(butPressed);
									if(scale!=1f) {
										builtWindow.LayOutAt(scale);
									}
									FitGallery.SettleAfterHandles(builtWindow);
									Control root=builtWindow.Root;
									if(root is FormODBase formODBase && formODBase.PanelClient!=null) {
										root=formODBase.PanelClient;
									}
									if(scale!=1f) {
										GridStyleGallery.ScaleFontsAsWindowsDoes(root,scale);
									}
									FitGallery.HideDatePickerCalendars(root);
									Control textBox=FindByName(root,picture.TextBox);
									if(textBox!=null) {
										textBox.Text=state=="b5" ? "B5" : "L5";
									}
									Rectangle rectangleCrop=Rectangle.Empty;
									foreach(string name in picture.ArrayCrop) {
										Control control=FindByName(root,name);
										if(control==null) {
											continue;
										}
										Rectangle rectangle=DesignSheetWindows.GetBoundsIn(control,root);
										rectangleCrop=rectangleCrop.IsEmpty ? rectangle : Rectangle.Union(rectangleCrop,rectangle);
									}
									rectangleCrop.Inflate((int)(24*scale),(int)(16*scale));
									using(Bitmap bitmap=DesignSheetWindows.Capture(root,rectangleCrop)) {
										bitmap.Save(Path.Combine(folder,"lcv-"+picture.Picture+"-"+state+"-"+(int)Math.Round(scale*100)+".png"),ImageFormat.Png);
										countPictures++;
									}
								}
							}
							catch(Exception exception) {
								listFailed.Add(picture.Picture+" "+state+" at "+scale+": "+TierOneScan.Describe(exception));
							}
							finally {
								UiTheme.SetFontForTest(null);
								DefaultFontOverride.Set(TextFitFontOption.Today,1f);
							}
						}
					}
				}
			});
			DesignSheetWindows.IsPrintingWithoutChildren=false;
			Assert.AreEqual(8,countPictures,"Pictures not made: "+string.Join("; ",listFailed));
		}

		[TestMethod]
		public void Gallery_LingualClassV_ChartAndEditProcedure_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for gallery G-LINGUAL-V.");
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
					Patient patient=Patients.GetPat(patNum);
					Procedure procedureLingual=InsertFillings(patient);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							FB3Gallery.Save(folder,"lcv-module-chart"+suffix,listSaved,listFailed,() => FB3Gallery.DrawChart(patNum,scale,controlChart => { }));
							Family family=Patients.GetFamily(patNum);
							FB3Gallery.Save(folder,"lcv-module-procedit"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcEdit(Procedures.GetOneProc(procedureLingual.ProcNum,true),patient.Copy(),family),scale));
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(10));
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
			File.WriteAllLines(Path.Combine(folder,"lcv-gallery-failed.txt"),listFailed);
			Assert.AreEqual(4,listSaved.Count,"Pictures not made: "+string.Join("; ",listFailed));
		}

		///<summary>Planned fillings for today: D2391 on #19 with its lingual surface a Class V (L5), D2330 on #8 and D2391 on #30 with the facial
		///Class V (F5 and B5). The sample practice has no description for D2330: it is given one. Returns the #19 filling.</summary>
		private static Procedure InsertFillings(Patient patient) {
			ProcedureCode procedureCodeAnterior=ProcedureCodes.GetProcCode("D2330");
			procedureCodeAnterior.Descript="Filling, white, one surface, front";
			procedureCodeAnterior.AbbrDesc="CompA1";
			ProcedureCodes.Update(procedureCodeAnterior);
			ProcedureCodes.RefreshCache();
			Procedure procedureLingual=null;
			foreach((string code,string tooth,string surf,bool isLingualClassV,double fee) in new[] {
				("D2391","19","L",true,168.0),("D2391","30","V",false,168.0),("D2330","8","V",false,142.0) })
			{
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(code),ProcStatus=ProcStat.TP,ToothNum=tooth,
					Surf=surf,ProvNum=patient.PriProv,ProcDate=DateTime.Today,DateTP=DateTime.Today,ProcFee=fee,ClinicNum=patient.ClinicNum,
					UserNum=Security.CurUser.UserNum };
				Procedures.Insert(procedure);
				if(isLingualClassV) {
					ProcLingualClassVs.Set(procedure.ProcNum,true);
					procedureLingual=procedure;
				}
			}
			return procedureLingual;
		}

		///<summary>The button drawn as a chosen surface: IsChosen where the build has it (SURF-CHOSEN), else white as the code set it before, so the
		///same file draws SURF-CHOSEN's before pictures.</summary>
		private static void SetChosen(Control control) {
			System.Reflection.PropertyInfo propertyInfo=control.GetType().GetProperty("IsChosen");
			if(propertyInfo!=null) {
				propertyInfo.SetValue(control,true);
				return;
			}
			control.BackColor=Color.White;
		}

		private static Control FindByName(Control root,string name) {
			if(root.Name==name) {
				return root;
			}
			foreach(Control child in root.Controls) {
				Control found=FindByName(child,name);
				if(found!=null) {
					return found;
				}
			}
			return null;
		}
	}
}
