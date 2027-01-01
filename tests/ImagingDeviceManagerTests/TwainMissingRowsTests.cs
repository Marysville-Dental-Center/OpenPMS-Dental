// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ImagingDeviceManager.Acquire;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Imaging;
using ImagingDeviceManager.Journal;
using ImagingDeviceManager.TwainProtocol;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>A source that says an image is done before all its rows came: the image is kept, because the patient has been exposed, what is missing
	///is striped, and it never counts as whole without a word.</summary>
	[TestClass]
	public class TwainMissingRowsTests {
		private const int Width=6;
		private const int Height=40;

		private static FakePage Page16() {
			return TwainCapturePathTests.ExposureWith16(Width,Height);
		}

		private static FakePage Page8() {
			return FakePage.CreateGray8(Width,Height,FakeHelperSource.Dpi,(x,y) => (byte)(200-x-y));
		}

		///<summary>One enable on the simulated sensor source: its only image, and the harness for the log.</summary>
		private static AcquiredImage TakeOne(CaptureSessionHarness harness,FakePage page,int bits) {
			harness.Helper.ListExposures.Clear();
			harness.Helper.ListExposures.Add(page);
			harness.Helper.MemoryRowsPerStrip=8;
			harness.OpenOrFail();
			TwainCaptureEnded ended=harness.WaitForEnded(harness.Capture.Enable(new TwainEnableRequest { Bits=bits }));
			Assert.AreEqual(TwainCaptureEndReason.Completed,ended.Reason,"The image counts as received.\r\n"+harness.LogText);
			Assert.AreEqual(1,ended.ImageCount);
			return harness.Images.Single();
		}

		///<summary>Rows firstMissing to lastMissing hold stripes of 0 and one middle value, every other row what the source sent.</summary>
		private static void AssertRows(Func<int,int,int> sampleAt,Func<int,int,int> sampleSent,int firstMissing,int lastMissing) {
			HashSet<int> hashSetStripes=new HashSet<int>();
			for(int y=0;y<Height;y++) {
				for(int x=0;x<Width;x++) {
					if(y<firstMissing || y>lastMissing) {
						Assert.AreEqual(sampleSent(x,y),sampleAt(x,y),"Sample "+x+", "+y+" came and is unchanged.");
						continue;
					}
					Assert.AreEqual(MissingRowsPattern.IsStripe(x,y),sampleAt(x,y)!=0,"Sample "+x+", "+y+" did not come: a stripe or 0.");
					if(sampleAt(x,y)!=0) {
						hashSetStripes.Add(sampleAt(x,y));
					}
				}
			}
			Assert.IsTrue(hashSetStripes.Count<=1,"The stripes have one value.");
		}

		private static int Sample8(AcquiredImage image,int x,int y) {
			DibImage dib=DibImage.FromPackedDib(image.Dib);
			return dib.Data[dib.PixelOffset+(dib.Height-1-y)*dib.Stride+x];
		}

		private static void AssertSaidIncomplete(CaptureSessionHarness harness,AcquiredImage image,int countRows,params string[] arrayFragments) {
			Assert.IsTrue(image.IsIncomplete);
			Assert.AreEqual(countRows,image.CountRowsMissing);
			foreach(string fragment in arrayFragments) {
				StringAssert.Contains(image.IncompleteText,fragment);
			}
			Assert.IsTrue(harness.HasLog(countRows+" of "+Height+" rows did not arrive whole"),harness.LogText);
			Dictionary<string,string> dictSidecar=CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt"));
			Assert.AreEqual(image.IncompleteText,dictSidecar[CaptureSidecarKeys.Incomplete],"The safety copy says it too.");
			Assert.AreEqual(countRows.ToString(),dictSidecar[CaptureSidecarKeys.RowsMissing]);
		}

		[TestMethod]
		public void Bits16_DoneBeforeAllRows_KeptStripedAndSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page16();
				page.Original16.RowsSent=24;
				AcquiredImage image=TakeOne(harness,page,16);
				Assert.IsTrue(image.IsGray16);
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,24,39);
				AssertSaidIncomplete(harness,image,16,"40%","at the bottom","rows 25 to 40 of 40");
			}
		}

		[TestMethod]
		public void Bits16_LastStripNotWrittenWhole_TheStripBeforeIsNotRepeated() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page16();
				page.Original16.RowsNotWritten=4;
				AcquiredImage image=TakeOne(harness,page,16);
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,36,39);
				AssertSaidIncomplete(harness,image,4,"10%","rows 37 to 40 of 40");
			}
		}

		[TestMethod]
		public void Bits8_DoneBeforeAllRows_KeptStripedAndSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page8();//no 16-bit original: 8 bits over memory transfer
				page.RowsSent=24;
				AcquiredImage image=TakeOne(harness,page,16);
				Assert.IsFalse(image.IsGray16);
				AssertRows((x,y) => Sample8(image,x,y),(x,y) => 200-x-y,24,39);
				AssertSaidIncomplete(harness,image,16,"40%","at the bottom","rows 25 to 40 of 40");
			}
		}

		[TestMethod]
		public void Bits8_LastStripNotWrittenWhole_TheStripBeforeIsNotRepeated() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page8();
				page.RowsNotWritten=4;
				AcquiredImage image=TakeOne(harness,page,16);
				AssertRows((x,y) => Sample8(image,x,y),(x,y) => 200-x-y,36,39);
				AssertSaidIncomplete(harness,image,4,"rows 37 to 40 of 40");
			}
		}

		[TestMethod]
		public void Native_MemoryEndsBeforeTheLastRow_KeptStripedAndSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page8();
				page.NativeBytesMissing=3*DibImage.GetStride(Width,8);//a DIB begins with the lowest row, so the highest ones are missing
				AcquiredImage image=TakeOne(harness,page,8);
				AssertRows((x,y) => Sample8(image,x,y),(x,y) => 200-x-y,0,2);
				AssertSaidIncomplete(harness,image,3,"at the top","rows 1 to 3 of 40");
			}
		}

		#region Broken off
		///<summary>One enable whose image the source breaks off after 24 of 40 rows: what came is kept as an incomplete image, nobody goes on by themselves,
		///because the source may still hold the whole one, and the transfer is ended like any other.</summary>
		private static AcquiredImage TakeBrokenOff(CaptureSessionHarness harness,FakePage page,int bits) {
			AcquiredImage image=TakeOne(harness,page,bits);
			TwainCaptureEnded ended=harness.WaitForEnded(image.EnableId);
			Assert.IsTrue(ended.SourceMayHoldImages);
			Assert.AreEqual(0,ended.TransferFailureCount,"It is not \"not received\".");
			Assert.IsTrue(harness.HasLog("broke the image off"),harness.LogText);
			Assert.IsFalse(harness.HasLog("said that the image was done"),harness.LogText);
			return image;
		}

		[TestMethod]
		public void Bits16_BrokenOffWithAnError_KeptStripedAndSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page16();
				page.Original16.RowsSent=24;
				page.Original16.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
				AcquiredImage image=TakeBrokenOff(harness,page,16);
				Assert.IsTrue(image.IsGray16);
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,24,39);
				AssertSaidIncomplete(harness,image,16,"40%","at the bottom","rows 25 to 40 of 40");
				Assert.IsTrue(string.IsNullOrEmpty(image.MetadataJson),"The description comes only behind the last strip.");
			}
		}

		///<summary>TWRC_CANCEL does not say who cancelled; the patient was exposed in any case.</summary>
		[TestMethod]
		public void Bits8_BrokenOffWithACancel_KeptStripedAndSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				FakePage page=Page8();
				page.RowsSent=24;
				page.IsBrokenOffByCancel=true;
				AcquiredImage image=TakeBrokenOff(harness,page,16);
				Assert.IsFalse(image.IsGray16);
				AssertRows((x,y) => Sample8(image,x,y),(x,y) => 200-x-y,24,39);
				AssertSaidIncomplete(harness,image,16,"40%","rows 25 to 40 of 40");
			}
		}

		///<summary>Every row that came is there, and still nobody knows whether that is all: it must not pass for a whole image.</summary>
		[TestMethod]
		public void HeightNeverSaid_BrokenOff_IncompleteByAnUnknownNumberOfRows() {
			foreach(bool is16 in new[] { true,false }) {
				using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
					FakePage page=is16 ? Page16() : Page8();
					FakePage pageSent=is16 ? page.Original16 : page;
					pageSent.RowsSent=24;
					pageSent.HeightAnnounced=-1;
					page.HeightAnnounced=-1;
					pageSent.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
					AcquiredImage image=TakeBrokenOff(harness,page,16);
					Assert.AreEqual(24,image.Height);
					Assert.AreEqual(-1,image.CountRowsMissing);
					Assert.AreEqual("This image is incomplete: the sensor software broke off while it was sending it. How much is missing is not known; 24 rows came.",
						image.IncompleteText);
					Assert.IsTrue(harness.HasLog("an unknown number of rows, below the 24 that came, are missing"),harness.LogText);
					Assert.AreEqual("-1",CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt"))[CaptureSidecarKeys.RowsMissing]);
				}
			}
		}

		[TestMethod]
		public void BrokenOffBeforeTheFirstRow_OrNative_NothingIsThereToKeep() {
			foreach(int bits in new[] { 16,8 }) {
				using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
					FakePage page=bits==16 ? Page16() : Page8();
					if(bits==16) {
						page.Original16.RowsSent=0;
						page.Original16.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
					}
					else {
						page.FailCondition=Tw.TWCC_OPERATIONERROR;//a native transfer hands over its image only at the end
					}
					harness.Helper.ListExposures.Add(page);
					harness.OpenOrFail();
					TwainCaptureEnded ended=harness.WaitForEnded(harness.Capture.Enable(new TwainEnableRequest { Bits=bits }));
					Assert.AreEqual(TwainCaptureEndReason.TransferFailed,ended.Reason);
					Assert.AreEqual(0,harness.Images.Count);
				}
			}
		}

		[TestMethod]
		public void Helper32_BrokenOff_TheProgramGetsWhatCame() {
			using(TwainHelperPathTests.HelperRig rig=new TwainHelperPathTests.HelperRig()) {
				FakePage page=Page16();
				page.Original16.RowsSent=24;
				page.Original16.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
				rig.Helper.ListExposures.Clear();
				rig.Helper.ListExposures.Add(page);
				rig.Helper.MemoryRowsPerStrip=8;
				rig.OpenOrFail();
				TwainCaptureEnded ended=rig.Recorder.WaitForEnded(rig.Capture.Enable(new TwainEnableRequest { Bits=16 }));
				Assert.AreEqual(TwainCaptureEndReason.Completed,ended.Reason);
				Assert.IsTrue(ended.SourceMayHoldImages);
				AcquiredImage image=rig.Recorder.Images.Single();
				StringAssert.Contains(image.IncompleteText,"rows 25 to 40 of 40");
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,24,39);
			}
		}

		[TestMethod]
		public void MountAcquire_BrokenOff_TheImageGoesToTheCaller_AndTheNoticesSayIt() {
			using(FacadeHarness harness=new FacadeHarness()) {
				FakePage page=Page8();
				page.RowsSent=24;
				page.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
				harness.Fake.MaxRowsPerStrip=8;
				harness.Fake.ListPages.Add(page);
				Assert.IsTrue(EZTwain.OpenSource("Fake Sensor"));
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				IntPtr hdib=EZTwain.Acquire(IntPtr.Zero);
				Assert.AreNotEqual(IntPtr.Zero,hdib,EZTwain.LastErrorText());
				Assert.AreEqual(0,EZTwain.LastErrorCode(),EZTwain.LastErrorText());
				EZTwain.DIB_Free(hdib);
				string notices=string.Join("\n",harness.Ui.ListNotices);
				StringAssert.Contains(notices,"rows 25 to 40 of 40");
				StringAssert.Contains(notices,CaptureNoticeText.MayStillHoldImages);
			}
		}

		[TestMethod]
		public void Scan_BrokenOff_FailsAsBefore() {
			using(FacadeHarness harness=new FacadeHarness()) {
				FakePage page=Page8();
				page.RowsSent=24;
				page.BreakOffCondition=Tw.TWCC_OPERATIONERROR;
				harness.Fake.MaxRowsPerStrip=8;
				harness.Fake.ListPages.Add(page);
				Assert.IsTrue(EZTwain.OpenDefaultSource());
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				Assert.AreEqual(IntPtr.Zero,EZTwain.Acquire(IntPtr.Zero),"The page is scanned again.");
				Assert.AreNotEqual(0,EZTwain.LastErrorCode());
			}
		}
		#endregion Broken off

		[TestMethod]
		public void WholeImages_NothingIsSaid() {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				AcquiredImage image=TakeOne(harness,Page16(),16);
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,Height,Height);
				Assert.IsNull(image.IncompleteText);
				Assert.AreEqual(0,image.CountRowsMissing);
				Assert.IsFalse(harness.HasLog("did not arrive"),harness.LogText);
				Assert.IsFalse(CaptureFiles.ReadSidecar(Path.ChangeExtension(image.JournalPath,".txt")).ContainsKey(CaptureSidecarKeys.Incomplete));
			}
		}

		[TestMethod]
		public void Helper32_TheImageSaysInTheProgramWhatIsMissing() {
			using(TwainHelperPathTests.HelperRig rig=new TwainHelperPathTests.HelperRig()) {
				FakePage page=Page16();
				page.Original16.RowsSent=24;
				rig.Helper.ListExposures.Clear();
				rig.Helper.ListExposures.Add(page);
				rig.OpenOrFail();
				TwainCaptureEnded ended=rig.Recorder.WaitForEnded(rig.Capture.Enable(new TwainEnableRequest { Bits=16 }));
				Assert.AreEqual(TwainCaptureEndReason.Completed,ended.Reason);
				AcquiredImage image=rig.Recorder.Images.Single();
				Assert.AreEqual(16,image.CountRowsMissing);
				StringAssert.Contains(image.IncompleteText,"rows 25 to 40 of 40");
				AssertRows((x,y) => image.Gray16[y*Width+x],TwainCapturePathTests.Sample16,24,39);
			}
		}

		[TestMethod]
		public void MountAcquire_TheImageGoesToTheCaller_AndTheNoticeSaysWhatIsMissing() {
			using(FacadeHarness harness=new FacadeHarness()) {
				FakePage page=Page8();
				page.RowsSent=24;
				harness.Fake.ListPages.Add(page);
				Assert.IsTrue(EZTwain.OpenSource("Fake Sensor"));
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				IntPtr hdib=EZTwain.Acquire(IntPtr.Zero);
				Assert.AreNotEqual(IntPtr.Zero,hdib,EZTwain.LastErrorText());
				EZTwain.DIB_Free(hdib);
				StringAssert.Contains(harness.Ui.ListNotices.Single(),"rows 25 to 40 of 40");
				StringAssert.Contains(harness.Ui.ListNotices.Single(),CaptureNoticeText.IncompleteAdvice);
				Dictionary<string,string> dictSidecar=CaptureFiles.ReadSidecar(Path.ChangeExtension(FacadeHarness.ListImages(harness.FolderJournal).Single(),".txt"));
				StringAssert.Contains(dictSidecar[CaptureSidecarKeys.Incomplete],"rows 25 to 40 of 40");
			}
		}

		[TestMethod]
		public void Scan_AShorterPageStaysAsItIs_TheLogSaysIt() {
			using(FacadeHarness harness=new FacadeHarness()) {
				FakePage page=Page8();
				page.RowsSent=24;
				harness.Fake.ListPages.Add(page);
				Assert.IsTrue(EZTwain.OpenDefaultSource());
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				IntPtr hdib=EZTwain.Acquire(IntPtr.Zero);
				Assert.AreNotEqual(IntPtr.Zero,hdib,EZTwain.LastErrorText());
				Assert.AreEqual(Height,EZTwain.DIB_Height(hdib));
				EZTwain.DIB_Free(hdib);
				Assert.AreEqual(0,harness.Ui.ListNotices.Count,"Scanners announce longer pages than they scan: no alarm.");
				StringAssert.Contains(File.ReadAllText(harness.PathCaptureLog),"16 of 40 rows did not arrive whole");
			}
		}

		#region The builders
		private static void AddStrip(Action<IntPtr,int,TW_IMAGEMEMXFER> actionAdd,int bytesPerSample,int xOffset,int columns,int yOffset,int rows,
			uint bytesWritten=0)
		{
			byte[] arrayBytes=Enumerable.Repeat((byte)7,columns*bytesPerSample*rows).ToArray();
			if(bytesWritten>0) {
				Array.Clear(arrayBytes,(int)bytesWritten,arrayBytes.Length-(int)bytesWritten);
			}
			IntPtr p=Marshal.AllocHGlobal(arrayBytes.Length);
			try {
				Marshal.Copy(arrayBytes,0,p,arrayBytes.Length);
				actionAdd(p,arrayBytes.Length,new TW_IMAGEMEMXFER { Compression=Tw.TWCP_NONE,BytesPerRow=(uint)(columns*bytesPerSample),Columns=(uint)columns,
					Rows=(uint)rows,XOffset=(uint)xOffset,YOffset=(uint)yOffset,BytesWritten=bytesWritten });
			}
			finally {
				Marshal.FreeHGlobal(p);
			}
		}

		[TestMethod]
		public void ATileIsMissing_EveryRowIsNamed_WithItsShareOfTheImage() {
			Gray16Builder gray16Builder=new Gray16Builder(8,4,false);
			AddStrip(gray16Builder.AddStrip,2,0,6,0,4);
			ushort[] samples=gray16Builder.Build();
			Assert.AreEqual(4,gray16Builder.MissingRows.Count);
			StringAssert.Contains(gray16Builder.MissingRows.GetStaffText(),"25% of it is missing, in every row");
			Assert.AreEqual(0x0707,samples[5]);
			DibBuilder dibBuilder=new DibBuilder(8,4,8,Tw.TWPT_GRAY,null,false,300,300);
			AddStrip(dibBuilder.AddStrip,1,0,6,0,4);
			DibImage dib=dibBuilder.Build(true);
			StringAssert.Contains(dibBuilder.MissingRows.GetStaffText(),"25% of it is missing, in every row");
			Assert.AreEqual(7,dib.Data[dib.PixelOffset+5]);
		}

		[TestMethod]
		public void RowsInTheMiddle_AndSeveralPlaces_InWords() {
			Gray16Builder gray16Builder=new Gray16Builder(2,10,false);
			AddStrip(gray16Builder.AddStrip,2,0,2,0,4);
			AddStrip(gray16Builder.AddStrip,2,0,2,5,5);
			gray16Builder.Build();
			StringAssert.Contains(gray16Builder.MissingRows.GetStaffText(),"10% of it is missing, in the middle as the sensor sent it (row 5 of 10)");
			gray16Builder=new Gray16Builder(2,10,false);
			AddStrip(gray16Builder.AddStrip,2,0,2,2,3);
			gray16Builder.Build();
			StringAssert.Contains(gray16Builder.MissingRows.GetStaffText(),"70% of it is missing, in 2 places as the sensor sent it (rows 1 to 2, 6 to 10 of 10)");
		}

		///<summary>A source that fills the whole strip and says less: what it filled is an image, not a gap.</summary>
		[TestMethod]
		public void BytesWrittenTooSmall_WhatTheBufferHoldsCounts() {
			Gray16Builder gray16Builder=new Gray16Builder(2,2,false);
			byte[] arrayBytes={ 1,0,2,0,3,0,4,0 };
			IntPtr p=Marshal.AllocHGlobal(arrayBytes.Length);
			try {
				Marshal.Copy(arrayBytes,0,p,arrayBytes.Length);
				gray16Builder.AddStrip(p,arrayBytes.Length,new TW_IMAGEMEMXFER { Compression=Tw.TWCP_NONE,BytesPerRow=4,Columns=2,Rows=2,BytesWritten=4 });
			}
			finally {
				Marshal.FreeHGlobal(p);
			}
			CollectionAssert.AreEqual(new ushort[] { 1,2,3,4 },gray16Builder.Build());
			Assert.IsNull(gray16Builder.MissingRows);
			gray16Builder=new Gray16Builder(2,2,false);
			AddStrip(gray16Builder.AddStrip,2,0,2,0,2,bytesWritten:4);
			gray16Builder.Build();
			Assert.AreEqual(1,gray16Builder.MissingRows.Count,"The second row was neither announced nor filled.");
		}

		[TestMethod]
		public void SmallDepthsAndColor_StripedToo() {
			DibBuilder dibBuilder=new DibBuilder(16,2,1,Tw.TWPT_BW,null,false,300,300);
			dibBuilder.AddRow(0,new byte[] { 0xA5,0xA5 });
			DibImage dib=dibBuilder.Build(true);
			Assert.AreEqual(0xA5,dib.Data[dib.PixelOffset+dib.Stride],"The row that came.");
			CollectionAssert.AreEqual(new byte[] { 0xFE,0x01 },dib.Data.Skip(dib.PixelOffset).Take(2).ToArray(),"Row 1: x 0 to 6 and 15.");
			dibBuilder=new DibBuilder(8,2,24,Tw.TWPT_RGB,null,false,300,300);
			dibBuilder.AddRow(0,Enumerable.Repeat((byte)9,24).ToArray());
			dib=dibBuilder.Build(true);
			CollectionAssert.AreEqual(Enumerable.Repeat((byte)128,21).Concat(new byte[] { 0,0,0 }).ToArray(),dib.Data.Skip(dib.PixelOffset).Take(24).ToArray());
		}
		#endregion The builders
	}
}
