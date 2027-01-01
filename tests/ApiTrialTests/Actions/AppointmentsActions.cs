// The appointments and schedule area (docs/specs/api-appointments.md; port note MA-ROUTE-APPT). First an ordinary day at the front desk, then the rest until every operation
// is called.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using ComboBox=OpenPmsDental.UI.ComboBox;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class AppointmentsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Edit Appointment
			new TrialAction("An appointment is made with two procedures",ArrangePlanned,x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Windows[nameof(FormApptEdit)]=form => {
					Get<GridOD>(form,"gridProc").SetAll(true);
					Type(form,"textNote","Bring the X-rays.");
					Press(form,"butSave_Click");
				};
				using FormApptEdit formApptEdit=new FormApptEdit(0,patient.PatNum,true,patient,dateTNew:Slot(9),opNumNew:Rows.GetOperatory().OperatoryNum) { IsNew=true };
				x.Say("Closed with",formApptEdit.ShowDialog());
			}) { Permission=EnumPermType.AppointmentCreate },
			new TrialAction("The note and the length are changed",ArrangeAppointment,x => Edit(x,form => Type(form,"textNote","Running late."))) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("Completed in Edit Appointment",ArrangeToday,x => Edit(x,form => {
				ComboBox comboStatus=Get<ComboBox>(form,"comboStatus");
				comboStatus.SetSelectedEnum(ApptStatus.Complete);
			})) { Permission=EnumPermType.ProcComplCreate },
			//Two people have the visit open. The crown was attached again by the first one's old ticks, and charged.
			new TrialAction("Completed in Edit Appointment after a colleague took the crown off in a second window",ArrangeToday,x => CompleteAfterColleague(x,() => {
				x.Windows[nameof(FormApptEdit)]=form => {
					Press(form,"InvertCurProcSelected",Get<GridOD>(form,"gridProc").ListGridRows.FindIndex(y => ((Procedure)y.Tag).ProcNum==x.Keys["procedure"]));
					Press(form,"butSave_Click");
				};
				using FormApptEdit formApptEdit=new FormApptEdit(x.Keys["appointment"]);
				formApptEdit.ShowDialog();
			})) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("Completed in Edit Appointment after a colleague changed the crown's fee",ArrangeToday,x => CompleteAfterColleague(x,() => RoutedConnection.Arrange(() =>
				DataCore.NonQ("UPDATE procedurelog SET ProcFee=1300 WHERE ProcNum="+POut.Long(x.Keys["procedure"]))))) { Permission=EnumPermType.ProcComplCreate },
			#endregion Edit Appointment

			#region The schedule
			new TrialAction("Moved to another time",ArrangeAppointment,x => InModule(x,controlAppt => {
				Appointment appointmentOld=Appointments.GetOneApt(x.Keys["appointment"]);
				Appointment appointment=appointmentOld.Copy();
				appointment.AptDateTime=appointment.AptDateTime.AddHours(2);
				Press(controlAppt,"contrApptPanel_ApptMoved",controlAppt,new ApptMovedEventArgs { Appt=appointment,ApptOld=appointmentOld });
			})) { Permission=EnumPermType.AppointmentMove },
			new TrialAction("Set Complete on the schedule",ArrangeToday,x => {
				InModule(x,controlAppt => Press(controlAppt,"butComplete_Click"));
				ServedBefore.ShowAccount(x.Keys["patient"]);
			}) { Permission=EnumPermType.ProcComplCreate },
			new TrialAction("Broken",ArrangeAppointment,x => InModule(x,controlAppt => Press(controlAppt,"butBreak_Click"))) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("A recall's appointment, sent to the Unscheduled List, is deleted instead",ArrangeAppointment,x => InModule(x,controlAppt => Press(controlAppt,"butUnsched_Click"))) {
				Permission=EnumPermType.AppointmentMove },
			new TrialAction("Sent to the Unscheduled List",x => ArrangeNoRecall(x,Slot(9)),x => InModule(x,controlAppt => Press(controlAppt,"butUnsched_Click"))) {
				Permission=EnumPermType.AppointmentMove },
			new TrialAction("A completed one is sent to the Unscheduled List",ArrangeCompleted,x => InModule(x,controlAppt => Press(controlAppt,"butUnsched_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.AppointmentCompleteEdit },
			new TrialAction("A completed one is broken",ArrangeCompleted,x => InModule(x,controlAppt => Press(controlAppt,"butBreak_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.AppointmentCompleteEdit },
			new TrialAction("Deleted from the schedule",ArrangeAppointment,x => InModule(x,controlAppt => Press(controlAppt,"butDelete_Click",true))) { Permission=EnumPermType.AppointmentDelete },
			new TrialAction("Confirmed on the schedule",ArrangeAppointment,x => InModule(x,controlAppt => {
				controlAppt.RefreshModuleScreenButtonsRight();
				OpenPmsDental.UI.ListBox listConfirmed=Get<OpenPmsDental.UI.ListBox>(controlAppt,"listConfirmed");
				int y=Enumerable.Range(1,400).First(z => listConfirmed.IndexFromPoint(5,z)==1);//the second status
				Press(controlAppt,"ListConfirmed_MouseDown",listConfirmed,new MouseEventArgs(MouseButtons.Left,1,5,y,0));
			})) { Permission=EnumPermType.ApptConfirmStatusEdit },
			new TrialAction("Put on the ASAP List",ArrangeAppointment,x => InModule(x,controlAppt => Press(controlAppt,"ASAP_Click"))) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("A custom field is filled",ArrangeFieldDef,x => ApptFields.Upsert(new ApptField { AptNum=x.Keys["appointment"],FieldName=FIELD,FieldValue="Needs a ride" },new ApptField())) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A custom field is changed",ArrangeField,x => {
				ApptField apptField=ApptFields.GetForAppt(x.Keys["appointment"]).Single();
				ApptField apptFieldOld=SetupListsL.Copy(apptField);
				apptField.FieldValue="Comes with a friend";
				ApptFields.Upsert(apptField,apptFieldOld);
			}) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A custom field is emptied",ArrangeField,x => {
				ApptField apptField=ApptFields.GetForAppt(x.Keys["appointment"]).Single();
				ApptField apptFieldOld=SetupListsL.Copy(apptField);
				apptField.FieldValue="";
				ApptFields.Upsert(apptField,apptFieldOld);
			}) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("Confirmed in the Confirmation List",ArrangeAppointment,x => {
				x.Windows[nameof(FormConfirmList)]=form => {
					Get<ComboBoxClinicPicker>(form,"comboClinic").ClinicNumSelected=Rows.CLINIC;
					Press(form,"butRefresh_Click");
					GridOD gridMain=Get<GridOD>(form,"gridMain");
					System.Data.DataTable table=Get<System.Data.DataTable>(form,"_tableAppointments");
					int row=Enumerable.Range(0,table.Rows.Count).First(y => PIn.Long(table.Rows[y]["AptNum"].ToString())==x.Keys["appointment"]);
					gridMain.SetSelected(row,true);
					Get<ComboBox>(form,"comboStatus").SelectedIndex=1;
					Press(form,"comboStatus_SelectionChangeCommitted");
				};
				using FormConfirmList formConfirmList=new FormConfirmList();
				formConfirmList.ShowDialog();
			}) { Permission=EnumPermType.ApptConfirmStatusEdit },
			new TrialAction("The recall that is due gets an appointment",x => {
				x.Keys["patient"]=Rows.NewPatient().PatNum;
				RecallRule.ArrangeDue(x.Keys["patient"]);
			},x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				List<InsSub> listInsSubs=InsSubs.RefreshForFam(Patients.GetFamily(patient.PatNum));
				Appointment appointment=AppointmentL.CreateRecallApt(patient,InsPlans.RefreshForSubList(listInsSubs),-1,listInsSubs);
				x.Say("Made",appointment.AptStatus+" "+appointment.Pattern+" "+appointment.ProcDescript);
			}) { Permission=EnumPermType.AppointmentCreate },
			new TrialAction("Automation gives an appointment its type",x => {
				ArrangeAppointment(x);
				x.Keys["type"]=AppointmentTypes.Insert(new AppointmentType { AppointmentTypeName="Long visit",AppointmentTypeColor=System.Drawing.Color.FromArgb(120,180,240),Pattern="//XXXXXXXXXXXX//",ItemOrder=300 });
				Automations.Insert(new Automation { Description="Crowns are long",Autotrigger=EnumAutomationTrigger.ProcSchedule,ProcCodes="D2740",AutoAction=AutomationAction.SetApptType,
					AppointmentTypeNum=x.Keys["type"] });
				AppointmentTypes.RefreshCache();
				Automations.RefreshCache();
			},x => x.Say("Automation happened",Automations.Trigger<string>(EnumAutomationTrigger.ProcSchedule,new List<string> { "D2740" },x.Keys["patient"],
				new Dictionary<long,Dictionary<long,DateTime>>(),y => x.Say("Message",y),(y,z) => true,y => { },y => { },null!,x.Keys["appointment"]))) { Permission=EnumPermType.AppointmentCreate },
			#endregion The schedule

			#region Blockouts
			new TrialAction("A blockout is added",ArrangeDay,x => AtBlockout(x,controlAppt => {
				x.Windows[nameof(FormScheduleBlockEdit)]=form => {
					Type(form,"textNote","Staff training");
					Press(form,"butSave_Click");
				};
				Press(controlAppt,"menuBlockAdd_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.BlockoutAdd },
			new TrialAction("A blockout is edited",ArrangeBlockout,x => AtBlockout(x,controlAppt => {
				x.Windows[nameof(FormScheduleBlockEdit)]=form => {
					Type(form,"textNote","Longer than planned");
					Type(form,"comboStop",DateTime.Today.AddHours(15).ToShortTimeString());
					Press(form,"butSave_Click");
				};
				Press(controlAppt,"menuBlockEdit_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Blockouts },
			new TrialAction("A blockout is copied and pasted",ArrangeBlockout,x => AtBlockout(x,controlAppt => {
				Press(controlAppt,"menuBlockCopy_Click");
				Set(controlAppt,"_dateTimeClickedBlockout",Slot(16));
				Press(controlAppt,"menuBlockPaste_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.BlockoutAdd },
			new TrialAction("A blockout is cut",ArrangeBlockout,x => AtBlockout(x,controlAppt => Press(controlAppt,"menuBlockCut_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.BlockoutDelete },
			new TrialAction("A blockout is deleted",ArrangeBlockout,x => AtBlockout(x,controlAppt => Press(controlAppt,"menuBlockDelete_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.BlockoutDelete },
			new TrialAction("The blockouts of a day in an operatory are cleared",ArrangeBlockout,x => AtBlockout(x,controlAppt => Press(controlAppt,"menuBlockClearOp_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.BlockoutDelete },
			new TrialAction("The blockouts of a day in a clinic are cleared",ArrangeBlockout,x => AtBlockout(x,controlAppt => Press(controlAppt,"menuBlockClearClinic_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.BlockoutDelete },
			new TrialAction("A blockout is dragged to a later time",ArrangeBlockout,x => InModule(x,controlAppt => Press(controlAppt,"contrApptPanel_BlockoutDropped",controlAppt,
				new BlockoutDroppedEventArgs(Schedules.GetDayList(Slot(0)).Single(y => y.ScheduleNum==x.Keys["blockout"]),Rows.GetOperatory().OperatoryNum,Slot(0),TimeSpan.FromHours(15),
					Rows.GetOperatory().OperatoryNum,BlockoutDragKind.Move)))) { User=TrialUser.Administrator,Permission=EnumPermType.Blockouts },
			new TrialAction("A blockout is dragged over the appointment",ArrangeBlockout,x => InModule(x,controlAppt => Press(controlAppt,"contrApptPanel_BlockoutDropped",controlAppt,
				new BlockoutDroppedEventArgs(Schedules.GetDayList(Slot(0)).Single(y => y.ScheduleNum==x.Keys["blockout"]),Rows.GetOperatory().OperatoryNum,Slot(0),TimeSpan.FromHours(9),
					Rows.GetOperatory().OperatoryNum,BlockoutDragKind.Move)))) { User=TrialUser.Administrator,Permission=EnumPermType.Blockouts },
			new TrialAction("The end of a blockout is dragged",ArrangeBlockout,x => InModule(x,controlAppt => Press(controlAppt,"contrApptPanel_BlockoutDropped",controlAppt,
				new BlockoutDroppedEventArgs(Schedules.GetDayList(Slot(0)).Single(y => y.ScheduleNum==x.Keys["blockout"]),Rows.GetOperatory().OperatoryNum,Slot(0),TimeSpan.FromHours(16),
					Rows.GetOperatory().OperatoryNum,BlockoutDragKind.Resize)))) { User=TrialUser.Administrator,Permission=EnumPermType.Blockouts },
			#endregion Blockouts

			#region Laboratories and rules
			new TrialAction("A laboratory is added",x => { },x => EditLaboratory(x,new Laboratory(),true,"butSave_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A laboratory is changed",ArrangeLaboratory,x => EditLaboratory(x,Laboratories.GetOne(x.Keys["laboratory"]),false,"butSave_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A laboratory is deleted",ArrangeLaboratory,x => EditLaboratory(x,Laboratories.GetOne(x.Keys["laboratory"]),false,"butDelete_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A lab case is changed",ArrangeLabCase,x => EditLabCase(x,"butSave_Click")) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A lab case goes with another appointment",x => {
				ArrangeLabCase(x);
				DataCore.NonQ("UPDATE labcase SET AptNum=0 WHERE LabCaseNum="+POut.Long(x.Keys["labcase"]));
			},x => LabCases.AttachToAppt(new List<long> { x.Keys["labcase"] },x.Keys["appointment"])) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A lab case goes with a planned appointment",x => {
				ArrangeLabCase(x);
				DataCore.NonQ("UPDATE labcase SET AptNum=0 WHERE LabCaseNum="+POut.Long(x.Keys["labcase"]));
				DataCore.NonQ("UPDATE appointment SET AptStatus=6 WHERE AptNum="+POut.Long(x.Keys["appointment"]));
			},x => LabCases.AttachToPlannedAppt(new List<long> { x.Keys["labcase"] },x.Keys["appointment"])) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A lab case is deleted",ArrangeLabCase,x => EditLabCase(x,"butDelete_Click")) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A lab case with a slip is not deleted",x => {
				ArrangeLabCase(x);
				Sheet sheet=SheetUtil.CreateSheet(SheetsInternal.GetSheetDef(SheetInternalType.LabSlip),x.Keys["patient"]);
				SheetParameter.SetParameter(sheet,"LabCaseNum",x.Keys["labcase"]);
				Sheets.Insert(sheet);
				Sheets.SaveParameters(sheet);
			},x => EditLabCase(x,"butDelete_Click",isClosedAfter:true)) { Permission=EnumPermType.AppointmentsModule,ChangesNothing="the window refuses" },
			//The second click opens the slip of the first one: a new one would be a row more
			new TrialAction("The slip of a lab case is made and opened again",ArrangeLabCase,x => {
				x.Windows[nameof(FormSheetFillEdit)]=form => {
					x.Say("The note",Get<System.Windows.Forms.TextBox>(form,"textNote").Text);
					Type(form,"textNote","Sample note");
					Press(form,"butOK_Click");
				};
				x.Windows[nameof(FormLabCaseEdit)]=form => {
					Press(form,"butSlip_Click");
					Press(form,"butSlip_Click");
					form.DialogResult=DialogResult.Cancel;
				};
				using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit { LabCaseCur=LabCases.GetOne(x.Keys["labcase"]) };
				x.Say("Closed with",formLabCaseEdit.ShowDialog());
			}) { Permission=EnumPermType.AppointmentsModule,OpenToAnybody=new[] { "saveSheet" } },//the program asks nothing for a new sheet; that a stored one is refused, the forms' actions try
			new TrialAction("A double booking rule is added",x => { },x => {
				x.SayKey("The rule","appointmentrule",AppointmentRules.Insert(MakeRule()));
				AppointmentL.SetInvalid(InvalidType.Views);//as the list of rules when it is closed
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A double booking rule is changed",ArrangeRule,x => {
				AppointmentRule appointmentRuleOld=GetRule(x);
				AppointmentRule appointmentRule=appointmentRuleOld.Clone();
				appointmentRule.CodeEnd="D2799";
				AppointmentRules.Update(appointmentRule,appointmentRuleOld);
				AppointmentL.SetInvalid(InvalidType.Views);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A double booking rule is deleted",ArrangeRule,x => {
				AppointmentRules.Delete(GetRule(x));
				AppointmentL.SetInvalid(InvalidType.Views);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Laboratories and rules
		};

		public static readonly TrialRace[] Races=new TrialRace[0];

		#region Rows
		///<summary>The next weekday but one, at the hour.</summary>
		private static DateTime Slot(int hour) {
			DateTime date=DateTime.Today.AddDays(2);
			while(date.DayOfWeek==DayOfWeek.Saturday || date.DayOfWeek==DayOfWeek.Sunday) {
				date=date.AddDays(1);
			}
			return date.AddHours(hour);
		}

		private static void ArrangePlanned(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",1200).ProcNum;
			trialContext.Keys["second"]=ProcedureT.CreateProcedure(patient,"D1110",ProcStat.TP,"",95).ProcNum;
			RecallRule.ArrangeTrigger();//so the appointment is that of the recall
			RecallRule.ArrangeDue(patient.PatNum);
		}

		///<summary>With both procedures on it.</summary>
		private static void ArrangeAppointment(TrialContext trialContext) {
			ArrangeAppointment(trialContext,Slot(9));
		}

		///<summary>One of a later day cannot be completed.</summary>
		private static void ArrangeToday(TrialContext trialContext) {
			ArrangeAppointment(trialContext,DateTime.Today.AddHours(9));
		}

		private static void ArrangeAppointment(TrialContext trialContext,DateTime dateTime) {
			ArrangePlanned(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,dateTime,Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC);
			trialContext.Keys["appointment"]=appointment.AptNum;
			Procedures.UpdateAptNums(new List<long> { trialContext.Keys["procedure"],trialContext.Keys["second"] },appointment.AptNum,false);
			ServedBefore.SynchRecallsScheduled(patient.PatNum);
		}

		///<summary>With the crown only, which no recall is for.</summary>
		private static void ArrangeNoRecall(TrialContext trialContext,DateTime dateTime) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",1200).ProcNum;
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,dateTime,Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC);
			trialContext.Keys["appointment"]=appointment.AptNum;
			Procedures.UpdateAptNums(new List<long> { trialContext.Keys["procedure"] },appointment.AptNum,false);
		}

		private static void ArrangeCompleted(TrialContext trialContext) {
			ArrangeNoRecall(trialContext,DateTime.Today.AddHours(9));
			Appointments.SetAptStatus(Appointments.GetOneApt(trialContext.Keys["appointment"]),ApptStatus.Complete);
		}

		private const string FIELD="Transport";

		private static void ArrangeFieldDef(TrialContext trialContext) {
			ArrangeAppointment(trialContext);
			if(!ApptFieldDefs.GetExists(x => x.FieldName==FIELD)) {//what is the same on both sides stays for the next action
				ApptFieldDefs.Insert(new ApptFieldDef { FieldName=FIELD,FieldType=ApptFieldType.Text,PickList="" });
				ApptFieldDefs.RefreshCache();
			}
		}

		private static void ArrangeField(TrialContext trialContext) {
			ArrangeFieldDef(trialContext);
			ApptFields.Upsert(new ApptField { AptNum=trialContext.Keys["appointment"],FieldName=FIELD,FieldValue="Needs a ride" },new ApptField());
		}

		///<summary>Without the blockouts of the action before, which stay when both sides did the same.</summary>
		private static void ArrangeDay(TrialContext trialContext) {
			ArrangeAppointment(trialContext);
			foreach(Schedule schedule in Schedules.GetDayList(Slot(0)).Where(x => x.SchedType==ScheduleType.Blockout)) {
				Schedules.Delete(schedule);
			}
		}

		///<summary>From one to two o'clock, in the operatory and on the day of the appointment.</summary>
		private static void ArrangeBlockout(TrialContext trialContext) {
			ArrangeDay(trialContext);
			Schedule schedule=new Schedule { SchedType=ScheduleType.Blockout,SchedDate=Slot(0),StartTime=TimeSpan.FromHours(13),StopTime=TimeSpan.FromHours(14),Note="Training",
				BlockoutType=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true).First().DefNum,Ops=new List<long> { Rows.GetOperatory().OperatoryNum } };
			Schedules.Insert(schedule,true);
			trialContext.Keys["blockout"]=schedule.ScheduleNum;
		}

		private static void ArrangeLaboratory(TrialContext trialContext) {
			Laboratory laboratory=new Laboratory { Description="Synthetic Dental Lab",Phone="(503)555-0170" };
			trialContext.Keys["laboratory"]=Laboratories.Insert(laboratory);
			LabTurnarounds.SetForLab(laboratory.LaboratoryNum,new List<LabTurnaround> { new LabTurnaround { LaboratoryNum=laboratory.LaboratoryNum,Description="Crown",DaysPublished=10,DaysActual=7 } });
		}

		private static void ArrangeLabCase(TrialContext trialContext) {
			ArrangeAppointment(trialContext);
			ArrangeLaboratory(trialContext);
			trialContext.Keys["labcase"]=LabCases.Insert(new LabCase { PatNum=trialContext.Keys["patient"],LaboratoryNum=trialContext.Keys["laboratory"],AptNum=trialContext.Keys["appointment"],
				ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv),DateTimeCreated=DateTime.Today });
		}

		private static AppointmentRule MakeRule() {
			return new AppointmentRule { RuleDesc="Crowns",CodeStart="D2710",CodeEnd="D2794",IsEnabled=true };
		}

		private static void ArrangeRule(TrialContext trialContext) {
			trialContext.Keys["rule"]=AppointmentRules.Insert(MakeRule());
		}

		private static AppointmentRule GetRule(TrialContext trialContext) {
			AppointmentRules.RefreshCache();
			return AppointmentRules.GetDeepCopy().Single(x => x.AppointmentRuleNum==trialContext.Keys["rule"]);
		}
		#endregion Rows

		#region Clicks
		///<summary>As after a right click at one o'clock, where the blockout is.</summary>
		private static void AtBlockout(TrialContext trialContext,Action<ControlAppt> action) {
			InModule(trialContext,controlAppt => {
				Set(controlAppt,"_opNumClickedBlockout",Rows.GetOperatory().OperatoryNum);
				Set(controlAppt,"_dateTimeClickedBlockout",Slot(13));
				action(controlAppt);
			});
		}

		private static void EditLaboratory(TrialContext trialContext,Laboratory laboratory,bool isNew,string handler) {
			trialContext.Windows[nameof(FormLaboratoryEdit)]=form => {
				if(handler=="butSave_Click") {
					Type(form,"textDescription",isNew ? "Example Ceramics" : "Synthetic Dental Lab, Salem");
					Type(form,"textPhone","(503)555-0171");
				}
				Press(form,handler);
			};
			using FormLaboratoryEdit formLaboratoryEdit=new FormLaboratoryEdit { LaboratoryCur=laboratory,IsNew=isNew };
			trialContext.Say("Closed with",formLaboratoryEdit.ShowDialog());
		}

		///<summary>isClosedAfter: the handler leaves the window open.</summary>
		private static void EditLabCase(TrialContext trialContext,string handler,bool isClosedAfter=false) {
			trialContext.Windows[nameof(FormLabCaseEdit)]=form => {
				if(handler=="butSave_Click") {
					Type(form,"textInstructions","Shade A2.");
					Type(form,"textLabFee","145.50");
				}
				Press(form,handler);
				if(isClosedAfter) {
					form.DialogResult=DialogResult.Cancel;
				}
			};
			using FormLabCaseEdit formLabCaseEdit=new FormLabCaseEdit { LabCaseCur=LabCases.GetOne(trialContext.Keys["labcase"]) };
			trialContext.Say("Closed with",formLabCaseEdit.ShowDialog());
		}

		private static void Edit(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormApptEdit)]=form => {
				action(form);
				Press(form,"butSave_Click");
			};
			using FormApptEdit formApptEdit=new FormApptEdit(trialContext.Keys["appointment"]);
			trialContext.Say("Closed with",formApptEdit.ShowDialog());
		}

		///<summary>The visit is open here, and set to Complete; a colleague changes one of its procedures; Save. Through the API the window says so once, saves nothing, and saves with the next Save. The program on the
		///database goes by its old ticks: there the colleague is first, so that both sides have to end alike.</summary>
		private static void CompleteAfterColleague(TrialContext trialContext,Action colleague) {
			bool isRouted=OpenPmsDentalBusiness.Api.ApiRouting.IsReadInThisBuild(OpenPmsDentalBusiness.Api.ApiArea.Appointments);
			if(!isRouted) {
				colleague();
			}
			trialContext.Windows[nameof(FormApptEdit)]=form => {
				Get<ComboBox>(form,"comboStatus").SetSelectedEnum(ApptStatus.Complete);
				if(isRouted) {
					colleague();
				}
				Press(form,"butSave_Click");
				if(!isRouted) {
					return;
				}
				int countTold=trialContext.Said.RemoveAll(x => x.Contains("were changed in another window or on another computer",StringComparison.Ordinal));//this side's alone
				if(countTold!=1 || form.DialogResult!=DialogResult.None) {
					trialContext.Say("NOT TOLD FIRST",countTold+" messages, closed with "+form.DialogResult);
					return;
				}
				Press(form,"butSave_Click");
			};
			using FormApptEdit formApptEdit=new FormApptEdit(trialContext.Keys["appointment"]);
			trialContext.Say("Closed with",formApptEdit.ShowDialog());
		}

		///<summary>The Appointments module on the appointment's day, with the appointment selected.</summary>
		private static void InModule(TrialContext trialContext,Action<ControlAppt> action) {
			using ControlAppt controlAppt=new ControlAppt();
			controlAppt.InitializeOnStartup();
			controlAppt.ModuleSelectedGoToAppt(trialContext.Keys["appointment"],Appointments.GetOneApt(trialContext.Keys["appointment"]).AptDateTime.Date);
			WindowParts.WaitForReads();
			action(controlAppt);
		}
		#endregion Clicks
	}
}
