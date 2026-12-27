// The owner's rule of 2026-12-22 (docs/decisions/owner-questions.md): Retake in a mount needs Image Edit for the mount's date, and Signed Image Edit when
// the image taken out of its slot is signed. The Imaging module's Retake and the camera session's, on the controls themselves, never shown and with
// no camera or sensor, on a scratch database; images are stored in the database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using OpenPmsDental.UI;

namespace BPROCTests {
	[TestClass]
	public class RetakePermissionDbTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private Patient _patient=new Patient();
		private Userod? _userodBefore;
		private Mount _mount=new Mount();
		private List<MountItem> _listSlots=new List<MountItem>();
		private Document _document=new Document();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			PrefT.UpdateInt(PrefName.AtoZfolderUsed,(int)DataStorageType.InDatabase);
			_patient=PatientT.CreatePatient(suffix:"Retake",lName:"Sample",fName:"Jane");
		}

		[TestCleanup]
		public void TestCleanup() {
			Security.CurUser=_userodBefore;
			PrefT.RevertPrefChanges();
		}

		private static void LogInWith(int daysImageEdit,params EnumPermType[] arrayPermTypes) {
			long userGroupNum=UserGroupT.CreateUserGroup("Retake test group "+Guid.NewGuid().ToString("N").Substring(0,8));
			foreach(EnumPermType permType in arrayPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType,NewerDate=DateTime.MinValue,
					NewerDays=permType==EnumPermType.ImageEdit ? daysImageEdit : 0 });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
		}

		///<summary>A mount of two slots, the image in the first.</summary>
		private void MakeMount(int daysOld,bool isSigned) {
			long defNum=Defs.GetFirstForCategory(DefCat.ImageCats,true).DefNum;
			_mount=new Mount { PatNum=_patient.PatNum,DocCategory=defNum,DateCreated=DateTime.Now.AddDays(-daysOld),Description="BW",Note="",Width=80,Height=30,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			_mount.MountNum=Mounts.Insert(_mount);
			for(int i=0;i<2;i++) {
				MountItems.Insert(new MountItem { MountNum=_mount.MountNum,ItemOrder=i+1,Xpos=i*40,Width=40,Height=30,ToothNumbers="",TextShowing="" });
			}
			_listSlots=MountItems.GetItemsForMount(_mount.MountNum);
			using Bitmap bitmap=new Bitmap(40,30);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			_document=ImageStore.Import(memoryStream.ToArray(),defNum,ImageType.Photo,_patient,"image/png",".png");
			Document documentOld=_document.Copy();
			_document.MountItemNum=_listSlots[0].MountItemNum;
			_document.Signature=isSigned ? "synthetic-signature" : "";
			Documents.Update(_document,documentOld);
		}

		///<summary>Retake as the unmounted bar's button and "Retake X-ray..." start it. This computer has no X-ray device, which the module says once the
		///permissions are there.</summary>
		private List<string> RetakeInModule() {
			return WindowRig.Run(() => {
				using Form form=new Form { Size=new Size(400,400) };
				using ControlImages controlImages=new ControlImages();
				WindowRig.Set(controlImages,"_patient",_patient);
				ControlImageDisplay controlImageDisplay=new ControlImageDisplay { PatientCur=_patient,Size=new Size(300,300) };
				form.Controls.Add(controlImageDisplay);
				Assert.AreNotEqual(IntPtr.Zero,form.Handle);
				controlImageDisplay.SelectTreeNode2(new NodeTypeAndKey(EnumImageNodeType.Mount,_mount.MountNum));
				WindowRig.WaitForPictures(controlImageDisplay);
				Assert.IsTrue(controlImageDisplay.IsMountShowing());
				typeof(ControlImages).GetMethod("RetakeInMount",FLAGS)!.Invoke(controlImages,new object[] { controlImageDisplay,0 });
			});
		}

		///<summary>Retake in the camera session, of the photo it took into the first slot. Returns the slot the next photo goes into, and the messages.</summary>
		private (int idxNext,List<string> listMessages) RetakeInCameraSession() {
			int idxNext=-1;
			List<string> listMessages=WindowRig.Run(() => {
				PhotoSessionModel photoSessionModel=new PhotoSessionModel(_listSlots.Select(x => new PhotoSlot { MountItemNum=x.MountItemNum,ItemOrder=x.ItemOrder,Xpos=x.Xpos,
					Width=x.Width,Height=x.Height,SlotKind=MountSlotKind.Intraoral }),false);
				photoSessionModel.MarkSaved(photoSessionModel.PlanShot(),_document.DocNum);
				using ControlCameraSession controlCameraSession=new ControlCameraSession(new OdPhotoStore(),x => x) { Size=new Size(900,600) };
				WindowRig.Set(controlCameraSession,"_patient",_patient);
				WindowRig.Set(controlCameraSession,"_mount",Mounts.GetByNum(_mount.MountNum));
				WindowRig.Set(controlCameraSession,"_model",photoSessionModel);
				typeof(ControlCameraSession).GetMethod("Retake",FLAGS)!.Invoke(controlCameraSession,new object[] { photoSessionModel.ListShots.Single() });
				idxNext=photoSessionModel.IdxNext;
			});
			return (idxNext,listMessages);
		}

		private bool IsInItsSlot() {
			return Documents.GetByNum(_document.DocNum).MountItemNum==_listSlots[0].MountItemNum && MountItems.GetItemsForMount(_mount.MountNum).Count==2;
		}

		private void AssertRefused(string text) {
			string messages=string.Join(" | ",RetakeInModule());
			StringAssert.Contains(messages,text);
			Assert.IsFalse(messages.Contains("No X-ray device"),"Refused before a device is looked for.");
			(int idxNext,List<string> listMessages)=RetakeInCameraSession();
			StringAssert.Contains(string.Join(" | ",listMessages),text);
			Assert.AreEqual(1,idxNext,"The next photo still goes into the second slot.");
			Assert.IsTrue(IsInItsSlot());
		}

		[TestMethod]
		public void WithoutImageEdit_Refused() {
			MakeMount(daysOld:0,isSigned:false);
			LogInWith(0,EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageDelete,EnumPermType.SignedImageEdit);
			AssertRefused(GroupPermissions.GetDesc(EnumPermType.ImageEdit));
		}

		[TestMethod]
		public void AMountPastTheDateLimit_Refused() {
			MakeMount(daysOld:30,isSigned:false);
			LogInWith(7,EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageDelete,EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
			AssertRefused("Date limitation");
		}

		[TestMethod]
		public void ASignedImage_Refused() {
			MakeMount(daysOld:0,isSigned:true);
			LogInWith(0,EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageDelete,EnumPermType.ImageEdit);
			AssertRefused("This image is signed.");
		}

		[TestMethod]
		public void WithThePermissions_Allowed() {
			MakeMount(daysOld:3,isSigned:true);
			LogInWith(7,EnumPermType.ImagingModule,EnumPermType.ImageCreate,EnumPermType.ImageDelete,EnumPermType.ImageEdit,EnumPermType.SignedImageEdit);
			StringAssert.Contains(string.Join(" | ",RetakeInModule()),"No X-ray device is set up");
			Assert.IsTrue(IsInItsSlot(),"Nothing moves before the session's Start.");
			(int idxNext,List<string> listMessages)=RetakeInCameraSession();
			Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(0,idxNext,"The next photo is the retake.");
			Document document=Documents.GetByNum(_document.DocNum);
			Assert.AreEqual(-1,MountItems.GetItemsForMount(_mount.MountNum).Single(x => x.MountItemNum==document.MountItemNum).ItemOrder);
			Assert.AreEqual("synthetic-signature",document.Signature);
		}
	}
}
