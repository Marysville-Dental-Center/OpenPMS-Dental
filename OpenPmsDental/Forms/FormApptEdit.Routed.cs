// MA-ROUTE-APPT (docs/specs/api-appointments.md, 4.1): Edit Appointment with appointments saved through the OpenPMS API: its Save is one request
// (saveAppointmentEdit) with the answers the window has asked for, a new appointment is not stored before it unless its opener or Lab, Requirements, a custom field or a task,
// needed its key, and closing writes nothing more. The checks before it are the window's own, as before; the API makes them again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.HL7;

namespace OpenPmsDental {
	public partial class FormApptEdit {
		///<summary>The appointment as it is stored, as far as this window knows: as it was loaded, or as its last save left it. Null for a new one until it is
		///stored.</summary>
		private Appointment? _appointmentStored;
		///<summary>The answers the user gave to this window's own questions, by the code of the API's question, for the save that follows.</summary>
		private readonly Dictionary<string,string> _dictAnswers=new Dictionary<string,string>(StringComparer.Ordinal);
		private AppointmentBreak? _appointmentBreak;
		///<summary>The status that was chosen to break the appointment, when a save that got no answer is stored with it and the one after it failed: it is not broken again, whichever status is chosen then, as that would charge the patient twice. Null for none.</summary>
		private ApptStatus? _apptStatusBreakStored;
		///<summary>What follows a break (messages, adjustment, commlog entry, automation) was done after a save that kept the window open; the status it had then. Null for not yet.</summary>
		private ApptStatus? _apptStatusBreakTold;
		///<summary>With _apptStatusBreakStored: AppointmentEditSave.BreakTypeStored.</summary>
		private string? _breakTypeStored;
		///<summary>A save that kept the window open broke the appointment and charted the broken procedure: AppointmentEditSave.IsBreakCharted for the next one.</summary>
		private bool _isBreakCharted;
		private AppointmentPlacedResult? _appointmentPlacedResult;
		///<summary>Of the Chart and of the patient's appointments: the save makes the appointment shorter where it is too long.</summary>
		private bool _isPlaceFittedFromChart;
		///<summary>Picked for an appointment that is not stored yet: they are attached by the save that stores it.</summary>
		private List<long> _listLabCaseNumsPicked=new List<long>();
		///<summary>Set by the schedule: whether the save fits the appointment, as it is now to be, into its place (shorter, or off the schedule). Null for never.
		///</summary>
		public Func<Appointment,bool>? FuncIsPlaceFitted;

		///<summary>READS-S2: set by the schedule: its open screen, which the answer of this window's save brings along. It matters while the window is beside the program; a window over the schedule
		///is in the schedule's own scope too.</summary>
		public Func<IApiSavedScreen?>? FuncGetSavedScreen;

		///<summary>What the save did with the appointment's place, for the user; "" when it was kept, or nothing was saved.</summary>
		public string TextPlacement { get; private set; }="";

		///<summary>READS-S2: as the window opens over the schedule: the version of the appointment that the schedule shows. The window read the appointment after it: is the version still the stored one at
		///the save, nothing was changed in between, and the save needs no read before it.</summary>
		public void SetETagShown(string eTagShown) {
			if(_appointmentStored!=null && !IsReadThroughApi) {//the window's own answer has the version it was made of
				_appointmentStored.ETagShown=eTagShown;
			}
		}

		private void Routed_KeepStored() {
			_appointmentStored=_appointment.AptNum==0 ? null : _appointment.Copy();
		}

		///<summary>Keeps a Yes for the save. Returns isYes.</summary>
		private bool Routed_KeepYes(string code,bool isYes) {
			if(isYes) {
				_dictAnswers[code]=AppointmentAnswer.Yes;
			}
			return isYes;
		}

