// The golden pictures of DICOM images (ClaimAttachDicom.Render, with the filters), the files themselves, and what GDI+ does when it turns or flips a
// picture (docs/develop/golden-pictures.md). No database. Synthetic images only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace ImagingCapture.Tests.Golden {
	[TestClass]
	public class GoldenPicturesTests {
		[TestMethod]
		public void Dicom_TheProgramMakesTheGoldenPictures() {
			GoldenPictures.CompareOrWrite(GoldenPictures.GetCases().Where(x => x.IsDicom),(goldenCase,arrayBytes) => {
				using(MemoryStream memoryStream=new MemoryStream(arrayBytes)) {
					return ClaimAttachDicom.Render(goldenCase.Document,DicomHelper.GetFromStream(memoryStream),goldenCase.Filters);
				}
			});
		}

		///<summary>The folder holds the images and pictures of the cases and nothing else, every image as the test makes it.</summary>
		[TestMethod]
		public void TheFolder_IsWhatTheCasesSay() {
			if(GoldenPictures.GetCommitToWrite()!=null) {
				return;//being written
			}
			List<GoldenCase> listCases=GoldenPictures.GetCases();
			List<string> listExpected=listCases.SelectMany(x => new[] { x.Name+".json",x.Name+".png",x.Source }).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			List<string> listFiles=Directory.GetFiles(GoldenPictures.GetFolder()).Select(Path.GetFileName).OrderBy(x => x,StringComparer.Ordinal).ToList();
			CollectionAssert.AreEqual(listExpected,listFiles);
			Assert.AreEqual(1,listCases.Select(x => GoldenPictures.ReadCommit(Path.Combine(GoldenPictures.GetFolder(),x.Name+".json"))).Distinct().Count(),
				"All made from one commit.");
			foreach(KeyValuePair<string,Func<byte[]>> source in GoldenPictures.GetSources()) {
				string path=Path.Combine(GoldenPictures.GetFolder(),source.Key);
				if(source.Key.EndsWith(".dcm")) {
					CollectionAssert.AreEqual(source.Value(),File.ReadAllBytes(path),source.Key);
					continue;
				}
				using(MemoryStream memoryStream=new MemoryStream(source.Value()))
				using(Bitmap bitmap=new Bitmap(memoryStream))
				using(Bitmap bitmapFile=new Bitmap(path)) {
					Assert.AreEqual("",GoldenPictures.GetDifference(bitmapFile,bitmap),source.Key);
				}
			}
		}
	}
}
