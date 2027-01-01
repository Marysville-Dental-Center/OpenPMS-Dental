// The time clock area (docs/specs/api-accounting-time-supplies.md; port note MA-ROUTE-ACCT): punches, time cards, employees, pay periods and time card rules.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	///<summary>The actions stand in two pay periods of their own, a past one of two weeks and the one of today, in the place of the practice's of that time.</summary>
	public static class TimeClockActions {
		private const int DAYS_PAST=28;

		public static readonly TrialAction[] Actions=new[] {
			#region Punches
			new TrialAction("A new employee clocks in",ArrangeEmployee,x => Punch(x,"butClockIn_Click")),
			new TrialAction("An employee clocks in again the next day",x => {
				ArrangeEmployee(x);
				Work(x,DAYS_PAST-1,8,17);
			},x => Punch(x,"butClockIn_Click")),
			new TrialAction("An employee clocks out for the day",ArrangeAtWork,x => Punch(x,"butClockOut_Click",TimeClockStatus.Home)),
			new TrialAction("An employee clocks out for lunch",ArrangeAtWork,x => Punch(x,"butClockOut_Click",TimeClockStatus.Lunch)),
			new TrialAction("An employee clocks out for a break",x => {
				ArrangeAtWork(x);
				SetPref(PrefName.ClockEventAllowBreak,"1");
			},x => Punch(x,"butClockOut_Click",TimeClockStatus.Break)),
			new TrialAction("An employee comes back from a break",x => {
				ArrangeAtWork(x);
				SetPref(PrefName.ClockEventAllowBreak,"1");
				ClockEvents.ClockOut(x.Keys["employee"],TimeClockStatus.Break);
				Employees.UpdateClockStatus(x.Keys["employee"]);//as the time clock does after each punch
				Employees.RefreshCache();
			},x => Punch(x,"butClockIn_Click")),
			new TrialAction("An employee clocks in too early",x => {
				ArrangeEmployee(x);
				AddRule(x,new TimeCardRule { MinClockInTime=new TimeSpan(23,59,0) });
			},x => Punch(x,"butClockIn_Click")) { ChangesNothing="the window refuses" },
			#endregion Punches

			#region Corrections
			new TrialAction("The hours of a clock event are corrected",ArrangeDay,x => EditClockEvent(x,form => {
				Type(form,"textTimeDisplayed2",Day(1).AddHours(17.5).ToString());
				Type(form,"textAdjust","-0:15");
				Type(form,"textOTimeHours","0:30");
				Type(form,"textNote","Forgot to clock out.");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("The overrides of a clock event are taken out",x => {
				ArrangeDay(x);
				ClockEvent clockEvent=ClockEvents.GetOne(x.Keys["clockevent"]);
				clockEvent.AdjustIsOverridden=true;
				clockEvent.Adjust=TimeSpan.FromMinutes(-20);
				clockEvent.OTimeHours=TimeSpan.FromMinutes(45);
				ClockEvents.Update(clockEvent);
			},x => EditClockEvent(x,form => {
				Type(form,"textAdjust","");
				Type(form,"textOTimeHours","");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("A missing clock-out is typed in",x => {
				ArrangeEmployee(x);
				x.Keys["clockevent"]=ClockEventT.InsertWorkPeriod(x.Keys["employee"],Day(1).AddHours(8),DateTime.MinValue);
			},x => {
				SayTimeEntered2(x,"before");
				EditClockEvent(x,form => {
					Type(form,"textTimeDisplayed2",Day(1).AddHours(17).ToString());
					Press(form,"butSave_Click");
				});
				SayTimeEntered2(x,"after");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("A clock-out whose entered time is empty is corrected",x => {
				ArrangeDay(x);
				DataCore.NonQ("UPDATE clockevent SET TimeEntered2='0001-01-01 00:00:00' WHERE ClockEventNum="+POut.Long(x.Keys["clockevent"]));
			},x => {
				SayTimeEntered2(x,"before");
				EditClockEvent(x,form => {
					Type(form,"textTimeDisplayed2",Day(1).AddHours(17.5).ToString());
					Press(form,"butSave_Click");
				});
				SayTimeEntered2(x,"after");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("A clock-out ahead of time is typed in",ArrangeAtWork,x => EditClockEvent(x,form => {
				Type(form,"textTimeDisplayed2",DateTime.Today.AddDays(1).AddHours(17).ToString());
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("A clock event is deleted",x => {
				ArrangeDay(x);
				x.Kept["clockevent"]=ClockEvents.GetOne(x.Keys["clockevent"]);
			},x => EditClockEvent(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardDeleteEntry,PermissionBefore=EnumPermType.TimecardsEditAll,DaysAgo=DAYS_PAST-1,
				ChangeBack=x => OpenPmsDentalBusiness.Crud.ClockEventCrud.Insert((ClockEvent)x.Kept["clockevent"],true) },
			new TrialAction("An adjustment is added to a time card",ArrangeDay,x => InTimeCard(x,form => {
				x.Windows[nameof(FormTimeAdjustEdit)]=formAdjust => {
					Type(formAdjust,"textTimeEntry",Day(1).AddHours(12).ToString());
					Type(formAdjust,"textHours","1:30");
					Type(formAdjust,"textNote","Training at home.");
					Press(formAdjust,"butSave_Click");
				};
				Press(form,"butAdj_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("An adjustment of overtime is added",ArrangeDay,x => InTimeCard(x,form => {
				x.Windows[nameof(FormTimeAdjustEdit)]=formAdjust => {
					Type(formAdjust,"textTimeEntry",Day(2).ToString());
					Type(formAdjust,"textHours","2");
					Get<OpenPmsDental.UI.CheckBox>(formAdjust,"checkOvertime").Checked=true;
					Press(formAdjust,"butSave_Click");
				};
				Press(form,"butAdj_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("An adjustment is changed",ArrangeAdjustment,x => EditAdjustment(x,form => {
				Type(form,"textHours","-0:30");
				Type(form,"textNote","Left early.");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("An adjustment is deleted",x => {
				ArrangeAdjustment(x);
				x.Kept["timeadjust"]=OpenPmsDentalBusiness.Crud.TimeAdjustCrud.SelectOne(x.Keys["timeadjust"]);
			},x => EditAdjustment(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll,ChangeBack=x => OpenPmsDentalBusiness.Crud.TimeAdjustCrud.Insert((TimeAdjust)x.Kept["timeadjust"],true) },
			new TrialAction("The pay period of an employee gets a note",ArrangeDay,x => InTimeCard(x,form => {
				Type(form,"textNote","Vacation from Thursday on.");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("The note of a pay period is changed",x => {
				ArrangeDay(x);
				TimeAdjusts.SavePayPeriodNote(new TimeAdjust { EmployeeNum=x.Keys["employee"],TimeEntry=PayPeriods.GetDeepCopy()[GetIdxPast()].DateStart,IsAuto=false },"First note");
			},x => InTimeCard(x,form => {
				Type(form,"textNote","Second note");
				Press(form,"butSave_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			#endregion Corrections

			#region Calculations
			new TrialAction("Calc Daily: more than eight hours a day",x => {
				ArrangeWeek(x);
				AddRule(x,new TimeCardRule { OverHoursPerDay=TimeSpan.FromHours(8) });
			},x => InTimeCard(x,form => Press(form,"butCalcDaily_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Calc Daily: another rate before eight and after five",x => {
				ArrangeWeek(x);
				AddRule(x,new TimeCardRule { BeforeTimeOfDay=TimeSpan.FromHours(8) });
				AddRule(x,new TimeCardRule { AfterTimeOfDay=TimeSpan.FromHours(17) });
			},x => InTimeCard(x,form => Press(form,"butCalcDaily_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Calc Daily: the third rate at the weekend",x => {
				ArrangeWeek(x);
				for(int i=1;i<14;i++) {
					if(Day(i).DayOfWeek==DayOfWeek.Saturday) {
						Work(x,i,9,13);
					}
				}
				AddRule(x,new TimeCardRule { HasWeekendRate3=true });
			},x => InTimeCard(x,form => Press(form,"butCalcDaily_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Calc Daily: breaks that were too long",x => {
				ArrangeWeek(x);
				SetPref(PrefName.ClockEventAllowBreak,"1");
				SetPref(PrefName.TimeCardsMakesAdjustmentsForOverBreaks,"1");
				ClockEventT.InsertBreak(x.Keys["employee"],WorkDay().AddHours(10),25);
				ClockEventT.InsertBreak(x.Keys["employee"],WorkDay().AddHours(15),20);
			},x => InTimeCard(x,form => Press(form,"butCalcDaily_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Calc Daily: a clock-out is missing",x => {
				ArrangeWeek(x);
				ClockEventT.InsertWorkPeriod(x.Keys["employee"],Day(8).AddHours(8),DateTime.MinValue);
				AddRule(x,new TimeCardRule { OverHoursPerDay=TimeSpan.FromHours(8) });
			},x => InTimeCard(x,form => Press(form,"butCalcDaily_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll,ChangesNothing="the window refuses" },
			new TrialAction("Calc Weekly: more than forty hours",ArrangeWeek,x => InTimeCard(x,form => Press(form,"butCalcWeekOT_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Calc Weekly once more after a day was added",x => {
				ArrangeWeek(x);
				TimeCardRules.CalculateWeeklyOvertime(Employees.GetEmp(x.Keys["employee"]),Day(0),Day(13));
				Work(x,12,8,18);
			},x => InTimeCard(x,form => Press(form,"butCalcWeekOT_Click"))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Manage Time Cards: Calc Daily for one employee",x => {
				ArrangeWeek(x);
				AddRule(x,new TimeCardRule { OverHoursPerDay=TimeSpan.FromHours(8) });
			},x => InManageTimeCards(x,"butDaily_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Manage Time Cards: Calc Weekly for one employee",ArrangeWeek,x => InManageTimeCards(x,"butWeekly_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Manage Time Cards: Clear Auto",ArrangeCalculated,x => InManageTimeCards(x,"butClearAuto_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("Manage Time Cards: Clear Manual",ArrangeCalculated,x => InManageTimeCards(x,"butClearManual_Click")) {
				User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			#endregion Calculations

			#region Employees
			new TrialAction("An employee is added",x => { },x => InEmployees(x,form => {
				x.Windows[nameof(FormEmployeeEdit)]=formEdit => {
					Type(formEdit,"textLName","Newhire");
					Type(formEdit,"textFName","Jamie");
					Type(formEdit,"textPayrollID","P-1001");
					Type(formEdit,"textWirelessPhone","(503)555-0161");
					Type(formEdit,"textEmailWork","jamie@example.com");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAdd_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An employee is changed and hidden",ArrangeEmployee,x => InEmployees(x,form => {
				x.Windows[nameof(FormEmployeeEdit)]=formEdit => {
					Type(formEdit,"textMI","Q");
					Type(formEdit,"textPhoneExt","12");
					Get<OpenPmsDental.UI.CheckBox>(formEdit,"checkIsHidden").Checked=true;
					Press(formEdit,"butSave_Click");
				};
				DoubleClickEmployee(x,form);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An employee without a time card is deleted",ArrangeEmployee,x => InEmployees(x,form => {
				x.Windows[nameof(FormEmployeeEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				DoubleClickEmployee(x,form);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("An employee with a time card cannot be deleted",ArrangeDay,x => InEmployees(x,form => {
				x.Windows[nameof(FormEmployeeEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				DoubleClickEmployee(x,form);
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup,ChangesNothing="the window refuses" },
			#endregion Employees

			#region Pay periods and rules
			new TrialAction("A pay period is added",ArrangeSetup,x => InSetup(x,form => {
				x.Windows[nameof(FormPayPeriodEdit)]=formEdit => Press(formEdit,"butSave_Click");
				Press(form,"butAdd_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The paycheck date of a pay period is changed",x => {
				ArrangeSetup(x);
				ArrangePeriods(x);
			},x => InSetup(x,form => {
				x.Windows[nameof(FormPayPeriodEdit)]=formEdit => {
					Type(formEdit,"textDatePaycheck",Day(20).ToShortDateString());
					Press(formEdit,"butSave_Click");
				};
				Press(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,SelectPast(form),MouseButtons.Left));
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A pay period is deleted",x => {
				ArrangeSetup(x);
				ArrangeFuturePeriod(x);
			},x => InSetup(x,form => {
				Get<GridOD>(form,"gridMain").SetAll(false);
				Get<GridOD>(form,"gridMain").SetSelected(Get<GridOD>(form,"gridMain").ListGridRows.Count-1,true);
				Press(form,"butDelete_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A pay period is deleted in its window",x => {
				ArrangeSetup(x);
				ArrangePeriods(x);
			},x => InSetup(x,form => {
				x.Windows[nameof(FormPayPeriodEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				Press(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,SelectPast(form),MouseButtons.Left));
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Four weekly pay periods are generated",ArrangeSetup,x => InSetup(x,form => {
				x.Windows[nameof(FormPayPeriodManager)]=formManager => {
					Get<RadioButton>(formManager,"radioWeekly").Checked=true;
					Get<DateTimePicker>(formManager,"dateTimeStart").Value=PayPeriods.GetLast().DateStop.AddDays(1);
					Type(formManager,"textPayPeriods","4");
					Press(formManager,"butGenerate_Click");
					Press(formManager,"butSave_Click");
				};
				Press(form,"butGenerate_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A time card rule is made for two employees",x => {
				ArrangeSetup(x);
				ArrangeEmployee(x);
				x.Keys["second"]=EmployeeT.CreateEmployee("Morgan","Trialclock").EmployeeNum;
			},x => InSetup(x,form => {
				x.Windows[nameof(FormTimeCardRuleEdit)]=formEdit => {
					List<Employee> listEmployees=Get<List<Employee>>(formEdit,"_listEmployees");
					OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(formEdit,"listEmp");
					listBox.ClearSelected();
					listBox.SetSelected(listEmployees.FindIndex(y => y.EmployeeNum==x.Keys["employee"])+1);
					listBox.SetSelected(listEmployees.FindIndex(y => y.EmployeeNum==x.Keys["second"])+1);
					Type(formEdit,"textOverHoursPerDay","8:00");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"butAddRule_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A time card rule is stored by itself, as no window does",x => {
				ArrangeSetup(x);
				ArrangeEmployee(x);
			},x => {
				TimeCardRules.Insert(new TimeCardRule { EmployeeNum=x.Keys["employee"],OverHoursPerDay=TimeSpan.FromHours(8) });
				if(TimeClockCalls.IsOn()) {//as the end of the rule window: the API has signalled it
					DataValid.SetInvalidNoSignal(InvalidType.TimeCardRules);
					return;
				}
				DataValid.SetInvalid(InvalidType.TimeCardRules);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A time card rule is changed",ArrangeRule,x => InSetup(x,form => {
				x.Windows[nameof(FormTimeCardRuleEdit)]=formEdit => {
					Type(formEdit,"textOverHoursPerDay","");
					Type(formEdit,"textAfterTimeOfDay","6:30 PM");
					Type(formEdit,"textClockInMin","7:45 AM");
					Press(formEdit,"butSave_Click");
				};
				Press(form,"gridRules_CellDoubleClick",form,new ODGridClickEventArgs(0,SelectRule(x,form),MouseButtons.Left));
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A time card rule is deleted",ArrangeRule,x => InSetup(x,form => {
				SelectRule(x,form);
				Press(form,"butDeleteRules_Click");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A time card rule is deleted in its window",ArrangeRule,x => InSetup(x,form => {
				x.Windows[nameof(FormTimeCardRuleEdit)]=formEdit => Press(formEdit,"butDelete_Click");
				Press(form,"gridRules_CellDoubleClick",form,new ODGridClickEventArgs(0,SelectRule(x,form),MouseButtons.Left));
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Pay periods and rules

			#region Old rows
			new TrialAction("The note of an old clock event is changed",x => { },x => EditClockEvent(x,form => {
				Type(form,"textNote","Note of "+x.Kind);
				Press(form,"butSave_Click");
			})) { KindsOf="clockevent",User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("The note of an old adjustment is changed",x => { },x => EditAdjustment(x,form => {
				Type(form,"textNote","Note of "+x.Kind);
				Press(form,"butSave_Click");
			})) { KindsOf="timeadjust",User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
			new TrialAction("The payroll number of an old employee is changed",x => { },x => {
				x.Windows[nameof(FormEmployeeEdit)]=form => {
					Type(form,"textPayrollID","P-2002");
					Press(form,"butSave_Click");
				};
				InEmployees(x,form => DoubleClickEmployee(x,form));//the list tells the other computers when it closes
			}) { KindsOf="employee",User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			//Last: the others would have no employees of the start any more.
			new TrialAction("Delete All in the list of employees",ArrangeEmployee,x => InEmployees(x,form => Press(form,"butDelete_Click"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Old rows
		};

		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two computers clock one employee in",ArrangeEmployee,PunchInRace,PunchInRace,x => {
				x.Say("Clock events",DataCore.GetScalar("SELECT COUNT(*) FROM clockevent WHERE EmployeeNum="+POut.Long(x.Keys["employee"])));
				x.Say("Status",Employees.GetEmpFromDB(x.Keys["employee"]).ClockStatus);
			}),
			new TrialRace("Two adjustments for one employee",ArrangeEmployee,x => AddAdjustment(x,1),x => AddAdjustment(x,2),x =>
				x.Say("Hours",TimeAdjusts.GetValidList(x.Keys["employee"],Day(0),Day(13)).Sum(y => y.RegHours.TotalHours))) { User=TrialUser.Administrator,Permission=EnumPermType.TimecardsEditAll },
		};

		#region Rows
		///<summary>The first day is that of the past pay period.</summary>
		private static DateTime Day(int day) {
			return DateTime.Today.AddDays(day-DAYS_PAST);
		}

		///<summary>The first one that ArrangeWeek has work on.</summary>
		private static DateTime WorkDay() {
			return Enumerable.Range(1,7).Select(x => Day(x)).First(x => x.DayOfWeek!=DayOfWeek.Saturday && x.DayOfWeek!=DayOfWeek.Sunday);
		}

		private static void SetPref(PrefName prefName,string value) {
			DataCore.NonQ("UPDATE preference SET ValueString='"+POut.String(value)+"' WHERE PrefName='"+prefName+"'");
			Prefs.RefreshCache();
		}

		private static void ArrangePeriods(TrialContext trialContext) {
			PayPeriods.RefreshCache();
			foreach((DateTime dateStart,DateTime dateStop) in new[] { (Day(0),Day(13)),(Day(14),Day(DAYS_PAST+13)) }) {
				if(!PayPeriods.GetDeepCopy().Any(x => x.DateStart==dateStart && x.DateStop==dateStop)) {
					DataCore.NonQ("DELETE FROM payperiod WHERE DateStart<="+POut.Date(dateStop)+" AND DateStop>="+POut.Date(dateStart));
					PayPeriods.Insert(new PayPeriod { DateStart=dateStart,DateStop=dateStop,DatePaycheck=dateStop.AddDays(4) });
				}
			}
			PayPeriods.RefreshCache();
		}

		private static int GetIdxPast() {
			return PayPeriods.GetForDate(Day(1));
		}

		private static void ArrangeEmployee(TrialContext trialContext) {
			ArrangePeriods(trialContext);
			SetPref(PrefName.ClockEventAllowBreak,"0");
			SetPref(PrefName.TimeCardsMakesAdjustmentsForOverBreaks,"0");
			trialContext.Keys["employee"]=EmployeeT.CreateEmployee("Robin","Trialclock").EmployeeNum;
		}

		///<summary>Clocked in half an hour ago.</summary>
		private static void ArrangeAtWork(TrialContext trialContext) {
			ArrangeEmployee(trialContext);
			trialContext.Keys["clockevent"]=ClockEventT.InsertWorkPeriod(trialContext.Keys["employee"],DateTime.Now.AddMinutes(-30),DateTime.MinValue);
			Employees.UpdateClockStatus(trialContext.Keys["employee"]);
			Employees.RefreshCache();
		}

		private static long Work(TrialContext trialContext,int day,double from,double to) {
			return ClockEventT.InsertWorkPeriod(trialContext.Keys["employee"],Day(day).AddHours(from),Day(day).AddHours(to));
		}

		private static void ArrangeDay(TrialContext trialContext) {
			ArrangeEmployee(trialContext);
			trialContext.Keys["clockevent"]=Work(trialContext,1,8,17);
		}

		///<summary>Two weeks of five days, from half past seven to noon and from one to seven: more than eight hours a day, and more than forty a week.</summary>
		private static void ArrangeWeek(TrialContext trialContext) {
			ArrangeEmployee(trialContext);
			for(int i=0;i<12;i++) {
				if(Day(i).DayOfWeek!=DayOfWeek.Saturday && Day(i).DayOfWeek!=DayOfWeek.Sunday) {
					Work(trialContext,i,7.5,12);
					Work(trialContext,i,13,19);
				}
			}
		}

		private static void ArrangeCalculated(TrialContext trialContext) {
			ArrangeWeek(trialContext);
			AddRule(trialContext,new TimeCardRule { OverHoursPerDay=TimeSpan.FromHours(8) });
			TimeCardRules.CalculateDailyOvertime(Employees.GetEmp(trialContext.Keys["employee"]),Day(0),Day(13));
			ClockEvent clockEvent=ClockEvents.GetOne(Work(trialContext,12,8,17));
			clockEvent.AdjustIsOverridden=true;
			clockEvent.Adjust=TimeSpan.FromMinutes(-20);
			clockEvent.OTimeHours=TimeSpan.FromMinutes(45);
			clockEvent.Rate2Hours=TimeSpan.FromHours(1);
			ClockEvents.Update(clockEvent);
		}

		private static void AddRule(TrialContext trialContext,TimeCardRule timeCardRule) {
			timeCardRule.EmployeeNum=trialContext.Keys["employee"];
			TimeCardRules.Insert(timeCardRule);
			TimeCardRules.RefreshCache();
			trialContext.Keys["timecardrule"]=timeCardRule.TimeCardRuleNum;
		}

		///<summary>The window does not close while an employee has a rule for the hours of a day and one for the time of day, which one of the start has.</summary>
		private static void ArrangeSetup(TrialContext trialContext) {
			DataCore.NonQ("UPDATE timecardrule SET AfterTimeOfDay='00:00:00',BeforeTimeOfDay='00:00:00' WHERE OverHoursPerDay>'00:00:00'");
			TimeCardRules.RefreshCache();
		}

		private static void ArrangeRule(TrialContext trialContext) {
			ArrangeSetup(trialContext);
			ArrangeEmployee(trialContext);
			AddRule(trialContext,new TimeCardRule { OverHoursPerDay=TimeSpan.FromHours(8) });
		}

		private static void ArrangeAdjustment(TrialContext trialContext) {
			ArrangeEmployee(trialContext);
			trialContext.Keys["timeadjust"]=TimeAdjustT.CreateTimeAdjust(trialContext.Keys["employee"],Day(1).AddHours(12),regHours:TimeSpan.FromMinutes(90)).TimeAdjustNum;
		}

		private static void ArrangeFuturePeriod(TrialContext trialContext) {
			ArrangePeriods(trialContext);
			DateTime dateStart=PayPeriods.GetLast().DateStop.AddDays(1);
			PayPeriods.Insert(new PayPeriod { DateStart=dateStart,DateStop=dateStart.AddDays(6),DatePaycheck=dateStart.AddDays(10) });
			PayPeriods.RefreshCache();
		}
		#endregion Rows

		#region Windows
		///<summary>The time clock of the Manage module: the employee is chosen, then the button is pressed.</summary>
		private static void Punch(TrialContext trialContext,string handler,TimeClockStatus? timeClockStatus=null) {
			OpenPmsDentalBusiness.Api.TimeClock.Punches.FolderOverride=trialContext.Folder;//else a punch without an answer would wait in the folder of whoever runs the trial
			using ControlManage controlManage=new ControlManage();
			controlManage.InitializeOnStartup();
			controlManage.ModuleSelected(0);
			WindowParts.WaitForReads();
			int index=Get<GridOD>(controlManage,"gridEmp").ListGridRows.FindIndex(x => ((Employee)x.Tag).EmployeeNum==trialContext.Keys["employee"]);
			Press(controlManage,"SelectEmpI",index,true);
			if(timeClockStatus!=null) {
				Get<OpenPmsDental.UI.ListBox>(controlManage,"listBoxStatus").SelectedIndex=Get<List<TimeClockStatus>>(controlManage,"_listTimeClockStatusesShown").IndexOf(timeClockStatus.Value);
			}
			Press(controlManage,handler);
			trialContext.Say("Status",Employees.GetEmpFromDB(trialContext.Keys["employee"]).ClockStatus);
		}

		///<summary>The mark that a time was entered later. Only whether it is there: the moment is each side's own.</summary>
		private static void SayTimeEntered2(TrialContext trialContext,string when) {
			DateTime dateTimeEntered2=ClockEvents.GetOne(trialContext.Keys["clockevent"]).TimeEntered2;
			trialContext.Say("Clock-out entered, "+when,dateTimeEntered2.Year<1880 ? "never" : dateTimeEntered2.Date==DateTime.Today ? "today" : "another day");
		}

		private static void EditClockEvent(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormClockEventEdit)]=action;
			using FormClockEventEdit formClockEventEdit=new FormClockEventEdit(ClockEvents.GetOne(trialContext.Keys["clockevent"]));
			trialContext.Say("Closed with",formClockEventEdit.ShowDialog());
		}

		private static void EditAdjustment(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormTimeAdjustEdit)]=action;
			using FormTimeAdjustEdit formTimeAdjustEdit=new FormTimeAdjustEdit(OpenPmsDentalBusiness.Crud.TimeAdjustCrud.SelectOne(trialContext.Keys["timeadjust"]));
			trialContext.Say("Closed with",formTimeAdjustEdit.ShowDialog());
		}

		///<summary>One of the two is refused, and only the moment decides how: the button is off for who comes after, a message comes for who was there at the same time.</summary>
		private static void PunchInRace(TrialContext trialContext) {
			try {
				Punch(trialContext,"butClockIn_Click");
			}
			catch(ControlIsOffException) {
				//refused, too
			}
			trialContext.Said.Clear();
		}

		private static void AddAdjustment(TrialContext trialContext,int hours) {
			trialContext.Windows[nameof(FormTimeAdjustEdit)]=form => {
				Type(form,"textHours",hours.ToString());
				Press(form,"butSave_Click");
			};
			using FormTimeAdjustEdit formTimeAdjustEdit=new FormTimeAdjustEdit(new TimeAdjust { EmployeeNum=trialContext.Keys["employee"],TimeEntry=Day(3).AddHours(12) }) { IsNew=true };
			trialContext.Say("Closed with",formTimeAdjustEdit.ShowDialog());
		}

		///<summary>The employee's time card, at the past pay period.</summary>
		private static void InTimeCard(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormTimeCard)]=action;
			Employee employee=Employees.GetEmp(trialContext.Keys["employee"]);
			using FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee,IdxPayPeriodSelected=GetIdxPast() };
			formTimeCard.ShowDialog();
		}

		private static void InManageTimeCards(TrialContext trialContext,string handler) {
			trialContext.Windows[nameof(FormTimeCardManage)]=form => {
				for(int i=0;i<50 && Get<DateTime>(form,"_dateStart")>Day(1);i++) {
					Press(form,"butLeft_Click");
				}
				DataTable table=Get<DataTable>(form,"_tableMain");
				int index=table.Rows.Cast<DataRow>().ToList().FindIndex(x => PIn.Long(x["EmployeeNum"].ToString())==trialContext.Keys["employee"]);
				Get<GridOD>(form,"gridMain").SetSelected(index,true);
				Press(form,handler);
				trialContext.Say("The employee's row",string.Join(", ",Get<GridOD>(form,"gridMain").ListGridRows[index].Cells.Select(x => x.Text)));
			};
			using FormTimeCardManage formTimeCardManage=new FormTimeCardManage(Employees.GetDeepCopy(true));
			formTimeCardManage.ShowDialog();
		}

		private static void InEmployees(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormEmployeeSelect)]=action;
			using FormEmployeeSelect formEmployeeSelect=new FormEmployeeSelect();
			formEmployeeSelect.ShowDialog();
		}

		private static void DoubleClickEmployee(TrialContext trialContext,Form form) {
			Get<OpenPmsDental.UI.CheckBox>(form,"checkHidden").Checked=true;
			Press(form,"FillGrid");
			int index=Get<List<Employee>>(form,"_listEmployeesShowing").FindIndex(x => x.EmployeeNum==trialContext.Keys["employee"]);
			Press(form,"gridMain_CellDoubleClick",form,new ODGridClickEventArgs(0,index,MouseButtons.Left));
		}

		private static void InSetup(TrialContext trialContext,Action<Form> action) {
			trialContext.Windows[nameof(FormTimeCardSetup)]=action;
			using FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
			formTimeCardSetup.ShowDialog();
		}

		private static int SelectPast(Form form) {
			Get<OpenPmsDental.UI.CheckBox>(form,"checkHideOlder").Checked=false;
			return Get<GridOD>(form,"gridMain").ListGridRows.FindIndex(x => ((PayPeriod)x.Tag).DateStart<=Day(1) && ((PayPeriod)x.Tag).DateStop>=Day(1));
		}

		private static int SelectRule(TrialContext trialContext,Form form) {
			GridOD gridOD=Get<GridOD>(form,"gridRules");
			int index=gridOD.ListGridRows.FindIndex(x => ((TimeCardRule)x.Tag).TimeCardRuleNum==trialContext.Keys["timecardrule"]);
			gridOD.SetAll(false);
			gridOD.SetSelected(index,true);
			return index;
		}
		#endregion Windows
	}
}
