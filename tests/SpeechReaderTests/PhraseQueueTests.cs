// The phrase queue (SCRIBE-5; docs/specs/scribe-structured-entry.md, section 1) with a transcriber the test answers for and a clock the test moves: one phrase
// in flight, waiting ones joined, answers in the order spoken, losses said as such, and each way it ends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	using Task=System.Threading.Tasks.Task;//OpenPmsDentalBusiness has a Task of its own

	[TestClass]
	public class PhraseQueueTests {
		private static readonly TimeSpan _wait=TimeSpan.FromSeconds(20);

		///<summary>A transcriber: each phrase sent waits until the test answers it.</summary>
		private class Transcriber:IDisposable {
			public class Sent {
				public SpokenPhrase Phrase;
				public CancellationToken Token;
				public readonly TaskCompletionSource<PhraseAnswer> Answer=new TaskCompletionSource<PhraseAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);

				public Sent(SpokenPhrase spokenPhrase,CancellationToken cancellationToken) {
					Phrase=spokenPhrase;
					Token=cancellationToken;
				}
			}

			public readonly BlockingCollection<Sent> BlockingCollectionSent=new BlockingCollection<Sent>();
			public readonly BlockingCollection<PhraseHeard> BlockingCollectionHeard=new BlockingCollection<PhraseHeard>();
			public readonly BlockingCollection<PhraseQueueEnd> BlockingCollectionEnds=new BlockingCollection<PhraseQueueEnd>();
			public readonly ManualTime ManualTime=new ManualTime();
			public readonly PhraseQueue PhraseQueue;
			private long _samples;

			public Transcriber(Action<PhraseHeard>? actionHeard=null) {
				PhraseQueue=new PhraseQueue(SendAsync,x => { BlockingCollectionHeard.Add(x); actionHeard?.Invoke(x); },x => BlockingCollectionEnds.Add(x),
					timeProvider:ManualTime);
			}

			private Task<PhraseAnswer> SendAsync(SpokenPhrase spokenPhrase,CancellationToken cancellationToken) {
				Sent sent=new Sent(spokenPhrase,cancellationToken);
				BlockingCollectionSent.Add(sent);
				return sent.Answer.Task;
			}

			///<summary>A phrase of so many seconds after the last, marked by its samples' value.</summary>
			public bool Say(short mark,double seconds=1) {
				SpokenPhrase spokenPhrase=new SpokenPhrase(_samples,_samples,Enumerable.Repeat(mark,(int)(seconds*PhraseCutter.SAMPLE_RATE)).ToArray());
				_samples=spokenPhrase.End+8000;
				return PhraseQueue.Add(spokenPhrase);
			}

			public Sent GetSent() {
				Assert.IsTrue(BlockingCollectionSent.TryTake(out Sent? sent,_wait),"Nothing was sent.");
				return sent;
			}

			public PhraseHeard GetHeard() {
				Assert.IsTrue(BlockingCollectionHeard.TryTake(out PhraseHeard? phraseHeard,_wait),"No answer came.");
				return phraseHeard;
			}

			public PhraseQueueEnd GetEnd() {
				Assert.IsTrue(BlockingCollectionEnds.TryTake(out PhraseQueueEnd phraseQueueEnd,_wait),"It did not end.");
				Assert.AreEqual(phraseQueueEnd,PhraseQueue.End);
				Assert.IsFalse(Say(99),"Nothing is taken after the end.");
				Assert.IsFalse(BlockingCollectionHeard.TryTake(out _,50),"An answer after the end");
				Assert.IsFalse(BlockingCollectionEnds.TryTake(out _,50),"Two ends");
				return phraseQueueEnd;
			}

			public void Dispose() {
				PhraseQueue.Dispose();
				BlockingCollectionSent.Dispose();
			}
		}

		private static string Marks(SpokenPhrase spokenPhrase) {
			return string.Join(",",spokenPhrase.Samples.Distinct());
		}

		[TestMethod]
		public void OneInFlightAndTheWaitingJoinedInOrder() {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Transcriber.Sent sentFirst=transcriber.GetSent();
			transcriber.Say(2,1.5);
			transcriber.Say(3,1.5);
			transcriber.Say(4,1.5);
			Assert.IsFalse(transcriber.BlockingCollectionSent.TryTake(out _,100),"A second in flight");
			sentFirst.Answer.SetResult(PhraseAnswer.FromText("one"));
			Transcriber.Sent sentJoined=transcriber.GetSent();
			Assert.AreEqual("2,3",Marks(sentJoined.Phrase),"Up to four seconds");
			Assert.IsFalse(transcriber.BlockingCollectionSent.TryTake(out _,50));
			sentJoined.Answer.SetResult(PhraseAnswer.FromText("two three"));
			Transcriber.Sent sentLast=transcriber.GetSent();
			Assert.AreEqual("4",Marks(sentLast.Phrase));
			transcriber.PhraseQueue.Finish();
			Assert.IsFalse(transcriber.Say(5),"None after Finish");
			sentLast.Answer.SetResult(PhraseAnswer.FromText("four"));
			PhraseHeard[] arrayHeard={ transcriber.GetHeard(),transcriber.GetHeard(),transcriber.GetHeard() };
			CollectionAssert.AreEqual(new[] { "one","two three","four" },arrayHeard.Select(x => x.Text).ToArray());
			CollectionAssert.AreEqual(new[] { false,true,false },arrayHeard.Select(x => x.IsJoined).ToArray());
			Assert.AreEqual(PhraseQueueEnd.Finished,transcriber.GetEnd());
		}

		[TestMethod]
		public void WhatWasSaidBeforeAMoveIsNotJoinedWithWhatComesAfter() {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Transcriber.Sent sent=transcriber.GetSent();
			transcriber.Say(2);
			transcriber.PhraseQueue.Separate();
			transcriber.Say(3);
			transcriber.Say(4);
			sent.Answer.SetResult(PhraseAnswer.FromText(""));
			sent=transcriber.GetSent();
			Assert.AreEqual("2",Marks(sent.Phrase));
			sent.Answer.SetResult(PhraseAnswer.FromText(""));
			Assert.AreEqual("3,4",Marks(transcriber.GetSent().Phrase));
			Assert.IsFalse(transcriber.GetHeard().IsLost,"No words is an answer; the reader takes it for a lost phrase.");
		}

		[TestMethod]
		public void NoAnswerInTimeIsALostPhraseAndTheNextGoesOn() {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Transcriber.Sent sent=transcriber.GetSent();
			transcriber.Say(2);
			transcriber.ManualTime.Advance(TimeSpan.FromSeconds(9));
			Assert.IsFalse(transcriber.BlockingCollectionHeard.TryTake(out _,50));
			Assert.AreEqual(TimeSpan.FromSeconds(9),transcriber.PhraseQueue.Behind);
			Assert.IsTrue(transcriber.PhraseQueue.IsSlow);
			//The timer is set after the phrase is sent, so the clock is moved until it has run out.
			PhraseHeard? phraseHeard=null;
			SpinWait.SpinUntil(() => {
				transcriber.ManualTime.Advance(TimeSpan.FromSeconds(2));
				return transcriber.BlockingCollectionHeard.TryTake(out phraseHeard,20);
			},_wait);
			Assert.IsTrue(phraseHeard!.IsLost);
			Assert.IsTrue(sent.Token.IsCancellationRequested,"It is not worked on any more.");
			sent.Answer.TrySetResult(PhraseAnswer.FromText("late"));
			Transcriber.Sent sentSecond=transcriber.GetSent();
			Assert.AreEqual("2",Marks(sentSecond.Phrase));
			sentSecond.Answer.SetResult(PhraseAnswer.FromText("two"));
			Assert.AreEqual("two",transcriber.GetHeard().Text,"The late answer is never given.");
			SpinWait.SpinUntil(() => transcriber.PhraseQueue.Behind==TimeSpan.Zero,_wait);
			Assert.AreEqual(TimeSpan.Zero,transcriber.PhraseQueue.Behind);
		}

		[TestMethod]
		public void ThreeLostInARowEndIt() {
			using Transcriber transcriber=new Transcriber();
			string?[] arrayCodes={ "phrase_timeout","transcriber_busy",null,"phrase_unreadable","","phrase_timeout" };
			for(int i=0;i<arrayCodes.Length;i++) {
				Assert.IsTrue(transcriber.Say((short)i));
				Transcriber.Sent sent=transcriber.GetSent();
				if(i==2) {
					sent.Answer.SetResult(PhraseAnswer.FromText("heard"));//the count starts again
				}
				else if(i==4) {
					sent.Answer.SetException(new InvalidOperationException("The network is gone."));
				}
				else {
					sent.Answer.SetResult(PhraseAnswer.FromErrorCode(arrayCodes[i]));
				}
				Assert.AreEqual(i!=2,transcriber.GetHeard().IsLost);
			}
			Assert.AreEqual(PhraseQueueEnd.NotCaught,transcriber.GetEnd());
		}

		[TestMethod]
		[DataRow("transcriber_offline",PhraseQueueEnd.Offline)]
		[DataRow("transcriber_paused",PhraseQueueEnd.Paused)]
		public void OffOrPausedEndsItAtOnce(string code,PhraseQueueEnd phraseQueueEnd) {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Transcriber.Sent sent=transcriber.GetSent();
			transcriber.Say(2);
			sent.Answer.SetResult(PhraseAnswer.FromErrorCode(code));
			Assert.IsTrue(transcriber.GetHeard().IsLost,"The reader is told, so that a mode started again does not trust the position.");
			Assert.AreEqual(phraseQueueEnd,transcriber.GetEnd());
			Assert.IsFalse(transcriber.BlockingCollectionSent.TryTake(out _,50),"Nothing more is sent.");
		}

		[TestMethod]
		public void StopDropsWhatIsNotAnswered() {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Transcriber.Sent sent=transcriber.GetSent();
			transcriber.Say(2);
			transcriber.PhraseQueue.Stop();
			Assert.IsTrue(SpinWait.SpinUntil(() => sent.Token.IsCancellationRequested,_wait));
			sent.Answer.TrySetResult(PhraseAnswer.FromText("too late"));
			Assert.AreEqual(PhraseQueueEnd.Stopped,transcriber.GetEnd());
			Assert.AreEqual(TimeSpan.Zero,transcriber.PhraseQueue.Behind);
		}

		[TestMethod]
		public void AnAnswerThatCannotBeHandledEndsIt() {
			using Transcriber transcriber=new Transcriber(x => throw new InvalidOperationException("The window failed."));
			transcriber.Say(1);
			transcriber.Say(2,3.5);
			transcriber.GetSent().Answer.SetResult(PhraseAnswer.FromText("one"));
			Assert.AreEqual("one",transcriber.GetHeard().Text);
			Assert.AreEqual(PhraseQueueEnd.Failed,transcriber.GetEnd());
			Assert.IsNotNull(transcriber.PhraseQueue.Exception);
		}

		[TestMethod]
		public void FinishWithNothingWaiting() {
			using Transcriber transcriber=new Transcriber();
			transcriber.PhraseQueue.Finish();
			Assert.AreEqual(PhraseQueueEnd.Finished,transcriber.GetEnd());
		}

		[TestMethod]
		public void PhrasesOutOfOrderAreAMistakeOfTheCaller() {
			using Transcriber transcriber=new Transcriber();
			transcriber.Say(1);
			Assert.ThrowsExactly<ArgumentException>(() => transcriber.PhraseQueue.Add(new SpokenPhrase(0,0,new short[10])));
		}

		///<summary>On the window's context the answers come on its thread, in order, and none after the window stopped the queue.</summary>
		[TestMethod]
		public void AnswersComeOnTheWindowsThread() {
			BlockingCollection<(SendOrPostCallback,object?)> blockingCollectionPosts=new BlockingCollection<(SendOrPostCallback,object?)>();
			SynchronizationContext? synchronizationContextBefore=SynchronizationContext.Current;
			List<string?> listTexts=new List<string?>();
			PhraseQueue phraseQueue;
			SynchronizationContext.SetSynchronizationContext(new QueueContext(blockingCollectionPosts));
			try {
				phraseQueue=new PhraseQueue((x,y) => Task.FromResult(PhraseAnswer.FromText(Marks(x))),x => listTexts.Add(x.Text),x => listTexts.Add(x.ToString()));
			}
			finally {
				SynchronizationContext.SetSynchronizationContext(synchronizationContextBefore);
			}
			for(short i=0;i<3;i++) {
				phraseQueue.Add(new SpokenPhrase(i*64000,i*64000,Enumerable.Repeat(i,64000).ToArray()));
			}
			Assert.IsTrue(SpinWait.SpinUntil(() => blockingCollectionPosts.Count==3,_wait));
			Assert.AreEqual(0,listTexts.Count,"Not on another thread");
			void DoOne() {
				(SendOrPostCallback callback,object? state)=blockingCollectionPosts.Take();
				callback(state);
			}
			DoOne();
			DoOne();
			phraseQueue.Stop();
			DoOne();
			DoOne();
			CollectionAssert.AreEqual(new[] { "0","1","Stopped" },listTexts);
		}

		private class QueueContext:SynchronizationContext {
			private readonly BlockingCollection<(SendOrPostCallback,object?)> _blockingCollectionPosts;

			public QueueContext(BlockingCollection<(SendOrPostCallback,object?)> blockingCollectionPosts) {
				_blockingCollectionPosts=blockingCollectionPosts;
			}

			public override void Post(SendOrPostCallback callback,object? state) {
				_blockingCollectionPosts.Add((callback,state));
			}
		}

		///<summary>All of it together: samples to phrases to text to the chart, with a phrase that is lost on the way.</summary>
		[TestMethod]
		public void FromSamplesToTheChart() {
			Exam exam=new Exam();
			exam.Do("tooth 3 facial");
			string?[] arrayTexts={ "three two three",null,"434","tooth fourteen facial 545" };
			int countSent=0;
			using ManualResetEventSlim manualResetEventSlim=new ManualResetEventSlim();
			using PhraseQueue phraseQueue=new PhraseQueue(
				(x,y) => {
					string? text=arrayTexts[Interlocked.Increment(ref countSent)-1];
					return Task.FromResult(text==null ? PhraseAnswer.FromErrorCode("phrase_timeout") : PhraseAnswer.FromText(text));
				},
				x => exam.Mouth.Apply(exam.Reader.Read(x,exam.Mouth)),x => manualResetEventSlim.Set(),new PhraseQueueOptions { MaxJoined=TimeSpan.Zero });
			PhraseCutter phraseCutter=new PhraseCutter();
			for(int i=0;i<arrayTexts.Length;i++) {
				short[] arraySamples=Enumerable.Range(0,32000).Select(x => (short)(x<16000 ? 8000*Math.Sin(x*0.08) : 0)).ToArray();
				phraseCutter.Add(arraySamples).ForEach(x => phraseQueue.Add(x));
			}
			phraseQueue.Finish();
			Assert.IsTrue(manualResetEventSlim.Wait(_wait));
			Assert.AreEqual(arrayTexts.Length,countSent);
			Assert.AreEqual("3F 3-2-3; 14F 5-4-5",exam.Mouth.Describe());
		}
	}
}
