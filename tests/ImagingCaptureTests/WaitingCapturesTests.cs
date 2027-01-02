// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 4.2 and section 11): X-rays and photos filed through the OpenPMS API: a series that goes on while the server is away, an answer
// that is lost, a slot that was filled meanwhile, a refusal, a sign-off: every image is in the chart once or kept on this computer, none is lost and none is there twice. No
// database, no device and no server: FilingStore stands in for the API. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using ImagingCapture.Photo;
using ImagingCapture.Recovery;
using ImagingCapture.Save;
using ImagingCapture.Session;
using ImagingDeviceManager.Capture;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace ImagingCapture.Tests {
	///<summary>The API as its specification says it files captures: once for each key, whatever is sent again. Every direct write fails the test.</summary>
	internal sealed class FilingStore:FakeSessionRadiographStore,ICaptureFilingStore {
		public readonly Dictionary<Guid,CaptureToFile> DictStored=new Dictionary<Guid,CaptureToFile>();
		public readonly List<Guid> ListKeysSent=new List<Guid>();
		public readonly HashSet<long> HashSetSlotsTaken=new HashSet<long>();
		public readonly List<string> ListDiscarded=new List<string>();
		private readonly Dictionary<Guid,CaptureFiled> _dictFiled=new Dictionary<Guid,CaptureFiled>();
		///<summary>No request reaches it.</summary>
		public bool IsAway;
		///<summary>This many of the next requests are done and their answers lost.</summary>
		public int CountAnswersToLose;
		///<summary>Not null: the next request is refused with this code.</summary>
		public string CodeRefused;
		///<summary>Not null: the next request ends in this, which is no answer of the API.</summary>
		public Exception ExceptionOther;
		///<summary>A server that gives an image in a slot the slot's teeth and rotation, whatever is sent.</summary>
		public bool IsSlotDeciding;
		///<summary>As the server does it: a description that is sent with an image beside its slot is the image's; without one it is named by its slot.</summary>
		public bool IsDescriptionTaken;
		///<summary>Not 0: the patients were merged into this one, whom CaptureSaves.File files for then.</summary>
		public long PatNumKept;
		public string NameOfKept;
		private long _docNumNext=2000;

		public FilingStore() {
			ThrowOn="Import|InsertMountItem|UpdateDocument|DeleteDocument|DeleteMountItem|UpdateMount|MakeLogEntry|InsertPair";
		}

		public bool IsRouted => true;

		public CaptureFiled FileCapture(CaptureToFile captureToFile) {
			if(IsAway) {
				throw new ApiUnavailableException("fileCapture","The OpenPMS API cannot be reached.");
			}
			if(ExceptionOther!=null) {
				Exception exception=ExceptionOther;
				ExceptionOther=null;
				throw exception;
			}
			ListKeysSent.Add(captureToFile.CaptureKey);
			if(CodeRefused!=null) {
				string code=CodeRefused;
				CodeRefused=null;
				throw ImagesCalls.MakeRefused(ApiOperations.FileCapture,409,code,"Refused: "+code);
			}
			CaptureFiled captureFiled;
			if(_dictFiled.TryGetValue(captureToFile.CaptureKey,out captureFiled)) {
				return new CaptureFiled { Document=captureFiled.Document.Copy(),MountItem=captureFiled.MountItem,IsRepeated=true };
			}
			if(!captureToFile.IsExtra && captureToFile.MountItemNum!=0 && !HashSetSlotsTaken.Add(captureToFile.MountItemNum)) {
				throw ImagesCalls.MakeRefused(ApiOperations.FileCapture,409,"slot_taken","The slot has an image.");
			}
			Document document=new Document { DocNum=_docNumNext++,PatNum=PatNumKept!=0 ? PatNumKept : captureToFile.PatNum,DocCategory=captureToFile.ListImages.Last().DocCategory,DateCreated=captureToFile.DateCreated,
				Description=captureToFile.IsExtra && captureToFile.MountItemNum!=0 && !(IsDescriptionTaken && captureToFile.Description!="") ? "Recovered: slot" : captureToFile.Description,ToothNumbers=captureToFile.ToothNumbers,
				FileName="Stored"+captureToFile.ListImages.Last().Extension,ImgType=captureToFile.ImgType,IsFlipped=captureToFile.IsFlipped };
			if(IsSlotDeciding && captureToFile.MountItemNum!=0) {
				document.ToothNumbers="3";
			}
			else if(captureToFile.IsOwnTeethAndRotation) {
				document.DegreesRotated=captureToFile.DegreesRotated;
			}
			MountItem mountItem=null;
			if(captureToFile.MountNum!=0) {
				mountItem=captureToFile.IsExtra ? new MountItem { MountItemNum=8000+document.DocNum,MountNum=captureToFile.MountNum,ItemOrder=-1 }
					: new MountItem { MountItemNum=captureToFile.MountItemNum,MountNum=captureToFile.MountNum,ItemOrder=(int)(captureToFile.MountItemNum-100) };
				document.MountItemNum=mountItem.MountItemNum;
			}
			_dictFiled[captureToFile.CaptureKey]=new CaptureFiled { Document=document,MountItem=mountItem,NameOfKept=NameOfKept };
			DictStored[captureToFile.CaptureKey]=captureToFile;
			if(CountAnswersToLose>0) {
				CountAnswersToLose--;
				throw new ApiUnavailableException("fileCapture","The answer did not come.");
			}
			return new CaptureFiled { Document=document.Copy(),MountItem=mountItem,NameOfKept=NameOfKept };
		}

		public MountItem RetakeImage(Document document,long mountNum,Guid sessionGuid) {
			if(IsAway) {
				throw new ApiUnavailableException("retakeMountImage","The OpenPMS API cannot be reached.");
			}
			HashSetSlotsTaken.Remove(document.MountItemNum);
			document.MountItemNum=9000+document.DocNum;
			document.Description="Retake: slot";
			return new MountItem { MountItemNum=document.MountItemNum,MountNum=mountNum,ItemOrder=-1 };
		}

		public void SetSlotRotation(long mountItemNum,long mountDefNum,int degreesRotated) {
		}

		public void LogDiscarded(long patNum,DateTime receivedAt,string text) {
			ListDiscarded.Add(patNum+"|"+text);
		}
	}

	[TestClass]
	public class WaitingCapturesTests {
		private const long _userNum=9;

		#region The session
		private static CaptureControllerHarness Session(FilingStore filingStore,int countSlots=3) {
			CaptureControllerHarness harness=new CaptureControllerHarness(countSlots) { RadiographStore=filingStore };
			harness.Started();
			return harness;
		}

		[TestMethod]
		public void AnXray_IsFiledInItsSlot_InOneSave_WithItsProviderAndItsLogLine() {
			FilingStore filingStore=new FilingStore();
			CaptureControllerHarness harness=Session(filingStore);
			harness.Expose();
			CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
			Assert.AreEqual("55 7 101 False 4 12",captureToFile.PatNum+" "+captureToFile.MountNum+" "+captureToFile.MountItemNum+" "+captureToFile.IsExtra+" "+captureToFile.ProvNum
				+" "+captureToFile.ImagingDeviceNum);
			Assert.AreEqual("Single .png 20",captureToFile.ListImages.Single().Role+" "+captureToFile.ListImages.Single().Extension+" "+captureToFile.ListImages.Single().DocCategory);
			Assert.AreNotEqual("",captureToFile.LogText);
			Assert.IsNull(captureToFile.Recovery);
			Assert.AreEqual(2000,harness.Controller.LastSavedDocument.DocNum);
			Assert.AreEqual(0,harness.Twain.ListQuarantined.Count);
		}

		///<summary>An image that is not whole waits like the others, and staff are told at once, not only when it is stored.</summary>
		[TestMethod]
		public void WhileTheServerIsAway_AnIncompleteImageSaysSoAtOnce() {
			CaptureControllerHarness harness=Session(new FilingStore { IsAway=true });
			harness.Image(actionConfigure:image => {
				image.IncompleteText="This image is incomplete: 50% of it is missing.";
				image.CountRowsMissing=2;
			});
			Assert.AreEqual(1,harness.Controller.CountWaiting);
			StringAssert.Contains(harness.Controller.NoticeText,"50% of it is missing. "+RadiographSavePlanner.IncompleteAdvice);
			StringAssert.Contains(harness.Controller.NoticeText,CaptureSessionText.WaitingNotice);
			Assert.AreEqual(CaptureSessionText.WaitingToBeSaved+CaptureSessionText.SavedIncomplete,harness.Controller.IndicatorText);
			Assert.AreEqual(RadiographSavePlanner.IncompleteDescription,harness.Controller.LastSavedDocument.Description);
		}

		///<summary>Owner, 2026-12-22: while the server is away the series goes on; each image waits on this computer, and its slot shows it. When they are filed, by themselves,
		///the slots have the stored images.</summary>
		[TestMethod]
		public void WhileTheServerIsAway_TheSeriesGoesOn_AndEveryImageIsFiledOnceWhenItIsBack() {
			FilingStore filingStore=new FilingStore { IsAway=true };
			CaptureControllerHarness harness=Session(filingStore);
			harness.Expose();
			harness.Expose();
			Assert.AreEqual(2,harness.Controller.CountWaiting);
			Assert.AreEqual("",harness.Controller.RedStripText,"No red strip, no pause.");
			Assert.AreEqual(CaptureSessionPhase.Enabled,harness.Controller.Phase);
			Assert.AreEqual(103,harness.LastRecord.MountItemTarget.MountItemNum,"The next slot is the third.");
			Assert.AreEqual(2,harness.Twain.ListQuarantined.Count);
			Assert.IsTrue(harness.Twain.ListQuarantined.All(x => x.Image.SidecarFields.Any(y => y.Key==CaptureSidecarKeys.Waiting && y.Value=="1")));
			Assert.IsTrue(CaptureSessionController.IsStillWaiting(harness.Controller.LastSavedDocument));
			//The server is back: what the sender does for each.
			filingStore.IsAway=false;
			Document documentWaiting=harness.Controller.LastSavedDocument;
			foreach(FakeQuarantineCall call in harness.Twain.ListQuarantined) {
				Guid captureKey=CaptureKeys.Of(harness.Setup.SessionGuid,call.Image);
				CaptureFiled captureFiled=filingStore.FileCapture(new CaptureToFile { CaptureKey=captureKey,PatNum=55,MountNum=7,
					MountItemNum=101+harness.Twain.ListQuarantined.IndexOf(call),ListImages={ new CaptureImage { Extension=".png",DocCategory=20 } } });
				Assert.IsTrue(harness.Controller.OnWaitingSettled(captureKey,new CaptureFilingResult { IsDone=true,Document=captureFiled.Document,PatNum=55 }));
			}
			Assert.AreEqual(0,harness.Controller.CountWaiting);
			Assert.AreSame(documentWaiting,harness.Controller.LastSavedDocument,"The preview and the slot show the same image, stored now.");
			Assert.AreEqual(2001,documentWaiting.DocNum);
			Assert.AreEqual(2,filingStore.DictStored.Count);
			Assert.IsFalse(harness.Controller.OnWaitingSettled(Guid.NewGuid(),new CaptureFilingResult { IsDone=true }),"another session's");
		}

		///<summary>What staff at the chair can do while the server is away and there is no mount to take the X-rays into: single images, which wait and are filed.</summary>
		[TestMethod]
		public void WhileTheServerIsAway_SingleImagesCanBeTaken_AndWait() {
			FilingStore filingStore=new FilingStore { IsAway=true };
			CaptureControllerHarness harness=Session(filingStore,countSlots:0);
			harness.Expose();
			Assert.AreEqual(1,harness.Controller.CountWaiting);
			Assert.AreEqual("",harness.Controller.RedStripText);
			Assert.IsTrue(harness.Twain.ListQuarantined.Single().Image.SidecarFields.Any(x => x.Key==CaptureSidecarKeys.Waiting && x.Value=="1"));
		}

		[TestMethod]
		public void AnImageThatWaits_CannotBeRetakenOrTurned_AndOneThatIsRefusedLeavesItsSlot() {
			FilingStore filingStore=new FilingStore { IsAway=true };
			CaptureControllerHarness harness=Session(filingStore);
			harness.Expose();
			Assert.IsFalse(harness.Execute(CaptureSessionAction.Retake));
			StringAssert.Contains(harness.Controller.RedStripText,CaptureSessionText.StillWaiting);
			Assert.IsFalse(harness.Execute(CaptureSessionAction.Rotate));
			Guid captureKey=CaptureKeys.Of(harness.Setup.SessionGuid,harness.Twain.ListQuarantined.Single().Image);
			Assert.IsTrue(harness.Controller.OnWaitingSettled(captureKey,new CaptureFilingResult { Error="The patient was deleted." }));
			StringAssert.Contains(harness.Controller.NoticeText,"The patient was deleted.");
			Assert.IsTrue(harness.Controller.IsMountEmpty);
		}

		///<summary>The image could not be kept for later: then it is a failed save as always, and the session pauses.</summary>
		[TestMethod]
		public void WhatCannotBeKeptToWait_PausesTheSession() {
			FilingStore filingStore=new FilingStore { IsAway=true };
			CaptureControllerHarness harness=Session(filingStore);
			harness.Twain.QuarantineError="The disk is full.";
			harness.Expose();
			Assert.AreEqual(0,harness.Controller.CountWaiting);
			StringAssert.Contains(harness.Controller.RedStripText,"The disk is full.");
		}

		[TestMethod]
		public void ARefusal_IsForStaff_AsEveryFailedSave() {
			FilingStore filingStore=new FilingStore { CodeRefused="patient_deleted" };
			CaptureControllerHarness harness=Session(filingStore);
			harness.Expose();
			StringAssert.Contains(harness.Controller.RedStripText,"patient_deleted");
			Assert.AreEqual(1,harness.Twain.ListQuarantined.Count);
			Assert.AreEqual("0",harness.Twain.ListQuarantined[0].Image.SidecarFields.Single(x => x.Key==CaptureSidecarKeys.Waiting).Value,"Counted with the images that are not in the charts.");
		}

		///<summary>Another computer filled the slot: the image is beside it, unmounted, and the next one goes on to the next slot.</summary>
		[TestMethod]
		public void ASlotThatWasFilledMeanwhile_KeepsItsImage() {
			FilingStore filingStore=new FilingStore();
			filingStore.HashSetSlotsTaken.Add(101);
			CaptureControllerHarness harness=Session(filingStore);
			harness.Store.DictDocumentsByMountItem[101]=new Document { DocNum=77,MountItemNum=101 };
			harness.Expose();
			CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
			Assert.AreEqual("True 101",captureToFile.IsExtra+" "+captureToFile.MountItemNum,"with the slot it was meant for");
			Assert.AreEqual(2,filingStore.ListKeysSent.Count);
			Assert.AreEqual(1,filingStore.ListKeysSent.Distinct().Count());
			Assert.AreEqual("",harness.Controller.RedStripText);
			harness.Expose();
			Assert.AreEqual(102,filingStore.DictStored.Values.Last().MountItemNum);
		}

		[TestMethod]
		public void Retake_IsOneSave_AndTheSlotIsNext() {
			FilingStore filingStore=new FilingStore();
			CaptureControllerHarness harness=Session(filingStore);
			harness.Expose();
			Assert.IsTrue(harness.Execute(CaptureSessionAction.Retake));
			Assert.AreEqual(0,harness.Store.GetLogs(EnumPermType.ImageEdit).Count,"The API logs it.");
			Assert.AreEqual(1,harness.Controller.CountRetakes);
			filingStore.IsAway=true;
			Assert.IsFalse(harness.Execute(CaptureSessionAction.Retake));
		}
		#endregion The session

		#region The sender
		private static RecoveryHarness Kept(FilingStore filingStore) {
			return new RecoveryHarness { RadiographStore=filingStore };
		}

		private static CaptureFileEntry Keep(RecoveryHarness harness,int enableId,long takenByUserNum=_userNum,bool isWaiting=true,int slot=3) {
			Dictionary<string,string> dictFields=RecoveryFiles.SessionFields(captureId:"cap-"+enableId);
			dictFields["EnableId"]=enableId.ToString();
			dictFields[CaptureSidecarKeys.IndexInEnable]="1";
			dictFields[CaptureSidecarKeys.MountItemNum]=(100+slot).ToString();
			dictFields[CaptureSidecarKeys.SlotItemOrder]=slot.ToString();
			dictFields[CaptureSidecarKeys.TakenByUserNum]=takenByUserNum.ToString();
			if(isWaiting) {
				dictFields[CaptureSidecarKeys.Waiting]="1";
			}
			return harness.Files.Quarantine(dictFields,new DateTime(2026,10,31,10,0,enableId));
		}

		private static List<WaitingSettled> Send(RecoveryHarness harness,Func<long> funcGetUserNum=null,Action actionCheckUsable=null) {
			return new WaitingCaptures(harness.Services,new PhotoFilingStore((FilingStore)harness.RadiographStore),Path.Combine(harness.Files.Folder,"Photos"),
				funcGetUserNum??(() => _userNum),actionCheckUsable).Send();
		}

		///<summary>As after the program was killed in the middle of a series and started again: all of them are in their slots, in their order, none twice.</summary>
		[TestMethod]
		public void WhatWaits_IsFiledInItsSlots_ByThePersonWhoTookIt_WithoutARecovery() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				for(int k=1;k<=3;k++) {
					Keep(harness,k,slot:k);
				}
				List<WaitingSettled> listSettled=Send(harness);
				Assert.AreEqual(3,listSettled.Count(x => x.IsFiled && x.PatNum==42 && x.MountNum==7));
				CollectionAssert.AreEqual(new long[] { 101,102,103 },filingStore.DictStored.Values.Select(x => x.MountItemNum).ToArray());
				Assert.IsTrue(filingStore.DictStored.Values.All(x => x.Recovery==null));
				Assert.AreEqual(0,harness.Files.CountQuarantineFiles(),"None is an unassigned capture any more.");
				Assert.AreEqual(0,harness.Store.ListLogEntries.Count,"The API logs them.");
				Assert.AreEqual(0,Send(harness).Count);
			}
		}

		[TestMethod]
		public void WhileTheServerIsAway_NothingIsLost_AndTheOthersAreNotTried() {
			FilingStore filingStore=new FilingStore { IsAway=true };
			using(RecoveryHarness harness=Kept(filingStore)) {
				Keep(harness,1,slot:1);
				Keep(harness,2,slot:2);
				Assert.AreEqual(0,Send(harness).Count);
				Assert.AreEqual(2,harness.Files.Store.ListQuarantine().Count(x => x.IsWaiting));
				Assert.AreEqual(0,filingStore.ListKeysSent.Count);
			}
		}

		///<summary>A computer that was left on overnight: its session has timed out, and none is opened before somebody uses it. That is no refusal of the image.</summary>
		[TestMethod]
		public void WhileTheSessionHasTimedOut_ItWaitsOn() {
			FilingStore filingStore=new FilingStore { ExceptionOther=new ApiException("createAuthSession",401,ApiSession.CodeTimedOut,"",ApiSession.MessageTimedOut) };
			using(RecoveryHarness harness=Kept(filingStore)) {
				Keep(harness,1);
				Assert.AreEqual(0,Send(harness).Count);
				Assert.IsTrue(harness.Files.Store.ListQuarantine().Single().IsWaiting);
				Assert.IsTrue(Send(harness).Single().IsFiled);
			}
		}

		///<summary>The timer that sends comes every 30 seconds on every computer: whether images can be saved is asked only when one waits, and one that waits stays as it is when they can't.</summary>
		[TestMethod]
		public void WhetherImagesCanBeSaved_IsAskedOnlyWhenOneWaits_AndNothingChangesWhenTheyCannot() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				int countAsked=0;
				Action actionCheckUsable=() => {
					countAsked++;
					throw new ApiException("createAuthSession",401,"session_ended","",ApiSession.MessageEnded);
				};
				Keep(harness,1,takenByUserNum:_userNum+1);
				Keep(harness,2,isWaiting:false);
				Assert.AreEqual(0,Send(harness,actionCheckUsable:actionCheckUsable).Count);
				Assert.AreEqual(0,countAsked);
				Keep(harness,3);
				Assert.ThrowsExactly<ApiException>(() => Send(harness,actionCheckUsable:actionCheckUsable));
				Assert.AreEqual(1,countAsked);
				Assert.AreEqual(2,harness.Files.Store.ListQuarantine().Count(x => x.IsWaiting));
				Assert.AreEqual(0,filingStore.ListKeysSent.Count);
			}
		}

		///<summary>Filed, and the answer lost: sent again it is the same image. Its slot is taken by itself, which is no reason to file it beside.</summary>
		[TestMethod]
		public void AfterALostAnswer_ItIsFoundAndNotFiledAgain() {
			FilingStore filingStore=new FilingStore { CountAnswersToLose=1 };
			using(RecoveryHarness harness=Kept(filingStore)) {
				CaptureFileEntry entry=Keep(harness,1);
				Assert.AreEqual(0,Send(harness).Count);
				Assert.AreEqual(1,filingStore.DictStored.Count);
				harness.Store.DictSlotDocuments[103]=new Document { DocNum=2000,MountItemNum=103,PatNum=42,DateCreated=entry.ReceivedAt };
				Assert.AreEqual(0,filingStore.CountPearl);
				Assert.IsTrue(Send(harness).Single().IsFiled);
				Assert.AreEqual(1,filingStore.DictStored.Count);
				Assert.AreEqual(0,harness.Files.CountQuarantineFiles());
				Assert.AreEqual(1,filingStore.CountPearl,"In a category for automatic analysis it is sent, now that it is known to be stored.");
			}
		}

		[TestMethod]
		public void ARefusedOne_WaitsNoMore_AndTheNextIsFiled() {
			FilingStore filingStore=new FilingStore { CodeRefused="category_invalid" };
			using(RecoveryHarness harness=Kept(filingStore)) {
				Keep(harness,1,slot:1);
				Keep(harness,2,slot:2);
				List<WaitingSettled> listSettled=Send(harness);
				Assert.AreEqual("False True",string.Join(" ",listSettled.Select(x => x.IsFiled)));
				StringAssert.Contains(listSettled[0].Error,"category_invalid");
				CaptureFileEntry entry=harness.Files.Store.ListQuarantine().Single();
				Assert.IsFalse(entry.IsWaiting);
				StringAssert.Contains(entry.Reason,"category_invalid");
			}
		}

		private static List<ImageNotInChart> ListNotInChart(RecoveryHarness harness) {
			return ImageNotInChart.List(harness.Files.Store,Path.Combine(harness.Files.Folder,"Photos"));
		}

		///<summary>Who signs out hears of their own images that wait; who signs in, of all of them.</summary>
		[TestMethod]
		public void WhoSignsOutOrIn_HearsOfTheImagesThatAreNotInTheCharts() {
			using(RecoveryHarness harness=Kept(new FilingStore { CodeRefused="patient_deleted" })) {
				ImagesNotInChartText Text(long userNum) => new ImagesNotInChartText(ListNotInChart(harness),userNum);
				harness.Files.Quarantine(RecoveryFiles.SessionFields(captureId:"cap-other"),new DateTime(2026,10,31,9,0,0));//an unassigned capture for another reason
				Assert.AreEqual("",Text(_userNum).GetSignOut()+Text(_userNum).GetSignIn());
				Keep(harness,1,slot:1);
				StringAssert.StartsWith(Text(_userNum).GetSignOut(),"1 image that you took on this computer is not in the patient's chart yet");
				Assert.AreEqual("",Text(10).GetSignOut(),"Another user's are not theirs to wait for.");
				Keep(harness,2,slot:2);
				Keep(harness,3,takenByUserNum:10,slot:3);
				StringAssert.StartsWith(Text(_userNum).GetSignOut(),"2 images that you took");
				string text=Text(_userNum).GetSignIn();
				StringAssert.StartsWith(text,"3 images that were taken on this computer are not in the patients' charts.");
				StringAssert.Contains(text,"while you stay signed in here: 2");
				StringAssert.Contains(text,"Camera, Unsaved photos: 1");
				Assert.IsFalse(text.Contains("Doe"),"No patient's name.");
				Send(harness);//the first is refused, the second is filed
				text=Text(_userNum).GetSignIn();
				StringAssert.StartsWith(text,"2 images that were taken");
				Assert.IsFalse(text.Contains("while you stay"));
				Assert.AreEqual("",Text(_userNum).GetSignOut());
			}
		}

		///<summary>On a remote desktop each program knows only its own user, and all of them have the same folders: what waits counts once it waited at the heartbeat before, and what was refused at once.
		///Nobody is signed in here and no API address is set: the heartbeat must not fail for the practice's time zone, which is not known then.</summary>
		[TestMethod]
		public void TheHeartbeat_CountsWhatWasRefused_AndWhatNobodySends() {
			using(RecoveryHarness harness=Kept(new FilingStore { CodeRefused="patient_deleted" })) {
				ImagesNotTakenCounter imagesNotTakenCounter=new ImagesNotTakenCounter { IsServed=true };
				string Beat(bool isAnswered=true) {
					string textBeat=imagesNotTakenCounter.Make(ListNotInChart(harness)) is OpenPmsDentalBusiness.Api.RecordComputerHeartbeatRequestImagesNotTaken imagesNotTaken
						? "Count "+imagesNotTaken.Count+", PatNums "+string.Join(",",imagesNotTaken.PatNums!)+", Oldest "+imagesNotTaken.Oldest?.ToString("yyyy-MM-dd") : "";
					if(isAnswered) {
						imagesNotTakenCounter.Answered();
					}
					return textBeat;
				}
				const string NONE="Count 0, PatNums , Oldest ";
				Assert.AreEqual(NONE,Beat(isAnswered:false));
				Assert.AreEqual(NONE,Beat(),"Again, as nobody answered.");
				Assert.AreEqual("",Beat(),"Said once.");
				Keep(harness,1,slot:1);
				Assert.AreEqual("",Beat(isAnswered:false));
				Assert.AreEqual("",Beat(),"The server was away until now: whoever took it sends it.");
				string text=Beat();
				Assert.IsTrue(text=="Count 1, PatNums 42, Oldest 2026-10-31",text);
				Keep(harness,2,slot:2);
				Assert.IsTrue(Beat().StartsWith("Count 1,"),"It waits for the first time.");
				Send(harness);//the first is refused, the second is filed
				Assert.IsTrue(Beat().StartsWith("Count 1, PatNums 42,"));
				harness.Filer.Assign(harness.Files.Store.ListQuarantine().Single(),0,0);
				Assert.AreEqual(NONE,Beat(),"The alert ends.");
				Assert.AreEqual("",Beat());
			}
		}

		///<summary>Nobody's image is filed in the name of a person who is not signed in: it is an unassigned capture, and who files it is named with who took it.</summary>
		[TestMethod]
		public void AfterASignOff_ItIsForStaff_WhoFileItUnderTheSameKey_AsARecovery() {
			FilingStore filingStore=new FilingStore { CountAnswersToLose=1 };
			using(RecoveryHarness harness=Kept(filingStore)) {
				CaptureFileEntry entry=Keep(harness,1);
				Assert.AreEqual(0,Send(harness,() => 10).Count,"another user");
				Assert.AreEqual(0,Send(harness,() => 0).Count,"nobody");
				Assert.AreEqual(0,filingStore.ListKeysSent.Count);
				CaptureFilingResult result=harness.Filer.Assign(entry,0,0);
				Assert.IsFalse(result.IsDone);
				Assert.IsTrue(result.IsStillWaiting,"The answer was lost.");
				result=harness.Filer.Assign(entry,0,0);
				Assert.IsTrue(result.IsDone,result.Error);
				CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
				Assert.AreEqual("Assigned 9",captureToFile.Recovery.Kind+" "+captureToFile.Recovery.TakenByUserNum);
				Assert.IsFalse(captureToFile.Recovery.Text.Contains("Doe"),"No patient's name in the log.");
				Assert.AreEqual(0,harness.Store.ListLogEntries.Count);
			}
		}

		///<summary>Signed off while it sends: it stops at once.</summary>
		[TestMethod]
		public void ASignOffInTheMiddle_LeavesTheRestForStaff() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				Keep(harness,1,slot:1);
				Keep(harness,2,slot:2);
				int countAsked=0;
				Assert.AreEqual(1,Send(harness,() => ++countAsked<=2 ? _userNum : 0).Count);
				Assert.AreEqual(1,harness.Files.Store.ListQuarantine().Count);
			}
		}

		///<summary>A 16-bit image that could only be filed as its 8-bit copy now is never filed so by itself: somebody has to see that first.</summary>
		[TestMethod]
		public void A16BitImage_IsNotFiledAsItsCopyByItself() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				Dictionary<string,string> dictFields=RecoveryFiles.SessionFields();
				dictFields["EnableId"]="1";
				dictFields[CaptureSidecarKeys.TakenByUserNum]=_userNum.ToString();
				dictFields[CaptureSidecarKeys.Waiting]="1";
				harness.Files.Quarantine16(dictFields,new DateTime(2026,10,31,10,0,1));
				Assert.IsFalse(Send(harness).Single().IsFiled);
				Assert.AreEqual(0,filingStore.ListKeysSent.Count);
				Assert.AreEqual(1,harness.Files.CountQuarantineFiles());
			}
		}

		///<summary>Whether a 16-bit image may be filed as it is, is asked of the API too. No answer to that is no refusal: it waits on, and is not left for staff.</summary>
		[TestMethod]
		public void A16BitImage_WhoseTestCaptureCannotBeRead_WaitsOn() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				Dictionary<string,string> dictFields=RecoveryFiles.SessionFieldsWithDriver();
				dictFields["EnableId"]="1";
				dictFields[CaptureSidecarKeys.TakenByUserNum]=_userNum.ToString();
				dictFields[CaptureSidecarKeys.Waiting]="1";
				harness.Files.Quarantine16(dictFields,new DateTime(2026,10,31,10,0,1));
				harness.Store.ExceptionSetupLogs=new ApiUnavailableException("getImagingDeviceSettings","The OpenPMS API cannot be reached.");
				Assert.AreEqual(0,Send(harness).Count);
				Assert.IsTrue(harness.Files.Store.ListQuarantine().Single().IsWaiting);
				harness.Store.ExceptionSetupLogs=new InvalidOperationException("Another failure.");
				Assert.IsFalse(Send(harness).Single().IsFiled,"Anything else needs a person.");
				Assert.IsFalse(harness.Files.Store.ListQuarantine().Single().IsWaiting);
				Assert.AreEqual(0,filingStore.ListKeysSent.Count);
			}
		}

		///<summary>A redelivered image that nobody confirmed can go to the patient its old notes name, with Reassign: its patient was not known until then, so it comes from nobody,
		///and the API does not take it for a move to the same patient.</summary>
		[TestMethod]
		public void AnUnconfirmedImage_GoesToThePatientItsNotesName() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				foreach((Patient patient,string expected) in new[] { (harness.PatientJane,"42 0"),(harness.PatientJohn,"77 42") }) {
					filingStore.DictStored.Clear();
					Dictionary<string,string> dictFields=RecoveryFiles.SessionFields(captureId:"cap-"+patient.PatNum);
					dictFields["EnableId"]=patient.PatNum.ToString();
					dictFields[CaptureSidecarKeys.TakenByUserNum]=_userNum.ToString();
					dictFields["Redelivered"]="1";
					CaptureFileEntry entry=harness.Files.Quarantine(dictFields,new DateTime(2026,10,31,10,0,(int)(patient.PatNum%60)));
					Assert.IsTrue(CaptureRecoveryFiler.IsRedeliveredUnconfirmed(entry) && !entry.IsPatientUnknown);
					CaptureFilingResult result=harness.Filer.Reassign(entry,patient,"Found on the sensor.",20);
					Assert.IsTrue(result.IsDone,result.Error);
					CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
					Assert.AreEqual(expected,captureToFile.PatNum+" "+captureToFile.Recovery.PatNumFrom);
				}
			}
		}

		///<summary>Without the OpenPMS API staff are told to reassign it; through it the image is filed for the patient whose chart was kept, nobody is asked first, and staff read where it is.</summary>
		[TestMethod]
		public void AMergedPatientsImage_IsFiledInTheChartThatWasKept_AndStaffAreTold() {
			using(RecoveryHarness harness=Kept(new FilingStore { PatNumKept=43,NameOfKept="Sampleton, Anna" })) {
				harness.Store.DictPatients[42].PatStatus=PatientStatus.Archived;
				harness.Store.DictMergedInto[42]=43;//what the database would say
				CaptureFilingResult result=harness.Filer.Assign(Keep(harness,1),0,0);
				Assert.IsTrue(result.IsDone,result.Error);
				Assert.AreEqual(43,result.PatNum);
				Assert.AreEqual("This patient was merged into another chart. The image is in the chart of Sampleton, Anna.",result.MergedText);
				Assert.IsFalse(result.ListWarnings.Any(x => x.Contains("Sampleton")),"The warnings go into the log.");
			}
			using(RecoveryHarness harness=Kept(new FilingStore())) {
				CaptureFilingResult result=harness.Filer.Assign(Keep(harness,1),0,0);
				Assert.IsTrue(result.IsDone,result.Error);
				Assert.AreEqual("",result.MergedText);
			}
			using(Bitmap bitmap=new Bitmap(4,3)) {
				PhotoSaveResult result=PhotoSaver.Save(new PhotoFilingStore(new FilingStore { PatNumKept=43 }),bitmap,new PhotoShotPlan(),42,30);
				Assert.AreEqual(43,result.Document.PatNum);
				Assert.AreEqual("This patient was merged into another chart. The image is in the chart that was kept.",result.Error,"A name that the user may not see is not told.");
			}
		}

		[TestMethod]
		public void Reassign_And_Discard_AreLoggedByTheApi() {
			FilingStore filingStore=new FilingStore();
			using(RecoveryHarness harness=Kept(filingStore)) {
				CaptureFilingResult result=harness.Filer.Reassign(Keep(harness,1),harness.PatientJohn,"Wrong patient was open.",20);
				Assert.IsTrue(result.IsDone,result.Error);
				CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
				Assert.AreEqual("77 0 Reassigned 42 Wrong patient was open.",captureToFile.PatNum+" "+captureToFile.MountNum+" "+captureToFile.Recovery.Kind+" "
					+captureToFile.Recovery.PatNumFrom+" "+captureToFile.Recovery.Reason);
				Assert.IsTrue(harness.Filer.Discard(Keep(harness,2)).IsDone);
				StringAssert.StartsWith(filingStore.ListDiscarded.Single(),"42|"+CaptureRecoveryText.DiscardLogPrefix);
				StringAssert.Contains(filingStore.ListDiscarded.Single(),", bound patient: ");
				Assert.AreEqual(0,harness.Store.ListLogEntries.Count);
			}
		}
		#endregion The sender

		#region Keys
		///<summary>The image as it arrives, its unassigned capture and its journal copy are one capture.</summary>
		[TestMethod]
		public void EveryCopyOfAnImage_HasTheSameKey() {
			using(RecoveryFiles files=new RecoveryFiles()) {
				Dictionary<string,string> dictFields=RecoveryFiles.SessionFields();
				dictFields["EnableId"]="4";
				dictFields[CaptureSidecarKeys.IndexInEnable]="2";
				Guid captureKey=CaptureKeys.Of(RecoveryFiles.SessionGuid,new AcquiredImage { EnableId=4,IndexInEnable=2 });
				Assert.AreEqual(captureKey,CaptureKeys.Of(files.Quarantine(new Dictionary<string,string>(dictFields),new DateTime(2026,10,31,10,0,1))));
				Assert.AreEqual(captureKey,CaptureKeys.Of(files.Journal(new Dictionary<string,string>(dictFields),new DateTime(2026,10,31,10,0,1))));
				Assert.AreNotEqual(captureKey,CaptureKeys.Of(RecoveryFiles.SessionGuid,new AcquiredImage { EnableId=4,IndexInEnable=1 }));
				//Without a session, and with the key it was given.
				Guid captureKeyGiven=Guid.NewGuid();
				dictFields[CaptureSidecarKeys.CaptureKey]=captureKeyGiven.ToString("D");
				Assert.AreEqual(captureKeyGiven,CaptureKeys.Of(files.Quarantine(dictFields,new DateTime(2026,10,31,10,0,2))));
			}
		}
		#endregion Keys

		#region Photos
		private sealed class PhotoFilingStore:IPhotoStore,ICaptureFiler {
			private readonly FilingStore _filingStore;
			public readonly List<Document> ListUpdated=new List<Document>();
			public PhotoMountState PhotoMountState_;

			public PhotoFilingStore(FilingStore filingStore) {
				_filingStore=filingStore;
			}

			public bool IsRouted => true;
			public CaptureFiled FileCapture(CaptureToFile captureToFile) => _filingStore.FileCapture(captureToFile);
			public List<MountDef> GetPhotoMountDefs() => throw new NotSupportedException();
			public Mount CreateMount(MountDef mountDef,long patNum,long categoryDefNum) => throw new NotSupportedException();
			public PhotoMountState GetMountState(long mountNum) => PhotoMountState_;
			public Document ImportPhoto(Bitmap bitmap,long categoryDefNum,long patNum) => throw new NotSupportedException();
			///<summary>Not null: the next change of a stored photo is refused.</summary>
			public ApiException ExceptionUpdate;
			public void UpdateDocument(Document document,Document documentOld) {
				if(ExceptionUpdate!=null) {
					throw ExceptionUpdate;
				}
				ListUpdated.Add(document.Copy());
			}
			public Document GetDocument(long docNum) => throw new NotSupportedException();
			public void MoveToRetake(Document document,long mountNum,string slotLabel,long patNum) => throw new NotSupportedException();
			public void DeleteDocument(Document document,long patNum) => throw new NotSupportedException();
			public void LogEdit(long patNum,string logText,long docNum) => throw new NotSupportedException();
			public Document ImportVideo(string pathVideo,long categoryDefNum,long patNum) => throw new NotSupportedException();
		}

		///<summary>Each photo is on this computer before it is sent, and gone when it is in the chart; they go in the order in which they were taken, also when the first takes the longest. One that is refused is
		///kept for a person, one that the server could not take waits, and the next goes on.</summary>
		[TestMethod]
		public void PhotosOnTheirWay_GoInOrder_AndNoneIsLost() {
			string folder=Path.Combine(Path.GetTempPath(),"photo-filing-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			try {
				FilingStore filingStore=new FilingStore();
				using System.Threading.ManualResetEventSlim manualResetEventSlim=new System.Threading.ManualResetEventSlim(false);
				List<(Guid key,PhotoToFile photoToFile)> listFiled=new List<(Guid,PhotoToFile)>();
				SlowFilingStore slowFilingStore=new SlowFilingStore(new PhotoFilingStore(filingStore)) { ActionBefore=captureToFile => {
					manualResetEventSlim.Wait(TimeSpan.FromSeconds(20));
					filingStore.CodeRefused=captureToFile.ToothNumbers=="2" ? "validation" : null;
					filingStore.IsAway=captureToFile.ToothNumbers=="3";
				} };
				PhotoFiling photoFiling=new PhotoFiling(slowFilingStore,(bitmap,photoUnsaved) => {
					string path=PhotoQuarantine.WriteToFolder(folder,bitmap,photoUnsaved,out string error);
					return (path,error);
				});
				photoFiling.Filed+=(sender,photoToFile) => {
					lock(listFiled) {
						listFiled.Add((photoToFile.Plan.CaptureKey,photoToFile));
					}
				};
				List<Guid> listKeys=new List<Guid>();
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				for(int i=1;i<=4;i++) {
					Guid captureKey=Guid.NewGuid();
					listKeys.Add(captureKey);
					photoFiling.Add(new PhotoToFile { Bitmap=new Bitmap(40,30),Plan=new PhotoShotPlan { CaptureKey=captureKey,ToothNumbers=i.ToString(),DateTimeTaken=DateTime.Now },PatNum=42,CategoryDefNum=30,
						PhotoUnsaved=new PhotoUnsaved { PatNum=42,CaptureKey=captureKey,DateTimeTaken=DateTime.Now,IsWaiting=true } });
				}
				Assert.IsTrue(stopwatch.ElapsedMilliseconds<5000,"Nobody waits for the server.");
				Assert.AreEqual(8,Directory.GetFiles(folder).Length,"Each lies here with its words, should the program stop.");
				Assert.AreEqual(0,PhotoQuarantine.List(folder).Count,"And nothing else files it meanwhile.");
				manualResetEventSlim.Set();
				Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => { lock(listFiled) { return listFiled.Count==4; } },TimeSpan.FromSeconds(20)));
				CollectionAssert.AreEqual(listKeys,listFiled.Select(x => x.key).ToList());
				CollectionAssert.AreEqual(new[] { true,false,false,true },listFiled.Select(x => x.photoToFile.Result.Document!=null).ToArray());
				Assert.IsTrue(listFiled[1].photoToFile.IsKept && listFiled[2].photoToFile.IsKept);
				List<PhotoUnsaved> listLeft=PhotoQuarantine.List(folder);
				Assert.IsFalse(listLeft.Single(x => x.CaptureKey==listKeys[1]).IsWaiting,"A person decides.");
				Assert.IsTrue(listLeft.Single(x => x.CaptureKey==listKeys[2]).IsWaiting,"It is sent again by itself.");
				Assert.AreEqual(2,listLeft.Count);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		///<summary>PhotoFilingStore, with a word before each capture.</summary>
		private sealed class SlowFilingStore:IPhotoStore,ICaptureFiler {
			private readonly PhotoFilingStore _photoFilingStore;
			public Action<CaptureToFile> ActionBefore;

			public SlowFilingStore(PhotoFilingStore photoFilingStore) {
				_photoFilingStore=photoFilingStore;
			}

			public bool IsRouted => true;
			public CaptureFiled FileCapture(CaptureToFile captureToFile) {
				ActionBefore(captureToFile);
				return _photoFilingStore.FileCapture(captureToFile);
			}
			public List<MountDef> GetPhotoMountDefs() => throw new NotSupportedException();
			public Mount CreateMount(MountDef mountDef,long patNum,long categoryDefNum) => throw new NotSupportedException();
			public PhotoMountState GetMountState(long mountNum) => throw new NotSupportedException();
			public Document ImportPhoto(Bitmap bitmap,long categoryDefNum,long patNum) => throw new NotSupportedException();
			public void UpdateDocument(Document document,Document documentOld) => _photoFilingStore.UpdateDocument(document,documentOld);
			public Document GetDocument(long docNum) => throw new NotSupportedException();
			public void MoveToRetake(Document document,long mountNum,string slotLabel,long patNum) => throw new NotSupportedException();
			public void DeleteDocument(Document document,long patNum) => throw new NotSupportedException();
			public void LogEdit(long patNum,string logText,long docNum) => throw new NotSupportedException();
			public Document ImportVideo(string pathVideo,long categoryDefNum,long patNum) => throw new NotSupportedException();
		}

		[TestMethod]
		public void APhoto_IsFiledInItsSlot_WithItsTeethAndRotation_InOneSave() {
			FilingStore filingStore=new FilingStore();
			PhotoFilingStore photoFilingStore=new PhotoFilingStore(filingStore);
			using(Bitmap bitmap=new Bitmap(8,6)) {
				PhotoShotPlan plan=new PhotoShotPlan { MountNum=7,MountItemNum=101,IsFlipped=true,ToothNumbers="8,9",DegreesRotated=90 };
				PhotoSaveResult result=PhotoSaver.Save(photoFilingStore,bitmap,plan,42,30);
				Assert.IsTrue(result.IsPlaced,result.Error);
				CaptureToFile captureToFile=filingStore.DictStored.Values.Single();
				Assert.AreEqual("7 101 True Photo .jpg",captureToFile.MountNum+" "+captureToFile.MountItemNum+" "+captureToFile.IsFlipped+" "+captureToFile.ImgType+" "
					+captureToFile.ListImages.Single().Extension);
				Assert.AreEqual("8,9 90 True",captureToFile.ToothNumbers+" "+captureToFile.DegreesRotated+" "+captureToFile.IsOwnTeethAndRotation);
				Assert.AreEqual(0,photoFilingStore.ListUpdated.Count,"One save.");
				plan=new PhotoShotPlan { MountNum=7,MountItemNum=101 };
				result=PhotoSaver.Save(photoFilingStore,bitmap,plan,42,30);
				Assert.IsNotNull(result.Document,"The slot was filled meanwhile: saved, unmounted.");
				Assert.IsFalse(result.IsPlaced);
				filingStore.IsAway=true;
				Assert.IsTrue(PhotoSaver.Save(photoFilingStore,bitmap,new PhotoShotPlan(),42,30).IsWaiting);
			}
		}

		///<summary>A fault of the program itself: the X-ray goes to the unassigned captures, and the camera session is told that the photo is not saved, so that it keeps it.</summary>
		[TestMethod]
		public void AnotherFaultThanTheApis_LosesNothing() {
			FilingStore filingStore=new FilingStore();
			CaptureControllerHarness harness=Session(filingStore);
			filingStore.ExceptionOther=new InvalidOperationException("Synthetic fault.");
			harness.Expose();
			Assert.AreEqual(0,filingStore.DictStored.Count);
			Assert.AreEqual(1,harness.Twain.ListQuarantined.Count);
			filingStore.ExceptionOther=new InvalidOperationException("Synthetic fault.");
			using(Bitmap bitmap=new Bitmap(8,6)) {
				PhotoSaveResult result=PhotoSaver.Save(new PhotoFilingStore(filingStore),bitmap,new PhotoShotPlan { MountNum=7,MountItemNum=101 },42,30);
				Assert.IsNull(result.Document);
				Assert.AreEqual("The photo could not be saved: Synthetic fault. False",result.Error+" "+result.IsWaiting);
			}
		}

		///<summary>A server that gives a photo what its slot has: the photo's own teeth and rotation are a second save each.</summary>
		[TestMethod]
		public void APhotoThatIsStoredWithTheSlotsTeeth_GetsItsOwnAfterwards() {
			PhotoFilingStore photoFilingStore=new PhotoFilingStore(new FilingStore { IsSlotDeciding=true });
			using(Bitmap bitmap=new Bitmap(8,6)) {
				PhotoSaveResult result=PhotoSaver.Save(photoFilingStore,bitmap,new PhotoShotPlan { MountNum=7,MountItemNum=101,ToothNumbers="8,9",DegreesRotated=90 },42,30);
				Assert.AreEqual("True ",result.IsPlaced+" "+result.Error);
				Assert.AreEqual("8,9 0|8,9 90",string.Join("|",photoFilingStore.ListUpdated.Select(x => x.ToothNumbers+" "+x.DegreesRotated)));
			}
		}

		///<summary>That second save needs Image Edit: refused, the photo is in its slot without it, and whoever filed it is told.</summary>
		[TestMethod]
		public void APhotoWhoseRotationIsRefused_IsSaved_AndSaysSo() {
			PhotoFilingStore photoFilingStore=new PhotoFilingStore(new FilingStore { IsSlotDeciding=true }) {
				ExceptionUpdate=new ApiForbiddenException("updateDocument","not_granted","","Not authorized for Image Edit.") };
			string folder=Path.Combine(Path.GetTempPath(),"opms-photo-"+Guid.NewGuid().ToString("N"));
			try {
				using(Bitmap bitmap=new Bitmap(8,6)) {
					PhotoSaveResult result=PhotoSaver.Save(photoFilingStore,bitmap,new PhotoShotPlan { MountNum=7,MountItemNum=101,DegreesRotated=90 },42,30);
					Assert.IsTrue(result.IsPlaced);
					StringAssert.Contains(result.Error,"Not authorized for Image Edit.");
					string error;
					Assert.IsNotNull(PhotoQuarantine.WriteToFolder(folder,bitmap,new PhotoUnsaved { PatNum=42,PatientName="Doe, Jane",CategoryDefNum=30,DegreesRotated=90,
						DateTimeTaken=new DateTime(2026,10,31,11,0,0),MountNum=7,MountItemNum=102,ToothNumbers="8" },out error),error);
				}
				photoFilingStore.PhotoMountState_=new PhotoMountState { Mount=new Mount { MountNum=7,PatNum=42 },
					ListSlots=new List<PhotoSlot> { new PhotoSlot { MountItemNum=102 } } };
				bool isFiled;
				StringAssert.Contains(PhotoQuarantine.FileOne(photoFilingStore,PhotoQuarantine.List(folder).Single(),out isFiled),"Not authorized for Image Edit.");
				Assert.IsTrue(isFiled);
			}
			finally {
				Directory.Delete(folder,true);
			}
		}

		///<summary>A photo that waits is filed by itself with the key it was given when it was taken, also after its answer was lost.</summary>
		[TestMethod]
		public void APhotoThatWaits_IsFiledOnce() {
			FilingStore filingStore=new FilingStore { CountAnswersToLose=1 };
			using(RecoveryHarness harness=Kept(filingStore)) {
				string folder=Path.Combine(harness.Files.Folder,"Photos");
				PhotoUnsaved photoUnsaved=new PhotoUnsaved { PatNum=42,PatientName="Doe, Jane",CategoryDefNum=30,DateTimeTaken=new DateTime(2026,10,31,11,0,0),
					CaptureKey=Guid.NewGuid(),TakenByUserNum=_userNum,IsWaiting=true };
				string error;
				using(Bitmap bitmap=new Bitmap(8,6)) {
					Assert.IsNotNull(PhotoQuarantine.WriteToFolder(folder,bitmap,photoUnsaved,out error),error);
				}
				Assert.AreEqual(0,Send(harness).Count);
				Assert.AreEqual(1,PhotoQuarantine.List(folder).Count(x => x.IsWaiting));
				Assert.AreEqual(photoUnsaved.CaptureKey,Send(harness).Single().CaptureKey);
				Assert.AreEqual(photoUnsaved.CaptureKey,filingStore.DictStored.Keys.Single());
				Assert.IsFalse(filingStore.DictStored.Values.Single().IsByPerson,"One that was deleted from the chart meanwhile does not come back by itself.");
				Assert.AreEqual(0,PhotoQuarantine.List(folder).Count);
			}
		}

		///<summary>A photo and a video of Unsaved photos that a person files, also one that still waits for who took it: the save says so, and one that was deleted from the chart is
		///filed again (CapturesRouteTests, AnImageThatWasDeleted_IsFiledAgainByAPerson_Once).</summary>
		[TestMethod]
		public void AnUnsavedPhotoThatAPersonFiles_SaysSo() {
			FilingStore filingStore=new FilingStore();
			PhotoFilingStore photoFilingStore=new PhotoFilingStore(filingStore);
			string folder=Path.Combine(Path.GetTempPath(),"opms-photo-"+Guid.NewGuid().ToString("N"));
			try {
				PhotoUnsaved photoUnsaved=new PhotoUnsaved { PatNum=42,PatientName="Doe, Jane",CategoryDefNum=30,DateTimeTaken=new DateTime(2026,10,31,11,0,0),CaptureKey=Guid.NewGuid(),
					TakenByUserNum=_userNum,IsWaiting=true };
				string pathPhoto;
				using(Bitmap bitmap=new Bitmap(8,6)) {
					pathPhoto=PhotoQuarantine.WriteToFolder(folder,bitmap,photoUnsaved,out string error);
					Assert.IsNotNull(pathPhoto,error);
				}
				string pathVideo=Path.Combine(folder,"Video.mp4");
				File.WriteAllBytes(pathVideo,new byte[] { 1,2,3 });
				File.Copy(Path.ChangeExtension(pathPhoto,".txt"),Path.ChangeExtension(pathVideo,".txt"));
				foreach(PhotoUnsaved photoKept in PhotoQuarantine.List(folder)) {
					photoKept.CaptureKey=Guid.NewGuid();
					Assert.AreEqual("",PhotoQuarantine.FileOne(photoFilingStore,photoKept,out bool isFiled));
					Assert.IsTrue(isFiled);
				}
				Assert.AreEqual(".jpg True|.mp4 True",string.Join("|",filingStore.DictStored.Values.Select(x => x.ListImages.Single().Extension+" "+x.IsByPerson).OrderBy(x => x)));
			}
			finally {
				Directory.Delete(folder,true);
			}
		}
		#endregion Photos
	}
}
