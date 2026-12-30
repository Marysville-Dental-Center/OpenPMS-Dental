// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): Medical Lab Edit filled from one answer of the OpenPMS API (getMedLabReport), which its caller has read; its history and its messages need the database as little. Off in
// this build, where the database answers; the window fills itself by the same code either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.HL7;
using MedLab=OpenPmsDentalBusiness.MedLab;

namespace OpenPmsDental {
	public partial class FormMedLabEdit {
		///<summary>Null when the database is read.</summary>
		private MedLabReportData? _medLabReportData;

		///<summary>For a window that knows the number of a report. False, having said why, when there is no answer or the lab is gone.</summary>
		public static bool TryRead(Form owner,long medLabNum,out MedLabReportData? medLabReportData) {
			MedLabReportData? read=null;
			medLabReportData=null;
			if(!ApiListWindow.TryRead(owner,() => read=MedLabReportData.Read(medLabNum))) {
				return false;
			}
			if(read==null) {
				MsgBox.Show(owner,"This medical lab was deleted.");
				return false;
			}
			medLabReportData=read;
			return true;
		}

		///<summary>Before the window is shown: in place of PatCur and ListMedLabs.</summary>
		public void SetReport(MedLabReportData medLabReportData) {
			_medLabReportData=medLabReportData;
			ListMedLabs=medLabReportData.MedLabs;
			PatCur=medLabReportData.Patient;
		}

		///<summary>The whole row, for what saves or files something. Null when there is none. False, having said why, when nobody knows.</summary>
		internal static bool TryGetPatient(Form owner,long patNum,out Patient? patient) {
			if(!MedLabReads.IsOn()) {
				patient=Patients.GetPat(patNum);
				return true;
			}
			Patient? read=null;
			bool isRead=ApiListWindow.TryRead(owner,() => read=ApiRows.Get<Patient>(patNum));
			patient=read;
			return isRead;
		}

		private List<MedLabFacility> GetFacilities() {
			return _medLabReportData==null ? MedLabFacilities.GetFacilityList(ListMedLabs,out _listMedlabResults) : _medLabReportData.GetFacilityList(out _listMedlabResults);
		}

		///<summary>Whether the service has said whose the messages are: it said it of the patient of the report, not of one that was chosen here since.</summary>
		private bool IsSaidByService => _medLabReportData!=null && PatCur!=null && PatCur==_medLabReportData.Patient;

		///<summary>What of a report's message is not the shown patient's; "" for the same patient. For a patient chosen here, through the API, by what is known of them: a chart merged into theirs is another one then.</summary>
		private string GetDifference(MedLab medLab,MedLabMessagePatient medLabMessagePatient) {
			return IsSaidByService ? _medLabReportData!.GetDifference(medLab)
				: _medLabReportData==null ? MedLabPatientCheck.GetDifference(medLabMessagePatient,PatCur)
				: MedLabPatientCheck.GetDifferenceAmong(medLabMessagePatient,new List<Patient> { PatCur });
		}

		///<summary>Whether a chosen patient's birth date could not be compared with a message that has one, as it is hidden from this user.</summary>
		private bool IsBirthdateNotCompared(IEnumerable<MedLabMessagePatient> listMedLabMessagePatients) {
			return _medLabReportData!=null && PatCur!=null && !IsSaidByService && ApiLeftOut.IsNotKnown(PatCur,nameof(Patient.Birthdate)) && listMedLabMessagePatients.Any(x => x.Birthdate.Year>=1880);
		}

		private static PatientFieldShown GetBirthdateShown(Patient patient) {
			return ApiLeftOut.IsNotKnown(patient,nameof(Patient.Birthdate)) ? PatientFieldShown.BirthdateLeftOut(patient.PatNum,PatientImports.FieldViewPlace.MedLabEdit)
				: PatientFieldShown.Birthdate(patient.PatNum,patient.Birthdate,PatientImports.FieldViewPlace.MedLabEdit);
		}

		///<summary>False when the database is read, whose window reads the files itself.</summary>
		private bool ShowMessagesFromApi() {
			if(_medLabReportData==null) {
				return false;
			}
			List<MedLabMessageShown> listMessages=new List<MedLabMessageShown>();
			if(!ApiListWindow.TryRead(this,() => listMessages=MedLabMessageShown.ReadAll(ListMedLabs))) {
				return true;
			}
			using FormMedLabHL7MsgText formMedLabHL7MsgText=new FormMedLabHL7MsgText { ListMessages=listMessages };
			formMedLabHL7MsgText.ShowDialog();
			return true;
		}
	}
}
