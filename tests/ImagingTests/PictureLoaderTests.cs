// SPEED step 3 (docs/specs/speed.md, section 4): PictureLoader without a window: how many at once, a broken picture, a new choice, disposal. No database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class PictureLoaderTests {
		///<summary>A window's thread: what is posted runs when the test lets it.</summary>
		private sealed class WindowThread:SynchronizationContext {
			private readonly ConcurrentQueue<Action> _queueActions=new ConcurrentQueue<Action>();
			public int CountWaiting => _queueActions.Count;

			public override void Post(SendOrPostCallback d,object? state) {
				_queueActions.Enqueue(() => d(state));
			}

			public override void Send(SendOrPostCallback d,object? state) {
				throw new InvalidOperationException("A background thread may not wait for the window.");
			}

			public void RunUntil(Func<bool> funcIsReached) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				while(!funcIsReached()) {
					Assert.IsTrue(stopwatch.Elapsed.TotalSeconds<30,"Not reached.");
					if(_queueActions.TryDequeue(out Action? action)) {
						action();
					}
					else {
						Thread.Sleep(1);
					}
				}
			}

			public void WaitForWaiting(int count) {
				Assert.IsTrue(SpinWait.SpinUntil(() => _queueActions.Count>=count,30000));
			}
		}

		private sealed class Picture:IDisposable {
			public string Name="";
			public int CountDisposed;

			public void Dispose() {
				Interlocked.Increment(ref CountDisposed);
			}
		}

		[TestMethod]
		public void SeveralAtOnce_NeverMoreThanFour_EachHandedOverOnce_ThenDone() {
			WindowThread windowThread=new WindowThread();
			using PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			int countNow=0;
			int countMost=0;
			int threadTest=Thread.CurrentThread.ManagedThreadId;
			List<Func<CancellationToken,Picture>> listLoads=Enumerable.Range(0,20).Select(i => (Func<CancellationToken,Picture>)(x => {
				Assert.AreNotEqual(threadTest,Thread.CurrentThread.ManagedThreadId);
				int count=Interlocked.Increment(ref countNow);
				int countSeen;
				while(count>(countSeen=Volatile.Read(ref countMost)) && Interlocked.CompareExchange(ref countMost,count,countSeen)!=countSeen) { }
				Thread.Sleep(20);
				Interlocked.Decrement(ref countNow);
				return new Picture { Name="picture "+i };
			})).ToList();
			Dictionary<int,Picture> dictPictures=new Dictionary<int,Picture>();
			bool isDone=false;
			pictureLoader.Start(listLoads,(i,picture,ex) => {
				Assert.IsNull(ex);
				Assert.IsFalse(isDone);
				Assert.AreEqual(threadTest,Thread.CurrentThread.ManagedThreadId,"on the window's thread");
				dictPictures.Add(i,picture);
			},() => isDone=true);
			Assert.IsTrue(pictureLoader.IsLoading);
			Assert.AreEqual(0,dictPictures.Count,"Start does not wait.");
			windowThread.RunUntil(() => isDone);
			Assert.IsFalse(pictureLoader.IsLoading);
			Assert.IsTrue(countMost<=4 && countMost<=PictureLoader<Picture>.CountAtOnceMax,"At once: "+countMost);
			if(Environment.ProcessorCount>1) {
				Assert.IsTrue(countMost>1,"One after the other.");
			}
			CollectionAssert.AreEqual(Enumerable.Range(0,20).Select(x => "picture "+x).ToList(),dictPictures.OrderBy(x => x.Key).Select(x => x.Value.Name).ToList());
			Assert.IsTrue(dictPictures.Values.All(x => x.CountDisposed==0),"They belong to the window now.");
		}

		[TestMethod]
		public void ABrokenPicture_StopsNoOther() {
			WindowThread windowThread=new WindowThread();
			using PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			List<string> listResults=new List<string>();
			bool isDone=false;
			pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => throw new OutOfMemoryException(),x => new Picture { Name="good" },x => null! },
				(i,picture,ex) => listResults.Add(i+(ex==null ? picture?.Name??"none" : ex.GetType().Name)),() => isDone=true);
			windowThread.RunUntil(() => isDone);
			CollectionAssert.AreEquivalent(new[] { "0OutOfMemoryException","1good","2none" },listResults);
		}

		///<summary>The patient is changed when some pictures are loaded and wait for the window's thread, one is loading and the others have not begun.</summary>
		[TestMethod]
		public void ANewChoice_ShowsNothingOfTheLastOne_AndDisposesIt() {
			WindowThread windowThread=new WindowThread();
			using PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			ConcurrentBag<Picture> bagOld=new ConcurrentBag<Picture>();
			using ManualResetEventSlim manualResetEvent=new ManualResetEventSlim();
			int countBegun=0;
			List<Func<CancellationToken,Picture>> listOld=Enumerable.Range(0,30).Select(i => (Func<CancellationToken,Picture>)(x => {
				if(Interlocked.Increment(ref countBegun)>2) {
					manualResetEvent.Wait();
				}
				Picture picture=new Picture { Name="old "+i };
				bagOld.Add(picture);
				return picture;
			})).ToList();
			pictureLoader.Start(listOld,(i,picture,ex) => Assert.Fail("A picture of the last patient."),() => Assert.Fail("Done, of the last patient."));
			windowThread.WaitForWaiting(Math.Min(2,PictureLoader<Picture>.CountAtOnceMax));
			List<string> listNames=new List<string>();
			bool isDone=false;
			pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => new Picture { Name="new" } },(i,picture,ex) => listNames.Add(picture.Name),() => isDone=true);
			manualResetEvent.Set();
			windowThread.RunUntil(() => isDone);
			CollectionAssert.AreEqual(new[] { "new" },listNames);
			windowThread.RunUntil(() => windowThread.CountWaiting==0 && bagOld.All(x => x.CountDisposed==1));
			Assert.IsTrue(countBegun<30,"What had not begun is not loaded at all.");
		}

		[TestMethod]
		public void Disposed_NothingIsHandedOver_AndNothingIsLeft() {
			WindowThread windowThread=new WindowThread();
			PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			ConcurrentBag<Picture> bagPictures=new ConcurrentBag<Picture>();
			pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => {
				Picture picture=new Picture();
				bagPictures.Add(picture);
				return picture;
			} },(i,picture,ex) => Assert.Fail(),() => Assert.Fail());
			windowThread.WaitForWaiting(1);
			pictureLoader.Dispose();
			Assert.IsFalse(pictureLoader.IsLoading);
			windowThread.RunUntil(() => bagPictures.Single().CountDisposed==1);
		}

		[TestMethod]
		public void NothingToLoad_DoneAtOnce_AndTheLastChoiceIsGivenUp() {
			WindowThread windowThread=new WindowThread();
			using PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => new Picture() },(i,picture,ex) => Assert.Fail(),() => Assert.Fail());
			windowThread.WaitForWaiting(1);//loaded, not handed over yet
			bool isDone=false;
			pictureLoader.Start(new List<Func<CancellationToken,Picture>>(),(i,picture,ex) => Assert.Fail(),() => isDone=true);
			Assert.IsTrue(isDone);
			windowThread.RunUntil(() => windowThread.CountWaiting==0);
		}

		///<summary>The window chooses something else while it takes a picture.</summary>
		[TestMethod]
		public void ANewChoiceWhileTakingThePicture_TheOldOneIsNotDone() {
			WindowThread windowThread=new WindowThread();
			using PictureLoader<Picture> pictureLoader=new PictureLoader<Picture>(windowThread);
			bool isDone=false;
			pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => new Picture() },(i,picture,ex) => {
				pictureLoader.Start(new List<Func<CancellationToken,Picture>> { x => new Picture() },(i2,picture2,ex2) => { },() => isDone=true);
			},() => Assert.Fail("Done, of the old choice."));
			windowThread.RunUntil(() => isDone);
		}
	}
}
