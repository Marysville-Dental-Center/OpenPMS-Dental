// Whose an HL7 message is, one rule for every reader of messages (docs/specs/api-hl7.md, section 8, bugs 25, 31, 36, 42 and 44): a chart merged into another stands for that patient, a deleted one is never
// used, a clone and its original are one patient, and of two patients with one name and birth date neither is taken.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.HL7 {
	public static class HL7PatientFinder {
		///<summary>The patient with this number, or the one its chart was merged into, whatever the status of the chart merged from.  Null when there is none, and when there is one that no message may use
		///(problem): it was deleted, so that nobody would see what a message puts there, or it was merged in a circle.</summary>
		public static Patient? GetPat(long patNum,out HL7ChartProblem problem) {
			problem=HL7ChartProblem.None;
			if(patNum<=0) {
				return null;
			}
			long patNumInto=PatientLinks.GetPatNumMergedInto(patNum,out bool isCircle);
			if(isCircle) {
				problem=HL7ChartProblem.MergedInACircle;
				return null;
			}
			Patient? patient=Patients.GetPat(patNumInto>0 ? patNumInto : patNum);
			if(patient!=null && patient.PatStatus==PatientStatus.Deleted) {
				problem=HL7ChartProblem.Deleted;
				return null;
			}
			return patient;
		}

		///<summary>The patient with this chart number, as GetPat.  When several charts have it, one that is no old chart (merged into another) comes first; a problem only when no other has it.</summary>
		public static Patient? GetPatByChartNumber(string? chartNumber,out HL7ChartProblem problem) {
			problem=HL7ChartProblem.None;
			if(string.IsNullOrEmpty(chartNumber)) {
				return null;
			}
			Patient? patientMerged=null;
			foreach(long patNum in Patients.GetPatNumsByChartNumber(chartNumber)) {
				Patient? patient=GetPat(patNum,out HL7ChartProblem problemCur);
				if(patient!=null && patient.PatNum==patNum) {
					problem=HL7ChartProblem.None;
					return patient;
				}
				if(problemCur!=HL7ChartProblem.None) {
					problem=problemCur;
				}
				patientMerged??=patient;
			}
			if(patientMerged!=null) {
				problem=HL7ChartProblem.None;
			}
			return patientMerged;
		}

		///<summary>The patients with this name and birth date, each once: none, one, or several, and then it is not known whose the message is.  A clone counts as its original, who gets the message, unless the
		///original is archived or deleted.  problem: one of the charts was merged in a circle, so nobody can be taken.</summary>
		public static List<Patient> GetPatsByNameAndBirthday(string? lName,string? fName,DateTime birthdate,out HL7ChartProblem problem) {
			problem=HL7ChartProblem.None;
			List<Patient> listPatients=new List<Patient>();
			foreach(long patNum in Patients.GetListPatNumsByNameAndBirthday(lName??"",fName??"",birthdate)) {
				Patient? patient=GetPat(patNum,out HL7ChartProblem problemCur);
				if(problemCur==HL7ChartProblem.MergedInACircle) {
					problem=problemCur;
				}
				if(patient==null) {
					continue;
				}
				long patNumOriginal=PatientLinks.GetOriginalPatNumFromClone(patient.PatNum);
				if(patNumOriginal!=patient.PatNum) {
					Patient? patientOriginal=GetPat(patNumOriginal,out HL7ChartProblem _);
					if(patientOriginal!=null && patientOriginal.PatStatus!=PatientStatus.Archived) {
						patient=patientOriginal;
					}
				}
				if(!listPatients.Exists(x => x.PatNum==patient.PatNum)) {
					listPatients.Add(patient);
				}
			}
			return problem==HL7ChartProblem.None ? listPatients : new List<Patient>();
		}

		///<summary>Why a message is refused, for its row in HL7 Messages.  Numbers only.  who: "patient" or "guarantor".  number: "PatNum 5" or "ChartNumber A5".</summary>
		public static string GetReasonProblem(string who,string number,HL7ChartProblem problem) {
			return "The chart of the "+who+" with the number or name in this message ("+number+") "
				+(problem==HL7ChartProblem.Deleted ? "was deleted." : "is one of several that were merged into each other in a circle, so it is not known whose it is.")+"  Nothing was changed.";
		}

		///<summary>Why a message is refused, for its row in HL7 Messages.  Numbers only.  who: "patient" or "guarantor".</summary>
		public static string GetReasonSeveral(string who,string? chartNumber,List<Patient> listPatients) {
			return "It is not known who the "+who+" is: "+listPatients.Count+" patients have the name and birth date in this message, and no number in it says which one (PatNum "
				+string.Join(", ",listPatients.Select(x => x.PatNum).OrderBy(x => x))+").  Nothing was changed.  "
				+(string.IsNullOrEmpty(chartNumber) ? "If they are one person, merge them." : "Enter chart number "+chartNumber+" in the right chart, or merge them if they are one person.")
				+"  The next message is then taken.";
		}
	}

	///<summary>Why a chart that is there cannot be used for a message.</summary>
	public enum HL7ChartProblem {
		None,
		Deleted,
		MergedInACircle,
	}

	///<summary>The message is refused as a whole, before anything was written; Message is the reason, for its row in HL7 Messages.</summary>
	public class HL7RefusedException:ApplicationException {
		public HL7RefusedException(string message) : base(message) { }
	}
}
