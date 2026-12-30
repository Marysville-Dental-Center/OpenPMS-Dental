// MA-ROUTE-IMAGES (docs/port-notes/MA-ROUTE-IMAGES.md, "An image that was taken is never lost"): an X-ray of the plain Mount/Acquire loop belongs to the patient of the loop's start, also when it comes after a log-off,
// under another user's sign-in or when somebody else is shown; and an X-ray or a photo is kept whatever went wrong with its save. No database, no device and no server. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using ImagingCapture.Photo;
using ImagingCapture.Save;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Rows;

namespace ImagingCapture.Tests {
	[TestClass]
	public class AcquireStartTests {
		private const long USER=9;
		private const long USER_OTHER=10;
		private readonly List<CaptureUnsaved> _listKept=new List<CaptureUnsaved>();
		private Bitmap _bitmap;
		private Userod _userodBefore;

		[TestInitialize]
		public void TestInitialize() {
			_bitmap=new Bitmap(16,12);
			_userodBefore=Security.CurUser;
			Security.CurUser=new Userod { UserNum=USER,UserName="Synthetic" };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRows.FuncGetSessionOverride=null;
			Security.CurUser=_userodBefore;
			_bitmap.Dispose();
		}

		private static AcquireStart Start(long mountNum=7) {
			return new AcquireStart(new Patient { PatNum=42,LName="Exampleton",FName="Pat" },USER,mountNum,20);
		}

		private string Keep(Bitmap bitmap,CaptureUnsaved captureUnsaved,out string error) {
			_listKept.Add(captureUnsaved);
			error="";
			return @"C:\kept.bmp";
		}

		private static string KeepFails(Bitmap bitmap,CaptureUnsaved captureUnsaved,out string error) {
			error="disk full";
			return null;
		}

		private static Document SaveNothing() {
			throw new AssertFailedException("Nothing is filed in the name of somebody else.");
		}

		[TestMethod]
		public void TheStart_IsShown_OnlyWithItsPatientItsMountAndItsUser() {
			Assert.IsTrue(Start().IsSame(42,7,USER));
			Assert.IsFalse(Start().IsSame(43,7,USER),"another patient");
			Assert.IsFalse(Start().IsSame(0,0,0),"after a log-off");
			Assert.IsFalse(Start().IsSame(42,7,USER_OTHER),"another user");
			Assert.IsFalse(Start().IsSame(42,8,USER),"another mount of the patient");
			Assert.IsTrue(Start(mountNum:0).IsSame(42,8,USER),"a single image has no mount");
		}

		[TestMethod]
		public void AfterALogOff_OrUnderAnotherUser_TheXrayWaitsForWhoTookIt_WithItsPatient() {
			foreach(long userNumNow in new[] { 0L,USER_OTHER }) {
				_listKept.Clear();
				Assert.IsTrue(UnsavedImageKeeper.SaveForStart(_bitmap,Start(),12,"Synthetic sensor",userNumNow,isRouted:true,SaveNothing,out string message,Keep));
				CaptureUnsaved captureUnsaved=_listKept.Single();
				Assert.AreEqual("42 "+Start().PatientName+" 7 0 20 12 9 True",captureUnsaved.PatNum+" "+captureUnsaved.PatientName+" "+captureUnsaved.MountNum+" "+captureUnsaved.MountItemNum+" "+captureUnsaved.DocCategory
					+" "+captureUnsaved.ImagingDeviceNum+" "+captureUnsaved.TakenByUserNum+" "+captureUnsaved.IsWaiting,"WaitingCaptures files it once the user 9 signs in here.");
				Assert.AreNotEqual(Guid.Empty,captureUnsaved.CaptureKey);
				StringAssert.Contains(message,"saved by itself when that person signs in here again");
				Assert.IsFalse(message.Contains("Exampleton",StringComparison.Ordinal),"Another user reads it.");
			}
		}

		[TestMethod]
		public void WithoutTheApi_ItIsAnUnassignedCapture_WithItsPatient() {
			Assert.IsTrue(UnsavedImageKeeper.SaveForStart(_bitmap,Start(mountNum:0),12,"Synthetic sensor",0,isRouted:false,SaveNothing,out string message,Keep));
			Assert.AreEqual("42 0 9 False "+Guid.Empty+" Single image",_listKept.Single().PatNum+" "+_listKept[0].MountNum+" "+_listKept[0].TakenByUserNum+" "+_listKept[0].IsWaiting+" "+_listKept[0].CaptureKey+" "
				+_listKept[0].Slot);
			StringAssert.Contains(message,"Unassigned captures");
			Assert.IsFalse(UnsavedImageKeeper.SaveForStart(_bitmap,Start(),12,"Synthetic sensor",0,isRouted:false,SaveNothing,out message,KeepFails));
			StringAssert.Contains(message,"could not be kept in Unassigned captures: disk full");
		}

		[TestMethod]
		public void WhoTookIt_IsStillSignedIn_ItIsFiledForThePatientOfTheStart() {
			Assert.IsTrue(UnsavedImageKeeper.SaveForStart(_bitmap,Start(),12,"Synthetic sensor",USER,isRouted:false,() => new Document { DocNum=5,PatNum=42 },out string message,Keep));
			Assert.AreEqual(0,_listKept.Count);
			StringAssert.Contains(message,"in the images of "+Start().PatientName);
			StringAssert.StartsWith(Start().PatientName,"Exampleton");
			Assert.IsTrue(UnsavedImageKeeper.SaveForStart(_bitmap,Start(),12,"Synthetic sensor",USER,isRouted:false,() => throw new IOException("The network path was not found."),out message,Keep));
			Assert.AreEqual(42,_listKept.Single().PatNum);
			StringAssert.Contains(message,"The network path was not found.");
		}

		[TestMethod]
		public void ASeries_SaysTheSameOnce() {
			AcquireStart acquireStart=Start();
			Assert.IsTrue(acquireStart.IsNew("kept"));
			Assert.IsFalse(acquireStart.IsNew("kept"));
			Assert.IsTrue(acquireStart.IsNew("not kept"));
		}

		///<summary>Not only what the OpenPMS API refuses: a photo has no other copy.</summary>
		[TestMethod]
		public void WhateverWentWrong_TheImageIsKept() {
			ApiRows.FuncGetSessionOverride=() => throw new InvalidOperationException("Synthetic fault.");
			Assert.IsNull(UnsavedImageKeeper.FileXray(_bitmap,Start().MakeUnsaved(12,"Synthetic sensor"),out string message,Keep));
			Assert.AreEqual("Synthetic fault. False",_listKept.Single().Reason+" "+_listKept[0].IsWaiting,"A person files it.");
			StringAssert.Contains(message,"Unassigned captures");
			string folder=Path.Combine(Path.GetTempPath(),"opms-start-"+Guid.NewGuid().ToString("N"));
			try {
				Assert.IsNull(UnsavedImageKeeper.FilePhoto(_bitmap,new PhotoUnsaved { PatNum=42,PatientName="Exampleton, Pat",CategoryDefNum=20,DateTimeTaken=new DateTime(2026,12,22,9,5,0) },out message,folder));
				PhotoUnsaved photoUnsaved=PhotoQuarantine.List(folder).Single();
				Assert.AreEqual("42 Synthetic fault. False",photoUnsaved.PatNum+" "+photoUnsaved.Reason+" "+photoUnsaved.IsWaiting);
				StringAssert.Contains(message,"Unsaved photos");
			}
			finally {
				if(Directory.Exists(folder)) {
					Directory.Delete(folder,recursive:true);
				}
			}
		}
	}
}
