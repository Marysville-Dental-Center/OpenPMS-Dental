// SCRIBE-8 (docs/port-notes/SCRIBE-8.md, "Another copy of the program"): one recorded visit on a computer, whichever copy of the program records it: the named
// object they share, also when a copy crashes, and what the host of the other copy does: no visit, no dictation, perio or exam by voice, a red bar with no
// buttons on its windows, and none of it once the recording is over. A name of its own for each test. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class VisitComputerTests {
		private static string NewName() {
			return @"Local\OpmsTest"+Guid.NewGuid().ToString("N");
		}

		[TestMethod]
		public void OneAtATime_AndFreeOnceItIsOver() {
			string name=NewName();
			VisitComputer visitComputer=new VisitComputer(name);
			VisitComputer visitComputerOther=new VisitComputer(name);
			Assert.IsFalse(visitComputerOther.IsTaken());
			IDisposable? taken=visitComputer.TryTake();
			Assert.IsNotNull(taken);
			Assert.IsTrue(visitComputerOther.IsTaken());
			Assert.IsTrue(visitComputerOther.IsTaken(),"Looking takes nothing.");
			Assert.IsNull(visitComputerOther.TryTake());
			System.Threading.Tasks.Task.Run(taken.Dispose).Wait();//on whichever thread
			taken.Dispose();
			Assert.IsFalse(visitComputerOther.IsTaken());
			using IDisposable? takenOther=visitComputerOther.TryTake();
			Assert.IsNotNull(takenOther);
			Assert.IsTrue(visitComputer.IsTaken());
		}

		///<summary>Another process that holds it and is ended by force, as a crash ends it.</summary>
		[TestMethod]
		public void Crash_LetsGoOfIt() {
			string name=NewName();
			VisitComputer visitComputer=new VisitComputer(name);
			ProcessStartInfo processStartInfo=new ProcessStartInfo("powershell.exe") { RedirectStandardOutput=true,UseShellExecute=false,CreateNoWindow=true };
			foreach(string argument in new[] { "-NoProfile","-NonInteractive","-Command",
				"$s=New-Object System.Threading.Semaphore 1,1,'"+name+"'; $s.WaitOne(0); Start-Sleep 60" })
			{
				processStartInfo.ArgumentList.Add(argument);
			}
			using Process process=Process.Start(processStartInfo)!;
			try {
				Assert.AreEqual("True",process.StandardOutput.ReadLine());
				Assert.IsTrue(visitComputer.IsTaken());
				Assert.IsNull(visitComputer.TryTake());
			}
			finally {
				process.Kill();
				process.WaitForExit();
			}
			Assert.IsFalse(visitComputer.IsTaken());
			using IDisposable? taken=visitComputer.TryTake();
			Assert.IsNotNull(taken);
		}

		[TestMethod]
		public void HeldWhileTheMicrophoneIsTheVisits() {
			using VisitHostRig rig=new VisitHostRig(isAgreed:false);
			rig.Host.Start();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			VisitComputer visitComputerOther=new VisitComputer(rig.NameComputer);
			Assert.AreEqual(VisitFlowState.Consent,rig.Flow.State);
			Assert.IsFalse(visitComputerOther.IsTaken(),"Nothing is recorded while they read.");
			bool isTakenAtStart=false;
			rig.Rig.ActionRecorderMade=x => isTakenAtStart=visitComputerOther.IsTaken();
			rig.Flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.IsTrue(isTakenAtStart,"From before the microphone opens.");
			rig.Flow.AnswerEveryoneAgreed(true);
			rig.Bars.Press(VisitBarButton.Pause);
			Assert.IsTrue(visitComputerOther.IsTaken(),"Paused, it is still a recording.");
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			rig.Host.Dictate(place);
			Assert.IsTrue(rig.Host.IsRecordingFor(place),"Its own copy pauses the visit for a dictation, as before.");
			rig.Host.Dictate(place);
			rig.Bars.Press(VisitBarButton.Stop);
			Assert.IsFalse(visitComputerOther.IsTaken());
			rig.Visits.Window.CloseNow();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			Assert.IsTrue(visitComputerOther.IsTaken());
			rig.Host.Stop();
			Assert.IsFalse(visitComputerOther.IsTaken(),"Log off.");
		}

		[TestMethod]
		public void OtherCopyRecords_ThisOneUsesNoMicrophone_AndHasTheBar() {
			using VisitHostRig rig=new VisitHostRig();
			rig.HostRig.WearDevices();
			rig.Host.Start();
			rig.Host.LookForOtherCopy();
			Assert.AreEqual(0,rig.Bars.CountShown);
			FakeNotePlace place=new FakeNotePlace(DictationHostRig.GroupNote());
			rig.Host.AddPlace(place);
			using(IDisposable? taken=new VisitComputer(rig.NameComputer).TryTake()) {
				Assert.IsNotNull(taken);
				rig.Host.LookForOtherCopy();
				Assert.IsTrue(rig.Bars.Indicator.IsShown);
				Assert.AreEqual(VisitTexts.RecordedElsewhere,rig.Bars.Indicator.Text);
				Assert.AreEqual(0,rig.Bars.ListButtons.Count,"Pause and Stop are the other's.");
				rig.Host.Dictate(place);
				Assert.AreEqual(VisitTexts.OtherCopy,rig.Host.StartObservations(0));
				Assert.AreEqual(VisitTexts.OtherCopy,rig.Host.GetTestProblem());
				CollectionAssert.AreEqual(new[] { VisitTexts.OtherCopy },rig.HostRig.Desk.ListMessages);
				rig.HostRig.Press(DictationHostRig.ButtonNote);
				Assert.AreEqual(VisitTexts.OtherCopy,rig.HostRig.Desk.Window.Flow.StatusText,"The worn button says so too.");
				rig.HostRig.Desk.Window.CloseNow();
				rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
				Assert.AreEqual(VisitFlowState.Refused,rig.Flow.State);
				Assert.AreEqual(VisitTexts.OtherCopy,rig.Flow.StatusText);
				Assert.IsTrue(rig.Bars.Indicator.IsShown,"Its bars stay over the window that says so.");
				Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
			}
			rig.Host.LookForOtherCopy();
			Assert.IsFalse(rig.Bars.Indicator.IsShown);
			rig.Flow.Retry();
			Assert.AreEqual(VisitFlowState.Announcing,rig.Flow.State,rig.Flow.StatusText);
			rig.Host.LookForOtherCopy();
			Assert.AreEqual("Jane Sample",rig.Bars.Indicator.PatientName,"Its own recording is no other's.");
			Assert.AreEqual(VisitTexts.UnderWay,rig.Host.GetTestProblem());
			rig.Flow.AnswerEveryoneAgreed(false);
			Assert.AreEqual("",rig.Host.GetTestProblem());
		}

		///<summary>Both were started at the same time: the one that comes second is refused before its microphone opens.</summary>
		[TestMethod]
		public void TakenWhileItWasChecked_IsRefused() {
			using VisitHostRig rig=new VisitHostRig(isAgreed:false);
			rig.Host.Start();
			rig.Host.RecordVisit(VisitHostRig.PatNum,VisitHostRig.AptNum,null);
			using IDisposable? taken=new VisitComputer(rig.NameComputer).TryTake();
			rig.Flow.AnswerConsent(VisitConsentAnswer.Agreed);
			Assert.AreEqual(VisitFlowState.Refused,rig.Flow.State);
			Assert.AreEqual(VisitTexts.OtherCopy,rig.Flow.StatusText);
			Assert.AreEqual(0,rig.Rig.ListRecorders.Count);
		}
	}
}
