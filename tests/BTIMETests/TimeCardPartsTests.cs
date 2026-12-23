// BUGS-TIME (docs/specs/api-accounting-time-supplies.md, section 9): the decisions taken out of the time clock's windows and calculations, each by
// itself. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BTIMETests {
	[TestClass]
	public class TimeCardPartsTests {
		private static ClockEvent Event(int day,string from,string to) {
			return new ClockEvent { TimeDisplayed1=At(day,from),TimeDisplayed2=At(day,to) };
		}

		private static DateTime At(int day,string time) {
			return new DateTime(2026,3,day)+TimeSpan.Parse(time,CultureInfo.InvariantCulture);
		}

		private static string Unpaid(params ClockEvent[] arrayClockEvents) {
			return string.Join(" ",UnpaidBreakTime.GetForBreaks(arrayClockEvents.ToList())
				.Select(x => x.DateTimeStart.ToString("d H:mm",CultureInfo.InvariantCulture)+"-"+x.DateTimeStop.ToString("H:mm",CultureInfo.InvariantCulture)));
		}

		[TestMethod]
		public void UnpaidBreakTime_IsWhatADaysBreaksExceedThirtyMinutesBy() {
			Assert.AreEqual("",Unpaid());
			Assert.AreEqual("",Unpaid(Event(2,"10:00","10:30")));
			Assert.AreEqual("",Unpaid(Event(2,"10:00","10:31")),"31 minutes: nothing, as in Calc Daily.");
			Assert.AreEqual("2 10:30-10:32",Unpaid(Event(2,"10:00","10:32")));
			Assert.AreEqual("2 15:10-15:20",Unpaid(Event(2,"10:00","10:20"),Event(2,"15:00","15:20")));
			Assert.AreEqual("2 15:10-15:20 2 16:00-16:05",Unpaid(Event(2,"16:00","16:05"),Event(2,"15:00","15:20"),Event(2,"10:00","10:20")),"In any order.");
			Assert.AreEqual("",Unpaid(Event(2,"10:00","10:20"),Event(3,"10:00","10:20")),"Each day for itself.");
		}

		[TestMethod]
		public void PaidHours_AreLessTheUnpaidTimeInThem() {
			List<UnpaidBreakTime> listUnpaidBreakTimes=UnpaidBreakTime.GetForBreaks(new List<ClockEvent> { Event(2,"10:00","10:50") });//10:30 to 10:50
			TimeSpan Paid(string from,string to) {
				return UnpaidBreakTime.GetPaidHours(listUnpaidBreakTimes,At(2,from),At(2,to));
			}
			Assert.AreEqual(new TimeSpan(3,40,0),Paid("8:00","12:00"));
			Assert.AreEqual(new TimeSpan(2,30,0),Paid("8:00","10:30"));
			Assert.AreEqual(new TimeSpan(2,30,0),Paid("8:00","10:40"));
			Assert.AreEqual(new TimeSpan(1,10,0),Paid("10:50","12:00"));
			Assert.AreEqual(TimeSpan.Zero,Paid("10:35","10:45"));
			Assert.AreEqual(TimeSpan.FromHours(4),UnpaidBreakTime.GetPaidHours(new List<UnpaidBreakTime>(),At(2,"8:00"),At(2,"12:00")));
		}

		[TestMethod]
		public void MoreThanClocked_IsMoreOvertimeThanTime() {
			TimeSpan timeSpanClocked=TimeSpan.FromHours(2);
			Assert.IsFalse(TypedHours.IsMoreThanClocked(timeSpanClocked,TimeSpan.Zero,TimeSpan.FromHours(2)),"All of it can be overtime.");
			Assert.IsTrue(TypedHours.IsMoreThanClocked(timeSpanClocked,TimeSpan.Zero,new TimeSpan(2,1,0)));
			Assert.IsTrue(TypedHours.IsMoreThanClocked(timeSpanClocked,TimeSpan.FromMinutes(-10),TimeSpan.FromHours(2)));
			Assert.IsFalse(TypedHours.IsMoreThanClocked(timeSpanClocked,TimeSpan.FromHours(1),TimeSpan.FromHours(3)));
		}

		[TestMethod]
		public void RateHoursTyped() {
			Dictionary<string,TimeSpan?> dictionary=new Dictionary<string,TimeSpan?> { [""]=TypedHours.TimeSpanNone,["0"]=TimeSpan.Zero,["1.5"]=new TimeSpan(1,30,0),
				["1:30"]=new TimeSpan(1,30,0),["1:30:15"]=new TimeSpan(1,30,15),["1x"]=null,["1:75"]=null,["-1"]=null,["-1:00"]=null,["NaN"]=null,["9999"]=null };
			foreach(KeyValuePair<string,TimeSpan?> keyValuePair in dictionary) {
				bool isRead=TypedHours.TryParseRate(keyValuePair.Key,out TimeSpan timeSpan);
				Assert.AreEqual(keyValuePair.Value!=null,isRead,keyValuePair.Key);
				if(isRead) {
					Assert.AreEqual(keyValuePair.Value,timeSpan,keyValuePair.Key);
				}
			}
		}

		[TestMethod]
		public void HoursShownForAnAdjustment() {
			Assert.AreEqual(TimeSpan.FromHours(5),TypedHours.GetShown(new TimeAdjust { RegHours=TimeSpan.FromHours(-5),OTimeHours=TimeSpan.FromHours(5) }));
			Assert.AreEqual(TimeSpan.FromHours(-2),TypedHours.GetShown(new TimeAdjust { RegHours=TimeSpan.FromHours(-2) }));
			Assert.AreEqual(TimeSpan.FromHours(8),TypedHours.GetShown(new TimeAdjust { PtoDefNum=3,PtoHours=TimeSpan.FromHours(8) }));
		}

		[TestMethod]
		public void EmployeesOfARule_HaveItsOwn() {
			Employee employeeShown=new Employee { EmployeeNum=1 };
			Employee employeeHidden=new Employee { EmployeeNum=2,IsHidden=true };
			List<Employee> listEmployees=new List<Employee> { employeeShown };
			string Get(long employeeNum) {
				return string.Join(",",TimeCardRuleEmployees.GetForEdit(listEmployees,employeeNum,x => x==2 ? employeeHidden : null).Select(x => x.EmployeeNum));
			}
			Assert.AreEqual("1",Get(0));
			Assert.AreEqual("1",Get(1));
			Assert.AreEqual("1,2",Get(2));
			Assert.AreEqual("1",Get(3),"A deleted one.");
			Assert.AreEqual(1,listEmployees.Count);
		}

		[TestMethod]
		public void PayPeriodsThatHoldAnEvent() {
			PayPeriod payPeriodFirst=new PayPeriod { DateStart=new DateTime(2026,3,1),DateStop=new DateTime(2026,3,14) };
			PayPeriod payPeriodNext=new PayPeriod { DateStart=new DateTime(2026,3,15),DateStop=new DateTime(2026,3,28) };
			PayPeriod payPeriodTwin=new PayPeriod { DateStart=new DateTime(2026,3,8),DateStop=new DateTime(2026,3,14) };
			bool IsOnlyIn(PayPeriod[] arraySelected,PayPeriod[] arrayOther,ClockEvent clockEvent) {
				return PayPeriods.IsAnyEventOnlyInSelected(arraySelected.Concat(arrayOther).ToList(),arraySelected.ToList(),new List<ClockEvent> { clockEvent });
			}
			PayPeriod[] arrayNone=Array.Empty<PayPeriod>();
			Assert.IsTrue(IsOnlyIn(new[] { payPeriodFirst },arrayNone,Event(14,"8:00","17:00")),"The last day.");
			Assert.IsTrue(IsOnlyIn(new[] { payPeriodFirst },arrayNone,Event(1,"0:00","8:00")),"The first.");
			Assert.IsTrue(IsOnlyIn(new[] { payPeriodFirst },arrayNone,new ClockEvent { TimeDisplayed1=At(14,"8:00") }),"Still open.");
			Assert.IsFalse(IsOnlyIn(new[] { payPeriodFirst },new[] { payPeriodNext },Event(15,"8:00","17:00")),"The next period's.");
			Assert.IsFalse(IsOnlyIn(new[] { payPeriodFirst },new[] { payPeriodTwin },Event(14,"8:00","17:00")),"Also in another that stays.");
			Assert.IsTrue(IsOnlyIn(new[] { payPeriodFirst,payPeriodTwin },arrayNone,Event(14,"8:00","17:00")),"Both selected.");
		}
	}
}
