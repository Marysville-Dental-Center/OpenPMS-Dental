// For the reader of a difference between two files: whether only their packing differs. The bytes are the difference all the same.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

namespace ApiTrialTests {
	public static class FileHints {
		public const string SAME_PDF="(the same PDF but for its dates and its ID)";
		private static readonly string[] _arrayPictures=new[] { ".png",".jpg",".jpeg",".bmp",".gif",".tif",".tiff" };
		///<summary>When a PDF was made and its own number.</summary>
		private static readonly Regex _regexPdfOfTheMoment=new Regex(@"/(?:CreationDate|ModDate)\s*\([^)]*\)|/ID\s*\[[^\]]*\]|<xmp:\w*Date>[^<]*<|<xmpMM:\w+ID>[^<]*<",RegexOptions.Compiled);

		///<summary>"" when nothing can be said about them.</summary>
		public static string Get(string pathA,string pathB) {
			if(pathA=="" || pathB=="") {
				return "";
			}
			try {
				string ending=Path.GetExtension(pathA).ToLowerInvariant();
				return _arrayPictures.Contains(ending) ? (AreSamePictures(pathA,pathB) ? "(the same picture in other bytes)" : "(another picture)")
					: ending==".pdf" && GetPdfWithoutTheMoment(pathA)==GetPdfWithoutTheMoment(pathB) ? SAME_PDF : ending==".pdf" ? GetPdfDifference(pathA,pathB) : "";
			}
			catch(Exception ex) when(ex is ArgumentException || ex is IOException || ex is OutOfMemoryException || ex is ExternalException) {
				return "(they could not be read as what their names say)";//GDI+ says OutOfMemory for a file that is no picture
			}
		}

		private static bool AreSamePictures(string pathA,string pathB) {
			using MemoryStream memoryStreamA=new MemoryStream(File.ReadAllBytes(pathA));
			using MemoryStream memoryStreamB=new MemoryStream(File.ReadAllBytes(pathB));
			using Bitmap bitmapA=new Bitmap(memoryStreamA);
			using Bitmap bitmapB=new Bitmap(memoryStreamB);
			return bitmapA.Size==bitmapB.Size && GetPixels(bitmapA).AsSpan().SequenceEqual(GetPixels(bitmapB));
		}

		private static byte[] GetPixels(Bitmap bitmap) {
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(Point.Empty,bitmap.Size),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
			try {
				byte[] arrayPixels=new byte[bitmapData.Stride*bitmapData.Height];
				Marshal.Copy(bitmapData.Scan0,arrayPixels,0,arrayPixels.Length);
				return arrayPixels;
			}
			finally {
				bitmap.UnlockBits(bitmapData);
			}
		}

		///<summary>The first line in which the two say something else.</summary>
		private static string GetPdfDifference(string pathA,string pathB) {
			string[] arrayLinesA;
			string[] arrayLinesB;
			try {
				arrayLinesA=PdfText.Read(pathA).Split('\n');
				arrayLinesB=PdfText.Read(pathB).Split('\n');
			}
			catch(InvalidDataException ex) {
				return "("+ex.Message+")";
			}
			int index=Enumerable.Range(0,Math.Max(arrayLinesA.Length,arrayLinesB.Length)).First(x => x==Math.Max(arrayLinesA.Length,arrayLinesB.Length)-1
				|| arrayLinesA.ElementAtOrDefault(x)!=arrayLinesB.ElementAtOrDefault(x));
			return "(the PDFs' first other line: ["+arrayLinesA.ElementAtOrDefault(index)+"], ["+arrayLinesB.ElementAtOrDefault(index)+"])";
		}

		private static string GetPdfWithoutTheMoment(string path) {
			return _regexPdfOfTheMoment.Replace(Encoding.Latin1.GetString(File.ReadAllBytes(path)),"");
		}
	}
}
