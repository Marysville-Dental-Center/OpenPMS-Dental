// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the end of a recorded visit in the real windows, over the
// scratch database and the fake API of DictationNoteWindowTests: the reviewed text in the visit's real Group Note window, accepted, with what it was made
// from, only when that note is saved with the text in it; which group note a visit has; its appointment as the database has it; and the consent line in
// the real Medical window, and nothing there while the practice records no visits. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	public partial class DictationNoteWindowTests {
		[TestMethod]
		public void Visit_ReviewedText_InTheRealGroupNote_IsAcceptedWhenThatIsSaved() {
			Run(() => {
				foreach(bool isTakenOut in new[] { false,true }) {
					using VisitHostRig rig=new VisitHostRig();
					rig.Host.Start();
					Procedure procedureGroup=NewGroupNote("Patient seen.");
					using FormProcGroup formProcGroup=MakeGroupNote(procedureGroup,rig.HostRig);
					SpeechJob speechJob=rig.AddReadyJob();
					FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
					fakeVisitReview.Review!.ConfirmUnmarked();
					fakeVisitReview.Review.Confirm(VisitSectionKind.PlanDiscussed,areMarksChecked:true);
					FakeNotePlace fakeNotePlace=new FakeNotePlace(null);
					rig.HostRig.Desk.PlaceOpened=fakeNotePlace;
					Assert.AreEqual("",fakeVisitReview.Options.FuncAddToNote(fakeVisitReview.Review));
					formProcGroup.DictationNote.Insert(speechJob.JobNum,fakeNotePlace.Note);//what the desk does with the window it opened
					ODtextBox textNotes=Get<ODtextBox>(formProcGroup,"textNotes");
					StringAssert.StartsWith(textNotes.Text.Replace("\r\n","\n"),"Patient seen.\nChief complaint:\nPain in the upper left when chewing.");
					Assert.AreEqual("Ready",rig.Rig.Fake.Get(speechJob.JobNum).State);
					if(isTakenOut) {
						textNotes.Text="Patient seen. Nothing else to say.";
					}
					Click(formProcGroup,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formProcGroup.DialogResult);
					Assert.AreEqual(!isTakenOut,Procedures.GetOneProc(procedureGroup.ProcNum,true).Note.Contains("reviewed by Jane"));
					Assert.AreEqual(isTakenOut ? "Ready" : "Accepted",rig.Rig.Fake.Get(speechJob.JobNum).State);
					Assert.AreEqual(isTakenOut ? null : "AmbientNote",rig.Rig.Fake.Get(speechJob.JobNum).AcceptedDraftKind);
				}
			});
		}

		[TestMethod]
		public void Visit_ItsGroupNote_IsThatOfItsDay_AndNeverAGuess() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				Procedure procedureGroup=NewGroupNote("Patient seen.");
				long patNum=procedureGroup.PatNum;
				VisitNotePlace visitNotePlace=VisitRecords.GetNote(dictationRecords,patNum,0,DateTime.Today);
				Assert.AreEqual(procedureGroup.ProcNum,visitNotePlace.Choice.Target?.ProcNum);
				Assert.IsNull(visitNotePlace.Procedure);
				visitNotePlace=VisitRecords.GetNote(dictationRecords,patNum,0,DateTime.Today.AddDays(-1));
				StringAssert.StartsWith(visitNotePlace.Choice.Problem,VisitTexts.NoVisitNote,"Nothing is charted for that day: another day's note is not taken.");
				long patNumNew=OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { LName="Sample",FName="Sam",PatStatus=PatientStatus.Patient,PriProv=_provNum,
					Birthdate=new DateTime(1980,1,1) });
				Procedure procedureFilling=NewProcedure(patNumNew,_codeNumFilling,ProcStat.C,"3");
				visitNotePlace=VisitRecords.GetNote(dictationRecords,patNumNew,0,DateTime.Today);
				Assert.IsTrue(visitNotePlace.Choice.IsToMake,visitNotePlace.Choice.Problem);
				Assert.AreEqual(procedureFilling.ProcNum,visitNotePlace.Procedure?.ProcNum);
				NewProcedure(patNumNew,_codeNumGroup,ProcStat.EC,"");
				NewProcedure(patNumNew,_codeNumGroup,ProcStat.EC,"");
				Assert.AreEqual(DictationVisitNote.TextMoreThanOne,VisitRecords.GetNote(dictationRecords,patNumNew,0,DateTime.Today).Choice.Problem);
			});
		}

		[TestMethod]
		public void Visit_ItsAppointment_AsTheDatabaseHasIt() {
			Run(() => {
				long patNum=NewGroupNote().PatNum;
				long appointmentTypeNum=OpenPmsDentalBusiness.Crud.AppointmentTypeCrud.Insert(new AppointmentType { AppointmentTypeName="Consultation" });
				AppointmentTypes.RefreshCache();
				Appointment appointment=new Appointment { PatNum=patNum,AptDateTime=DateTime.Today.AddHours(9),AptStatus=ApptStatus.Scheduled,Pattern="XXXX",ProvNum=_provNum,
					AppointmentTypeNum=appointmentTypeNum };
				appointment.AptNum=OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(appointment);
				VisitAppointment visitAppointment=VisitRecords.ReadAppointment(appointment.AptNum)!;
				Assert.AreEqual((patNum,appointmentTypeNum,ApptStatus.Scheduled),(visitAppointment.PatNum,visitAppointment.AppointmentTypeNum,visitAppointment.AptStatus));
				StringAssert.StartsWith(VisitRecords.GetWhere(appointment.AptNum),"Consultation, "+DateTime.Today.ToShortDateString());
				Assert.IsNull(VisitRecords.ReadAppointment(appointment.AptNum+1000));
				Assert.AreEqual("",VisitRecords.GetWhere(appointment.AptNum+1000));
			});
		}

		[TestMethod]
		public void Medical_HasTheConsentLine_OnlyWhileVisitsAreRecorded() {
			Run(() => {
				Procedure procedureGroup=NewGroupNote();
				Patient patient=Patients.GetPat(procedureGroup.PatNum);
				foreach(bool isOn in new[] { false,true }) {
					using VisitHostRig rig=new VisitHostRig(isOn:isOn);
					rig.Host.Start();
					rig.Rig.Fake.AddConsent(patient.PatNum,false,VisitRig.ConsentVersion);
					using FormMedical formMedical=Load(new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient) { FuncDictationHost=() => rig.Host });
					Label? labelVisitConsent=GetAll(formMedical).OfType<Label>().SingleOrDefault(x => x.Name=="labelVisitConsent");
					Control? butVisitConsent=GetAll(formMedical).SingleOrDefault(x => x.Name=="butVisitConsent");
					if(!isOn) {
						Assert.IsNull(labelVisitConsent);
						Assert.IsNull(butVisitConsent);
						continue;
					}
					StringAssert.StartsWith(labelVisitConsent!.Text,"Recording visits: declined, ");
					StringAssert.EndsWith(labelVisitConsent.Text,", asked by Alex");
					Assert.AreEqual("Record a New Answer",butVisitConsent!.Text);
					Rectangles(formMedical,labelVisitConsent,butVisitConsent);
				}
			});
		}

		///<summary>Beside Save, over nothing.</summary>
		private static void Rectangles(Form form,Control labelVisitConsent,Control butVisitConsent) {
			Control butSave=GetAll(form).Single(x => x.Name=="butSave");
			Assert.IsFalse(labelVisitConsent.Bounds.IntersectsWith(butVisitConsent.Bounds));
			Assert.IsFalse(labelVisitConsent.Bounds.IntersectsWith(butSave.Bounds));
			foreach(Control control in butSave.Parent!.Controls.Cast<Control>().Where(x => x!=labelVisitConsent && x!=butVisitConsent)) {
				Assert.IsFalse(control.Bounds.IntersectsWith(labelVisitConsent.Bounds) || control.Bounds.IntersectsWith(butVisitConsent.Bounds),control.Name+" is under it.");
			}
		}
	}
}
