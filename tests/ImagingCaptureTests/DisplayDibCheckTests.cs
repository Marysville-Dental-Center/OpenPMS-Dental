// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using ImagingCapture.Metadata;
using ImagingDeviceManager.Capture;
using ImagingDeviceManager.Imaging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingCapture.Tests {
	///<summary>IMG-DISP-1 (docs/specs/xray-display-rendering.md 4.3, 6.2): DisplayDibCheck, one test per rule with a crafted DIB, and the capture
	///metadata's display member as the parser reads it. The display image is untrusted device input: only one layout, refused as a whole.</summary>
	[TestClass]
	public class DisplayDibCheckTests {
		private const ushort Item=0x8001;
		private const int Width=30;
		private const int Height=20;
		private const double Dpi=1270;//50000 pixels per metre

		private static byte[] Valid(int width=Width,int height=Height) {
			return TestImages.Dib8Gray(width,height,(x,y) => (byte)(x*3+y));
		}

		private static CaptureDisplayMember Reported(int width=Width,int height=Height,int? rotate=null,string flip=null) {
			CaptureDisplayMember display=new CaptureDisplayMember { Presence=CaptureDisplayPresence.Object,Item=Item,Width=width,Height=height,
				Rendering="vendor8-hd" };
			if(rotate!=null || flip!=null) {
				display.HasAdjustments=true;
				display.Rotate=rotate;
				display.Flip=flip;
				if(rotate!=null) {
					display.ListAdjustments.Add(new KeyValuePair<string,string>("rotate",rotate.Value.ToString()));
				}
				if(flip!=null) {
					display.ListAdjustments.Add(new KeyValuePair<string,string>("flip",flip));
				}
			}
			return display;
		}

		private static DisplayDibCheckResult Check(byte[] dib,CaptureDisplayMember display=null,int widthOriginal=Width,int heightOriginal=Height,
			double xDpi=Dpi,double yDpi=Dpi)
		{
			return DisplayDibCheck.Check(dib,widthOriginal,heightOriginal,xDpi,yDpi,Item,display);
		}

		private static void AssertRefused(DisplayDibCheckResult result,string fragment) {
			Assert.IsFalse(result.IsAccepted,"Expected a refusal containing \""+fragment+"\".");
			Assert.IsNull(result.Dib,"Refused as a whole.");
			StringAssert.Contains(result.Reason,fragment);
		}

		private static void SetInt32(byte[] dib,int offset,int value) {
			BitConverter.GetBytes(value).CopyTo(dib,offset);
		}

		private static void SetUInt16(byte[] dib,int offset,int value) {
			BitConverter.GetBytes((ushort)value).CopyTo(dib,offset);
		}

		#region Accepted
		[TestMethod]
		public void Valid_WithMetadata_Accepted_Recorded() {
			byte[] dib=Valid();
			DisplayDibCheckResult result=Check(dib,Reported());
			Assert.IsTrue(result.IsAccepted,result.Reason);
			CollectionAssert.AreEqual(dib,result.Dib);
			Assert.AreEqual("vendor8-hd",result.Rendering);
			Assert.IsTrue(result.IsReported);
			Assert.AreEqual(0,result.Rotate);
			Assert.AreEqual("none",result.Flip);
			Assert.AreEqual("",result.Adjustments);
		}

		[TestMethod]
		public void Valid_WithoutMetadata_Accepted_NotReported_NeutralOrientation() {
			DisplayDibCheckResult result=Check(Valid(),null);
			Assert.IsTrue(result.IsAccepted,result.Reason);
			Assert.IsFalse(result.IsReported);
			Assert.AreEqual("",result.Rendering);
			Assert.AreEqual(0,result.Rotate);
		}

		[TestMethod]
		public void ZeroInsteadOf256_AndZeroSizeImage_Accepted() {
			byte[] dib=Valid();
			SetInt32(dib,20,0);//biSizeImage
			SetInt32(dib,32,0);//biClrUsed
			SetInt32(dib,36,0);//biClrImportant
			Assert.IsTrue(Check(dib,Reported()).IsAccepted);
			SetInt32(dib,36,256);
			Assert.IsTrue(Check(dib,Reported()).IsAccepted,"The source's 256 is accepted too.");
		}

		[TestMethod]
		public void LongerThanItsHeader_KeptToTheDescribedLength() {
			byte[] dib=Valid();
			byte[] longer=new byte[dib.Length+50];
			dib.CopyTo(longer,0);
			DisplayDibCheckResult result=Check(longer,Reported());
			Assert.IsTrue(result.IsAccepted,result.Reason);
			Assert.AreEqual(dib.Length,result.Dib.Length);
		}

		[TestMethod]
		public void Window8_AndUnknownRenderingName_Recorded() {
			CaptureDisplayMember display=Reported();
			display.Rendering="window8";
			Assert.AreEqual("window8",Check(Valid(),display).Rendering);
			display.Rendering="some-other\u0001name-that-is-much-longer-than-thirty-two-characters";
			DisplayDibCheckResult result=Check(Valid(),display);
			Assert.IsTrue(result.IsAccepted,"An unknown name does not refuse it.");
			Assert.AreEqual(32,result.Rendering.Length,"Bounded to 32 characters.");
			Assert.IsFalse(result.Rendering.Contains("\u0001"),"Control characters removed.");
		}
		#endregion Accepted

		#region Header
		[TestMethod]
		public void Header108Or124_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,0,108);
			AssertRefused(Check(dib),"biSize 108");
			SetInt32(dib,0,124);
			AssertRefused(Check(dib),"BITMAPV5HEADER");
		}

		[TestMethod]
		public void BitCount24Or16_Refused() {
			byte[] dib=Valid();
			SetUInt16(dib,14,24);
			AssertRefused(Check(dib),"biBitCount 24, not 8");
			SetUInt16(dib,14,16);
			AssertRefused(Check(dib),"biBitCount 16");
		}

		[TestMethod]
		public void Rle8AndBitfields_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,16,1);
			AssertRefused(Check(dib),"BI_RLE8");
			SetInt32(dib,16,3);
			AssertRefused(Check(dib),"BI_BITFIELDS");
		}

		[TestMethod]
		public void Colours128_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,32,128);
			AssertRefused(Check(dib),"biClrUsed 128");
			dib=Valid();
			SetInt32(dib,36,128);
			AssertRefused(Check(dib),"biClrImportant 128");
		}

		[TestMethod]
		public void TopDown_Refused() {
			AssertRefused(Check(TestImages.Dib8Gray(Width,Height,(x,y) => 1,isTopDown:true)),"top-down");
		}

		[TestMethod]
		public void ZeroOrNegativeSizes_And8193Wide_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,4,0);
			AssertRefused(Check(dib),"biWidth 0");
			SetInt32(dib,4,-5);
			AssertRefused(Check(dib),"biWidth -5");
			dib=Valid();
			SetInt32(dib,8,0);
			AssertRefused(Check(dib),"biHeight 0");
			dib=Valid();
			SetInt32(dib,4,8193);
			AssertRefused(Check(dib),"biWidth 8193");
		}

		[TestMethod]
		public void Planes2_Refused() {
			byte[] dib=Valid();
			SetUInt16(dib,12,2);
			AssertRefused(Check(dib),"biPlanes 2");
		}

		[TestMethod]
		public void WrongSizeImage_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,20,123);
			AssertRefused(Check(dib),"biSizeImage 123");
		}

		[TestMethod]
		public void ZeroResolution_Refused() {
			byte[] dib=Valid();
			SetInt32(dib,24,0);
			AssertRefused(Check(dib),"not above 0");
		}

		[TestMethod]
		public void LengthOver64MiB_Refused_BeforeAnyCopy() {
			byte[] header=new byte[40];
			Array.Copy(Valid(),header,40);
			SetInt32(header,4,8192);
			SetInt32(header,8,8192);
			SetInt32(header,20,0);
			long length;
			StringAssert.Contains(DisplayDibCheck.CheckHeader(header,out length),"more than the 67108864");
			Assert.AreEqual(0,length);
		}

		[TestMethod]
		public void BlockShorterThanComputedLength_Refused() {
			byte[] dib=Valid();
			byte[] shorter=new byte[dib.Length-1];
			Array.Copy(dib,shorter,shorter.Length);
			AssertRefused(Check(shorter),"fewer than the");
		}
		#endregion Header

		#region Palette
		[TestMethod]
		public void NonGreyEntry_Refused() {
			byte[] dib=Valid();
			dib[40+7*4+2]=200;//red of entry 7
			AssertRefused(Check(dib),"palette entry 7");
		}

		[TestMethod]
		public void InvertedRamp_Refused() {
			byte[] dib=Valid();
			for(int i=0;i<256;i++) {
				byte level=(byte)(255-i);
				dib[40+i*4]=level;
				dib[40+i*4+1]=level;
				dib[40+i*4+2]=level;
			}
			AssertRefused(Check(dib),"palette entry 0 is (255, 255, 255)");
		}

		[TestMethod]
		public void ReservedByteSet_Refused() {
			byte[] dib=Valid();
			dib[40+100*4+3]=1;
			AssertRefused(Check(dib),"reserved byte");
		}
		#endregion Palette

		#region Size, orientation, resolution
		[TestMethod]
		public void OriginalSizePlusOne_Refused() {
			AssertRefused(Check(Valid(Width+1,Height),Reported(Width+1,Height)),"scaled or cropped");
		}

		[TestMethod]
		public void ExchangedWithoutRotation_Refused() {
			AssertRefused(Check(Valid(Height,Width),Reported(Height,Width)),"exchanged without a reported rotation");
			AssertRefused(Check(Valid(Height,Width),null),"exchanged without a reported rotation");
		}

		[TestMethod]
		public void NotExchangedWithRotate90Or270_Refused() {
			AssertRefused(Check(Valid(),Reported(rotate:90)),"not exchanged although rotate 90");
			AssertRefused(Check(Valid(),Reported(rotate:270)),"not exchanged although rotate 270");
		}

		[TestMethod]
		public void ExchangedWithRotate90And270_Accepted_AxesOfResolutionExchanged() {
			foreach(int rotate in new[] { 90,270 }) {
				byte[] dib=Valid(Height,Width);
				SetInt32(dib,24,40000);
				SetInt32(dib,28,50000);
				DisplayDibCheckResult result=Check(dib,Reported(Height,Width,rotate,"h"),xDpi:1270,yDpi:1016);//y: 40000 pixels per metre
				Assert.IsTrue(result.IsAccepted,result.Reason);
				Assert.AreEqual(rotate,result.Rotate);
				Assert.AreEqual("h",result.Flip);
				Assert.AreEqual("rotate="+rotate+";flip=h",result.Adjustments);
			}
		}

		[TestMethod]
		public void Rotate180AndFlips_SameSize_Accepted() {
			Assert.IsTrue(Check(Valid(),Reported(rotate:180,flip:"both")).IsAccepted);
			Assert.IsTrue(Check(Valid(),Reported(flip:"v")).IsAccepted);
		}

		[TestMethod]
		public void Rotate45_OrRotateAsString_OrFlipX_Refused() {
			AssertRefused(Check(Valid(),Reported(rotate:45)),"rotate is 45");
			CaptureDisplayMember display=Reported();
			display.HasAdjustments=true;
			display.IsRotateReadable=false;//"90" as a string
			AssertRefused(Check(Valid(),display),"rotate is not a whole number");
			AssertRefused(Check(Valid(),Reported(flip:"x")),"flip is \"x\"");
			display=Reported();
			display.HasAdjustments=true;
			display.IsAdjustmentsReadable=false;
			AssertRefused(Check(Valid(),display),"adjustments is not an object");
		}

		[TestMethod]
		public void UnknownAdjustmentMembers_AcceptedAndRecorded() {
			CaptureDisplayMember display=Reported();
			display.HasAdjustments=true;
			display.ListAdjustments.Add(new KeyValuePair<string,string>("brightness","60"));
			display.ListAdjustments.Add(new KeyValuePair<string,string>("glow","a;b"));
			DisplayDibCheckResult result=Check(Valid(),display);
			Assert.IsTrue(result.IsAccepted,result.Reason);
			Assert.AreEqual("brightness=60;glow=a,b",result.Adjustments);
		}

		[TestMethod]
		public void ResolutionTwoPixelsPerMetreOff_Refused_OneAccepted() {
			byte[] dib=Valid();
			SetInt32(dib,24,50002);
			AssertRefused(Check(dib),"pixels per metre");
			SetInt32(dib,24,50001);
			Assert.IsTrue(Check(dib).IsAccepted,"Within the rounding.");
		}

		[TestMethod]
		public void OriginalWithoutResolution_Refused() {
			AssertRefused(Check(Valid(),null,xDpi:0),"no resolution");
		}
		#endregion Size, orientation, resolution

		#region Metadata
		[TestMethod]
		public void MetadataDisagreesOnItem_Width_Height_Refused() {
			CaptureDisplayMember display=Reported();
			display.Item=0x8002;
			AssertRefused(Check(Valid(),display),"display.item is 32770");
			display=Reported();
			display.Item=null;
			AssertRefused(Check(Valid(),display),"display.item is missing");
			AssertRefused(Check(Valid(),Reported(Width+1,Height)),"the metadata gives the display image as 31 x 20");
			AssertRefused(Check(Valid(),Reported(Width,Height-1)),"30 x 19");
		}

		[TestMethod]
		public void DisplayNullWithAHandle_Refused() {
			AssertRefused(Check(Valid(),new CaptureDisplayMember { Presence=CaptureDisplayPresence.Null }),"display: null");
			AssertRefused(Check(Valid(),new CaptureDisplayMember { Presence=CaptureDisplayPresence.NotAnObject }),"not an object");
		}
		#endregion Metadata

		#region Bounded copy
		[TestMethod]
		public void CopyBounded_ReadsOnlyWhatTheHeaderDescribes_AndRefusesAShortBlock() {
			byte[] dib=Valid();
			IntPtr p=Marshal.AllocHGlobal(dib.Length);
			try {
				Marshal.Copy(dib,0,p,dib.Length);
				string reason;
				CollectionAssert.AreEqual(dib,DisplayDibCheck.CopyBounded(p,dib.Length,out reason),reason);
				Assert.IsNull(DisplayDibCheck.CopyBounded(p,dib.Length-1,out reason));
				StringAssert.Contains(reason,"fewer than the");
				Assert.IsNull(DisplayDibCheck.CopyBounded(p,39,out reason));
				StringAssert.Contains(reason,"fewer than the 40-byte header");
				Assert.IsNull(DisplayDibCheck.CopyBounded(IntPtr.Zero,dib.Length,out reason));
			}
			finally {
				Marshal.FreeHGlobal(p);
			}
		}
		#endregion Bounded copy

		#region Parser
		private const string JsonDisplay=@"{""schema"":""capture-metadata/1"",""captureId"":""c-16"",""sequence"":2,""bitsStored"":16,""rendering"":""original"",
