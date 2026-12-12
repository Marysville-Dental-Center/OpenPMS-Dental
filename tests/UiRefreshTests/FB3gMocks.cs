// The mocks of FB-3g (docs/specs/fb3g-default-notes.md): a code's default notes go into the visit's group note, not into each procedure. Drawn at
// 100% and 150% on DocScreenshots' fictional practice in a scratch database (DocScreenshotDb), from the program as it is: "before" is the data
// the program writes today, "after" is the data FB-3g would write (no note on the procedures, the texts in the visit's group note) and, for
// Procedure Info and Edit Procedure Code, the captions the design proposes, set on the real window before it is drawn.
// Opt-in: OPMS_FB3G_MOCKS names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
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
	public class FB3gMocks {
		public const string VARIABLE_FOLDER="OPMS_FB3G_MOCKS";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly DateTime _dateVisit=new DateTime(2026,12,4);
		private const string NOTE_EXAM="Limited exam. Chief complaint: \"\". Findings: \"\". Radiographs: \"\".";
		private const string NOTE_FILLING="Anesthetic: \"\" carpules 2% lidocaine 1:100k epi. Isolation: rubber dam. Shade: \"\". Occlusion checked; patient tolerated well.";
		private const string NOTE_FILLING_TP="Discussed composite and amalgam; patient chose composite.";

		[TestMethod]
		public void Mocks_FB3g_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the FB-3g mocks.");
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
					//Today: the visit's two procedures set complete, each with its code's default note.
					List<Procedure> listVisit=InsertVisit(patient,isWithNotes:true);
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						ProcedureCode procedureCodeFilling=ProcedureCodes.GetProcCode("D2391");
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							Save(folder,"fb3g-chart-before"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,null));
							Save(folder,"fb3g-procedure-info-before"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
								new FormProcEdit(Procedures.GetOneProc(listVisit[1].ProcNum,true),patient.Copy(),family),scale,
								form => typeof(FormProcEdit).GetMethod("CheckForCompleteNote",FLAGS).Invoke(form,null)));
							Save(folder,"fb3g-code-completed-before"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,0,isAfter:false)));
							Save(folder,"fb3g-code-tp-before"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,1,isAfter:false)));
						}
						//FB-3g: the procedures have no note of their own (their rows of the scratch database removed), and the visit's group note holds
						//the texts.
						DataCore.NonQ("DELETE FROM procnote WHERE ProcNum IN ("+string.Join(",",listVisit.Select(x => POut.Long(x.ProcNum)))+")");
						long procNumGroup=InsertGroupNote(patient,listVisit,NOTE_EXAM+"\r\n"+NOTE_FILLING);
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							Save(folder,"fb3g-chart-after"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,null));
							Save(folder,"fb3g-chart-open-after"+suffix,listSaved,listFailed,() => DrawChart(patNum,scale,controlChart => OpenGroupNote(controlChart,procNumGroup)));
							Save(folder,"fb3g-procedure-info-after"+suffix,listSaved,listFailed,() => FB3Gallery.DrawDialogAt(
								new FormProcEdit(Procedures.GetOneProc(listVisit[1].ProcNum,true),patient.Copy(),family),scale,form => SetProcedureInfoAfter(form)));
							Save(folder,"fb3g-code-completed-after"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,0,isAfter:true)));
							Save(folder,"fb3g-code-tp-after"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormProcCodeEdit(procedureCodeFilling.Copy()),scale,form => ShowCodeTab(form,1,isAfter:true)));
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
			File.WriteAllLines(Path.Combine(folder,"fb3g-mocks-failed.txt"),listFailed);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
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

		///<summary>A limited exam and a one-surface filling on tooth 3, completed on the visit's date; with their default notes when today's
		///program would have written them.</summary>
		private static List<Procedure> InsertVisit(Patient patient,bool isWithNotes) {
			List<Procedure> listProcedures=new List<Procedure>();
			foreach((string code,string tooth,string surf,double fee,string note) in new[] { ("D0140","","",85.0,NOTE_EXAM),("D2391","3","O",168.0,NOTE_FILLING) }) {
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(code),ProcStatus=ProcStat.C,ToothNum=tooth,
					Surf=surf,ProvNum=patient.PriProv,ProcDate=_dateVisit,DateEntryC=_dateVisit,DateTP=_dateVisit,ProcFee=fee,ClinicNum=patient.ClinicNum,
					Note=isWithNotes ? note : "",UserNum=Security.CurUser.UserNum };
				Procedures.Insert(procedure);
				listProcedures.Add(procedure);
			}
			return listProcedures;
		}

		///<summary>The visit's group note as FB-3g would make it when the procedures are set complete: unsigned, attached to them, its note the
		///codes' default notes in the procedures' order.</summary>
		private static long InsertGroupNote(Patient patient,List<Procedure> listProcedures,string note) {
			Procedure procedureGroup=new Procedure { PatNum=patient.PatNum,ProcStatus=ProcStat.EC,DateEntryC=_dateVisit,ProcDate=_dateVisit,
				ProvNum=listProcedures[0].ProvNum,ClinicNum=patient.ClinicNum,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode) };
			Procedures.Insert(procedureGroup);
			foreach(Procedure procedure in listProcedures) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
			}
			ProcNotes.Insert(new ProcNote { PatNum=patient.PatNum,ProcNum=procedureGroup.ProcNum,UserNum=Security.CurUser.UserNum,Note=note,
				EntryDateTime=_dateVisit.AddHours(10).AddMinutes(2) });
			return procedureGroup.ProcNum;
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

		///<summary>Procedure Info as FB-3g proposes it for a procedure with no note of its own: the box says where the visit's note is, and Set
		///Complete's caption no longer says it adds a note.</summary>
		private static void SetProcedureInfoAfter(FormODBase form) {
			if(typeof(FormProcEdit).GetField("textNotes",FLAGS).GetValue(form) is RichTextBox textNotes) {
				textNotes.ForeColor=UiTheme.GetColor(EnumUiColor.TextSecondary);
				textNotes.Text="No note of its own. This visit's note is its group note, in the Chart's Progress Notes.";
			}
			((Control)typeof(FormProcEdit).GetField("labelSetComplete",FLAGS).GetValue(form)).Text="changes the date.";
		}

		///<summary>Edit Procedure Code on its Completed Note (0) or TP'd Note (1) tab; after FB-3g, each note's caption says where it goes.</summary>
		private static void ShowCodeTab(FormODBase form,int index,bool isAfter) {
			OpenPmsDental.UI.TabControl tabControl=(OpenPmsDental.UI.TabControl)typeof(FormProcCodeEdit).GetField("tabControl1",FLAGS).GetValue(form);
			tabControl.SelectedIndex=index;
			DocScreenshots.Settle();
			if(!isAfter) {
				return;
			}
			Control label=(Control)typeof(FormProcCodeEdit).GetField(index==0 ? "label10" : "DefaultTP",FLAGS).GetValue(form);
			label.Text=index==0
				? "Default Note: goes into the visit's group note when the procedure is completed"
				: "Default TP Note: goes into the visit's group note, before the completed note";
			label.Width=label.Parent.ClientSize.Width-label.Left*2;
		}
	}
}
