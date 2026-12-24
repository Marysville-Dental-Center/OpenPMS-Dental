// Whose an HL7 message is, one rule for every reader of messages (docs/specs/api-hl7.md, section 8, bugs 25, 31, 36, 42 and 44): a chart merged into another stands for that patient, a deleted one is never
// used, a clone and its original are one patient, and of two patients with one name and birth date neither is taken.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.HL7 {
	public static class HL7PatientFinder {
		///<summary>The patient with this number, or the one its chart was merged into, whatever the status of the chart merged from.  Null when there is none, and when the chart was deleted (isDeleted), which
		///cannot be opened: nobody would see what a message puts there.</summary>
		public static Patient? GetPat(long patNum,out bool isDeleted) {
			isDeleted=false;
			if(patNum<=0) {
				return null;
			}
			long patNumInto=PatientLinks.GetPatNumMergedInto(patNum);
			Patient? patient=Patients.GetPat(patNumInto>0 ? patNumInto : patNum);
			if(patient==null) {
				return null;
			}
			isDeleted=patient.PatStatus==PatientStatus.Deleted;
			return isDeleted ? null : patient;
		}

		public static Patient? GetPat(long patNum) {
			return GetPat(patNum,out bool _);
		}

		///<summary>The patient with this chart number, as GetPat.  When several charts have it, one that is no old chart (merged into another) comes first; isDeleted only when no other has it.</summary>
		public static Patient? GetPatByChartNumber(string? chartNumber,out bool isDeleted) {
			isDeleted=false;
			if(string.IsNullOrEmpty(chartNumber)) {
				return null;
			}
			Patient? patientMerged=null;
			foreach(long patNum in Patients.GetPatNumsByChartNumber(chartNumber)) {
				Patient? patient=GetPat(patNum,out bool isDeletedCur);
				if(patient!=null && patient.PatNum==patNum) {
					isDeleted=false;
					return patient;
				}
				isDeleted|=isDeletedCur;
				patientMerged??=patient;
			}
			isDeleted&=patientMerged==null;
			return patientMerged;
		}

		///<summary>The patients with this name and birth date, each once: none, one, or several, and then it is not known whose the message is.  A clone counts as its original, who gets the message, unless the
		///original is archived or deleted.</summary>
		public static List<Patient> GetPatsByNameAndBirthday(string? lName,string? fName,DateTime birthdate) {
			List<Patient> listPatients=new List<Patient>();
			foreach(long patNum in Patients.GetListPatNumsByNameAndBirthday(lName??"",fName??"",birthdate)) {
				Patient? patient=GetPat(patNum);
				if(patient==null) {
					continue;
				}
				long patNumOriginal=PatientLinks.GetOriginalPatNumFromClone(patient.PatNum);
				if(patNumOriginal!=patient.PatNum) {
					Patient? patientOriginal=GetPat(patNumOriginal);
					if(patientOriginal!=null && patientOriginal.PatStatus!=PatientStatus.Archived) {
						patient=patientOriginal;
					}
				}
				if(!listPatients.Exists(x => x.PatNum==patient.PatNum)) {
					listPatients.Add(patient);
				}
			}
			return listPatients;
		}

		///<summary>Why a message is refused, for its row in HL7 Messages.  Numbers only.  who: "patient" or "guarantor".  number: "PatNum 5" or "ChartNumber A5".</summary>
		public static string GetReasonDeleted(string who,string number) {
			return "The chart of the "+who+" with the number in this message ("+number+") was deleted.  Nothing was changed.";
		}

		///<summary>Why a message is refused, for its row in HL7 Messages.  Numbers only.  who: "patient" or "guarantor".</summary>
		public static string GetReasonSeveral(string who,string? chartNumber,List<Patient> listPatients) {
			return "It is not known who the "+who+" is: "+listPatients.Count+" patients have the name and birth date in this message, and no number in it says which one (PatNum "
				+string.Join(", ",listPatients.Select(x => x.PatNum).OrderBy(x => x))+").  Nothing was changed.  "
				+(string.IsNullOrEmpty(chartNumber) ? "If they are one person, merge them." : "Enter chart number "+chartNumber+" in the right chart, or merge them if they are one person.")
				+"  The next message is then taken.";
		}
	}

	///<summary>The message is refused as a whole, before anything was written; Message is the reason, for its row in HL7 Messages.</summary>
	public class HL7RefusedException:ApplicationException {
		public HL7RefusedException(string message) : base(message) { }
	}
}
