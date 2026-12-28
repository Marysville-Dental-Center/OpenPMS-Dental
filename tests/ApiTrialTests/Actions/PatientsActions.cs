// The patients and family area (docs/specs/api-patients.md; port note MA-ROUTE-PAT). First an ordinary day at the front desk, then the rest until every operation is called.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using UnitTestsWeb;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class PatientsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region A new patient and family
			new TrialAction("A new patient is added and Edit Patient saved",x => { },x => {
				Patient patient=Patients.StartNewPatient("Newcomer","Alex",DateTime.Today.AddYears(-30),PrefC.GetLong(PrefName.PracticeDefaultProv),Rows.CLINIC,"Created from Select Patient window.");
				x.SayKey("The new patient","patient",patient.PatNum);
				EditPatient(x,patient,true,form => {
					Type(form,"textHmPhone","(503)555-0145");
					Type(form,"textAddress","12 Example Street");
					Type(form,"textCity","Salem");
				});
			}) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A new patient is given up",x => { },x => {
				Patient patient=Patients.StartNewPatient("Newcomer","Sam",DateTime.Today.AddYears(-30),PrefC.GetLong(PrefName.PracticeDefaultProv),Rows.CLINIC,"Created from Select Patient window.");
				EditPatient(x,patient,true,form => Type(form,"textCity","Salem"),"");
			}) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A child is added to the family",Arrange,x => {
				Patient patient=Patients.StartFamilyMember(GetPatient(x,"patient"));
				x.SayKey("The new member","patient",patient.PatNum);
				EditPatient(x,patient,true,form => {
					Type(form,"textFName","Kim");
					Get<OpenPmsDental.UI.ODDatePicker>(form,"odDatePickerBirthDate").SetDateTime(DateTime.Today.AddYears(-9));
				});
			}) { Permission=EnumPermType.PatientEdit },
			#endregion A new patient and family

			#region Changes
			new TrialAction("The address of the whole family is changed",ArrangeFamily,x => EditPatient(x,GetPatient(x,"patient"),false,form => Type(form,"textAddress","99 Another Road"))) {
				Permission=EnumPermType.PatientEdit },
			new TrialAction("The guarantor is changed",ArrangeFamily,x => {
				Patient patient=GetPatient(x,"member");
				x.Say("Done",Patients.MakeGuarantor(Patients.GetFamily(patient.PatNum),patient));
			}) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A member moves to a family of their own",ArrangeFamily,x => x.Say("Done",Patients.MoveToNewFamily(GetPatient(x,"member")))) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A member moves to another family",ArrangeTwoFamilies,x => x.Say("Done",Patients.MoveToFamily(GetPatient(x,"member"),GetPatient(x,"other")))) {
				Permission=EnumPermType.PatientEdit },
			new TrialAction("Two families become one",ArrangeTwoFamilies,x => x.Say("Done",Patients.MoveGuarantorToFamily(GetPatient(x,"other"),new List<Patient>(),GetPatient(x,"patient")))) {
				Permission=EnumPermType.PatientEdit },
			new TrialAction("A member is deleted",ArrangeFamily,x => x.Say("Done",Patients.DeleteFromFamily(GetPatient(x,"member")))) { Permission=EnumPermType.PatientEdit },
			new TrialAction("The medical note and the family's financial note are written",ArrangeFamily,x => {
				Patient patient=GetPatient(x,"member");
				PatientNote patientNoteOld=PatientNotes.Refresh(patient.PatNum,patient.Guarantor);
				PatientNote patientNote=patientNoteOld.Copy();
				patientNote.Medical="Takes no medication.";
				patientNote.FamFinancial="Pays at the visit.\r\nAsk for the new address.";
				PatientNotes.Update(patientNote,patientNoteOld,patient.Guarantor);
			}) { Permission=EnumPermType.FamilyModule },
			#endregion Changes

			#region Beside the patient's row
			new TrialAction("A pop-up is added",ArrangeFamily,x => {
				Popup popup=new Popup { PatNum=x.Keys["patient"],Description="Ask about the new address.",PopupLevel=EnumPopupLevel.Family,UserNum=Security.CurUser.UserNum };
				Popups.Insert(popup);
				x.SayKey("The pop-up","popup",popup.PopupNum);
			}),
			new TrialAction("A pop-up is disabled",x => {
				ArrangeFamily(x);
				x.Keys["popup"]=Popups.Insert(new Popup { PatNum=x.Keys["patient"],Description="Ask about the new address.",PopupLevel=EnumPopupLevel.Family,UserNum=Security.CurUser.UserNum });
			},x => {
				Popup popup=Popups.GetForFamily(GetPatient(x,"patient")).Single(y => y.PopupNum==x.Keys["popup"]);
				Popup popupOld=popup.Copy();
				popup.DateTimeDisabled=DateTime.Today;//as Edit Popup writes it; IsDisabled is of versions before the date
				Popups.SaveChanges(popup,popupOld);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The whole family may not schedule",ArrangeFamily,x => PatRestrictions.InsertForFam(Patients.GetFamily(x.Keys["patient"]),PatRestrict.ApptSchedule).ForEach(y => {
				PatRestrictions.InsertPatRestrictApptChangeSecurityLog(y,isPatRestrictedOld:false,isPatRestrictedNew:true);//as the A/R Manager; the API writes the line itself
				x.SayKey("Restricted","patient",y);
			})) { Permission=EnumPermType.Billing },//the A/R Manager opens with it and asks for no other
			new TrialAction("A member may schedule again",x => {
				ArrangeFamily(x);
				PatRestrictions.InsertForFam(Patients.GetFamily(x.Keys["patient"]),PatRestrict.ApptSchedule);
			},x => {
				PatRestrictions.RemovePatRestriction(x.Keys["member"],PatRestrict.ApptSchedule);
				PatRestrictions.InsertPatRestrictApptChangeSecurityLog(x.Keys["member"],isPatRestrictedOld:true,isPatRestrictedNew:false);
			}) { Permission=EnumPermType.PatientApptRestrict,User=TrialUser.Administrator },
			new TrialAction("A referral source is attached",ArrangeReferral,x => {
				RefAttach refAttach=new RefAttach { PatNum=x.Keys["patient"],ReferralNum=x.Keys["referral"],RefType=ReferralType.RefFrom,RefDate=DateTime.Today };
				refAttach.ItemOrder=RefAttaches.Refresh(refAttach.PatNum).Select(y => y.ItemOrder+1).DefaultIfEmpty(0).Max();//as the window of the patient's referrals
				RefAttaches.Insert(refAttach);
				RefAttaches.MakeAddLogEntry(refAttach.PatNum,"Referred From "+Referrals.GetNameFL(refAttach.ReferralNum));
				x.SayKey("Attached","refattach",refAttach.RefAttachNum);
			}) { Permission=EnumPermType.RefAttachAdd },
			new TrialAction("The note of an attached referral is changed",ArrangeAttached,x => {
				RefAttach refAttach=RefAttaches.GetOne(x.Keys["refattach"]);
				RefAttach refAttachOld=refAttach.Copy();
				refAttach.Note="Came by a friend.";
				x.Say("Changed",RefAttaches.UpdateAsUser(refAttach,refAttachOld));
			}) { Permission=EnumPermType.RefAttachAdd },
			new TrialAction("A referral is taken off",ArrangeAttached,x => {
				RefAttach refAttach=RefAttaches.GetOne(x.Keys["refattach"]);
				RefAttaches.Delete(refAttach);
				if(OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect()) {//as Edit Referral Attachment
					SecurityLogs.MakeLogEntry(EnumPermType.RefAttachDelete,refAttach.PatNum,"Referral attachment deleted for "+Referrals.GetNameFL(refAttach.ReferralNum));
				}
			}) { Permission=EnumPermType.RefAttachDelete },
			new TrialAction("A patient field is filled",ArrangePatientField,
				x => PatFields.Insert(new PatField { PatNum=x.Keys["patient"],FieldName=FIELD,FieldValue="Green" })) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A patient field is changed",ArrangePatientFieldFilled,x => {
				PatField patField=PatFields.Refresh(x.Keys["patient"]).Single();
				PatField patFieldOld=patField.Copy();
				patField.FieldValue="Blue";
				PatFields.Update(patField,patFieldOld);
				PatFields.MakeEditLogEntry(patFieldOld,patField);//as the window; the API writes the line itself
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("A patient field is emptied",ArrangePatientFieldFilled,x => {
				PatField patField=PatFields.Refresh(x.Keys["patient"]).Single();
				PatFields.Delete(patField);
				PatFields.MakeDeleteLogEntry(patField);
			}) { Permission=EnumPermType.FamilyModule },
			new TrialAction("The billing type of the family is changed",ArrangeFamily,
				x => Patients.SetFamilyExcluded(x.Keys["patient"],Defs.GetDefsForCategory(DefCat.BillingTypes,true).Last().DefNum,true)) { Permission=EnumPermType.PatientBillingEdit },
			new TrialAction("A super family is started",ArrangeTwoFamilies,x => x.Say("Done",Patients.StartSuperFamily(GetPatient(x,"patient")))) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A family joins a super family",ArrangeSuperFamily,x => x.Say("Done",Patients.AddToSuperFamily(GetPatient(x,"other"),x.Keys["patient"],false))) {
				Permission=EnumPermType.PatientEdit },
			new TrialAction("A family leaves the super family",x => {
				ArrangeSuperFamily(x);
				Patients.AddToSuperFamily(GetPatient(x,"other"),x.Keys["patient"],false);
			},x => x.Say("Done",Patients.RemoveFromSuperFamily(Patients.GetFamily(x.Keys["other"]),GetPatient(x,"other")))) { Permission=EnumPermType.PatientEdit },
			new TrialAction("A super family is disbanded",ArrangeSuperFamily,x => x.Say("Done",Patients.DisbandSuperFamilyOf(GetPatient(x,"patient")))) { User=TrialUser.Administrator,Permission=EnumPermType.SuperFamilyDisband },
			new TrialAction("A clone is made",Arrange,x => x.SayKey("The clone","patient",MakeClone(x).PatNum)) { Permission=EnumPermType.PatientEdit },
			new TrialAction("The link to a clone is broken",x => {
				Arrange(x);
				MakeClone(x);
			},x => x.Say("Done",Patients.BreakClones(GetPatient(x,"patient")))) { Permission=EnumPermType.PatientEdit },
			#endregion Beside the patient's row

			#region Old rows
			new TrialAction("The city of an old row is changed",x => { },x => {
				Patient patientOld=Patients.GetPat(x.Keys["patient"]);
				Patient patient=patientOld.Copy();
				patient.City=patient.PatStatus==PatientStatus.Deleted ? "City of a deleted chart" : "City of "+x.Kind;//PAT 27: only these are refused
				x.Say("Changed",Patients.Update(patient,patientOld));
				Patients.InsertAddressChangeSecurityLogEntry(patientOld,patient);//as Edit Patient; the API writes the line itself
				ServedBefore.DisableRecalls(patient,"Edit Patient Window");
			}) { Permission=EnumPermType.PatientEdit,KindsOf="patient" },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two save one patient, each another field",Arrange,x => Change(x,y => y.City="Springfield"),x => Change(x,y => y.HmPhone="555-0146"),x => {
				Patient patient=GetPatient(x,"patient");
				x.Say("City",patient.City);
				x.Say("Phone",patient.HmPhone);
			}) { Permission=EnumPermType.PatientEdit },
			//The action of the same check, which comes before the races, has put the old rows right: here the check finds the patient of the race alone.
			new TrialRace("A patient is saved while Database Maintenance gives them the provider that is missing",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE patient SET PriProv=0 WHERE PatNum="+POut.Long(x.Keys["patient"]));
			},x => Change(x,y => y.City="Springfield"),x => MaintenanceActions.Fix(x,nameof(DatabaseMaintenances.PatientPriProvMissing)),x => {
				Patient patient=GetPatient(x,"patient");
				x.Say("City",patient.City);
				x.Say("Has a provider",patient.PriProv!=0);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
		};

		#region Rows
		private const string FIELD="Favourite colour";

		private static void Arrange(TrialContext trialContext) {
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeFamily(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["member"]=Rows.NewPatient(fName:"Jamie",guarantor:trialContext.Keys["patient"]).PatNum;
		}

		private static void ArrangeTwoFamilies(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["other"]=Rows.NewPatient("Another","Chris").PatNum;
		}

		private static void ArrangeSuperFamily(TrialContext trialContext) {
			ArrangeTwoFamilies(trialContext);
			Patients.StartSuperFamily(GetPatient(trialContext,"patient"));
		}

		private static void ArrangeReferral(TrialContext trialContext) {
			Arrange(trialContext);
			trialContext.Keys["referral"]=ReferralT.CreateReferralWithoutRefAttach(0,fName:"Casey",lName:"Sample").ReferralNum;
		}

		private static void ArrangeAttached(TrialContext trialContext) {
			ArrangeReferral(trialContext);
			trialContext.Keys["refattach"]=RefAttaches.Insert(new RefAttach { PatNum=trialContext.Keys["patient"],ReferralNum=trialContext.Keys["referral"],RefType=ReferralType.RefFrom,
				RefDate=DateTime.Today });
		}

		private static void ArrangePatientField(TrialContext trialContext) {
			Arrange(trialContext);
			PatFieldDefT.UpsertPatFieldDef(FIELD,PatFieldType.Text);
		}

		private static void ArrangePatientFieldFilled(TrialContext trialContext) {
			ArrangePatientField(trialContext);
			PatFields.Insert(new PatField { PatNum=trialContext.Keys["patient"],FieldName=FIELD,FieldValue="Green" });
		}

		private static Patient MakeClone(TrialContext trialContext) {
			Patient patient=GetPatient(trialContext,"patient");
			return Patients.AddClone(patient,Patients.GetFamily(patient.PatNum),new List<InsPlan>(),new List<InsSub>(),new List<Benefit>(),patient.PriProv,patient.ClinicNum)!;
		}

		private static Patient GetPatient(TrialContext trialContext,string name) {
			return Patients.GetPat(trialContext.Keys[name]);
		}
		#endregion Rows

		#region Clicks
		private static void Change(TrialContext trialContext,Action<Patient> action) {
			Patient patientOld=GetPatient(trialContext,"patient");
			Patient patient=patientOld.Copy();
			action(patient);
			Patients.Update(patient,patientOld);
			Patients.InsertAddressChangeSecurityLogEntry(patientOld,patient);//as Edit Patient; the API writes the line itself
		}

		///<summary>Edit Patient. close: the button pressed at the end, "" to close the window without saving.</summary>
		private static void EditPatient(TrialContext trialContext,Patient patient,bool isNew,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[nameof(FormPatientEdit)]=form => {
				action(form);
				if(close!="") {
					Press(form,close);
				}
			};
			using FormPatientEdit formPatientEdit=new FormPatientEdit { Patient=patient,Family=Patients.GetFamily(patient.PatNum),IsNew=isNew };
			trialContext.Say("Closed with",formPatientEdit.ShowDialog());
		}
		#endregion Clicks
	}
}
