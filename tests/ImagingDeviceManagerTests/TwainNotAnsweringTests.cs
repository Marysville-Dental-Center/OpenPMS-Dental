// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Helper32;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>A driver that hangs in a call is noticed by a sign of life of the thread that talks to it (DriverThreadWatch), the window is told, and nothing
	///is ended, because the driver may hold an exposure.</summary>
	[TestClass]
	public class TwainNotAnsweringTests {
		///<summary>Long enough that a busy computer is not taken for a driver that hangs.</summary>
		private static readonly TimeSpan _after=TimeSpan.FromMilliseconds(1500);

		private static List<bool?> Answers(IEnumerable<TwainCaptureStatus> listStatus) {
			return listStatus.Where(x => x.IsAnswering!=null).Select(x => x.IsAnswering).ToList();
		}

		///<summary>Stuck as a native driver is: Thread.Sleep takes no messages, while WaitOne on a single-threaded apartment lets the sent ones through.</summary>
		private static void Hang(ManualResetEvent eventRelease) {
			DateTime end=DateTime.UtcNow.AddSeconds(20);
			while(DateTime.UtcNow<end && !eventRelease.WaitOne(0)) {
				Thread.Sleep(3000);
			}
		}

		[TestMethod]
		public void DriverHangsInTheTransfer_Told_NothingEnded_TheImageStillArrives() {
			using(ManualResetEvent eventRelease=new ManualResetEvent(false))
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Options.NotAnsweringAfter=_after;
				harness.Helper.ListExposures.Add(SessionHarness.Exposure(6));
				harness.Helper.ActionOnTransfer=() => Hang(eventRelease);
				harness.OpenOrFail();
				int enableId=harness.Capture.Enable(new TwainEnableRequest { Bits=8 });
				harness.WaitUntil(() => harness.ListStatus.Any(x => x.IsAnswering==false),"the word that the driver does not answer");
				TwainCaptureStatus status=harness.Statuses.Single(x => x.IsAnswering==false);
				Assert.AreEqual(enableId,status.EnableId);
				Assert.AreEqual(TwainCaptureState.Transferring,status.State);
				Assert.AreEqual(TwainCaptureSession.NotAnsweringText,status.Text);
				Assert.AreEqual(0,harness.CountEnded,"Nothing is ended.");
				eventRelease.Set();
				Assert.AreEqual(TwainCaptureEndReason.Completed,harness.WaitForEnded(enableId).Reason);
				Assert.AreEqual(1,harness.Images.Count,"The exposure the driver held.");
				harness.WaitUntil(() => harness.ListStatus.Any(x => x.IsAnswering==true),"the word that it answers again");
				CollectionAssert.AreEqual(new List<bool?> { false,true },Answers(harness.Statuses),"Each is said once.");
			}
		}

		///<summary>"Answers again" puts the window back to what the worker does. So it comes from the worker, and only while it waits: read by the watch, a
		///"waiting for the exposure" from before the image could come after "receiving" or "stopping", and invite an exposure that would be lost.</summary>
		[TestMethod]
		public void AnswersAgain_IsSaidByTheWorker_WithTheStateAsItIs() {
			using(ManualResetEvent eventRelease=new ManualResetEvent(false))
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Options.NotAnsweringAfter=_after;
				harness.Helper.ListExposures.Add(SessionHarness.Exposure(6));
				List<KeyValuePair<int,TwainCaptureStatus>> listRaised=new List<KeyValuePair<int,TwainCaptureStatus>>();
				harness.Capture.StatusChanged+=x => {
					lock(listRaised) {
						listRaised.Add(new KeyValuePair<int,TwainCaptureStatus>(Thread.CurrentThread.ManagedThreadId,x));
					}
				};
				harness.Helper.ActionOnTransfer=() => Hang(eventRelease);
				harness.OpenOrFail();
				int enableId=harness.Capture.Enable(new TwainEnableRequest { Bits=8 });
				harness.WaitUntil(() => harness.ListStatus.Any(x => x.IsAnswering==false),"the word that the driver does not answer");
				eventRelease.Set();
				harness.WaitForEnded(enableId);
				//In this test's own list: the harness hears each status a moment before it.
				Assert.IsTrue(SpinWait.SpinUntil(() => {
					lock(listRaised) {
						return listRaised.Any(x => x.Value.IsAnswering==true);
					}
				},10000),"the word that it answers again\r\n"+harness.LogText);
				lock(listRaised) {
					int idThreadWorker=listRaised.First(x => x.Value.State==TwainCaptureState.Transferring && x.Value.IsAnswering==null).Key;
					KeyValuePair<int,TwainCaptureStatus> again=listRaised.Single(x => x.Value.IsAnswering==true);
					Assert.AreEqual(idThreadWorker,again.Key,"Only the worker knows its state.");
					TwainCaptureStatus before=listRaised.Take(listRaised.IndexOf(again)).Last(x => x.Value.IsAnswering==null).Value;
					Assert.AreEqual(before.State,again.Value.State);
					Assert.AreEqual(before.EnableId,again.Value.EnableId);
				}
			}
		}

		///<summary>A hang while the source waits for the exposure, which ends: the worker says anew that it waits.</summary>
		[TestMethod]
		public void DriverHangsWhileWaiting_TheWorkerSaysItWaitsAgain() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Options.NotAnsweringAfter=_after;
				harness.Helper.End=FakeHelperEnd.Never;
				int countWaiting=0;
				harness.Capture.StatusChanged+=x => {
					if(x.State==TwainCaptureState.WaitingForImage && Interlocked.Increment(ref countWaiting)==1) {
						Thread.Sleep(5000);//on the worker, which takes no messages meanwhile
					}
				};
				harness.OpenOrFail();
				int enableId=harness.Capture.Enable(new TwainEnableRequest { Bits=8 });
				harness.WaitUntil(() => harness.ListStatus.Any(x => x.IsAnswering==true),"the word that it answers again");
				TwainCaptureStatus status=harness.Statuses.Single(x => x.IsAnswering==true);
				Assert.AreEqual(enableId,status.EnableId);
				Assert.AreEqual(TwainCaptureState.WaitingForImage,status.State);
				CollectionAssert.AreEqual(new List<bool?> { false,true },Answers(harness.Statuses),"Each is said once.");
				harness.Capture.Cancel();
				harness.WaitForEnded(enableId);
			}
		}

		///<summary>The 32-bit part: its pipe answers all the while, from another thread, and the program does not end it although the driver is silent longer than
		///any call may take.</summary>
		[TestMethod]
		public void Helper32_DriverHangs_TheProgramIsTold_AndDoesNotEndTheHelper() {
			using(ManualResetEvent eventRelease=new ManualResetEvent(false))
			using(TwainHelperPathTests.HelperRig rig=new TwainHelperPathTests.HelperRig()) {
				rig.Options.NotAnsweringAfter=_after;
				rig.Helper.ListExposures.Add(SessionHarness.Exposure(6));
				rig.Helper.ActionOnTransfer=() => Hang(eventRelease);
				rig.OpenOrFail();
				int enableId=rig.Capture.Enable(new TwainEnableRequest { Bits=8 });
				rig.Recorder.WaitUntil(() => rig.Recorder.ListStatus.Any(x => x.IsAnswering==false),"the word that the driver does not answer");
				int countPolls=rig.Channel.CountCommands(TwainHelperCommands.Poll);
				Thread.Sleep(600);
				Assert.IsTrue(rig.Channel.CountCommands(TwainHelperCommands.Poll)>countPolls,"The pipe answers meanwhile: it shows nothing.");
				Assert.AreEqual(0,rig.Recorder.ListEnded.Count);
				Assert.AreEqual(0,rig.Channel.CountCommands(TwainHelperCommands.Release));
				eventRelease.Set();
				Assert.AreEqual(TwainCaptureEndReason.Completed,rig.Recorder.WaitForEnded(enableId).Reason);
				Assert.AreEqual(1,rig.Recorder.Images.Count);
				rig.Recorder.WaitUntil(() => rig.Recorder.ListStatus.Any(x => x.IsAnswering==true),"the word that it answers again");
			}
		}

		///<summary>Waiting for an exposure can take many minutes, and the source says nothing meanwhile: that is no hang.</summary>
		[TestMethod]
		public void WaitingForAnExposure_IsNoHang() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Options.NotAnsweringAfter=_after;
				harness.Helper.End=FakeHelperEnd.Never;
				harness.OpenOrFail();
				Thread.Sleep(2500);//open, and nothing enabled
				int enableId=harness.Capture.Enable(new TwainEnableRequest { Bits=8 });
				harness.WaitUntil(() => harness.ListStatus.Any(x => x.State==TwainCaptureState.WaitingForImage),"waiting for the exposure");
				Thread.Sleep(2500);
				harness.Capture.Cancel();
				harness.WaitForEnded(enableId);
				Assert.AreEqual(0,Answers(harness.Statuses).Count,harness.LogText);
			}
		}

		///<summary>A source may show its window and wait for the exposure inside the call that enables it, with a message loop of its own.</summary>
		[TestMethod]
		public void AMessageLoopOfTheDriversOwn_IsNoHang() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Options.NotAnsweringAfter=_after;
				harness.Helper.ListExposures.Add(SessionHarness.Exposure(6));
				harness.Helper.ActionOnEnable=() => {
					DateTime end=DateTime.UtcNow.AddMilliseconds(3500);
					while(DateTime.UtcNow<end) {
						System.Windows.Forms.Application.DoEvents();
						Thread.Sleep(10);
					}
				};
				harness.OpenOrFail();
				Assert.AreEqual(TwainCaptureEndReason.Completed,harness.WaitForEnded(harness.Capture.Enable(new TwainEnableRequest { Bits=8 })).Reason);
				Assert.AreEqual(0,Answers(harness.Statuses).Count,harness.LogText);
			}
		}
	}
}
