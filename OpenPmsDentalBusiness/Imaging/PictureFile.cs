// Pictures in files: read and written by .NET, not by GDI+ from a path (docs/release-notes/next.md, "Images, sheets and eForms").
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace OpenPmsDentalBusiness {
	///<summary>Opens and saves a picture's file. GDI+ takes no path of more than 259 characters unless Windows' long paths are switched on, and it locks a file that it opened by its path for as long as the
	///picture lives; .NET reads and writes any path. PictureFileTests keeps new Bitmap(path), Image.FromFile and Bitmap.Save(path) out of the rest of the program.</summary>
	public static class PictureFile {
		///<summary>The picture as GDI+ gives it from the path: the same pixel format, resolution, frames and properties. The file is free at once. Throws when it cannot be: see IsNotOpened.</summary>
		public static Bitmap Open(string path) {
			return Open(File.ReadAllBytes(path));
		}

		///<summary>Open for what was read already.</summary>
		public static Bitmap Open(byte[] arrayBytes) {
			return new Bitmap(new MemoryStream(arrayBytes,writable:false));//GDI+ reads from it as long as the picture lives and holds it; memory alone needs no Dispose
		}

		///<summary>Open for who takes a metafile (.emf, .wmf) too, as Image.FromFile gives it.</summary>
		public static Image OpenAnyImage(string path) {
			return Image.FromStream(new MemoryStream(File.ReadAllBytes(path),writable:false));
		}

		///<summary>What Open throws for a file that is missing, cannot be read, or is no picture that this computer can open.</summary>
		public static bool IsNotOpened(Exception exception) {
			return exception is IOException || exception is UnauthorizedAccessException || exception is ArgumentException || exception is ExternalException || exception is OutOfMemoryException;
		}

		///<summary>As Bitmap.Save(path): in the format that the picture came in, else as PNG, whatever the path's extension.</summary>
		public static void Save(Image image,string path) {
			ImageCodecInfo[] arrayImageCodecInfos=ImageCodecInfo.GetImageEncoders();
			Save(image,path,arrayImageCodecInfos.FirstOrDefault(x => x.FormatID==image.RawFormat.Guid)??arrayImageCodecInfos.First(x => x.FormatID==ImageFormat.Png.Guid),null);
		}

		public static void Save(Image image,string path,ImageFormat imageFormat) {
			Save(image,path,ImageCodecInfo.GetImageEncoders().First(x => x.FormatID==imageFormat.Guid),null);
		}

		///<summary>Encoded in memory first, so a picture that cannot be encoded leaves no file behind.</summary>
		public static void Save(Image image,string path,ImageCodecInfo imageCodecInfo,EncoderParameters? encoderParameters) {
			using MemoryStream memoryStream=new MemoryStream();
			image.Save(memoryStream,imageCodecInfo,encoderParameters);
			using FileStream fileStream=new FileStream(path,FileMode.Create,FileAccess.Write,FileShare.None);
			memoryStream.WriteTo(fileStream);
		}
	}
}
