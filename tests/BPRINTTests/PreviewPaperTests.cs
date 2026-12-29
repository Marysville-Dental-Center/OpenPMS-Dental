// The pages of a page view with the paper that the printer answered before (ODprintout.KeepPaperInPreview) are the same, point by point, as those for which .NET asks the driver at each page. With a printer of
// this computer; without one there is nothing to compare.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Printing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BPRINTTests {
	[TestClass]
	public class PreviewPaperTests {
		private static PreviewPageInfo[] GetPages(bool isPaperKept,int count,PrintoutOrientation printoutOrientation,PrintoutOrigin printoutOrigin,Margins margins,PaperSize? paperSize=null) {
			int page=0;
			ODprintout printout=new ODprintout((sender,e) => {
				page++;
				using Font font=new Font("Segoe UI",9);
				for(int i=0;i<40;i++) {
					e.Graphics!.DrawString("Page "+page+", line "+i+": Example text 1,234.56 "+e.PageBounds+" "+e.MarginBounds,font,Brushes.Black,e.MarginBounds.Left,e.MarginBounds.Top+i*22);
				}
				e.Graphics!.DrawRectangle(Pens.Black,e.MarginBounds);
				e.HasMorePages=page<count;
			},margins:margins,printoutOrigin:printoutOrigin,printoutOrientation:printoutOrientation,paperSize:paperSize);
			if(printout.SettingsErrorCode!=PrintoutErrorCode.Success) {
				Assert.Inconclusive("No printer: "+printout.SettingsErrorCode);
			}
			if(isPaperKept) {
				printout.KeepPaperInPreview();
			}
			PreviewPrintController previewPrintController=new PreviewPrintController();
			printout.PrintDoc.PrintController=previewPrintController;
			printout.PrintDoc.Print();
			return previewPrintController.GetPreviewPageInfo();
		}

		///<summary>The page as the preview draws it at this zoom.</summary>
		private static string GetPicture(PreviewPageInfo previewPageInfo,double zoom) {
			using Bitmap bitmap=new Bitmap((int)(previewPageInfo.PhysicalSize.Width*zoom*0.96),(int)(previewPageInfo.PhysicalSize.Height*zoom*0.96),PixelFormat.Format32bppArgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				g.InterpolationMode=InterpolationMode.HighQualityBicubic;
				g.DrawImage(previewPageInfo.Image,new Rectangle(0,0,bitmap.Width,bitmap.Height));
			}
			BitmapData bitmapData=bitmap.LockBits(new Rectangle(0,0,bitmap.Width,bitmap.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
			byte[] arrayBytes=new byte[bitmapData.Stride*bitmapData.Height];
			Marshal.Copy(bitmapData.Scan0,arrayBytes,0,arrayBytes.Length);
			bitmap.UnlockBits(bitmapData);
			Assert.IsTrue(arrayBytes.Any(x => x!=255),"Something is drawn.");
			return previewPageInfo.PhysicalSize+" "+Convert.ToHexString(SHA256.HashData(arrayBytes));
		}

		[TestMethod]
		public void PagesWithTheKeptPaper_AreTheSame() {
			foreach(PrintoutOrientation printoutOrientation in new[] { PrintoutOrientation.Default,PrintoutOrientation.Landscape }) {
				foreach((PrintoutOrigin printoutOrigin,Margins margins) in new[] { (PrintoutOrigin.AtMargin,new Margins(0,0,0,0)),(PrintoutOrigin.Default,new Margins(25,25,40,40)) }) {
					PreviewPageInfo[] arrayAsked=GetPages(false,3,printoutOrientation,printoutOrigin,margins);
					PreviewPageInfo[] arrayKept=GetPages(true,3,printoutOrientation,printoutOrigin,margins);
					Assert.AreEqual(3,arrayKept.Length);
					Assert.AreEqual(arrayAsked.Length,arrayKept.Length);
					for(int i=0;i<arrayAsked.Length;i++) {
						foreach(double zoom in new[] { 1,1.5 }) {
							Assert.AreEqual(GetPicture(arrayAsked[i],zoom),GetPicture(arrayKept[i],zoom),printoutOrientation+" "+printoutOrigin+" page "+(i+1)+" at "+zoom);
						}
					}
				}
			}
		}

		[TestMethod]
		public void APaperOfItsOwn_Stays() {
			PreviewPageInfo previewPageInfo=GetPages(true,1,PrintoutOrientation.Default,PrintoutOrigin.AtMargin,new Margins(0,0,0,0),new PaperSize("example",400,600))[0];
			Assert.AreEqual(new Size(400,600),previewPageInfo.PhysicalSize);
		}
	}
}
