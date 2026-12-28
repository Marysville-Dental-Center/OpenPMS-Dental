// A few actions that show the harness at work: a row added with a child that points to it, a change, a delete, a refusal, and two at once.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DataConnectionBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class HarnessActions {
		public const string PROCEDURE_ADDED="A procedure with a note is added";
		public const string PATIENT_CHANGED="A patient's phone is changed";
		public const string COMMLOG_DELETED="A commlog is deleted";
		public const string REFUSED="A refusal";
		public const string WINDOW_SAVED="A window refuses, is filled in and saves";
		public const string WINDOW_NOT_DELETED="A question is answered with Cancel";
		public const string CHANGED_BETWEEN="Somebody else changes the patient first";
		public const string PICTURE_IMPORTED="A picture is imported";
		public const string TWO_AT_ONCE="Two add a procedure to one patient";

		///<summary>For the test that a lost one is found.</summary>
		public const string TWO_AT_ONCE_ONE_LOST="Two add a procedure to one patient, and one is lost";

		///<summary>For the test that such an action is reported and leaves nothing behind.</summary>
		public const string ARRANGE_FAILS="A picture's patient cannot be made";

		public static readonly TrialAction[] Actions=new[] {
			new TrialAction(ARRANGE_FAILS,x => {
				DataCore.NonQ("UPDATE stateabbr SET Description='Elsewhere' LIMIT 1");
				throw new InvalidOperationException("No such row.");
			},x => { }),
			new TrialAction(PROCEDURE_ADDED,ArrangePatient,x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.TP,"",80);
				ProcNoteT.CreateProcNote(patient.PatNum,procedure.ProcNum,Security.CurUser.UserNum,"A made-up note.");
				SecurityLogs.MakeLogEntry(EnumPermType.ProcEdit,patient.PatNum,"Procedure "+procedure.ProcNum+" added.",procedure.ProcNum,DateTime.MinValue);
				Signalods.SetInvalid(InvalidType.TPModule,KeyType.PatNum,patient.PatNum);
				x.SayKey("The new procedure","procedurelog",procedure.ProcNum);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.ProcEdit },
			new TrialAction(PATIENT_CHANGED,ArrangePatient,x => ChangePhone(x,"555-0142")),
			new TrialAction(COMMLOG_DELETED,x => {
				ArrangePatient(x);
				x.Keys["commlog"]=CommlogT.CreateCommlog(x.Keys["patient"],"Called about the visit.",DateTime.Today.AddDays(-1),userNum:Security.CurUser.UserNum).CommlogNum;
			},x => {
				Commlogs.Delete(Commlogs.GetOne(x.Keys["commlog"]));
			}),
			new TrialAction(REFUSED,ArrangePatient,x => throw new ApplicationException("Not allowed.")) { ChangesNothing="it is refused" },
			new TrialAction(WINDOW_SAVED,ArrangePatient,x => {
				x.Windows["FormPharmacyEdit"]=form => {
					Press(form,"butSave_Click");//refused without a name, and the window stays open
					Type(form,"textStoreName","Example Pharmacy");
					Type(form,"textPhone","(503)555-0144");
					Press(form,"butSave_Click");
				};
				using FormPharmacyEdit formPharmacyEdit=new FormPharmacyEdit { PharmacyCur=new Pharmacy { IsNew=true } };
				x.Say("Saved",formPharmacyEdit.ShowDialog());
				x.SayKey("The new pharmacy","pharmacy",formPharmacyEdit.PharmacyCur.PharmacyNum);
			}),
			new TrialAction(WINDOW_NOT_DELETED,x => {
				Pharmacy pharmacy=new Pharmacy { StoreName="Example Pharmacy" };
				x.Keys["pharmacy"]=Pharmacies.Insert(pharmacy);
			},x => {
				x.Answers["Delete this Pharmacy?"]=DialogResult.Cancel;
				x.Windows["FormPharmacyEdit"]=form => Press(form,"butDelete_Click");
				using FormPharmacyEdit formPharmacyEdit=new FormPharmacyEdit { PharmacyCur=Pharmacies.GetOne(x.Keys["pharmacy"]) };
				x.Say("Deleted",formPharmacyEdit.ShowDialog());
			}) { ChangesNothing="Cancel is pressed" },
			new TrialAction(CHANGED_BETWEEN,ArrangePatient,x => {
				x.Say("The phone when saved",Patients.GetPat(x.Keys["patient"]).HmPhone);
				Patient patientOld=(Patient)x.Kept["patient"];
				Patient patient=patientOld.Copy();
				patient.City="Springfield";
				Patients.Update(patient,patientOld);
			}) { Read=x => x.Kept["patient"]=Patients.GetPat(x.Keys["patient"]),Between=x => ChangePhone(x,"555-0143") },
			new TrialAction(PICTURE_IMPORTED,ArrangePatient,x => {
				string path=Path.Combine(x.Folder,"picture.png");
				using(Bitmap bitmap=new Bitmap(8,6)) {
					bitmap.SetPixel(2,2,Color.White);
					bitmap.Save(path,ImageFormat.Png);
				}
				Document document=ImageStore.Import(path,Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum,Patients.GetPat(x.Keys["patient"]));
				x.SayKey("Imported from "+path,"document",document.DocNum);
			}),
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace(TWO_AT_ONCE,ArrangePatient,x => AddProcedure(x,50),x => AddProcedure(x,70),SayProcedures),
			new TrialRace(TWO_AT_ONCE_ONE_LOST,ArrangePatient,x => AddProcedure(x,50),x => {
				if(!DataConnection.GetDatabaseName().EndsWith("_b",StringComparison.Ordinal)) {//only on the second side
					AddProcedure(x,70);
				}
			},SayProcedures),
		};

		private static void SayProcedures(TrialContext trialContext) {
			List<Procedure> listProcedures=Procedures.Refresh(trialContext.Keys["patient"]);
			trialContext.Say("Procedures",listProcedures.Count);
			trialContext.Say("Their fees",listProcedures.Sum(x => x.ProcFee));
		}

		private static void ArrangePatient(TrialContext trialContext) {
			trialContext.Keys["patient"]=PatientT.CreatePatient(lName:"Example",fName:"Robin",phone:"555-0100").PatNum;
		}

		private static void ChangePhone(TrialContext trialContext,string phone) {
			Patient patientOld=Patients.GetPat(trialContext.Keys["patient"]);
			Patient patient=patientOld.Copy();
			patient.HmPhone=phone;
			Patients.Update(patient,patientOld);
		}

		private static void AddProcedure(TrialContext trialContext,double fee) {
			ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["patient"]),"D1110",ProcStat.TP,"",fee);
		}
	}
}
