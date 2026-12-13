// CATCHUP-PROG (docs/specs/catch-up-program.md, section 2): the claim report timer's rule. In time mode it retrieves at the set time every day
// while signed in, and once at sign-in when a set time was missed; never twice. Interval mode is unchanged. The times are given to the rule,
// so no test waits on the clock; the thread's wiring is checked in its source. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BCLAIMTests {
	[TestClass]
	public class ClaimReportTimeTests {
		///<summary>The set time, 8:00 (only its time of day counts; the preference keeps a date too).</summary>
		private static readonly DateTime _timeOfDay=new DateTime(2001,1,1,8,0,0);
		private static readonly DateTime _monday=new DateTime(2026,12,14);

		///<summary>Runs the timer as the thread does: a check at sign-in, then one a minute until dateTimeEnd, each run writing the last time.
		///Returns the times it retrieved.</summary>
		private static List<DateTime> RunMinutes(DateTime dateTimeSignIn,DateTime dateTimeEnd,ref DateTime dateTimeLast,
			double intervalMinutes=0)
		{
			List<DateTime> listRuns=new List<DateTime>();
			for(DateTime dateTimeNow=dateTimeSignIn;dateTimeNow<=dateTimeEnd;dateTimeNow=dateTimeNow.AddMinutes(1)) {
				if(Clearinghouses.IsTimeToRetrieveAutomatic(dateTimeNow,dateTimeLast,intervalMinutes,_timeOfDay)) {
					listRuns.Add(dateTimeNow);
					dateTimeLast=dateTimeNow;
				}
			}
			return listRuns;
		}

		[TestMethod]
		public void LastReceiveTime_IsTodaysOnceItHasCome_ElseYesterdays() {
			Assert.AreEqual(_monday.AddHours(8),Clearinghouses.GetLastReceiveTime(_monday.AddHours(8),_timeOfDay),"At the time itself: today's.");
			Assert.AreEqual(_monday.AddHours(8),Clearinghouses.GetLastReceiveTime(_monday.AddHours(23).AddMinutes(59),_timeOfDay));
			Assert.AreEqual(_monday.AddDays(-1).AddHours(8),Clearinghouses.GetLastReceiveTime(_monday.AddHours(7).AddMinutes(59),_timeOfDay));
			Assert.AreEqual(_monday,Clearinghouses.GetLastReceiveTime(_monday.AddHours(0.5),DateTime.MinValue),"Midnight: today's at 0:00.");
		}

		[TestMethod]
		public void SignedInBeforeTheTime_RetrievesAtTheTime_Once() {
			DateTime dateTimeLast=_monday.AddDays(-1).AddHours(8).AddMinutes(1);//Yesterday's run.
			List<DateTime> listRuns=RunMinutes(_monday.AddHours(7).AddMinutes(30),_monday.AddHours(17),ref dateTimeLast);
			CollectionAssert.AreEqual(new[] { _monday.AddHours(8) },listRuns,"Before: nothing that day. Now: one run at 8:00, none after.");
		}

		[TestMethod]
		public void SignedInAllWeek_RetrievesEachDayAtTheTime() {
			DateTime dateTimeLast=_monday.AddDays(-1).AddHours(8);
			List<DateTime> listRuns=RunMinutes(_monday.AddHours(6),_monday.AddDays(3).AddHours(6),ref dateTimeLast);
			CollectionAssert.AreEqual(new[] { _monday.AddHours(8),_monday.AddDays(1).AddHours(8),_monday.AddDays(2).AddHours(8) },listRuns);
		}

		[TestMethod]
		public void MissedDay_RunsOnceAtSignIn_EvenBeforeTheTime_ThenAtTheTime() {
			//Friday's run, then the computer was off over the weekend: Monday 7:30 is after Sunday's 8:00, which was missed.
			DateTime dateTimeLast=_monday.AddDays(-3).AddHours(8);
			List<DateTime> listRuns=RunMinutes(_monday.AddHours(7).AddMinutes(30),_monday.AddHours(12),ref dateTimeLast);
			CollectionAssert.AreEqual(new[] { _monday.AddHours(7).AddMinutes(30),_monday.AddHours(8) },listRuns,
				"One catch-up run for the missed days (reports wait at the clearinghouse), then today's at the time.");
		}

		[TestMethod]
		public void MissedTimeToday_RunsOnceAtSignIn_NotAgainToday() {
			DateTime dateTimeLast=_monday.AddDays(-1).AddHours(8);
			List<DateTime> listRuns=RunMinutes(_monday.AddHours(10),_monday.AddHours(23).AddMinutes(59),ref dateTimeLast);
			CollectionAssert.AreEqual(new[] { _monday.AddHours(10) },listRuns);
		}

		[TestMethod]
		public void AlreadyRunToday_SignInAgain_DoesNotRunTwice() {
			DateTime dateTimeLast=_monday.AddHours(8);
			Assert.IsFalse(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(9),dateTimeLast,0,_timeOfDay),"A second sign-in the same day.");
			Assert.IsFalse(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddDays(1).AddHours(7),dateTimeLast,0,_timeOfDay),"Next morning, before the time.");
			Assert.IsTrue(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddDays(1).AddHours(8),dateTimeLast,0,_timeOfDay),"Next day at the time.");
		}

		[TestMethod]
		public void ManualRetrievalBeforeTheTime_DoesNotCountForTheTime() {
			//Get Reports pressed at 7:00 writes the last time too; the 8:00 run still comes.
			DateTime dateTimeLast=_monday.AddHours(7);
			Assert.IsFalse(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(7).AddMinutes(30),dateTimeLast,0,_timeOfDay));
			Assert.IsTrue(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(8),dateTimeLast,0,_timeOfDay));
		}

		[TestMethod]
		public void NeverRetrieved_RunsAtSignIn() {
			Assert.IsTrue(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(7),DateTime.MinValue,0,_timeOfDay));
		}

		[TestMethod]
		public void IntervalMode_IsUnchanged() {
			DateTime dateTimeLast=_monday.AddHours(9);
			Assert.IsFalse(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(9).AddMinutes(14),dateTimeLast,15,_timeOfDay));
			Assert.IsTrue(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddHours(9).AddMinutes(15),dateTimeLast,15,_timeOfDay));
			Assert.IsTrue(Clearinghouses.IsTimeToRetrieveAutomatic(_monday.AddDays(2),dateTimeLast,15,_timeOfDay));
			DateTime dateTimeLastRun=_monday.AddHours(9);
			List<DateTime> listRuns=RunMinutes(_monday.AddHours(9),_monday.AddHours(10),ref dateTimeLastRun,intervalMinutes:20);
			CollectionAssert.AreEqual(new[] { _monday.AddHours(9).AddMinutes(20),_monday.AddHours(9).AddMinutes(40),_monday.AddHours(10) },listRuns);
		}

		///<summary>The thread no longer ends after one run in time mode: it looks every minute, and after the first run only when it is time.</summary>
		[TestMethod]
		public void ClaimReportThread_InTimeMode_KeepsRunning() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Main Modules","FormOpenDentalThreads.cs"))).Replace("\r\n","\n");
			int start=source.IndexOf("private void BeginClaimReportThread() {",StringComparison.Ordinal);
			Assert.IsTrue(start>=0);
			string body=source.Substring(start,source.IndexOf("#endregion",start,StringComparison.Ordinal)-start);
			StringAssert.Contains(body,"bool isTimeOfDayMode=claimReportRetrieveIntervalMS<=0;");
			StringAssert.Contains(body,"claimReportRetrieveIntervalMS=(int)TimeSpan.FromMinutes(1).TotalMilliseconds;");
			StringAssert.Contains(body,"if(isTimeOfDayMode && !isFirstRunNow && !Clearinghouses.IsTimeToRetrieveReportsAutomatic()) {");
			StringAssert.Contains(body,"Clearinghouses.RetrieveReportsAutomatic(false,IsClaimReportSkipped);");
		}
	}
}