""redelivered"":false,""display"":{""item"":32769,""rendering"":""vendor8-hd"",""width"":30,""height"":20,
""adjustments"":{""rotate"":90,""flip"":""H"",""sharpen"":2,""levels"":[0,255],""invert"":false,""note"":""a\u0001b""}}}";

		[TestMethod]
		public void Parser_DisplayObject_ReadAsSent() {
			CaptureMetadataKeys keys=CaptureMetadataParser.ReadKeys(JsonDisplay);
			CaptureDisplayMember display=keys.Display;
			Assert.AreEqual(CaptureDisplayPresence.Object,display.Presence);
			Assert.AreEqual(32769,display.Item);
			Assert.AreEqual(30,display.Width);
			Assert.AreEqual(20,display.Height);
			Assert.AreEqual("vendor8-hd",display.Rendering);
			Assert.AreEqual(90,display.Rotate);
			Assert.AreEqual("h",display.Flip,"Lowercased.");
			Assert.AreEqual("rotate=90;flip=H;sharpen=2;levels=[0,255];invert=false;note=ab",display.AdjustmentsText,
				"In the order received, control characters removed.");
		}

		[TestMethod]
		public void Parser_DisplayNullAbsentOrNotAnObject() {
			Assert.AreEqual(CaptureDisplayPresence.Null,CaptureMetadataParser.ReadKeys(
				@"{""schema"":""capture-metadata/1"",""redelivered"":false,""display"":null}").Display.Presence);
			Assert.AreEqual(CaptureDisplayPresence.Absent,CaptureMetadataParser.ReadKeys(TestImages.Json16Bit12).Display.Presence);
			Assert.AreEqual(CaptureDisplayPresence.NotAnObject,CaptureMetadataParser.ReadKeys(
				@"{""schema"":""capture-metadata/1"",""redelivered"":false,""display"":7}").Display.Presence);
		}

		[TestMethod]
		public void Parser_RotateAsString_FlipAsNumber_AdjustmentsNotObject_Unreadable() {
			CaptureDisplayMember display=CaptureMetadataParser.ReadKeys(JsonDisplay.Replace(@"""rotate"":90",@"""rotate"":""90""")).Display;
			Assert.IsFalse(display.IsRotateReadable);
			display=CaptureMetadataParser.ReadKeys(JsonDisplay.Replace(@"""flip"":""H""",@"""flip"":1")).Display;
			Assert.IsFalse(display.IsFlipReadable);
			display=CaptureMetadataParser.ReadKeys(@"{""schema"":""capture-metadata/1"",""redelivered"":false,""display"":{""item"":32769,""adjustments"":[1]}}").Display;
			Assert.IsFalse(display.IsAdjustmentsReadable);
		}

		[TestMethod]
		public void AdjustmentsText_BoundedTo1000_EndsWithEllipsis() {
			List<KeyValuePair<string,string>> listPairs=new List<KeyValuePair<string,string>>();
			for(int i=0;i<200;i++) {
				listPairs.Add(new KeyValuePair<string,string>("member"+i,"value"+i));
			}
			string text=CaptureDisplayMember.FormatAdjustments(listPairs);
			Assert.AreEqual(1000,text.Length);
			Assert.IsTrue(text.EndsWith("..."));
		}
		#endregion Parser
	}
}
