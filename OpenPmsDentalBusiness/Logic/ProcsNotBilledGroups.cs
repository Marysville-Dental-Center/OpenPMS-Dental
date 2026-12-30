// READS-REPORTS (docs/port-notes/READS-REPORTS.md, "New Claims in Procedures Not Billed"): which procedures of the list Procedures Not Billed to Insurance go on one claim, by the rules of the window's New Claims,
// from what the report's answer says of each procedure: nothing more is read. Without a window or a database, so that it can be tested.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.ReportsArea;

namespace OpenPmsDentalBusiness {
	///<summary>A row of the list, with what the answer says of its claims and coverages.</summary>
	public sealed class ProcOfNotBilled {
		public long ProcNum { get; set; }
		public long PatNum { get; set; }
		///<summary>Last name, first name and middle initial. "" for a patient who no longer exists.</summary>
		public string PatientName { get; set; }="";
		public bool IsPatientGone { get; set; }
		public bool IsSelected { get; set; }
		public DateTime Date { get; set; }
		public long ClinicNum { get; set; }
		public string PlaceService { get; set; }="";
		public IReadOnlyList<string> DiagnosticCodes { get; set; }=Array.Empty<string>();
		///<summary>Primary, Secondary, Tertiary and Medical, those that the patient has.</summary>
		public IReadOnlyCollection<string> Coverages { get; set; }=Array.Empty<string>();
		///<summary>Those of Primary, Secondary and Tertiary for which the procedure is on a claim.</summary>
		public IReadOnlyCollection<string> ClaimsMade { get; set; }=Array.Empty<string>();

		///<summary>Throws ApiException for a row without a column.</summary>
		public static ProcOfNotBilled FromAnswer(ReportAnswerRow reportAnswerRow,bool hasClinics) {
			return new ProcOfNotBilled {
				ProcNum=reportAnswerRow.GetNum("ProcNum"),
				PatNum=reportAnswerRow.GetNum("PatNum"),
				PatientName=reportAnswerRow.IsNull("Patient") ? "" : reportAnswerRow.GetText("Patient"),
				IsPatientGone=reportAnswerRow.IsNull("Patient"),
				Date=reportAnswerRow.GetDate("Date"),
				ClinicNum=hasClinics ? reportAnswerRow.GetNum("ClinicNum") : 0,
				PlaceService=reportAnswerRow.GetText("PlaceService"),
				DiagnosticCodes=reportAnswerRow.GetTexts("DiagnosticCodes"),
				Coverages=reportAnswerRow.GetTexts("Coverages"),
				ClaimsMade=reportAnswerRow.GetTexts("ClaimsMade"),
			};
		}
	}

	///<summary>The procedures of one request for claims.</summary>
	public sealed class ProcsNotBilledGroup {
		public long PatNum { get; set; }
		public string PatientName { get; set; }="";
		public List<long> ProcNums { get; }=new List<long>();
		///<summary>These claims exist and are not made again. Only with automatic groups: then all procedures of a group have the same ones.</summary>
		public bool HasPriClaim { get; set; }
		public bool HasSecClaim { get; set; }
		public bool HasTertiaryClaim { get; set; }
		///<summary>How many claims come of it at most, for the question before they are made.</summary>
		public int CountClaims { get; set; }
	}

	public static class ProcsNotBilledGroups {
		private const string PRIMARY="Primary";
		private const string SECONDARY="Secondary";
		private const string TERTIARY="Tertiary";
		private const string MEDICAL="Medical";
		///<summary>As many different diagnosis codes fit on a claim.</summary>
		private const int DIAGNOSES_DENTAL=4;
		private const int DIAGNOSES_MEDICAL=12;

