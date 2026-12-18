// This file is part of the open source dental practice management software derived from Open Dental.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using ImagingCapture.Dicom;
using ImagingCapture.Save;
using ImagingDeviceManager.Capture;

namespace ImagingCapture.UI {
	///<summary>An 8-bit picture of an image for the session window's brief preview: top-down rows with no padding, one grey byte per pixel
	///(IsGray, stride Width) or three bytes B, G, R (stride 3*Width).</summary>
	public sealed class CapturePreviewPixels {
		public int Width { get; set; }
		public int Height { get; set; }
		public bool IsGray { get; set; }
		public byte[] Pixels { get; set; }
		public int Stride => IsGray ? Width : Width*3;
	}

	///<summary>The preview of a received image (design 7.3 step 4): an 8-bit image as delivered (DibDecoder), a 16-bit one through the fixed LUT
	///of its 0.5/99.5 percentile window, as stored (inverted when Polarity=Invert applied). The display transform (the slot's rotation, the
	///operator's Rotate, the mount's flip) is the window's; these are the stored, unrotated rows.</summary>
	public static class CapturePreview {
		///<summary>The picture, or null with error. isInverted: a 16-bit image that was saved inverted (Polarity=Invert in effect).</summary>
		public static CapturePreviewPixels FromImage(AcquiredImage image,bool isInverted,out string error) {
			error="";
			if(image==null) {
				error="No image.";
				return null;
			}
			try {
				if(image.IsGray16 && image.HasDisplayImage) {
					//IMG-DISP-2 (design 4.9): the working image staff will work with, the source's display image as it made it.
					DecodedImage decodedDisplay=DibDecoder.Decode(image.DisplayDib,out error);
					if(decodedDisplay!=null) {
						return new CapturePreviewPixels { Width=decodedDisplay.Width,Height=decodedDisplay.Height,IsGray=decodedDisplay.IsGray,
							Pixels=decodedDisplay.Pixels };
					}
				}
				if(image.IsGray16) {
					return FromGray16(image,isInverted,out error);
				}
				DecodedImage decodedImage=DibDecoder.Decode(image.Dib,out error);
				if(decodedImage==null) {
					return null;
				}
				return new CapturePreviewPixels { Width=decodedImage.Width,Height=decodedImage.Height,IsGray=decodedImage.IsGray,Pixels=decodedImage.Pixels };
			}
			catch(Exception ex) {
				error="The image could not be shown: "+ex.Message;
				return null;
			}
		}

		private static CapturePreviewPixels FromGray16(AcquiredImage image,bool isInverted,out string error) {
			error="";
			ushort[] arrayPixels=image.Gray16;
			if(image.Width<1 || image.Height<1 || arrayPixels.Length<image.Width*image.Height) {
				error="The 16-bit image has fewer samples than its size.";
				return null;
			}
			if(isInverted) {
				arrayPixels=Gray16Samples.Invert(arrayPixels,Gray16Samples.GetEffectiveBits(Metadata.CaptureMetadataParser.Parse(image.MetadataJson),
					image.BitDepthInEffect,arrayPixels));
			}
			int low;
			int high;
			DicomIntraOralWriter.GetWindow(arrayPixels,out low,out high);
			byte[] arrayPreview=Gray16Samples.ToPreview(arrayPixels,low,high);
			if(arrayPreview.Length>image.Width*image.Height) {
				Array.Resize(ref arrayPreview,image.Width*image.Height);
			}
			return new CapturePreviewPixels { Width=image.Width,Height=image.Height,IsGray=true,Pixels=arrayPreview };
		}

		///<summary>IMG-SLOTPIC: pixels reduced so that the longer side is at most maxSide, each pixel the average of the box it covers (a slot's
		///picture stays smooth, where the nearest pixel would alias an X-ray's fine detail); unchanged when already small enough, null for null.</summary>
		public static CapturePreviewPixels Shrink(CapturePreviewPixels pixels,int maxSide) {
			if(pixels==null || pixels.Pixels==null || maxSide<1 || (pixels.Width<=maxSide && pixels.Height<=maxSide)) {
				return pixels;
			}
			double scale=(double)maxSide/Math.Max(pixels.Width,pixels.Height);
			int width=Math.Max(1,(int)Math.Round(pixels.Width*scale));
			int height=Math.Max(1,(int)Math.Round(pixels.Height*scale));
			int channels=pixels.IsGray ? 1 : 3;
			byte[] arrayPixels=new byte[width*height*channels];
			int[] arraySums=new int[channels];
			for(int y=0;y<height;y++) {
				int yStart=(int)((long)y*pixels.Height/height);
				int yEnd=Math.Max(yStart+1,(int)((long)(y+1)*pixels.Height/height));
				for(int x=0;x<width;x++) {
					int xStart=(int)((long)x*pixels.Width/width);
					int xEnd=Math.Max(xStart+1,(int)((long)(x+1)*pixels.Width/width));
					Array.Clear(arraySums,0,channels);
					for(int ySource=yStart;ySource<yEnd;ySource++) {
						int idxRow=ySource*pixels.Stride;
						for(int xSource=xStart;xSource<xEnd;xSource++) {
							for(int c=0;c<channels;c++) {
								arraySums[c]+=pixels.Pixels[idxRow+xSource*channels+c];
							}
						}
					}
					int count=(yEnd-yStart)*(xEnd-xStart);
					for(int c=0;c<channels;c++) {
						arrayPixels[(y*width+x)*channels+c]=(byte)(arraySums[c]/count);
					}
				}
			}
			return new CapturePreviewPixels { Width=width,Height=height,IsGray=pixels.IsGray,Pixels=arrayPixels };
		}
	}
}
