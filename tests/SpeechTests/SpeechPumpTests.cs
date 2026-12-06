// The speech layer's pump with the fake engine (SCRIBE-0, docs/specs/scribing.md section 8.1): segments as they come, cancel, an error mid-way,
// leaving early, and a caller on a single-threaded (UI-like) thread that stays responsive while the engine blocks its own thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Speech;

namespace SpeechTests {
	[TestClass]
	public class SpeechPumpTests {
		private static readonly float[] _arraySamples=new float[16000];

		[TestMethod]
		public async Task Segments_ComeInOrder_EachAsSoonAsTheEngineHasIt() {
			FakeSpeechEngine fakeSpeechEngine=new FakeSpeechEngine(new[] { "Tooth 14", " MOD", " composite." },TimeSpan.FromMilliseconds(300));
			List<string> listTexts=new List<string>();
			List<int> listProducedWhenReceived=new List<int>();
			await foreach(SpeechSegment speechSegment in fakeSpeechEngine.TranscribeAsync(_arraySamples,new SpeechOptions())) {
				listTexts.Add(speechSegment.Text);
				listProducedWhenReceived.Add(fakeSpeechEngine.SegmentsProduced);
			}
			CollectionAssert.AreEqual(new[] { "Tooth 14"," MOD"," composite." },listTexts);
			//The first segment arrived before the engine had made the last one: it was handed over, not collected.
			Assert.IsTrue(listProducedWhenReceived[0]<3,"Received the first segment when "+listProducedWhenReceived[0]+" were made.");
		}

		[TestMethod]
		public async Task Cancel_StopsTheEngine_AndEndsWithOperationCanceled() {
			FakeSpeechEngine fakeSpeechEngine=new FakeSpeechEngine(new[] { "one","two","three","four" },TimeSpan.FromMilliseconds(400));
			List<string> listTexts=new List<string>();
			using(CancellationTokenSource cancellationTokenSource=new CancellationTokenSource()) {
				try {
					await foreach(SpeechSegment speechSegment in fakeSpeechEngine.TranscribeAsync(_arraySamples,new SpeechOptions(),cancellationTokenSource.Token)) {
						listTexts.Add(speechSegment.Text);
						cancellationTokenSource.Cancel();
					}
					Assert.Fail("No cancellation.");
				}
				catch(OperationCanceledException) {
				}
			}
			CollectionAssert.AreEqual(new[] { "one" },listTexts);
			Assert.IsTrue(fakeSpeechEngine.WasCancelled,"The engine saw the cancellation.");
			Assert.IsTrue(fakeSpeechEngine.SegmentsProduced<4,"The engine stopped early.");
		}

		[TestMethod]
		public async Task Error_MidWay_ComesAfterTheEarlierSegments() {
			FakeSpeechEngine fakeSpeechEngine=new FakeSpeechEngine(new[] { "one","two","three" },TimeSpan.FromMilliseconds(20),indexError:2);
			List<string> listTexts=new List<string>();
			SpeechEngineException? speechEngineException=null;
			try {
				await foreach(SpeechSegment speechSegment in fakeSpeechEngine.TranscribeAsync(_arraySamples,new SpeechOptions())) {
					listTexts.Add(speechSegment.Text);
				}
			}
			catch(SpeechEngineException ex) {
				speechEngineException=ex;
			}
			Assert.IsNotNull(speechEngineException);
			StringAssert.Contains(speechEngineException!.Message,"segment 2");
			CollectionAssert.AreEqual(new[] { "one","two" },listTexts);
		}

		[TestMethod]
		public async Task LeavingEarly_CancelsTheEngine_AndWaitsForIt() {
			FakeSpeechEngine fakeSpeechEngine=new FakeSpeechEngine(new[] { "one","two","three" },TimeSpan.FromMilliseconds(300));
			await foreach(SpeechSegment speechSegment in fakeSpeechEngine.TranscribeAsync(_arraySamples,new SpeechOptions())) {
				break;
			}
			//The pump waited for the engine to stop before the loop ended.
			Assert.IsTrue(fakeSpeechEngine.WasCancelled);
			int produced=fakeSpeechEngine.SegmentsProduced;
			await Task.Delay(700);
			Assert.AreEqual(produced,fakeSpeechEngine.SegmentsProduced,"Nothing runs after the loop has ended.");
		}

		[TestMethod]
		public async Task Factory_LoadsOffTheCallersThread() {
			int threadIdLoad=0;
			FakeSpeechEngineFactory fakeSpeechEngineFactory=new FakeSpeechEngineFactory((path,device) => {
				threadIdLoad=Environment.CurrentManagedThreadId;
				Thread.Sleep(200);
				return new FakeSpeechEngine(new[] { "x" },TimeSpan.Zero);
			});
			using(ISpeechEngine speechEngine=await fakeSpeechEngineFactory.LoadAsync("model.bin",SpeechDevice.GpuThenCpu)) {
				Assert.AreNotEqual(0,threadIdLoad);
				Assert.AreEqual(SpeechBackend.Cpu,speechEngine.Backend);
			}
		}

