// The camera while the server is slow: taking a photo never waits, the photos keep their order, one that could not be saved is kept and said, and the session closes with a word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class SlowServerTests {
		private static void Run(Action<ControlCameraSession,CameraSessionGallery.GalleryStore,string> action) {
			EarlierPhotoTests.RunHeld((session,store,folder) => {
				EarlierPhotoTests.Call(session,"EndHeld",true);//none is held: these are taken with the button
				EarlierPhotoTests.SelectSlot(session,0);
				action(session,store,folder);
			});
		}

		private static void Take(ControlCameraSession session) {
			using Bitmap bitmap=EarlierPhotoTests.Fill(Color.White,64,48);
			EarlierPhotoTests.Call(session,"SaveShot",bitmap,session.Model.PlanShot(),false,null!);
		}

		private static string Text(ControlCameraSession session,string name) {
			return EarlierPhotoTests.Get<Label>(session,name).Text;
		}

		///<summary>The longest that the window's thread stood still, in milliseconds, until all photos were filed.</summary>
		private static long PumpUntilFiled(ControlCameraSession session) {
			PhotoFiling photoFiling=EarlierPhotoTests.Get<PhotoFiling>(session,"_photoFiling");
			Stopwatch stopwatchAll=Stopwatch.StartNew();
			long longest=0;
			while(photoFiling.Count>0 && stopwatchAll.Elapsed<TimeSpan.FromSeconds(40)) {
				Stopwatch stopwatch=Stopwatch.StartNew();
				Application.DoEvents();
				longest=Math.Max(longest,stopwatch.ElapsedMilliseconds);
				Thread.Sleep(5);
			}
			Assert.AreEqual(0,photoFiling.Count);
			return longest;
		}

		[TestMethod]
		[DataRow(2)]
		[DataRow(12)]
		public void TakingAPhoto_NeverWaitsForTheServer(int seconds) {
			Run((session,store,folder) => {
				store.ActionImporting=number => Thread.Sleep(number==1 ? seconds*1000 : 10);
				Stopwatch stopwatch=Stopwatch.StartNew();
				Take(session);
				Assert.AreEqual(1,session.Model.IdxNext,"The next view at once.");
				Take(session);
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<1000,"Two photos in "+stopwatch.ElapsedMilliseconds+" ms");
				Assert.AreEqual(2,session.Model.ListShots.Count);
				Assert.AreEqual(0,store.CountImported);
				Assert.AreEqual(4,EarlierPhotoTests.CountFiles(folder),"Both lie here meanwhile.");
				StringAssert.StartsWith(Text(session,"labelInfo"),"Saving");
				long longest=PumpUntilFiled(session);
				Assert.IsTrue(stopwatch.Elapsed>=TimeSpan.FromSeconds(seconds-0.1));
				Assert.IsTrue(longest<1000,"The window stood still for "+longest+" ms.");
				CollectionAssert.AreEqual(new long[] { 901,902 },session.Model.ListShots.Select(x => x.DocNum).ToArray(),"In the order in which they were taken.");
				Assert.AreEqual(0,EarlierPhotoTests.CountFiles(folder));
				StringAssert.StartsWith(Text(session,"labelInfo"),"Saved: View 2");
			});
		}

		///<summary>The first of two fails when the person has already gone on.</summary>
		[TestMethod]
		public void OneThatFails_IsKept_AndSaid_AndStaysSaid() {
			Run((session,store,folder) => {
				store.ActionImporting=number => {
					Thread.Sleep(200);
					store.IsImportFailing=number==1;
				};
				Take(session);
				Take(session);
				PumpUntilFiled(session);
				Assert.AreEqual(902-1,session.Model.ListShots.Single().DocNum,"The second is in the chart.");
				Assert.AreEqual(2,session.Model.IdxNext,"Who has gone on stays there.");
				Assert.AreEqual(1,session.Model.CountSaved);
				StringAssert.StartsWith(Text(session,"labelAlert"),"View 1: Photo could not be saved.");
				Assert.IsFalse(PhotoQuarantine.List(folder).Single().IsWaiting);
				Take(session);
				Assert.AreEqual(0,session.Model.IdxNext,"Its place comes up again when the others are filled.");
				StringAssert.StartsWith(Text(session,"labelAlert"),"View 1: Photo could not be saved.","Nobody can have read it yet.");
			});
		}

		[TestMethod]
		public void CtrlZ_OfAPhotoOnItsWay_FollowsWhenItIsThere() {
			Run((session,store,folder) => {
				session.GetType().GetField("_mount",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.SetValue(session,null);//there nothing but the session's list changes
				store.ActionImporting=number => Thread.Sleep(300);
				Take(session);
				EarlierPhotoTests.Call(session,"RetakeLast");
				StringAssert.StartsWith(Text(session,"labelInfo"),"One moment");
				Assert.AreEqual(1,session.Model.ListShots.Count);
				PumpUntilFiled(session);
				Assert.AreEqual(0,session.Model.ListShots.Count);
				Assert.AreEqual(0,session.Model.IdxNext);
			});
		}

		[TestMethod]
		public void End_WaitsWithAWord_AndPressedAgainClosesAtOnce() {
			Run((session,store,folder) => {
				int countEnded=0;
				session.EventEnded+=(sender,e) => {
					countEnded++;
					Assert.AreEqual(901,e.DocNumLast);
				};
				store.ActionImporting=number => Thread.Sleep(500);
				Take(session);
				EarlierPhotoTests.Call(session,"EndByPerson");
				Assert.AreEqual(0,countEnded);
				Assert.IsNull(EarlierPhotoTests.Get<object?>(session,"_videoCaptureSession"),"The camera is free at once.");
				StringAssert.StartsWith(Text(session,"labelAlert"),"1 photo is still being saved.");
				PumpUntilFiled(session);
				Assert.AreEqual(1,countEnded,"By itself.");
			});
			Run((session,store,folder) => {
				int countEnded=0;
				ImagingCapture.Recovery.WaitingSettled? waitingSettled=null;
				session.EventEnded+=(sender,e) => countEnded++;
				session.EventFiledLater+=(sender,e) => waitingSettled=e;
				store.ActionImporting=number => Thread.Sleep(500);
				Take(session);
				EarlierPhotoTests.Call(session,"EndByPerson");
				EarlierPhotoTests.Call(session,"EndByPerson");
				Assert.AreEqual(1,countEnded);
				PumpUntilFiled(session);
				Assert.IsTrue(waitingSettled!.IsFiled,"Saved all the same, and the module hears of it.");
				Assert.AreEqual(0,EarlierPhotoTests.CountFiles(folder));
			});
		}

		///<summary>Another patient is chosen: nothing waits, and a photo that then fails is kept and told.</summary>
		[TestMethod]
		public void AnotherPatient_EndsItAtOnce_AndAFailureIsToldLater() {
			Run((session,store,folder) => {
				ImagingCapture.Recovery.WaitingSettled? waitingSettled=null;
				session.EventFiledLater+=(sender,e) => waitingSettled=e;
				store.ActionImporting=number => Thread.Sleep(300);
				store.IsImportFailing=true;
				Take(session);
				session.End(isPatientChange:true);
				Assert.IsTrue(session.IsEnded);
				PumpUntilFiled(session);
				Assert.IsFalse(waitingSettled!.IsFiled);
				Assert.AreEqual(912,waitingSettled.PatNum);
				Assert.AreEqual(1,PhotoQuarantine.List(folder).Count);
			});
		}
	}
}
