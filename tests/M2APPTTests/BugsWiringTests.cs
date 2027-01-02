// BUGS-APPTS (docs/port-notes/BUGS-APPTS.md): the order of the windows' questions, refusals and writes, which cannot run without a window: every
// question and refusal comes before the first write.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace M2APPTTests {
	[TestClass]
	public class BugsWiringTests {
		private static string Method(string fileFolder,string fileName,string methodName) {
			return RepoFiles.StripLineComments(RepoFiles.GetMethod(RepoFiles.Read("OpenPmsDental",fileFolder,fileName),methodName));
		}

		private static string ControlAppt(string methodName) {
			return Method("Main Modules","ControlAppt.cs",methodName);
		}

		///<summary>Each text is in the method, and the first place of each comes after the first place of the one before it.</summary>
		private static void AssertInOrder(string method,params string[] arrayTexts) {
			int last=-1;
			for(int i=0;i<arrayTexts.Length;i++) {
				int index=method.IndexOf(arrayTexts[i],StringComparison.Ordinal);
				Assert.IsTrue(index>=0,"Not found: "+arrayTexts[i]);
				Assert.IsTrue(index>last,arrayTexts[i]+" comes too early");
				last=index;
			}
		}

		[TestMethod]
		public void EditAppointment_AsksAndRefusesBeforeItSaves() {
			AssertInOrder(Method("Forms","FormApptEdit.cs","UpdateListAndDB"),"ApptEditRules.IsProcMissing(","CheckFrequencies()","Appointments.ApptSaveHelper(");
			Assert.IsFalse(Method("Forms","FormApptEdit.cs","butSave_Click").Contains("At least one procedure"),"refused after the save");
			Assert.IsFalse(Method("Forms","FormApptEdit.cs","FormApptEdit_FormClosing").Contains("CheckFrequencies()"),"asked after the save");
		}

		///<summary>Found by the API trial: the procedures of a planned appointment are attached to it as planned. Without them its length was worked out for no procedure, and they kept
		///the old provider.</summary>
		[TestMethod]
		public void AnotherProviderOnThePinboard_IsForTheProceduresOfAPlannedAppointmentToo() {
			string method=RepoFiles.StripLineComments(RepoFiles.GetMethod(RepoFiles.Read("OpenPmsDental","UI","Appt","PinBoard.cs"),"menuItemProv_Click"));
			AssertInOrder(method,"Procedures.GetProcsForSingle(apt.AptNum,apt.AptStatus==ApptStatus.Planned)","Appointments.CalculatePattern(","Procedures.SetProvidersInAppointment(apt,procsForSingleApt,");
		}

		///<summary>api-appointments.md, section 9: an appointment of the Unscheduled List kept the time its old day asked the patient to arrive.</summary>
		[TestMethod]
		public void AnAppointmentPutAtAnotherTime_HasNoTimeToArriveOfItsOldDay() {
			DateTime aptDateTime=new DateTime(2026,3,4,11,0,0);
			Assert.AreEqual(aptDateTime.AddMinutes(-15),OpenPmsDentalBusiness.Appointments.GetAskedToArrive(new OpenPmsDentalBusiness.Patient { AskToArriveEarly=15 },aptDateTime));
			Assert.AreEqual(DateTime.MinValue,OpenPmsDentalBusiness.Appointments.GetAskedToArrive(new OpenPmsDentalBusiness.Patient(),aptDateTime));
			AssertInOrder(Method("Forms","FormApptsOther.cs","MakeAppointment"),"appointment.AptDateTime=DateTimeClicked;","appointment.DateTimeAskedToArrive=Appointments.GetAskedToArrive(_patient,appointment.AptDateTime);",
				"Appointments.Update(appointment,appointmentOld);");
			AssertInOrder(Method("Forms","FormApptsOther.Routed.cs","Routed_PlaceUnscheduled"),"appointment.AptDateTime=DateTimeClicked;","appointment.DateTimeAskedToArrive=Appointments.GetAskedToArrive(_patient,appointment.AptDateTime);");
		}

		[TestMethod]
		public void EditAppointment_RemoveProcedures_DeletesPlannedAppointmentsAfterTheProcedures() {
			string method=Method("Forms","FormApptEdit.cs","butDeleteProc_Click");
			AssertInOrder(method,"Procedures.Delete(","Appointments.DeletePlannedApptsLeftEmpty(");
			Assert.IsFalse(method.Contains("DeleteEmptyAppts("));
		}

		[TestMethod]
		public void Drag_RefusedOrCancelled_LeavesTheProceduresAlone() {
			string methodMoved=ControlAppt("contrApptPanel_ApptMoved");
			//MA-ROUTE-APPT: after the part for appointments saved through the OpenPMS API, which returns.
			AssertInOrder(methodMoved.Substring(Math.Max(methodMoved.IndexOf("if(!MoveAppointment(",StringComparison.Ordinal),0)),"if(!MoveAppointment(","return;","Procedures.SetProvidersInAppointment(");
			string method=ControlAppt("MoveAppointment");
			//RULES-A: double booking is checked once the provider the appointment gets is known.
			AssertInOrder(method,"IsDialogOK","CheckApptProvidersTermDates(","if(IsDoubleBooked(appointmentDropped)) {","ShowAppointmentBlockoutMessage(","TryAdjustAppointmentOp(","CheckFrequency(",
				"IsSpecialtyMismatchAllowed(","AppointmentL.BreakApptHelper(appointmentToBreak,","PatientL.SaveStatusOfAppointment(","MoveValidatedAppointment(");
			int indexFirstWrite=method.IndexOf("AppointmentL.BreakApptHelper(",StringComparison.Ordinal);
			int indexMove=method.IndexOf("MoveValidatedAppointment(",StringComparison.Ordinal);
			Assert.IsFalse(method.Substring(indexFirstWrite,indexMove-indexFirstWrite).Contains("return"),"nothing refuses the move after the first write");
		}

		///<summary>PARITY (docs/port-notes/MA-ROUTE-APPT.md, 26 and 29): through the OpenPMS API a new appointment is stored before its window opens, as the program's row is, and
		///Database Maintenance keeps nothing of appointments to itself.</summary>
		[TestMethod]
		public void Parity_ANewAppointmentIsStoredBeforeItsWindowOpens() {
			AssertInOrder(Method("Main Modules","ControlAppt.Routed.cs","Routed_NewPatientAppt"),"Appointments.ComposeNewAppointment(","AppointmentL.TryStoreDraft(","AppointmentL.MakeEditOfNew(",".ShowDialog()");
			AssertInOrder(RepoFiles.StripLineComments(RepoFiles.Read("OpenPmsDental","Forms","FormApptsOther.cs")),"Appointments.Insert(appointment);","AppointmentL.TryStoreDraft(this,appointment)","AppointmentL.MakeEditOfNew(");
			AssertInOrder(Method("Logic","AppointmentL.cs","CreatePlannedAppt"),"Appointments.Insert(appointment);","TryStoreDraft(null,appointment)","MakeEditOfNew(","ShowDialog()");
			foreach(string fileName in new[] { "FormDatabaseMaintenance.cs","FormDatabaseMaintenancePat.cs" }) {
				Assert.IsFalse(RepoFiles.Read("OpenPmsDental","Forms",fileName).Contains("AppointmentCalls.KeepDirect"),fileName);
			}
		}

		///<summary>MA-ROUTE-APPT, round two: with the area on Edit Appointment asks its save to shorten one of the Chart, Lab picks before the save that stores, and Cancel of one
		///that was never stored is entered. Direct, one that goes to the Unscheduled List keeps its length.</summary>
		[TestMethod]
		public void RoundTwo_EditAppointment_OneSaveForItsPlaceAndItsLabCases() {
			string method=Method("Forms","FormApptEdit.cs","UpdateListAndDB");
			AssertInOrder(method.Substring(Math.Max(method.IndexOf("_isPlaceFittedFromChart=false;",StringComparison.Ordinal),0)),"_isPlaceFittedFromChart=false;","GetApptStatusSelected()!=ApptStatus.UnschedList",
				"_isPlaceFittedFromChart=true;","ControlAppt.TryAdjustAppointmentPattern(");
			AssertInOrder(Method("Forms","FormApptEdit.cs","butLab_Click"),"Routed_PickLabCases()","return;","LabCases.AttachToAppt(");
			AssertInOrder(Method("Forms","FormApptEdit.Routed.cs","Routed_PickLabCases"),"ApptEditRules.IsProcMissing(","formLabCaseSelect.ShowDialog()","UpdateListAndDB(isClosing:false)");
			AssertInOrder(Method("Forms","FormApptEdit.Routed.cs","Routed_Cancelled"),"if(aptNum==0)","AppointmentEdits.CancelUnsaved(","AppointmentEdits.CancelNew(");
			AssertInOrder(Method("Forms","FormApptViews.cs","butCopy_Click"),"ApptViews.MakeCopy(","formApptViewEdit.ApptViewNumCopied=","formApptViewEdit.ShowDialog()");
			AssertInOrder(Method("Forms","FormProvEdit.cs","butSave_Click"),"Providers.Update(ProviderCur);","Providers.RemoveProvFromFutureSchedule(");
		}

		///<summary>Owner, 2026-12-27: a blockout that is also in operatories outside the view is deleted, cut or replaced by a drag only after a question that names them; no paste replaces it.</summary>
		[TestMethod]
		public void ABlockoutAlsoOutsideTheView_IsAskedAboutFirst() {
			AssertInOrder(ControlAppt("menuBlockDelete_Click"),"IsAuthorizedForBlockoutType(BlockoutAction.Delete","if(!IsOkToDeleteOutsideView(schedule,isCut:false)) {","Schedules.DeleteBlockout(");
			AssertInOrder(ControlAppt("menuBlockCut_Click"),"IsAuthorizedForBlockoutType(BlockoutAction.Cut","if(!IsOkToDeleteOutsideView(schedule,isCut:true)) {","_scheduleBlockoutClipboard=schedule.Copy();",
				"Schedules.DeleteBlockout(");
			AssertInOrder(ControlAppt("IsOkToDeleteOutsideView"),"GetOpNamesOutsideView(schedule)","question==null || MsgBox.Show(MsgBoxButtons.OKCancel,question)");
			AssertInOrder(ControlAppt("menuBlockPaste_Click"),"BlockoutsOutsideView.GetPasteOneRefusal(GetOpNamesOutsideView(listSchedulesOverlap.ToArray())","if(refusal!=null) {",
				"Creating this blockout will cause blockouts to overlap.","Schedules.SaveBlockout(");
			AssertInOrder(Method("Main Modules","ControlAppt.Blockouts.cs","contrApptPanel_BlockoutDropped"),"BlockoutsOutsideView.GetReplaceQuestion(","GetOpNamesOutsideView(listSchedulesOverlap.ToArray())",
				"Schedules.DeleteMany(");
		}

		///<summary>MA-ROUTE-APPT and MA-ROUTE-PROC, round three: what the API is specified to do is no longer done beside it.</summary>
		[TestMethod]
		public void RoundThree_NothingIsDoneBesideTheApi() {
			string method=ControlAppt("DeleteWebSchedAsapBlockout_Click");
			AssertInOrder(method,"Security.IsAuthorized(EnumPermType.BlockoutDelete)","AppointmentL.TrySave(this,() => Schedules.DeleteBlockout(schedule,BlockoutAction.Delete));");
			Assert.IsFalse(method.Contains("KeepDirect"));
			AssertInOrder(Method("Forms","FormApptsOther.Routed.cs","Routed_PlaceUnscheduled"),"AppointmentSaves.Place(","TextPlacement=AppointmentL.GetPlacementText(");
			AssertInOrder(Method("Forms","FormApptsOther.Routed.cs","Routed_MakeRecallAtPlace"),"AppointmentL.CreateRecallRouted(","TextPlacement=AppointmentL.GetPlacementText(");
			Assert.IsFalse(Method("Forms","FormProcEdit.Routed.cs","CancelStoredFirst").Contains("Adjustments.Delete("));
			Assert.IsFalse(Method("Forms","FormProcEdit.Routed.cs","CancelStoredFirst").Contains("ExistingAdj_PutBack("));//the API puts it back
			method=RepoFiles.StripLineComments(RepoFiles.GetMethod(RepoFiles.Read("OpenPmsDentalBusiness","Data Interface","Automations.cs"),"Trigger<T>"));
			AssertInOrder(method,"AppointmentPriorityPlace.Automation,listAutomations[i].AutomationNum);","AppointmentSaves.SetType(appointmentNew,listAutomations[i].AppointmentTypeNum,listAutomations[i].AutomationNum);");
			method=Method("Forms","FormProcEdit.Routed.cs","SaveRouted");
			AssertInOrder(method,"LabFees=isLabFeesChanged","procedureSave.SignatureMade=TryMakeSignature();","_apiSigners.HandOver();","_dictationNoteBox?.SavedLater(","ActionCollect(procedureSave,","LogWaiting(procedure.ProcNum);","AfterStored();","ProcedureSaves.Create(","SignAfterSave(isSameSave:isTextChanged,isLocked:isLockedAfter)");
			method=Method("Forms","FormProcTools.cs","butRun_Click");
			AssertInOrder(method,"_isRunEntered=false;","ImportProcCodes(","_isRunEntered=ProceduresArea.IsOn();","ProcedureCodes.TcodesClear(_isRunEntered)","if(!_isRunEntered) {","New Customer Procedure codes tool was run.");
			AssertInOrder(Method("Main Modules","ControlAccount.cs","menuItemQuickProcs_Click"),"QuickCharge_Routed(stringArrayProcCodes);","List<string> listProcCodesAdded","AddProcAndValidate(","SecurityLogs.MakeLogEntry(");
		}

		///<summary>PARITY (docs/port-notes/MA-ROUTE-PROC.md, 31): what needs the number of a new procedure stores it first.</summary>
		[TestMethod]
		public void Parity_ANewProcedureIsStoredBeforeWhatNeedsItsNumber() {
			AssertInOrder(Method("Forms","FormProcEdit.cs","butReferral_Click"),"Routed_TryStoreFirst()","ProcNum=_procedure.ProcNum");
			AssertInOrder(Method("Forms","FormProcEdit.cs","butAddEstimate_Click"),"formInsPlanSelect.ShowDialog()","Routed_TryStoreFirst()","AddEstimate(_procedure");
			AssertInOrder(Method("Forms","FormProcEdit.cs","butAddAdjust_Click"),"EnumPermType.ProcCompleteAddAdj","Routed_TryStoreFirst()","adjustment.ProcNum=_procedure.ProcNum");
			AssertInOrder(Method("Forms","FormProcEdit.cs","butAddExistAdj_Click"),"formAdjustmentPicker.ShowDialog()","Routed_TryStoreFirst()","ExistingAdj_Attach(formAdjustmentPicker.AdjustmentSelected)");
			AssertInOrder(Method("Forms","FormProcEdit.Routed.cs","ClosedRouted"),"CancelStoredFirst()","MarkCpoeInBackground(");
		}

		[TestMethod]
		public void DropFromThePinboard_ChangesThePatientOnlyWhenNothingCanRefuseIt() {
			AssertInOrder(ControlAppt("pinBoard_ApptMovedFromPinboard"),"CheckApptProvidersTermDates(","IsDoubleBooked(","TryAdjustAppointmentOp(","CheckFrequency(",
				"IsSpecialtyMismatchAllowed(","PatientL.SaveStatusOfAppointment(","Appointments.SchedulePlannedApt(","Appointments.Update(","Procedures.SetDateFirstVisit(");
		}

		///<summary>RULES-A (docs/specs/inventory-answers.md, A2).</summary>
		[TestMethod]
		public void DeletePlannedInTheChart_ThePermissionComesBeforeTheQuestion() {
			AssertInOrder(Method("Main Modules","ControlChart.cs","butClear_Click"),"Security.IsAuthorized(EnumPermType.AppointmentDelete)",
				"\"Delete planned appointment(s)?\"","Appointments.DeletePlanned(");
			AssertInOrder(Method("Main Modules","ControlChart.cs","checkDone_Click"),"Security.IsAuthorized(EnumPermType.AppointmentDelete)",
				"\"ALL planned appointment(s) will be deleted. Continue?\"","Appointments.DeletePlanned(","PlannedIsDone=true");
		}

		///<summary>RULES-A (docs/specs/inventory-answers.md, A5).</summary>
		[TestMethod]
		public void ConfirmationList_AStatusSetInTheList_GoesThroughTheSchedulesMethod() {
			string method=Method("Forms","FormConfirmList.cs","comboStatus_SelectionChangeCommitted");
			AssertInOrder(method,"Appointments.SetConfirmed(","EnumPermType.ApptConfirmStatusEdit");
			Assert.IsFalse(method.Contains("Appointments.Update("));
		}

		[TestMethod]
		public void DeleteFromTheModule_TheLastQuestionComesBeforeTheEntryTheNoteAndTheMessage() {
			AssertInOrder(ControlAppt("butDelete_Click"),"\"Delete Appointment?\"","DoApptBreakRequired(","Deleted Appointment & saved note",
				"EnumPermType.AppointmentCompleteDelete,_patient.PatNum","EventTypeHL7.S17","Appointments.Delete(");
		}

		[TestMethod]
		public void UpdateProvs_AsksNothingPerAppointment_AndSaysWhatItSkipped() {
			string method=ControlAppt("MoveAppointment");
			AssertInOrder(method,"DiscountPlanSubs.GetSubForPat(","else if(!isOpUpdate) {","CheckDiscountFrequencyAndValidateDiscountPlanSub(");
			StringAssert.Contains(method,"if(!isOpUpdate && !AppointmentL.IsSpecialtyMismatchAllowed(");
			AssertInOrder(ControlAppt("MoveAppointments"),"listAppointmentsSkipped.Add(appointmentOld)","ShowProvsSkipped(listAppointmentsSkipped)");
			StringAssert.Contains(ControlAppt("GetTextProvsSkipped"),"Done, except");
		}

		[TestMethod]
		public void RecallByDoubleClick_RefusedForTheSpecialty_MakesNothing() {
			string method=Method("Forms","FormApptsOther.cs","MakeRecallAppointment");
			AssertInOrder(method,"IsSpecialtyMismatchAllowed(","CreateRecallApt(","Appointments.Update(");
			Assert.AreEqual(1,Regex.Matches(method,"IsSpecialtyMismatchAllowed").Count);
		}

		[TestMethod]
		public void EditBlockout_ChecksTheTimesFirst_AndKeepsOperatoriesItDoesNotShow() {
			string method=Method("Forms","FormScheduleBlockEdit.cs","butSave_Click");
			AssertInOrder(method,"_schedule.Ops.AddRange(_listOpNumsNotShown)","Schedules.Validate(_schedule)","Schedules.Overlaps(","Schedules.SaveBlockout(_schedule,listOverlapSchedules");
			AssertInOrder(method,"Schedules.Validate(_schedule)","if(IsReadThroughApi)","Schedules.SaveBlockout(_schedule,new List<Schedule>()","AskToReplace)","Schedules.Overlaps(");//the API looks for them itself
			Assert.IsFalse(method.Contains("DeleteMany("));
			StringAssert.Contains(ControlAppt("menuBlockPaste_Click"),"Schedules.SaveBlockout(schedule,listSchedulesOverlap,BlockoutAction.Paste,funcAsk:AppointmentL.Ask)");
		}

		[TestMethod]
		public void ConfirmationList_AMessageThatWasNotSent_MarksNoAppointment() {
			string source=RepoFiles.StripLineComments(RepoFiles.Read("OpenPmsDental","Forms","FormConfirmList.cs"));
			string failed=source.Substring(source.IndexOf("listPatNumsFailed.Add(",StringComparison.Ordinal));
			AssertInOrder(failed,"listAptNumsToUpdate.Clear();","continue;","Appointments.SetConfirmed(");
			AssertInOrder(source.Substring(source.IndexOf("listAptNumsInMessage=confirmMessage.ListAptNums;",StringComparison.Ordinal)),"listAptNumsInMessage=confirmMessage.ListAptNums;","formTxtMsgEdit.SendText(","listAptNumsInMessage[j]");
		}

		///<summary>The sender of the first patient's clinic was kept for the patients of every other clinic, and No to the details of what failed left the count out of the Audit Trail.</summary>
		[TestMethod]
		public void ConfirmationList_EachEmailComesFromItsOwnClinic_AndTheCountIsEnteredBeforeTheQuestions() {
			string method=Method("Forms","FormConfirmList.cs","butEmail_Click");
			AssertInOrder(method,"AskMessages(","emailAddressChosen=comboEmailFrom","for(int i=0;i<gridMain.SelectedIndices.Length;i++)","EmailAddress emailAddress=emailAddressChosen;","EmailAddresses.GetByClinic(","EmailMessages.SendEmail(");
			AssertInOrder(method.Substring(method.IndexOf("countSent++;",StringComparison.Ordinal)),"countSent++;","EnterEmailsSent(countSent);","All emails failed.","Some emails failed to send.");
			AssertInOrder(Method("Forms","FormConfirmList.cs","butText_Click"),"AskMessages(","formTxtMsgEdit.SendText(","ShowNotMarked(");
			AssertInOrder(Method("Forms","FormConfirmList.cs","AskMessages"),"GetAppointmentsForMessages(","LeaveOutDeleted(","ShowDialog(");
		}
	}
}