		///<summary>A caller on one thread with its own synchronization context, as a window's UI thread: while the engine blocks its own thread for
		///1.5 seconds per segment, work posted to the caller's thread every 50 ms keeps running there (no gap near the engine's 1.5 seconds), and the
		///segments come back on the caller's thread.</summary>
		[TestMethod]
		public void CallerThread_IsNeverBlocked_WhileTheEngineBlocksItsOwn() {
			FakeSpeechEngine fakeSpeechEngine=new FakeSpeechEngine(new[] { "one","two" },TimeSpan.FromMilliseconds(1500));
			List<long> listTickMs=new List<long>();
			List<string> listTexts=new List<string>();
			int threadIdCaller=0;
			bool isSegmentOnCallerThread=true;
			bool isDone=false;
			Stopwatch stopwatch=Stopwatch.StartNew();
			SingleThreadContext.Run(async singleThreadContext => {
				threadIdCaller=Environment.CurrentManagedThreadId;
				//A thread of its own posts a tick to the caller's thread every 50 ms; a tick only runs while that thread is free.
				using(ManualResetEventSlim manualResetEventSlimStop=new ManualResetEventSlim()) {
					Thread threadTicker=new Thread(() => {
						while(!manualResetEventSlimStop.Wait(50)) {
							singleThreadContext.Post(_ => {
								if(!isDone) {
									listTickMs.Add(stopwatch.ElapsedMilliseconds);
								}
							},null);
						}
					});
					threadTicker.IsBackground=true;
					threadTicker.Start();
					await foreach(SpeechSegment speechSegment in fakeSpeechEngine.TranscribeAsync(_arraySamples,new SpeechOptions())) {
						listTexts.Add(speechSegment.Text);
						isSegmentOnCallerThread&=Environment.CurrentManagedThreadId==threadIdCaller;
					}
					isDone=true;
					manualResetEventSlimStop.Set();
					threadTicker.Join();
				}
			});
			CollectionAssert.AreEqual(new[] { "one","two" },listTexts);
			Assert.AreNotEqual(threadIdCaller,fakeSpeechEngine.ThreadIdProducer,"The engine ran on another thread.");
			Assert.IsTrue(isSegmentOnCallerThread,"Every segment came back on the caller's thread.");
			//About 60 ticks in 3 seconds. A caller's thread blocked by the engine would run none for 1.5 seconds at a time.
			Assert.IsTrue(listTickMs.Count>=10,"The caller's thread ran "+listTickMs.Count+" ticks while the engine worked.");
			long gapMax=0;
			for(int i=1;i<listTickMs.Count;i++) {
				gapMax=Math.Max(gapMax,listTickMs[i]-listTickMs[i-1]);
			}
			Assert.IsTrue(gapMax<1000,"The longest wait between two ticks on the caller's thread: "+gapMax+" ms.");
		}
	}

	///<summary>A synchronization context with one thread and a queue, as a window's message loop: Run starts the function on that thread and
	///returns when the task it returns has ended and its continuations ran.</summary>
	public class SingleThreadContext:SynchronizationContext {
		private readonly BlockingCollection<(SendOrPostCallback,object?)> _queue=new BlockingCollection<(SendOrPostCallback,object?)>();

		public override void Post(SendOrPostCallback d,object? state) {
			try {
				_queue.Add((d,state));
			}
			catch(InvalidOperationException) {
				//The loop has ended; a late tick is dropped.
			}
		}

		public static void Run(Func<SingleThreadContext,Task> func) {
			SingleThreadContext singleThreadContext=new SingleThreadContext();
			Exception? exception=null;
			Thread thread=new Thread(() => {
				SynchronizationContext.SetSynchronizationContext(singleThreadContext);
				Task task=func(singleThreadContext);
				task.ContinueWith(_ => singleThreadContext._queue.CompleteAdding(),TaskScheduler.Default);
				foreach((SendOrPostCallback callback,object? state) in singleThreadContext._queue.GetConsumingEnumerable()) {
					callback(state);
				}
				if(task.IsFaulted) {
					exception=task.Exception!.GetBaseException();
				}
			});
			thread.Start();
			if(!thread.Join(TimeSpan.FromSeconds(60))) {
				Assert.Fail("The caller's thread did not finish in 60 seconds.");
			}
			if(exception!=null) {
				throw new AssertFailedException("The caller's work failed: "+exception.Message,exception);
			}
		}
	}
}
