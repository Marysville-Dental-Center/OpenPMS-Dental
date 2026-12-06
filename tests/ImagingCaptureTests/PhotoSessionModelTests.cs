// IMG-P4b: the camera session's logic (PhotoSessionModel) and its saver (PhotoSaver) without a database or a camera.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests {
	[TestClass]
	public class PhotoSessionModelTests {
		///<summary>The Intraoral 5 slots: frontal, right buccal, left buccal, upper occlusal (mirror), lower occlusal (mirror).</summary>
		private static List<PhotoSlot> Intraoral5() {
			string[] arrayLabels={ "Frontal","Right buccal","Left buccal","Upper occlusal","Lower occlusal" };
			return arrayLabels.Select((x,i) => new PhotoSlot { MountItemNum=100+i,ItemOrder=i+1,GuideLabel=x,IsMirror=i>=3,SlotKind=MountSlotKind.Intraoral,
				ToothNumbers=i==3 ? "2,3,4" : "",Width=1600,Height=1200 }).ToList();
		}

		[TestMethod]
		public void Mount_FillsInItemOrder_AndEndsComplete() {
			List<PhotoSlot> listSlots=Intraoral5();
			listSlots.Reverse();//any order in: sorted by ItemOrder
			PhotoSessionModel model=new PhotoSessionModel(listSlots,isFlipOnAcquire:false);
			List<string> listTaken=new List<string>();
			while(!model.IsComplete) {
				PhotoShotPlan plan=model.PlanShot();
				listTaken.Add(plan.GuideLabel);
				model.MarkSaved(plan);
			}
			CollectionAssert.AreEqual(new[] { "Frontal","Right buccal","Left buccal","Upper occlusal","Lower occlusal" },listTaken);
			Assert.IsNull(model.PlanShot(),"Nothing more to take.");
			Assert.AreEqual("5 of 5 taken",model.GetProgressText());
			Assert.AreEqual(5,model.CountSaved);
		}

		[TestMethod]
		public void Plan_MirrorShotIsFlipped_RotationAndTeethFromTheSlot() {
			List<PhotoSlot> listSlots=Intraoral5();
			listSlots[3].RotateOnAcquire=180;
			PhotoSessionModel model=new PhotoSessionModel(listSlots,isFlipOnAcquire:false);
			Assert.IsTrue(model.SelectSlot(3));
			PhotoShotPlan plan=model.PlanShot();
			Assert.AreEqual(103,plan.MountItemNum);
			Assert.IsTrue(plan.IsFlipped);
			Assert.AreEqual(180,plan.DegreesRotated);
			Assert.AreEqual("2,3,4",plan.ToothNumbers);
			Assert.AreEqual("Next: Upper occlusal (mirror shot, saved flipped, rotated 180 degrees, teeth 2-4)",model.GetGuideText(x => "2-4"));
			Assert.IsTrue(model.SelectSlot(0));
			Assert.IsFalse(model.PlanShot().IsFlipped);
			Assert.IsFalse(model.IsNextFlipped);
			PhotoSessionModel modelFlip=new PhotoSessionModel(Intraoral5(),isFlipOnAcquire:true);
			Assert.IsTrue(modelFlip.PlanShot().IsFlipped,"A mount that flips on acquire flips every photo.");
			Assert.IsTrue(modelFlip.IsNextFlipped,"The live picture shows it flipped too.");
			Assert.AreEqual("Next: Frontal (saved flipped, as the mount flips on acquire)",modelFlip.GetGuideText());
		}

		[TestMethod]
		public void SkipAndSelect_OnlyEmptySlots_Wrapping() {
			List<PhotoSlot> listSlots=Intraoral5();
			listSlots[1].IsFilled=true;//right buccal taken earlier today
			PhotoSessionModel model=new PhotoSessionModel(listSlots,isFlipOnAcquire:false);
			Assert.AreEqual(0,model.IdxNext);
			Assert.IsTrue(model.SkipForward());
			Assert.AreEqual(2,model.IdxNext,"The filled slot is passed over.");
			Assert.IsTrue(model.SkipBack());
			Assert.AreEqual(0,model.IdxNext);
			Assert.IsTrue(model.SkipBack());
			Assert.AreEqual(4,model.IdxNext,"Back from the first wraps to the last.");
			Assert.IsTrue(model.SkipForward());
			Assert.AreEqual(0,model.IdxNext,"Forward from the last wraps to the first.");
			Assert.IsFalse(model.SelectSlot(1),"A filled slot cannot be chosen.");
			Assert.IsFalse(model.SelectSlot(9));
			//skipped slots stay empty: after the last one, the next empty one is the skipped first
			Assert.IsTrue(model.SelectSlot(4));
			model.MarkSaved(model.PlanShot());
			Assert.AreEqual(0,model.IdxNext);
		}

		[TestMethod]
		public void OneEmptySlotLeft_SkipSaysNo() {
			List<PhotoSlot> listSlots=Intraoral5();
			for(int i=0;i<4;i++) {
				listSlots[i].IsFilled=true;
			}
			PhotoSessionModel model=new PhotoSessionModel(listSlots,isFlipOnAcquire:false);
			Assert.AreEqual(4,model.IdxNext);
			Assert.IsFalse(model.SkipForward());
			Assert.IsFalse(model.SkipBack());
			Assert.AreEqual("4 of 5 taken",model.GetProgressText());
		}

		[TestMethod]
		public void QuickPhotos_EachUnmounted() {
			PhotoSessionModel model=PhotoSessionModel.CreateQuickPhotos();
			Assert.IsTrue(model.IsQuickPhotos);
			Assert.IsFalse(model.IsComplete);
			PhotoShotPlan plan=model.PlanShot("30");
			Assert.AreEqual(0,plan.MountItemNum);
			Assert.AreEqual("30",plan.ToothNumbers);
			Assert.IsFalse(plan.IsFlipped);
			model.MarkSaved(plan);
			model.MarkSaved(model.PlanShot());
			Assert.AreEqual("2 photos saved",model.GetProgressText());
			Assert.IsFalse(model.SkipForward());
		}

		[TestMethod]
		public void BuildSlots_PhotoKindsOnly_FilledFromTheDocuments() {
			List<MountItem> listMountItems=new List<MountItem> {
				new MountItem { MountItemNum=1,ItemOrder=0,TextShowing="Patient" },//text item
				new MountItem { MountItemNum=2,ItemOrder=1,ToothNumbers="8,9" },
				new MountItem { MountItemNum=3,ItemOrder=2 },
				new MountItem { MountItemNum=4,ItemOrder=3 },//no guide: a radiograph slot
				new MountItem { MountItemNum=5,ItemOrder=-1 },//unmounted
			};
			List<MountItemGuide> listGuides=new List<MountItemGuide> {
				new MountItemGuide { MountItemNum=2,GuideLabel=" Frontal ",SlotKind=MountSlotKind.Intraoral },
				new MountItemGuide { MountItemNum=3,GuideLabel="Profile",SlotKind=MountSlotKind.Extraoral },
				new MountItemGuide { MountItemNum=5,GuideLabel="x",SlotKind=MountSlotKind.Intraoral },
			};
			List<Document> listDocuments=new List<Document> { new Document { MountItemNum=3 },null };
			List<PhotoSlot> listSlots=PhotoSessionModel.BuildSlots(listMountItems,listGuides,listDocuments);
			CollectionAssert.AreEqual(new long[] { 2,3 },listSlots.Select(x => x.MountItemNum).ToArray());
			Assert.AreEqual("Frontal",listSlots[0].GuideLabel);
			Assert.AreEqual("8,9",listSlots[0].ToothNumbers);
			Assert.IsFalse(listSlots[0].IsFilled);
			Assert.IsTrue(listSlots[1].IsFilled);
			Assert.IsTrue(PhotoSessionModel.IsPhotoMount(listGuides));
			Assert.IsFalse(PhotoSessionModel.IsPhotoMount(new[] { new MountItemGuide { SlotKind=MountSlotKind.Radiograph } }));
			Assert.IsFalse(PhotoSessionModel.IsPhotoMount(null));
			PhotoSessionModel model=new PhotoSessionModel(new List<PhotoSlot> { new PhotoSlot { ItemOrder=1,SlotKind=MountSlotKind.Radiograph } },false);
			Assert.IsTrue(model.IsComplete,"Never an X-ray slot: a mount of radiograph slots has nothing to fill.");
		}

		private sealed class FakePhotoStore:IPhotoStore {
			public bool IsImportFailing;
			public bool IsUpdateFailing;
			public readonly List<Document> ListImported=new List<Document>();
			public readonly List<Document> ListUpdated=new List<Document>();
			public long CategoryLast;

			public List<MountDef> GetPhotoMountDefs() {
				return new List<MountDef>();
			}

			public Mount CreateMount(MountDef mountDef,long patNum,long categoryDefNum) {
				throw new NotImplementedException();
			}

			public PhotoMountState GetMountState(long mountNum) {
				return null;
			}

			public Document ImportPhoto(Bitmap bitmap,long categoryDefNum,long patNum) {
				if(IsImportFailing) {
					throw new Exception("The A to Z folder is not reachable.");
				}
				CategoryLast=categoryDefNum;
				Document document=new Document { DocNum=ListImported.Count+1,PatNum=patNum,DocCategory=categoryDefNum };
				ListImported.Add(document);
				return document;
			}

			public void UpdateDocument(Document document,Document documentOld) {
				if(IsUpdateFailing) {
					throw new Exception("Lost the database.");
				}
				ListUpdated.Add(document.Copy());
			}

			public Document GetDocument(long docNum) {
				return null;
			}

			public void MoveToRetake(Document document,long mountNum,string slotLabel,long patNum) {
				throw new NotSupportedException();
			}

			public void DeleteDocument(Document document,long patNum) {
				throw new NotSupportedException();
			}

			public void LogEdit(long patNum,string logText,long docNum) {
			}

			public Document ImportVideo(string pathVideo,long categoryDefNum,long patNum) {
				throw new NotSupportedException();
			}
		}

		[TestMethod]
		public void Saver_PlacesThePhotoInItsSlot_FlippedRotatedWithTeeth() {
			FakePhotoStore store=new FakePhotoStore();
			Bitmap bitmap=new Bitmap(8,6);
			PhotoShotPlan plan=new PhotoShotPlan { MountItemNum=103,IdxSlot=3,IsFlipped=true,DegreesRotated=180,ToothNumbers="2,3" };
			PhotoSaveResult result=PhotoSaver.Save(store,bitmap,plan,patNum:7,categoryDefNum:55);
			Assert.AreEqual("",result.Error);
			Assert.IsTrue(result.IsPlaced);
			Assert.AreEqual(55,store.CategoryLast);
			Document document=store.ListUpdated.Single();
			Assert.AreEqual(103,document.MountItemNum);
			Assert.IsTrue(document.IsFlipped);
			Assert.AreEqual(180,document.DegreesRotated);
			Assert.AreEqual("2,3",document.ToothNumbers);
		}

		[TestMethod]
		public void Saver_QuickPhoto_NoUpdate_AndFailures() {
			FakePhotoStore store=new FakePhotoStore();
			Bitmap bitmap=new Bitmap(8,6);
			PhotoSaveResult result=PhotoSaver.Save(store,bitmap,new PhotoShotPlan(),7,55);
			Assert.IsTrue(result.IsPlaced);
			Assert.AreEqual(0,store.ListUpdated.Count,"A quick photo with nothing to set is not updated.");
			store.IsImportFailing=true;
			result=PhotoSaver.Save(store,bitmap,new PhotoShotPlan { MountItemNum=3 },7,55);
			Assert.IsNull(result.Document);
			StringAssert.Contains(result.Error,"could not be saved");
			store.IsImportFailing=false;
			store.IsUpdateFailing=true;
			result=PhotoSaver.Save(store,bitmap,new PhotoShotPlan { MountItemNum=3 },7,55);
			Assert.IsNotNull(result.Document,"The photo is saved even when it cannot be placed.");
			Assert.IsFalse(result.IsPlaced);
			StringAssert.Contains(result.Error,"not placed");
			Assert.AreEqual("No photo to save.",PhotoSaver.Save(store,null,new PhotoShotPlan(),7,55).Error);
		}

		[TestMethod]
		public void TeethForTheNextShot_OverrideTheSlot_UntilTheSlotChanges() {
			PhotoSessionModel model=new PhotoSessionModel(Intraoral5(),isFlipOnAcquire:false);
			Assert.IsTrue(model.SelectSlot(3));
			Assert.AreEqual("2,3,4",model.GetTeethNext(),"The slot's teeth first.");
			model.SetTeethNext("2,3");
			Assert.AreEqual("2,3",model.PlanShot().ToothNumbers);
			StringAssert.Contains(model.GetGuideText(),"teeth 2,3");
			model.SkipForward();
			model.SkipBack();
			Assert.AreEqual("2,3,4",model.GetTeethNext(),"Another slot drops the teeth set for the last one.");
			model.SetTeethNext("5");
			model.MarkSaved(model.PlanShot(),docNum:44);
			Assert.AreEqual("",model.GetTeethNext(),"The next slot (lower occlusal) has no teeth of its own.");
			PhotoSessionModel modelQuick=PhotoSessionModel.CreateQuickPhotos();
			modelQuick.SetTeethNext("30");
			modelQuick.MarkSaved(modelQuick.PlanShot(),1);
			Assert.AreEqual("30",modelQuick.PlanShot().ToothNumbers,"Quick photos keep the teeth until they are set again.");
			Assert.AreEqual("Quick photos: each photo is saved unmounted, teeth 30.",modelQuick.GetGuideText());
		}

		[TestMethod]
		public void Shots_RetakeEmptiesTheSlotAndMakesItNext() {
			PhotoSessionModel model=new PhotoSessionModel(Intraoral5(),isFlipOnAcquire:false);
			model.MarkSaved(model.PlanShot(),docNum:11);
			model.MarkSaved(model.PlanShot(),docNum:12);
			Assert.AreEqual(2,model.ListShots.Count);
			Assert.AreEqual(12,model.ShotLast.DocNum);
			Assert.AreEqual(2,model.IdxNext);
			PhotoShot shot=model.GetShotInSlot(0);
			Assert.AreEqual(11,shot.DocNum);
			model.RemoveShot(shot);
			Assert.AreEqual(0,model.IdxNext,"The retaken slot is next.");
			Assert.IsFalse(model.ListSlots[0].IsFilled);
			Assert.IsNull(model.GetShotInSlot(0));
			Assert.AreEqual(2,model.CountSaved,"Both were saved.");
			model.MarkSaved(model.PlanShot(),docNum:13);
			Assert.AreEqual(2,model.IdxNext,"After the retake, on with the slots still empty.");
			model.RemoveShot(null);
			model.RemoveShot(new PhotoShot { DocNum=99 });//not of this session: nothing changes
			Assert.AreEqual(2,model.ListShots.Count);
		}

		[TestMethod]
		public void ClickSound_IsAValidShortWav() {
			byte[] arrayBytes=PhotoSounds.MakeClickWav();
			Assert.AreEqual("RIFF",System.Text.Encoding.ASCII.GetString(arrayBytes,0,4));
			Assert.AreEqual("WAVE",System.Text.Encoding.ASCII.GetString(arrayBytes,8,4));
			Assert.AreEqual(arrayBytes.Length-8,BitConverter.ToInt32(arrayBytes,4));
			Assert.IsTrue(arrayBytes.Length<3000,"About 30 ms.");
		}

		[TestMethod]
		public void CameraCategory_TheSettingOnly_NeverTheSelectedOne() {
			//Owner, 2026-12-03: every camera photo goes to the camera photo category; not set, deleted or hidden means ask (0).
			ImagingCapture.UI.ImageCategoryRule imageCategoryRule=new ImagingCapture.UI.ImageCategoryRule(() => new List<ImagingCapture.UI.ImageCategoryItem> {
				new ImagingCapture.UI.ImageCategoryItem(4,"Adults","",false),
				new ImagingCapture.UI.ImageCategoryItem(9,"Photos","",false),
				new ImagingCapture.UI.ImageCategoryItem(12,"Old photos","",true) });
			Assert.AreEqual(9,PhotoSaver.GetCameraCategory(9,imageCategoryRule),"The setting.");
			Assert.AreEqual(0,PhotoSaver.GetCameraCategory(0,imageCategoryRule),"Not set: ask.");
			Assert.AreEqual(0,PhotoSaver.GetCameraCategory(12,imageCategoryRule),"A hidden category counts as not set.");
			Assert.AreEqual(0,PhotoSaver.GetCameraCategory(77,imageCategoryRule),"A deleted category counts as not set.");
			Assert.AreEqual(0,PhotoSaver.GetCameraCategory(9,null));
		}

		[TestMethod]
		public void CameraCategory_ControlImagesNeverUsesTheSelectedCategoryForCameraPhotos() {
			string pathRoot=AppDomain.CurrentDomain.BaseDirectory;
			while(pathRoot!=null && !System.IO.File.Exists(System.IO.Path.Combine(pathRoot,"OpenDental.Local.slnf"))) {
				pathRoot=System.IO.Path.GetDirectoryName(pathRoot);
			}
			Assert.IsNotNull(pathRoot,"The repository root.");
			string source=System.IO.File.ReadAllText(System.IO.Path.Combine(pathRoot,"OpenPmsDental","Main Modules","ControlImages.cs"));
			foreach(string method in new[] { "private void StartCameraSession(","private void formVideo_BitmapCaptured(","private void ToolBarVideo_Click(" }) {
				int idx=source.IndexOf(method,StringComparison.Ordinal);
				Assert.IsTrue(idx>=0,method);
				int idxEnd=source.IndexOf("\n\t\t}",idx,StringComparison.Ordinal);
				string body=source.Substring(idx,idxEnd-idx);
				Assert.IsFalse(body.Contains("GetCurrentCategory()"),method+" must not use the category selected in the image list.");
				Assert.IsTrue(body.Contains("GetCameraCategory"),method+" uses the camera photo category.");
			}
		}
	}
}
