// READS-S2 (docs/specs/api-reads.md, sections 1.1, 4 and 15; docs/port-notes/READS-S2.md): the open schedule against the stand-in, with the program's own transport, saves and freshness: what each thing
// that staff do costs in calls, that a day given up is never drawn, and what becomes of the pinboard, a lost answer and another user. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AppointmentPeriodScreenTests {
		private static long[] GetAptNums(AppointmentPeriodData? appointmentPeriodData) {
			return appointmentPeriodData!.DictRows.Keys.OrderBy(x => x).ToArray();
		}

		#region Days
		[TestMethod]
		public void ADay_IsOneCall_AndTheSameDayAgain_None() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(61);
			rig.Store(62,day:1);
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			Assert.AreEqual(ScreenLoadState.Loading,rig.Screen.State);
			Assert.IsNull(rig.Screen.Shown);
			rig.Settle();
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },rig.ListStates);
			CollectionAssert.AreEqual(new[] { "28" },rig.GetDaysAsked());
			Assert.AreEqual(1,rig.GetReads().Count,"Nothing else is asked.");
			Assert.AreEqual(1,rig.ListDrawn.Count);
			CollectionAssert.AreEqual(new long[] { 61 },GetAptNums(rig.Screen.Shown));
			Assert.AreEqual("Sampleton, Sam",rig.Screen.Shown!.TableAppointments.Rows[0]["patientName"].ToString()!.Trim());
			rig.Forget();
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			rig.Settle();
			Assert.AreEqual(0,rig.GetReads().Count);
			//Refresh asks, and does not say which answer is shown
			rig.Screen.Ask(PeriodRig.MakeQuestion(),isAnew:true);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State,"What is shown stays meanwhile.");
			rig.Settle();
			Assert.AreEqual("",rig.GetReads().Single().GetHeader("If-None-Match"));
			Assert.AreEqual(1,rig.ListDrawn.Count);
		}

		///<summary>Ten clicks on the arrow while no answer comes: nobody waits, and only the last day is drawn.</summary>
		[TestMethod]
		public void ADayGivenUp_IsNeverDrawn() {
			using PeriodRig rig=new PeriodRig();
			for(int i=0;i<=10;i++) {
				rig.Store(100+i,day:i);
			}
			rig.Open();
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			rig.Practice.HoldReads=holdReads;
			for(int i=1;i<=10;i++) {
				rig.Screen.Ask(PeriodRig.MakeQuestion(i));//returns though no answer comes
				Assert.AreEqual(ScreenLoadState.Loading,rig.Screen.State);
				Assert.IsNull(rig.Screen.Shown,"Nothing can be done with the day before.");
				rig.RunWindow();
			}
			ApiEventsFollowedTests.WaitUntil(() => rig.GetDaysAsked().Contains("07"),"the last day's question");
			holdReads.Set();
			rig.Settle();
			Assert.AreEqual(1,rig.ListDrawn.Count);
			CollectionAssert.AreEqual(new long[] { 110 },GetAptNums(rig.ListDrawn[0]));
			Assert.AreEqual(1,rig.GetDaysAsked().Count(x => x=="07"),"The last day once.");
		}

		[TestMethod]
		public void AChangeElsewhere_OnTheDay_IsAskedForOnce_AndOneOnAnotherDay_Not() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(61);
			rig.Open();
			rig.Happens(rig.Practice.Change(),day:3,patNum:99);
			rig.Settle();
			Assert.AreEqual(0,rig.GetReads().Count,"Another day and a patient who is not on this one.");
			rig.Store(63,hour:11,patNum:6);
			rig.Happens(rig.Practice.Change(),patNum:6);
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "28" },rig.GetDaysAsked());
			CollectionAssert.AreEqual(new long[] { 61,63 },GetAptNums(rig.Screen.Shown));
			//While another module is shown it is heard, and asked for when the schedule is back
			rig.Forget();
			rig.Screen.Pause();
			rig.Kit.ChangeElsewhere("/appointments/63","Note","Sample note");
			rig.Happens(rig.Practice.Change(),patNum:6);
			rig.Settle(30);
			Assert.AreEqual(0,rig.GetReads().Count);
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			rig.Settle();
			Assert.AreEqual(1,rig.GetReads().Count);
			Assert.AreEqual("Sample note",rig.Screen.Shown!.DictRows[63].Appointment.Note);
		}
		#endregion Days

		#region Saves
		private static void Move(PeriodRig rig,DateTime dateTime) {
			B.Appointment appointmentOld=rig.Screen.Shown!.DictRows[61].Appointment.Copy();
			Assert.AreNotEqual("",appointmentOld.ETagShown);
			B.Appointment appointment=appointmentOld.Copy();
			appointment.AptDateTime=dateTime;
			using(ApiSaveScope.For(rig.Screen.Saved)) {
				AppointmentSaves.Move(appointment,appointmentOld,isFromPinboard:false,null,null);
			}
			Assert.AreEqual("",appointment.ETagShown,"What was saved has another version.");
		}

		///<summary>The budget: moving an appointment is one call, and the schedule is right after it.</summary>
		[TestMethod]
		public void MovingAnAppointment_IsOneCall_WithTheVersionThatWasShown() {
			using PeriodRig rig=new PeriodRig();
			rig.ServeSaves();
			rig.Store(61);
			rig.Open();
			Move(rig,PeriodRig.Day.AddHours(13));
			Assert.AreEqual(0,rig.ListDrawn.Count,"Drawn by the window's own thread only.");
			rig.Settle();
			Assert.AreEqual(1,rig.Kit.Server.GetRequests().Count,"The save alone, without a read before or after it.");
			Assert.AreEqual(1,rig.ListDrawn.Count);
			Assert.AreEqual(13,rig.Screen.Shown!.DictRows[61].Appointment.AptDateTime.Hour);
			//A second one, with what was drawn since
			rig.Forget();
			Move(rig,PeriodRig.Day.AddDays(1).AddHours(8));
			rig.Settle();
			Assert.AreEqual(1,rig.Kit.Server.GetRequests().Count);
			Assert.AreEqual(0,rig.Screen.Shown!.DictRows.Count,"It is on another day.");
		}

		///<summary>The version is of the whole appointment: a note written elsewhere does not stop a move, another place does.</summary>
		[TestMethod]
		public void AnAppointmentChangedElsewhere_IsReadOnce_AndMovedOnlyFromWhereItWasShown() {
			using PeriodRig rig=new PeriodRig();
			rig.ServeSaves();
			rig.Store(61);
			rig.Open();
			rig.Kit.ChangeElsewhere("/appointments/61","Note","Sample note");
			rig.Practice.Change();//its event is not here yet
			Move(rig,PeriodRig.Day.AddHours(13));
			//The refusal says that the schedule is old, so it is asked for as well, in the background
			List<RecordedRequest> listRequests=rig.Kit.Server.GetRequests().Where(x => !x.PathAndQuery.Contains("/appointments/Period",StringComparison.Ordinal)).ToList();
			CollectionAssert.AreEqual(new[] { "PUT /api/v1/appointments/61","GET /api/v1/appointments/61","PUT /api/v1/appointments/61" }.Select(x => x.Split('/').Last()).ToArray(),
				listRequests.Select(x => x.PathAndQuery.Split('?')[0].Split('/').First(y => y=="61")).ToArray());
			CollectionAssert.AreEqual(new[] { false,true,false },listRequests.Select(x => x.Method=="GET").ToArray());
			Assert.AreNotEqual(listRequests[0].GetHeader("Idempotency-Key"),listRequests[2].GetHeader("Idempotency-Key"),"Another request.");
			rig.Settle();
			Assert.AreEqual("Sample note",rig.Screen.Shown!.DictRows[61].Appointment.Note);
			rig.Forget();
			rig.Kit.ChangeElsewhere("/appointments/61","AptDateTime","2026-12-28T15:00:00+00:00");
			rig.Practice.Change();
			ApiPreconditionFailedException? apiPreconditionFailedException=null;
			try {
				Move(rig,PeriodRig.Day.AddHours(8));
			}
			catch(ApiPreconditionFailedException ex) {
				apiPreconditionFailedException=ex;
			}
			Assert.IsNotNull(apiPreconditionFailedException);
			StringAssert.Contains(apiPreconditionFailedException.Message,"was changed on another computer");
			Assert.AreEqual(1,rig.Kit.Server.GetRequests().Count(x => x.Method!="GET"));
			rig.Settle();
			Assert.AreEqual(1,rig.GetDaysAsked().Count,"The user looks at it again: the schedule has it.");
			Assert.AreEqual(15,rig.Screen.Shown!.DictRows[61].Appointment.AptDateTime.Hour);
		}

		///<summary>An appointment that a save makes for the pinboard comes with the save ($Saved).</summary>
		[TestMethod]
		public void AnAppointmentMadeForThePinboard_ComesWithItsSave() {
			using PeriodRig rig=new PeriodRig();
			rig.ServeSaves();
			rig.Store(61);
			rig.Open();
			long aptNum;
			List<long> listDone=new List<long>();
			using(ApiSaveScope.For(rig.Screen.Saved)) {
				aptNum=AppointmentSaves.CreateRecall(5,0).Appointment!.AptNum;
				//The handler's next lines, before its thread can draw
				rig.Screen.WhenHere(new[] { aptNum },() => listDone.Add(aptNum));
				rig.Screen.WhenShown(() => listDone.Add(-1));//the search after it
			}
			Assert.AreEqual(0,listDone.Count);
			rig.Settle();
			CollectionAssert.AreEqual(new[] { aptNum,-1 },listDone);
			Assert.AreEqual(0,rig.GetReads().Count);
			StringAssert.Contains(Uri.UnescapeDataString(rig.Kit.Server.GetRequests().Single().GetHeader("Openpms-Screen")),"$Saved");
			CollectionAssert.AreEqual(new[] { 61,aptNum },GetAptNums(rig.Screen.Shown));
			//On the pinboard now: the same day costs nothing, and the next one keeps it
			rig.Forget();
			rig.Screen.Ask(PeriodRig.MakeQuestion(0,aptNum));
			rig.Settle();
			Assert.AreEqual(0,rig.GetReads().Count);
			rig.Screen.Ask(PeriodRig.MakeQuestion(1,aptNum));
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "29 "+aptNum },rig.GetDaysAsked());
			CollectionAssert.AreEqual(new[] { aptNum },GetAptNums(rig.Screen.Shown));
		}
		#endregion Saves

		#region The pinboard
		[TestMethod]
		public void AnAppointmentForThePinboard_IsAskedForWithTheDay_WhenItIsNotHere() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(61);
			rig.Store(70,day:9);
			rig.Open();
			List<string> listDone=new List<string>();
			rig.Screen.WhenHere(new long[] { 61 },() => listDone.Add("61"));
			CollectionAssert.AreEqual(new[] { "61" },listDone,"It is drawn: at once.");
			rig.Screen.WhenHere(new long[] { 70 },() => listDone.Add("70 "+rig.Screen.Shown!.DictRows.ContainsKey(70)));
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "28 70" },rig.GetDaysAsked());
			CollectionAssert.AreEqual(new[] { "61","70 True" },listDone);
			//One that does not exist: asked for once, and the action finds nothing
			rig.Forget();
			rig.Screen.WhenHere(new long[] { 999 },() => listDone.Add("999 "+rig.Screen.Shown!.DictRows.ContainsKey(999)));
			rig.Settle();
			Assert.AreEqual(1,rig.GetReads().Count);
			Assert.AreEqual("999 False",listDone.Last());
		}

		///<summary>The pinboard keeps what it waits for when another day is chosen; what belongs to a day is dropped with it.</summary>
		[TestMethod]
		public void AnotherDay_KeepsWhatThePinboardWaitsFor() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(70,day:9);
			rig.Open();
			List<string> listDone=new List<string>();
			rig.Screen.Ask(PeriodRig.MakeQuestion(1));
			rig.Screen.WhenShown(() => listDone.Add("day 1"));
			rig.Screen.WhenHere(new long[] { 70 },() => listDone.Add("70"));
			rig.Screen.Ask(PeriodRig.MakeQuestion(2));
			rig.Screen.WhenShown(() => listDone.Add("day 2"));
			rig.Settle();
			CollectionAssert.AreEqual(new[] { "70","day 2" },listDone);
			Assert.AreEqual("30 70",rig.GetDaysAsked().Last());
			Assert.IsTrue(rig.GetDaysAsked().Count<=2,"The day that was given up, if it was sent at all, and the other.");
		}

		///<summary>More than the API takes in one question: what fits comes, and it ends.</summary>
		[TestMethod]
		public void MoreForThePinboardThanTheApiTakes_Ends() {
			using PeriodRig rig=new PeriodRig();
			rig.Open();
			int countDone=0;
			rig.Screen.WhenHere(Enumerable.Range(1000,AppointmentPeriodQuestion.PINNED_MAX+1).Select(x => (long)x).ToArray(),() => countDone++);
			rig.Settle();
			Assert.AreEqual(1,countDone);
			Assert.AreEqual(1,rig.GetReads().Count);
		}
		#endregion The pinboard

		#region When there is no answer
		[TestMethod]
		public void WithoutAnAnswer_TheReasonIsTold_AndTheDayComesByItself() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(61);
			rig.Practice.IsDown=true;
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			ApiEventsFollowedTests.WaitUntil(() => { rig.Settle(1);return rig.Screen.State==ScreenLoadState.Failed; },"the reason");
			Assert.IsInstanceOfType(rig.ExceptionFailed,typeof(ApiException));
			rig.Practice.IsDown=false;
			rig.Settle(120);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State);
			//What is shown stays when a later answer does not come
			rig.Forget();
			rig.Practice.IsDown=true;
			rig.Happens(rig.Practice.Change());
			rig.Settle();
			Assert.IsTrue(rig.GetReads().Count>0);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State);
			Assert.AreEqual(0,rig.ListStates.Count);
		}

		[TestMethod]
		public void WithoutASession_ItIsOpenedAgain_WithTheDayChosenLast() {
			using PeriodRig rig=new PeriodRig();
			rig.CountNoSession=1;
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			rig.Settle(2);
			Assert.AreEqual(ScreenLoadState.Failed,rig.Screen.State);
			Assert.IsNull(rig.Screen.Saved,"A save then names no screen.");
			rig.Settle(8);
			Assert.AreEqual(ScreenLoadState.Shown,rig.Screen.State);
			Assert.AreEqual(2,rig.CountOpened);
			CollectionAssert.AreEqual(new[] { "28" },rig.GetDaysAsked());
		}

		///<summary>What was shown to one user is not kept for the next.</summary>
		[TestMethod]
		public void AnotherUser_GetsAnAnswerOfTheirOwn() {
			using PeriodRig rig=new PeriodRig();
			rig.Store(61);
			rig.Open();
			using ManualResetEventSlim holdReads=new ManualResetEventSlim();
			rig.Practice.HoldReads=holdReads;
			rig.Screen.Ask(PeriodRig.MakeQuestion(),isAnew:true);
			ApiEventsFollowedTests.WaitUntil(() => rig.Practice.IsReading,"the question of the user before");
			rig.SignIn=2;
			Assert.IsTrue(rig.Screen.IsOfAnotherSignIn);
			holdReads.Set();
			rig.Settle();
			Assert.AreEqual(0,rig.ListDrawn.Count,"An answer for the user before is not drawn.");
			rig.Kit.Server.ClearRequests();
			rig.Screen.Ask(PeriodRig.MakeQuestion());
			Assert.AreEqual(ScreenLoadState.Loading,rig.Screen.State);
			Assert.IsNull(rig.Screen.Shown);
			rig.Settle();
			Assert.AreEqual("",rig.GetReads().Single().GetHeader("If-None-Match"));
			Assert.AreEqual(1,rig.ListDrawn.Count);
		}
		#endregion When there is no answer
	}
}
