// API-READS, piece G3 (docs/specs/api-reads.md, section 4.1): ApiFreshness, rule by rule. Every order of saves, answers and events is in ApiFreshnessOrdersTests.cs.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	///<summary>A clock that stands still until the test moves it, the timestamps included.</summary>
	internal sealed class FreshnessClock:TimeProvider {
		private long _ticks=TimeSpan.TicksPerDay;

		public override long TimestampFrequency => TimeSpan.TicksPerSecond;

		public override long GetTimestamp() {
			return Interlocked.Read(ref _ticks);
		}

		public void Advance(TimeSpan timeSpan) {
			Interlocked.Add(ref _ticks,timeSpan.Ticks);
		}
	}

	[TestClass]
	public class ApiFreshnessTests {
		private const string A="series-a";
		private const string B="series-b";
		private readonly FreshnessClock _clock=new FreshnessClock();
		private readonly List<string> _listDrawn=new List<string>();

		private static ApiAsOf InA(long num) {
			return new ApiAsOf(A,num);
		}

		private static ApiAsOf InB(long num) {
			return new ApiAsOf(B,num);
		}

		private static ApiFreshnessCall Begin(ApiFreshness apiFreshness) {
			ApiFreshnessCall? call=apiFreshness.TryBeginRead();
			Assert.IsNotNull(call,"A read is due now. Wait: "+apiFreshness.GetWait());
			return call;
		}

		private ApiFreshnessOutcome Take(ApiFreshness apiFreshness,ApiFreshnessCall call,ApiAsOf asOf) {
			return apiFreshness.Take(call,asOf,() => _listDrawn.Add(asOf.ToString()));
		}

		///<summary>A save's answer with the screen; screen and save have the same number.</summary>
		private ApiFreshnessOutcome TakeSave(ApiFreshness apiFreshness,ApiFreshnessCall call,ApiAsOf asOf) {
			return apiFreshness.SaveBrought(call,asOf,asOf,() => _listDrawn.Add(asOf.ToString()));
		}

		///<summary>A screen that shows num, with the gap after its read over.</summary>
		private ApiFreshness Showing(long num) {
			ApiFreshness apiFreshness=new ApiFreshness(_clock);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(num)));
			_clock.Advance(TimeSpan.FromMinutes(1));
			_listDrawn.Clear();
			return apiFreshness;
		}

		[TestMethod]
		public void FirstRead_IsDueAtOnce_AsksForTheWhole_AndOnlyOneRuns() {
			ApiFreshness apiFreshness=new ApiFreshness(_clock);
			Assert.IsTrue(apiFreshness.IsOutOfDate);
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait());
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsFalse(call.IsVersionAllowed);
			Assert.IsNull(apiFreshness.TryBeginRead());
			Assert.IsNull(apiFreshness.GetWait());
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InA(97)));
			Assert.AreEqual(InA(97),apiFreshness.Shows);
			Assert.IsFalse(apiFreshness.IsOutOfDate);
			Assert.IsNull(apiFreshness.GetWait());
		}

		///<summary>The design's example: shows 97, a colleague's 99 is on its way, an own save without a screen answers 100.</summary>
		[TestMethod]
		public void SaveWithoutScreen_RaisesMustHaveOnly_SoTheColleaguesEventCounts() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),InA(100));
			Assert.AreEqual(InA(97),apiFreshness.Shows);
			Assert.AreEqual(InA(100),apiFreshness.MustHave);
			Assert.IsTrue(apiFreshness.NoteEvent(InA(99)));
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(100)));
			Assert.IsFalse(apiFreshness.IsOutOfDate);
			Assert.IsFalse(apiFreshness.NoteEvent(InA(99)),"It is shown.");
			Assert.IsFalse(apiFreshness.NoteEvent(InA(100)));
		}

		///<summary>The colleague's 99 is not finished when the own save, 100, answers. A screen that is only sure of 98 lacks the save, so it is not drawn.</summary>
		[TestMethod]
		public void SaveWithAScreenThatIsNotThatFar_IsNotDrawn() {
			ApiFreshness apiFreshness=Showing(97);
			ApiFreshnessOutcome apiFreshnessOutcome=apiFreshness.SaveBrought(apiFreshness.BeginSave(true),InA(100),InA(98),() => _listDrawn.Add("98"));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,apiFreshnessOutcome);
			Assert.IsEmpty(_listDrawn);
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,Begin(apiFreshness),InA(99)));
			_clock.Advance(ApiFreshness.WaitBehind);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(100)));
		}

		///<summary>The save's event could not be written, so its answer has no number: no number can say whether an answer has the save, only that it was asked for afterwards.</summary>
		[TestMethod]
		public void SaveWithoutANumber_NoAnswerToAnEarlierQuestionIsDrawn() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callRead=Begin(apiFreshness);
			ApiFreshnessCall callSave=apiFreshness.BeginSave(false);
			apiFreshness.SaveAnswered(callSave,null);
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,callRead,InA(99)));
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait());
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(99)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void AnswerFromBeforeTheSave_IsNeverDrawn_AndAskedAgain() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callRead=Begin(apiFreshness);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),InA(100));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,callRead,InA(98)));
			Assert.IsEmpty(_listDrawn);
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait(),"An own save doesn't wait for the gap of events.");
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(100)));
		}

		[TestMethod]
		public void OldAnswerAfterTheSavesScreen_IsThrownAway_AndNothingIsAsked() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callRead=Begin(apiFreshness);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,TakeSave(apiFreshness,apiFreshness.BeginSave(true),InA(100)));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,callRead,InA(98)));
			Assert.IsNull(apiFreshness.GetWait(),"Nothing is missing.");
		}

		///<summary>Two answers with the same number: the one that was asked for first may lack a change that has no number yet and is shown already.</summary>
		[TestMethod]
		public void SameNumber_TheOneAskedForEarlierIsNotDrawnOverTheLaterOne() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
			ApiFreshnessCall callRead=Begin(apiFreshness);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,TakeSave(apiFreshness,apiFreshness.BeginSave(true),InA(97)));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,callRead,InA(97)));
			Assert.IsNull(apiFreshness.GetWait(),"The save's screen was read after the change.");
		}

		///<summary>In a busy hour an event arrives during every read. The screen must follow all the same.</summary>
		[TestMethod]
		public void EventsDuringEveryRead_DontKeepTheScreenOld() {
			ApiFreshness apiFreshness=Showing(100);
			apiFreshness.NoteEvent(InA(101));
			for(int num=101;num<120;num++) {
				ApiFreshnessCall call=Begin(apiFreshness);
				apiFreshness.NoteEvent(InA(num+1));
				Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InA(num)));
				Assert.IsTrue(apiFreshness.IsOutOfDate);
				_clock.Advance(ApiFreshness.GapForEvents);
			}
			Assert.HasCount(19,_listDrawn);
		}

		[TestMethod]
		public void AHundredEventsInASecond_AreTwoReads_TheFirstAtOnce() {
			ApiFreshness apiFreshness=Showing(100);
			int countReads=0;
			for(int i=1;i<=100;i++) {
				apiFreshness.NoteEvent(InA(100+i));
				ReadWhenDue(100+i);
				if(i==1) {
					Assert.AreEqual(1,countReads);
				}
				_clock.Advance(TimeSpan.FromMilliseconds(10));
			}
			_clock.Advance(ApiFreshness.GapForEvents);
			ReadWhenDue(200);
			Assert.AreEqual(2,countReads);
			Assert.AreEqual(InA(200),apiFreshness.Shows);
			Assert.IsNull(apiFreshness.GetWait());

			void ReadWhenDue(long num) {
				ApiFreshnessCall? call=apiFreshness.TryBeginRead();
				if(call!=null) {
					countReads++;
					Take(apiFreshness,call,InA(num));
				}
			}
		}

		///<summary>The save's own event comes before its answer, which has the screen: no read of its own for it.</summary>
		[TestMethod]
		public void OwnEventBeforeTheSavesAnswer_AsksNothing_ButNotForever() {
			ApiFreshness apiFreshness=Showing(97);
			ApiFreshnessCall callSave=apiFreshness.BeginSave(true);
			Assert.IsTrue(apiFreshness.NoteEvent(InA(98)));
			Assert.IsNull(apiFreshness.TryBeginRead());
			Assert.AreEqual(ApiFreshness.HoldForSave,apiFreshness.GetWait());
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,TakeSave(apiFreshness,callSave,InA(98)));
			Assert.IsNull(apiFreshness.GetWait());
			apiFreshness.BeginSave(true);
			apiFreshness.NoteEvent(InA(99));
			_clock.Advance(ApiFreshness.HoldForSave);
			Assert.IsNotNull(apiFreshness.TryBeginRead(),"A long save doesn't keep the screen old.");
		}

		[TestMethod]
		public void SaveWithoutScreen_IsOneCallInTheBackground_WhereverItsEventComes() {
			foreach(bool isEventFirst in new[] { true,false }) {
				ApiFreshness apiFreshness=Showing(97);
				ApiFreshnessCall callSave=apiFreshness.BeginSave(false);
				if(isEventFirst) {
					apiFreshness.NoteEvent(InA(98));
					Take(apiFreshness,Begin(apiFreshness),InA(98));
				}
				apiFreshness.SaveAnswered(callSave,InA(98));
				if(!isEventFirst) {
					Take(apiFreshness,Begin(apiFreshness),InA(98));
				}
				apiFreshness.NoteEvent(InA(98));
				Assert.IsNull(apiFreshness.GetWait());
			}
		}

		[TestMethod]
		public void AnswersThatStayBehind_AreAskedAgainMoreAndMoreSlowly() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),InA(100));
			List<double> listWaits=new List<double>();
			for(int i=0;i<8;i++) {
				Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,Begin(apiFreshness),InA(98)));
				listWaits.Add(apiFreshness.GetWait()!.Value.TotalMilliseconds);
				Assert.IsNull(apiFreshness.TryBeginRead());
				_clock.Advance(apiFreshness.GetWait()!.Value);
			}
			CollectionAssert.AreEqual(new double[] { 100,200,400,800,1600,3200,5000,5000 },listWaits);
			Assert.IsEmpty(_listDrawn);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(100)));
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),InA(101));
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait(),"The waits begin anew.");
		}

		///<summary>The same for a Refresh, when the screen already shows more than the API can promise yet.</summary>
		[TestMethod]
		public void RefreshWhileAnEarlierNumberIsOpen_Waits() {
			ApiFreshness apiFreshness=Showing(97);
			TakeSave(apiFreshness,apiFreshness.BeginSave(true),InA(100));
			apiFreshness.RequireAnew(ApiFreshnessReason.Refresh);
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,Begin(apiFreshness),InA(98)));
			Assert.AreEqual(ApiFreshness.WaitBehind,apiFreshness.GetWait());
			_clock.Advance(ApiFreshness.WaitBehind);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(100)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void FailedReads_WaitLongerEachTime_AndRefreshDoesNot() {
			ApiFreshness apiFreshness=new ApiFreshness(_clock);
			List<double> listWaits=new List<double>();
			for(int i=0;i<6;i++) {
				apiFreshness.ReadFailed(Begin(apiFreshness));
				listWaits.Add(apiFreshness.GetWait()!.Value.TotalSeconds);
				_clock.Advance(apiFreshness.GetWait()!.Value);
			}
			CollectionAssert.AreEqual(new double[] { 1,2,5,10,30,30 },listWaits);
			apiFreshness.ReadFailed(Begin(apiFreshness));
			apiFreshness.RequireAnew(ApiFreshnessReason.Refresh);
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait());
		}

		[TestMethod]
		public void AnotherSeries_InAnEvent_AsksWithoutAVersion_AndBothNumbersBeginAgain() {
			ApiFreshness apiFreshness=Showing(97);
			Assert.IsTrue(apiFreshness.NoteEvent(InB(5)));
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsFalse(call.IsVersionAllowed);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InB(5)));
			Assert.AreEqual(InB(5),apiFreshness.Shows);
			Assert.AreEqual(InB(5),apiFreshness.MustHave);
			Assert.IsFalse(apiFreshness.IsOutOfDate);
		}

		[TestMethod]
		public void AnotherSeries_InASignOfLife_AsksOnce() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteSeries(A);
			Assert.IsFalse(apiFreshness.IsOutOfDate);
			apiFreshness.NoteSeries(B);
			apiFreshness.NoteSeries(B);
			Take(apiFreshness,Begin(apiFreshness),InB(0));
			Assert.IsNull(apiFreshness.GetWait());
		}

		///<summary>An answer of the old database that comes late must not bring its series back; one event of it costs a call and no more.</summary>
		[TestMethod]
		public void LateAnswerOfTheFormerSeries_IsNotDrawn_AndTheScreenComesToRest() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callRead=Begin(apiFreshness);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,TakeSave(apiFreshness,apiFreshness.BeginSave(true),InB(3)));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,callRead,InA(98)));
			_clock.Advance(ApiFreshness.GapForEvents);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InB(3)));
			Assert.IsNull(apiFreshness.GetWait());
			apiFreshness.NoteEvent(InA(99));
			_clock.Advance(ApiFreshness.GapForEvents);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InB(3)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void Unchanged_RaisesShows() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(99));
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsTrue(call.IsVersionAllowed);
			Assert.AreEqual(ApiFreshnessOutcome.Unchanged,apiFreshness.TakeUnchanged(call,InA(99)));
			Assert.AreEqual(InA(99),apiFreshness.Shows);
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void Unchanged_FromBeforeAnOwnSave_IsThrownAway() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall call=Begin(apiFreshness);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),InA(99));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,apiFreshness.TakeUnchanged(call,InA(98)));
			Assert.IsTrue(apiFreshness.IsOutOfDate);
		}

		///<summary>The database was restored while the question was on its way: its "unchanged" is about a version of the former one.</summary>
		[TestMethod]
		public void Unchanged_InAnotherSeries_IsNotBelieved() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,apiFreshness.TakeUnchanged(Begin(apiFreshness),InB(5)));
			Assert.AreEqual(InA(97),apiFreshness.Shows);
			_clock.Advance(ApiFreshness.GapForEvents);
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsFalse(call.IsVersionAllowed);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InB(5)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		///<summary>"Unchanged" speaks of the version that was asked about. When a save's screen was drawn meanwhile, that is not what is shown, however high its number.</summary>
		[TestMethod]
		public void Unchanged_AfterAnotherAnswerWasDrawn_SaysNothingOfTheScreen() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall call=Begin(apiFreshness);
			TakeSave(apiFreshness,apiFreshness.BeginSave(true),InA(99));
			apiFreshness.NoteEvent(InA(100));//takes the save back: the content is as before both
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,apiFreshness.TakeUnchanged(call,InA(100)));
			Assert.AreEqual(InA(99),apiFreshness.Shows);
			Assert.IsTrue(apiFreshness.IsOutOfDate);
		}

		[TestMethod]
		public void Refresh_AsksAtOnceAndForTheWhole_AndOneThatBeganBeforeIsNotEnough() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callBefore=Begin(apiFreshness);
			apiFreshness.RequireAnew(ApiFreshnessReason.Refresh);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,callBefore,InA(98)));
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsFalse(call.IsVersionAllowed);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InA(98)),"What a writer beside the API changed has no number.");
			Assert.IsNull(apiFreshness.GetWait());
		}

		///<summary>What has no number cannot be told from what came before it but by when the question was asked: the second one needs a question of its own.</summary>
		[TestMethod]
		public void TheSameWithoutANumber_WhileItIsAskedFor_CountsAgain() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
			ApiFreshnessCall call=Begin(apiFreshness);
			apiFreshness.RequireAnew(ApiFreshnessReason.ChangedWithoutEvent);
			Take(apiFreshness,call,InA(97));
			Assert.IsTrue(apiFreshness.IsOutOfDate);
			_clock.Advance(ApiFreshness.GapForEvents);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),null);
			call=Begin(apiFreshness);
			apiFreshness.SaveAnswered(apiFreshness.BeginSave(false),null);
			Assert.AreEqual(ApiFreshnessOutcome.TooOld,Take(apiFreshness,call,InA(98)),"It has the first save and perhaps not the second.");
			Take(apiFreshness,Begin(apiFreshness),InA(98));
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void LostEventsAndMidnight_AskAgain_WithTheVersion() {
			foreach(ApiFreshnessReason apiFreshnessReason in new[] { ApiFreshnessReason.EventsLost,ApiFreshnessReason.ChangedWithoutEvent }) {
				ApiFreshness apiFreshness=Showing(97);
				apiFreshness.RequireAnew(apiFreshnessReason);
				ApiFreshnessCall call=Begin(apiFreshness);
				Assert.IsTrue(call.IsVersionAllowed);
				Assert.AreEqual(ApiFreshnessOutcome.Unchanged,apiFreshness.TakeUnchanged(call,InA(97)));
				Assert.IsNull(apiFreshness.GetWait());
			}
		}

		[TestMethod]
		public void Typing_IsNeverDrawnOver_AndTheScreenIsAskedForAfterwards() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall call=Begin(apiFreshness);
			apiFreshness.IsEditing=true;
			Assert.IsTrue(apiFreshness.IsChangedElsewhere);
			Assert.AreEqual(ApiFreshnessOutcome.HeldBack,Take(apiFreshness,call,InA(98)));
			Assert.IsEmpty(_listDrawn);
			Assert.IsNull(apiFreshness.GetWait());
			_clock.Advance(ApiFreshness.GapForEvents);
			apiFreshness.IsEditing=false;
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(98)));
		}

		[TestMethod]
		public void Typing_AnOwnSaveIsNotAChangeElsewhere() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.IsEditing=true;
			ApiFreshnessCall callSave=apiFreshness.BeginSave(false);
			apiFreshness.NoteEvent(InA(98));
			Assert.IsFalse(apiFreshness.IsChangedElsewhere,"The save's own event.");
			apiFreshness.SaveAnswered(callSave,InA(98));
			Assert.IsFalse(apiFreshness.IsChangedElsewhere);
			apiFreshness.NoteEvent(InA(99));
			Assert.IsTrue(apiFreshness.IsChangedElsewhere);
		}

		[TestMethod]
		public void SaveWithoutAnAnswer_AsksForTheScreen_ARefusedOneDoesNot() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.SaveFailed(apiFreshness.BeginSave(true),isOutcomeUnknown:false);
			Assert.IsNull(apiFreshness.GetWait());
			apiFreshness.SaveFailed(apiFreshness.BeginSave(true),isOutcomeUnknown:true);
			Assert.AreEqual(TimeSpan.Zero,apiFreshness.GetWait());
		}

		[TestMethod]
		public void DrawingThatThrows_IsAskedForAsAWhole_AfterAWait() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			Assert.ThrowsExactly<NotSupportedException>(() => apiFreshness.Take(Begin(apiFreshness),InA(98),() => throw new NotSupportedException()));
			Assert.AreEqual(InA(97),apiFreshness.Shows);
			Assert.AreEqual(TimeSpan.FromSeconds(1),apiFreshness.GetWait());
			_clock.Advance(TimeSpan.FromSeconds(1));
			ApiFreshnessCall call=Begin(apiFreshness);
			Assert.IsFalse(call.IsVersionAllowed);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,call,InA(98)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		///<summary>A drawing that shows a message lets the window's thread take the next answer in the middle of it.</summary>
		[TestMethod]
		public void AnswerInTheMiddleOfADrawing_IsAskedForAgain() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall callSave=apiFreshness.BeginSave(true);
			_clock.Advance(ApiFreshness.HoldForSave);
			ApiFreshnessOutcome apiFreshnessOutcome=apiFreshness.Take(Begin(apiFreshness),InA(98),() => {
				Assert.AreEqual(ApiFreshnessOutcome.TooOld,TakeSave(apiFreshness,callSave,InA(99)));
				Assert.IsNull(apiFreshness.TryBeginRead());
			});
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,apiFreshnessOutcome);
			Assert.AreEqual(InA(98),apiFreshness.Shows);
			Assert.AreEqual(ApiFreshnessOutcome.Drawn,Take(apiFreshness,Begin(apiFreshness),InA(99)));
			Assert.IsNull(apiFreshness.GetWait());
		}

		[TestMethod]
		public void ClosedScreen_DrawsAndAsksNothing() {
			ApiFreshness apiFreshness=Showing(97);
			apiFreshness.NoteEvent(InA(98));
			ApiFreshnessCall call=Begin(apiFreshness);
			ApiFreshnessCall callSave=apiFreshness.BeginSave(true);
			apiFreshness.Close();
			Assert.AreEqual(ApiFreshnessOutcome.Closed,Take(apiFreshness,call,InA(98)));
			Assert.AreEqual(ApiFreshnessOutcome.Closed,TakeSave(apiFreshness,callSave,InA(99)));
			Assert.IsFalse(apiFreshness.NoteEvent(InA(100)));
			Assert.IsNull(apiFreshness.GetWait());
			Assert.IsEmpty(_listDrawn);
		}

		[TestMethod]
		public void ACallEndsOnce() {
			ApiFreshness apiFreshness=Showing(97);
			ApiFreshnessCall callSave=apiFreshness.BeginSave(false);
			apiFreshness.SaveAnswered(callSave,InA(98));
			Assert.ThrowsExactly<InvalidOperationException>(() => apiFreshness.SaveFailed(callSave,true));
			ApiFreshnessCall call=Begin(apiFreshness);
			apiFreshness.ReadFailed(call);
			Assert.ThrowsExactly<InvalidOperationException>(() => Take(apiFreshness,call,InA(98)));
			Assert.IsEmpty(_listDrawn);
		}

		[TestMethod]
		public void WhatTheApiNeverSends_IsRefused() {
			Assert.ThrowsExactly<ArgumentException>(() => new ApiAsOf("",1));
			Assert.ThrowsExactly<ArgumentException>(() => new ApiAsOf(new string('x',ApiAsOf.MaxSeriesChars+1),1));
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new ApiAsOf(A,-1));
		}
	}
}
