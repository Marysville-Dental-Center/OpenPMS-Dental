// The sharing of images on the OpenPMS API: what its answers become, what is sent for each press, and what the list, the Chart and the schedule say. Made-up answers; no server, no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using ImagingCapture.Photo;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ImageShares;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Procs;
using Task=System.Threading.Tasks.Task;

namespace UiRefreshTests.ImageShares {
	[TestClass]
	public class ApiAnswersTests {
		private static ImageComparison MakeAnswer(string state="Ready") {
			return JsonSerializer.Deserialize<ImageComparison>("{\"ComparisonNum\":41,\"Version\":\"v7\",\"PatNum\":912,\"State\":\""+state+"\",\"SetNum\":7,\"ProcNums\":[5],\"Title\":\"Your upper front tooth\",\"View\":\"Front\",\"Caption\":null,"
				+"\"ShowsDates\":true,\"StartAt\":47,\"AspectRatio\":1.5,\"LinedUpBy\":\"Server\",\"IsSure\":true,\"Fits\":\"Upper\",\"Agreeing\":9,\"Compared\":12,"
				+"\"Before\":{\"DocNum\":58,\"SourceVersion\":\"b1\",\"Label\":\"Before\",\"DateCreated\":null,\"PixelWidth\":4000,\"PixelHeight\":3000,\"Unfilled\":0,\"X\":0.5,\"Y\":0.25,\"Width\":0.8,\"Degrees\":-3.5,\"IsFlipped\":true},"
				+"\"After\":{\"DocNum\":61,\"SourceVersion\":\"a1\",\"Label\":\"After\",\"DateCreated\":null,\"PixelWidth\":6000,\"PixelHeight\":4000,\"Unfilled\":0.01,\"X\":0.52,\"Y\":0.47,\"Width\":0.62,\"Degrees\":4,\"IsFlipped\":false}}",ApiJson.Options)!;
		}

		[TestMethod]
		public void AnAnswer_IsWhatTheWindowShows() {
			Comparison comparison=ApiImageSharing.ToComparison(MakeAnswer());
			Assert.AreEqual(41,comparison.ComparisonNum);
			Assert.AreEqual("v7",comparison.Version);
			Assert.AreEqual(7,comparison.SetNum);
			Assert.AreEqual("Front",comparison.View);
			Assert.AreEqual(ComparisonState.Ready,comparison.State);
			Assert.AreEqual(ComparisonFit.Upper,comparison.Fit);
			Assert.AreEqual(new ComparisonFrame(0.5,0.25,0.8,-3.5,true),comparison.Before.Frame);
			Assert.AreEqual("b1",comparison.Before.SourceVersion);
			Assert.AreEqual("a1",comparison.After.SourceVersion);
			Assert.AreEqual(new Size(6000,4000),comparison.After.SizePicture);
			StringAssert.Contains(ShareTexts.GetHowLinedUp(comparison),"The upper teeth lie on each other.");
			Assert.AreEqual(ComparisonState.ToLookAt,ApiImageSharing.ToComparison(MakeAnswer("SomethingNew")).State,"A word that this program doesn't know is never shared along with others.");
		}

		[TestMethod]
		public void WhatIsSent_HasOnlyWhatItsDoTakes() {
			Comparison comparison=ApiImageSharing.ToComparison(MakeAnswer()).With(x => x.Caption="Your new crown");
			JsonObject ToJson(ShareItem shareItem) {
				return ProcedureCalls.ToBody(ApiImageSharing.ToRequest(912,new[] { shareItem },true))["Items"]![0]!.AsObject();
			}
			void AssertKeys(JsonObject jsonObject,params string[] arrayKeys) {
				CollectionAssert.AreEquivalent(arrayKeys,jsonObject.Select(x => x.Key).ToList(),jsonObject.ToJsonString());
			}
			AssertKeys(ToJson(new ShareItem(ShareDo.Share) { ComparisonNum=41,Version="v7",Caption="" }),"Do","ComparisonNum","Version","Caption");
			AssertKeys(ToJson(new ShareItem(ShareDo.Share) { DocNum=61,SourceVersion="a",Caption="Hello" }),"Do","DocNum","SourceVersion","Caption");
			AssertKeys(ToJson(new ShareItem(ShareDo.Stop) { ShareNum=5 }),"Do","ShareNum");
			AssertKeys(ToJson(new ShareItem(ShareDo.PutAway) { ComparisonNum=41,Version="v7" }),"Do","ComparisonNum","Version");
			JsonObject item=ToJson(new ShareItem(ShareDo.Share) { Comparison=comparison,Caption="Your new crown" });
			AssertKeys(item,"Do","Comparison");//the words of a whole one stand in it
			JsonObject sent=item["Comparison"]!.AsObject();
			Assert.AreEqual("Your new crown",(string?)sent["Caption"]);
			Assert.AreEqual("v7",(string?)sent["Version"]);
			Assert.AreEqual(-3.5m,(decimal)sent["Before"]!["Frame"]!["Degrees"]!);
			Assert.AreEqual("b1",(string?)sent["Before"]!["SourceVersion"]);
			Assert.AreEqual("a1",(string?)sent["After"]!["SourceVersion"]);
			Assert.AreEqual(61,(long)sent["After"]!["DocNum"]!);
		}