		#region Save
		///<summary>The one save. _appointment holds what the window shows. Null when it was refused or stopped: the user has been told, nothing is stored, and
		///_appointment is as it was before (appointmentBefore).</summary>
		private Appointments.ApptSaveHelperResult? Routed_Save(Appointment appointmentBefore,bool isClosing,bool doCreateSecLog,bool doInsertHL7,bool removeCompletedProcs,
			bool isProviderTold)
		{
			using ApiSaveScope? savesOfScreen=ApiSaveScope.For(FuncGetSavedScreen?.Invoke());
			using IDisposable? savesOfWindow=isClosing || _isInsertRequired ? null : Reads_Saves();
			ApptStatus apptStatusWanted=_appointment.AptStatus;
			bool isBreakStored=_apptStatusBreakStored!=null && _appointment.AptStatus.In(ApptStatus.Broken,ApptStatus.UnschedList) && _appointmentStored!=null;
			bool isNewlyBroken=!isBreakStored && _appointment.AptStatus==ApptStatus.Broken && _appointmentOld.AptStatus!=ApptStatus.Broken;
			bool isBrokenFirst=!isBreakStored && PrefC.GetBool(PrefName.BrokenApptRequiredOnMove) && _appointment.AptStatus==ApptStatus.UnschedList
				&& _appointmentOld.AptStatus==ApptStatus.Scheduled;
			//A Save that was refused left the values of the broken procedure's window here: it opens with them again.
			AppointmentBreak? appointmentBreakAgain=_appointmentBreak;
			_appointmentBreak=isBreakStored ? appointmentBreakAgain : null;
			if(isBreakStored && isClosing && _apptBreakSelection==ApptBreakSelection.Unsched) {
				_appointment.AptStatus=ApptStatus.UnschedList;//"Then" goes with a break alone
			}
			else if(isBreakStored && _appointment.AptStatus==_apptStatusBreakStored) {
				_appointment.AptStatus=_appointmentStored!.AptStatus;//where it went after it was broken
			}
			if((isNewlyBroken || isBrokenFirst)
				&& !AppointmentL.TryGatherBreak(_appointment,Reads_GetWholePatient(),_procedureCodeBroken,out _appointmentBreak,_isBrokenMissed,appointmentBreakAgain))
			{
				AppointmentSaves.CopyInto(_appointment,appointmentBefore);
				return null;
			}
			if(!Reads_IsStillAsSeen(appointmentBefore)) {
				return null;
			}
			if(_appointment.AptStatus==ApptStatus.Complete && !IsReadThroughApi) {//else the API asks when it matters
				_dictAnswers[AppointmentAnswer.CompletedProvider]=AppointmentAnswer.Of(!removeCompletedProcs);
			}
			Appointment? appointmentStoredBefore=_appointmentStored;
			AppointmentEditSave appointmentEditSave=new AppointmentEditSave(_appointment,_appointmentStored) {
				ProcNums=gridProc.SelectedTags<Procedure>().Select(x => x.ProcNum).ToList(),
				ProcDescriptRead=_procDescriptRead,
				Broken=isBreakStored ? null : _appointmentBreak?.Broken,
				BreakTypeStored=isBreakStored ? _breakTypeStored : null,
				IsBreakCharted=_isBreakCharted,
				Then=!isNewlyBroken ? "" : !isClosing ? "Stay" : _apptBreakSelection switch {
					ApptBreakSelection.Unsched => "Unscheduled",
					ApptBreakSelection.Pinboard => "Pinboard",
					_ => "Stay",
				},
				IsDraft=!isClosing,
				IsPinned=isClosing && !doCreateSecLog,//Pin, and eClinicalWorks' Finish: no entry is made of either
				IsNew=IsNew,
				IsPlaceFitted=_isPlaceFittedFromChart || (isClosing && (FuncIsPlaceFitted?.Invoke(_appointment)??false)),
				IsFromChart=_isPlaceFittedFromChart,
				LabCaseNums=_listLabCaseNumsPicked,
				IsUnansweredNotStored=_isUnansweredNotStored,
			};
			foreach(KeyValuePair<string,string> keyValuePair in _dictAnswers) {
				appointmentEditSave.Answers[keyValuePair.Key]=keyValuePair.Value;
			}
			TextPlacement="";
			AppointmentPlacedResult? appointmentPlacedResult=null;
			if(!AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				try {
					appointmentPlacedResult=AppointmentEdits.Save(appointmentEditSave,AppointmentL.Ask);
				}
				catch(ApiException ex) {
					Reads_NoteSaveFailed(ex,appointmentEditSave,appointmentBefore);
					throw;
				}
			})) {
				AppointmentSaves.CopyInto(_appointment,appointmentBefore);
				if(appointmentEditSave.StatusOfStoredBreak!=null && appointmentEditSave.IsBreakCharted) {//this save is refused, the one before it is stored: said now, for the window can be closed without another Save
					MessageBox.Show(this,AppointmentEdits.GetTextOfStoredBreak());
				}
				return null;
			}
			_appointmentPlacedResult=appointmentPlacedResult!;
			_hashSetProcNumsInDoubt=null;
			_appointmentInDoubt=null;
			if(!isClosing && (isNewlyBroken || isBrokenFirst)) {//a new appointment that Lab, for one, stored: the save that closes the window does not ask and break it again
				_apptStatusBreakStored=apptStatusWanted;
				_breakTypeStored=_appointmentBreak?.Broken.BreakType??"";
				_isBreakCharted=_breakTypeStored!="" && _appointmentBreak!.Broken.IsProcedureCharted!=false;
			}
			else if(isClosing || !isBreakStored) {
				_apptStatusBreakStored=null;
				_breakTypeStored=null;
				_isBreakCharted=false;
			}
			_isSaveRefused=false;
			if(IsReadThroughApi && _appointmentPlacedResult.Appointment!=null) {
				_procDescriptRead=_appointment.ProcDescript;
			}
			_listLabCaseNumsPicked=new List<long>();
			TextPlacement=AppointmentL.GetPlacementText(_appointmentPlacedResult);
			if(_isPlaceFittedFromChart) {
				if(TextPlacement!="" && _appointmentPlacedResult.Placement!=AppointmentPlacedResult.PlacementKept) {//of a start that is taken the Chart says nothing
					MsgBox.Show(this,TextPlacement);
				}
				TextPlacement="";
			}
			AppointmentL.ShowWarnings(this,_appointmentPlacedResult,isProviderTold);
			bool isCreated=IsNew && !(_appointment.AptStatus==ApptStatus.UnschedList && _appointment.AptDateTime==DateTime.MinValue);
			if(doInsertHL7 && (isCreated || !IsNew) && HL7Defs.IsExistingHL7Enabled()) {
				AppointmentL.SendSiu(Reads_GetWholePatient(),isCreated ? EventTypeHL7.S12 : EventTypeHL7.S14,_appointment);
				_isSiuSentHere=true;
			}
			if(_appointmentPlacedResult.Appointment==null) {//deleted instead, as the user chose
				_isDeleted=true;
			}
			else {
				_appointmentStored=_appointment.Copy();
			}
			_listAppointments.RemoveAll(x => _appointmentPlacedResult.DeletedAptNums.Contains(x.AptNum));
			if(IsReadThroughApi) {
				Reads_AfterSave(_appointmentPlacedResult,isClosing,appointmentStoredBefore);
			}
			else {
				_listProceduresForAppointment=Procedures.GetProcsForApptEdit(_appointment);
			}
			return new Appointments.ApptSaveHelperResult { AptCur=_appointment,ListAppts=_listAppointments,ListProcsForAppt=_listProceduresForAppointment,
				DoRunAutomation=_appointmentPlacedResult.ProcNumsCompleted.Count>0 && _appointment.AptStatus==ApptStatus.Complete };
		}

		///<summary>What stays this program's once the appointment is saved: a break's adjustment, commlog entry, messages and automation, and the pinboard.</summary>
		private void Routed_AfterSave(bool isClosing) {
			if(_appointmentPlacedResult==null) {
				return;
			}
			bool isNewlyBroken=_appointmentOld.AptStatus!=ApptStatus.Broken && _appointmentOld.AptStatus!=ApptStatus.UnschedList
				&& _appointment.AptStatus.In(ApptStatus.Broken,ApptStatus.UnschedList);
			bool wasBroken=_appointment.AptStatus==ApptStatus.Broken && _appointmentOld.AptStatus!=ApptStatus.Broken || _appointmentBreak!=null || _apptStatusBreakTold!=null;
			if(isNewlyBroken && wasBroken) {
				Patient patient=Reads_GetWholePatient();
				if(_apptStatusBreakTold==null) {
					AppointmentL.AfterBroken(_appointment,patient);
				}
				if(_appointment.AptStatus==ApptStatus.UnschedList && _apptStatusBreakTold!=ApptStatus.UnschedList) {
					AppointmentL.SendSiu(patient,EventTypeHL7.S15,_appointment);
					_isSiuSentHere=true;
				}
				else if(isClosing && _apptBreakSelection==ApptBreakSelection.Pinboard) {
					AppointmentL.CopyAptToPinboardHelper(_appointment);
				}
			}
			_apptStatusBreakTold=isNewlyBroken && wasBroken ? _appointment.AptStatus : (ApptStatus?)null;
			_appointmentBreak=null;
		}
		#endregion Save

		#region Delete and Cancel
		///<summary>The window's Delete, with its questions. A new appointment that is not saved yet goes with the closing of the window.</summary>
		private void Routed_Delete(bool isSkipDeletePrompt) {
			using ApiSaveScope? savesOfScreen=ApiSaveScope.For(FuncGetSavedScreen?.Invoke());
			bool isNote=_appointment.AptStatus.In(ApptStatus.PtNote,ApptStatus.PtNoteCompleted);
			if(!isSkipDeletePrompt && MessageBox.Show(Lan.g(this,isNote ? "Delete Patient Note?" : "Delete appointment?"),"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			AppointmentBreak? appointmentBreak=null;
			if(!isNote && !IsNew && !AppointmentL.AskBreakRequired(_appointmentOld,_isCoverageRead ? _patient : null,out appointmentBreak)) {
				return;
			}
			bool isNoteKept=textNote.Text!="" && MessageBox.Show(Commlogs.GetDeleteApptCommlogMessage(textNote.Text,_appointment.AptStatus),"Question...",
				MessageBoxButtons.YesNo)==DialogResult.Yes;
			bool isNoteStored=!IsNew && _appointmentStored!=null && textNote.Text==_appointmentStored.Note;
			if(!IsNew) {
				bool wasMessageSent=!isNote && HL7Defs.IsExistingHL7Enabled() && Reads_WasHL7MessageSent();
				if(!AppointmentL.DeleteRouted(_appointmentOld,appointmentBreak==null ? _patient : Reads_GetWholePatient(),AppointmentDeletePlace.Edit,isNoteKept && isNoteStored,appointmentBreak)) {
					return;
				}
				if(wasMessageSent) {
					AppointmentL.SendSiu(Reads_GetWholePatient(),EventTypeHL7.S17,_appointmentOld);
				}
			}
			if(isNoteKept && !isNoteStored) {//typed here and not saved: the API keeps the stored note only
				Commlog commlog=new Commlog { PatNum=_appointment.PatNum,CommDateTime=DateTime.Now,CommType=Commlogs.GetTypeAuto(CommItemTypeAuto.APPT),
					UserNum=Security.CurUser.UserNum };
				commlog.Note=isNote ? "Deleted Pt NOTE from schedule, saved copy: "+textNote.Text
					: "Deleted Appt. & saved note: "+(string.IsNullOrEmpty(_appointment.ProcDescript) ? "" : _appointment.ProcDescript+": ")+textNote.Text;
				CommlogL.TryRecord(commlog,CommlogOrigin.Appointment,Lan.g(this,"The appointment is deleted, but its note was not saved in a commlog:"),isTyped:true);
			}
			_isDeleted=!IsNew;
			DialogResult=IsNew ? DialogResult.Cancel : DialogResult.OK;
			if(!this.Modal) {
				Close();
			}
			Plugins.HookAddCode(this,"FormApptEdit.butDelete_Click_end",_appointment);
		}

		///<summary>The window is closing without a save. A new appointment that is stored is taken back; of one that is not, the cancellation is entered.</summary>
		private void Routed_Cancelled() {
			if(IsNew) {
				long aptNum=_appointment.AptNum;
				if(aptNum==0) {
					AppointmentL.TrySave(this,() => {
						AppointmentCalls.IsRouted();//throws when the API cannot be used
						AppointmentEdits.CancelUnsaved(_appointment.PatNum,_appointment.AptDateTime);
					});
				}
				else if(!AppointmentL.TrySave(this,() => {
					AppointmentCalls.IsRouted();//throws when the API cannot be used
					AppointmentEdits.CancelNew(aptNum);
				})) {
					MsgBox.Show(this,"The new appointment could not be taken back. Delete it from the schedule or the Unscheduled List.");
				}
				return;
			}
			_appointment=_appointmentOld.Copy();//We do not want to keep any changes made in this window.
		}
		#endregion Delete and Cancel

		#region Lab cases
		///<summary>Lab for an appointment that is not stored yet: the cases are picked first, and the save that stores the appointment attaches them. False when nothing was
		///picked, or it was refused.</summary>
		private bool Routed_PickLabCases() {
			if(ApptEditRules.IsProcMissing(PrefC.GetBool(PrefName.ApptsRequireProc),IsNew,_listProcNumsAttachedStart.Count,gridProc.SelectedIndices.Length,_appointment.AptStatus,
				GetApptStatusSelected(),isClosing:false))
			{
				MsgBox.Show(this,"At least one procedure must be attached to the appointment.");//before the pick, which it would lose
				return false;
			}
			using FormLabCaseSelect formLabCaseSelect=new FormLabCaseSelect();
			formLabCaseSelect.PatNum=_appointment.PatNum;
			formLabCaseSelect.PatientCur=_patient;
			formLabCaseSelect.IsPlanned=_isPlanned;
			formLabCaseSelect.IsSelectingUnattached=true;
			if(formLabCaseSelect.ShowDialog()!=DialogResult.OK) {
				return false;
			}
			_listLabCaseNumsPicked=formLabCaseSelect.ListLabCaseNumsSelected;
			if(UpdateListAndDB(isClosing:false)) {
				return true;
			}
			_listLabCaseNumsPicked=new List<long>();
			return false;
		}
		#endregion Lab cases

		#region Procedures
		///<summary>Add's procedure: Edit Procedure stores it at its Save, on no appointment; this window then selects it, and its own save attaches it.</summary>
		private void Routed_AddProc(Procedure procedure,Family family) {
			procedure.ProcStatus=ProcStat.TP;
			ChartEntry.MakeUnsaved(procedure);
			using FormProcEdit formProcEdit=new FormProcEdit(procedure,(family.GetPatient(procedure.PatNum)??_patient).Copy(),family);
			formProcEdit.FuncGetClaimProcHists=() => {//for the window of an estimate only
				Reads_NeedCoverage();
				return (_loadData.ListClaimProcHists,new List<ClaimProcHist>());//a new one comes after none
			};
			formProcEdit.IsNew=true;
			if(formProcEdit.ShowDialog()!=DialogResult.OK) {
				return;
			}
			if(IsReadThroughApi) {
				Reads_AddRows(new List<Procedure> { procedure });
			}
			else {
				_listProceduresForAppointment=Procedures.GetProcsForApptEdit(_appointment);
			}
			FillProcedures();
			for(int i=0;i<gridProc.ListGridRows.Count;i++) {
				if(((Procedure)gridProc.ListGridRows[i].Tag).ProcNum==procedure.ProcNum) {
					gridProc.SetSelected(i,true);
				}
			}
			CalculatePatternFromProcs();
			CalcPatientFeeThisAppt();
			RefreshEstPatientPortion();
		}

		///<summary>Remove's procedures, in one request, with the planned appointments they leave empty.</summary>
		private void Routed_DeleteProcs(List<Procedure> listProcedures,bool wasPromptedForPlanned) {
			Dictionary<string,string> dictAnswers=new Dictionary<string,string>();
			if(wasPromptedForPlanned) {
				dictAnswers["empty_planned_appointments"]=AppointmentAnswer.Yes;
			}
			using IDisposable savesOfScreen=Reads_Saves();
			ProceduresDeleted? proceduresDeleted=null;
			if(!AppointmentL.TrySave(this,() => {
				AppointmentCalls.IsRouted();//throws when the API cannot be used
				proceduresDeleted=AppointmentProcedures.Delete(listProcedures,_appointmentStored?.AptNum??0,dictAnswers,AppointmentL.Ask,_appointmentEditData?.DictProcedureETags);//of what the window shows, not of an answer that waits
			})) {
				return;
			}
			if(IsReadThroughApi) {
				HashSet<long> hashSetDeleted=proceduresDeleted!.Deleted.ToHashSet();
				_listProceduresForAppointment=_listProceduresForAppointment.FindAll(x => !hashSetDeleted.Contains(x.ProcNum) && !hashSetDeleted.Contains(x.ProcNumLab));
			}
			else {
				_listProceduresForAppointment=Procedures.GetProcsForApptEdit(_appointment);
			}
			if(proceduresDeleted!.Deleted.Count>0) {
				Reads_SetProcDescript(_listProceduresForAppointment);
				_appointmentOld.ProcDescript=_appointment.ProcDescript;
				_appointmentOld.ProcsColored=_appointment.ProcsColored;
			}
			FillProcedures();
			CalculatePatternFromProcs();
			CalcPatientFeeThisAppt();
			RefreshEstPatientPortion();
			List<string> listTexts=new List<string>();
			void AddCount(string reason,string text,string textAfter="") {
				int count=proceduresDeleted.Skipped.Count(x => x.Reason==reason);
				if(count>0) {
					listTexts.Add(Lan.g(this,text)+count.ToString()+textAfter);
				}
			}
			AddCount("NotAllowed","Procedures skipped due to lack of permission to delete procedures: ");
			AddCount("Completed","Procedures skipped due to lack of permission to edit completed procedures: ");
			AddCount("OrthoCase","Procedures skipped because they are linked to one or more ortho cases: ","\rDetach the procedure(s) or delete the ortho case(s) first.");
			AddCount("Preauth","Procedures skipped because you are not allowed to delete the last procedure attached to a preauthorization: ",
				"\rDetach the procedure(s) or delete the preauthorization first.");
			listTexts.AddRange(proceduresDeleted.Skipped.Where(x => x.Reason.In("Payments","Refused")).Select(x => x.Detail).Where(x => x!="").Distinct());
			listTexts.ForEach(x => MessageBox.Show(x));
		}
		#endregion Procedures
	}
}
