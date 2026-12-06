// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using ImagingDeviceManager.Capture;

namespace ImagingDeviceManager.Imaging {
	///<summary>The outcome of DisplayDibCheck.Check: the display image accepted, with the orientation and the rendering it was accepted with, or
	///refused with a reason.</summary>
	public sealed class DisplayDibCheckResult {
		public bool IsAccepted { get; set; }
		///<summary>Why the display image was refused, one sentence without a full stop ("biBitCount 24, not 8"); "" when accepted.</summary>
		public string Reason { get; set; }="";
		///<summary>The packed DIB, exactly the length its header describes; null when refused.</summary>
		public byte[] Dib { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
		///<summary>display.adjustments.rotate: 0, 90, 180 or 270 (0 when not reported).</summary>
		public int Rotate { get; set; }
		///<summary>display.adjustments.flip: none, h, v or both ("none" when not reported).</summary>
		public string Flip { get; set; }=DisplayDibCheck.FlipNone;
		///<summary>display.rendering, bounded to 32 characters with control characters removed; "" when the metadata did not report it.</summary>
		public string Rendering { get; set; }="";
		///<summary>The metadata had a display object: false when it had no display member, or no metadata at all ("not reported").</summary>
		public bool IsReported { get; set; }
		///<summary>display.adjustments as recorded (CaptureDisplayMember.AdjustmentsText), "" when none.</summary>
		public string Adjustments { get; set; }="";

		public static DisplayDibCheckResult Refuse(string reason) {
			return new DisplayDibCheckResult { IsAccepted=false,Reason=reason??"" };
		}
	}

	///<summary>Checks the display image a source hands over beside a 16-bit original (IMG-DISP, docs/specs/xray-display-rendering.md 4.3). The
	///image is untrusted device input: only one layout is accepted (a 40-byte BITMAPINFOHEADER, 8 bits, BI_RGB, bottom-up, the ascending grey
	///palette of 256 entries), every size is bounded before anything is copied, and any rule that does not hold refuses it as a whole. Pure: no
	///TWAIN state, no I/O. The first stage (CopyBounded) runs on the locked handle in state 7; the second (Check) on the copy, with the original's
	///size and resolution and the metadata's display member, and again on a file read back from the journal or the quarantine.</summary>
	public static class DisplayDibCheck {
		public const int HeaderSize=40;
		public const int PaletteEntries=256;
		public const int PaletteSize=PaletteEntries*4;
		///<summary>The largest width or height accepted.</summary>
		public const int MaxSide=8192;
		///<summary>The largest packed DIB accepted, header and palette included.</summary>
		public const long MaxBytes=64L*1024*1024;
		///<summary>The longest rendering name recorded.</summary>
		public const int RenderingMax=32;
		public const string FlipNone="none";
		public const string FlipHorizontal="h";
		public const string FlipVertical="v";
		public const string FlipBoth="both";
		private const int BI_RGB=0;
		private const int BI_RLE8=1;
		private const int BI_RLE4=2;
		private const int BI_BITFIELDS=3;
		private const double MetersPerInch=0.0254;

		///<summary>Stage 1, on the locked handle: reads the 40-byte header only when at least 40 bytes are readable, checks it (CheckHeader), then
		///copies exactly the length it describes when no more than readableBytes; nothing past it is read. readableBytes is the allocator's block
		///size when it knows it, bounded by the committed readable memory at p (VirtualQuery) and MaxBytes. Null with reason when refused.</summary>
		public static byte[] CopyBounded(IntPtr p,long readableBytes,out string reason) {
			reason="";
			if(p==IntPtr.Zero) {
				reason="the handle could not be locked";
				return null;
			}
			if(readableBytes<HeaderSize) {
				reason="only "+readableBytes.ToString(CultureInfo.InvariantCulture)+" bytes are readable, fewer than the 40-byte header";
				return null;
			}
			byte[] header=new byte[HeaderSize];
			Marshal.Copy(p,header,0,HeaderSize);
			long length;
			reason=CheckHeader(header,out length);
			if(reason!="") {
				return null;
			}
			if(length>readableBytes) {
				reason="the block holds "+readableBytes.ToString(CultureInfo.InvariantCulture)+" bytes, fewer than the "
					+length.ToString(CultureInfo.InvariantCulture)+" its header describes";
				return null;
			}
			byte[] dib=new byte[length];
			Marshal.Copy(p,dib,0,(int)length);
			return dib;
		}