		[TestMethod]
		public void WhoCantBeTold_HasTheReason() {
			List<PortalReader> listPortalReaders=ApiImageSharing.ToReaders(new[] { new ImagesModulePortalReadersItem { PatNum=912,CanSignIn=true,NoticeBy="Email" },
				new ImagesModulePortalReadersItem { PatNum=913,CanSignIn=false,NoNotice="NoAddress" } },x => x==912 ? "Ines Demo" : "");
			Assert.AreEqual(NoticeWay.Email,listPortalReaders[0].NoticeWay);
			Assert.AreEqual(NoticeWay.None,listPortalReaders[1].NoticeWay);
			StringAssert.Contains(listPortalReaders[1].NoNotice,"no e-mail address");
			Assert.AreEqual("#913",listPortalReaders[1].Name,"Somebody without a name is not hidden.");
		}

		[TestMethod]
		public void TheList_MarksWhatThePatientSees_AndHasTheFinishedOnesAtItsHead() {
			Comparison front=FakeImageSharing.MakeComparison(41,setNum:7);
			Comparison left=FakeImageSharing.MakeComparison(42,setNum:7,docNumBefore:68);
			Comparison unsure=FakeImageSharing.MakeComparison(43,isSure:false,docNumBefore:78,title:"Your lower teeth");
			BeforeAfterData data=FakeImageSharing.MakeData(front,left,unsure);
			ImageSharesShown imageSharesShown=new ImageSharesShown(new BeforeAfterData(data.Patient,data.Readers,data.Comparisons,new[] { new SharedImage { ShareNum=1,DocNum=100 },new SharedImage { ShareNum=2,MountNum=5,Looks=2 },
				new SharedImage { ShareNum=3,DocNum=101,IsEnded=true },new SharedImage { ShareNum=4,ComparisonNum=41 } }));
			Assert.AreEqual("Shared",imageSharesShown.GetMark(100,0));
			Assert.AreEqual("Seen",imageSharesShown.GetMark(0,5));
			Assert.AreEqual("",imageSharesShown.GetMark(101,0),"It was ended.");
			Assert.AreEqual("",imageSharesShown.GetMark(5,0),"A document is not a mount of the same number.");
			Assert.IsTrue(imageSharesShown.IsShared(58,0),"one side of a before and after that is shared");
			Assert.IsFalse(imageSharesShown.IsShared(68,0));
			//Before a delete or a move: a mount goes with every image in it, and one image of a mount that is shared is missing in what the patient sees.
			CollectionAssert.AreEqual(new long[] { 7,58 },ImageSharesShown.GetLeaving(new long[] { 7,0,58 },0,isWholeMount:true));
			CollectionAssert.AreEqual(new long[] { 7 },ImageSharesShown.GetLeaving(new long[] { 7,0,58 },0,isWholeMount:false));
			CollectionAssert.AreEqual(new long[] { 7,58 },ImageSharesShown.GetLeaving(new long[] { 7,0,58 },-1,isWholeMount:false));
			Assert.IsTrue(imageSharesShown.IsAnyShared(new long[] { 7,58 },77),"a mount with one side of a before and after");
			Assert.IsFalse(imageSharesShown.IsAnyShared(new long[] { 7 },77));
			ImageSharesShown imageSharesShownMount=new ImageSharesShown(FakeImageSharing.MakeData().With(x => x.Shares=new[] { new SharedImage { ShareNum=8,MountNum=77 } }));
			Assert.IsTrue(imageSharesShownMount.IsAnyShared(new long[] { 7 },77),"one image of a mount that is shared");
			Assert.IsTrue(imageSharesShownMount.IsAnyShared(Array.Empty<long>(),77));
			string date=new DateTime(2026,12,15).ToShortDateString();
			CollectionAssert.AreEqual(new[] { (41L,date+": Your upper front tooth (2)","Shared"),(43L,date+": Your lower teeth","To look at") },imageSharesShown.GetAbove());
			Assert.IsNull(BeforeAfterL.GetWithItsSet(data,99,out int _));
			Assert.AreEqual(2,BeforeAfterL.GetWithItsSet(data,42,out int idx)!.Comparisons.Count);
			Assert.AreEqual(1,idx);
		}

