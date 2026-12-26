// IMG-P4b: the camera session's store on the scratch database (OdPhotoStore): the photo mount definitions, a new photo mount with its
// "Mount Created" entry, its photo slots, and a photo saved into a mirror slot (flipped, in its slot, in the mount's category).
// Synthetic data only. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using ImagingCapture.Photo;
using ImagingCapture.Templates;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using UnitTestsCore;

namespace ImagingCapture.Tests.Db {
	[TestClass]
	public class PhotoSessionDbTests {
		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
		}

		///<summary>A photo mount definition from the Intraoral 5 template under a name of its own, with its slots' guides, as the installer writes them.
		///</summary>
		private static MountDef CreatePhotoMountDef(long categoryDefNum,string tag) {
			StandardTemplate template=StandardMountTemplates.Get(StandardTemplateKind.PhotoIntraoral5);
			OdStandardTemplateStore store=new OdStandardTemplateStore();
			MountDef mountDef=StandardTemplatePlanner.BuildMountDef(template,categoryDefNum,itemOrder:0);
			mountDef.Description=template.Description+" "+tag+" "+CaptureDb.NewSuffix();
			mountDef.MountDefNum=store.InsertMountDef(mountDef);
			List<MountItemDef> listMountItemDefs=StandardTemplatePlanner.BuildMountItemDefs(template,mountDef.MountDefNum);
			for(int i=0;i<listMountItemDefs.Count;i++) {
				long mountItemDefNum=store.InsertMountItemDef(listMountItemDefs[i]);
				if(i<template.ListSlots.Count) {
					StandardTemplateSlot slot=template.ListSlots[i];
					store.InsertMountItemDefGuide(new MountItemDefGuide { MountItemDefNum=mountItemDefNum,GuideLabel=slot.GuideLabel,IsMirror=slot.IsMirror,
						SlotKind=slot.SlotKind });
				}
			}
			Cache.Refresh(InvalidType.ToolButsAndMounts);
			return MountDefs.GetDeepCopy().Single(x => x.MountDefNum==mountDef.MountDefNum);
		}

		[TestMethod]
		public void PhotoMountDefs_ListsPhotoMountsOnly() {
			Def category=CaptureDb.CreateImageCategory("photo defs");
			MountDef mountDefPhoto=CreatePhotoMountDef(category.DefNum,"list");
			MountDef mountDefXray=CaptureDb.CreateMountDefFromTemplate(StandardTemplateKind.FourBitewingsHorizontal,category.DefNum,"list");
			List<MountDef> listMountDefs=new OdPhotoStore().GetPhotoMountDefs();
			Assert.IsTrue(listMountDefs.Any(x => x.MountDefNum==mountDefPhoto.MountDefNum));
			Assert.IsFalse(listMountDefs.Any(x => x.MountDefNum==mountDefXray.MountDefNum),"An X-ray mount is never offered to the camera.");
			MountDefs.Delete(mountDefPhoto.MountDefNum);
			MountDefs.Delete(mountDefXray.MountDefNum);
		}

		[TestMethod]
		public void CreateMount_Slots_SaveIntoTheMirrorSlot() {
			Def category=CaptureDb.CreateImageCategory("photo session");
			MountDef mountDef=CreatePhotoMountDef(category.DefNum,"session");
			Patient patient=CaptureDb.CreatePatient("photo",CaptureDb.CreateProvider("photo"));
			OdPhotoStore store=new OdPhotoStore();
			Mount mount=store.CreateMount(mountDef,patient.PatNum,category.DefNum);
			Assert.AreEqual(1,CaptureDb.GetLogsForPatient(EnumPermType.ImageCreate,patient.PatNum).Count(x => x.LogText.StartsWith("Mount Created: ")));
			PhotoMountState photoMountState=store.GetMountState(mount.MountNum);
			CollectionAssert.AreEqual(new[] { "Frontal","Right buccal","Left buccal","Upper occlusal","Lower occlusal" },
				photoMountState.ListSlots.Select(x => x.GuideLabel).ToArray());
			PhotoSessionModel model=new PhotoSessionModel(photoMountState.ListSlots,photoMountState.Mount.FlipOnAcquire);
			Assert.IsTrue(model.SelectSlot(3));
			PhotoShotPlan plan=model.PlanShot();
			Bitmap bitmap=new Bitmap(40,30);
			PhotoSaveResult result=PhotoSaver.Save(store,bitmap,plan,patient.PatNum,photoMountState.Mount.DocCategory);
			Assert.AreEqual("",result.Error);
			Document document=Documents.GetByNum(result.Document.DocNum);
			Assert.AreEqual(plan.MountItemNum,document.MountItemNum,"In its slot from the start.");
			Assert.IsTrue(document.IsFlipped,"The upper occlusal is a mirror shot.");
			Assert.AreEqual(category.DefNum,document.DocCategory);
			Assert.AreEqual(ImageType.Photo,document.ImgType);
			PhotoMountState photoMountStateAfter=store.GetMountState(mount.MountNum);
			CollectionAssert.AreEqual(new[] { false,false,false,true,false },photoMountStateAfter.ListSlots.Select(x => x.IsFilled).ToArray());
			Assert.IsNull(store.GetMountState(mount.MountNum+1000000));
			//Retake (IMG-P4b-2): the photo moves to an unmounted item of the mount, described, logged; the slot is empty again.
			store.MoveToRetake(document,mount.MountNum,"Upper occlusal",patient.PatNum);
			Document documentRetaken=store.GetDocument(document.DocNum);
			Assert.AreNotEqual(plan.MountItemNum,documentRetaken.MountItemNum);
			Assert.AreEqual("Retake: Upper occlusal",documentRetaken.Description);
			MountItem mountItemUnmounted=MountItems.GetItemsForMount(mount.MountNum).Single(x => x.MountItemNum==documentRetaken.MountItemNum);
			Assert.AreEqual(-1,mountItemUnmounted.ItemOrder,"Unmounted, not deleted.");
			Assert.IsFalse(store.GetMountState(mount.MountNum).ListSlots[3].IsFilled);
			Assert.AreEqual(1,CaptureDb.GetLogsForPatient(EnumPermType.ImageEdit,patient.PatNum).Count(x => x.LogText.StartsWith("Camera session retake: ")));
			//Delete: the row is gone, and only then does a statement let go of it (SP-STMT: the OpenPMS API refuses it before).
			long statementNum=OpenPmsDentalBusiness.Crud.StatementCrud.Insert(new Statement { PatNum=patient.PatNum,DateSent=DateTime.Today,IsSent=true,DocNum=document.DocNum,Note="",NoteBold="",EmailSubject="",EmailBody="" });
			List<long> listDetached=new List<long>();
			store.ActionDetachFromStatements=x => {
				Assert.IsNull(store.GetDocument(x),"The document is gone by then.");
				listDetached.Add(x);
			};
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			try {
				store.DeleteDocument(documentRetaken,patient.PatNum);
			}
			finally {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			}
			Assert.IsNull(store.GetDocument(document.DocNum));
			CollectionAssert.AreEqual(new[] { document.DocNum },listDetached);
			DataCore.NonQ("DELETE FROM statement WHERE StatementNum="+POut.Long(statementNum));
		}

