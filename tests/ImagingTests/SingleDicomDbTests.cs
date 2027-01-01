// IMG-16ALL slice 1 (docs/specs/xray-16bit-originals.md, section 11): the places that could not take a DICOM X-ray outside a mount: a sheet's patient
// image on paper, Print a category, the Chart's image strip, Copy and Export; and the automatic image analysis, which gets every X-ray as the
// picture it is shown as. A scratch database and scratch A to Z folders. Synthetic data only; nothing reaches the network.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PearlBridge=OpenPmsDentalBusiness.Bridges.Pearl;

namespace ImagingTests {
	[TestClass]
	public class SingleDicomDbTests {
		private string _atoZ="";
		private Patient _patient=new Patient();

		[TestInitialize]
		public void TestInitialize() {
			ImagingDb.Begin();
			PdfSharpSetup.Init();//as every program does at start
			_atoZ=Path.Combine(Path.GetTempPath(),"aimg_dicom_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_atoZ);
			ImagingDb.SetStorage(DataStorageType.LocalAtoZ,_atoZ);
			_patient=ImagingDb.CreatePatient("dicom");
		}

		[TestCleanup]
		public void TestCleanup() {
			if(ImagingDb.SkipReason==null) {
				ImagingDb.SetStorage(DataStorageType.InDatabase);
			}
			Directory.Delete(_atoZ,true);
		}

		///<summary>A single 16-bit X-ray, 40 x 40: its left half 100/255 of the full range, its right half 150/255, shown through a window of 100 to 150: the
		///left is black and the right is white. Shown without the window, or with it twice, the two are something else.</summary>
		private Document MakeXray() {
			byte[] bytes=SyntheticDicom.Gray16(40,40,(x,y) => (ushort)((x<20 ? 100 : 150)*256));
			Document document=ImageStore.Import(bytes,ImagingDb.GetImageCategory(),ImageType.Radiograph,_patient,"application/dicom",".dcm");
			Document documentOld=document.Copy();
			document.WindowingMin=100;
			document.WindowingMax=150;
			Documents.Update(document,documentOld);
			return Documents.GetByNum(document.DocNum);
		}

		private string PathOf(Document document) {
			return Path.Combine(ImageStore.GetPatientFolder(_patient,ImageStore.GetPreferredAtoZpath()),document.FileName);
		}

		private static void AssertThroughItsWindow(Bitmap bitmap,int width,int height,string message) {
			Assert.IsTrue(bitmap.GetPixel(width/4,height/2).R<20,message+": the left half is black, "+bitmap.GetPixel(width/4,height/2));
			Assert.IsTrue(bitmap.GetPixel(width*3/4,height/2).R>235,message+": the right half is white, "+bitmap.GetPixel(width*3/4,height/2));
		}

		[TestMethod]
		public void Sheet_PrintsTheXray_AsItsWindowShowsIt() {
			Document document=MakeXray();
			SheetField sheetField=new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue=document.DocNum.ToString(),Width=100,Height=100 };
			using Bitmap bitmapPage=new Bitmap(100,100);
			using(Graphics g=Graphics.FromImage(bitmapPage)) {
				g.Clear(Color.Red);
				new SheetDrawingJob().DrawFieldImage(sheetField,g,null);
			}
			Assert.AreNotEqual(Color.Red.ToArgb(),bitmapPage.GetPixel(25,50).ToArgb(),"The field was left blank.");
			AssertThroughItsWindow(bitmapPage,100,100,"On paper");
			//The same field in a PDF, which e-mail attaches.
			using PdfDocument pdfDocument=new PdfDocument();
			using(XGraphics xGraphics=XGraphics.FromPdfPage(pdfDocument.AddPage())) {
				new SheetDrawingJob().DrawFieldImage(sheetField,null,xGraphics);
			}
			using MemoryStream memoryStream=new MemoryStream();
			pdfDocument.Save(memoryStream,false);
			StringAssert.Contains(System.Text.Encoding.ASCII.GetString(memoryStream.ToArray()),"/Subtype/Image","The PDF holds the picture.");
			//A file that cannot be read leaves the field blank, as any other image, and stops nothing.
			File.WriteAllText(PathOf(document),"not a DICOM file");
			new SheetDrawingJob().DrawFieldImage(sheetField,Graphics.FromImage(bitmapPage),null);
		}

