// Made-up files for the actions of the Images area: pictures that are drawn here, a small PDF and a text. The same bytes on both sides.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace ApiTrialTests.Actions {
	public static class ImagesFiles {
		///<summary>A grey picture with light and dark bars and one bright corner, so that a turn, a flip or a crop shows. shade: another picture.</summary>
		public static Bitmap Draw(int width=320,int height=240,int shade=0) {
			Bitmap bitmap=new Bitmap(width,height,PixelFormat.Format24bppRgb);
			using Graphics graphics=Graphics.FromImage(bitmap);
			for(int i=0;i<16;i++) {
				int grey=(40+i*12+shade)%256;
				using SolidBrush solidBrush=new SolidBrush(Color.FromArgb(grey,grey,grey));
				graphics.FillRectangle(solidBrush,i*width/16,0,width/16+1,height);
			}
			graphics.FillRectangle(Brushes.White,0,0,width/8,height/8);
			graphics.FillRectangle(Brushes.Black,width/4,height/3,width/8,height/4);
			return bitmap;
		}

		///<summary>The path of a new picture in the action's folder; the ending says which kind.</summary>
		public static string Picture(TrialContext trialContext,string fileName="tooth.png",int width=320,int height=240,int shade=0) {
			string path=Path.Combine(trialContext.Folder,fileName);
			using Bitmap bitmap=Draw(width,height,shade);
			bitmap.Save(path,Path.GetExtension(fileName)==".jpg" ? ImageFormat.Jpeg : Path.GetExtension(fileName)==".bmp" ? ImageFormat.Bmp : ImageFormat.Png);
			return path;
		}

		public static byte[] PictureBytes(int width=320,int height=240,int shade=0) {
			using MemoryStream memoryStream=new MemoryStream();
			using Bitmap bitmap=Draw(width,height,shade);
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		///<summary>One empty page.</summary>
		public static byte[] PdfBytes() {
			StringBuilder stringBuilder=new StringBuilder("%PDF-1.4\n");
			int[] arrayOffsets=new int[3];
			string[] arrayObjects=new[] { "<< /Type /Catalog /Pages 2 0 R >>","<< /Type /Pages /Kids [3 0 R] /Count 1 >>","<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>" };
			for(int i=0;i<arrayObjects.Length;i++) {
				arrayOffsets[i]=stringBuilder.Length;
				stringBuilder.Append(FormattableString.Invariant($"{i+1} 0 obj\n{arrayObjects[i]}\nendobj\n"));
			}
			int offsetXref=stringBuilder.Length;
			stringBuilder.Append("xref\n0 4\n0000000000 65535 f \n");
			foreach(int offset in arrayOffsets) {
				stringBuilder.Append(FormattableString.Invariant($"{offset:0000000000} 00000 n \n"));
			}
			stringBuilder.Append(FormattableString.Invariant($"trailer\n<< /Size 4 /Root 1 0 R >>\nstartxref\n{offsetXref}\n%%EOF\n"));
			return Encoding.ASCII.GetBytes(stringBuilder.ToString());
		}

		public static string Pdf(TrialContext trialContext,string fileName="letter.pdf") {
			string path=Path.Combine(trialContext.Folder,fileName);
			File.WriteAllBytes(path,PdfBytes());
			return path;
		}
	}
}
