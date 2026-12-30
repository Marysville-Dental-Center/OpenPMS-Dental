// CLICKS (docs/port-notes/CLICKS.md): choosing a patient, read through the OpenPMS API: what does not need another answer is asked for beside it and not behind it, and what the module does not need is not waited
// for. Nothing of it runs while patients are read from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormOpenDental {
		///<summary>The family whose members the patient menu lists.</summary>
		private Family? _familyOfMenu;

		///<summary>For somebody who was just picked from a list that the program read, after PatientWindows_TryLeave: the module asks for its screen in the background, and the title's patient is read meanwhile.
		///Somebody who is gone since leaves the one before.</summary>
		private void SetPatientOfList(long patNum) {
			long patNumBefore=PatNumCur;
			Patient? patient=null;
			try {
				PatNumCur=patNum;
				if(controlChart.Visible) {
					userControlTasks1.RefreshPatTicketsIfNeeded();//as in TrySetPatient
					controlChart.ModuleSelectedErx(patNum);
				}
				else {
					RefreshCurrentModule();
				}
				patient=Patients.GetPat(patNum);
			}
			finally {
				if(patient==null && PatNumCur==patNum) {
					PatNumCur=patNumBefore;
					RefreshCurrentModule();
				}
			}
			if(patient!=null) {
				FillPatientButton(patient);
			}
		}

		///<summary>The patient's pop-ups beside a module whose own answer does not bring them: the window goes on meanwhile.</summary>
		private async Task ShowPopupsLater(Patient patient) {
			List<Popup> listPopups;
			try {
				listPopups=await Task.Run(() => Popups.GetForPatient(patient));
			}
			catch(ApiException ex) {
				if(!IsDisposed && PatNumCur==patient.PatNum) {
					FriendlyException.Show(Lan.g(this,"The pop-ups of the patient cannot be shown now."),ex);
				}
				return;
			}
			if(!IsDisposed && PatNumCur==patient.PatNum && Security.IsUserLoggedIn) {
				ShowPopups(listPopups);
			}
		}
	}
}