		///<summary>The header rules, on the first 40 bytes of dib: biSize 40, biWidth and biHeight 1 to 8192 with biHeight positive (bottom-up),
		///biPlanes 1, biBitCount 8, BI_RGB, biSizeImage 0 or stride x height, biClrUsed and biClrImportant 0 or 256, both resolutions above 0, and
		///a length (40 + 1024 + stride x height, computed in 64 bits) of at most MaxBytes. "" when every rule holds, with expectedLength; otherwise
		///the first rule that does not.</summary>
		public static string CheckHeader(byte[] dib,out long expectedLength) {
			expectedLength=0;
			if(dib==null || dib.Length<HeaderSize) {
				return "the display image is shorter than the 40-byte header";
			}
			int biSize=BitConverter.ToInt32(dib,0);
			int biWidth=BitConverter.ToInt32(dib,4);
			int biHeight=BitConverter.ToInt32(dib,8);
			int biPlanes=BitConverter.ToUInt16(dib,12);
			int biBitCount=BitConverter.ToUInt16(dib,14);
			int biCompression=BitConverter.ToInt32(dib,16);
			uint biSizeImage=BitConverter.ToUInt32(dib,20);
			int biXPelsPerMeter=BitConverter.ToInt32(dib,24);
			int biYPelsPerMeter=BitConverter.ToInt32(dib,28);
			uint biClrUsed=BitConverter.ToUInt32(dib,32);
			uint biClrImportant=BitConverter.ToUInt32(dib,36);
			if(biSize!=HeaderSize) {
				return "biSize "+Int(biSize)+", not 40"+(biSize==108 ? " (a BITMAPV4HEADER)" : (biSize==124 ? " (a BITMAPV5HEADER)" : ""));
			}
			if(biWidth<1 || biWidth>MaxSide) {
				return "biWidth "+Int(biWidth)+", not 1 to "+Int(MaxSide);
			}
			if(biHeight<0) {
				return "biHeight "+Int(biHeight)+": a top-down image, not bottom-up";
			}
			if(biHeight<1 || biHeight>MaxSide) {
				return "biHeight "+Int(biHeight)+", not 1 to "+Int(MaxSide);
			}
			if(biPlanes!=1) {
				return "biPlanes "+Int(biPlanes)+", not 1";
			}
			if(biBitCount!=8) {
				return "biBitCount "+Int(biBitCount)+", not 8";
			}
			if(biCompression!=BI_RGB) {
				return "biCompression "+DescribeCompression(biCompression)+", not BI_RGB";
			}
			long stride=GetStride(biWidth);
			long sizePixels=stride*biHeight;
			if(biSizeImage!=0 && biSizeImage!=sizePixels) {
				return "biSizeImage "+biSizeImage.ToString(CultureInfo.InvariantCulture)+", not 0 or "+sizePixels.ToString(CultureInfo.InvariantCulture);
			}
			if(biClrUsed!=0 && biClrUsed!=PaletteEntries) {
				return "biClrUsed "+biClrUsed.ToString(CultureInfo.InvariantCulture)+", not 0 or 256";
			}
			if(biClrImportant!=0 && biClrImportant!=PaletteEntries) {
				return "biClrImportant "+biClrImportant.ToString(CultureInfo.InvariantCulture)+", not 0 or 256";
			}
			if(biXPelsPerMeter<=0 || biYPelsPerMeter<=0) {
				return "the resolution is "+Int(biXPelsPerMeter)+" x "+Int(biYPelsPerMeter)+" pixels per metre, not above 0";
			}
			long length=HeaderSize+PaletteSize+sizePixels;
			if(length>MaxBytes) {
				return "it is "+length.ToString(CultureInfo.InvariantCulture)+" bytes, more than the "+MaxBytes.ToString(CultureInfo.InvariantCulture)
					+" accepted";
			}
			expectedLength=length;
			return "";
		}

