// The gallery of FB-3g (docs/specs/fb3g-default-notes.md): a code's default notes go into the visit's group note, not into each procedure. Drawn
// at 100% and 150% on DocScreenshots' fictional practice in a scratch database (DocScreenshotDb): a visit's two procedures set complete through
// GroupNoteDefaultNotes, as every completion path does; the Chart, the group note opened by a click with a blank filled in, Procedure Info of the
// completed filling, and Edit Procedure Code on its two default note tabs. The "before" pictures of the gallery were drawn by this file's mock
// version (commit 9cf1ca427) on the program before FB-3g.
// Opt-in: OPMS_FB3G_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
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
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class FB3gGallery {
		public const string VARIABLE_FOLDER="OPMS_FB3G_GALLERY";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTime _dateVisit=new DateTime(2026,12,4);
		private const string NOTE_EXAM="Limited exam. Chief complaint: \"\". Findings: \"\". Radiographs: \"\".";
		private const string NOTE_FILLING="Anesthetic: \"\" carpules 2% lidocaine 1:100k epi. Isolation: rubber dam. Shade: \"\". Occlusion checked; patient tolerated well.";
		private const string NOTE_FILLING_TP="Discussed composite and amalgam; patient chose composite.";

		[TestMethod]
		public void Gallery_FB3g_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-3g pictures.");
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
					SetDefaultNotes();
					Patient patient=Patients.GetPat(patNum);
					Family family=Patients.GetFamily(patNum);
					//The visit's two procedures set complete: their default notes go into the visit's group note, which the program makes.
					List<Procedure> listVisit=InsertVisit(patient);
					GroupNoteDefaultNotes.AddForCompleted(listVisit,Security.CurUser.UserNum);
					long procNumGroup=ProcGroupItems.Refresh(patNum).First(x => x.ProcNum==listVisit[0].ProcNum).GroupNum;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						ProcedureCode procedureCodeFilling=ProcedureCodes.GetProcCode("D2391");
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							Save(folder,"fb3g-chart-after"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,null));
							Save(folder,"fb3g-chart-open-after"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,controlChart => OpenGroupNote(controlChart,procNumGroup)));
							Save(folder,"fb3g-procedure-info-after"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
								new FormProcEdit(Procedures.GetOneProc(listVisit[1].ProcNum,true),patient.Copy(),family),scale));
							Save(folder,"fb3g-code-completed-after"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,0)));
							Save(folder,"fb3g-code-tp-after"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,1)));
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
			File.WriteAllLines(Path.Combine(folder,"fb3g-gallery-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
			//The how-to's picture (docs/how-to/type-notes-in-progress-notes.md), under docs/screenshots' name.
			string pathHowTo=Path.Combine(folder,"fb3g-chart-after-100.png");
			if(File.Exists(pathHowTo)) {
				File.Copy(pathHowTo,Path.Combine(folder,"howto-default-notes-in-group-note.png"),overwrite:true);
			}
		}

		private static void Save(string folder,string name,List<string> listSaved,List<string> listFailed,Func<Bitmap> funcDraw) {
			try {
				DocScreenshots.Save(folder,name,listSaved,listFailed,funcDraw);
			}
			finally {
				FB2aScreenshots.ClearMainWindowStandIn();
			}
		}

		///<summary>The fictional default notes of the two codes of the visit: completed notes with blanks ("" as Open Dental marks them), and a
		///treatment-planned note on the filling.</summary>
		private static void SetDefaultNotes() {
			foreach((string code,string note,string noteTp) in new[] { ("D0140",NOTE_EXAM,""),("D2391",NOTE_FILLING,NOTE_FILLING_TP) }) {
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(code);
				if(code=="D0140") {
					procedureCode.Descript="Exam, limited";
					procedureCode.AbbrDesc="LimEx";
				}
				procedureCode.DefaultNote=note;
				procedureCode.DefaultTPNote=noteTp;
				ProcedureCodes.Update(procedureCode);
			}
			Cache.Refresh(InvalidType.ProcCodes);
		}

		///<summary>A limited exam and a one-surface filling on tooth 3, completed on the visit's date, with no note of their own.</summary>
		private static List<Procedure> InsertVisit(Patient patient) {
			List<Procedure> listProcedures=new List<Procedure>();
			foreach((string code,string tooth,string surf,double fee) in new[] { ("D0140","","",85.0),("D2391","3","O",168.0) }) {
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(code),ProcStatus=ProcStat.C,ToothNum=tooth,
					Surf=surf,ProvNum=patient.PriProv,ProcDate=_dateVisit,DateEntryC=_dateVisit,DateTP=_dateVisit,ProcFee=fee,ClinicNum=patient.ClinicNum,
					UserNum=Security.CurUser.UserNum };
				Procedures.Insert(procedure);
				listProcedures.Add(procedure);
			}
			return listProcedures;
		}

		private static Bitmap DrawChart(long patNum,float scale,Action<ControlChart> actionBeforeCapture) {
			return DocScreenshots.DrawModule(EnumModuleType.Chart,new ControlChart(),control => {
				ControlChart controlChart=(ControlChart)control;
				controlChart.Pd=new PatientData();
				FB2aScreenshots.SetMainWindowStandIn();
				controlChart.InitializeOnStartup();
				GridOld gridProg=(GridOld)typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(controlChart);
				EventInfo eventInfoPage=gridProg.GetType().GetEvent("PageChanged");
				eventInfoPage?.AddEventHandler(gridProg,Delegate.CreateDelegate(eventInfoPage.EventHandlerType,
					typeof(FB2aScreenshots).GetMethod(nameof(FB2aScreenshots.OnPageChanged),BindingFlags.Static|BindingFlags.NonPublic)));
				controlChart.ModuleSelected(patNum);
			},scale,control => actionBeforeCapture?.Invoke((ControlChart)control));
		}

		///<summary>The group note open for typing by a click at the start of its first blank (FB-3a's click).</summary>
		private static void OpenGroupNote(ControlChart controlChart,long procNumGroup) {
			GridOld gridProg=(GridOld)typeof(ControlChart).GetField("gridProg",FLAGS).GetValue(controlChart);
			int rowIndex=(int)typeof(ControlChart).GetMethod("NoteRow_FindRowIndex",FLAGS).Invoke(controlChart,new object[] { procNumGroup });
			gridProg.SetAll(false);
			gridProg.SetSelected(rowIndex,true);
			Rectangle rectangleNote=gridProg.GetRowNoteBounds(rowIndex,gridProg.NoteSpanStart);
			typeof(ControlChart).GetMethod("NoteRow_Open",FLAGS).Invoke(controlChart,
				new object[] { rowIndex,new Point(rectangleNote.Left+rectangleNote.Width/3,rectangleNote.Top+rectangleNote.Height/4) });
			DocScreenshots.Settle();
			if(typeof(ControlChart).GetField("_textNoteRow",FLAGS).GetValue(controlChart) is RichTextBox textNoteRow) {
				int indexBlank=textNoteRow.Text.IndexOf("\"\"",StringComparison.Ordinal);
				if(indexBlank>=0) {
					textNoteRow.Select(indexBlank,2);
					textNoteRow.SelectedText="tooth 3 sensitive to cold";
				}
				typeof(ControlChart).GetMethod("NoteRow_Layout",FLAGS)?.Invoke(controlChart,null);
			}
		}

		///<summary>Edit Procedure Code on its Completed Note (0) or TP'd Note (1) tab.</summary>
		private static void ShowCodeTab(FormODBase form,int index) {
			OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)typeof(FormProcCodeEdit).GetField("tabControl1",FLAGS).GetValue(form);
			tabControl.SelectedIndex=index;
			DocScreenshots.Settle();
		}
	}
}
