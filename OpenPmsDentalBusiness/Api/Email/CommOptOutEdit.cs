// OS-OPTOUT (with OS-EMAIL; OpenPMS-Dental-API-Service docs/comm-optouts-area.md, section 10): Edit Patient's "Exclude from" box, kept out of the
// window. The box shows Text and Email selected when the patient is opted out of all of that mode; it reads getPatientCommOptOuts and saves a
// changed mode with updatePatientCommOptOuts (If-Match). The program never writes commoptout itself once the area is routed; without the API the
// save is refused with the reason. Statements is never offered (the owner, 2026-12-12).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using DbCommOptOut=OpenPmsDentalBusiness.CommOptOut;

namespace OpenPmsDentalBusiness.Api.Email {
	///<summary>The outcome of a save of the box.</summary>
	public enum CommOptOutSaveOutcome {
		///<summary>Saved through the API, or nothing changed.</summary>
		Saved,
		///<summary>Another computer changed the opt-outs since the box was filled: the box is filled again (IsTextAll, IsEmailAll) and nothing was
		///saved.</summary>
		ChangedMeanwhile,
		///<summary>The direct mode the tests use: CommOptOutDirect is for Patients.SavePatientEdit (CommOptOuts.Upsert), as before.</summary>
		Direct,
	}

	public sealed class CommOptOutEdit {
		public long PatNum { get; private set; }
		///<summary>What the box shows for Text: opted out of all texts.</summary>
		public bool IsTextAll { get; private set; }
		///<summary>What the box shows for Email: opted out of all e-mail.</summary>
		public bool IsEmailAll { get; private set; }
		///<summary>The API's state the box was filled from, with its ETag; null when the box was filled from the table (the API could not be
		///asked, or the direct mode).</summary>
		public PatientCommOptOutsState? StateApi { get; private set; }
		///<summary>The direct mode's row (a new one when the patient has none), with the box's flags after Save.</summary>
		public DbCommOptOut? CommOptOutDirect { get; private set; }
		///<summary>Tests only: whether the area is routed. Null: ApiRouting.IsRouted(ApiArea.CommOptOut), which throws when the API cannot serve it.
		///</summary>
		public Func<bool>? FuncIsRoutedOverride { get; set; }

		private bool IsRouted() {
			if(FuncIsRoutedOverride!=null) {
				return FuncIsRoutedOverride();
			}
			return ApiRouting.IsRouted(ApiArea.CommOptOut);
		}

		///<summary>Fills the box: from the API when the area is routed, else from the table. When the API cannot be asked the box is filled from the
		///table (reading it is allowed) and a change is refused at Save.</summary>
		public static CommOptOutEdit Load(long patNum,Func<bool>? funcIsRoutedOverride=null) {
			CommOptOutEdit commOptOutEdit=new CommOptOutEdit { PatNum=patNum,FuncIsRoutedOverride=funcIsRoutedOverride };
			bool isRouted;
			try {
				isRouted=commOptOutEdit.IsRouted();
			}
			catch(ApiException ex) {
				ApiLog.Write("CommOptOutEdit.Load: "+ex.ToLogLine());
				isRouted=false;//Shown from the table; a change is refused at Save.
			}
			if(isRouted) {
				try {
					commOptOutEdit.SetFromApi(PatientCommOptOutsApi.Get(patNum));
					return commOptOutEdit;
				}
				catch(ApiException ex) {
					ApiLog.Write("CommOptOutEdit.Load: "+ex.ToLogLine());
				}
			}
			commOptOutEdit.SetFromTable(CommOptOuts.Refresh(patNum));
			return commOptOutEdit;
		}

		///<summary>READS-EDITPAT: the box of a window whose one answer has the opt-outs too. They are saved with the patient (savePatientEdit), not by Save.</summary>
		public static CommOptOutEdit Of(long patNum,bool isTextAll,bool isEmailAll) {
			return new CommOptOutEdit { PatNum=patNum,IsTextAll=isTextAll,IsEmailAll=isEmailAll };
		}

		private void SetFromApi(PatientCommOptOutsState state) {
			StateApi=state;
			IsTextAll=state.IsTextAll;
			IsEmailAll=state.IsEmailAll;
		}

		private void SetFromTable(DbCommOptOut commOptOut) {
			CommOptOutDirect=commOptOut;
			IsTextAll=commOptOut.IsOptedOut(CommOptOutMode.Text,CommOptOutType.All);
			IsEmailAll=commOptOut.IsOptedOut(CommOptOutMode.Email,CommOptOutType.All);
		}

		///<summary>Saves the box. Routed: only a changed mode is sent; a change made meanwhile on another computer refills the box
		///(ChangedMeanwhile). Throws ApiException when the API cannot take it (ApiAreaUnavailableException when it does not serve the area): the
		///window shows the message and stays open. Direct (tests): sets CommOptOutDirect's flags as the program did (All or none per mode).</summary>
		public CommOptOutSaveOutcome Save(bool isTextAll,bool isEmailAll) {
			bool isChanged=isTextAll!=IsTextAll || isEmailAll!=IsEmailAll;
			bool isRouted;
			try {
				isRouted=IsRouted();
			}
			catch(ApiException ex) when(!isChanged) {
				ApiLog.Write("CommOptOutEdit.Save, nothing changed: "+ex.ToLogLine());
				return CommOptOutSaveOutcome.Saved;//Nothing to save: the patient is saved without the API.
			}
			if(!isRouted) {
				DbCommOptOut commOptOut=CommOptOutDirect??CommOptOuts.Refresh(PatNum);
				commOptOut.OptOutSms=isTextAll ? CommOptOutType.All : 0;
				commOptOut.OptOutEmail=isEmailAll ? CommOptOutType.All : 0;
				CommOptOutDirect=commOptOut;
				return CommOptOutSaveOutcome.Direct;
			}
			if(!isChanged) {
				return CommOptOutSaveOutcome.Saved;
			}
			PatientCommOptOutsState state=StateApi??PatientCommOptOutsApi.Get(PatNum);
			if(StateApi==null && (state.IsTextAll!=IsTextAll || state.IsEmailAll!=IsEmailAll)) {
				SetFromApi(state);//The box was filled from the table, which differs from the API's state now.
				return CommOptOutSaveOutcome.ChangedMeanwhile;
			}
			PatientCommOptOutsUpdate? patientCommOptOutsUpdate=PatientCommOptOutsApi.MakeUpdate(state,isTextAll,isEmailAll);
			if(patientCommOptOutsUpdate==null) {
				return CommOptOutSaveOutcome.Saved;
			}
			try {
				SetFromApi(PatientCommOptOutsApi.Update(state,patientCommOptOutsUpdate));
			}
			catch(ApiPreconditionFailedException) {
				SetFromApi(PatientCommOptOutsApi.Get(PatNum));
				return CommOptOutSaveOutcome.ChangedMeanwhile;
			}
			return CommOptOutSaveOutcome.Saved;
		}
	}
}
