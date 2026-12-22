// The gallery of AUTONOTE-PROCS (docs/specs/autonote-completed-procedures.md): the built-in Completed Procedures auto note prompt. Drawn at 100%
// and 150% on DocScreenshots' fictional practice in a scratch database (DocScreenshotDb): Auto Note Edit on a fictional "Fillings" auto note that
// holds the prompt (Available Prompts lists it first); and the Chart with a visit's group note written from that auto note while the two fillings
// were planned, after they are set complete through GroupNoteDefaultNotes.AddForCompleted, as every completion path does. The file uses no API of
// AUTONOTE-PROCS, so the same pictures drawn on the program before it are the gallery's "before" (the prompt left as typed, not listed).
// Opt-in: OPMS_AUTONOTE_PROCS_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class AutoNoteProceduresGallery {
		public const string VARIABLE_FOLDER="OPMS_AUTONOTE_PROCS_GALLERY";
		private const string PROMPT="[Prompt:\"Completed Procedures\"]";
		private static readonly DateTime _dateVisit=new DateTime(2026,12,8);

		[TestMethod]
		public void Gallery_AutoNoteProcedures_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the AUTONOTE-PROCS pictures.");
			}
			string skipReason=DocScreenshotDb.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			Directory.CreateDirectory(folder);
			List<string> listFailed=new List<string>();
			List<string> listSaved=new List<string>();
			string noteAfter="";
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
					AutoNote autoNote=InsertAutoNote();
					Patient patient=Patients.GetPat(patNum);
					//The visit's group note, written from the auto note while the fillings were planned: the prompt waits in it.
					List<Procedure> listVisit=InsertVisit(patient);
					long procNumGroup=FB2aScreenshots.InsertGroupNote(listVisit);
					ProcNotes.Insert(new ProcNote { PatNum=patNum,ProcNum=procNumGroup,UserNum=Security.CurUser.UserNum,
						Note="Procedures:\r\n"+PROMPT+"\r\nAnesthetic: 1 carpule 2% lidocaine 1:100k epi\r\nShade: A2",EntryDateTime=_dateVisit.AddHours(9) });
					//The fillings set complete, as every completion path does.
					foreach(Procedure procedure in listVisit) {
						Procedure procedureOld=procedure.Copy();
						procedure.ProcStatus=ProcStat.C;
						procedure.DateEntryC=_dateVisit;
						Procedures.Update(procedure,procedureOld);
					}
					GroupNoteDefaultNotes.AddForCompleted(listVisit,Security.CurUser.UserNum);
					noteAfter=Procedures.GetOneProc(procNumGroup,true).Note;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							FB3Gallery.Save(folder,"autonote-edit"+suffix,listSaved,listFailed,() => {
								FormAutoNoteEdit formAutoNoteEdit=new FormAutoNoteEdit();
								formAutoNoteEdit.AutoNoteCur=autoNote.Copy();
								return FB3Gallery.DrawDialogAt(formAutoNoteEdit,scale);
							});
							FB3Gallery.Save(folder,"autonote-group-note"+suffix,listSaved,listFailed,() => FB3Gallery.DrawChart(patNum,scale,controlChart => { }));
							//SCRIBE-3: the Dictation window's Choose Template.
							FB3Gallery.Save(folder,"drafts-choose-template"+suffix,listSaved,listFailed,
								() => FB3Gallery.DrawDialogAt(new FormAutoNotes { IsSelectionMode=true,IsPickOnly=true },scale));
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
			File.WriteAllLines(Path.Combine(folder,"autonote-gallery-failed.txt"),listFailed);
			File.WriteAllText(Path.Combine(folder,"autonote-group-note.txt"),noteAfter);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
		}

		///<summary>Fictional prompts and a "Fillings" auto note that lists the visit's procedures first.</summary>
		private static AutoNote InsertAutoNote() {
			foreach((string descript,string type,string label,string options) in new[] {
				("Anesthetic","OneResponse","Anesthetic","1 carpule 2% lidocaine 1:100k epi\r\n2 carpules 4% articaine 1:100k epi"),
				("BP Pulse","Text","Blood pressure and pulse",""),
				("Isolation","OneResponse","Isolation","rubber dam\r\ncotton rolls"),
				("Shade","OneResponse","Shade","A1\r\nA2\r\nA3"),
			})
			{
				AutoNoteControls.Insert(new AutoNoteControl { Descript=descript,ControlType=type,ControlLabel=label,ControlOptions=options });
			}
			AutoNoteControls.RefreshCache();
			AutoNote autoNote=new AutoNote {
				AutoNoteName="Fillings",
				MainText="Procedures:\r\n"+PROMPT+"\r\nAnesthetic: [Prompt:\"Anesthetic\"]\r\nIsolation: [Prompt:\"Isolation\"]\r\nShade: [Prompt:\"Shade\"]",
			};
			AutoNotes.Insert(autoNote);
			AutoNotes.Insert(new AutoNote { AutoNoteName="Crown prep",MainText="Shade: [Prompt:\"Shade\"]" });
			AutoNotes.Insert(new AutoNote { AutoNoteName="Extraction",MainText="Anesthetic: [Prompt:\"Anesthetic\"]" });
			AutoNotes.RefreshCache();
			return autoNote;
		}

		///<summary>Two planned fillings of the visit, as an appointment lists them: tooth 4 MO and tooth 5 OD.</summary>
		private static List<Procedure> InsertVisit(Patient patient) {
			List<Procedure> listProcedures=new List<Procedure>();
			foreach((string code,string tooth,string surf,double fee) in new[] { ("D2392","4","MO",214.0),("D2392","5","DO",214.0) }) {
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(code),ProcStatus=ProcStat.TP,ToothNum=tooth,
					Surf=surf,ProvNum=patient.PriProv,ProcDate=_dateVisit,DateTP=_dateVisit,ProcFee=fee,ClinicNum=patient.ClinicNum,
					UserNum=Security.CurUser.UserNum };
				Procedures.Insert(procedure);
				listProcedures.Add(procedure);
			}
			return listProcedures;
		}
	}
}
