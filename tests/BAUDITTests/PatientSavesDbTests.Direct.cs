// MA-ROUTE-PAT (docs/port-notes/MA-ROUTE-PAT.md): the saves that were taken out of their windows for the OpenPMS API, with the area off, on the scratch database: what
// they write is what the windows wrote: the row, the lines of the Audit Trail, the archived copy of a popup, a referral with its clinics. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace BAUDITTests {
	public partial class PatientSavesDbTests {
		private static string LogOf(EnumPermType permType,long patNum) {
			return Scalar("SELECT COALESCE(GROUP_CONCAT(LogText ORDER BY SecurityLogNum SEPARATOR '|'),'') FROM securitylog WHERE PermType="+(int)permType+" AND PatNum="+patNum);
		}

		[TestMethod]
		public void Direct_StatusOfAnAppointment_WithTheWindowsLine() {
			Patient patient=AddPatient();
			Patients.SaveStatusOfAppointment(patient,PatientStatus.Prospective,PatientStatusReason.OtherAppointments);
			Assert.AreEqual(PatientStatus.Prospective,patient.PatStatus);
			Patients.SaveStatusOfAppointment(patient,PatientStatus.Patient,PatientStatusReason.AppointmentMoved);
			Assert.AreEqual("0",Scalar("SELECT PatStatus FROM patient WHERE PatNum="+patient.PatNum));
			StringAssert.EndsWith(LogOf(EnumPermType.PatientEdit,patient.PatNum),
				"Patient's status changed from Patient to Prospective by making an appointment from the Other Appointments window."
				+"|Patient's status changed from Prospective to Patient by moving the patient appointment from a prospective operatory.");
		}

		[TestMethod]
		public void Direct_NewFamilyMember_Started_AndGivenUp() {
			Patient patient=AddPatient();
			Patient patientNew=Patients.StartFamilyMember(patient);
			Assert.AreEqual("4,"+patient.PatNum,Scalar("SELECT CONCAT(PatStatus,',',Guarantor) FROM patient WHERE PatNum="+patientNew.PatNum));
			Assert.AreEqual("Created from Family Module Add button.",LogOf(EnumPermType.PatientCreate,patientNew.PatNum));
			RefAttaches.Insert(new RefAttach { PatNum=patientNew.PatNum,ReferralNum=1,ItemOrder=1 });
			Patients.CancelNewPatient(patientNew,patientNew.Copy(),"Canceled creating new patient. Deleting patient record.");
			Assert.AreEqual("4,"+patientNew.PatNum,Scalar("SELECT CONCAT(PatStatus,',',Guarantor) FROM patient WHERE PatNum="+patientNew.PatNum));
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM refattach WHERE PatNum="+patientNew.PatNum));
			StringAssert.EndsWith(LogOf(EnumPermType.PatientEdit,patientNew.PatNum),"Canceled creating new patient. Deleting patient record.");
		}

		[TestMethod]
		public void Direct_FamilyMarkedInTheArManager_GetsTheBillingType() {
			Patient patient=AddPatient();
			Patient patientMember=AddPatient(patient.PatNum);
			Patients.SetFamilyExcluded(patient.PatNum,987654,isExcluded:true);
			Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM patient WHERE Guarantor="+patient.PatNum+" AND BillingType=987654"));
			StringAssert.EndsWith(LogOf(EnumPermType.PatientBillingEdit,patientMember.PatNum),"due to the account being marked as excluded from being sent to Transworld from the A/R Manager.");
			Patients.SetFamilyExcluded(patient.PatNum,987654,isExcluded:true);
			Assert.IsFalse(LogOf(EnumPermType.PatientBillingEdit,patient.PatNum).Contains('|'),"No second line for a type they have.");
		}

		[TestMethod]
		public void Direct_PopupChanged_KeepsTheOldTextAsAnArchivedCopy() {
			Patient patient=AddPatient();
			Popup popup=new Popup { PatNum=patient.PatNum,Description="Call first.",UserNum=5,PopupLevel=EnumPopupLevel.Patient };
			Popups.Insert(popup);
			Popup popupOld=popup.Copy();
			popup.PopupLevel=EnumPopupLevel.Family;
			Popups.SaveChanges(popup,popupOld);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM popup WHERE PopupNumArchive="+popup.PopupNum));
			popupOld=popup.Copy();
			popup.Description="Text first.";
			Popups.SaveChanges(popup,popupOld);
			Assert.AreEqual("Call first.,5,1",Scalar("SELECT CONCAT(Description,',',UserNum,',',IsArchived) FROM popup WHERE PopupNumArchive="+popup.PopupNum));
			Assert.AreEqual("Text first.,1,0",Scalar("SELECT CONCAT(Description,',',UserNum,',',IsArchived) FROM popup WHERE PopupNum="+popup.PopupNum));
		}

		[TestMethod]
		public void Direct_Referral_SavedWithItsClinics_AndDeleted() {
			Referral referral=new Referral { LName="Direct",FName="Sample" };
			Referrals.Save(referral,null,new List<long> { 1,2 },new List<long>(),new List<Commlog>(),false,() => false);
			Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM referralcliniclink WHERE ReferralNum="+referral.ReferralNum));
			Referral referralOld=referral.Copy();
			referral.City="Sampletown";
			Referrals.Save(referral,referralOld,new List<long> { 2 },new List<long> { 1,2 },new List<Commlog>(),false,() => false);
			Assert.AreEqual("Sampletown,1",Scalar("SELECT CONCAT(City,',',(SELECT COUNT(*) FROM referralcliniclink l WHERE l.ReferralNum=r.ReferralNum)) FROM referral r WHERE ReferralNum="
				+referral.ReferralNum));
			Referrals.DeleteWithCommlogs(referral);
			Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM referral WHERE ReferralNum="+referral.ReferralNum));
			Assert.AreEqual("Referral 'Direct, Sample' edited|Referral 'Direct, Sample' deleted",Scalar("SELECT GROUP_CONCAT(LogText ORDER BY SecurityLogNum SEPARATOR '|') FROM securitylog "
				+"WHERE PermType="+(int)EnumPermType.ReferralEdit+" AND LogText LIKE '%Direct, Sample%'"));
		}

		[TestMethod]
		public void Direct_DefaultRelationships_TakeThePlaceOfThoseThere() {
			Patient patientMother=AddPatient();
			Patient patientChild=AddPatient(patientMother.PatNum);
			foreach(Patient patient in new[] { patientMother,patientChild }) {
				Patient patientOld=patient.Copy();
				patient.Gender=PatientGender.Female;
				patient.Position=patient==patientChild ? PatientPosition.Child : PatientPosition.Married;
				Patients.Update(patient,patientOld);
			}
			Guardians.Insert(new Guardian { PatNumChild=patientChild.PatNum,PatNumGuardian=patientMother.PatNum,Relationship=GuardianRelationship.Stepmother });
			Assert.IsTrue(Patients.SetDefaultRelationships(patientMother,Patients.GetFamily(patientMother.PatNum),PatientPosition.Married).IsSuccess);
			Assert.AreEqual((int)GuardianRelationship.Mother+",1",Scalar("SELECT GROUP_CONCAT(CONCAT(Relationship,',',IsGuardian)) FROM guardian WHERE PatNumChild="+patientChild.PatNum));
			Assert.AreEqual("1",Scalar("SELECT COUNT(*) FROM guardian WHERE PatNumChild="+patientMother.PatNum));
		}
	}
}
