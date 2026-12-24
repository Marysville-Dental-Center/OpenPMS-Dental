// The golden pictures of ordinary images (docs/develop/golden-pictures.md), whose saved filters the program reads from the database: what a claim gets
// (ClaimAttachImage.BuildFileBytes, on a PNG, so no JPEG step) and what an e-mail, a sheet or a report gets (ImageHelper.GetBitmapOfDocumentFromDb).
// On the scratch database. Synthetic images only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using ImagingCapture.Tests.Golden;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Db {
	[TestClass]
	public class GoldenPicturesDbTests {
		[TestInitialize]
		public void Init() {
			CaptureDb.Begin();
		}

		[TestMethod]
		public void Ordinary_TheProgramMakesTheGoldenPictures() {
			Patient patient=CaptureDb.CreatePatient("golden",CaptureDb.CreateProvider("golden"));
			Def category=CaptureDb.CreateImageCategory("golden");
			GoldenPictures.CompareOrWrite(GoldenPictures.GetCases().Where(x => !x.IsDicom),(goldenCase,arrayBytes) => {
				Document document=ImageStore.Import(arrayBytes,category.DefNum,ImageType.Photo,patient,"image/png",".png");
				Document documentOld=document.Copy();
				document.CropX=goldenCase.Document.CropX;
				document.CropY=goldenCase.Document.CropY;
				document.CropW=goldenCase.Document.CropW;
				document.CropH=goldenCase.Document.CropH;
				document.IsCropOld=goldenCase.Document.IsCropOld;
				document.DegreesRotated=goldenCase.Document.DegreesRotated;
				document.IsFlipped=goldenCase.Document.IsFlipped;
				document.WindowingMin=goldenCase.Document.WindowingMin;
				document.WindowingMax=goldenCase.Document.WindowingMax;
				Documents.Update(document,documentOld);
				DocumentAdjusts.Upsert(DocumentAdjust.FromSettings(document.DocNum,goldenCase.Filters));
				document=Documents.GetByNum(document.DocNum);
				if(goldenCase.IsEmail) {
					return ImageHelper.GetBitmapOfDocumentFromDb(document.DocNum);
				}
				using(MemoryStream memoryStream=new MemoryStream(ClaimAttachImage.BuildFileBytes(document,arrayBytes)))
				using(Bitmap bitmap=new Bitmap(memoryStream)) {
					return bitmap.Clone(new Rectangle(0,0,bitmap.Width,bitmap.Height),System.Drawing.Imaging.PixelFormat.Format32bppArgb);
				}
			});
		}
	}
}
