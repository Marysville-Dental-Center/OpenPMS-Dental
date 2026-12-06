// CRM-2: a picture chosen for a text, made ready to send (docs/specs/crm.md, 14.3.2): the file is untrusted input (CLAUDE.md), so at most 50 MB is
// read and at most 100 million pixels decoded, through Windows' imaging (WIC) from memory, with no network access; only JPEG, PNG, GIF and BMP are
// taken. It is turned to match the camera's orientation, scaled so its longest side is at most 1600 pixels, and saved anew as a JPEG (which drops
// what the camera wrote into the file: where it was taken, the device), lowering the quality until it fits the texting line's picture limit
// (CommLine.MaxPictureBytes). In memory only: never written to a file, never logged. No window: run it on a background thread.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>A picture made ready, or why it cannot be used.</summary>
	public sealed class CommTextPictureResult {
		///<summary>The JPEG to send; null when refused.</summary>
		public byte[]? Jpeg { get; set; }
		public int Width { get; set; }
		public int Height { get; set; }
		///<summary>Why it cannot be used ("" when it can).</summary>
		public string Problem { get; set; }="";
	}

	public static class CommTextPicture {
		public const long MaxFileBytes=50L*1024*1024;
		public const long MaxPixels=100_000_000;
		public const int MaxSide=1600;
		///<summary>The JPEG qualities tried, highest first; then the picture is made smaller and tried again.</summary>
		private static readonly int[] _arrayQualities={ 90,80,70,60,50,40 };
		///<summary>The containers taken, by WIC's container format.</summary>
		private static readonly Dictionary<Guid,string> _dictFormats=new Dictionary<Guid,string> {
			{ new Guid("19e4a5aa-5662-4fc5-a0c0-1758028e1057"),"JPEG" },
			{ new Guid("1b7cfaf4-713f-473c-bbcd-6137425faeaf"),"PNG" },
			{ new Guid("1f8a5601-7d4d-4cbd-9c82-1bc8d4eeb9a5"),"GIF" },
			{ new Guid("0af1d87e-fcfe-4188-bdeb-a7906471cbe3"),"BMP" },
		};

		///<summary>The file dialog's filter (what Picture... offers).</summary>
		public const string FileFilter="Pictures (*.jpg;*.jpeg;*.png;*.gif;*.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp";

		///<summary>Reads the file (at most MaxFileBytes) and makes it ready within maxBytes.</summary>
		public static CommTextPictureResult FromFile(string path,int maxBytes) {
			byte[] arrayBytes;
			try {
				FileInfo fileInfo=new FileInfo(path);
				if(!fileInfo.Exists) {
					return Refuse("Open PMS cannot find this file.");
				}
				if(fileInfo.Length>MaxFileBytes) {
					return Refuse("Open PMS cannot use this file as a picture (it is larger than 50 MB).");
				}
				using FileStream fileStream=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
				arrayBytes=ReadBounded(fileStream,MaxFileBytes);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException || ex is NotSupportedException) {
				return Refuse("Open PMS cannot read this file ("+ex.GetType().Name+").");
			}
			return FromBytes(arrayBytes,maxBytes);
		}

		///<summary>Makes the bytes of a picture ready within maxBytes (the line's limit): decoded from memory, turned, scaled, saved as a JPEG.</summary>
		public static CommTextPictureResult FromBytes(byte[] arrayBytes,int maxBytes) {
			if(arrayBytes.Length==0 || arrayBytes.Length>MaxFileBytes) {
				return Refuse("Open PMS cannot use this file as a picture (it is empty or larger than 50 MB).");
			}
			if(maxBytes<=0) {
				return Refuse("The texting line takes no pictures.");
			}
			BitmapFrame bitmapFrame;
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				//From memory, decoded at once, with no colour-profile or URI lookups: nothing reaches the network.
				BitmapDecoder bitmapDecoder=BitmapDecoder.Create(memoryStream,BitmapCreateOptions.IgnoreColorProfile|BitmapCreateOptions.PreservePixelFormat,
					BitmapCacheOption.None);
				if(!_dictFormats.TryGetValue(bitmapDecoder.CodecInfo.ContainerFormat,out string? format)) {
					return Refuse("Open PMS cannot use this file as a picture (its format is "+CommFormat.Clean(bitmapDecoder.CodecInfo.FriendlyName,60)+").");
				}
				if(bitmapDecoder.Frames.Count==0) {
					return Refuse("Open PMS cannot use this file as a picture (it has no picture in it).");
				}
				bitmapFrame=bitmapDecoder.Frames[0];
				if((long)bitmapFrame.PixelWidth*bitmapFrame.PixelHeight>MaxPixels || bitmapFrame.PixelWidth<=0 || bitmapFrame.PixelHeight<=0) {
					return Refuse("Open PMS cannot use this picture (it is larger than 100 million pixels).");
				}
				BitmapSource bitmapSource=Orient(bitmapFrame,format);
				double scale=Math.Min(1.0,(double)MaxSide/Math.Max(bitmapSource.PixelWidth,bitmapSource.PixelHeight));
				for(int attempt=0;attempt<8;attempt++) {
					BitmapSource bitmapSourceScaled=ToBgr(scale>=1.0 ? bitmapSource : new TransformedBitmap(bitmapSource,new ScaleTransform(scale,scale)));
					foreach(int quality in _arrayQualities) {
						byte[] arrayJpeg=EncodeJpeg(bitmapSourceScaled,quality);
						if(arrayJpeg.Length<=maxBytes) {
							return new CommTextPictureResult { Jpeg=arrayJpeg,Width=bitmapSourceScaled.PixelWidth,Height=bitmapSourceScaled.PixelHeight };
						}
					}
					scale*=0.75;
				}
				return Refuse("Open PMS cannot make this picture small enough for the texting line.");
			}
			catch(Exception ex) when(ex is NotSupportedException || ex is FileFormatException || ex is IOException || ex is ArgumentException
				|| ex is InvalidOperationException || ex is OverflowException || ex is System.Runtime.InteropServices.COMException)
			{
				return Refuse("Open PMS cannot use this file as a picture (its format is not one it can read).");
			}
		}

		///<summary>The EXIF orientation (tag 274) of a JPEG applied: turned and mirrored as the camera meant.</summary>
		private static BitmapSource Orient(BitmapFrame bitmapFrame,string format) {
			int orientation=1;
			if(format=="JPEG" && bitmapFrame.Metadata is BitmapMetadata bitmapMetadata) {
				try {
					object? value=bitmapMetadata.GetQuery("/app1/ifd/{ushort=274}");
					if(value is ushort orientationRead) {
						orientation=orientationRead;
					}
				}
				catch(Exception ex) when(ex is NotSupportedException || ex is ArgumentException || ex is InvalidOperationException
					|| ex is System.Runtime.InteropServices.COMException)
				{
					orientation=1;//no readable orientation: as it is
				}
			}
			Transform? transform=orientation switch {
				2 => new ScaleTransform(-1,1),
				3 => new RotateTransform(180),
				4 => new ScaleTransform(1,-1),
				5 => new TransformGroup { Children={ new ScaleTransform(-1,1),new RotateTransform(270) } },
				6 => new RotateTransform(90),
				7 => new TransformGroup { Children={ new ScaleTransform(-1,1),new RotateTransform(90) } },
				8 => new RotateTransform(270),
				_ => null,
			};
			if(transform==null) {
				return bitmapFrame;
			}
			TransformedBitmap transformedBitmap=new TransformedBitmap(bitmapFrame,transform);
			return transformedBitmap;
		}

		///<summary>24-bit colour for the JPEG, a picture with transparency flattened on white (it would come out black otherwise). Pixel arithmetic, no
		///drawing surface, so it runs on any thread.</summary>
		private static BitmapSource ToBgr(BitmapSource bitmapSource) {
			if(bitmapSource.Format==PixelFormats.Bgr24 || bitmapSource.Format==PixelFormats.Bgr32) {
				return bitmapSource;
			}
			FormatConvertedBitmap formatConvertedBitmap=new FormatConvertedBitmap(bitmapSource,PixelFormats.Bgra32,null,0);
			int width=formatConvertedBitmap.PixelWidth;
			int height=formatConvertedBitmap.PixelHeight;
			byte[] arrayBgra=new byte[width*height*4];
			formatConvertedBitmap.CopyPixels(arrayBgra,width*4,0);
			int strideBgr=(width*3+3)/4*4;
			byte[] arrayBgr=new byte[strideBgr*height];
			for(int y=0;y<height;y++) {
				for(int x=0;x<width;x++) {
					int indexFrom=(y*width+x)*4;
					int indexTo=y*strideBgr+x*3;
					int alpha=arrayBgra[indexFrom+3];
					for(int c=0;c<3;c++) {
						arrayBgr[indexTo+c]=(byte)((arrayBgra[indexFrom+c]*alpha+255*(255-alpha)+127)/255);
					}
				}
			}
			return BitmapSource.Create(width,height,96,96,PixelFormats.Bgr24,null,arrayBgr,strideBgr);
		}

		///<summary>A JPEG of the pixels only: a new frame without metadata, so nothing of the original file's (where, the device) is kept.</summary>
		private static byte[] EncodeJpeg(BitmapSource bitmapSource,int quality) {
			JpegBitmapEncoder jpegBitmapEncoder=new JpegBitmapEncoder { QualityLevel=quality };
			jpegBitmapEncoder.Frames.Add(BitmapFrame.Create(bitmapSource));
			using MemoryStream memoryStream=new MemoryStream();
			jpegBitmapEncoder.Save(memoryStream);
			return memoryStream.ToArray();
		}

		private static byte[] ReadBounded(Stream stream,long maxBytes) {
			using MemoryStream memoryStream=new MemoryStream();
			byte[] arrayBuffer=new byte[81920];
			while(true) {
				int countRead=stream.Read(arrayBuffer,0,arrayBuffer.Length);
				if(countRead==0) {
					break;
				}
				if(memoryStream.Length+countRead>maxBytes) {
					throw new IOException("The file is larger than the limit.");
				}
				memoryStream.Write(arrayBuffer,0,countRead);
			}
			return memoryStream.ToArray();
		}

		///<summary>A picture read from a text (getCommTextMedia) checked before it is shown or saved: JPEG, PNG or GIF by its bytes too, at most 16 MB
		///and 100 million pixels; "" when it can be shown, else why not ("Open PMS cannot show this picture (its type is ...).").</summary>
		public static string CheckReceived(string mediaType,byte[] arrayBytes) {
			if(!CommClient.PictureMediaTypes.Contains(mediaType,StringComparer.OrdinalIgnoreCase)) {
				return "Open PMS cannot show this picture (its type is "+CommFormat.Clean(mediaType,60)+").";
			}
			if(arrayBytes.Length==0 || arrayBytes.Length>ApiTransport.MaxAnswerBytes) {
				return "Open PMS cannot show this picture (it is empty or larger than 16 MB).";
			}
			try {
				using MemoryStream memoryStream=new MemoryStream(arrayBytes,writable:false);
				BitmapDecoder bitmapDecoder=BitmapDecoder.Create(memoryStream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
				if(!_dictFormats.TryGetValue(bitmapDecoder.CodecInfo.ContainerFormat,out string? format) || format=="BMP") {
					return "Open PMS cannot show this picture (its type is "+CommFormat.Clean(bitmapDecoder.CodecInfo.FriendlyName,60)+").";
				}
				BitmapFrame bitmapFrame=bitmapDecoder.Frames[0];
				if((long)bitmapFrame.PixelWidth*bitmapFrame.PixelHeight>MaxPixels) {
					return "Open PMS cannot show this picture (it is larger than 100 million pixels).";
				}
			}
			catch(Exception ex) when(ex is NotSupportedException || ex is FileFormatException || ex is IOException || ex is ArgumentException
				|| ex is InvalidOperationException || ex is System.Runtime.InteropServices.COMException)
			{
				return "Open PMS cannot show this picture (its type is not one it can read).";
			}
			return "";
		}

		private static CommTextPictureResult Refuse(string problem) {
			return new CommTextPictureResult { Problem=problem };
		}
	}
}
