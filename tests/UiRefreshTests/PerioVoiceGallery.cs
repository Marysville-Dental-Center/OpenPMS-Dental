// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): the Perio Chart with voice charting, before (no dictation at the
// practice, which is the window as it was) and after, in every state, at 100% full screen and at 150% in the smallest window (a 1920 x 1080 screen at 150% has
// no more room), and two states the other way round. The window is the program's own on a scratch database with a fictional patient; the phrases are texts
// given in place of the transcription computer's, read and entered by the program's own code. Opt-in: OPMS_PERIO_VOICE_GALLERY names the folder. Nothing is
// shown, no microphone opened. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class PerioVoiceGallery {
		public const string VARIABLE_FOLDER="OPMS_PERIO_VOICE_GALLERY";
		private static readonly DateTime _dateToday=new DateTime(2026,12,21);

		private static readonly (string name,Action<PerioVoiceStage,FormPerio> action)[] _arrayStates={
			("01-off",(stage,form) => { }),
			("02-listening",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3","bleeding","4 3 4");
			}),
			("03-row-recession",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 19 lingual 5 4 5","recession","2 2 1");
			}),
			("04-not-caught",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3","(lost)");
			}),
			("05-not-entered",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2","3 2 3");
				stage.Say(form,"skipped teeth are right");
				stage.Say(form,"4 3 4");
			}),
			("06-one-place-left",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2","3 2 3");
			}),
			("07-check-places",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2","tooth 18 facial 4 3 4");
			}),
			("08-maybe-tooth",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 5 facial","2 1 4");
			}),
			("09-over-nine",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 30 lingual 4 11 5");
			}),
			("10-slow",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3");
				stage.SayAndWait(form,"4 3 4",4);
			}),
			("11-paused",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3");
				PerioVoiceStage.Press(form,"butVoicePause");
			}),
			("12-repeating",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3","repeat");
			}),
			("13-transcription-off",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3","(offline)");
				stage.Pump(() => !PerioVoiceStage.GetSession(form).IsOn);
			}),
			("14-this-computer",(stage,form) => {
				//Windows' own speech recognition needs a microphone: the window as it is while it listens
				typeof(FormPerio).GetField("_isVoiceOfThisComputer",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(form,true);
				PerioVoiceStage.GetSession(form).Dismiss();
				((Control)typeof(FormPerio).GetField("labelListening",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(form)!).Visible=true;
			}),
			("15-exam-of-another-day",(stage,form) => {
				form.FuncToday=() => _dateToday.AddDays(1);
				stage.Start(form);
			}),
			("16-no-sound",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3");
				stage.PassTime(form,6);
			}),
			("17-worn-button-added-the-exam",(stage,form) => {
				form.FuncToday=() => _dateToday.AddDays(1);
				stage.StartWorn(form);
				DeleteExam(form);
			}),
			("18-ging-marg-plus",(stage,form) => {
				PressGingMargPlus(form);
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3","recession 2 2 1");
			}),
			("19-option-changed",(stage,form) => {
				stage.Start(form);
				stage.Say(form,"tooth 14 facial 3 2 3");
				PressGingMargPlus(form);
			}),
		};

		private static void PressGingMargPlus(FormPerio formPerio) {
			OpenPmsDental.UI.CheckBox checkGingMarg=(OpenPmsDental.UI.CheckBox)typeof(FormPerio).GetField("checkGingMarg",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPerio)!;
			checkGingMarg.Checked=true;
			typeof(FormPerio).GetMethod("checkGingMarg_CheckedChanged",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPerio,new object?[] { null,EventArgs.Empty });
		}

		///<summary>The next picture is of the exams as they were.</summary>
		private static void DeleteExam(FormPerio formPerio) {
			PerioExam perioExam=PerioExams.Refresh(formPerio.PatNum).Last();
			Assert.AreEqual(_dateToday.AddDays(1),perioExam.ExamDate.Date);
			PerioExams.Delete(perioExam);
		}

		[TestMethod]
		public void Gallery_PerioChart_ByVoice() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder!);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					Patient patient=InsertPatient(DocSampleData.Insert().PatNumSelected);
					FormOpenDental.PatNumCur=patient.PatNum;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						Size sizeFull100=new Size(1904,1006);//the inside of a window that fills a screen of 1920 x 1080
						Size sizeFull150=new Size(2856,1510);
						Draw(folder!,"before-100",listSaved,listFailed,patient,1f,sizeFull100,null);
						Draw(folder!,"before-smallest-100",listSaved,listFailed,patient,1f,Size.Empty,null);
						Draw(folder!,"before-smallest-150",listSaved,listFailed,patient,1.5f,Size.Empty,null);
						Draw(folder!,"before-150",listSaved,listFailed,patient,1.5f,sizeFull150,null);
						foreach((string name,Action<PerioVoiceStage,FormPerio> action) in _arrayStates) {
							Draw(folder!,"after-"+name+"-100",listSaved,listFailed,patient,1f,sizeFull100,action);
							Draw(folder!,"after-"+name+"-smallest-150",listSaved,listFailed,patient,1.5f,Size.Empty,action);
							if(name.StartsWith("02",StringComparison.Ordinal) || name.StartsWith("04",StringComparison.Ordinal)) {
								Draw(folder!,"after-"+name+"-smallest-100",listSaved,listFailed,patient,1f,Size.Empty,action);
								Draw(folder!,"after-"+name+"-150",listSaved,listFailed,patient,1.5f,sizeFull150,action);
							}
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(20));
			}
			finally {
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual("",string.Join("; ",listFailed));
			Assert.AreEqual(4+_arrayStates.Length*2+4,listSaved.Count);
		}

		///<summary>The owner's choice of 2027-01-01, "Soft blue-gray": the Perio Chart and the Graphical Perio Chart with the colors they had and with the new
		///ones, at 100% and 150%, and the new bands with readings just dictated. Opt-in: OPMS_PERIO_COLORS_GALLERY names the folder.</summary>
		[TestMethod]
		public void Gallery_PerioColors() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_PERIO_COLORS_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_PERIO_COLORS_GALLERY names the folder.");
			}
			string? skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder!);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string dbName=DocScreenshotDb.NewName();
			bool isUnitTestBefore=ODBuild.IsUnitTest;
			CultureInfo cultureInfo=new CultureInfo("en-US",false);
			Color[] arrayColors=(Color[])typeof(UiTheme).GetField("_arrayColorsLight",BindingFlags.Static|BindingFlags.NonPublic)!.GetValue(null)!;
			Color colorBand=arrayColors[(int)EnumUiColor.ChartBand];
			Color colorBackground=arrayColors[(int)EnumUiColor.ChartBackground];
			try {
				StaRunner.Run(() => {
					ODBuild.IsUnitTest=true;
					Thread.CurrentThread.CurrentCulture=cultureInfo;
					Thread.CurrentThread.CurrentUICulture=cultureInfo;
					DocScreenshotDb.Create(dbName);
					Patient patient=InsertPatient(DocSampleData.Insert().PatNumSelected);
					PerioExam perioExam=PerioExams.Refresh(patient.PatNum).Last();
					for(int tooth=2;tooth<=13;tooth++) {
						OpenPmsDentalBusiness.Crud.PerioMeasureCrud.Insert(new PerioMeasure { PerioExamNum=perioExam.PerioExamNum,SequenceType=PerioSequenceType.GingMargin,
							IntTooth=tooth,ToothValue=-1,MBvalue=tooth%3,Bvalue=1,DBvalue=tooth%2,MLvalue=1,Lvalue=tooth%2,DLvalue=1 });
					}
					FormOpenDental.PatNumCur=patient.PatNum;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach((float scale,string suffix,Size sizeFull) in new[] { (1f,"100",new Size(1904,1006)),(1.5f,"150",new Size(2856,1510)) }) {
							foreach(bool isBefore in new[] { true,false }) {
								arrayColors[(int)EnumUiColor.ChartBand]=isBefore ? Color.FromArgb(225,225,225) : colorBand;
								arrayColors[(int)EnumUiColor.ChartBackground]=isBefore ? Color.White : colorBackground;
								string when=isBefore ? "before" : "after";
								Draw(folder!,"perio-chart-"+when+"-"+suffix,listSaved,listFailed,patient,scale,sizeFull,null);
								FB3Gallery.Save(folder!,"graphical-perio-chart-"+when+"-"+suffix,listSaved,listFailed,
									() => FB3Gallery.DrawDialogAt(new FormPerioGraphical(perioExam,patient),scale,ShowChartPicture));
							}
							Draw(folder!,"perio-chart-dictated-"+suffix,listSaved,listFailed,patient,scale,sizeFull,(stage,form) => {
								stage.Start(form);
								stage.Say(form,"tooth 14 facial 3 2 3","recession 2 2 1");
							});
						}
					}
					finally {
						DesignSheetWindows.IsPrintingWithoutChildren=false;
					}
				},TimeSpan.FromMinutes(10));
			}
			finally {
				arrayColors[(int)EnumUiColor.ChartBand]=colorBand;
				arrayColors[(int)EnumUiColor.ChartBackground]=colorBackground;
				ODBuild.IsUnitTest=isUnitTestBefore;
				FormOpenDental.PatNumCur=0;
				DocScreenshotDb.Drop(dbName);
				DocScreenshotDb.RestoreNoDatabaseGuard();
			}
			Assert.AreEqual("",string.Join("; ",listFailed));
			Assert.AreEqual(10,listSaved.Count);
		}

		///<summary>A chart in a window that is never shown draws nothing by itself: the picture it would show lies over it.</summary>
		private static void ShowChartPicture(FormODBase formODBase) {
			Control toothChartWrapper=(Control)typeof(FormPerioGraphical).GetField("toothChartWrapper",BindingFlags.Instance|BindingFlags.NonPublic)!
				.GetValue(formODBase)!;
			PictureBox pictureBox=new PictureBox { Image=(Bitmap)toothChartWrapper.GetType().GetMethod("GetBitmap",Type.EmptyTypes)!.Invoke(toothChartWrapper,null)!,
				Bounds=toothChartWrapper.Bounds,SizeMode=PictureBoxSizeMode.StretchImage };
			pictureBox.Disposed+=(sender,e) => pictureBox.Image?.Dispose();
			toothChartWrapper.Parent!.Controls.Add(pictureBox);
			pictureBox.BringToFront();
			DocScreenshots.Settle();
		}

		///<summary>size: of the whole window; empty for the smallest it gets. action null: before, without a host.</summary>
		private static void Draw(string folder,string name,List<string> listSaved,List<string> listFailed,Patient patient,float scale,Size size,
			Action<PerioVoiceStage,FormPerio>? action)
		{
			using PerioVoiceStage? stage=action==null ? null : new PerioVoiceStage();
			FB3Gallery.Save(folder,name,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(new FormPerio(patient) {
				FuncDictationHost=() => stage?.Host,FuncToday=() => _dateToday },scale,formODBase =>
			{
				FormPerio formPerio=(FormPerio)formODBase;
				ScaleSectionLabels(formPerio,scale);
				if(size!=Size.Empty) {
					Control panelClient=formPerio.PanelClient;
					panelClient.Size=size;//as the frame does when the window is maximised, which one that is never shown cannot be
					formPerio.GetLayoutManager().LayoutControlBoundsAndFonts(panelClient);
					DocScreenshots.Settle();
				}
				if(stage!=null) {
					action!(stage,formPerio);
					stage.ShowLevel(formPerio);
				}

				DocScreenshots.Settle();
			}));
		}

		///<summary>The window notes where its F and L letters are when it loads, which on a 150% screen is at 150%; here the scale comes after.</summary>
		private static void ScaleSectionLabels(FormPerio formPerio,float scale) {
			List<int> listOffsets=(List<int>)typeof(FormPerio).GetField("_listSectionLabelOffsets",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPerio)!;
			for(int i=0;i<listOffsets.Count;i++) {
				listOffsets[i]=(int)Math.Round(listOffsets[i]*scale);
			}
			foreach(Control label in (Control[])typeof(FormPerio).GetField("_labelsSection",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(formPerio)!) {
				formPerio.GetLayoutManager().MoveLocation(label,new Point((int)(369*scale),label.Top));
			}
			typeof(FormPerio).GetMethod("contrPerio_ResizeFit",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(formPerio,new object?[] { null,EventArgs.Empty });
		}

		///<summary>An exam of June and one of today, begun as far as tooth 13, with the third molars missing.</summary>
		private static Patient InsertPatient(long patNum) {
			long perioExamNumBefore=InsertExam(patNum,new DateTime(2026,6,22));
			long perioExamNum=InsertExam(patNum,_dateToday);
			Random random=new Random(5);
			for(int tooth=1;tooth<=32;tooth++) {
				if(tooth==1 || tooth==16 || tooth==17 || tooth==32) {
					continue;
				}
				Insert(perioExamNumBefore,PerioSequenceType.Probing,tooth,random);
				if(tooth<=13) {
					Insert(perioExamNum,PerioSequenceType.Probing,tooth,random);
				}
			}
			return Patients.GetPat(patNum);
		}

		private static long InsertExam(long patNum,DateTime dateExam) {
			long perioExamNum=PerioExams.Insert(new PerioExam { PatNum=patNum,ExamDate=dateExam,DateTMeasureEdit=dateExam });
			PerioMeasures.SetSkipped(perioExamNum,new List<int> { 1,16,17,32 });
			return perioExamNum;
		}

		private static void Insert(long perioExamNum,PerioSequenceType perioSequenceType,int tooth,Random random) {
			OpenPmsDentalBusiness.Crud.PerioMeasureCrud.Insert(new PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=tooth,ToothValue=-1,
				MBvalue=2+random.Next(3),Bvalue=2,DBvalue=2+random.Next(3),MLvalue=2+random.Next(2),Lvalue=2,DLvalue=2+random.Next(3) });
		}
	}
}
