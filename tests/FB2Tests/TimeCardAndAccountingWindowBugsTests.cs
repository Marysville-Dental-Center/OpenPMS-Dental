// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9): the bugs of the time clock's and accounting's windows, with the windows
// themselves on the scratch database (Fb2Db), off the screen. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.TimeClock;

namespace FB2Tests {
	[TestClass]
	public class TimeCardAndAccountingWindowBugsTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		#region Helpers
		///<summary>Runs a test on an STA thread with a user of these permissions. Message boxes are answered with their first button; their texts are
		///returned.</summary>
		internal static List<string> Run(EnumPermType[] arrayPermTypes,Action action) {
			List<string> listMessages=new List<string>();
			StaRunner.Run(() => {
				Fb2Db.Begin();
				Fb2Db.LogInWith(arrayPermTypes);
				foreach(string table in new[] { "employee","clockevent","timeadjust","timecardrule","payperiod" }) {
					Fb2Db.Execute("DELETE FROM "+table);
				}
				Cache.Refresh(InvalidType.Employees,InvalidType.TimeCardRules);
				bool isUnitTestBefore=ODBuild.IsUnitTest;
				ODBuild.IsUnitTest=false;//the real message boxes
				using System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer { Interval=50 };
				timer.Tick+=(sender,e) => {
					FormUiMessageBox? formUiMessageBox=Application.OpenForms.OfType<FormUiMessageBox>().LastOrDefault();
					if(formUiMessageBox!=null) {
						listMessages.Add(formUiMessageBox.AccessibleDescription??"");
						formUiMessageBox.Controls.OfType<System.Windows.Forms.Button>().First().PerformClick();
						return;
					}
					Form? formModal=Application.OpenForms.Cast<Form>().LastOrDefault(x => x.Modal && x.Visible);
					if(formModal!=null) {//a window the test did not open: it is only noted
						listMessages.Add("["+formModal.Text+"]");
						formModal.Close();
					}
				};
				timer.Start();
				try {
					action();
				}
				finally {
					Fb2Db.Execute("DELETE FROM timecardrule");//Time Card Setup does not close while the rules contradict each other
					foreach(Form form in Application.OpenForms.Cast<Form>().ToList()) {
						form.Close();
						form.Dispose();
					}
					timer.Stop();
					ODBuild.IsUnitTest=isUnitTestBefore;
				}
			});
			return listMessages;
		}

		internal static void Show(Form form) {
			form.Show();
			form.Location=new Point(-10000,-10000);
			Settle();
		}

		internal static void Settle() {
			for(int i=0;i<10;i++) {
				Application.DoEvents();
				FrmODBase.DoEvents();
			}
		}

		internal static Control Find(Form form,string name) {
			return form.Controls.Find(name,searchAllChildren:true).Single();
		}

		internal static void Press(Form form,string name) {
			Control control=Find(form,name);
			control.GetType().GetMethod("OnClick",FLAGS,null,new[] { typeof(EventArgs) },null)!.Invoke(control,new object[] { EventArgs.Empty });
			Settle();
		}

		internal static Employee NewEmployee(string fName,bool isHidden=false) {
			long employeeNum=Employees.Insert(new Employee { FName=fName,LName="Synthetic",ClockStatus="",IsHidden=isHidden });
			Employees.RefreshCache();
			return Employees.GetEmp(employeeNum);
		}

		internal static ClockEvent NewEvent(Employee employee,DateTime dateTimeIn,DateTime dateTimeOut,TimeSpan timeSpanOvertimeAuto=default) {
			ClockEvent clockEvent=new ClockEvent { EmployeeNum=employee.EmployeeNum,ClockStatus=TimeClockStatus.Home,Note="",TimeEntered1=dateTimeIn,
				TimeEntered2=dateTimeOut,TimeDisplayed2=dateTimeOut,OTimeAuto=timeSpanOvertimeAuto };
			clockEvent.ClockEventNum=ClockEvents.Insert(clockEvent);//stamps the first time with the server's
			clockEvent.TimeDisplayed1=dateTimeIn;
			ClockEvents.Update(clockEvent);
			return ClockEvents.GetOne(clockEvent.ClockEventNum);
		}

		internal static PayPeriod NewPayPeriod(DateTime dateStart,DateTime dateStop) {
			PayPeriod payPeriod=new PayPeriod { DateStart=dateStart,DateStop=dateStop,DatePaycheck=dateStop.AddDays(4) };
			PayPeriods.Insert(payPeriod);
			PayPeriods.RefreshCache();
			return payPeriod;
		}

		internal static string Scalar(string command) {
			return Fb2Db.Scalar(command)??"";
		}
		#endregion Helpers