		///<summary>An image with an AI finding taken out of its slot by Retake, in the camera session (the store) and as the X-ray session does it (its
		///unmounted item), then remounted into another slot: the finding is on the same spot of the image. Turned by the X-ray session's Rotate too.
		///</summary>
		[TestMethod]
		public void Retaken_ThenRemounted_TheFindingIsOnItsSpot() {
			Patient patient=CaptureDb.CreatePatient("findings",CaptureDb.CreateProvider("findings"));
			Def category=CaptureDb.CreateImageCategory("findings");
			Mount mount=new Mount { PatNum=patient.PatNum,DocCategory=category.DefNum,DateCreated=DateTime.Now,Description="Two",Note="",Width=320,Height=200,
				ColorBack=Color.Black,ColorFore=Color.White,ColorTextBack=Color.Black };
			mount.MountNum=Mounts.Insert(mount);
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=1,Xpos=10,Ypos=20,Width=160,Height=160,ToothNumbers="",TextShowing="" });
			MountItems.Insert(new MountItem { MountNum=mount.MountNum,ItemOrder=2,Xpos=200,Ypos=30,Width=100,Height=130,ToothNumbers="",TextShowing="" });
			List<MountItem> listSlots=MountItems.GetItemsForMount(mount.MountNum);
			Document document=ImageStore.Import(FindingPicture.CreatePng(),category.DefNum,ImageType.Radiograph,patient,"image/png",".png");
			FindingPicture.InsertFinding(document.DocNum,0);
			Assert.AreEqual("",MountRegroup.ApplyDrop(new MountRegroup.DropRequest { DocumentSeen=Documents.GetByNum(document.DocNum),MountNum=mount.MountNum,
				MountItemNumSlot=listSlots[0].MountItemNum,FuncSizeBitmap=x => FindingPicture.SizeImage }).Error);
			//The X-ray session's Rotate, through its store.
			document=Documents.GetByNum(document.DocNum);
			Document documentOld=document.Copy();
			document.DegreesRotated=90;
			new ImagingCapture.Save.OdRadiographStore().UpdateDocument(document,documentOld);
			FindingPicture.AssertFindingOnImage(document.DocNum,"Turned in the session");
			//Retake.
			document=Documents.GetByNum(document.DocNum);
			new OdPhotoStore().MoveToRetake(document,mount.MountNum,"Slot 1",patient.PatNum);
			document=Documents.GetByNum(document.DocNum);
			Assert.AreEqual(-1,MountItems.GetOne(document.MountItemNum).ItemOrder);
			Userod userodBefore=Security.CurUser;
			try {
				long userGroupNum=UserGroupT.CreateUserGroup("Findings "+Guid.NewGuid().ToString("N").Substring(0,8));
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.ImageEdit });
				GroupPermissions.RefreshCache();
				Security.CurUser=UserodT.CreateUser(userGroupNumbers:new List<long> { userGroupNum });
				Assert.IsTrue(MountRegroup.Remount(mount,MountItems.GetOne(document.MountItemNum),document,FindingPicture.SizeImage,listSlots[1],null,suppressMessage:true));
			}
			finally {
				Security.CurUser=userodBefore;
			}
			FindingPicture.AssertFindingOnImage(document.DocNum,"Retaken and remounted");
		}
	}
}
