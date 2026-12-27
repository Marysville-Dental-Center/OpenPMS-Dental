// RD-0, G11 (docs/specs/api-reads.md, section 5.3): ScreenLoader without a window: another patient while the first is loading, an error, a closed window, Save, a reload, a search by letters. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class ScreenLoaderTests {
		private const int MS_MAX=30000;

		///<summary>A window's thread: what is posted runs when the test lets it.</summary>
		private sealed class WindowThread:SynchronizationContext {
			private readonly ConcurrentQueue<Action> _queueActions=new ConcurrentQueue<Action>();
			public int CountPosted;
			public bool IsEnded;

			public override void Post(SendOrPostCallback d,object? state) {
				if(IsEnded) {
					throw new System.ComponentModel.InvalidAsynchronousStateException();
				}
				_queueActions.Enqueue(() => d(state));
				Interlocked.Increment(ref CountPosted);
			}

			public override void Send(SendOrPostCallback d,object? state) {
				throw new InvalidOperationException("A background thread may not wait for the window.");
			}

			public void RunUntil(Func<bool> funcIsReached) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(!funcIsReached()) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<MS_MAX,"Not reached.");
					if(!RunNext()) {
						Thread.Sleep(1);
					}
				}
			}

			public bool RunNext() {
				if(!_queueActions.TryDequeue(out Action? action)) {
					return false;
				}
				action();
				return true;
			}

			///<summary>Until so many answers in all came to the window's thread, taken or not.</summary>
			public void WaitForPosted(int count) {
				Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref CountPosted)>=count,MS_MAX),"No answer came.");
			}
		}

		private sealed class Answer:IDisposable {
			public string Patient="";
			public int CountDisposed;

			public void Dispose() {
				Interlocked.Increment(ref CountDisposed);
			}
		}

		///<summary>An answer that comes when the test lets it. A given-up call fails, as the transport's does.</summary>
		private sealed class Call {
			private readonly TaskCompletionSource<Answer> _taskCompletionSource=new TaskCompletionSource<Answer>(TaskCreationOptions.RunContinuationsAsynchronously);
			public readonly ManualResetEventSlim Begun=new ManualResetEventSlim();
			public CancellationToken Token;
			///<summary>Goes on although it was given up, as a call does whose answer has just come.</summary>
			public bool IsDeaf;

			public async Task<Answer> Load(CancellationToken cancellationToken) {
				Token=cancellationToken;
				Begun.Set();
				return await (IsDeaf ? _taskCompletionSource.Task : _taskCompletionSource.Task.WaitAsync(cancellationToken)).ConfigureAwait(false);
			}

			public void WaitForBegun() {
				Assert.IsTrue(Begun.Wait(MS_MAX),"The call did not begin.");
			}

			public Answer Reply(string patient) {
				Answer answer=new Answer { Patient=patient };
				_taskCompletionSource.SetResult(answer);
				return answer;
			}

			public void Fail(Exception exception) {
				_taskCompletionSource.SetException(exception);
			}
		}

		///<summary>What a window makes of it: the patient it shows, its Save button, what it told the user.</summary>
		private sealed class Screen:IDisposable {
			public readonly WindowThread Thread_=new WindowThread();
			public readonly ScreenLoader<Answer> Loader;
			public readonly List<ScreenLoadState> ListStates=new List<ScreenLoadState>();
			public readonly List<string> ListErrors=new List<string>();
			public string PatientShown="";
			public bool IsSaveEnabled;

			public Screen(bool isOneAtATime=false) {
				Loader=new ScreenLoader<Answer>(Thread_,state => {
					ListStates.Add(state);
					IsSaveEnabled=state==ScreenLoadState.Shown;
				},isOneAtATime);
			}

			public void Start(Call call) {
				Loader.Start(call.Load,Show,Tell);
			}

			public void Reload(Call call) {
				Loader.Reload(call.Load,Show,Tell);
			}

			private void Show(Answer answer) {
				Assert.IsFalse(Loader.State==ScreenLoadState.Loading && IsSaveEnabled,"Save is on before the answer is there.");
				PatientShown=answer.Patient;
			}

			private void Tell(Exception exception) {
				ListErrors.Add(exception.GetType().Name);
			}

			public void Dispose() {
				Loader.Dispose();
			}
		}

		[TestMethod]
		public void TheAnswer_IsShownOnTheWindowsThread_AndSaveIsOffUntilThen() {
			using Screen screen=new Screen();
			int threadTest=Thread.CurrentThread.ManagedThreadId;
			int threadLoad=0;
			int threadShow=0;
			Call call=new Call();
			Assert.AreEqual(ScreenLoadState.Empty,screen.Loader.State);
			screen.Loader.Start(token => {
				threadLoad=Thread.CurrentThread.ManagedThreadId;
				return call.Load(token);
			},answer => {
				threadShow=Thread.CurrentThread.ManagedThreadId;
				Assert.IsFalse(screen.IsSaveEnabled,"Save waits until the answer is drawn.");
				screen.PatientShown=answer.Patient;
			},ex => Assert.Fail());
			Assert.IsTrue(screen.Loader.IsLoading);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading },screen.ListStates,"said before Start returns");
			call.WaitForBegun();
			Assert.IsFalse(screen.IsSaveEnabled);
			Answer answerSent=call.Reply("Able");
			screen.Thread_.RunUntil(() => screen.Loader.IsShown);
			Assert.AreEqual("Able",screen.PatientShown);
			Assert.IsTrue(screen.IsSaveEnabled);
			Assert.IsFalse(screen.Loader.IsLoading);
			Assert.AreNotEqual(threadTest,threadLoad);
			Assert.AreEqual(threadTest,threadShow);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },screen.ListStates);
			Assert.AreEqual(0,answerSent.CountDisposed,"It belongs to the window now.");
		}

		///<summary>What a call does before its first await, and what it does when it is given up, may take long: the window goes on.</summary>
		[TestMethod]
		public void TheWindowNeverWaits_NotForTheBeginningOfACall_NorForGivingItUp() {
			using Screen screen=new Screen();
			using ManualResetEventSlim manualResetEventStarted=new ManualResetEventSlim();
			using ManualResetEventSlim manualResetEventBegun=new ManualResetEventSlim();
			using ManualResetEventSlim manualResetEventCancelled=new ManualResetEventSlim();
			bool isStartFirst=false;
			bool isCancelFirst=false;
			int countCancelsEnded=0;
			screen.Loader.Start(async token => {
				isStartFirst=manualResetEventStarted.Wait(MS_MAX);//would wait for itself if it ran within Start
				using CancellationTokenRegistration cancellationTokenRegistration=token.Register(() => {
					isCancelFirst=manualResetEventCancelled.Wait(MS_MAX);//the same within Cancel
					Interlocked.Increment(ref countCancelsEnded);
				});
				manualResetEventBegun.Set();
				await Task.Delay(Timeout.Infinite,token).ConfigureAwait(false);
				return new Answer();
			},answer => Assert.Fail(),ex => Assert.Fail());
			manualResetEventStarted.Set();
			Assert.IsTrue(manualResetEventBegun.Wait(MS_MAX));
			screen.Loader.Cancel();
			manualResetEventCancelled.Set();
			Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref countCancelsEnded)==1,MS_MAX));
			Assert.IsTrue(isStartFirst,"Start waited for the call.");
			Assert.IsTrue(isCancelFirst,"Cancel waited for the call.");
			Assert.AreEqual(ScreenLoadState.Empty,screen.Loader.State);
			Assert.IsFalse(screen.IsSaveEnabled);
		}

		[TestMethod]
		public void TwoPatientsQuickly_OnlyTheSecondIsShown_WhicheverAnswersFirst() {
			foreach(bool isFirstAnsweredFirst in new[] { true,false }) {
				using Screen screen=new Screen();
				Call callFirst=new Call { IsDeaf=true };
				Call callSecond=new Call();
				screen.Start(callFirst);
				callFirst.WaitForBegun();
				screen.Start(callSecond);
				callSecond.WaitForBegun();
				Assert.IsTrue(callFirst.Token.IsCancellationRequested,"The first is given up.");
				Assert.IsFalse(callSecond.Token.IsCancellationRequested);
				Answer answerFirst;
				if(isFirstAnsweredFirst) {
					answerFirst=callFirst.Reply("Able");
					screen.Thread_.WaitForPosted(1);
					screen.Thread_.RunUntil(() => answerFirst.CountDisposed==1);
					Assert.AreEqual("",screen.PatientShown);
					Assert.IsFalse(screen.IsSaveEnabled,"The first patient's answer does not turn on Save.");
					callSecond.Reply("Baker");
				}
				else {
					callSecond.Reply("Baker");
					screen.Thread_.RunUntil(() => screen.Loader.IsShown);
					answerFirst=callFirst.Reply("Able");
				}
				screen.Thread_.WaitForPosted(2);
				screen.Thread_.RunUntil(() => screen.Loader.IsShown && answerFirst.CountDisposed==1);
				Assert.AreEqual("Baker",screen.PatientShown);
				CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },screen.ListStates);
				Assert.AreEqual(0,screen.ListErrors.Count);
			}
		}

		///<summary>The answer waits for the window's thread, which is busy changing the patient.</summary>
		[TestMethod]
		public void AnotherPatient_AfterTheFirstAnswerCame_ButBeforeItWasTaken() {
			using Screen screen=new Screen();
			Call callFirst=new Call();
			Call callSecond=new Call();
			screen.Start(callFirst);
			Answer answerFirst=callFirst.Reply("Able");
			screen.Thread_.WaitForPosted(1);
			screen.Start(callSecond);
			callSecond.Reply("Baker");
			screen.Thread_.RunUntil(() => screen.Loader.IsShown);
			Assert.AreEqual("Baker",screen.PatientShown);
			Assert.AreEqual(1,answerFirst.CountDisposed);
		}

		[TestMethod]
		public void AnotherPatient_WhileOneIsShown_TurnsSaveOffAtOnce() {
			using Screen screen=new Screen();
			Call callFirst=new Call();
			screen.Start(callFirst);
			callFirst.Reply("Able");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			Call callSecond=new Call();
			screen.Start(callSecond);
			Assert.IsFalse(screen.IsSaveEnabled,"The first patient is still on the screen, and must not be saved as the second.");
			callSecond.Reply("Baker");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			Assert.AreEqual("Baker",screen.PatientShown);
		}

		[TestMethod]
		public void AnError_IsTold_SaveStaysOff_AndTheNextTryWorks() {
			using Screen screen=new Screen();
			Call call=new Call();
			screen.Start(call);
			call.Fail(new TimeoutException());
			screen.Thread_.RunUntil(() => screen.Loader.State==ScreenLoadState.Failed);
			//One that fails before it has a task, and a call that ran out of time by itself, which looks like one given up.
			screen.Loader.Start(token => throw new InvalidOperationException(),answer => Assert.Fail(),ex => screen.ListErrors.Add(ex.GetType().Name));
			Assert.AreEqual(ScreenLoadState.Loading,screen.Loader.State);
			screen.Thread_.RunUntil(() => screen.Loader.State==ScreenLoadState.Failed);
			call=new Call();
			screen.Start(call);
			call.Fail(new OperationCanceledException());
			screen.Thread_.RunUntil(() => screen.Loader.State==ScreenLoadState.Failed);
			CollectionAssert.AreEqual(new[] { nameof(TimeoutException),nameof(InvalidOperationException),nameof(OperationCanceledException) },screen.ListErrors);
			Assert.IsFalse(screen.ListStates.Contains(ScreenLoadState.Shown));
			Assert.IsFalse(screen.IsSaveEnabled);
			call=new Call();
			screen.Start(call);
			call.Reply("Able");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			Assert.AreEqual("Able",screen.PatientShown);
		}

		[TestMethod]
		public void AnAnswerThatCannotBeDrawn_IsNoScreenToSave() {
			using Screen screen=new Screen();
			Call call=new Call();
			screen.Loader.Start(call.Load,answer => throw new FormatException(),ex => Assert.Fail());
			call.Reply("Able");
			screen.Thread_.WaitForPosted(1);
			Assert.Throws<FormatException>(() => screen.Thread_.RunNext());
			Assert.AreEqual(ScreenLoadState.Failed,screen.Loader.State);
			Assert.IsFalse(screen.IsSaveEnabled);
		}

		[TestMethod]
		public void AClosedWindow_IsCalledNoMore_WhereverTheCallWas() {
			//Still under way, and one that failed because it was given up.
			Screen screen=new Screen();
			Call call=new Call();
			screen.Start(call);
			call.WaitForBegun();
			screen.Dispose();
			Assert.IsTrue(call.Token.IsCancellationRequested);
			screen.Thread_.WaitForPosted(1);
			Assert.IsTrue(screen.Thread_.RunNext());
			Assert.IsFalse(screen.Loader.IsLoading);
			//Answered, not taken yet.
			Screen screenAnswered=new Screen();
			call=new Call();
			screenAnswered.Start(call);
			Answer answer=call.Reply("Able");
			screenAnswered.Thread_.WaitForPosted(1);
			screenAnswered.Dispose();
			Assert.IsTrue(screenAnswered.Thread_.RunNext());
			Assert.AreEqual(1,answer.CountDisposed);
			//Shown, then closed; an event for it comes after that.
			Screen screenShown=new Screen();
			call=new Call();
			screenShown.Start(call);
			call.Reply("Able");
			screenShown.Thread_.RunUntil(() => screenShown.IsSaveEnabled);
			screenShown.Dispose();
			screenShown.Reload(new Call());
			screenShown.Start(new Call());
			Assert.IsFalse(screenShown.Loader.IsLoading);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading },screen.ListStates);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading },screenAnswered.ListStates);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },screenShown.ListStates);
			Assert.AreEqual(0,screen.ListErrors.Count+screenAnswered.ListErrors.Count+screenShown.ListErrors.Count);
			Assert.AreEqual("",screen.PatientShown+screenAnswered.PatientShown);
		}

		///<summary>The whole program is closing: nobody takes the answer any more.</summary>
		[TestMethod]
		public void TheWindowsThreadHasEnded_TheAnswerIsDisposed() {
			using Screen screen=new Screen();
			Call call=new Call();
			screen.Start(call);
			call.WaitForBegun();
			screen.Thread_.IsEnded=true;
			Answer answer=call.Reply("Able");
			Assert.IsTrue(SpinWait.SpinUntil(() => Volatile.Read(ref answer.CountDisposed)==1,MS_MAX));
		}

		[TestMethod]
		public void AReload_LeavesTheScreenAndSaveAsTheyAre_AlsoWhenItFails() {
			using Screen screen=new Screen();
			Call call=new Call();
			screen.Reload(call);//nothing there yet: as a Start
			Assert.AreEqual(ScreenLoadState.Loading,screen.Loader.State);
			call.Reply("Able");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			Call callSlow=new Call();
			screen.Reload(callSlow);
			callSlow.WaitForBegun();
			Assert.IsTrue(screen.Loader.IsLoading);
			Assert.IsTrue(screen.IsSaveEnabled);
			Call callLast=new Call();
			screen.Reload(callLast);//two changes quickly after each other
			callLast.Reply("Able, changed");
			screen.Thread_.RunUntil(() => !screen.Loader.IsLoading);
			Assert.IsTrue(callSlow.Token.IsCancellationRequested);
			Assert.AreEqual("Able, changed",screen.PatientShown);
			call=new Call();
			screen.Reload(call);
			call.Fail(new TimeoutException());
			screen.Thread_.RunUntil(() => !screen.Loader.IsLoading);
			CollectionAssert.AreEqual(new[] { nameof(TimeoutException) },screen.ListErrors);
			screen.Reload(new Call());
			screen.Loader.Cancel();
			Assert.IsFalse(screen.Loader.IsLoading);
			Assert.AreEqual("Able, changed",screen.PatientShown);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },screen.ListStates,"Save did not flicker.");
			//A reload under way does not hold up another patient, and its answer is not taken for theirs.
			Call callReload=new Call { IsDeaf=true };
			screen.Reload(callReload);
			callReload.WaitForBegun();
			call=new Call();
			screen.Start(call);
			Assert.IsFalse(screen.IsSaveEnabled);
			Answer answerReload=callReload.Reply("Able, late");
			screen.Thread_.RunUntil(() => answerReload.CountDisposed==1);
			Assert.IsFalse(screen.IsSaveEnabled);
			call.Reply("Baker");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			Assert.AreEqual("Baker",screen.PatientShown);
		}

		///<summary>While it takes an answer the window goes to another patient, gives up or closes: the state is that of what it did.</summary>
		[TestMethod]
		public void WhatTheWindowDoesWhileItTakesAnAnswer_Counts() {
			using Screen screen=new Screen();
			Call call=new Call();
			Call callNext=new Call();
			screen.Loader.Start(call.Load,answer => screen.Start(callNext),ex => Assert.Fail());
			call.Reply("Able");
			screen.Thread_.WaitForPosted(1);
			Assert.IsTrue(screen.Thread_.RunNext());
			Assert.AreEqual(ScreenLoadState.Loading,screen.Loader.State);
			Assert.IsFalse(screen.IsSaveEnabled);
			callNext.Fail(new TimeoutException());
			screen.Thread_.RunUntil(() => screen.Loader.State==ScreenLoadState.Failed);
			//Told why there is no answer, the window tries again.
			call=new Call();
			callNext=new Call();
			screen.Loader.Start(call.Load,answer => Assert.Fail(),ex => screen.Start(callNext));
			call.Fail(new TimeoutException());
			screen.Thread_.WaitForPosted(3);
			Assert.IsTrue(screen.Thread_.RunNext());
			Assert.AreEqual(ScreenLoadState.Loading,screen.Loader.State);
			callNext.Reply("Baker");
			screen.Thread_.RunUntil(() => screen.IsSaveEnabled);
			//Closes itself.
			screen.ListStates.Clear();
			call=new Call();
			screen.Loader.Reload(call.Load,answer => Assert.Fail(),ex => screen.Dispose());
			call.Fail(new TimeoutException());
			screen.Thread_.WaitForPosted(5);
			Assert.IsTrue(screen.Thread_.RunNext());
			Assert.AreEqual(0,screen.ListStates.Count);
		}

		///<summary>A name typed letter by letter: never two calls at once, the letters between are not asked for, the last one is shown.</summary>
		[TestMethod]
		public void ASearchByLetters_AsksOneAtATime_AndOnlyForTheLast() {
			using Screen screen=new Screen(isOneAtATime:true);
			using ManualResetEventSlim manualResetEvent=new ManualResetEventSlim();
			int countNow=0;
			int countMost=0;
			ConcurrentQueue<string> queueAsked=new ConcurrentQueue<string>();
			using ManualResetEventSlim manualResetEventBegun=new ManualResetEventSlim();
			void Type(string letters) {
				screen.Loader.Start(async token => {
					int count=Interlocked.Increment(ref countNow);
					countMost=Math.Max(countMost,count);
					queueAsked.Enqueue(letters);
					manualResetEventBegun.Set();
					await Task.Run(() => manualResetEvent.Wait(MS_MAX)).ConfigureAwait(false);//slow to end, although given up
					Interlocked.Decrement(ref countNow);
					token.ThrowIfCancellationRequested();
					return new Answer { Patient=letters };
				},answer => screen.PatientShown=answer.Patient,ex => Assert.Fail());
			}
			Type("s");
			Assert.IsTrue(manualResetEventBegun.Wait(MS_MAX));
			Type("sm");
			Type("smi");
			Type("smit");
			Assert.AreEqual(1,queueAsked.Count);
			manualResetEvent.Set();
			screen.Thread_.RunUntil(() => screen.Loader.IsShown);
			Assert.AreEqual("smit",screen.PatientShown);
			CollectionAssert.AreEqual(new[] { "s","smit" },queueAsked.ToArray());
			Assert.AreEqual(1,countMost);
			CollectionAssert.AreEqual(new[] { ScreenLoadState.Loading,ScreenLoadState.Shown },screen.ListStates);
		}

		///<summary>A real window with its frame: it answers the mouse while its answer is held back.</summary>
		[TestMethod]
		public void ARealWindow_AnswersWhileItsAnswerIsHeldBack() {
			Exception? exception=null;
			Thread thread=new Thread(() => {
				try {
					using Form form=new Form();
					using Button butSave=new Button { Enabled=false,Text="Save" };
					using Label labelPatient=new Label();
					form.Controls.Add(butSave);
					form.Controls.Add(labelPatient);
					form.CreateControl();
					Assert.AreNotEqual(IntPtr.Zero,form.Handle);
					using WindowsFormsSynchronizationContext windowsFormsSynchronizationContext=new WindowsFormsSynchronizationContext();
					using ScreenLoader<string> screenLoader=new ScreenLoader<string>(windowsFormsSynchronizationContext,state => butSave.Enabled=state==ScreenLoadState.Shown);
					using ManualResetEventSlim manualResetEvent=new ManualResetEventSlim();
					screenLoader.Start(async token => {
						await Task.Run(() => manualResetEvent.Wait(MS_MAX)).ConfigureAwait(false);
						return "Able";
					},patient => labelPatient.Text=patient,ex => Assert.Fail());
					int countAnswered=0;
					for(int i=0;i<20;i++) {//clicks while the answer is held back
						form.BeginInvoke(new Action(() => countAnswered++));
						Application.DoEvents();
					}
					Assert.AreEqual(20,countAnswered);
					Assert.IsFalse(butSave.Enabled);
					Assert.AreEqual("",labelPatient.Text);
					manualResetEvent.Set();
					Stopwatch stopwatch=Stopwatch.StartNew();
					while(!butSave.Enabled && stopwatch.ElapsedMilliseconds<MS_MAX) {
						Application.DoEvents();
						Thread.Sleep(1);
					}
					Assert.IsTrue(butSave.Enabled);
					Assert.AreEqual("Able",labelPatient.Text);
				}
				catch(Exception ex) {
					exception=ex;
				}
			});
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			Assert.IsTrue(thread.Join(2*MS_MAX));
			Assert.IsNull(exception,exception?.ToString());
		}
	}
}
