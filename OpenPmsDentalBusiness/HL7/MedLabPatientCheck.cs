// The name and birth date a medical lab's message gives, beside those of the chart the lab goes into by its number (docs/specs/api-hl7.md, section 8, bug 45; owner, 2026-12-24).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.HL7 {
	///<summary>The patient as the PID segment of a medical lab's message names them.  A name or birth date it does not give is blank.</summary>
	public class MedLabMessagePatient {
		public string LName="";
		public string FName="";
		public DateTime Birthdate;

		public bool IsBlank {
			get {
				return LName=="" && FName=="" && Birthdate.Year<1880;
			}
		}

		///<summary>As a window shows it to this user (PII-MASK).</summary>
		public string GetShown() {
			List<string> listParts=new List<string> { LName,FName,Birthdate.Year<1880 ? "" : MessageTextShown.GetBirthdateShown(Birthdate.ToShortDateString()) };
			return string.Join(", ",listParts.Where(x => x!=""));
		}
	}

	public static class MedLabPatientCheck {
		///<summary>From medlab.OriginalPIDSegment, by the fields of the enabled MedLab definition, or the built-in one.</summary>
		public static MedLabMessagePatient Read(string? pidSegment) {
			MedLabMessagePatient medLabMessagePatient=new MedLabMessagePatient();
			if(string.IsNullOrEmpty(pidSegment)) {
				return medLabMessagePatient;
			}
			HL7Def hL7Def=HL7Defs.GetOneDeepEnabled(true) ?? MedLabv2_3.GetDeepInternal(null);
			HL7DefSegment? hL7DefSegment=hL7Def.hl7DefMessages.Find(x => x.MessageType==MessageTypeHL7.ORU && x.InOrOut==InOutHL7.Incoming)?.ListHL7DefSegments.Find(x => x.SegmentName==SegmentNameHL7.PID);
			if(hL7DefSegment==null) {
				return medLabMessagePatient;
			}
			SegmentHL7 segmentHL7=new SegmentHL7(pidSegment);
			foreach(HL7DefField hL7DefField in hL7DefSegment.hl7DefFields) {
				if(hL7DefField.FieldName=="pat.nameLFM") {
					medLabMessagePatient.LName=segmentHL7.GetFieldComponent(hL7DefField.OrdinalPos,0).Trim();
					medLabMessagePatient.FName=segmentHL7.GetFieldComponent(hL7DefField.OrdinalPos,1).Trim();
				}
				else if(hL7DefField.FieldName=="patBirthdateAge") {
					medLabMessagePatient.Birthdate=FieldParserMedLab.DateTimeParse(segmentHL7.GetFieldComponent(hL7DefField.OrdinalPos)).Date;
				}
			}
			return medLabMessagePatient;
		}

		///<summary>What of the message is not the patient's, nor that of a chart merged into theirs: "name", "birth date", "name and birth date", or "" when it is the same patient.  One that only the message or only
		///the chart has is another one.  A chart that was merged into theirs but is in use again (another chart was merged into it later) is another patient's.  The OpenPMS API raises its alert in the same cases.</summary>
		public static string GetDifference(MedLabMessagePatient medLabMessagePatient,Patient patient) {
			List<Patient> listPatients=new List<Patient> { patient };
			if(MessageParserMedLab.IsMatchNameBirthdate(patient,medLabMessagePatient.LName,medLabMessagePatient.FName,medLabMessagePatient.Birthdate)) {
				return "";
			}
			foreach(long patNum in PatientLinks.GetPatNumsLinkedToRecursive(patient.PatNum,PatientLinkType.Merge).Where(x => x!=patient.PatNum)) {
				if(PatientLinks.GetPatNumMergedInto(patNum,out bool isCircle)!=patient.PatNum || isCircle) {
					continue;
				}
				Patient? patientMerged=Patients.GetPat(patNum);
				if(patientMerged!=null) {
					listPatients.Add(patientMerged);
				}
			}
			return GetDifferenceAmong(medLabMessagePatient,listPatients);
		}

		///<summary>GetDifference with the patient and the charts merged into theirs at hand. A birth date that is not known, as it is hidden from this user, is not compared.</summary>
		public static string GetDifferenceAmong(MedLabMessagePatient medLabMessagePatient,List<Patient> listPatients) {
			bool isName=listPatients.Any(x => IsSameName(medLabMessagePatient.LName,x.LName,25,isFirstName:false)
				&& (IsSameName(medLabMessagePatient.FName,x.FName,15,isFirstName:true) || (!string.IsNullOrEmpty(x.Preferred) && IsSameName(medLabMessagePatient.FName,x.Preferred,15,isFirstName:true))));
			bool isBirthdate=listPatients.Any(x => Api.Rows.ApiLeftOut.IsNotKnown(x,nameof(Patient.Birthdate)) || (medLabMessagePatient.Birthdate.Year<1880 && x.Birthdate.Year<1880) || medLabMessagePatient.Birthdate.Date==x.Birthdate.Date);
			if(isName) {
				return isBirthdate ? "" : "birth date";
			}
			return isBirthdate ? "name" : "name and birth date";
		}

		///<summary>The birth date in the message for the window that chooses the patient, by the user's right (PII-MASK). Without the right it says whether it is the chosen patient's, so that the right one can still be
		///chosen.</summary>
		public static string GetBirthdateShown(DateTime birthdateInMessage,Patient? patient) {
			if(birthdateInMessage.Year<1880) {
				return Lans.g("MedLabs","not sent");
			}
			string shown=MessageTextShown.GetBirthdateShown(birthdateInMessage.ToShortDateString());
			if(patient==null || Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
				return shown;
			}
			if(Api.Rows.ApiLeftOut.IsNotKnown(patient,nameof(Patient.Birthdate))) {//neither "same" nor "different"
				return shown;
			}
			return shown+" ("+(birthdateInMessage.Date==patient.Birthdate.Date ? Lans.g("MedLabs","same") : Lans.g("MedLabs","different"))+")";
		}

		///<summary>Letters and digits only, in any case and without accents, and a first name without the middle initial after it.  A name as long as the laboratory sends (length) is the beginning of the chart's.</summary>
		private static bool IsSameName(string nameInMessage,string? name,int length,bool isFirstName) {
			string Get(string text) {
				if(isFirstName) {
					text=Regex.Replace(text.Trim(),@"\s+\p{L}\.?$","");
				}
				StringBuilder stringBuilder=new StringBuilder();
				foreach(char c in text.Normalize(NormalizationForm.FormD)) {
					if(char.IsLetterOrDigit(c)) {//an accent is a mark of its own in this form
						stringBuilder.Append(char.ToUpperInvariant(c));
					}
				}
				return stringBuilder.ToString();
			}
			string plainInMessage=Get(nameInMessage);
			string plain=Get(name??"");
			return plainInMessage==plain || (nameInMessage.Length>=length && plain.StartsWith(plainInMessage,StringComparison.Ordinal));
		}

		///<summary>One alert that opens the lab, for everybody who may open the Chart (AlertItems.GetAlertsItemsForUser).  It names the patient of the chart; what the message gives is seen in the lab's window
		///alone.  difference: from GetDifference.</summary>
		public static void RaiseAlert(Patient patient,long medLabNum,string difference) {
			AlertItem alertItem=new AlertItem();
			alertItem.ClinicNum=PrefC.HasClinicsEnabled && patient.ClinicNum>0 ? patient.ClinicNum : -1;
			alertItem.Type=AlertType.Generic;
			alertItem.Severity=SeverityType.Medium;
			alertItem.Actions=ActionType.OpenForm | ActionType.MarkAsRead | ActionType.Delete;
			alertItem.FormToOpen=FormType.FormMedLabEdit;
			alertItem.FKey=medLabNum;
			alertItem.Description=Lans.g("MedLabs","A medical lab for")+" "+patient.GetNameLF()+" "
				+Lans.g("MedLabs","has another "+difference+". Check that it belongs in this chart.");
			alertItem.ItemValue="";
			AlertItems.Insert(alertItem);
		}
	}
}
