// IMG-P3a: the saved adjust filters (documentadjust) are applied wherever the module turns an image into its picture after brightness/contrast,
// and in the shared export/print path. The windows cannot be opened in a test run, so these tests read the sources. Licensed under the GNU
// Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System.IO;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ImagingTests {
	[TestClass]
	public class AdjustWiringTests {
		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		///<summary>The text of one method: from its signature to the first closing brace at the method's own indent (two tabs).</summary>
		private static string MethodBody(string source,string signature) {
			int idxStart=source.IndexOf(signature);
			Assert.IsTrue(idxStart>=0,signature+" not found.");
			int idxEnd=source.IndexOf("\n\t\t}",idxStart);
			Assert.IsTrue(idxEnd>idxStart,signature+" has no closing brace.");
			return source.Substring(idxStart,idxEnd-idxStart);
		}

		private static string Display() {
			return Read("OpenPmsDental","User Controls","ControlImageDisplay.cs");
		}

		[TestMethod]
		public void Display_AppliesTheFiltersAfterEveryBrightnessContrast() {
			string display=Display();
			string bodyLoad=MethodBody(display,"private static PictureRead ReadPicture(");//SPEED step 3: LoadBitmap and the loading in the background take their pictures from it
			Assert.AreEqual(2,Regex.Matches(bodyLoad,Regex.Escape("ImageAdjust.Apply(pictureRead.BitmapShowing,imageAdjustSettings);")).Count,"A single image and a mount item (a DICOM image is filtered with its window).");
			Assert.AreEqual(2,Regex.Matches(bodyLoad,Regex.Escape("ImageAdjust.WindowDicom(pictureRead.BitmapDicomRaw,")).Count,"IMG-P3c-2: DICOM, a single image and a mount item.");
			foreach(string signature in new[] { "private void LoadDocumentInBackground(","private void LoadMountInBackground(" }) {
				StringAssert.Contains(MethodBody(display,signature),"ImageAdjustSettings imageAdjustSettings=GetAdjustSettings(document);","The image's own filters are handed over.");
			}
			StringAssert.Contains(MethodBody(display,"private void LoadBitmap(int idx,EnumLoadBitmapType loadBitmapType){"),
				"ReadPicture(_documentArrayShowing[idx],PatFolder,GetAdjustSettings(_documentArrayShowing[idx]),");
			string bodyInvalidate=MethodBody(display,"public void InvalidateSettingsColor(bool doApplyAdjust=true) {");
			StringAssert.Contains(bodyInvalidate,"ApplyAdjust(0);","The brightness/contrast slider, a single image.");
			StringAssert.Contains(bodyInvalidate,"ApplyAdjust(_idxSelectedInMount);","The slider, a mount item.");
			StringAssert.Contains(display,"ImageAdjust.ApplyToCopy(_bitmapArrayShowing[0],GetAdjustSettings(listDocuments[i]));","Print all in category (any pixel format).");
		}

		[TestMethod]
		public void Display_TheRawShortcut_OnlyWhenNoFilterChangedThePicture() {
			string bodyLoad=MethodBody(Display(),"private void LoadBitmap(int idx,EnumLoadBitmapType loadBitmapType){");
			StringAssert.Contains(bodyLoad,"&& IsAdjustNeutral(_documentArrayShowing[idx]))","Copying the picture as the raw image would filter it twice.");
		}

		[TestMethod]
		public void Display_ReadsEachDocumentsFiltersOnce_AMountInOneQuery() {
			string display=Display();
			string body=MethodBody(display,"public ImageAdjustSettings GetAdjustSettings(Document document){");
			StringAssert.Contains(body,"DocumentAdjusts.GetForDocs(listDocNums);");
			StringAssert.Contains(MethodBody(display,"public void ClearObjects(){"),"_dictAdjustSettings.Clear();","A new selection reads them again.");
		}

		[TestMethod]
		public void ExportAndPrint_FilterTheWholeImageBeforeTheCropAndRotation_AsTheScreen() {
			string helper=Read("OpenPmsDentalBusiness","Imaging","ImageHelper.cs");
			string body=MethodBody(helper,"public static Bitmap ApplyDocumentSettingsToImage(");
			StringAssert.Contains(body,"bitmapFiltered=ImageAdjust.ApplyToCopy(bitmapWindowed,imageAdjustSettings);");
			Assert.IsTrue(body.IndexOf("ApplyColorSettings(bitmapWindowed,")<body.IndexOf("ImageAdjust.ApplyToCopy("),"Brightness/contrast first.");
			Assert.IsTrue(body.IndexOf("ImageAdjust.ApplyToCopy(")<body.IndexOf("g.RotateTransform("),"Before the rotation and crop.");
			StringAssert.Contains(body,"g.DrawImage(bitmapSource,");
			StringAssert.Contains(body,"&& bitmapFiltered==null) {","No second brightness/contrast.");
			StringAssert.Contains(MethodBody(helper,"public static Bitmap GetImageCroppedDicom(Document document,BitmapDicom bitmapDicom,bool doSaveCropConversion,"),
				"ImageAdjust.WindowDicom(bitmapDicom,document.WindowingMin,document.WindowingMax,imageAdjustSettings);","DICOM thumbnails (IMG-P3c-2; the filters passed in, so a claim render stays without the database).");
			StringAssert.Contains(MethodBody(helper,"public static Bitmap LoadBitmap(Document document,string patFolder){"),"LoadBitmap(document,patFolder,DocumentAdjusts.GetSettings(document))","The image's saved filters.");
			StringAssert.Contains(MethodBody(helper,"public static Bitmap LoadBitmap(Document document,string patFolder,ImageAdjustSettings imageAdjustSettings){"),"WithAdjust(bitmapResult,imageAdjustSettings)",
				"Email attachments, sheet image fields and the pickers (GetBitmapOfDocumentFromDb).");
			StringAssert.Contains(Read("OpenPmsDentalBusiness","Imaging","ClaimAttachImage.cs"),"|| HasAdjustFilters(document);",
				"A filtered image is attached as its filtered copy.");
			StringAssert.Contains(Read("OpenPmsDentalBusiness","Bridges","Pearl","Pearl.cs"),"document,bitmap,imageSettingFlags,imageAdjustSettings:null);",
				"The AI service gets the image itself.");
		}
	}
}