		///<summary>Stage 2: every rule of docs/specs/xray-display-rendering.md 4.3 on a copied DIB. widthOriginal, heightOriginal and the resolution
		///are the 16-bit original's (DAT_IMAGEINFO); itemAsked the display item; display the metadata's display member (null: no metadata, or no
		///display member). The DIB must hold at least the length its header describes; exactly that many bytes are kept. Never throws.</summary>
		public static DisplayDibCheckResult Check(byte[] dib,int widthOriginal,int heightOriginal,double xDpiOriginal,double yDpiOriginal,ushort itemAsked,
			CaptureDisplayMember display)
		{
			try {
				return CheckInner(dib,widthOriginal,heightOriginal,xDpiOriginal,yDpiOriginal,itemAsked,display);
			}
			catch(Exception ex) {
				return DisplayDibCheckResult.Refuse("it could not be checked ("+ex.GetType().Name+")");
			}
		}

		private static DisplayDibCheckResult CheckInner(byte[] dib,int widthOriginal,int heightOriginal,double xDpiOriginal,double yDpiOriginal,
			ushort itemAsked,CaptureDisplayMember display)
		{
			long length;
			string reason=CheckHeader(dib,out length);
			if(reason!="") {
				return DisplayDibCheckResult.Refuse(reason);
			}
			if(dib.Length<length) {
				return DisplayDibCheckResult.Refuse("it holds "+dib.Length.ToString(CultureInfo.InvariantCulture)+" bytes, fewer than the "
					+length.ToString(CultureInfo.InvariantCulture)+" its header describes");
			}
			int width=BitConverter.ToInt32(dib,4);
			int height=BitConverter.ToInt32(dib,8);
			//The palette, exactly: entry i is blue i, green i, red i, reserved 0.
			for(int i=0;i<PaletteEntries;i++) {
				int offset=HeaderSize+i*4;
				if(dib[offset]!=i || dib[offset+1]!=i || dib[offset+2]!=i) {
					return DisplayDibCheckResult.Refuse("palette entry "+Int(i)+" is ("+Int(dib[offset+2])+", "+Int(dib[offset+1])+", "+Int(dib[offset])
						+"), not the ascending grey ramp");
				}
				if(dib[offset+3]!=0) {
					return DisplayDibCheckResult.Refuse("palette entry "+Int(i)+" has its reserved byte set");
				}
			}
			//The orientation the source reports (owner, 2026-12-02, Q6).
			int rotate=0;
			string flip=FlipNone;
			bool isReported=false;
			string rendering="";
			string adjustments="";
			CaptureDisplayPresence presence=display==null ? CaptureDisplayPresence.Absent : display.Presence;
			switch(presence) {
				case CaptureDisplayPresence.Null:
					return DisplayDibCheckResult.Refuse("the metadata says display: null, but the item answered with an image");
				case CaptureDisplayPresence.NotAnObject:
					return DisplayDibCheckResult.Refuse("the metadata's display member is not an object");
				case CaptureDisplayPresence.Object:
					isReported=true;
					if(!display.IsAdjustmentsReadable) {
						return DisplayDibCheckResult.Refuse("display.adjustments is not an object, so the orientation cannot be read");
					}
					if(!display.IsRotateReadable) {
						return DisplayDibCheckResult.Refuse("display.adjustments.rotate is not a whole number");
					}
					rotate=display.Rotate??0;
					if(rotate!=0 && rotate!=90 && rotate!=180 && rotate!=270) {
						return DisplayDibCheckResult.Refuse("display.adjustments.rotate is "+Int(rotate)+", not 0, 90, 180 or 270");
					}
					if(!display.IsFlipReadable) {
						return DisplayDibCheckResult.Refuse("display.adjustments.flip is not a string");
					}
					flip=display.Flip==null ? FlipNone : display.Flip;
					if(flip!=FlipNone && flip!=FlipHorizontal && flip!=FlipVertical && flip!=FlipBoth) {
						return DisplayDibCheckResult.Refuse("display.adjustments.flip is \""+Bound(flip,RenderingMax)+"\", not none, h, v or both");
					}
					rendering=Bound(display.Rendering,RenderingMax);
					adjustments=display.AdjustmentsText;
					break;
			}
			//The size, against that orientation: never scaled or cropped.
			bool isExchanged=rotate==90 || rotate==270;
			int widthExpected=isExchanged ? heightOriginal : widthOriginal;
			int heightExpected=isExchanged ? widthOriginal : heightOriginal;
			if(width!=widthExpected || height!=heightExpected) {
				string sizes="the display image is "+Int(width)+" x "+Int(height)+", the original "+Int(widthOriginal)+" x "+Int(heightOriginal);
				if(!isExchanged && width==heightOriginal && height==widthOriginal && width!=height) {
					return DisplayDibCheckResult.Refuse(sizes+": exchanged without a reported rotation");
				}
				if(isExchanged && width==widthOriginal && height==heightOriginal) {
					return DisplayDibCheckResult.Refuse(sizes+": not exchanged although rotate "+Int(rotate)+" is reported");
				}
				return DisplayDibCheckResult.Refuse(sizes+(isExchanged ? " (rotated "+Int(rotate)+")" : "")+": scaled or cropped");
			}
			//The resolution: the original's, the axes exchanged under a rotation of 90 or 270, within the rounding.
			int xPelsPerMeter=BitConverter.ToInt32(dib,24);
			int yPelsPerMeter=BitConverter.ToInt32(dib,28);
			if(xDpiOriginal<=0 || yDpiOriginal<=0) {
				return DisplayDibCheckResult.Refuse("the original has no resolution to compare the display image's with");
			}
			long xExpected=(long)Math.Round((isExchanged ? yDpiOriginal : xDpiOriginal)/MetersPerInch);
			long yExpected=(long)Math.Round((isExchanged ? xDpiOriginal : yDpiOriginal)/MetersPerInch);
			if(Math.Abs(xPelsPerMeter-xExpected)>1 || Math.Abs(yPelsPerMeter-yExpected)>1) {
				return DisplayDibCheckResult.Refuse("the resolution is "+Int(xPelsPerMeter)+" x "+Int(yPelsPerMeter)+" pixels per metre, the original's "
					+xExpected.ToString(CultureInfo.InvariantCulture)+" x "+yExpected.ToString(CultureInfo.InvariantCulture));
			}
			//The metadata.
			if(presence==CaptureDisplayPresence.Object) {
				if(display.Item!=itemAsked) {
					return DisplayDibCheckResult.Refuse("display.item is "+(display.Item==null ? "missing" : Int(display.Item.Value))+", not the item asked for ("
						+Int(itemAsked)+")");
				}
				if(display.Width!=width || display.Height!=height) {
					return DisplayDibCheckResult.Refuse("the metadata gives the display image as "+(display.Width==null ? "?" : Int(display.Width.Value))+" x "
						+(display.Height==null ? "?" : Int(display.Height.Value))+", the image is "+Int(width)+" x "+Int(height));
				}
			}
			byte[] dibKept=dib;
			if(dib.Length!=length) {
				dibKept=new byte[length];
				Buffer.BlockCopy(dib,0,dibKept,0,(int)length);
			}
			return new DisplayDibCheckResult {
				IsAccepted=true,
				Dib=dibKept,
				Width=width,
				Height=height,
				Rotate=rotate,
				Flip=flip,
				Rendering=rendering,
				IsReported=isReported,
				Adjustments=adjustments??"",
			};
		}

		///<summary>(width x 8 + 31) / 32 x 4, in 64 bits.</summary>
		public static long GetStride(int width) {
			return ((long)width*8+31)/32*4;
		}

		///<summary>text without control characters, trimmed, at most max characters; "" for null.</summary>
		public static string Bound(string text,int max) {
			if(text==null) {
				return "";
			}
			StringBuilder stringBuilder=new StringBuilder();
			foreach(char c in text) {
				if(!char.IsControl(c)) {
					stringBuilder.Append(c);
				}
			}
			string bounded=stringBuilder.ToString().Trim();
			return bounded.Length>max ? bounded.Substring(0,max) : bounded;
		}

		private static string DescribeCompression(int compression) {
			switch(compression) {
				case BI_RLE8: return "BI_RLE8";
				case BI_RLE4: return "BI_RLE4";
				case BI_BITFIELDS: return "BI_BITFIELDS";
				default: return Int(compression);
			}
		}

		private static string Int(int value) {
			return value.ToString(CultureInfo.InvariantCulture);
		}
	}
}
