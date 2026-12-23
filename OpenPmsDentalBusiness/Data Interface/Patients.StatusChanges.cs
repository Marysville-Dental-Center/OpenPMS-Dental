// MA-ROUTE-PAT (docs/specs/api-patients.md, sections 3.1.2 and 3.1.3): changes of a patient's or a family's row that follow from something else than Edit
// Patient, each one save: the status an appointment gives, and the billing type of a family marked in the A/R Manager. Through the OpenPMS API once the
// area is routed; else written here with the recalls and the Audit Trail line, as their windows did.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBase;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness {
	public partial class Patients {
		///<summary>Gives the patient the status that an appointment brings (Prospective, or Patient from Prospective), with their recalls and the Audit Trail line. The
		///patient has the status once it is saved. The window asked first.</summary>
		public static void SaveStatusOfAppointment(Patient patient,PatientStatus patientStatus,PatientStatusReason patientStatusReason) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {
				PatientSaves.SetStatus(patient.PatNum,patientStatus,patientStatusReason);
				patient.PatStatus=patientStatus;
				return;
			}
			(string sender,string source,string lansClass)=GetStatusTexts(patientStatusReason,patientStatus);
			Patient patientOld=patient.Copy();
			patient.PatStatus=patientStatus;
			Update(patient,patientOld);
			UpdateRecalls(patient,patientOld,sender);//SP-RECALL: after the save (the API reads the status)
			SecurityLogs.MakeLogEntry(EnumPermType.PatientEdit,patient.PatNum,Lans.g(lansClass,"Patient's status changed from ")+patientOld.PatStatus.GetDescription()
				+Lans.g(lansClass," to ")+patient.PatStatus.GetDescription()+Lans.g(lansClass,source));
		}

		///<summary>Where the recall's log says the change comes from, the end of the Audit Trail line, and the window its words are translated for.</summary>
		private static (string sender,string source,string lansClass) GetStatusTexts(PatientStatusReason patientStatusReason,PatientStatus patientStatus) {
			bool isProspective=patientStatus==PatientStatus.Prospective;
			switch(patientStatusReason) {
				case PatientStatusReason.OtherAppointments:
					return (isProspective ? "Appointment Module, Patient appointment created in prospective operatory"
						: "Appointment Module, Prospective Patient appointment created in non-prospective operatory",
						" by making an appointment from the Other Appointments window.","FormApptsOther");
				case PatientStatusReason.NewAppointment:
					return ("Appointment Module, New Patient appointment created in prospective operatory"," by creating an appointment in a prospective operatory.","ControlAppt");
				case PatientStatusReason.AppointmentMoved:
					return isProspective ? ("Appointment Module, Appointment moved to prospective operatory"," by moving the patient appointment to a prospective operatory.","ControlAppt")
						: ("Appointment Module, Appointment moved from prospective operatory"," by moving the patient appointment from a prospective operatory.","ControlAppt");
				default:
					throw new ArgumentOutOfRangeException(nameof(patientStatusReason),patientStatusReason,"Not an appointment's.");
			}
		}

		///<summary>The A/R Manager's Mark Excluded and Mark Unsent: every member of the family gets the billing type, with an Audit Trail line for each whose type
		///differed.</summary>
		public static void SetFamilyExcluded(long guarantor,long billingType,bool isExcluded) {
			Meth.NoCheckMiddleTierRole();
			if(PatientCalls.IsRouted()) {
				PatientsManySaves.SetFamilyBillingType(guarantor,billingType,isExcluded);
				return;
			}
			Family family=GetFamily(guarantor);
			UpdateFamilyBillingType(billingType,guarantor);
			for(int i=0;i<family.ListPats.Length;i++) {
				if(family.ListPats[i].BillingType==billingType) {
					continue;
				}
				string logText="Patient billing type changed from '"+Defs.GetName(DefCat.BillingTypes,family.ListPats[i].BillingType)+"' to '"
					+Defs.GetName(DefCat.BillingTypes,billingType)+"' due to the account being marked as "+(isExcluded ? "" : "not ")+"excluded from being sent to "
					+"Transworld from the A/R Manager.";
				SecurityLogs.MakeLogEntry(EnumPermType.PatientBillingEdit,family.ListPats[i].PatNum,logText);
			}
		}

		///<summary>Provider Setup's Reassign through the OpenPMS API (MA-ROUTE-PAT): the patients staff were shown, each with the primary provider they have and the one they
		///saw most. A cancel stops it between two patients (OperationCanceledException).</summary>
		public static void ReassignPrimaryProviders(List<(long patNum,long provNumOld,long provNumNew)> listChanges,CancellationToken cancellationToken) {
			Meth.NoCheckMiddleTierRole();
			PatientsManySaves.ReassignPrimaryProviders(listChanges,cancellationToken);
		}

		///<summary>The Trophy bridge's folder of a patient who has none yet. Returns the one to use: through the OpenPMS API (MA-ROUTE-PAT), the one the patient has when
		///another computer's bridge was first.</summary>
		public static string SetTrophyFolder(Patient patient,string trophyFolder) {
			Meth.NoCheckMiddleTierRole();
			if(!PatientCalls.IsDirect()) {
				patient.TrophyFolder=PatientSaves.SetTrophyFolder(patient.PatNum,trophyFolder);
				return patient.TrophyFolder;
			}
			Patient patientOld=patient.Copy();
			patient.TrophyFolder=trophyFolder;
			Update(patient,patientOld);
			return trophyFolder;
		}

		///<summary>The words for a patient whom the Patient Status tool left alone (setPatientStatuses' codes).</summary>
		private static string GetStatusRefusal(Patient patient,string code) {
			switch(code) {
				case "email_taken":
					return PatientEmailRule.MakeException(patient.Email,patient.PatNum,new InvalidOperationException(code)).Message;
				case "patient_merged":
					return Lans.g(nameof(Automations),"Not allowed to change the status of a merged patient.");
				case "status_changed":
					return Lans.g("FormPatientStatusTool","The status was changed on another computer.");
				default:
					return code;
			}
		}

		private static PatientStatusChangeResult ChangeStatusesRouted(List<Patient> listPatients,PatientStatus patientStatusTo) {
			PatientStatusChangeResult patientStatusChangeResult=new PatientStatusChangeResult();
			foreach(IGrouping<PatientStatus,Patient> grouping in listPatients.GroupBy(x => x.PatStatus)) {//the tool's list has one
				(HashSet<long> hashSetChanged,Dictionary<long,string> dictRefused)=PatientsManySaves.SetStatuses(grouping.Select(x => x.PatNum),
					grouping.Key,patientStatusTo);
				foreach(Patient patientOld in grouping) {
					if(dictRefused.TryGetValue(patientOld.PatNum,out string? code)) {
						patientStatusChangeResult.ListRefused.Add((patientOld,GetStatusRefusal(patientOld,code)));
					}
					else if(hashSetChanged.Contains(patientOld.PatNum)) {
						Patient patient=patientOld.Copy();
						patient.PatStatus=patientStatusTo;
						patientStatusChangeResult.ListPatientsChanged.Add(patient);
					}
				}
			}
			return patientStatusChangeResult;
		}
	}
}
