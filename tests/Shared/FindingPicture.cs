// Where an image's findings must be in a mount, told by the drawing itself (X-ray mounts, findings of a moved image): a picture with a red and a
// blue mark, and where those marks are when MountHelper draws the mount. No formula of its own. Written for C# 7.3, which one of the projects that
// link it has. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalTests {
	public static class FindingPicture {
		///<summary>Not square, so that a swapped width and height shows.</summary>
		public static readonly Size SizeImage=new Size(120,80);
		///<summary>The middle of the red mark, in the image's own pixels.</summary>
		public static readonly PointF PointRed=new PointF(30,24);
		///<summary>The middle of the blue mark.</summary>
		public static readonly PointF PointBlue=new PointF(84,56);

		public static Bitmap CreateBitmap() {
			Bitmap bitmap=new Bitmap(SizeImage.Width,SizeImage.Height);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.FromArgb(40,40,40));
				g.FillRectangle(Brushes.Red,PointRed.X-4,PointRed.Y-4,9,9);
				g.FillRectangle(Brushes.Blue,PointBlue.X-4,PointBlue.Y-4,9,9);
			}
			return bitmap;
		}

		public static byte[] CreatePng() {
			using(Bitmap bitmap=CreateBitmap())
			using(MemoryStream memoryStream=new MemoryStream()) {
				bitmap.Save(memoryStream,ImageFormat.Png);
				return memoryStream.ToArray();
			}
		}

		///<summary>An AI finding on the image: a line from the red mark to the blue one. mountNum 0 for a single image.</summary>
		public static ImageDraw InsertFinding(long docNum,long mountNum,params PointF[] arrayPoints) {
			ImageDraw imageDraw=new ImageDraw { DocNum=docNum,MountNum=mountNum,DrawType=ImageDrawType.Line,ImageAnnotVendor=EnumImageAnnotVendor.Pearl,ColorDraw=Color.Lime,
				DrawText="",Details="Synthetic finding",PearlLayer=OpenPmsDentalBusiness.Pearl.EnumCategoryOD.Calculus };
			imageDraw.SetDrawingSegment(arrayPoints.Length==0 ? new List<PointF> { PointRed,PointBlue } : arrayPoints.ToList());
			imageDraw.ImageDrawNum=ImageDraws.Insert(imageDraw);
			return imageDraw;
		}

		///<summary>Where the marks of the image are in the mount's picture, drawn by the program from what is given, without any drawings.</summary>
		public static (PointF red,PointF blue) FindMarks(Mount mount,List<MountItem> listMountItems,List<Document> listDocuments,long docNum) {
			//only this image, so that no other image's marks count
			List<Document> listOnly=listDocuments.Select(x => x!=null && x.DocNum==docNum ? x : null).ToList();
			using(Bitmap bitmapImage=CreateBitmap())
			using(Bitmap bitmap=MountHelper.GetBitmapOfMount(mount,new Patient(),listMountItems,listOnly.Select(x => x==null ? null : bitmapImage).ToList(),listOnly,
				new List<ImageDraw>()))
			{
				return (Middle(bitmap,x => x.R>150 && x.B<90 && x.G<90),Middle(bitmap,x => x.B>150 && x.R<90 && x.G<90));
			}
		}

		private static PointF Middle(Bitmap bitmap,Func<Color,bool> funcIsMark) {
			double sumX=0;
			double sumY=0;
			int count=0;
			for(int y=0;y<bitmap.Height;y++) {
				for(int x=0;x<bitmap.Width;x++) {
					if(funcIsMark(bitmap.GetPixel(x,y))) {
						sumX+=x;//as GDI+ draws: a whole number is the middle of a pixel
						sumY+=y;
						count++;
					}
				}
			}
			Assert.IsTrue(count>10,"The mark is in the picture.");
			return new PointF((float)(sumX/count),(float)(sumY/count));
		}

		///<summary>The image's finding, as stored, lies on the marks of the image as the program draws the stored mount.</summary>
		public static void AssertFindingOnImage(long docNum,string message,float tolerance=1) {
			Document document=Documents.GetByNum(docNum);
			MountItem mountItem=MountItems.GetOne(document.MountItemNum);
			Mount mount=Mounts.GetByNum(mountItem.MountNum);
			List<MountItem> listMountItems=MountItems.GetItemsForMount(mount.MountNum);
			(PointF red,PointF blue)=FindMarks(mount,listMountItems,Documents.GetDocumentsForMountItems(listMountItems).ToList(),docNum);
			ImageDraw imageDraw=ImageDraws.RefreshForDoc(docNum).Single(x => x.ImageAnnotVendor==EnumImageAnnotVendor.Pearl);
			Assert.AreEqual(mount.MountNum,imageDraw.MountNum,message+": the finding is in the mount.");
			List<PointF> listPoints=imageDraw.GetPoints();
			AssertNear(red,listPoints[0],tolerance,message+", red mark");
			AssertNear(blue,listPoints[1],tolerance,message+", blue mark");
		}

		public static void AssertNear(PointF pointExpected,PointF pointActual,float tolerance,string message) {
			Assert.IsTrue(Math.Abs(pointExpected.X-pointActual.X)<=tolerance && Math.Abs(pointExpected.Y-pointActual.Y)<=tolerance,
				message+": the image is at "+pointExpected+", its finding at "+pointActual);
		}
	}
}