		[TestMethod]
		public void TheChartsMenu_SaysWhatIsThere_OrWhatIsMissing() {
			ChartModuleBeforeAndAfterItem Make(string? missing,string? state=null,bool? isShared=null,params long[] arrayNums) {
				return new ChartModuleBeforeAndAfterItem { ProcNum=5,Missing=missing,State=state,IsShared=isShared,ComparisonNums=arrayNums.ToList() };
			}
			Assert.AreEqual("Before and After (ready)...",ShareTexts.GetChartMenu(Make(null,"Ready",null,41)));
			Assert.AreEqual("Before and After (shared)...",ShareTexts.GetChartMenu(Make(null,"Ready",true,41)));
			Assert.AreEqual("Before and After...",ShareTexts.GetChartMenu(Make(null,"ToLookAt",null,41)));
			Assert.AreEqual("Before and After: there is no picture after it yet",ShareTexts.GetChartMenu(Make("After")));
			Assert.AreEqual("Before and After: the pictures did not fit together",ShareTexts.GetChartMenu(Make(null)));
		}

		[TestMethod]
		public void TheBubble_HasALineOnlyWhenSomethingIsReady() {
			Assert.AreEqual("",OpenPmsDental.UI.ControlApptPanel.GetReadyText(0));
			Assert.AreEqual("Before and after: 3 ready",OpenPmsDental.UI.ControlApptPanel.GetReadyText(3));
		}

		[TestMethod]
		public void AServerWithoutTheFeature_IsNeverAskedForAPicture() {
			Assert.IsFalse(ImageShareCalls.IsServed(null));
			ImageShareCalls.FuncIsServedOverride=() => false;
			try {
				Assert.ThrowsExactly<InvalidOperationException>(() => ImageShareCalls.Draw(58,0,"Patient",CancellationToken.None),"It would answer with the file itself, with all that the camera wrote into it.");
			}
			finally {
				ImageShareCalls.FuncIsServedOverride=null;
			}
			Assert.AreEqual("List",new ImagesModuleQuestion(912).MakeCall().Query!.Single().Value);
			Assert.AreEqual("List,Shares",new ImagesModuleQuestion(912,isWithShares:true).MakeCall().Query!.Single().Value);
			Assert.AreNotEqual(new ImagesModuleQuestion(912),new ImagesModuleQuestion(912,isWithShares:true));
		}

		#region The views to take again
		private static ImageViewToTake View(long docNum,string label,long? mountDefNum=null,int? itemOrder=null,bool isFlipped=false,decimal degrees=0) {
			return new ImageViewToTake { DocNum=docNum,Label=label,MountDefNum=mountDefNum,ItemOrder=itemOrder,IsFlipped=isFlipped,DegreesRotated=degrees,DocCategory=5 };
		}

		[TestMethod]
		public async Task EachSlotFindsItsOwnEarlierPhoto() {
			ImageViewToTake[] arrayViews={ View(58,"Front",12,1),View(59,"Right",12,2),View(60,"Chin"),View(61,"Upper",null,null,true,270) };
			PhotoSlot slotSecond=new PhotoSlot { MountItemNum=900,ItemOrder=2,GuideLabel="Right" };
			Assert.AreEqual(59,EarlierPhotosOfViews.Find(arrayViews,slotSecond,12)!.DocNum);
			Assert.IsNull(EarlierPhotosOfViews.Find(arrayViews,slotSecond,13),"another layout");
			Assert.AreEqual(59,EarlierPhotosOfViews.Find(arrayViews,slotSecond,0)!.DocNum,"The layout isn't known: the slot's text says it.");
			Assert.IsNull(EarlierPhotosOfViews.Find(arrayViews,new PhotoSlot { MountItemNum=901,ItemOrder=2,GuideLabel="Left" },0));
			ImageViewToTake[] arrayViewsNoText={ new ImageViewToTake { DocNum=59,MountDefNum=12,ItemOrder=2,Label="" } };
			Assert.IsNull(EarlierPhotosOfViews.Find(arrayViewsNoText,new PhotoSlot { MountItemNum=901,ItemOrder=2,GuideLabel="" },0),"No text says nothing.");
			List<PhotoSlot> listSlots=EarlierPhotosOfViews.ToSlots(arrayViews);
			CollectionAssert.AreEqual(new long[] { -60,-61 },listSlots.Select(x => x.MountItemNum).ToArray(),"Those without a layout, in their order.");
			Assert.AreEqual(61,EarlierPhotosOfViews.Find(arrayViews,listSlots[1],0)!.DocNum);
			int countAsked=0;
			EarlierPhotosOfViews earlierPhotosOfViews=new EarlierPhotosOfViews(x => {
				countAsked++;
				return Task.FromResult<IReadOnlyList<ImageViewToTake>>(arrayViews);
			},(x,y) => Task.FromResult<Image>(new Bitmap(4,3)),12);
			Assert.AreEqual(58,(await earlierPhotosOfViews.GetAsync(new PhotoSlot { MountItemNum=899,ItemOrder=1 },CancellationToken.None))!.DocNum);
			Assert.IsNull(await earlierPhotosOfViews.GetAsync(new PhotoSlot { MountItemNum=902,ItemOrder=7 },CancellationToken.None));
			Assert.AreEqual(1,countAsked,"The views are asked for once.");
		}

