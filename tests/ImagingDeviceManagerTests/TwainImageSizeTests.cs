// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.IO;
using System.Linq;
using ImagingDeviceManager.Acquire;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Imaging;
using ImagingDeviceManager.TwainProtocol;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingDeviceManager.Tests {
	///<summary>A source that announces an image larger than any image is: refused as a whole before memory is taken for it, on every way an image comes,
	///with the reason in the log and for staff. The sizes here are over the limit on one side only, so that a test without the limit takes little
	///memory.</summary>
	[TestClass]
	public class TwainImageSizeTests {
		private const int TooWide=ImageSizeLimit.MaxSide+1;

		private static FakePage Page8() {
			return SessionHarness.Exposure(6);
		}

		private static void AssertRefused(FakePage page,int bits,string announced) {
			using(CaptureSessionHarness harness=new CaptureSessionHarness()) {
				harness.Helper.ListExposures.Clear();
				harness.Helper.ListExposures.Add(page);
				harness.OpenOrFail();
				TwainCaptureEnded ended=harness.WaitForEnded(harness.Capture.Enable(new TwainEnableRequest { Bits=bits }));
				Assert.AreEqual(TwainCaptureEndReason.TransferFailed,ended.Reason,harness.LogText);
				Assert.IsTrue(ended.SourceMayHoldImages);
				Assert.AreEqual(0,harness.Images.Count,"Refused as a whole.");
				StringAssert.Contains(ended.ErrorText,announced);
				Assert.IsTrue(harness.HasLog("refused: The device's software announced an image of "+announced),harness.LogText);
				Assert.IsNull(ended.LayoutUnusableText,"The depth is not at fault: the next image is still asked for at 16 bits.");
				harness.Helper.ListExposures[0]=TwainCapturePathTests.ExposureWith16(6,5);
				TwainCaptureEnded endedNext=harness.WaitForEnded(harness.Capture.Enable(new TwainEnableRequest { Bits=16 }));
				Assert.AreEqual(TwainCaptureEndReason.Completed,endedNext.Reason,"The session goes on.\r\n"+harness.LogText);
				Assert.AreEqual(1,harness.Images.Count);
			}
		}

		[TestMethod]
		public void Bits16_TooWide_Refused() {
			FakePage page=TwainCapturePathTests.ExposureWith16(6,5);
			page.Original16.WidthAnnounced=TooWide;
			AssertRefused(page,16,TooWide+" x 5 points");
		}

		[TestMethod]
		public void Bits16_TooHigh_Refused() {
			FakePage page=TwainCapturePathTests.ExposureWith16(6,5);
			page.Original16.HeightAnnounced=TooWide;
			AssertRefused(page,16,"6 x "+TooWide+" points");
		}

		[TestMethod]
		public void Bits8_TooWide_Refused() {
			FakePage page=Page8();//no 16-bit original: 8 bits over memory transfer
			page.WidthAnnounced=TooWide;
			AssertRefused(page,16,TooWide+" x 5 points");
		}

		[TestMethod]
		public void Native_TooHigh_InTheImagesOwnHeader_Refused() {
			FakePage page=Page8();
			BitConverter.GetBytes(-TooWide).CopyTo(page.NativeDib,8);//biHeight, from the top
			AssertRefused(page,8,"6 x "+TooWide+" points");
		}

		[TestMethod]
		public void MountAcquire_NothingGoesToTheCaller_AndTheMessageSaysWhy() {
			using(FacadeHarness harness=new FacadeHarness()) {
				FakePage page=Page8();
				page.WidthAnnounced=TooWide;
				harness.Fake.ListPages.Add(page);
				Assert.IsTrue(EZTwain.OpenSource("Fake Sensor"));
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				Assert.AreEqual(IntPtr.Zero,EZTwain.Acquire(IntPtr.Zero));
				StringAssert.StartsWith(EZTwain.LastErrorText(),CaptureNoticeText.ImageNotReceived);
				StringAssert.Contains(EZTwain.LastErrorText(),TooWide+" x 5 points");
				StringAssert.Contains(File.ReadAllText(harness.PathCaptureLog),TooWide+" x 5 points");
			}
		}

		///<summary>A source that does not say the height (a document feeder): the rows that come are counted.</summary>
		[TestMethod]
		public void Scan_HeightUnknown_TooManyRows_Refused() {
			using(FacadeHarness harness=new FacadeHarness()) {
				harness.Fake.ListPages.Add(FakePage.CreateGray8(2,TooWide,300,(x,y) => 9));
				harness.Fake.IsImageLengthUnknown=true;
				harness.Fake.MaxRowsPerStrip=1000;
				Assert.IsTrue(EZTwain.OpenDefaultSource());
				Assert.IsTrue(EZTwain.SetXferMech(EZTwain.XFERMECH_MEMORY));
				Assert.AreEqual(IntPtr.Zero,EZTwain.Acquire(IntPtr.Zero));
				StringAssert.Contains(EZTwain.LastErrorText(),"more than "+ImageSizeLimit.MaxSide+" rows");
			}
		}

		[TestMethod]
		public void Gray16Builder_HeightUnknown_TooManyRows_SaysSo() {
			Gray16Builder gray16Builder=new Gray16Builder(1,-1,false);
			IntPtr p=System.Runtime.InteropServices.Marshal.AllocHGlobal(2);
			try {
				gray16Builder.AddStrip(p,2,new TW_IMAGEMEMXFER { Compression=Tw.TWCP_NONE,BytesPerRow=2,Columns=1,Rows=1,YOffset=ImageSizeLimit.MaxSide-1 });
				Assert.IsNull(gray16Builder.SizeProblem);
				gray16Builder.AddStrip(p,2,new TW_IMAGEMEMXFER { Compression=Tw.TWCP_NONE,BytesPerRow=2,Columns=1,Rows=1,YOffset=ImageSizeLimit.MaxSide });
				StringAssert.Contains(gray16Builder.SizeProblem,"more than "+ImageSizeLimit.MaxSide+" rows");
			}
			finally {
				System.Runtime.InteropServices.Marshal.FreeHGlobal(p);
			}
		}

		[TestMethod]
		public void WhatIsAccepted() {
			Assert.IsNull(ImageSizeLimit.GetProblem(1000,1500,16),"An intraoral X-ray.");
			Assert.IsNull(ImageSizeLimit.GetProblem(6000,3000,16),"A panoramic image, twice as fine as usual.");
			Assert.IsNull(ImageSizeLimit.GetProblem(14040,19860,24),"A large page at 1200 dpi in color.");
			Assert.IsNull(ImageSizeLimit.GetProblem(ImageSizeLimit.MaxSide,ImageSizeLimit.MaxSide,8));
			Assert.IsNotNull(ImageSizeLimit.GetProblem(ImageSizeLimit.MaxSide,ImageSizeLimit.MaxSide,16),"Each side is accepted, but it is 2 GB.");
			Assert.IsNotNull(ImageSizeLimit.GetProblem(int.MaxValue,int.MaxValue,64),"Counted without an overflow.");
			Assert.IsNotNull(ImageSizeLimit.GetProblem(TooWide,-1,8),"The width counts although the height is not known.");
			Assert.IsNull(ImageSizeLimit.GetProblem(5000,-1,24));
		}
	}
}
