// The gallery of AUTONOTE-ARRIVE (docs/specs/autonote-on-arrival.md): the visit's group note made when the patient arrives, with the auto notes
// whose procedure code lists take the appointment's procedures, each once. Drawn at 100% and 150% on DocScreenshots' fictional practice in a
// scratch database (DocScreenshotDb): Auto Note Edit on a fictional "Composite filling" auto note with its codes; and the Chart after a patient
// with three fillings, a crown and its build-up is marked arrived by the practice's arrival status (Appointments.SetConfirmed, as the
// Appointments module's menu does). The codes are saved through reflection when the program has AutoNoteProcCodes, so the same file drawn on the
// program before AUTONOTE-ARRIVE is the gallery's "before" (no Procedure codes box; arrival makes no note).
// Opt-in: OPMS_AUTONOTE_ARRIVE_GALLERY names the folder; skipped otherwise (the no-database rule of this project). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class AutoNoteArrivalGallery {
		public const string VARIABLE_FOLDER="OPMS_AUTONOTE_ARRIVE_GALLERY";
		private static readonly DateTime _dateVisit=new DateTime(2026,12,8);

		[TestMethod]
		public void Gallery_AutoNoteArrival_At100And150() {
			string folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the AUTONOTE-ARRIVE pictures.");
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
					AutoNote autoNoteFilling=InsertAutoNotes();
					Patient patient=Patients.GetPat(patNum);
					Appointment appointment=InsertVisit(patient);
					long defNumArrived=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true).First().DefNum;
					Prefs.UpdateLong(PrefName.AppointmentTimeArrivedTrigger,defNumArrived);
					Prefs.RefreshCache();
					Appointments.SetConfirmed(appointment,defNumArrived);
					long codeNumGroup=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode);
					Procedure procedureGroup=Procedures.Refresh(patNum).FirstOrDefault(x => x.CodeNum==codeNumGroup && x.ProcDate.Date==_dateVisit);
					noteAfter=procedureGroup==null ? "(no group note)" : Procedures.GetOneProc(procedureGroup.ProcNum,true).Note;
					DesignSheetWindows.IsPrintingWithoutChildren=true;
					try {
						foreach(float scale in new[] { 1f,1.5f }) {
							string suffix="-"+(scale==1f ? "100" : "150");
							FB3Gallery.Save(folder,"arrive-autonote-edit"+suffix,listSaved,listFailed,() => {
								FormAutoNoteEdit formAutoNoteEdit=new FormAutoNoteEdit();
								formAutoNoteEdit.AutoNoteCur=autoNoteFilling.Copy();
								return FB3Gallery.DrawDialogAt(formAutoNoteEdit,scale);
							});
							FB3Gallery.Save(folder,"arrive-group-note"+suffix,listSaved,listFailed,() => FB3Gallery.DrawChart(patNum,scale,controlChart => { }));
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
			File.WriteAllLines(Path.Combine(folder,"arrive-gallery-failed.txt"),listFailed);
			File.WriteAllText(Path.Combine(folder,"arrive-group-note.txt"),noteAfter);
			Assert.IsTrue(listSaved.Count>0,"No picture made: "+string.Join("; ",listFailed));
		}

		///<summary>Fictional prompts and two auto notes with their procedure codes: "Composite filling" (D2330-D2394) and "Crown and build-up"
		///(D2710-D2799, D2950). Returns the first.</summary>
		private static AutoNote InsertAutoNotes() {
			foreach((string descript,string type,string label,string options) in new[] {
				("Anesthetic","OneResponse","Anesthetic","1 carpule 2% lidocaine 1:100k epi\r\n2 carpules 4% articaine 1:100k epi"),
				("Isolation","OneResponse","Isolation","rubber dam\r\ncotton rolls"),
				("Shade","OneResponse","Shade","A1\r\nA2\r\nA3"),
				("Impression","OneResponse","Impression","digital scan\r\nPVS"),
			})
			{
				AutoNoteControls.Insert(new AutoNoteControl { Descript=descript,ControlType=type,ControlLabel=label,ControlOptions=options });
			}
			AutoNoteControls.RefreshCache();
			AutoNote autoNoteFilling=new AutoNote {
				AutoNoteName="Composite filling",
				MainText="Composite filling. Anesthetic: [Prompt:\"Anesthetic\"]. Isolation: [Prompt:\"Isolation\"]. Shade: [Prompt:\"Shade\"].",
			};
			AutoNotes.Insert(autoNoteFilling);
			AutoNote autoNoteCrown=new AutoNote {
				AutoNoteName="Crown and build-up",
				MainText="Crown prep with build-up. Anesthetic: [Prompt:\"Anesthetic\"]. Impression: [Prompt:\"Impression\"]. Temporary cemented.",
			};
			AutoNotes.Insert(autoNoteCrown);
			AutoNotes.RefreshCache();
			SaveProcCodes(autoNoteFilling.AutoNoteNum,"D2330-D2394");
			SaveProcCodes(autoNoteCrown.AutoNoteNum,"D2710-D2799,D2950");
			return autoNoteFilling;
		}

		///<summary>AutoNoteProcCodes.Save when the program has it (after AUTONOTE-ARRIVE); nothing before.</summary>
		private static void SaveProcCodes(long autoNoteNum,string procCodes) {
			MethodInfo methodInfo=typeof(AutoNote).Assembly.GetType("OpenPmsDentalBusiness.AutoNoteProcCodes")?.GetMethod("Save");
			methodInfo?.Invoke(null,new object[] { autoNoteNum,procCodes });
		}

		///<summary>A scheduled appointment of the visit's date with three planned fillings, a crown and its build-up.</summary>
		private static Appointment InsertVisit(Patient patient) {
			Appointment appointment=new Appointment {
				PatNum=patient.PatNum,
				AptStatus=ApptStatus.Scheduled,
				AptDateTime=_dateVisit.AddHours(9),
				Pattern="//XXXXXXXX//",
				Op=Operatories.GetDeepCopy(true).First().OperatoryNum,
				ProvNum=patient.PriProv,
				ClinicNum=patient.ClinicNum,
				DateTimeArrived=_dateVisit,
				DateTimeSeated=_dateVisit,
				DateTimeDismissed=_dateVisit,
			};
			Appointments.Insert(appointment);
			foreach((string code,string tooth,string surf,double fee) in new[] {
				("D2391","3","O",168.0),("D2391","4","O",168.0),("D2391","5","O",168.0),("D2740","30","",1260.0),("D2950","30","",305.0) })
			{
				Procedure procedure=new Procedure { PatNum=patient.PatNum,CodeNum=ProcedureCodes.GetCodeNum(code),ProcStatus=ProcStat.TP,ToothNum=tooth,
					Surf=surf,ProvNum=patient.PriProv,ProcDate=_dateVisit,DateTP=_dateVisit,ProcFee=fee,ClinicNum=patient.ClinicNum,
					UserNum=Security.CurUser.UserNum,AptNum=appointment.AptNum };
				Procedures.Insert(procedure);
			}
			return appointment;
		}
	}
}