		[TestMethod]
		public void ViewsWithoutAMount_AreTakenOneAfterTheOther_AndFiledUnmounted() {
			PhotoSessionModel photoSessionModel=PhotoSessionModel.CreateViews(EarlierPhotosOfViews.ToSlots(new[] { View(60,"Chin"),View(61,"Upper",null,null,true,270),View(62,"Bite",null,null,false,7) }));
			PhotoShotPlan photoShotPlan=photoSessionModel.PlanShot();
			Assert.AreEqual(0,photoShotPlan.MountItemNum,"Its slot is no slot of a mount.");
			Assert.AreEqual(-60,photoShotPlan.SlotNum);
			photoSessionModel.MarkSaved(photoShotPlan,5);
			photoShotPlan=photoSessionModel.PlanShot();
			Assert.AreEqual("Upper",photoShotPlan.GuideLabel);
			Assert.IsTrue(photoShotPlan.IsFlipped,"taken in a mirror, as last time");
			Assert.AreEqual(270,photoShotPlan.DegreesRotated);
			photoSessionModel.MarkSaved(photoShotPlan,6);
			Assert.AreEqual(0,photoSessionModel.PlanShot().DegreesRotated,"A few degrees belonged to the earlier photo alone.");
			photoSessionModel.MarkSaved(photoSessionModel.PlanShot(),7);
			Assert.IsTrue(photoSessionModel.IsComplete);
		}

		[TestMethod]
		public void APhotoKeptOnTheComputer_KeepsTheEarlierOnesNumber() {
			StringAssert.Contains(PhotoQuarantine.BuildSidecar(new PhotoUnsaved { PatNum=912,ViewOfDocNum=58,DateTimeTaken=new DateTime(2026,12,15) }),"ViewOfDocNum=58");
			Assert.IsFalse(PhotoQuarantine.BuildSidecar(new PhotoUnsaved { PatNum=912,DateTimeTaken=new DateTime(2026,12,15) }).Contains("ViewOfDocNum"));
		}
		#endregion

		///<summary>The server was away when the camera was opened: the next view asks again.</summary>
		[TestMethod]
		public async Task EarlierPhotos_AreAskedForAgain_AfterAFailure() {
			int count=0;
			EarlierPhotosOfViews earlierPhotosOfViews=new EarlierPhotosOfViews(x => ++count==1 ? Task.FromException<IReadOnlyList<ImageViewToTake>>(new InvalidOperationException("away"))
				: Task.FromResult<IReadOnlyList<ImageViewToTake>>(new[] { new ImageViewToTake { DocNum=59 } }),(x,y) => Task.FromResult<System.Drawing.Image>(FakeImageSharing.DrawSmile(false)),0);
			PhotoSlot photoSlot=new PhotoSlot { MountItemNum=-59 };
			await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => earlierPhotosOfViews.GetAsync(photoSlot,System.Threading.CancellationToken.None));
			Assert.AreEqual(59,(await earlierPhotosOfViews.GetAsync(photoSlot,System.Threading.CancellationToken.None))!.DocNum);
			await earlierPhotosOfViews.GetAsync(photoSlot,System.Threading.CancellationToken.None);
			Assert.AreEqual(2,count,"Once it is there it is not asked for at every view.");
		}
	}
}
