// SCRIBE-2b: an exam called out live, without a microphone, an API, a window or a database: ObservationSession with the real cutter, queue and reader. What is said is
// given as sound whose loudness says which words they are; the answers can be held, lost or refused. The rule under test: what was said for one patient is never in
// another's list, what was not caught is told, and nothing that was heard disappears. Made-up procedure codes and synthetic phrases only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	internal sealed class ObservationRig:IDisposable {
		private const int AmplitudeFirst=9000;
		private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
		private readonly List<string> _listSaid=new List<string>();
		private readonly ManualResetEventSlim _manualResetEventAnswers=new ManualResetEventSlim(true);
		private int _countUnderWay;
		public ManualTime Time { get; }=new ManualTime();
		public ObservationSession Session { get; }
		public FakeLiveRecorder Recorder { get; private set; }=new FakeLiveRecorder();
		public List<string> ListLog { get; }=new List<string>();
		public List<string> ListPrompts { get; }=new List<string>();
		public SpeechTranscriber? Transcriber { get; set; }=new SpeechTranscriber { State="Ready" };
		public int CountEnded { get; private set; }
		public int CountAsked {
			get {
				lock(ListPrompts) {
					return ListPrompts.Count;
				}
			}
		}

		public ObservationRig() {
			Session=new ObservationSession(new ObservationOptions(() => Recorder=new FakeLiveRecorder(),Transcribe) {
				TimeProvider=Time,ActionLog=ListLog.Add,ActionBackground=x => {
					Interlocked.Increment(ref _countUnderWay);
					ThreadPool.QueueUserWorkItem(y => {
						try {
							x();
						}
						finally {
							Interlocked.Decrement(ref _countUnderWay);
						}
					});
				},
				ActionInvoke=_queueWindow.Enqueue,FuncIdleTime=() => TimeSpan.FromMinutes(5),FuncReadTranscriber=() => Transcriber,
			});
			Session.Ended+=() => CountEnded++;
			Session.SetExam(MakeExam(1));
		}

		public static DictatedExam MakeExam(long patNum) {
			ChartFacts chartFacts=new ChartFacts(null,null,x => false,40);
			return new DictatedExam(new ObservationItems(patNum,new ConditionCodes(PracticeSetup.CreateUsual().Codes,new WorkCodeChoices()),chartFacts),ToothNumberingNomenclature.Universal);
		}

		private PhraseAnswer Transcribe(SpokenPhrase spokenPhrase,string prompt,CancellationToken cancellationToken) {
			lock(ListPrompts) {
				ListPrompts.Add(prompt);
			}
			_manualResetEventAnswers.Wait(cancellationToken);
			//The queue joins phrases that wait into one: their words then come together, as they would from the transcription computer.
			List<int> listIndexes=spokenPhrase.Samples.Select(x => Math.Abs((int)x)-AmplitudeFirst).Where(x => x>=0).Distinct().ToList();
			string text;
			lock(_listSaid) {
				text=string.Join(". ",listIndexes.Select(x => _listSaid[x]));
			}
			return text.StartsWith("(") ? PhraseAnswer.FromErrorCode(text.Trim('(',')')) : PhraseAnswer.FromText(text);
		}

		public void Hold() => _manualResetEventAnswers.Reset();
		public void Answer() => _manualResetEventAnswers.Set();

		public ObservationRig Start() {
			Session.Start("");
			Pump(() => Session.State!=PerioVoiceState.Starting);
			return this;
		}

		///<summary>Spoken, with the quiet that ends the phrase unless it goes on; its answer is not waited for.</summary>
		public void Speak(string text,bool isEnded=true) {
			int amplitude;
			lock(_listSaid) {
				_listSaid.Add(text);
				amplitude=AmplitudeFirst+_listSaid.Count-1;
			}
			for(int i=0;i<15;i++) {
				Recorder.Give(Enumerable.Range(0,PhraseCutter.SAMPLE_RATE/50).Select(x => (short)(x%2==0 ? amplitude : -amplitude)).ToArray());
			}
			for(int i=0;isEnded && i<35;i++) {
				Recorder.Give(new short[PhraseCutter.SAMPLE_RATE/50]);
			}
		}

		public ObservationRig Say(params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				Speak(text);
				Settle();
			}
			return this;
		}

		public void Settle() => Pump(() => !Session.HasUnanswered() && Volatile.Read(ref _countUnderWay)==0);

		public void Pump(Func<bool> funcIsDone) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(true) {
				while(_queueWindow.TryDequeue(out Action? action)) {
					action();
				}
				if(funcIsDone() && _queueWindow.IsEmpty) {
					return;
				}
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(20),"Nothing came in 20 seconds. State "+Session.State);
				Thread.Sleep(1);
			}
		}

		public void Wait(double seconds) {
			Time.Advance(TimeSpan.FromSeconds(seconds));
			Session.Tick();
			Pump(() => true);
		}

		///<summary>"14 Crown; 3 MO Amalgam?": the lines, with a question mark where one is not ticked.</summary>
		public string List => Describe(Session.Exam!);

		public static string Describe(DictatedExam dictatedExam) {
			return string.Join("; ",dictatedExam.ListLines.Where(x => x.IsEntry).Select(x => string.Join(" ",new[] { x.PlaceText,x.SurfacesText,x.KindText }.Where(y => y!=""))+(x.IsTicked ? "" : "?")));
		}

		public void Dispose() {
			Answer();
			Session.Dispose();
			_manualResetEventAnswers.Dispose();
		}
	}

	[TestClass]
	public class ObservationSessionTests {
		[TestMethod]
		public void WhatIsSaid_IsInTheList_InItsOrder() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("missing one and sixteen","crown on fourteen","MO amalgam on three");
			Assert.AreEqual("1 Missing; 16 Missing; 14 Existing; 3 MO Existing",rig.List);
			Assert.IsTrue(rig.Session.IsLastEntered);
			Assert.AreEqual("3 MO Amalgam",ObservationTexts.GetLarge(rig.Session.ItemsLast,ToothNumberingNomenclature.Universal));
			rig.Hold();
			int countAsked=rig.CountAsked;
			rig.Speak("crown on five");
			rig.Pump(() => rig.CountAsked>countAsked);//on its way: the next is not joined to it
			rig.Speak("crown on six");
			rig.Session.Undo();//of the phrase that is still being read, not of the one before it
			rig.Answer();
			rig.Settle();
			Assert.AreEqual("1 Missing; 16 Missing; 14 Existing; 3 MO Existing; 5 Existing",rig.List);
			Assert.IsTrue(rig.Session.IsLastUndone);
		}

		[TestMethod]
		public void AnotherPatient_MidPhrase_NothingComesIntoEitherList() {
			using ObservationRig rig=new ObservationRig();
			DictatedExam examFirst=rig.Session.Exam!;
			rig.Start().Say("crown on fourteen");
			rig.Hold();
			rig.Speak("crown on five");
			rig.Speak("crown on six",isEnded:false);
			Assert.Throws<InvalidOperationException>(() => rig.Session.SetExam(ObservationRig.MakeExam(2)),"Never while it listens");
			Assert.IsTrue(rig.Session.StopNow(),"Words are lost, and it says so.");
			DictatedExam examSecond=ObservationRig.MakeExam(2);
			rig.Session.SetExam(examSecond);
			rig.Start();
			rig.Answer();
			rig.Say("crown on thirty");
			Assert.AreEqual("14 Existing",ObservationRig.Describe(examFirst));
			Assert.AreEqual("30 Existing",ObservationRig.Describe(examSecond));
			Assert.AreEqual(2L,rig.Session.Exam!.PatNum);
		}

		[TestMethod]
		public void WordsThatGoOn_DoNotGoOverToAnotherPatient() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("existing crown on");
			Assert.AreEqual("existing crown on",rig.Session.Exam!.WordsHeld);
			rig.Session.StopNow();
			DictatedExam examSecond=ObservationRig.MakeExam(2);
			rig.Session.SetExam(examSecond);
			rig.Start().Say("fourteen");
			Assert.AreEqual("",ObservationRig.Describe(examSecond),"A tooth alone is no crown.");
		}

		[TestMethod]
		public void ALostPhrase_IsTold_AndMarksWhatFollows() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen","(phrase_timeout)");
			Assert.AreEqual(ObservationTexts.NotCaughtOnce,rig.Session.NoticeText);
			Assert.AreEqual(PerioVoiceState.Listening,rig.Session.State);
			rig.Say("undo");
			string listAfterUndo=rig.List;
			rig.Say("crown on five");
			StringAssert.Contains(rig.List,"5 Existing");
			Assert.IsTrue(listAfterUndo.StartsWith("14 Existing"),"What was lost may have been the undo's: "+listAfterUndo);
		}

		///<summary>What is read across the room is of the last words: a crown said before is not shown as what they gave.</summary>
		[TestMethod]
		public void WordsNotUnderstood_AreNotShownAsTheLineTheyMadeDoubtful() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen","not really sure about that one");
			Assert.AreEqual("14 Existing?",rig.List);
			Assert.AreEqual(0,rig.Session.ItemsLast.Count);
			Assert.IsFalse(rig.Session.IsLastEntered);
			Assert.AreEqual("Not understood.",rig.Session.NoticeText);
			rig.Say("crown on five");
			Assert.AreEqual(1,rig.Session.ItemsLast.Count);
			Assert.AreEqual("",rig.Session.NoticeText);
			rig.Say("no, six");
			Assert.AreEqual("6 Crown",ObservationTexts.GetLarge(rig.Session.ItemsLast,ToothNumberingNomenclature.Universal),"A correction is shown as the line it gave.");
		}

		[TestMethod]
		public void Quiet_ReadsWhatWaited_AndTheEndToo() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen, nineteen");
			string held=rig.Session.Exam!.WordsHeld;
			rig.Wait(3);
			Assert.AreEqual(held,rig.Session.Exam.WordsHeld,"Not yet: the speaker thinks.");
			rig.Wait(2);
			Assert.AreEqual("",rig.Session.Exam.WordsHeld);
			rig.Say("existing crown on");
			Assert.AreEqual("existing crown on",rig.Session.Exam.WordsHeld);
			rig.Session.Stop();
			rig.Pump(() => !rig.Session.IsOn);
			Assert.AreEqual("",rig.Session.Exam.WordsHeld);
			Assert.IsTrue(rig.Session.Exam.ListLines.Any(x => !x.IsEntry && x.WordsText.Contains("existing crown on")),"Given back as said.");
			Assert.AreEqual(1,rig.CountEnded);
		}

		[TestMethod]
		public void Stop_ReadsTheLastWordsFirst_AndTheWordEndsItToo() {
			using ObservationRig rig=new ObservationRig();
			rig.Start();
			rig.Hold();
			rig.Speak("crown on fourteen");
			rig.Session.Stop();
			Assert.AreEqual(PerioVoiceState.Finishing,rig.Session.State);
			rig.Answer();
			rig.Pump(() => !rig.Session.IsOn);
			Assert.AreEqual("14 Existing",rig.List);
			rig.Pump(() => !rig.Recorder.IsRecording);
			rig.Start().Say("crown on five");
			rig.Speak("stop");
			rig.Pump(() => !rig.Session.IsOn);
			Assert.AreEqual("14 Existing; 5 Existing",rig.List,"A second start goes on with the same list.");
			rig.Session.Undo();
			Assert.AreEqual("14 Existing",rig.List,"Undo works on the list after the end.");
		}

		[TestMethod]
		public void TheComputerIsOffOrBusy_ItEnds_AndTheListStays() {
			foreach((string code,string word) in new[] { ("(transcriber_offline)","off"),("(transcriber_paused)","") }) {
				using ObservationRig rig=new ObservationRig();
				rig.Start().Say("crown on fourteen");
				rig.Speak(code);
				rig.Pump(() => !rig.Session.IsOn);
				StringAssert.Contains(rig.Session.EndText,word);
				Assert.AreNotEqual("",rig.Session.EndText);
				Assert.AreEqual("14 Existing",rig.List);
				rig.Pump(() => !rig.Recorder.IsRecording);//closed on a background thread
			}
		}

		[TestMethod]
		public void Pause_HearsNothing_AndItPausesItself() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen");
			rig.Session.Pause();
			rig.Say("crown on five");
			Assert.AreEqual("14 Existing",rig.List);
			rig.Session.Resume();
			rig.Say("crown on six");
			Assert.AreEqual("14 Existing; 6 Existing",rig.List);
			rig.Wait(301);
			Assert.AreEqual(PerioVoiceState.Paused,rig.Session.State);
			Assert.IsTrue(rig.Recorder.IsPaused);
		}

		[TestMethod]
		public void AMicrophonePulledOut_TellsIt() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen");
			rig.Recorder.Lose();
			rig.Pump(() => !rig.Session.IsOn);
			Assert.AreNotEqual("",rig.Session.EndText);
			Assert.AreEqual("14 Existing",rig.List);
		}

		[TestMethod]
		public void NothingOfThePatient_IsInThePromptOrTheLog() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen","the patient grinds at night","(phrase_timeout)");
			rig.Session.Stop();
			rig.Pump(() => !rig.Session.IsOn);
			Assert.AreEqual(1,rig.ListPrompts.Distinct().Count(),"The same words for every phrase");
			Assert.IsFalse(rig.ListLog.Any(x => x.Contains("fourteen") || x.Contains("grinds")),string.Join("\n",rig.ListLog));
			Assert.AreEqual(nameof(ObservationItem),rig.Session.Exam!.Items.ListItems[0].ToString());
		}

		///<summary>Behind a phrase, a button pressed now, words that waited for quiet, and the end: it ends with its reason, and nothing is thrown out of a click or the timer. What
		///made it fail fails again as it ends.</summary>
		[TestMethod]
		[DataRow("phrase")]
		[DataRow("button")]
		[DataRow("quiet")]
		[DataRow("end")]
		public void AListThatFails_EndsIt_AndNothingIsThrown(string when) {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say("crown on fourteen","crown on fifteen");
			if(when=="quiet" || when=="end") {
				rig.Say("existing crown on");
				Assert.AreNotEqual("",rig.Session.Exam!.WordsHeld);
			}
			rig.Session.Exam!.Items.ConditionCodes.PracticeCodes.ListProcedureCodes.Insert(0,null!);
			switch(when) {
				case "phrase":
					rig.Say("crown on five");
					break;
				case "button":
					rig.Session.Undo();
					break;
				case "quiet":
					rig.Wait(5);
					break;
				case "end":
					rig.Session.Stop();
					rig.Pump(() => !rig.Session.IsOn);
					break;
			}
			Assert.IsFalse(rig.Session.IsOn);
			StringAssert.StartsWith(rig.Session.EndText,ObservationTexts.Failed);
			Assert.AreEqual(1,rig.CountEnded);
			Assert.IsTrue(rig.ListLog.Count>0 && rig.ListLog.All(x => x.EndsWith("NullReferenceException",StringComparison.Ordinal)),string.Join("|",rig.ListLog));
		}

		///<summary>A recognizer given noise may answer with the words it was helped with: they are no entry.</summary>
		[TestMethod]
		public void ThePromptHeardBack_GivesNoLine() {
			using ObservationRig rig=new ObservationRig();
			rig.Start().Say(ObservationPrompt.Get(ToothNumberingNomenclature.Universal));
			rig.Wait(5);
			Assert.AreEqual("",rig.List);
			foreach(string sentence in ObservationPrompt.Get(ToothNumberingNomenclature.Universal).Split('.').Where(x => x.Trim()!="")) {
				rig.Say(sentence.Trim()+".");
				rig.Wait(5);
				Assert.IsFalse(rig.Session.Exam!.ListLines.Any(x => x.IsEntry && x.IsTicked),sentence+": "+rig.List);
			}
		}
	}
}
