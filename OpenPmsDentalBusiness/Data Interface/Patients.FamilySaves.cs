// Parts of patient and family saves taken out of their windows so they can be tested (docs/port-notes/BUGS-PATIENTS.md): a new family member,
// the appointments deleted with a patient set to Deceased, a deleted patient who gets an appointment, and the Patient Status tool.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase;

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

		///<summary>Deletes the future scheduled appointments staff agreed to delete, after the patient was saved as Deceased. One that was completed,
		///moved to the past, unscheduled or deleted since the question is left as it is. Null or empty: nothing.</summary>
		public static void DeleteConfirmedFutureAppts(long patNum,List<long>? listAptNums) {
			Meth.NoCheckMiddleTierRole();
			if(listAptNums==null || listAptNums.Count==0) {
				return;
			}
			List<Appointment> listAppointments=Appointments.GetFutureSchedApts(patNum).FindAll(x => listAptNums.Contains(x.AptNum));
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
			Patient patient=patientOld.Copy();
			patient.PatStatus=PatientStatus.Archived;
			return Update(patient,patientOld);
		}

		///<summary>The Patient Status tool: gives each patient the status, one after the other, each with its recalls and its Audit Trail line
		///(logText) before the next. A patient whose e-mail address is on another patient's chart cannot come under the e-mail rule
		///(UNIQUE-EMAIL): that patient is left as it was, with the rule's message as the reason, and the others go on.</summary>
		public static PatientStatusChangeResult ChangeStatuses(List<Patient> listPatients,PatientStatus patientStatusTo,string sender,string logText) {
			Meth.NoCheckMiddleTierRole();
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