		#region 6: a rule whose employee is not in the list
		[TestMethod]
		[Timeout(180000)]
		public void Bug6_ARuleOfAHiddenEmployee_StaysTheirs() {
			List<string> listMessages=Run(new[] { EnumPermType.Setup },() => {
				NewEmployee("Ann");
				Employee employeeHidden=NewEmployee("Bea",isHidden:true);
				TimeCardRule timeCardRule=new TimeCardRule { EmployeeNum=employeeHidden.EmployeeNum,OverHoursPerDay=TimeSpan.FromHours(8) };
				TimeCardRules.Insert(timeCardRule);
				FormTimeCardRuleEdit formTimeCardRuleEdit=new FormTimeCardRuleEdit(timeCardRule);
				Show(formTimeCardRuleEdit);
				Find(formTimeCardRuleEdit,"textOverHoursPerDay").Text="9:00";
				Press(formTimeCardRuleEdit,"butSave");
				Assert.AreEqual(employeeHidden.EmployeeNum+" 09:00:00",Scalar("SELECT CONCAT(EmployeeNum,' ',OverHoursPerDay) FROM timecardrule"));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}

		[TestMethod]
		[Timeout(180000)]
		public void ARuleOfAnEmployeeShown_AndOneForAll_StayAsTheyAre() {
			Run(new[] { EnumPermType.Setup },() => {
				Employee employee=NewEmployee("Ann");
				foreach(long employeeNum in new[] { employee.EmployeeNum,0 }) {
					Fb2Db.Execute("DELETE FROM timecardrule");
					TimeCardRule timeCardRule=new TimeCardRule { EmployeeNum=employeeNum,OverHoursPerDay=TimeSpan.FromHours(8) };
					TimeCardRules.Insert(timeCardRule);
					FormTimeCardRuleEdit formTimeCardRuleEdit=new FormTimeCardRuleEdit(timeCardRule);
					Show(formTimeCardRuleEdit);
					Press(formTimeCardRuleEdit,"butSave");
					Assert.AreEqual(employeeNum.ToString(),Scalar("SELECT EmployeeNum FROM timecardrule"));
				}
			});
		}

		///<summary>A rule whose employee was deleted: Time Card Setup opens, and the rule is saved only once an employee is chosen for it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug28_ARuleOfADeletedEmployee_SetupOpens_AndTheRuleIsNotGivenToEverybody() {
			List<string> listMessages=Run(new[] { EnumPermType.Setup },() => {
				NewEmployee("Ann");
				TimeCardRule timeCardRule=new TimeCardRule { EmployeeNum=999999,OverHoursPerDay=TimeSpan.FromHours(8) };
				TimeCardRules.Insert(timeCardRule);
				FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
				Show(formTimeCardSetup);
				Assert.AreEqual(1,((OpenPmsDental.UI.GridOD)Find(formTimeCardSetup,"gridRules")).ListGridRows.Count);
				FormTimeCardRuleEdit formTimeCardRuleEdit=new FormTimeCardRuleEdit(timeCardRule);
				Show(formTimeCardRuleEdit);
				Press(formTimeCardRuleEdit,"butSave");
				Assert.AreEqual("999999",Scalar("SELECT EmployeeNum FROM timecardrule"));
			});
			CollectionAssert.AreEqual(new[] { "Please select an employee." },listMessages);
		}
		#endregion

		#region 8 and 9: Edit Clock Event
		///<summary>Opens Edit Clock Event on a span of 13:00 to 15:00, types into boxes ("textNote=x"), and saves. Returns the messages and the row.</summary>
		private static (string Messages,string Row) EditEvent(TimeSpan timeSpanOvertimeAuto,params string[] arrayTyped) {
			string row="";
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.TimecardDeleteEntry },() => {
				DateTime date=new DateTime(2026,3,4);
				ClockEvent clockEvent=NewEvent(NewEmployee("Cal"),date.AddHours(13),arrayTyped.Contains("open") ? DateTime.MinValue : date.AddHours(15),timeSpanOvertimeAuto);
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				foreach(string typed in arrayTyped.Where(x => x.Contains('='))) {
					Find(formClockEventEdit,typed.Split('=')[0]).Text=typed.Split('=')[1];
				}
				Press(formClockEventEdit,"butSave");
				row=Scalar("SELECT CONCAT(Note,' ot ',OTimeHours,' adj ',Adjust,' r2 ',Rate2Hours,' r3 ',Rate3Hours) FROM clockevent");
			});
			return (string.Join("|",listMessages),row);
		}

		private const string NONE=" ot -01:00:00 adj 00:00:00 r2 -01:00:00 r3 -01:00:00";

		[TestMethod]
		[Timeout(180000)]
		public void Bug8_ASpanThatIsOvertimeWhole_CanBeSaved() {
			Assert.AreEqual(("","late"+NONE),EditEvent(TimeSpan.FromHours(2),"textNote=late"));
			Assert.AreEqual((""," ot 02:00:00 adj 00:00:00 r2 -01:00:00 r3 -01:00:00"),EditEvent(TimeSpan.Zero,"textOTimeHours=2"));
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug8_MoreThanTheTimeClocked_IsRefused() {
			const string REFUSED="Overtime and adjustments cannot exceed the total time.";
			Assert.AreEqual((REFUSED,NONE),EditEvent(TimeSpan.Zero,"textOTimeHours=2.5"));
			Assert.AreEqual((REFUSED,NONE),EditEvent(TimeSpan.Zero,"textAdjust=-2.5"));
			Assert.AreEqual((REFUSED,NONE),EditEvent(TimeSpan.Zero,"textAdjust=-1","textOTimeHours=1.5"));
		}

		///<summary>The automatic hours are those of the last Calc Daily: a corrected time is never held up by them.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug8_AShorterSpan_WithTheOldAutomaticOvertime_CanBeSaved() {
			Assert.AreEqual(("",NONE),EditEvent(TimeSpan.FromHours(2),"textTimeDisplayed2=3/4/2026 1:30:00 PM"));
		}

		[TestMethod]
		[Timeout(180000)]
		public void OvertimeAndAdjustmentsWithinTheTime_AsBefore() {
			Assert.AreEqual((""," ot 01:30:00 adj 00:00:00 r2 -01:00:00 r3 -01:00:00"),EditEvent(TimeSpan.Zero,"textOTimeHours=1.5"));
			Assert.AreEqual((""," ot -01:00:00 adj -00:15:00 r2 -01:00:00 r3 -01:00:00"),EditEvent(TimeSpan.Zero,"textAdjust=-0:15"));
			Assert.AreEqual(("Cannot enter overtime or adjustments while clocked in.",NONE),EditEvent(TimeSpan.Zero,"open","textOTimeHours=1"));
			Assert.AreEqual(("","in"+NONE),EditEvent(TimeSpan.Zero,"open","textNote=in"));
			Assert.AreEqual(("Overtime must be positive.",NONE),EditEvent(TimeSpan.Zero,"textOTimeHours=-1"));
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug9_RateHoursThatCannotBeRead_AreRefused() {
			Assert.AreEqual(("Please enter valid Rate 2 hours.",NONE),EditEvent(TimeSpan.Zero,"textRate2Hours=1","textRate2Hours=1x"));
			Assert.AreEqual(("Please enter valid Rate 2 hours.",NONE),EditEvent(TimeSpan.Zero,"textRate2Hours=0:75"));
			Assert.AreEqual(("Please enter valid Rate 3 hours.",NONE),EditEvent(TimeSpan.Zero,"textRate3Hours=-1.5"));
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 01:15:00 r3 00:00:00"),EditEvent(TimeSpan.Zero,"textRate2Hours=1:15"));
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 00:00:00 r3 01:30:00"),EditEvent(TimeSpan.Zero,"textRate3Hours=1.5"));
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 00:00:00 r3 -01:00:00"),EditEvent(TimeSpan.Zero,"textRate2Hours=0"));
		}
		#endregion

		#region 30: hours nobody changed
		///<summary>The windows show minutes only. Saving a note must not cut the seconds off the hours paid.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug30_SavingANote_KeepsTheSecondsOfTheHours() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.TimecardDeleteEntry,EnumPermType.TimeAdjustEdit },() => {
				Employee employee=NewEmployee("Gil");
				ClockEvent clockEvent=NewEvent(employee,new DateTime(2026,3,4,13,0,0),new DateTime(2026,3,4,18,0,0));
				clockEvent.OTimeHours=new TimeSpan(1,10,40);
				clockEvent.AdjustIsOverridden=true;
				clockEvent.Adjust=new TimeSpan(0,-20,-30);
				clockEvent.Rate2Hours=new TimeSpan(2,5,50);
				clockEvent.Rate3Hours=TimeSpan.Zero;
				ClockEvents.Update(clockEvent);
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				Find(formClockEventEdit,"textNote").Text="late";
				Press(formClockEventEdit,"butSave");
				Assert.AreEqual("late 01:10:40 -00:20:30 02:05:50 00:00:00",
					Scalar("SELECT CONCAT(Note,' ',OTimeHours,' ',Adjust,' ',Rate2Hours,' ',Rate3Hours) FROM clockevent"));
				TimeAdjust timeAdjust=new TimeAdjust { EmployeeNum=employee.EmployeeNum,TimeEntry=new DateTime(2026,3,4,12,0,0),RegHours=new TimeSpan(2,13,40),
					Note="" };
				TimeAdjusts.Insert(timeAdjust);
				FormTimeAdjustEdit formTimeAdjustEdit=new FormTimeAdjustEdit(timeAdjust);
				Show(formTimeAdjustEdit);
				Find(formTimeAdjustEdit,"textNote").Text="training";
				Press(formTimeAdjustEdit,"butSave");
				Assert.AreEqual("training 02:13:40",Scalar("SELECT CONCAT(Note,' ',RegHours) FROM timeadjust"));
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}

		///<summary>An adjustment of an earlier version without a date keeps none. The window made it one minute past midnight of the year 1, which the OpenPMS API stores and names in the
		///Audit Trail.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAdjustmentWithoutADate_KeepsNone() {
			TimeAdjust timeAdjustSaved=new TimeAdjust();
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll },() => {
				Employee employee=new Employee { FName="Ann",LName="Sample" };
				Employees.Insert(employee);
				Employees.RefreshCache();
				TimeAdjust timeAdjust=new TimeAdjust { EmployeeNum=employee.EmployeeNum,RegHours=TimeSpan.FromHours(1),Note="" };
				TimeAdjusts.Insert(timeAdjust);
				FormTimeAdjustEdit formTimeAdjustEdit=new FormTimeAdjustEdit(timeAdjust);
				Show(formTimeAdjustEdit);
				Find(formTimeAdjustEdit,"textNote").Text="training";
				Press(formTimeAdjustEdit,"butSave");
				timeAdjustSaved=(TimeAdjust)typeof(FormTimeAdjustEdit).GetField("_timeAdjust",FLAGS)!.GetValue(formTimeAdjustEdit)!;
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
			Assert.AreEqual("training",timeAdjustSaved.Note);
			Assert.AreEqual(DateTime.MinValue,timeAdjustSaved.TimeEntry);
		}

		///<summary>39: the box that was set to 0, emptied again: the automatic hours of the other rate would count beside those by hand.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug39_OneRateByHand_TheOthersBoxEmptied_IsStill0() {
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 01:00:00 r3 00:00:00"),EditEvent(TimeSpan.Zero,"textRate2Hours=1","textRate3Hours="));
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 00:00:00 r3 01:00:00"),EditEvent(TimeSpan.Zero,"textRate3Hours=1","textRate2Hours="));
			Assert.AreEqual((""," ot -01:00:00 adj 00:00:00 r2 00:00:00 r3 -01:00:00"),EditEvent(TimeSpan.Zero,"textRate2Hours=0"));
		}

		///<summary>MA-ROUTE-ACCT, Parity: hours by hand of a worked span that is changed to a break count nowhere, and the OpenPMS API takes none for a break.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AWorkedSpan_ChangedToABreak_LosesItsHoursByHand() {
			Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.TimecardDeleteEntry },() => {
				Prefs.UpdateBool(PrefName.ClockEventAllowBreak,true);
				ClockEvent clockEvent=NewEvent(NewEmployee("Hal"),new DateTime(2026,3,4,13,0,0),new DateTime(2026,3,4,15,0,0));
				clockEvent.OTimeHours=TimeSpan.FromHours(1);
				clockEvent.AdjustIsOverridden=true;
				clockEvent.Adjust=TimeSpan.FromMinutes(-10);
				clockEvent.Rate2Hours=TimeSpan.FromHours(1);
				ClockEvents.Update(clockEvent);
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				OpenPmsDental.UI.ListBox listStatus=(OpenPmsDental.UI.ListBox)Find(formClockEventEdit,"listStatus");
				listStatus.SelectedIndex=listStatus.Items.Count-1;//Break is the last
				Press(formClockEventEdit,"butSave");
				Assert.AreEqual("2 0 ot -01:00:00 adj 00:00:00 r2 -01:00:00 r3 -01:00:00",
					Scalar("SELECT CONCAT(ClockStatus,' ',AdjustIsOverridden,' ot ',OTimeHours,' adj ',Adjust,' r2 ',Rate2Hours,' r3 ',Rate3Hours) FROM clockevent"));
			});
		}

		///<summary>Rate 2 by hand sets Rate 3 to 0, also where none was entered: a weekend span would get both otherwise.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void HandRate2WithoutRate3_SetsRate3To0_AsBefore() {
			Run(new[] { EnumPermType.TimecardsEditAll,EnumPermType.TimecardDeleteEntry },() => {
				ClockEvent clockEvent=NewEvent(NewEmployee("Gil"),new DateTime(2026,3,7,13,0,0),new DateTime(2026,3,7,18,0,0));
				clockEvent.Rate2Hours=TimeSpan.FromHours(2);
				ClockEvents.Update(clockEvent);
				FormClockEventEdit formClockEventEdit=new FormClockEventEdit(clockEvent);
				Show(formClockEventEdit);
				Press(formClockEventEdit,"butSave");
				Assert.AreEqual("02:00:00 00:00:00",Scalar("SELECT CONCAT(Rate2Hours,' ',Rate3Hours) FROM clockevent"));
			});
		}
		#endregion

		#region 11: a pay period with a clock event on its last day
		private static List<string> DeletePeriod(DateTime dateTimeEvent,bool hasOther,out string countLeft) {
			string count="";
			List<string> listMessages=Run(new[] { EnumPermType.Setup },() => {
				NewPayPeriod(DateTime.Today.AddDays(-13),DateTime.Today);
				if(hasOther) {
					NewPayPeriod(DateTime.Today.AddDays(-20),DateTime.Today);
				}
				NewEvent(NewEmployee("Dee"),dateTimeEvent,dateTimeEvent.AddMinutes(1));
				FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
				Show(formTimeCardSetup);
				OpenPmsDental.UI.GridOD grid=(OpenPmsDental.UI.GridOD)Find(formTimeCardSetup,"gridMain");
				grid.SetSelected(grid.ListGridRows.Count-1,true);
				Press(formTimeCardSetup,"butDelete");
				count=Scalar("SELECT COUNT(*) FROM payperiod");
			});
			countLeft=count;
			listMessages.Remove("Are you sure you want to delete all selected pay periods?");
			return listMessages;
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug11_AClockEventOnTheLastDay_KeepsThePayPeriod() {
			CollectionAssert.AreEqual(new[] { "You may not delete all pay periods where a clock event exists." },
				DeletePeriod(DateTime.Today.AddMinutes(1),hasOther:false,out string countLeft));
			Assert.AreEqual("1",countLeft);
		}

		[TestMethod]
		[Timeout(180000)]
		public void APayPeriod_WithAnEventBefore_OrOutside_OrCoveredByAnother_AsBefore() {
			CollectionAssert.AreEqual(new[] { "You may not delete all pay periods where a clock event exists." },
				DeletePeriod(DateTime.Today.AddDays(-3).AddHours(8),hasOther:false,out string countLeft));
			Assert.AreEqual("1",countLeft);
			Assert.AreEqual(0,DeletePeriod(DateTime.Today.AddDays(-14).AddHours(8),hasOther:false,out countLeft).Count);
			Assert.AreEqual("0",countLeft);
			Assert.AreEqual(0,DeletePeriod(DateTime.Today.AddDays(-3).AddHours(8),hasOther:true,out countLeft).Count);
			Assert.AreEqual("1",countLeft);
		}
		#endregion

		#region 29: the printed time card's weeks
		///<summary>The week of January 1 is one week, as on the screen and for Calc Weekly. And an ordinary week after it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug29_APrintedTimeCard_HasTheWeekOfNewYearInOne() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-13),DateTime.Today.AddDays(1));
				NewPayPeriod(new DateTime(2025,12,28),new DateTime(2026,1,10));//weeks start on Sunday, 12/28 and 1/4
				Employee employee=NewEmployee("Hal");
				foreach(DateTime date in new[] { new DateTime(2025,12,30),new DateTime(2026,1,2),new DateTime(2026,1,5),new DateTime(2026,1,6) }) {
					NewEvent(employee,date.AddHours(8),date.AddHours(16));
				}
				FormTimeCardManage formTimeCardManage=new FormTimeCardManage(new List<Employee> { employee });
				Show(formTimeCardManage);
				typeof(FormTimeCardManage).GetField("_idxPayPeriodSelected",FLAGS)!.SetValue(formTimeCardManage,PayPeriods.GetForDate(new DateTime(2026,1,2)));
				typeof(FormTimeCardManage).GetMethod("FillPayPeriod",FLAGS)!.Invoke(formTimeCardManage,null);
				using OpenPmsDental.UI.GridOD grid=(OpenPmsDental.UI.GridOD)typeof(FormTimeCardManage).GetMethod("GetGridForPrinting",FLAGS)!
					.Invoke(formTimeCardManage,new object[] { TimeClockReads.GetTimeCard(employee.EmployeeNum,new DateTime(2025,12,28),new DateTime(2026,1,10)) })!;
				int idxWeek=grid.Columns.ToList().FindIndex(x => x.Heading=="Week");
				Assert.AreEqual("|16:00||16:00",string.Join("|",grid.ListGridRows.Select(x => x.Cells[idxWeek].Text)));
			});
		}
		#endregion

		#region An adjustment whose kind was deleted
		///<summary>The time card didn't open, and the printed one wasn't made.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void AnAdjustmentOfADeletedKind_IsShown_OnTheScreenAndOnPaper() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				Employee employee=NewEmployee("Ida");
				TimeAdjusts.Insert(new TimeAdjust { EmployeeNum=employee.EmployeeNum,TimeEntry=DateTime.Today,IsAuto=false,Note="",PtoDefNum=987654,PtoHours=TimeSpan.FromHours(8) });
				FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee };
				Show(formTimeCard);
				string GetTexts(OpenPmsDental.UI.GridOD grid) => string.Join("|",grid.ListGridRows.SelectMany(x => x.Cells).Select(x => x.Text));
				StringAssert.Contains(GetTexts((OpenPmsDental.UI.GridOD)Find(formTimeCard,"gridMain")),"(deleted type)");
				formTimeCard.Close();
				FormTimeCardManage formTimeCardManage=new FormTimeCardManage(new List<Employee> { employee });
				Show(formTimeCardManage);
				using OpenPmsDental.UI.GridOD gridPrinted=(OpenPmsDental.UI.GridOD)typeof(FormTimeCardManage).GetMethod("GetGridForPrinting",FLAGS)!
					.Invoke(formTimeCardManage,new object[] { TimeClockReads.GetTimeCard(employee.EmployeeNum,DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7)) })!;
				StringAssert.Contains(GetTexts(gridPrinted),"(deleted type)");
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}
		#endregion

		#region The printed time card of many rows
		///<summary>What did not fit on the page was not printed, without a word.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ALongTimeCard_IsPrintedToItsLastRow_AndTheNextEmployeeStartsAPage() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				DateTime dateStart=DateTime.Today.AddDays(-20);
				NewPayPeriod(dateStart,DateTime.Today);
				Employee employeeLong=NewEmployee("Ann");
				for(int i=0;i<60;i++) {
					DateTime dateTimeIn=dateStart.AddDays(i/4).AddHours(8+i%4*2);
					NewEvent(employeeLong,dateTimeIn,dateTimeIn.AddHours(1));
				}
				NewEmployee("Bea");
				FormTimeCardManage formTimeCardManage=new FormTimeCardManage(Employees.GetDeepCopy());
				Show(formTimeCardManage);
				System.Data.DataTable table=(System.Data.DataTable)typeof(FormTimeCardManage).GetField("_tableMain",FLAGS)!.GetValue(formTimeCardManage)!;
				Assert.AreEqual(2,table.Rows.Count);
				typeof(FormTimeCardManage).GetMethod("TryReadTimeCards",FLAGS)!.Invoke(formTimeCardManage,new object[] { table.Rows.Cast<System.Data.DataRow>() });
				List<string> listPages=new List<string>();
				for(int i=0;i<2;i++) {//as for the preview and then for the printer
					bool hasMorePages=true;
					while(hasMorePages && listPages.Count<20) {
						using Bitmap bitmap=new Bitmap(850,1100);
						System.Drawing.Printing.PrintPageEventArgs printPageEventArgs=new System.Drawing.Printing.PrintPageEventArgs(Graphics.FromImage(bitmap),new Rectangle(0,0,850,1100),new Rectangle(0,0,850,1100),
							new System.Drawing.Printing.PageSettings());
						typeof(FormTimeCardManage).GetMethod("pd2_PrintPage",FLAGS)!.Invoke(formTimeCardManage,new object[] { formTimeCardManage,printPageEventArgs });
						hasMorePages=printPageEventArgs.HasMorePages;
						listPages.Add(typeof(FormTimeCardManage).GetField("_pagesPrinted",FLAGS)!.GetValue(formTimeCardManage)+(hasMorePages ? "" : " last"));
					}
				}
				Assert.AreEqual("0, 1, 0 last, 0, 1, 0 last",string.Join(", ",listPages));
			});
		}
		#endregion

		#region The employees that stay selected
		///<summary>Somebody else adds an employee while the window is open: after Clear the line was the same and the employee another one, whose hours the next click would have taken.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ManageTimeCards_KeepsTheEmployeeSelected_NotTheLine() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				NewEmployee("Bea");
				NewEmployee("Cal");
				FormTimeCardManage formTimeCardManage=new FormTimeCardManage(Employees.GetDeepCopy());
				Show(formTimeCardManage);
				OpenPmsDental.UI.GridOD grid=(OpenPmsDental.UI.GridOD)typeof(FormTimeCardManage).GetField("gridMain",FLAGS)!.GetValue(formTimeCardManage)!;
				string GetSelected() => string.Join("|",grid.SelectedIndices.Select(x => grid.ListGridRows[x].Cells[0].Text));
				grid.SetSelected(0,true);
				Assert.AreEqual("Synthetic, Bea",GetSelected());
				NewEmployee("Ann");
				foreach(string button in new[] { "butWeekly_Click","butClearManual_Click","butClearAuto_Click" }) {
					typeof(FormTimeCardManage).GetMethod(button,FLAGS)!.Invoke(formTimeCardManage,new object?[] { null,EventArgs.Empty });
					Assert.AreEqual("Synthetic, Ann",grid.ListGridRows[0].Cells[0].Text,button);
					Assert.AreEqual("Synthetic, Bea",GetSelected(),button);
				}
			});
		}
		#endregion

		#region 14: small ones
		[TestMethod]
		[Timeout(180000)]
		public void Bug14_ATimeCardOfTheFirstPayPeriod_OpensOnIt() {
			Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-20),DateTime.Today.AddDays(-7));
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				Employee employee=NewEmployee("Eli");
				string Open(Action<FormTimeCard> action) {
					FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee };
					action(formTimeCard);
					Show(formTimeCard);
					string date=Find(formTimeCard,"textDateStart").Text;
					formTimeCard.Close();
					return date;
				}
				Assert.AreEqual(DateTime.Today.AddDays(-20).ToShortDateString(),Open(x => x.IdxPayPeriodSelected=0),"From Manage Time Cards, on the first period.");
				Assert.AreEqual(DateTime.Today.AddDays(-6).ToShortDateString(),Open(x => x.IdxPayPeriodSelected=1));
				Assert.AreEqual(DateTime.Today.AddDays(-6).ToShortDateString(),Open(x => { }),"From the Manage module: today's.");
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug14_CalcWeeklyOnATimeCard_WithRulesThatContradictEachOther_SaysSo() {
			List<string> listMessages=Run(new[] { EnumPermType.TimecardsEditAll },() => {
				NewPayPeriod(DateTime.Today.AddDays(-6),DateTime.Today.AddDays(7));
				Employee employee=NewEmployee("Fay");
				TimeCardRules.Insert(new TimeCardRule { EmployeeNum=employee.EmployeeNum,OverHoursPerDay=TimeSpan.FromHours(8) });
				TimeCardRules.Insert(new TimeCardRule { EmployeeNum=employee.EmployeeNum,AfterTimeOfDay=TimeSpan.FromHours(17) });
				FormTimeCard formTimeCard=new FormTimeCard(new List<Employee> { employee }) { EmployeeCur=employee };
				Show(formTimeCard);
				Press(formTimeCard,"butCalcWeekOT");
				Fb2Db.Execute("DELETE FROM timecardrule");
				TimeCardRules.Insert(new TimeCardRule { EmployeeNum=employee.EmployeeNum,IsOvertimeExempt=true });
				Press(formTimeCard,"butCalcWeekOT");
			});
			Assert.AreEqual(2,listMessages.Count);
			StringAssert.Contains(listMessages[0],"Both a time of day rule and an over hours per day rule found.");
			Assert.AreEqual("This employee is marked as exempt from receiving overtime hours.",listMessages[1]);
		}

		///<summary>The check stopped at the missing name, and without a word Time Card Setup could not be closed any more.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TimeCardSetup_WithAContradictingRuleOfAnEmployeeWhoIsGone_SaysSoAndCloses() {
			List<string> listMessages=Run(new[] { EnumPermType.Setup },() => {
				TimeCardRules.Insert(new TimeCardRule { EmployeeNum=987654321,OverHoursPerDay=TimeSpan.FromHours(8) });
				TimeCardRules.Insert(new TimeCardRule { AfterTimeOfDay=TimeSpan.FromHours(17) });
				FormTimeCardSetup formTimeCardSetup=new FormTimeCardSetup();
				Show(formTimeCardSetup);
				formTimeCardSetup.Close();
				Assert.IsTrue(formTimeCardSetup.Visible,"The rules have to be corrected first.");
				Fb2Db.Execute("DELETE FROM timecardrule WHERE EmployeeNum=987654321");
				formTimeCardSetup.Close();
				Assert.IsFalse(formTimeCardSetup.Visible);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("|",listMessages));
			StringAssert.Contains(listMessages[0],"Time card errors found for an employee who no longer exists:");
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug14_DeleteOnANewSupplier_JustCloses() {
			List<string> listMessages=Run(new[] { EnumPermType.SupplierEdit },() => {
				FormSupplierEdit formSupplierEdit=new FormSupplierEdit { SupplierCur=new Supplier { IsNew=true } };
				Show(formSupplierEdit);
				Press(formSupplierEdit,"butDelete");
				Assert.AreEqual(DialogResult.Cancel,formSupplierEdit.DialogResult);
			});
			Assert.AreEqual(0,listMessages.Count,string.Join("|",listMessages));
		}
		#endregion

		#region 17: a transaction without entries
		internal static Account NewAccount(string description,AccountType accountType) {
			Account account=new Account { Description=description,AcctType=accountType,BankNumber="" };
			Accounts.Insert(account);
			Accounts.RefreshCache();
			return account;
		}

		[TestMethod]
		[Timeout(180000)]
		public void Bug17_ATransactionWithoutEntries_IsNotSaved() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingCreate,EnumPermType.AccountingEdit },() => {
				Account accountChecking=NewAccount("Checking (synthetic)",AccountType.Asset);
				Account accountSupplies=NewAccount("Supplies (synthetic)",AccountType.Expense);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				foreach((long AccountNum,double Debit,double Credit) entry in new[] { (accountChecking.AccountNum,0d,60d),(accountSupplies.AccountNum,40d,0d),
					(accountSupplies.AccountNum,20d,0d) })
				{
					JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=entry.AccountNum,DebitAmt=entry.Debit,
						CreditAmt=entry.Credit,DateDisplayed=DateTime.Today,Memo="",Splits="",CheckNumber="" });
				}
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(transaction,accountChecking.AccountNum);
				Show(formTransactionEdit);
				List<JournalEntry> listJournalEntries=(List<JournalEntry>)typeof(FormTransactionEdit).GetField("_listJournalEntries",FLAGS)!.GetValue(formTransactionEdit)!;
				listJournalEntries.Clear();//each deleted in its own window, from the grid
				typeof(FormTransactionEdit).GetMethod("FillCompound",FLAGS)!.Invoke(formTransactionEdit,null);
				Press(formTransactionEdit,"butSave");
				Assert.AreEqual("3",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum));
				Assert.AreEqual(DialogResult.None,formTransactionEdit.DialogResult);
			});
			CollectionAssert.AreEqual(new[] { "A transaction needs at least two entries. To remove it, use Delete." },listMessages);
		}

		///<summary>What a save that stopped half-way leaves is found by Database Maintenance, which changes nothing.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void DatabaseMaintenance_ListsTheTransactionsThatDoNotBalance() {
			Run(new[] { EnumPermType.AccountingCreate },() => {
				Fb2Db.Execute("DELETE FROM journalentry");
				Fb2Db.Execute("DELETE FROM transaction");
				long NewTransaction(params (double Debit,double Credit)[] arrayEntries) {
					Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
					Transactions.Insert(transaction);
					foreach((double debit,double credit) in arrayEntries) {
						JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=1,DebitAmt=debit,CreditAmt=credit,DateDisplayed=new DateTime(2026,3,4),
							Memo="",Splits="",CheckNumber="" });
					}
					return transaction.TransactionNum;
				}
				NewTransaction((60,0),(0,59.9),(0,0.1));//balances, with cents
				Assert.AreEqual("",DatabaseMaintenances.TransactionsNotBalanced(false,DbmMode.Check));
				StringAssert.Contains(DatabaseMaintenances.TransactionsNotBalanced(true,DbmMode.Check),"fewer than two entries: 0");
				long transactionNumOut=NewTransaction((60,0),(0,40));
				long transactionNumOne=NewTransaction((0,0));
				long transactionNumNone=NewTransaction();
				string log=DatabaseMaintenances.TransactionsNotBalanced(false,DbmMode.Fix);
				StringAssert.Contains(log,"fewer than two entries: 3\r\n");
				StringAssert.Contains(log,"Transaction "+transactionNumOut+" of "+new DateTime(2026,3,4).ToShortDateString()+", debits "+60d.ToString("c")+", credits "+40d.ToString("c")+", entries: 2\r\n");
				StringAssert.Contains(log,"Transaction "+transactionNumOne+" of ");
				StringAssert.Contains(log,"Transaction "+transactionNumNone+" of "+DateTime.Today.ToShortDateString());
				Assert.AreEqual("4 6",Scalar("SELECT CONCAT((SELECT COUNT(*) FROM transaction),' ',(SELECT COUNT(*) FROM journalentry))"),"It only looks.");
			});
		}

		///<summary>Number 41: without a date they were stored on 1/1/0001, where no list or journal shows them.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug41_ATransactionOrReconcileWithoutADate_IsNotSaved() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingCreate,EnumPermType.AccountingEdit },() => {
				Account account=NewAccount("Checking (synthetic)",AccountType.Asset);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(transaction,account.AccountNum) { IsNew=true };
				Show(formTransactionEdit);
				Find(formTransactionEdit,"textDate").Text="";
				Find(formTransactionEdit,"textAmount").Text="60.00";
				typeof(FormTransactionEdit).GetField("_accountPicked",FLAGS)!.SetValue(formTransactionEdit,NewAccount("Supplies (synthetic)",AccountType.Expense));
				Press(formTransactionEdit,"butSave");
				Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum));
				Assert.AreEqual(DialogResult.None,formTransactionEdit.DialogResult);
				Reconcile reconcile=new Reconcile { AccountNum=account.AccountNum,DateReconcile=DateTime.Today };
				Reconciles.Insert(reconcile);
				FormReconcileEdit formReconcileEdit=new FormReconcileEdit(reconcile);
				Show(formReconcileEdit);
				Find(formReconcileEdit,"textDate").Text="";
				Press(formReconcileEdit,"butSave");
				Assert.AreEqual(DateTime.Today,Reconciles.GetOne(reconcile.ReconcileNum).DateReconcile);
				Assert.AreEqual(DialogResult.None,formReconcileEdit.DialogResult);
			});
			CollectionAssert.AreEqual(new[] { "Please enter a date.","Please enter a date." },listMessages);
		}

		///<summary>Number 42: an entry has one amount, as its own window asks.  The two entries of a transaction of 0.00 have none, and get theirs when others are added to them.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void Bug42_AnEntryWithoutAnAmount_OrWithTwo_IsNotSavedAmongOthers() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingCreate,EnumPermType.AccountingEdit },() => {
				Account accountChecking=NewAccount("Checking (synthetic)",AccountType.Asset);
				Account accountSupplies=NewAccount("Supplies (synthetic)",AccountType.Expense);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(transaction,accountChecking.AccountNum) { IsNew=true };
				Show(formTransactionEdit);
				((OpenPmsDental.UI.CheckBox)Find(formTransactionEdit,"checkSimple")).Checked=false;
				void Save(params (double debit,double credit)[] arrayAmounts) {
					typeof(FormTransactionEdit).GetField("_listJournalEntries",FLAGS)!.SetValue(formTransactionEdit,arrayAmounts.Select((x,i) => new JournalEntry { TransactionNum=transaction.TransactionNum,
						AccountNum=(i%2==0 ? accountChecking : accountSupplies).AccountNum,DebitAmt=x.debit,CreditAmt=x.credit,Memo="",Splits="",CheckNumber="" }).ToList());
					typeof(FormTransactionEdit).GetMethod("FillCompound",FLAGS)!.Invoke(formTransactionEdit,null);
					Press(formTransactionEdit,"butSave");
				}
				Save((0,60),(60,0),(0,0));
				Save((60,60),(0,0));
				Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum));
				Save((0,0),(0,0));
				Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum),"One of 0.00 is saved as before.");
			});
			CollectionAssert.AreEqual(new[] { "One amount must be filled in.","Only one amount can be filled in." },listMessages);
		}

		[TestMethod]
		[Timeout(180000)]
		public void ATransaction_ThatBalances_OrDoesNot_AsBefore() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingCreate,EnumPermType.AccountingEdit },() => {
				Account accountChecking=NewAccount("Checking (synthetic)",AccountType.Asset);
				Account accountSupplies=NewAccount("Supplies (synthetic)",AccountType.Expense);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum };
				Transactions.Insert(transaction);
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(transaction,accountChecking.AccountNum) { IsNew=true };
				Show(formTransactionEdit);
				OpenPmsDental.UI.CheckBox checkSimple=(OpenPmsDental.UI.CheckBox)Find(formTransactionEdit,"checkSimple");
				checkSimple.Checked=false;
				FieldInfo fieldInfo=typeof(FormTransactionEdit).GetField("_listJournalEntries",FLAGS)!;
				MethodInfo methodInfo=typeof(FormTransactionEdit).GetMethod("FillCompound",FLAGS)!;
				JournalEntry Entry(Account account,double debit,double credit) {
					return new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=account.AccountNum,DebitAmt=debit,CreditAmt=credit,Memo="",
						Splits="",CheckNumber="" };
				}
				fieldInfo.SetValue(formTransactionEdit,new List<JournalEntry> { Entry(accountChecking,0,60),Entry(accountSupplies,40,0) });
				methodInfo.Invoke(formTransactionEdit,null);
				Press(formTransactionEdit,"butSave");
				Assert.AreEqual("0",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum));
				fieldInfo.SetValue(formTransactionEdit,new List<JournalEntry> { Entry(accountChecking,0,60),Entry(accountSupplies,60,0) });
				methodInfo.Invoke(formTransactionEdit,null);
				Press(formTransactionEdit,"butSave");
				Assert.AreEqual("2",Scalar("SELECT COUNT(*) FROM journalentry WHERE TransactionNum="+transaction.TransactionNum));
			});
			CollectionAssert.AreEqual(new[] { "Debits and Credits must be equal." },listMessages);
		}

		///<summary>Time Card Manage, Export Grid: a note with a bare line break was written on two lines.</summary>
		[TestMethod]
		public void ExportGrid_ANoteStaysOnItsLine_WhicheverLineBreaksItHas() {
			object? GetExportText(string text) => typeof(FormTimeCardManage).GetMethod("GetExportText",BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { text });
			Assert.AreEqual("Left early;  Dentist;  Back at 2;  End",GetExportText("Left\t early\r\nDentist\nBack at 2\rEnd"));
			Assert.AreEqual("",GetExportText(""));
		}

		///<summary>RD-7: these windows ended in an error, so nobody could detach what is gone, or read the entry.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ATransaction_WhoseDepositPaymentInvoiceOrReconcileIsGone_CanBeOpened() {
			List<string> listMessages=Run(new[] { EnumPermType.AccountingCreate,EnumPermType.AccountingEdit },() => {
				Account accountChecking=NewAccount("Checking (synthetic)",AccountType.Asset);
				Account accountSupplies=NewAccount("Supplies (synthetic)",AccountType.Expense);
				Transaction transaction=new Transaction { UserNum=Security.CurUser.UserNum,DepositNum=987654321,PayNum=987654321,TransactionInvoiceNum=987654321 };
				Transactions.Insert(transaction);
				JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=accountChecking.AccountNum,CreditAmt=60,DateDisplayed=DateTime.Today,Memo="",Splits="",CheckNumber="",
					ReconcileNum=987654321 });
				JournalEntries.Insert(new JournalEntry { TransactionNum=transaction.TransactionNum,AccountNum=accountSupplies.AccountNum,DebitAmt=60,DateDisplayed=DateTime.Today,Memo="",Splits="",CheckNumber="" });
				FormTransactionEdit formTransactionEdit=new FormTransactionEdit(Transactions.GetTrans(transaction.TransactionNum),accountChecking.AccountNum);
				Show(formTransactionEdit);
				Assert.AreEqual("||||",Find(formTransactionEdit,"textSourceDeposit").Text+"|"+Find(formTransactionEdit,"textSourcePay").Text+"|"+Find(formTransactionEdit,"textSourceInvoice").Text+"|"
					+Find(formTransactionEdit,"textReconcileDate").Text+"|");
				Press(formTransactionEdit,"butOpenInvoice");
				Press(formTransactionEdit,"butAttachDep");//Detach
				Press(formTransactionEdit,"butAttachPay");
				Press(formTransactionEdit,"butSave");
				Assert.AreEqual("0 0",Scalar("SELECT CONCAT(DepositNum,' ',PayNum) FROM transaction WHERE TransactionNum="+transaction.TransactionNum));
				FormJournalEntryEdit formJournalEntryEdit=new FormJournalEntryEdit { JournalEntryCur=JournalEntries.GetForTrans(transaction.TransactionNum)[0] };
				Show(formJournalEntryEdit);
				Assert.AreEqual("",Find(formJournalEntryEdit,"textReconcile").Text);
			});
			CollectionAssert.AreEqual(new[] { "This invoice was deleted by another user." },listMessages);
		}
		#endregion
	}
}
