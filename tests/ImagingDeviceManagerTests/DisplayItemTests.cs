// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Helper32;
using ImagingDeviceManager.Imaging;
using ImagingDeviceManager.Journal;
using ImagingDeviceManager.TwainProtocol;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>IMG-DISP-1 (docs/specs/xray-display-rendering.md 4.2 to 4.5, 6.1): the source's display image of a 16-bit X-ray, asked in a second
	///DAT_EXTIMAGEINFO call in state 7 only when configured, listed, 14- or 16-bit grey and over memory transfer; every handle freed exactly once on
	///every path; a non-success item's pointer never touched; the metadata kept whatever the display call does.</summary>
	[TestClass]
	public class DisplayItemTests {
		private const ushort Item=0x8001;
		private SessionHarness _harness;

		[TestInitialize]
		public void Setup() {
			_harness=new SessionHarness();
			_harness.Session.IsCaptureMode=true;
			Helper.DisplayItem=Item;
		}

		[TestCleanup]
		public void Cleanup() {
			_harness.Dispose();
		}

		private TwainSession Session => _harness.Session;
		private FakeHelperSource Helper => _harness.Helper;
		private List<FakeCall> Calls => _harness.Fake.ListCalls;

		private TwainCaptureNegotiationResult OpenAndNegotiate(int bits,ushort? displayItem=Item) {
			Assert.IsTrue(Session.OpenSource(Helper.ProductName),Session.ErrorText);
			return Session.NegotiateCapture(new TwainCaptureNegotiation { BitsWanted=bits,DisplayItem=displayItem });
		}

		private AcquiredImage EnableAndTransfer() {
			Assert.AreEqual(Tw.TWRC_SUCCESS,Session.EnableForCapture(true));
			Assert.AreEqual(Tw.MSG_XFERREADY,Session.WaitForCaptureNotification(false),_harness.CallText);
			AcquiredImage image;
			Assert.AreEqual(TransferOutcome.Done,Session.TransferCaptureImage(out image),Session.ErrorText);
			return image;
		}

		private FakePage AddExposure16(int width=6,int height=4) {
			FakePage page=TwainCapturePathTests.ExposureWith16(width,height);
			Helper.ListExposures.Add(page);
			return page;
		}

		[TestMethod]
		public void Display_SecondCallAfterMetadata_InState7_BeforeEndXfer_HandlesFreedThroughTheDsm() {
			_harness.Fake.SupplyEntryPoints=true;
			FakePage page=AddExposure16();
			TwainCaptureNegotiationResult result=OpenAndNegotiate(16);
			Assert.IsTrue(result.IsDisplayItemListed);
			AcquiredImage image=EnableAndTransfer();
			List<int> listExt=Enumerable.Range(0,Calls.Count).Where(i => Calls[i].Name=="EXTIMAGEINFO").ToList();
			Assert.AreEqual(2,listExt.Count,"One call for the metadata, a second for the display item.\r\n"+_harness.CallText);
			int idxXferDone=_harness.IndexOfCall(x => x.Name=="MEMXFER" && x.Rc==Tw.TWRC_XFERDONE);
			int idxEnd=_harness.IndexOfCall(x => x.Name=="ENDXFER");
			Assert.IsTrue(idxXferDone<listExt[0] && listExt[0]<listExt[1] && listExt[1]<idxEnd,_harness.CallText);
			Assert.AreEqual(7,Calls[listExt[1]].StateBefore);
			Assert.AreEqual(1,Helper.CountDisplayCalls,"The metadata call does not ask for it.");
			Assert.AreEqual(DisplayRenderingStatus.Received,image.DisplayRenderingStatus,image.DisplayRenderingReason);
			CollectionAssert.AreEqual(Helper.MakeDisplayDib(page),image.DisplayDib,"Exactly the bytes the header describes.");
			StringAssert.Contains(image.MetadataJson,"\"display\":{\"item\":32769");
			Assert.AreEqual(1,Helper.ListDisplayHandles.Count);
			Assert.AreEqual(0,_harness.Fake.DsmMemory.CountOutstanding,"Every handle went back through DSM_MemFree.");
			Assert.AreEqual(0,_harness.Fake.DsmMemory.CountForeignFree,"None twice: a second free of a handle counts as foreign.");
			Assert.AreEqual(_harness.Fake.DsmMemory.CountAllocate,_harness.Fake.DsmMemory.CountFree);
		}

		[TestMethod]
		public void Display_GlobalHandles_FreedWithGlobalFreeOnce_NewHandleEachCall() {
			RecordingGlobalMemory globalMemory=new RecordingGlobalMemory();
			Session.GlobalMemory=globalMemory;
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Received,image.DisplayRenderingStatus);
			if(Session.State==5) {
				Session.DisableCapture();
			}
			AddExposure16();
			Session.NegotiateCapture(new TwainCaptureNegotiation { BitsWanted=16,DisplayItem=Item });
			image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Received,image.DisplayRenderingStatus);
			Assert.AreEqual(2,Helper.CountDisplayCalls);
			Assert.AreEqual(2,Helper.ListDisplayHandles.Count,"A new handle on each call (Windows may give the freed address again).");
			AssertEveryHandleFreedOnce(globalMemory);
		}

		///<summary>Each handle the source handed over was freed with GlobalFree at least as often as it was handed over (an address may come back
		///from GlobalAlloc after it was freed, also for the session's own containers). Exactly once is checked with the DSM's memory functions, which
		///count a second free as foreign.</summary>
		private void AssertEveryHandleFreedOnce(RecordingGlobalMemory globalMemory) {
			foreach(IntPtr handle in _harness.Fake.ListSourceHandles.Distinct()) {
				Assert.IsTrue(globalMemory.ListFreed.Count(x => x==handle)>=_harness.Fake.ListSourceHandles.Count(x => x==handle),"Handle 0x"
					+handle.ToInt64().ToString("X")+" freed with GlobalFree.");
			}
		}

		[TestMethod]
		public void Display_NotConfigured_NeverAsked() {
			AddExposure16();
			OpenAndNegotiate(16,null);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(0,Helper.CountDisplayCalls);
			Assert.AreEqual(1,_harness.Fake.CallsNamed("EXTIMAGEINFO").Count);
			Assert.AreEqual(DisplayRenderingStatus.None,image.DisplayRenderingStatus);
			Assert.IsNull(image.DisplayDib);
		}

		[TestMethod]
		public void Display_NotListed_NeverAsked_LoggedOncePerOpen() {
			Helper.ListsDisplayItem=false;
			AddExposure16();
			TwainCaptureNegotiationResult result=OpenAndNegotiate(16);
			Assert.IsFalse(result.IsDisplayItemListed);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(0,Helper.CountDisplayCalls,"Support is detected only by the listing.");
			Assert.AreEqual(DisplayRenderingStatus.NotListed,image.DisplayRenderingStatus);
			if(Session.State==5) {
				Session.DisableCapture();
			}
			AddExposure16();
			Session.NegotiateCapture(new TwainCaptureNegotiation { BitsWanted=16,DisplayItem=Item });
			Assert.AreEqual(1,_harness.ListLog.Count(x => x.Contains("does not list the display item 0x8001")),"Once per open.\r\n"+_harness.LogText);
		}

		[TestMethod]
		public void Display_8BitEnable_NeverAsked() {
			AddExposure16();
			OpenAndNegotiate(8);
			AcquiredImage image=EnableAndTransfer();
			Assert.IsNull(image.Gray16);
			Assert.AreEqual(0,Helper.CountDisplayCalls);
			Assert.AreEqual(DisplayRenderingStatus.None,image.DisplayRenderingStatus);
		}

		[TestMethod]
		public void Display_8BitImageIn16BitEnable_NeverAsked() {
			Helper.ListExposures.Add(SessionHarness.Exposure(6));//no 16-bit original: delivered as 8-bit in the 16-bit enable
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.IsTrue(image.IsDeliveredAs8BitIn16BitEnable);
			Assert.AreEqual(0,Helper.CountDisplayCalls);
			Assert.AreEqual(DisplayRenderingStatus.None,image.DisplayRenderingStatus);
		}

		[TestMethod]
		public void Display_NativeTransfer_NeverAsked() {
			Helper.RefusesMemoryTransfer=true;
			AddExposure16();
			TwainCaptureNegotiationResult result=OpenAndNegotiate(16);
			Assert.AreEqual(8,result.Bits,"16 bits are never asked over native transfers.");
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(TwainTransferMechanism.Native,image.TransferMechanism);
			Assert.AreEqual(0,Helper.CountDisplayCalls);
		}

		[TestMethod]
		public void Display_DataNotAvailable_TodayBehaviour_MetadataKept() {
			Helper.DisplayReturnCode=Tw.TWRC_DATANOTAVAILABLE;
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.NotAvailable,image.DisplayRenderingStatus);
			Assert.IsNull(image.DisplayDib);
			Assert.IsNotNull(image.MetadataJson);
			Assert.IsNotNull(image.Gray16);
			Assert.IsTrue(_harness.HasLog("not available"),_harness.LogText);
		}

		[TestMethod]
		public void Display_InfoNotSupported_TodayBehaviour() {
			Helper.DisplayReturnCode=Tw.TWRC_INFONOTSUPPORTED;
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.NotSupported,image.DisplayRenderingStatus);
			Assert.IsNull(image.DisplayDib);
		}

		[TestMethod]
		public void Display_TripletFails_SeqErrorOrBadValue_MetadataSurvives_NothingLeaks() {
			foreach(ushort condition in new[] { Tw.TWCC_SEQERROR,Tw.TWCC_BADVALUE }) {
				using(SessionHarness harness=new SessionHarness()) {
					harness.Session.IsCaptureMode=true;
					harness.Fake.SupplyEntryPoints=true;
					harness.Helper.DisplayItem=Item;
					harness.Helper.DisplayFailCondition=condition;
					harness.Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(5,3));
					Assert.IsTrue(harness.Session.OpenSource(harness.Helper.ProductName));
					harness.Session.NegotiateCapture(new TwainCaptureNegotiation { BitsWanted=16,DisplayItem=Item });
					Assert.AreEqual(Tw.TWRC_SUCCESS,harness.Session.EnableForCapture(true));
					Assert.AreEqual(Tw.MSG_XFERREADY,harness.Session.WaitForCaptureNotification(false));
					AcquiredImage image;
					Assert.AreEqual(TransferOutcome.Done,harness.Session.TransferCaptureImage(out image),harness.Session.ErrorText);
					Assert.IsNotNull(image.MetadataJson,"A failing display call cannot cost the image its metadata.");
					Assert.AreEqual(DisplayRenderingStatus.NotAvailable,image.DisplayRenderingStatus);
					StringAssert.Contains(image.DisplayRenderingReason,"0x"+condition.ToString("X4"));
					Assert.IsTrue(harness.HasLog("Contract deviation"),harness.LogText);
					Assert.AreEqual(0,harness.Fake.DsmMemory.CountOutstanding);
					Assert.AreEqual(1,harness.Fake.CallsNamed("ENDXFER").Count,"The transfer is still ended.");
				}
			}
		}

		[TestMethod]
		public void Display_NotAHandle_Refused_HandleSizedItemFreed() {
			_harness.Fake.SupplyEntryPoints=true;
			Helper.DisplayItemType=Tw.TWTY_FRAME;//16 bytes: a handle by today's rule
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			StringAssert.Contains(image.DisplayRenderingReason,"not a handle");
			Assert.AreEqual(0,_harness.Fake.DsmMemory.CountOutstanding,"The handle-sized item is freed.");
		}

		[TestMethod]
		public void Display_NotAHandle_InlineItem_NotTouched() {
			RecordingGlobalMemory globalMemory=new RecordingGlobalMemory();
			Session.GlobalMemory=globalMemory;
			Helper.DisplayItemType=Tw.TWTY_UINT32;
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			Assert.IsFalse(globalMemory.ListFreed.Contains(new IntPtr(1)),"An item stored inline is never freed.");
		}

		[TestMethod]
		public void Display_HandleInNonSuccessItem_NeverReadOrFreed() {
			_harness.Fake.SupplyEntryPoints=true;
			Helper.DisplayReturnCode=Tw.TWRC_DATANOTAVAILABLE;
			Helper.DisplayHandleInNonSuccessItem=true;
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.NotAvailable,image.DisplayRenderingStatus);
			IntPtr stray=Helper.ListDisplayHandlesNotHandedOver.Single();
			Assert.IsTrue(_harness.Fake.DsmMemory.IsOutstanding(stray),"TWAIN leaves a non-success item undefined: it is never freed.");
			Assert.AreEqual(1,_harness.Fake.DsmMemory.CountOutstanding,"Only that one; every handed-over handle went back.");
		}

		[TestMethod]
		public void Display_BlockShorterThanHeaderSays_Refused_Freed() {
			RecordingGlobalMemory globalMemory=new RecordingGlobalMemory();
			Session.GlobalMemory=globalMemory;
			Helper.DisplayBlockShortBy=100;
			AddExposure16(40,30);
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			StringAssert.Contains(image.DisplayRenderingReason,"fewer than the");
			Assert.IsNull(image.DisplayDib);
			Assert.AreEqual(1,Helper.ListDisplayHandles.Count);
			AssertEveryHandleFreedOnce(globalMemory);
		}

		[TestMethod]
		public void Display_TopDownHeader_RefusedBeforeCopy() {
			_harness.Fake.SupplyEntryPoints=true;
			Helper.FuncDisplayDib=page => {
				byte[] dib=FakeHelperSource.MakeGrayDib(6,4,FakeHelperSource.Dpi,0,"none",(x,y) => 9);
				BitConverter.GetBytes(-4).CopyTo(dib,8);
				return dib;
			};
			AddExposure16();
			OpenAndNegotiate(16);
			AcquiredImage image=EnableAndTransfer();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			StringAssert.Contains(image.DisplayRenderingReason,"top-down");
			Assert.AreEqual(0,_harness.Fake.DsmMemory.CountOutstanding);
		}
	}

	///<summary>IMG-DISP-1 through the capture session: the display image checked against the original and the metadata before it is raised, the
	///journal and quarantine writing it beside the 16-bit copy with the sidecar keys, and the 32-bit helper's wire carrying it.</summary>
	[TestClass]
	public class DisplayItemSessionTests {
		private const ushort Item=0x8001;
		private CaptureSessionHarness _harness;

		[TestInitialize]
		public void Setup() {
			_harness=new CaptureSessionHarness();
			_harness.Helper.DisplayItem=Item;
			_harness.Options.DisplayItem=Item;
			_harness.Capture.FuncReadMetadataKeys=ReadDisplayKeys;
		}

		[TestCleanup]
		public void Cleanup() {
			_harness.Dispose();
		}

		private FakeHelperSource Helper => _harness.Helper;

		///<summary>The display member as the program's parser reads it from the fake's metadata (the parser itself is tested in ImagingCaptureTests).</summary>
		private CaptureMetadataKeys ReadDisplayKeys(string json) {
			CaptureDisplayMember display=new CaptureDisplayMember { Presence=CaptureDisplayPresence.Absent };
			if(json!=null && json.Contains("\"display\":null")) {
				display.Presence=CaptureDisplayPresence.Null;
			}
			else if(json!=null && json.Contains("\"display\":{")) {
				FakePage page16=Helper.ListExposures[0].Original16;
				bool isExchanged=Helper.DisplayRotate==90 || Helper.DisplayRotate==270;
				display.Presence=CaptureDisplayPresence.Object;
				display.Item=Item;
				display.Rendering=Helper.DisplayRendering;
				display.Width=isExchanged ? page16.Height : page16.Width;
				display.Height=isExchanged ? page16.Width : page16.Height;
				if(Helper.DisplayRotate!=0 || Helper.DisplayFlip!="none") {
					display.HasAdjustments=true;
					display.Rotate=Helper.DisplayRotate;
					display.Flip=Helper.DisplayFlip;
					display.ListAdjustments.Add(new KeyValuePair<string,string>("rotate",Helper.DisplayRotate.ToString()));
					display.ListAdjustments.Add(new KeyValuePair<string,string>("flip",Helper.DisplayFlip));
					display.ListAdjustments.Add(new KeyValuePair<string,string>("sharpen","2"));
				}
			}
			return new CaptureMetadataKeys { CaptureId="cid-1",Sequence=1,Display=display };
		}

		private AcquiredImage CaptureOne16() {
			_harness.OpenOrFail();
			_harness.WaitForEnded(_harness.Capture.Enable(new TwainEnableRequest { Bits=16,TargetLabel="Slot 1" }));
			return _harness.Images.Single();
		}

		[TestMethod]
		public void Session_DisplayReceived_JournalWritesDisplayBmpBesideTheTif_WithSidecarKeys() {
			FakePage page=TwainCapturePathTests.ExposureWith16(6,4);
			Helper.ListExposures.Add(page);
			AcquiredImage image=CaptureOne16();
			Assert.AreEqual(DisplayRenderingStatus.Received,image.DisplayRenderingStatus,image.DisplayRenderingReason);
			Assert.IsTrue(image.HasDisplayImage);
			Assert.AreEqual("vendor8-hd",image.DisplayRendering);
			Assert.AreEqual(0,image.DisplayRotate);
			Assert.AreEqual("none",image.DisplayFlip);
			Assert.AreEqual(".tif",Path.GetExtension(image.JournalPath));
			string pathDisplay=CaptureFiles.GetDisplayPath(image.JournalPath);
			Assert.IsTrue(File.Exists(pathDisplay),"<name>.display.bmp beside the copy.");
			byte[] bmp=File.ReadAllBytes(pathDisplay);
			CollectionAssert.AreEqual(image.DisplayDib,bmp.Skip(14).ToArray(),"The DIB as received, unchanged.");
			Dictionary<string,string> dictSidecar=CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt"));
			Assert.AreEqual("received",dictSidecar[CaptureSidecarKeys.DisplayRendering]);
			Assert.AreEqual("vendor8-hd",dictSidecar[CaptureSidecarKeys.DisplayRenderingName]);
			Assert.AreEqual("0x8001",dictSidecar["Device.12.DisplayItem"]);
			Assert.IsTrue(_harness.HasLog("Display image of"),_harness.LogText);
			CaptureFileStore store=CaptureFileStore.CreateForFolder(_harness.Folder);
			List<CaptureFileEntry> listJournal=store.ListJournal();
			Assert.AreEqual(1,listJournal.Count,"The display image is never listed on its own.");
			string error;
			AcquiredImage read=store.ReadImage(listJournal[0],out error);
			Assert.IsNotNull(read,error);
			Assert.AreEqual(DisplayRenderingStatus.Received,read.DisplayRenderingStatus);
			CollectionAssert.AreEqual(image.DisplayDib,read.DisplayDib,"Read back for recovery, to be checked again there.");
		}

		[TestMethod]
		public void Session_RotatedAndMirrored_AcceptedAsReported() {
			Helper.DisplayRotate=90;
			Helper.DisplayFlip="h";
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			Assert.AreEqual(DisplayRenderingStatus.Received,image.DisplayRenderingStatus,image.DisplayRenderingReason);
			Assert.AreEqual(90,image.DisplayRotate);
			Assert.AreEqual("h",image.DisplayFlip);
			Assert.AreEqual("rotate=90;flip=h;sharpen=2",image.DisplayAdjustments);
			DibImage dib=DibImage.FromPackedDib(image.DisplayDib);
			Assert.AreEqual(4,dib.Width,"Width and height exchanged, as the source made it.");
			Assert.AreEqual(6,dib.Height);
		}

		[TestMethod]
		public void Session_RotatedWithoutReport_Refused_NothingWrittenBeside() {
			Helper.DisplayRotate=90;
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			_harness.Capture.FuncReadMetadataKeys=json => new CaptureMetadataKeys { Display=new CaptureDisplayMember { Presence=CaptureDisplayPresence.Absent } };
			AcquiredImage image=CaptureOne16();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			StringAssert.Contains(image.DisplayRenderingReason,"exchanged without a reported rotation");
			Assert.IsNull(image.DisplayDib);
			Assert.IsFalse(File.Exists(CaptureFiles.GetDisplayPath(image.JournalPath)));
			Dictionary<string,string> dictSidecar=CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt"));
			Assert.AreEqual("refused",dictSidecar[CaptureSidecarKeys.DisplayRendering]);
			StringAssert.Contains(dictSidecar[CaptureSidecarKeys.DisplayRenderingReason],"exchanged");
			Assert.IsTrue(_harness.HasLog("refused"),_harness.LogText);
		}

		[TestMethod]
		public void Session_MetadataSaysDisplayNull_ButItemAnswered_Refused() {
			Helper.DisplayMemberJson="null";
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			Assert.AreEqual(DisplayRenderingStatus.Refused,image.DisplayRenderingStatus);
			StringAssert.Contains(image.DisplayRenderingReason,"display: null");
		}

		[TestMethod]
		public void Session_Quarantine_WritesDisplayBeside_AndCountsOneImage() {
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			string error;
			string path=_harness.Capture.QuarantineImage(image,"The save failed (test).",false,out error);
			Assert.IsNotNull(path,error);
			Assert.IsTrue(File.Exists(CaptureFiles.GetDisplayPath(path)));
			DateTime? oldest;
			Assert.AreEqual(1,QuarantineWriter.CountImages(_harness.Folders,out oldest),"The display image is not an unassigned capture of its own.");
			CaptureFileStore store=CaptureFileStore.CreateForFolder(_harness.Folder);
			CaptureFileEntry entry=store.ListQuarantine().Single();
			string pathResolved;
			Assert.IsTrue(store.Resolve(entry,CaptureFileDisposition.Discarded,null,out pathResolved,out error),error);
			Assert.IsTrue(File.Exists(CaptureFiles.GetDisplayPath(pathResolved)),"It moves with its copy.");
			Assert.IsFalse(File.Exists(CaptureFiles.GetDisplayPath(path)));
		}

		[TestMethod]
		public void Journal_RotationAndOnlyCopyRename_TakeTheDisplayImageAlong() {
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			string pathDisplay=CaptureFiles.GetDisplayPath(image.JournalPath);
			Assert.IsTrue(File.Exists(pathDisplay));
			string error;
			Assert.IsNotNull(_harness.Capture.QuarantineImage(image,"test",false,out error),error);
			string folderJournal=Path.GetDirectoryName(image.JournalPath);
			Assert.AreEqual(1,CaptureJournal.Rotate(folderJournal,0,out error),error);
			Assert.IsFalse(File.Exists(pathDisplay),"Rotation removes the display image with its copy.");
		}

		[TestMethod]
		public void Session_NotConfigured_NoSidecarKeys() {
			_harness.Options.DisplayItem=null;
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			Assert.AreEqual(DisplayRenderingStatus.None,image.DisplayRenderingStatus);
			Dictionary<string,string> dictSidecar=CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt"));
			Assert.IsFalse(dictSidecar.ContainsKey(CaptureSidecarKeys.DisplayRendering));
			Assert.AreEqual(0,Helper.CountDisplayCalls);
		}

		[TestMethod]
		public void Wire_DisplayImage_InlineRoundTrip_AndAsSecondPayload() {
			Helper.ListExposures.Add(TwainCapturePathTests.ExposureWith16(6,4));
			AcquiredImage image=CaptureOne16();
			byte[] data=TwainHelperWire.Write(w => TwainHelperWire.WriteImage(w,image,true));
			AcquiredImage read=TwainHelperWire.Read(data,TwainHelperWire.ReadImage);
			CollectionAssert.AreEqual(image.DisplayDib,read.DisplayDib);
			Assert.AreEqual(DisplayRenderingStatus.Received,read.DisplayRenderingStatus);
			AcquiredImage readApart=TwainHelperWire.Read(TwainHelperWire.Write(w => TwainHelperWire.WriteImage(w,image,false)),TwainHelperWire.ReadImage);
			Assert.IsNull(readApart.DisplayDib,"Apart, the display image is a second payload of the event.");
			Assert.AreEqual(DisplayRenderingStatus.Received,readApart.DisplayRenderingStatus);
			List<TwainHelperEvent> listEvents=new List<TwainHelperEvent> {
				new TwainHelperEvent { Kind=TwainHelperEventKind.ImageAcquired,Image=readApart,PayloadId="p1",PayloadLength=48,IsPayloadGray16=true,
					DisplayPayloadId="d1",DisplayPayloadLength=image.DisplayDib.Length },
			};
			List<TwainHelperEvent> listRead=TwainHelperWire.Read(TwainHelperWire.Write(w => TwainHelperWire.WriteEvents(w,listEvents)),TwainHelperWire.ReadEvents);
			Assert.AreEqual("d1",listRead[0].DisplayPayloadId);
			Assert.AreEqual(image.DisplayDib.Length,listRead[0].DisplayPayloadLength);
			Assert.AreEqual(4,TwainHelperCommands.VERSION,"The wire changed: both ends refuse another version.");
		}
	}
}