		///<summary>Of the procedures selected whose day is after dateLocked, by patient in the order of the list. isAutoGroup: only procedures with the same claims made go together, and of one clinic (isByClinic) or
		///else one place of service (isByPlace). procsMax: 0 for no limit. What does not fit on a claim goes on the patient's next one.</summary>
		public static List<ProcsNotBilledGroup> Make(IReadOnlyList<ProcOfNotBilled> listProcs,DateTime dateLocked,bool isAutoGroup,bool isByClinic,bool isByPlace,int procsMax=0) {
			List<ProcsNotBilledGroup> listGroups=new List<ProcsNotBilledGroup>();
			foreach(List<ProcOfNotBilled> listOfPatient in listProcs.GroupBy(x => x.PatNum).Select(x => x.Where(y => y.IsSelected && y.Date>dateLocked).ToList())) {
				while(listOfPatient.Count>0) {
					List<ProcOfNotBilled> listOfGroup=TakeGroup(listOfPatient,isAutoGroup,isByClinic,isByPlace,procsMax);
					listOfPatient.RemoveAll(listOfGroup.Contains);
					listGroups.Add(MakeGroup(listOfGroup,isAutoGroup,isByClinic,isByPlace));
				}
			}
			return listGroups;
		}

		private static List<ProcOfNotBilled> TakeGroup(List<ProcOfNotBilled> listOfPatient,bool isAutoGroup,bool isByClinic,bool isByPlace,int procsMax) {
			ProcOfNotBilled procFirst=listOfPatient[0];
			List<ProcOfNotBilled> listOfGroup=!isAutoGroup ? listOfPatient.ToList() : listOfPatient.FindAll(x => new[] { PRIMARY,SECONDARY,TERTIARY }.All(y => x.ClaimsMade.Contains(y)==procFirst.ClaimsMade.Contains(y))
				&& (isByClinic ? x.ClinicNum==procFirst.ClinicNum : !isByPlace || x.PlaceService==procFirst.PlaceService));
			int diagnosesMax=IsMedical(procFirst) ? DIAGNOSES_MEDICAL : DIAGNOSES_DENTAL;
			while(listOfGroup.Count>1 && listOfGroup.SelectMany(x => x.DiagnosticCodes).Where(x => x!="").Distinct(StringComparer.Ordinal).Count()>diagnosesMax) {
				listOfGroup.RemoveAt(listOfGroup.Count-1);
			}
			return procsMax>0 ? listOfGroup.Take(procsMax).ToList() : listOfGroup;
		}

		private static ProcsNotBilledGroup MakeGroup(List<ProcOfNotBilled> listOfGroup,bool isAutoGroup,bool isByClinic,bool isByPlace) {
			ProcOfNotBilled procFirst=listOfGroup[0];
			ProcsNotBilledGroup group=new ProcsNotBilledGroup { PatNum=procFirst.PatNum,PatientName=procFirst.PatientName,HasPriClaim=isAutoGroup && procFirst.ClaimsMade.Contains(PRIMARY),
				HasSecClaim=isAutoGroup && procFirst.ClaimsMade.Contains(SECONDARY),HasTertiaryClaim=isAutoGroup && procFirst.ClaimsMade.Contains(TERTIARY) };
			group.ProcNums.AddRange(listOfGroup.Select(x => x.ProcNum));
			if(listOfGroup.Any(x => (isByPlace && x.PlaceService!=procFirst.PlaceService) || (isByClinic && x.ClinicNum!=procFirst.ClinicNum))) {
				return group;//no claim has procedures of two, where the practice tells them apart; the request is refused with the reason
			}
			group.CountClaims=IsMedical(procFirst) && !procFirst.ClaimsMade.Contains(PRIMARY) ? 1
				: new[] { PRIMARY,SECONDARY,TERTIARY }.Count(x => procFirst.Coverages.Contains(x) && !procFirst.ClaimsMade.Contains(x));
			return group;
		}

		///<summary>Medical coverage and no dental one: the claim is a medical one.</summary>
		private static bool IsMedical(ProcOfNotBilled proc) {
			return proc.Coverages.Contains(MEDICAL) && !proc.Coverages.Contains(PRIMARY) && !proc.Coverages.Contains(SECONDARY);
		}
	}
}
