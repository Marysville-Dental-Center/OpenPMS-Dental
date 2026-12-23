// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Linq;
using ImagingCapture.Session;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Db {
	///<summary>The owner's rule of 2026-12-22 (docs/decisions/owner-questions.md): Retake of an X-ray in a mount needs Image Edit for the mount's date,
	///and Signed Image Edit when the X-ray taken out of its slot is signed. The capture session on the scratch database, with real users.</summary>
	[TestClass]
	public class RetakePermissionDbTests {
		private CaptureSessionDbKit _kit;
		private Mount _mount;
		private List<MountItem> _listSlots;

		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
		}

		[TestCleanup]
		public void Cleanup() {
			_kit?.Dispose();
			if(_kit?.WindowRunner.ExceptionThrown!=null) {
				Assert.Fail("The window's script threw: "+_kit.WindowRunner.ExceptionThrown);
			}
		}

		///<summary>A mount of 4 slots made daysOld days ago, an X-ray in slot 1.</summary>
		private Document MakeMount(string tag,int daysOld,bool isSigned) {
			_kit=new CaptureSessionDbKit(tag);
			_mount=_kit.CreateMount4Bw();
			_mount.DateCreated=DateTime.Now.AddDays(-daysOld);
			Mounts.Update(_mount);
			_mount=Mounts.GetByNum(_mount.MountNum);
			_listSlots=MountItems.GetItemsForMount(_mount.MountNum);
			Document document=CaptureDb.CreateDocumentInSlot(_kit.Patient,_listSlots[0],_kit.Category.DefNum);
			if(isSigned) {
				Document documentOld=document.Copy();
				document.Signature="synthetic-signature";
				Documents.Update(document,documentOld);
			}
			return Documents.GetByNum(document.DocNum);
		}

		private CaptureSessionLaunchResult Launch(long retakeMountItemNum) {
			return _kit.Launcher().Run(new CaptureSessionLaunchRequest {
				Patient=_kit.Patient,PatNum=_kit.Patient.PatNum,FuncGetPatNumCur=() => _kit.PatNumCur,Mount=_mount,ImagingDevice=_kit.ImagingDevice,
				CategoryDefNum=_mount.DocCategory,RetakeMountItemNum=retakeMountItemNum,
			});
		}

		private string Stored() {
			return string.Join("|",CaptureDb.GetDocuments(_kit.Patient.PatNum).OrderBy(x => x.DocNum).Select(x => x.DocNum+" "+x.MountItemNum+" "+x.Description+" "+x.Signature))
				+" // "+string.Join("|",MountItems.GetItemsForMount(_mount.MountNum).OrderBy(x => x.MountItemNum).Select(x => x.MountItemNum+" "+x.ItemOrder));
		}

		private void AssertRefused(string reason) {
			string stored=Stored();
			CaptureSessionLaunchResult result=Launch(_listSlots[0].MountItemNum);
			Assert.AreEqual(CaptureSessionLaunchKind.Refused,result.Kind);
			Assert.AreEqual(reason,result.Reason);
			Assert.AreEqual(0,_kit.WindowRunner.CountShown,"No session opens.");
			Assert.AreEqual(0,_kit.ListSessions.Count,"The sensor is never enabled, so nobody is exposed.");
			Assert.AreEqual(stored,Stored());
		}

		[TestMethod]
		public void WithoutImageEdit_NothingIsCaptured() {
			MakeMount("rtnoedit",daysOld:0,isSigned:false);
			CaptureDb.LogInWith(EnumPermType.ImageCreate,EnumPermType.ImageDelete,EnumPermType.SignedImageEdit);
			AssertRefused("Retake: Not authorized for "+GroupPermissions.GetDesc(EnumPermType.ImageEdit)+".");
		}

		[TestMethod]
		public void AMountPastTheDateLimit_NothingIsCaptured() {
			MakeMount("rtdate",daysOld:30,isSigned:false);//its X-ray is of today: the mount's date counts
			CaptureDb.LogInWithDays(Tuple.Create(EnumPermType.ImageCreate,0),Tuple.Create(EnumPermType.ImageEdit,7),Tuple.Create(EnumPermType.SignedImageEdit,0));
			AssertRefused("Retake: Not authorized for "+GroupPermissions.GetDesc(EnumPermType.ImageEdit)+" (Date limitation).");
		}

		[TestMethod]
		public void ASignedXray_NothingIsCaptured() {
			MakeMount("rtsigned",daysOld:0,isSigned:true);
			CaptureDb.LogInWith(EnumPermType.ImageCreate,EnumPermType.ImageEdit,EnumPermType.ImageDelete);
			AssertRefused("Retake: This image is signed. Not authorized for "+GroupPermissions.GetDesc(EnumPermType.SignedImageEdit)+".");
		}

		[TestMethod]
		public void WithThePermissions_ASignedXrayIsTakenAgain_AndKeepsItsSignature() {
			Document document=MakeMount("rtallowed",daysOld:3,isSigned:true);
			CaptureDb.LogInWithDays(Tuple.Create(EnumPermType.ImageCreate,0),Tuple.Create(EnumPermType.ImageEdit,7),Tuple.Create(EnumPermType.SignedImageEdit,0));
			_kit.WindowRunner.ActionWhileShown=controller => {
				controller.Begin();
				controller.ConfirmOlderMount();//the mount is of an earlier day, within the date limit
				_kit.Clock.Advance(CaptureSessionController.KeyIgnoreMs);
				controller.OnTick();
				Assert.IsTrue(controller.RequestStart(),controller.RedStripText);
				_kit.Dispatcher.RunPending();
				_kit.Expose(200);
				_kit.EndWhileEnabled(controller);
			};
			CaptureSessionLaunchResult result=Launch(_listSlots[0].MountItemNum);
			Assert.AreEqual(CaptureSessionLaunchKind.Completed,result.Kind,result.Reason);
			Assert.AreEqual(1,result.Summary.CountRetakes);
			Document documentNew=Documents.GetDocumentsForMountItems(_listSlots)[0];
			Assert.AreEqual(result.Summary.ListDocNums.Single(),documentNew.DocNum);
			Document documentRetaken=Documents.GetByNum(document.DocNum);
			Assert.AreEqual("synthetic-signature",documentRetaken.Signature);
			Assert.AreEqual(-1,MountItems.GetItemsForMount(_mount.MountNum).Single(x => x.MountItemNum==documentRetaken.MountItemNum).ItemOrder);
		}

		///<summary>The mini-map's choice of an earlier, signed X-ray while the sensor is open for slot 2.</summary>
		[TestMethod]
		public void InARunningSession_ASignedXrayStays_AndTheNextExposureIsKept() {
			Document document=MakeMount("rtrunning",daysOld:0,isSigned:true);
			CaptureDb.LogInWith(EnumPermType.ImageCreate,EnumPermType.ImageEdit);
			_kit.WindowRunner.ActionWhileShown=controller => {
				_kit.Start(controller);
				_kit.Status(TwainCaptureState.WaitingForImage);
				Assert.IsTrue(controller.SelectSlot(0));
				Assert.IsFalse(_kit.Execute(controller,CaptureSessionAction.Retake));
				StringAssert.Contains(controller.RedStripText,"This image is signed.");
				_kit.Image(80);
				_kit.Ended(TwainCaptureEndReason.Completed);
				//The X-ray of this session is not signed: taken again, as always.
				Assert.IsTrue(controller.SelectSlot(0),"Clears the choice.");
				Assert.IsTrue(_kit.Execute(controller,CaptureSessionAction.Retake),controller.RedStripText);
				_kit.EndWhileEnabled(controller);
			};
			CaptureSessionLaunchResult result=Launch(0);
			Assert.AreEqual(CaptureSessionLaunchKind.Completed,result.Kind,result.Reason);
			Assert.AreEqual(1,result.Summary.CountImages);
			Assert.AreEqual(1,result.Summary.CountRetakes);
			Assert.AreEqual(_listSlots[0].MountItemNum,Documents.GetByNum(document.DocNum).MountItemNum);
		}
	}
}
