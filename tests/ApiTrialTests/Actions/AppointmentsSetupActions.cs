// The appointments and schedule area (docs/specs/api-appointments.md; port note MA-ROUTE-APPT): what is done to appointments, schedules and their setup outside of the
// Appointments module's own buttons (AppointmentsActions).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using UnitTestsWeb;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class AppointmentsSetupActions {
		private const EnumPermType SETUP=EnumPermType.Setup;

		public static readonly TrialAction[] Actions=new[] {
			#region Appointments
			new TrialAction("The length of an appointment is dragged",Arrange,x => {
				Appointment appointmentOld=GetAppointment(x);
				Appointment appointment=appointmentOld.Copy();
				appointment.Pattern="//XXXXXXXX//";
				Appointments.SetPattern(appointmentOld,appointment.Pattern);
				if(!OpenPmsDentalBusiness.Api.AppointmentsArea.AppointmentCalls.IsOn()) {//as the schedule; the API writes the line itself
					SecurityLogs.MakeLogEntry(EnumPermType.AppointmentEdit,appointment.PatNum,Appointments.AppendAuditDetail("Appointment resized from the appointment module.",
						Appointments.GetChangeSummary(appointmentOld,appointment)),appointment.AptNum,appointmentOld.DateTStamp);
				}
			}) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("Every appointment's length is locked",Arrange,x => Appointments.SetAptTimeLocked()) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The insurance plans of a patient's appointments are set again",x => {
				Arrange(x);
				InsuranceT.AddInsurance(Patients.GetPat(x.Keys["patient"]),"Example Carrier");
			},x => Appointments.UpdateInsPlansForPat(x.Keys["patient"])) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("The descriptions of appointments are written again",x => {
				Arrange(x);
				DataCore.NonQ("UPDATE appointment SET ProcDescript='' WHERE AptNum="+POut.Long(x.Keys["appointment"]));
			},x => Appointments.UpdateProcDescriptForAppts(new List<Appointment> { GetAppointment(x) })) { Permission=EnumPermType.AppointmentsModule },
			new TrialAction("A new appointment is given up",ArrangePatient,x => {
				Patient patient=Patients.GetPat(x.Keys["patient"]);
				x.Windows[nameof(FormApptEdit)]=form => {
					form.DialogResult=System.Windows.Forms.DialogResult.Cancel;
					form.Close();
				};
				using FormApptEdit formApptEdit=new FormApptEdit(0,patient.PatNum,true,patient,dateTNew:Day().AddHours(9),opNumNew:Rows.GetOperatory().OperatoryNum) { IsNew=true };
				x.Say("Closed with",formApptEdit.ShowDialog());
			}) { Permission=EnumPermType.AppointmentCreate },
			new TrialAction("Two planned appointments change places",ArrangePlanned,x => InChart(x,controlChart => {
				Get<GridOD>(controlChart,"gridPlanned").SetSelected(0,true);
				Press(controlChart,"butDown_Click");
			})) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("The planned appointments are done",ArrangePlanned,x => InChart(x,controlChart => {
				Get<CheckBox>(controlChart,"checkDone").Checked=true;
				Press(controlChart,"checkDone_Click");
			})) { Permission=EnumPermType.AppointmentDelete },
			new TrialAction("A planned appointment goes from the pinboard onto the schedule",ArrangePlanned,x => InSchedule(x,x.Keys["planned1"],controlAppt => {
				PinBoard pinBoard=Get<PinBoard>(controlAppt,"pinBoard");
				ControlApptPanel contrApptPanel=Get<ControlApptPanel>(controlAppt,"contrApptPanel");
				PinBoardItem pinBoardItem=pinBoard.ListPinBoardItems.Single();
				pinBoard.SelectedIndex=0;
				pinBoard.SetBitmapTempPinAppt(new System.Drawing.Bitmap(pinBoardItem.BitmapAppt));//as the mouse goes down on it
				int yPos=Enumerable.Range(1,5000).First(y => contrApptPanel.YPosToTime(y)>=TimeSpan.FromHours(10));
				int xPos=Enumerable.Range(1,5000).First(y => {
					contrApptPanel.RoundToNearestDateAndOp(y,out DateTime _,out int opIdx,pinBoardItem.BitmapAppt.Width);
					return opIdx>=0 && contrApptPanel.ListOpsVisible[opIdx].OperatoryNum==Rows.GetOperatory().OperatoryNum;
				});
				Press(controlAppt,"pinBoard_ApptMovedFromPinboard",pinBoard,new ApptFromPinboardEventArgs { DataRowAppt=pinBoardItem.DataRowAppt,BitmapAppt=pinBoardItem.BitmapAppt,
					Location=new System.Drawing.Point(contrApptPanel.Left+xPos,contrApptPanel.Top+yPos) });
			})) { Permission=EnumPermType.AppointmentMove },
			new TrialAction("Another provider is chosen on the pinboard",x => {
				ArrangePlanned(x);
				x.Keys["provider"]=ProviderT.CreateProvider("TRPC");
			},x => InSchedule(x,x.Keys["planned1"],controlAppt => {
				x.Windows[nameof(FrmProviderPick)]=form => {
					object gridMain=Get<object>(form,"gridMain");
					gridMain.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(gridMain,new object[] { Providers.GetIndex(x.Keys["provider"]),true });
					Press(form,"butSave_Click");
				};
				PinBoard pinBoard=Get<PinBoard>(controlAppt,"pinBoard");
				pinBoard.SelectedIndex=0;
				Press(pinBoard,"menuItemProv_Click");
			})) { Permission=EnumPermType.AppointmentEdit },
			new TrialAction("A planned appointment is made",ArrangeToPlan,x => {
				x.Windows[nameof(FormApptEdit)]=form => Press(form,"butSave_Click");
				x.Say("Planned",AppointmentL.CreatePlannedAppt(Patients.GetPat(x.Keys["patient"]),1,new List<long> { x.Keys["procedure"] }));
			}) { Permission=EnumPermType.AppointmentCreate },
			new TrialAction("A planned appointment is given up",ArrangeToPlan,x => {
				x.Windows[nameof(FormApptEdit)]=form => form.DialogResult=System.Windows.Forms.DialogResult.Cancel;
				x.Say("Planned",AppointmentL.CreatePlannedAppt(Patients.GetPat(x.Keys["patient"]),1,new List<long> { x.Keys["procedure"] }));
			}) { Permission=EnumPermType.AppointmentCreate },
			#endregion Appointments

			#region Schedules
			new TrialAction("The schedule of a provider's day is cleared",ArrangeSchedule,
				x => Schedules.Clear(Day(),Day(),new List<long> { x.Keys["provider"] },new List<long>(),false,false,true,0)) { User=TrialUser.Administrator,Permission=EnumPermType.Schedules },
			new TrialAction("A provider who left is taken off the coming schedule",ArrangeSchedule,x => Providers.RemoveProvsFromFutureSchedule(new List<long> { x.Keys["provider"] })) {
				User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The hours of a provider are deleted in Edit Day",ArrangeSchedule,x => {
				x.Windows[nameof(FormScheduleDayEdit)]=form => {
					Press(form,"butDelete_Click");
					Press(form,"butSave_Click");
				};
				using FormScheduleDayEdit formScheduleDayEdit=new FormScheduleDayEdit(Day(),0,provAbbr:"TRPS",isFromSchedule:true);
				x.Say("Closed with",formScheduleDayEdit.ShowDialog());
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Schedules },
			new TrialAction("The blockouts of a day are copied to the day after",ArrangeView,x => {
				CopyBlockouts(x,Day(),"butCopyDay_Click");
				CopyBlockouts(x,Day().AddDays(1),"butPaste_Click");
			}) { Permission=EnumPermType.BlockoutAdd },
			#endregion Schedules

			#region Setup
			new TrialAction("An operatory is renamed",x => { },x => {
				List<Operatory> listOld=Operatories.GetDeepCopy();
				List<Operatory> listNew=listOld.Select(y => y.Copy()).ToList();
				listNew.Single(y => y.OperatoryNum==Rows.GetOperatory().OperatoryNum).OpName="Room by the window";
				SaveOperatories(listNew,listOld);
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("An operatory is added",x => { },x => {
				List<Operatory> listOld=Operatories.GetDeepCopy();
				List<Operatory> listNew=listOld.Select(y => y.Copy()).ToList();
				listNew.Add(new Operatory { OpName="Room for children",Abbrev="KIDS",ClinicNum=Rows.CLINIC });
				SaveOperatories(listNew,listOld);
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("Two operatories are merged",x => {
				Arrange(x);
				x.Keys["second"]=Operatories.Insert(new Operatory { OpName="Old room",Abbrev="OLD",ItemOrder=200,ClinicNum=Rows.CLINIC });
				Operatories.RefreshCache();
				Appointment appointmentOld=GetAppointment(x);
				Appointment appointment=appointmentOld.Copy();
				appointment.Op=x.Keys["second"];
				Appointments.Update(appointment,appointmentOld);
			},x => {
				Operatories.MergeOperatoriesIntoMaster(Rows.GetOperatory().OperatoryNum,new List<long> { x.Keys["second"] },new List<Appointment> { GetAppointment(x) },y => "Yes");
				AppointmentL.SetInvalid(InvalidType.Operatories);
			}) {
				User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("An appointment view is changed",ArrangeView,x => EditView(x,form => Type(form,"textDescription","Two rooms, morning"),"butSave_Click")) {
				User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("An appointment view is deleted",ArrangeView,x => EditView(x,form => { },"butDelete_Click")) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("An appointment view is copied",ArrangeView,x => InViews(x,form => {
				x.Windows[nameof(FormApptViewEdit)]=formEdit => Press(formEdit,"butSave_Click");
				Press(form,"butCopy_Click");
			})) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("An appointment view goes up in the list",ArrangeView,x => InViews(x,form => Press(form,"butUp_Click"))) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The schedule of a day is pasted on the day after",x => {
				ArrangeSchedule(x);
				Schedules.DeleteMany(GetHolidays().Select(y => y.ScheduleNum).ToList());//the made-up practice has one a month ahead, which the day after is on some days of the year
			},PasteOnTheDayAfter) { User=TrialUser.Administrator,Permission=EnumPermType.Schedules },
			new TrialAction("The schedule of a day is pasted on a holiday of the practice",x => {
				ArrangeSchedule(x);
				if(GetHolidays().Count==0) {
					Schedules.Insert(new Schedule { SchedType=ScheduleType.Practice,Status=SchedStatus.Holiday,SchedDate=Day().AddDays(1),Note="Closed" },true);
				}
			},PasteOnTheDayAfter) { User=TrialUser.Administrator,Permission=EnumPermType.Schedules },
			new TrialAction("An employee is deleted",x => x.Keys["employee"]=Employees.Insert(new Employee { FName="Sam",LName="Example" }),x => {
				Employees.Delete(x.Keys["employee"]);
				AppointmentL.SetInvalid(InvalidType.Employees);
			}) {
				User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("Two appointment types change places",x => { },x => {
				x.Windows[nameof(FormApptTypes)]=form => {
					Get<GridOD>(form,"gridMain").SetSelected(0,true);
					Press(form,"butDown_Click");
					form.Close();
				};
				using FormApptTypes formApptTypes=new FormApptTypes();
				formApptTypes.ShowDialog();
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The appointments of an operatory get its providers",x => {
				Arrange(x);
				x.Keys["provider"]=ProviderT.CreateProvider("TRPO");
				x.Keys["operatory"]=Operatories.Insert(new Operatory { OpName="Room for crowns",Abbrev="CRWN",ItemOrder=201,ClinicNum=Rows.CLINIC,ProvDentist=x.Keys["provider"] });
				Operatories.RefreshCache();
				Appointment appointmentOld=GetAppointment(x);
				Appointment appointment=appointmentOld.Copy();
				appointment.Op=x.Keys["operatory"];
				Appointments.Update(appointment,appointmentOld);
			},x => {
				using ControlAppt controlAppt=new ControlAppt();
				controlAppt.InitializeOnStartup();
				controlAppt.ModuleSelected(x.Keys["patient"]);
				WindowParts.WaitForReads();
				x.Windows[nameof(FormOperatoryEdit)]=form => Press(form,"ButUpdateProvs_Click");
				using FormOperatoryEdit formOperatoryEdit=new FormOperatoryEdit(Operatories.GetOperatory(x.Keys["operatory"])) { ControlApptRef=controlAppt,ListOperatories=Operatories.GetDeepCopy() };
				formOperatoryEdit.ShowDialog();
			}) { User=TrialUser.Administrator,Permission=SETUP },
			new TrialAction("The appointment view of a user is remembered",ArrangeView,x => UserodApptViews.InsertOrUpdate(Security.CurUser.UserNum,Rows.CLINIC,x.Keys["view"])),
			#endregion Setup
		};

		///<summary>As the window Operatories when it closes.</summary>
		private static void SaveOperatories(List<Operatory> listNew,List<Operatory> listOld) {
			for(int i=0;i<listNew.Count;i++) {
				listNew[i].ItemOrder=i;
			}
			Operatories.Sync(listNew,listOld);
			AppointmentL.SetInvalid(InvalidType.Operatories);
		}

		///<summary>A Monday four weeks from now: the windows show the days of work.</summary>
		private static DateTime Day() {
			DateTime date=DateTime.Today.AddDays(28);
			return date.AddDays((8-(int)date.DayOfWeek)%7);
		}

		private static Appointment GetAppointment(TrialContext trialContext) {
			return Appointments.GetOneApt(trialContext.Keys["appointment"]);
		}

		private static void Arrange(TrialContext trialContext) {
			Patient patient=Rows.NewPatient();
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(patient,"D2740",ProcStat.TP,"3",1200).ProcNum;
			trialContext.Keys["appointment"]=AppointmentT.CreateAppointment(patient.PatNum,Day().AddHours(9),Rows.GetOperatory().OperatoryNum,patient.PriProv,clinicNum:Rows.CLINIC).AptNum;
			Procedures.UpdateAptNums(new List<long> { trialContext.Keys["procedure"] },trialContext.Keys["appointment"],false);
		}

		private static void ArrangePatient(TrialContext trialContext) {
			trialContext.Keys["patient"]=Rows.NewPatient().PatNum;
		}

		private static void ArrangeToPlan(TrialContext trialContext) {
			ArrangePatient(trialContext);
			trialContext.Keys["procedure"]=ProcedureT.CreateProcedure(Patients.GetPat(trialContext.Keys["patient"]),"D2740",ProcStat.TP,"3",1200).ProcNum;
		}

		private static void ArrangePlanned(TrialContext trialContext) {
			ArrangePatient(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			for(int i=1;i<=2;i++) {
				long procNum=ProcedureT.CreateProcedure(patient,i==1 ? "D2740" : "D2391",ProcStat.TP,i==1 ? "3" : "14",200*i).ProcNum;
				long aptNum=AppointmentT.CreateAppointment(patient.PatNum,DateTime.MinValue,0,patient.PriProv,aptStatus:ApptStatus.Planned,clinicNum:Rows.CLINIC).AptNum;
				Procedures.UpdateAptNums(new List<long> { procNum },aptNum,true);
				DataCore.NonQ("UPDATE appointment SET ItemOrderPlanned="+POut.Int(i)+" WHERE AptNum="+POut.Long(aptNum));
				trialContext.Keys["planned"+i]=aptNum;
			}
		}

		///<summary>The schedule two days from now, with the appointment on the pinboard.</summary>
		private static void InSchedule(TrialContext trialContext,long aptNum,Action<ControlAppt> action) {
			using ControlAppt controlAppt=new ControlAppt();
			controlAppt.InitializeOnStartup();
			controlAppt.ModuleSelectedWithPinboard(trialContext.Keys["patient"],new List<long> { aptNum },Day(),showSearch:false);
			WindowParts.WaitForReads();
			action(controlAppt);
		}

		private static void InChart(TrialContext trialContext,Action<ControlChart> action) {
			ChartHost.InChart(trialContext.Keys["patient"],action);
		}

		private static void CopyBlockouts(TrialContext trialContext,DateTime date,string handler) {
			trialContext.Windows[nameof(FormBlockoutCutCopyPaste)]=form => Press(form,handler);
			using FormBlockoutCutCopyPaste formBlockoutCutCopyPaste=new FormBlockoutCutCopyPaste { DateSelected=date,ApptViewNum=trialContext.Keys["view"] };
			formBlockoutCutCopyPaste.ShowDialog();
		}

		private static List<Schedule> GetHolidays() {
			return Schedules.GetAllHolidaysForDateRange(Day().AddDays(1),Day().AddDays(1),includePNotes:true,includeCNotes:true,clinicNum:0);
		}

		private static void PasteOnTheDayAfter(TrialContext trialContext) {
			trialContext.Windows[nameof(FormSchedule)]=form => {
				Get<System.Windows.Forms.Control>(form,"textDateFrom").Text=Day().ToShortDateString();
				Get<System.Windows.Forms.Control>(form,"textDateTo").Text=Day().AddDays(6).ToShortDateString();
				OpenPmsDental.UI.ListBox listBoxProvs=Get<OpenPmsDental.UI.ListBox>(form,"listBoxProvs");
				List<Provider> listProviders=Get<List<Provider>>(form,"_listProviders");
				listBoxProvs.ClearSelected();
				listBoxProvs.SetSelected(listProviders.FindIndex(y => y.ProvNum==trialContext.Keys["provider"]));
				Press(form,"butRefresh_Click");
				GridOD gridMain=Get<GridOD>(form,"gridMain");
				gridMain.SetSelected(new System.Drawing.Point(0,0));
				Press(form,"butCopyDay_Click");
				gridMain.SetSelected(new System.Drawing.Point(1,0));
				Press(form,"butPaste_Click");
			};
			using FormSchedule formSchedule=new FormSchedule();
			formSchedule.ShowDialog();
		}

		private static void ArrangeSchedule(TrialContext trialContext) {
			trialContext.Keys["provider"]=ProviderT.CreateProvider("TRPS");
			Schedules.Insert(new Schedule { SchedType=ScheduleType.Provider,ProvNum=trialContext.Keys["provider"],SchedDate=Day(),StartTime=TimeSpan.FromHours(8),StopTime=TimeSpan.FromHours(12) },true);
		}

		private static void ArrangeView(TrialContext trialContext) {
			ApptView apptView=new ApptView { Description="Two rooms",RowsPerIncr=1,ItemOrder=200,ClinicNum=Rows.CLINIC,ApptTimeScrollStart=TimeSpan.FromHours(8) };
			ApptViews.Insert(apptView);
			trialContext.Keys["view"]=apptView.ApptViewNum;
			ApptViewItems.Insert(new ApptViewItem { ApptViewNum=apptView.ApptViewNum,OpNum=Rows.GetOperatory().OperatoryNum });
			ApptViewItems.Insert(new ApptViewItem { ApptViewNum=apptView.ApptViewNum,ProvNum=PrefC.GetLong(PrefName.PracticeDefaultProv) });
			ApptViewItems.Insert(new ApptViewItem { ApptViewNum=apptView.ApptViewNum,ElementDesc="PatientName",ElementAlignment=ApptViewAlignment.Main });
			Schedules.Insert(new Schedule { SchedType=ScheduleType.Blockout,SchedDate=Day(),StartTime=TimeSpan.FromHours(13),StopTime=TimeSpan.FromHours(14),Note="Training",
				BlockoutType=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true).First().DefNum,Ops=new List<long> { Rows.GetOperatory().OperatoryNum } },true);
			ApptViews.RefreshCache();
			ApptViewItems.RefreshCache();
		}

		///<summary>The list of views with the arranged one selected.</summary>
		private static void InViews(TrialContext trialContext,Action<System.Windows.Forms.Form> action) {
			trialContext.Windows[nameof(FormApptViews)]=form => {
				Get<ComboBoxClinicPicker>(form,"comboClinic").ClinicNumSelected=Rows.CLINIC;
				Press(form,"FillViewList");
				Get<OpenPmsDental.UI.ListBox>(form,"listViews").SelectedIndex=Get<List<ApptView>>(form,"_listApptViews").FindIndex(x => x.ApptViewNum==trialContext.Keys["view"]);
				action(form);
			};
			using FormApptViews formApptViews=new FormApptViews();
			formApptViews.ShowDialog();
		}

		private static void EditView(TrialContext trialContext,Action<System.Windows.Forms.Form> action,string handler) {
			trialContext.Windows[nameof(FormApptViewEdit)]=form => {
				action(form);
				Press(form,handler);
			};
			using FormApptViewEdit formApptViewEdit=new FormApptViewEdit { ApptViewCur=ApptViews.GetWhere(x => x.ApptViewNum==trialContext.Keys["view"]).Single() };
			trialContext.Say("Closed with",formApptViewEdit.ShowDialog());
			AppointmentL.SetInvalid(InvalidType.Views);//as the list of views when it is closed
		}
	}
}
