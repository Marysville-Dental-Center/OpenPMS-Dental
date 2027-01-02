// SCRIBE-8b (docs/specs/scribe-orders-documents-visits.md, section 3; docs/port-notes/SCRIBE-8.md): the end of a recorded visit in the real windows, over the
// scratch database and the fake API of DictationNoteWindowTests: the reviewed text in the visit's real Group Note window, accepted, with what it was made
// from, only when that note is saved with the text in it; which group note a visit has; its appointment as the database has it; and the consent line in
// the real Medical window, and nothing there while the practice records no visits. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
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

		private static long NewAppointment(long patNum,int hour,int daysFromToday=0) {
			return OpenPmsDentalBusiness.Crud.AppointmentCrud.Insert(new Appointment { PatNum=patNum,AptDateTime=DateTime.Today.AddDays(daysFromToday).AddHours(hour),
				AptStatus=ApptStatus.Scheduled,Pattern="XXXX",ProvNum=_provNum });
		}

		private static long NewNote(long patNum,int daysAgo,params long[] arrayProcNums) {
			long procNum=NewProcedure(patNum,_codeNumGroup,ProcStat.EC,"",daysAgo:daysAgo).ProcNum;
			foreach(long procNumAttached in arrayProcNums) {
				ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procNumAttached,GroupNum=procNum });
			}
			return procNum;
		}

		///<summary>The whole way: recorded yesterday, sent and reviewed today, with procedures and a group note on both days.</summary>
		[TestMethod]
		public void Visit_SentOnALaterDay_GoesIntoTheNoteOfItsOwnDay() {
			Run(() => {
				using VisitHostRig rig=new VisitHostRig();
				if(Patients.GetPat(VisitHostRig.PatNum)==null) {
					OpenPmsDentalBusiness.Crud.PatientCrud.Insert(new Patient { PatNum=VisitHostRig.PatNum,LName="Sample",FName="Jane",PatStatus=PatientStatus.Patient,
						PriProv=_provNum,Birthdate=new DateTime(1980,1,1) },useExistingPK:true);
				}
				long noteYesterday=NewNote(VisitHostRig.PatNum,1,NewProcedure(VisitHostRig.PatNum,_codeNumFilling,ProcStat.C,"3",daysAgo:1).ProcNum);
				long noteToday=NewNote(VisitHostRig.PatNum,0,NewProcedure(VisitHostRig.PatNum,_codeNumFilling,ProcStat.C,"4").ProcNum);
				rig.FuncGetNote=(patNum,aptNum,date) => VisitRecords.GetNote(new DictationRecords(),patNum,aptNum,date);
				SpeechJob speechJob=rig.RecordYesterday_SendToday();
				rig.Host.Tick();
				FakeVisitReview fakeVisitReview=rig.OpenReview(speechJob.JobNum);
				fakeVisitReview.Review!.ConfirmUnmarked();
				fakeVisitReview.Review.LeaveOut(VisitSectionKind.PlanDiscussed);
				rig.HostRig.Desk.PlaceOpened=new FakeNotePlace(null);
				Assert.AreEqual("",fakeVisitReview.Options.FuncAddToNote(fakeVisitReview.Review));
				Assert.AreEqual("note GroupNote "+noteYesterday,rig.HostRig.Desk.ListOpened.Last(),"Not today's, "+noteToday+".");
			});
		}

		[TestMethod]
		public void Visit_TwoAppointmentsInADay_ItsOwnComesFirst_AndTheOthersIsNotTakenSilently() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				long patNum=NewPatient();
				long aptNum=NewAppointment(patNum,9);
				long aptNumOther=NewAppointment(patNum,14);
				Procedure procedureOther=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"3",aptNum:aptNumOther);
				string problem=VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today).Choice.Problem;
				StringAssert.Contains(problem,"another appointment","Charted for the other appointment alone, no note yet.");
				StringAssert.Contains(problem,"copy the text");
				long noteOther=NewNote(patNum,0,procedureOther.ProcNum);
				StringAssert.Contains(VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today).Choice.Problem,"another appointment","Nor its note.");
				Assert.AreEqual(noteOther,VisitRecords.GetNote(dictationRecords,patNum,aptNumOther,DateTime.Today).Choice.Target?.ProcNum,"Its own visit has it.");
				//A group note made in the Chart for this visit, with nothing charted, is taken.
				long noteAlone=NewNote(patNum,0);
				Assert.AreEqual(noteAlone,VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today).Choice.Target?.ProcNum);
				Procedures.Delete(noteAlone);
				//This appointment's own: a completed procedure before a planned one, and one that is locked, or was charted first, does not hand it to the other's.
				Procedure procedurePlanned=NewProcedure(patNum,_codeNumFilling,ProcStat.TP,"5",aptNum:aptNum);
				VisitNotePlace visitNotePlace=VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today);
				Assert.IsTrue(visitNotePlace.Choice.IsToMake,"A note of its own is made, beside the other's: "+visitNotePlace.Choice.Problem);
				Assert.AreEqual(procedurePlanned.ProcNum,visitNotePlace.Procedure?.ProcNum);
				Procedure procedureCompleted=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"6",aptNum:aptNum);
				visitNotePlace=VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today);
				Assert.AreEqual(procedureCompleted.ProcNum,visitNotePlace.Procedure?.ProcNum,"What was completed, not what was planned first.");
				long noteOwn=NewNote(patNum,0,procedurePlanned.ProcNum);
				Assert.AreEqual(noteOwn,VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today).Choice.Target?.ProcNum);
			});
		}

		[TestMethod]
		public void Visit_ItsOnlyProcedureIsLocked_TheOtherAppointmentsIsNotTaken() {
			Run(() => {
				DictationRecords dictationRecords=new DictationRecords();
				long patNum=NewPatient();
				long aptNum=NewAppointment(patNum,9);
				Procedure procedureOther=NewProcedure(patNum,_codeNumFilling,ProcStat.C,"3",aptNum:NewAppointment(patNum,14));
				NewProcedure(patNum,_codeNumFilling,ProcStat.C,"4",isLocked:true,aptNum:aptNum);
				VisitNotePlace visitNotePlace=VisitRecords.GetNote(dictationRecords,patNum,aptNum,DateTime.Today);
				Assert.AreNotEqual(procedureOther.ProcNum,visitNotePlace.Procedure?.ProcNum);
				StringAssert.StartsWith(visitNotePlace.Choice.Problem,DictationVisitNote.TextNoneYet,"Locked: no note can be made for it, and staff are told.");
			});
		}

		///<summary>The visit's day is read as a whole: with eight procedures and two group notes no question more than with one.</summary>
		[TestMethod]
		public void Visit_ItsNote_AsksTheDatabaseAsOften_HoweverMuchIsCharted() {
			Run(() => {
				int Count(int countProcedures) {
					long patNum=NewPatient();
					long aptNum=NewAppointment(patNum,9);
					long aptNumOther=NewAppointment(patNum,14);
					List<long> listProcNums=Enumerable.Range(1,countProcedures).Select(x => NewProcedure(patNum,_codeNumFilling,ProcStat.C,x.ToString(),aptNum:aptNum).ProcNum).ToList();
					long noteOwn=NewNote(patNum,0,listProcNums.ToArray());
					NewNote(patNum,0,NewProcedure(patNum,_codeNumFilling,ProcStat.C,"30",aptNum:aptNumOther).ProcNum);
					int count=0;
					QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
					queryMonitor.Fired+=e => count++;
					QueryMonitor.Monitor=queryMonitor;
					try {
						Assert.AreEqual(noteOwn,VisitRecords.GetNote(new DictationRecords(),patNum,aptNum,DateTime.Today).Choice.Target?.ProcNum);
					}
					finally {
						QueryMonitor.Monitor=null;//this thread's own
					}
					return count;
				}
				int countOfOne=Count(1);
				Assert.IsTrue(countOfOne>0);
				Assert.AreEqual(countOfOne,Count(8));
			});
		}

		///<summary>Charted at this visit for a later one: the day's own, as before.</summary>
		[TestMethod]
		public void Visit_PlannedForANextVisit_IsChartedAtThisOne() {
			Run(() => {
				long patNum=NewPatient();
				long aptNum=NewAppointment(patNum,9);
				Procedure procedurePlanned=NewProcedure(patNum,_codeNumFilling,ProcStat.TP,"3",aptNum:NewAppointment(patNum,9,daysFromToday:7));
				VisitNotePlace visitNotePlace=VisitRecords.GetNote(new DictationRecords(),patNum,aptNum,DateTime.Today);
				Assert.IsTrue(visitNotePlace.Choice.IsToMake,visitNotePlace.Choice.Problem);
				Assert.AreEqual(procedurePlanned.ProcNum,visitNotePlace.Procedure?.ProcNum);
			});
		}

		///<summary>Closed while the answer was on its way to the API: Medical reads it again once it is there, and says when it was not saved.</summary>
		[TestMethod]
		public void Medical_NewAnswer_ClosedWhileItIsSaved_IsShownOnceItIs() {
			Run(() => {
				if(!Security.IsAuthorized(EnumPermType.SpeechDictate,true)) {
					GroupPermissions.Insert(new GroupPermission { UserGroupNum=Security.CurUser.GetGroups()[0].UserGroupNum,PermType=EnumPermType.SpeechDictate,NewerDate=DateTime.MinValue });
					GroupPermissions.RefreshCache();
				}
				Assert.IsTrue(Security.IsAuthorized(EnumPermType.SpeechDictate,true));
				foreach(bool isTaken in new[] { true,false }) {
					Procedure procedureGroup=NewGroupNote();
					Patient patient=Patients.GetPat(procedureGroup.PatNum);
					using VisitHostRig rig=new VisitHostRig();
					rig.Host.Start();
					rig.Rig.Fake.AddConsent(patient.PatNum,false,VisitRig.ConsentVersion);
					using FormMedical formMedical=Load(new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient) { FuncDictationHost=() => rig.Host });
					Label labelVisitConsent=GetAll(formMedical).OfType<Label>().Single(x => x.Name=="labelVisitConsent");
					StringAssert.Contains(labelVisitConsent.Text,"declined");
					string problem="It was not asked.";
					using Timer timer=new Timer { Interval=50 };
					timer.Tick+=(sender,e) => {
						Form? form=Application.OpenForms.Cast<Form>().FirstOrDefault(x => x.Modal && x.Text=="Consent to Recording Visits");
						if(form==null || !form.Visible) {
							return;
						}
						timer.Stop();
						try {
							rig.Rig.IsHeld=true;//the API takes its time
							rig.Rig.Fake.HasConsents=isTaken;
							FindFrm<FrmVisitConsent>(form).Answer(true);
							problem="";
						}
						catch(Exception ex) {
							problem=ex.ToString();
						}
						finally {
							form.Close();
						}
					};
					timer.Start();
					typeof(FormMedical).GetMethod("AskVisitConsent",System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
						.Invoke(formMedical,new object[] { rig.Host });
					Assert.AreEqual("",problem);
					rig.Rig.IsHeld=false;
					Assert.AreEqual("Recording visits: saving the answer",labelVisitConsent.Text,"Not the old answer.");
					rig.Rig.RunBackground();
					if(isTaken) {
						StringAssert.Contains(labelVisitConsent.Text,"agreed");
					}
					else {
						StringAssert.Contains(labelVisitConsent.Text,"not saved");
					}
				}
			});
		}

		private static T FindFrm<T>(Control control) where T:class {
			foreach(Control controlChild in GetAll(control)) {
				if(controlChild is System.Windows.Forms.Integration.ElementHost elementHost && FindIn<T>(elementHost.Child) is T frm) {
					return frm;
				}
			}
			throw new AssertFailedException("No "+typeof(T).Name+" in the window.");
		}

		private static T? FindIn<T>(System.Windows.DependencyObject? dependencyObject) where T:class {
			if(dependencyObject==null || dependencyObject is T) {
				return dependencyObject as T;
			}
			for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(dependencyObject);i++) {
				if(FindIn<T>(System.Windows.Media.VisualTreeHelper.GetChild(dependencyObject,i)) is T found) {
					return found;
				}
			}
			return null;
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

		///<summary>isEhr: the EHR features put Decision Support left of Save, and the line ends there (PARITY-WEB).</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void Medical_HasTheConsentLine_OnlyWhileVisitsAreRecorded(bool isEhr) {
			Run(() => {
				Prefs.UpdateBool(PrefName.ShowFeatureEhr,isEhr);
				try {
					Procedure procedureGroup=NewGroupNote();
					Patient patient=Patients.GetPat(procedureGroup.PatNum);
					foreach(bool isOn in new[] { false,true }) {
						using VisitHostRig rig=new VisitHostRig(isOn:isOn);
						rig.Host.Start();
						rig.Rig.Fake.AddConsent(patient.PatNum,false,VisitRig.ConsentVersion);
						using FormMedical formMedical=Load(new FormMedical(PatientNotes.Refresh(patient.PatNum,patient.Guarantor),patient) { FuncDictationHost=() => rig.Host });
						Label? labelVisitConsent=GetAll(formMedical).OfType<Label>().SingleOrDefault(x => x.Name=="labelVisitConsent");
						Control? butVisitConsent=GetAll(formMedical).SingleOrDefault(x => x.Name=="butVisitConsent");
						Assert.AreEqual(isEhr,GetAll(formMedical).Any(x => x.Name=="butRulesNow"));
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
				}
				finally {
					Prefs.UpdateBool(PrefName.ShowFeatureEhr,false);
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