		///<summary>The page of a PDF, which e-mail attaches and Imaging files: a patient's picture that is gone or no picture has a frame with a word there, too; the place of a logo that is gone stays blank.</summary>
		[TestMethod]
		public void APdfPage_SaysThatAPatientsPictureIsMissing_AndLeavesALogoOut() {
			Document document=MakeXray();
			File.WriteAllText(PathOf(document),"not a DICOM file");
			string Page(SheetField sheetField) {
				sheetField.XPos=50;
				sheetField.YPos=50;
				sheetField.Width=300;
				sheetField.Height=200;
				Sheet sheet=new Sheet { SheetType=SheetTypeEnum.PatientForm,FontName="Arial",FontSize=11f,Width=850,Height=1100,Description="Synthetic",PatNum=_patient.PatNum,
					Parameters=new System.Collections.Generic.List<SheetParameter>(),SheetFields=new System.Collections.Generic.List<SheetField> { sheetField } };
				using PdfDocument pdfDocument=new SheetDrawingJob().CreatePdf(sheet);
				using MemoryStream memoryStream=new MemoryStream();
				pdfDocument.Save(memoryStream,false);
				return System.Text.Encoding.ASCII.GetString(memoryStream.ToArray());
			}
			StringAssert.Contains(Page(new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue=document.DocNum.ToString() }),"/Type/Font","No picture: a word.");
			StringAssert.Contains(Page(new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue="999999" }),"/Type/Font","Gone: a word.");
			Assert.IsFalse(Page(new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue="" }).Contains("/Type/Font"),"None was chosen.");
			Assert.IsFalse(Page(new SheetField { FieldType=SheetFieldType.Image,FieldName="gone_"+Guid.NewGuid().ToString("N")+".png",FieldValue="" }).Contains("/Type/Font"),"A logo.");
		}

		///<summary>Owner, 2026-12-23: "All X-rays (Recommended)", as the ordinary picture the button sends.</summary>
		[TestMethod]
		public void Pearl_GetsTheDicomAsAPicture_ThroughItsWindowOnce() {
			Document document=MakeXray();
			using(PearlBridge? pearlSingle=PearlBridge.SetupPearlForSendingSingle(_patient,document,filePath:PathOf(document))) {
				Assert.IsNotNull(pearlSingle,"An imported DICOM was not sent.");
				AssertThroughItsWindow(pearlSingle!.Bitmap_,40,40,"Single");
			}
			MountItem mountItem=new MountItem { MountItemNum=5,MountNum=6,ItemOrder=1,Width=40,Height=40 };
			using(PearlBridge? pearlMounted=PearlBridge.SetupPearlForSendingSingle(_patient,document,filePath:PathOf(document),mountItem:mountItem)) {
				AssertThroughItsWindow(pearlMounted!.Bitmap_,40,40,"In a mount");
			}
			Assert.IsNull(PearlBridge.SetupPearlForSendingSingle(_patient,document,filePath:PathOf(document),mountItem:new MountItem { ItemOrder=-1 }),
				"An image in the unmounted bar is not sent, as before.");
			File.WriteAllText(PathOf(document),"not a DICOM file");
			Assert.IsNull(PearlBridge.SetupPearlForSendingSingle(_patient,document,filePath:PathOf(document)));
		}

		///<summary>The button gives the pictures as they are on the screen, with their brightness and contrast. In a mount these were applied again: a
		///grey of 100 in a window of 50 to 150 (128 on the screen) was sent as 199.</summary>
		[TestMethod]
		public void Pearl_ButtonInAMount_BrightnessAndContrastOnce() {
			Document document=new Document { FileName="x.png",WindowingMin=50,WindowingMax=150 };
			using Bitmap bitmapShown=new Bitmap(40,40);
			using(Graphics g=Graphics.FromImage(bitmapShown)) {
				g.Clear(Color.FromArgb(128,128,128));
			}
			MountItem mountItem=new MountItem { MountItemNum=5,MountNum=6,ItemOrder=1,Width=40,Height=40 };
			using PearlBridge pearl=PearlBridge.SetupPearlForSendingSingle(_patient,document,bitmapShown,mountItem:mountItem,isBitmapAsShown:true);
			Assert.AreEqual(128,pearl.Bitmap_.GetPixel(20,20).R,2);
			using PearlBridge pearlRaw=PearlBridge.SetupPearlForSendingSingle(_patient,document,bitmapShown,mountItem:mountItem);
			Assert.IsTrue(pearlRaw.Bitmap_.GetPixel(20,20).R>180,"An image from its file still gets them.");
		}

		[TestMethod]
		public void Export_TheTypeChosenDecides_CopyIsNamedByWhatItIs() {
			Assert.IsTrue(ImageExportRules.IsPicture("a.dcm",@"C:\x\a.jpg"),"The picture on the screen; it was the DICOM file under a .jpg name.");
			Assert.IsTrue(ImageExportRules.IsPicture("a.dcm",@"C:\x\a.jpeg"));
			Assert.IsFalse(ImageExportRules.IsPicture("a.dcm",@"C:\x\a.dcm"));
			Assert.IsFalse(ImageExportRules.IsPicture("a.dcm",@"C:\x\a.DCM"));
			Assert.IsTrue(ImageExportRules.IsPicture("a.png",@"C:\x\a.png"));
			Assert.IsFalse(ImageExportRules.IsPicture("a.pdf",@"C:\x\a.pdf"));
			Assert.AreEqual("a.jpg",ImageExportRules.GetSuggestedName("a.dcm"));
			StringAssert.StartsWith(ImageExportRules.FILTER_DICOM,"JPEG picture|*.jpg|");
			Assert.AreEqual("a.jpg",ImageCopyRules.GetFileName("a.dcm",isMountItem:false));
			Assert.AreEqual("a.png",ImageCopyRules.GetFileName("a.dcm",isMountItem:true));
			Assert.IsTrue(ImageHelper.IsPicture("a.dcm"));
			Assert.IsTrue(ImageHelper.IsPicture("a.jpg"));
			Assert.IsFalse(ImageHelper.IsPicture("a.pdf"));
		}

		///<summary>The type follows the name whatever its case: "X-RAY.PNG" was saved as a JPEG.</summary>
		[TestMethod]
		public void SavedPicture_IsWhatItsNameSays() {
			using Bitmap bitmap=new Bitmap(8,8);
			foreach((string name,string start) in new[] { ("a.png","89504E47"),("b.PNG","89504E47"),("c.BMP","424D"),("d.JPG","FFD8"),("e.jpeg","FFD8") }) {
				string path=Path.Combine(_atoZ,name);
				ImageStore.SaveBitmap(bitmap,path);
				StringAssert.StartsWith(Convert.ToHexString(File.ReadAllBytes(path)),start,name);
			}
		}

		///<summary>The windows that ask with a dialog or use the clipboard cannot be run in a test, so their source is read: each uses the rule above.</summary>
		[TestMethod]
		public void TheWindows_UseTheRules() {
			string display=Read("OpenPmsDental","User Controls","ControlImageDisplay.cs");
			string export=MethodBody(display,"public void ToolBarExport_Click(");
			Assert.AreEqual(2,Count(export,"ImageExportRules.IsPicture("),"A single image and one in a mount.");
			Assert.AreEqual(2,Count(export,"ImageExportRules.FILTER_DICOM"));
			Assert.AreEqual(2,Count(MethodBody(display,"private void CopyToClipboard("),"ImageCopyRules.GetFileName("));
			StringAssert.Contains(MethodBody(Read("OpenPmsDental","Main Modules","ControlImages.cs"),"private void ToolBarPrintCategory("),"ImageHelper.IsPicture(");
			StringAssert.Contains(MethodBody(Read("OpenPmsDental","Main Modules","ControlImages.cs"),"private void ToolBarProgram_Click("),"isBitmapAsShown:true");
			string chart=Read("OpenPmsDental","Main Modules","ControlChart.cs");
			int idxEvent=chart.IndexOf("EventImageClick?.Invoke(this,new EventArgsImageClick(");
			Assert.IsTrue(idxEvent>0);
			StringAssert.Contains(chart.Substring(idxEvent-900,900),"if(!ImageHelper.IsPicture(document.FileName))","The Chart opens a DICOM in Images, not in Windows.");
		}

		private static string Read(params string[] arrayParts) {
			return File.ReadAllText(TestDb.FindRepoFile(Path.Combine(arrayParts)));
		}

		private static string MethodBody(string source,string signature) {
			int idxStart=source.IndexOf(signature);
			Assert.IsTrue(idxStart>=0,signature+" not found.");
			return source.Substring(idxStart,source.IndexOf("\n\t\t}",idxStart)-idxStart);
		}

		private static int Count(string source,string part) {
			return source.Split(new[] { part },StringSplitOptions.None).Length-1;
		}
	}
}
