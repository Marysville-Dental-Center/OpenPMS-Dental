// Parts of patient and family saves taken out of their windows so they can be tested (docs/port-notes/BUGS-PATIENTS.md): a new family member,
// the appointments deleted with a patient set to Deceased, a deleted patient who gets an appointment, and the Patient Status tool.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	///<summary>What Patients.ChangeStatuses did with the patients it was given.</summary>
	public class PatientStatusChangeResult {
		///<summary>The patients changed and saved, with their new status.</summary>
		public List<Patient> ListPatientsChanged=new List<Patient>();
		///<summary>The patients left as they were, each with the reason in words for staff.</summary>
		public List<(Patient patient,string reason)> ListRefused=new List<(Patient patient,string reason)>();
	}

	public partial class Patients {
		///<summary>The patient the Family module's Add button inserts before Edit Patient opens on it. It is in the family from the start (guarantor
		///and super family), so Edit Patient's "same for family" boxes, relationships and HL7 message know the family; its status is Deleted until it is
		///saved, so a window that never closed leaves nothing in the lists. Phones are copied, never the e-mail address (UNIQUE-EMAIL: each patient has
		///their own). patientGuarantor is the family's guarantor. Not inserted here.</summary>
		public static Patient GetNewFamilyMember(Patient patient,Patient patientGuarantor,bool isPriProvLeftToSelect) {
			Meth.NoCheckMiddleTierRole();
			Patient patientNew=new Patient();
			patientNew.LName=patient.LName;
			patientNew.PatStatus=PatientStatus.Deleted;
			patientNew.Gender=PatientGender.Unknown;
			patientNew.Address=patient.Address;
			patientNew.Address2=patient.Address2;
			patientNew.City=patient.City;
			patientNew.State=patient.State;
			patientNew.Zip=patient.Zip;
			patientNew.HmPhone=patient.HmPhone;
			patientNew.WirelessPhone=patient.WirelessPhone;
			patientNew.WkPhone=patient.WkPhone;
			patientNew.TxtMsgOk=patient.TxtMsgOk;
			patientNew.ShortCodeOptIn=patient.ShortCodeOptIn;
			patientNew.CreditType=patient.CreditType;
			if(!isPriProvLeftToSelect) {
				patientNew.PriProv=patient.PriProv;
			}
			patientNew.SecProv=patient.SecProv;
			patientNew.FeeSched=patient.FeeSched;
			patientNew.BillingType=patient.BillingType;
			patientNew.AddrNote=patient.AddrNote;
			patientNew.ClinicNum=patient.ClinicNum;//this is probably better in case they don't have user.ClinicNums set.
			patientNew.Guarantor=patient.Guarantor;
			if(patientGuarantor.SuperFamily!=0) {
				patientNew.SuperFamily=patient.SuperFamily;
			}
			return patientNew;
		}

		///<summary>Select Patient's Add: the row of a new patient, with the status Deleted until Edit Patient saves it; their own guarantor, with the billing type of the
		///clinic.</summary>
		public static Patient StartNewPatient(string lName,string fName,DateTime birthdate,long priProv,long clinicNum,string logText) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return PatientSaves.StartFromSelectPatient(CreateNewPatientNameHelper(lName),CreateNewPatientNameHelper(fName),birthdate,priProv,clinicNum);
			}
			return CreateNewPatient(lName,fName,birthdate,priProv,clinicNum,logText,patStatus:PatientStatus.Deleted);
		}

		///<summary>The Family module's Add: the row of a new member of the patient's family (GetNewFamilyMember), with its Audit Trail line.</summary>
		public static Patient StartFamilyMember(Patient patient) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return PatientSaves.StartFromFamilyModule(patient.PatNum);
			}
			Patient patientNew=GetNewFamilyMember(patient,GetPat(patient.Guarantor),PrefC.GetBool(PrefName.PriProvDefaultToSelectProv));
			Insert(patientNew,false);
			SecurityLogs.MakeLogEntry(EnumPermType.PatientCreate,patientNew.PatNum,"Created from Family Module Add button.");
			CustReference custReference=new CustReference();
			custReference.PatNum=patientNew.PatNum;
			CustReferences.Insert(custReference);
			return patientNew;
		}

		///<summary>Edit Patient of a new patient, closed without a save: the referrals attached meanwhile go, and the chart leaves the family with the status Deleted.
		///patientOld is the row as it was made; what was typed before the cancel is not saved.</summary>
		public static void CancelNewPatient(Patient patient,Patient patientOld,string logText) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				PatientSaves.CancelNew(patient.PatNum);
				patient.SuperFamily=0;
				return;
			}
			List<RefAttach> listRefAttaches=RefAttaches.GetRefAttaches(new List<long> { patient.PatNum });
			for(int i=0;i<listRefAttaches.Count;i++) {
				RefAttaches.Delete(listRefAttaches[i]);
			}
			if(patientOld.SuperFamily!=0) {
				Patient patientCanceled=patientOld.Copy();
				patientCanceled.SuperFamily=0;
				Update(patientCanceled,patientOld);
				patient.SuperFamily=0;
			}
			Delete(patient);
			SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,patient.PatNum,logText);
		}

		///<summary>MA-ROUTE-PAT: Add Family's members through the OpenPMS API, the guarantor first, with null for an empty line of the window. Each has the family's address,
		///note and home phone. The window asked about duplicates. saved: the window. Returns them as added, in the
		///same places.</summary>
		public static Patient?[] AddFamily(object saved,Patient?[] arrayPatients,long referralNum,long commlogNum,bool isSavedWithRequiredFieldsMissing) {
			Meth.NoCheckMiddleTierRole();
			return Api.PatientsArea.FamilySaves.AddFamily(saved,arrayPatients,referralNum,commlogNum,isSavedWithRequiredFieldsMissing);
		}

		///<summary>MA-ROUTE-PAT: Edit Patient's save through the OpenPMS API, and after it what is still the program's own: the appointments staff agreed to delete, the
		///HL7 message, and this computer's list of referrals. funcAsk: PatientEditRouted.Save. Returns the text of the HL7 message ("" for none).</summary>
		public static string SavePatientEditRouted(PatientEditRequest patientEditRequest,Func<Api.ApiException,bool> funcAsk,Func<List<long>?> funcGetAptNumsToDelete) {
			Meth.NoCheckMiddleTierRole();
			PatientEditRouted.Save(patientEditRequest,funcAsk);
			Patient patient=patientEditRequest.Patient;
			DeleteConfirmedFutureAppts(patient.PatNum,funcGetAptNumsToDelete());
			if(Referrals.GetExists(x => x.PatNum==patient.PatNum)) {
				Referrals.RefreshCache();//The patient's referral source follows them.
			}
			string messageHL7=SendAdtHL7(patient,patientEditRequest.IsNew,isHiddenFilled:true);
			if(!patientEditRequest.IsNew) {
				ODEvent.Fire(ODEventType.Patient,patient);
			}
			return messageHL7;
		}

		///<summary>The future scheduled appointments that a refused save of Edit Patient asks about (future_appointments), by their time: as the answer has them. From the database for an OpenPMS API that
		///does not say them yet.</summary>
		public static List<(long AptNum,DateTime AptDateTime)> GetFutureAppts(long patNum,Api.ApiException apiException) {
			Meth.NoCheckMiddleTierRole();
			if(apiException.FutureAppointments.Count>0) {
				return apiException.FutureAppointments.Select(x => (x.AptNum,Api.PracticeClock.FromApi(x.AptDateTime))).OrderBy(x => x.Item2).ToList();
			}
			return Appointments.GetFutureSchedApts(patNum).Select(x => (x.AptNum,x.AptDateTime)).ToList();
		}

		///<summary>Deletes the future scheduled appointments staff agreed to delete, after the patient was saved as Deceased. One that was completed,
		///moved to the past, unscheduled or deleted since the question is left as it is. Null or empty: nothing.</summary>
		public static void DeleteConfirmedFutureAppts(long patNum,List<long>? listAptNums) {
			Meth.NoCheckMiddleTierRole();
			if(listAptNums==null || listAptNums.Count==0) {
				return;
			}
			List<Appointment> listAppointments=(PatientEditReads.IsOn() ? PatientEditReads.GetFutureSchedApts(patNum) : Appointments.GetFutureSchedApts(patNum)).FindAll(x => listAptNums.Contains(x.AptNum));
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {//MA-ROUTE-APPT
				Api.AppointmentsArea.AppointmentSaves.Delete(listAppointments.Select(x => x.AptNum).ToList(),Api.AppointmentsArea.AppointmentDeletePlace.PatientDeceased);
				return;
			}
			for(int i=0;i<listAppointments.Count;i++) {
				Appointments.Delete(listAppointments[i].AptNum,true);
			}
		}

		///<summary>A patient whom another user deleted while an appointment was made for them becomes Archived, so the appointment keeps a patient.
		///Only the status is written. True when it was changed; false when the patient is not deleted.</summary>
		public static bool ArchiveDeletedPatient(long patNum) {
			Meth.NoCheckMiddleTierRole();
			Patient patientOld=GetPat(patNum);
			if(patientOld==null || patientOld.PatStatus!=PatientStatus.Deleted) {
				return false;
			}
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT: with its line in the Audit Trail
				PatientSaves.SetStatus(patNum,PatientStatus.Archived,PatientStatusReason.AppointmentForDeleted);
				return true;
			}
			Patient patient=patientOld.Copy();
			patient.PatStatus=PatientStatus.Archived;
			return Update(patient,patientOld);
		}

		///<summary>The Patient Status tool: gives each patient the status, one after the other, each with its recalls and its Audit Trail line
		///(logText) before the next. A patient whose e-mail address is on another patient's chart cannot come under the e-mail rule
		///(UNIQUE-EMAIL): that patient is left as it was, with the rule's message as the reason, and the others go on.</summary>
		public static PatientStatusChangeResult ChangeStatuses(List<Patient> listPatients,PatientStatus patientStatusTo,string sender,string logText) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				return ChangeStatusesRouted(listPatients,patientStatusTo);
			}
			PatientStatusChangeResult patientStatusChangeResult=new PatientStatusChangeResult();
			for(int i=0;i<listPatients.Count;i++) {
				Patient patientOld=listPatients[i];
				Patient patient=patientOld.Copy();
				patient.PatStatus=patientStatusTo;
				string reason=PatientEmailRule.GetSaveProblem(patient.Email,patient.PatNum,patient.PatStatus);
				if(reason=="") {
					try {
						Update(patient,patientOld);
					}
					catch(ODException ex) {//another computer saved the address since the check: Update's own message
						reason=ex.Message;
					}
				}
				if(reason!="") {
					patientStatusChangeResult.ListRefused.Add((patientOld,reason));
					continue;
				}
				SecurityLogs.MakeLogEntry(EnumPermType.SecurityAdmin,patient.PatNum,logText);
				UpdateRecalls(patient,patientOld,sender);//SP-RECALL: after the save (the API reads the status)
				patientStatusChangeResult.ListPatientsChanged.Add(patient);
			}
			return patientStatusChangeResult;
		}
	}
}
