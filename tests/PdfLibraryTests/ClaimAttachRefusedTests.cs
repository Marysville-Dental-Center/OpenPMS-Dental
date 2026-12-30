// CLAIM-FILES (docs/specs/claim-attach-files.md, sections 3 and 5): the files that the OpenPMS API refuses to print although it prints the pages of others: an older kind of fax, a PDF that needs a password or may not be
// printed, one with too many pages, a form with something filled in that has no picture of its own. Each is made here; its pages go as pictures, or the refusal says what to do. No window, no database. Synthetic files only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace PdfLibraryTests {
	[TestClass]
	public class ClaimAttachRefusedTests {
		private const double WIDTH=612;
		private const double HEIGHT=792;
		///<summary>Of the field and the box on the page of MakeForm, in points from the page's lower left corner.</summary>
		private static readonly RectangleF _rectangleField=new RectangleF(100,600,300,30);
		private static readonly RectangleF _rectangleBox=new RectangleF(100,500,30,30);

		#region Files
		private static byte[] Save(PdfDocument pdfDocument) {
			using MemoryStream memoryStream=new MemoryStream();
			pdfDocument.Save(memoryStream,closeStream:false);
			return memoryStream.ToArray();
		}

		private static byte[] MakePdf(int countPages=1,Action<PdfDocument>? actionChange=null) {
			PdfSharpSetup.Init();
			using PdfDocument pdfDocument=new PdfDocument();
			for(int i=0;i<countPages;i++) {
				PdfPage pdfPage=pdfDocument.AddPage();
				pdfPage.Width=XUnit.FromPoint(WIDTH);
				pdfPage.Height=XUnit.FromPoint(HEIGHT);
				using XGraphics xGraphics=XGraphics.FromPdfPage(pdfPage);
				xGraphics.DrawRectangle(XBrushes.Black,0,0,WIDTH,40);
			}
			actionChange?.Invoke(pdfDocument);
			return Save(pdfDocument);
		}

		///<summary>A page with a text field and a check box, with the field's value and the box's state.</summary>
		private static byte[] MakeForm(string text,bool isTicked,bool hasAppearance=false,bool isAsked=false,string nameTicked="/Yes") {
			return MakePdf(1,pdfDocument => {
				PdfDictionary MakeWidget(string kind,string name,RectangleF rectangle) {
					PdfDictionary pdfDictionary=new PdfDictionary(pdfDocument);
					pdfDictionary.Elements.SetName("/Type","/Annot");
					pdfDictionary.Elements.SetName("/Subtype","/Widget");
					pdfDictionary.Elements.SetName("/FT",kind);
					pdfDictionary.Elements.SetString("/T",name);
					pdfDictionary.Elements.SetInteger("/F",4);
					pdfDictionary.Elements.SetRectangle("/Rect",new PdfRectangle(new XPoint(rectangle.Left,rectangle.Top),new XPoint(rectangle.Right,rectangle.Bottom)));
					pdfDocument.Internals.AddObject(pdfDictionary);
					return pdfDictionary;
				}
				PdfDictionary pdfDictionaryField=MakeWidget("/Tx","Reason",_rectangleField);
				pdfDictionaryField.Elements.SetString("/V",text);
				PdfDictionary pdfDictionaryBox=MakeWidget("/Btn","Urgent",_rectangleBox);
				pdfDictionaryBox.Elements.SetName("/V",isTicked ? nameTicked : "/Off");
				pdfDictionaryBox.Elements.SetName("/AS",isTicked ? nameTicked : "/Off");
				if(hasAppearance) {
					foreach((PdfDictionary pdfDictionary,bool isBox) in new[] { (pdfDictionaryField,false),(pdfDictionaryBox,true) }) {
						PdfDictionary pdfDictionaryPicture=new PdfDictionary(pdfDocument);
						pdfDictionaryPicture.Elements.SetName("/Subtype","/Form");
						pdfDictionaryPicture.Elements.SetRectangle("/BBox",new PdfRectangle(new XPoint(0,0),new XPoint(30,30)));
						pdfDictionaryPicture.CreateStream(Encoding.ASCII.GetBytes("0 0 30 30 re f"));
						pdfDocument.Internals.AddObject(pdfDictionaryPicture);
						PdfDictionary pdfDictionaryStates=new PdfDictionary(pdfDocument);
						pdfDictionaryStates.Elements.SetReference("/Yes",pdfDictionaryPicture);
						PdfDictionary pdfDictionaryAppearance=new PdfDictionary(pdfDocument);
						if(isBox) {
							pdfDictionaryAppearance.Elements.SetObject("/N",pdfDictionaryStates);
						}
						else {
							pdfDictionaryAppearance.Elements.SetReference("/N",pdfDictionaryPicture);
						}
						pdfDictionary.Elements.SetObject("/AP",pdfDictionaryAppearance);
					}
				}
				PdfArray pdfArray=new PdfArray(pdfDocument);
				PdfArray pdfArrayFields=new PdfArray(pdfDocument);
				foreach(PdfDictionary pdfDictionary in new[] { pdfDictionaryField,pdfDictionaryBox }) {
					pdfArray.Elements.Add(pdfDictionary.Reference!);
					pdfArrayFields.Elements.Add(pdfDictionary.Reference!);
				}
				pdfDocument.Pages[0].Elements.SetObject("/Annots",pdfArray);
				PdfDictionary pdfDictionaryForm=new PdfDictionary(pdfDocument);
				pdfDictionaryForm.Elements.SetObject("/Fields",pdfArrayFields);
				if(isAsked) {
					pdfDictionaryForm.Elements.SetBoolean("/NeedAppearances",true);
					pdfDictionaryForm.Elements.SetString("/DA","/Helv 12 Tf 0 g");
				}
				pdfDocument.Internals.AddObject(pdfDictionaryForm);
				pdfDocument.Internals.Catalog.Elements.SetReference("/AcroForm",pdfDictionaryForm);
			});
		}

		///<summary>One page, black and white as a fax, half of it black.</summary>
		private static byte[] MakeTiff(EncoderValue encoderValue) {
			using Bitmap bitmapColor=new Bitmap(200,100);
			using(Graphics graphics=Graphics.FromImage(bitmapColor)) {
				graphics.Clear(Color.White);
				graphics.FillRectangle(Brushes.Black,0,0,200,50);
			}
			using Bitmap bitmap=bitmapColor.Clone(new Rectangle(0,0,200,100),PixelFormat.Format1bppIndexed);
			using EncoderParameters encoderParameters=new EncoderParameters(1);
			encoderParameters.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Compression,(long)encoderValue);
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageCodecInfo.GetImageEncoders().First(x => x.FormatID==ImageFormat.Tiff.Guid),encoderParameters);
			return memoryStream.ToArray();
		}

		///<summary>The same picture as a fax of group 3 without the marks at the lines' ends (Compression 2), which Windows reads and does not write: its CompressionRle is PackBits (32773).</summary>
		private static byte[] MakeTiffFaxRle() {
			byte[] arrayBlack={ 0x35,0x0C,0x91,0x40 };//no white, 192 and 8 black
			byte[] arrayWhite={ 0x5E,0x60 };//192 and 8 white
			byte[] arrayPicture=Enumerable.Repeat(arrayBlack,50).Concat(Enumerable.Repeat(arrayWhite,50)).SelectMany(x => x).ToArray();
			(ushort tag,ushort type,uint value)[] arrayEntries={ (256,3,200),(257,3,100),(258,3,1),(259,3,TiffCompressions.FAX_GROUP_3_RLE),(262,3,0),(273,4,8),(277,3,1),(278,4,100),(279,4,(uint)arrayPicture.Length) };
			using MemoryStream memoryStream=new MemoryStream();
			using BinaryWriter binaryWriter=new BinaryWriter(memoryStream);
			binaryWriter.Write(Encoding.ASCII.GetBytes("II*\0"));
			binaryWriter.Write((uint)(8+arrayPicture.Length));
			binaryWriter.Write(arrayPicture);
			binaryWriter.Write((ushort)arrayEntries.Length);
			foreach((ushort tag,ushort type,uint value) in arrayEntries) {
				binaryWriter.Write(tag);
				binaryWriter.Write(type);
				binaryWriter.Write(1u);
				binaryWriter.Write(value);
			}
			binaryWriter.Write(0u);
			binaryWriter.Flush();
			return memoryStream.ToArray();
		}
		#endregion Files

		///<summary>rectangle: in points of the page, from its lower left corner.</summary>
		private static bool HasInk(byte[] arrayBytesPng,RectangleF rectangle) {
			using Bitmap bitmap=new Bitmap(new MemoryStream(arrayBytesPng));
			double scale=bitmap.Height/HEIGHT;
			for(int y=(int)((HEIGHT-rectangle.Bottom)*scale)+1;y<(HEIGHT-rectangle.Top)*scale-1;y++) {
				for(int x=(int)(rectangle.Left*scale)+1;x<rectangle.Right*scale-1;x++) {
					if(bitmap.GetPixel(x,y).GetBrightness()<0.5f) {
						return true;
					}
				}
			}
			return false;
		}

		private static List<(byte[] FileBytes,string Extension,string DisplayedFileName)> Attach(byte[] arrayBytes,string extension) {
			return ClaimAttachPages.GetToAttach(arrayBytes,extension,"narrative"+extension,isPicturesOnly:false,isPagesPrinted:true,"test");
		}

		private static string GetRefusal(byte[] arrayBytes,string extension) {
			return Assert.ThrowsExactly<InvalidOperationException>(() => Attach(arrayBytes,extension)).Message;
		}

		///<summary>As it is where the API prints its pages, and on every other connection; as pictures while the API prints nothing else.</summary>
		[TestMethod]
		public void AnOrdinaryFile_GoesAsItIs_OrAsPictures_ByWhatTheApiPrints() {
			foreach((byte[] arrayBytes,string extension) in new[] { (MakePdf(2),".pdf"),(MakeTiff(EncoderValue.CompressionLZW),".tif"),(MakeTiff(EncoderValue.CompressionCCITT4),".TIFF") }) {
				Assert.AreEqual((arrayBytes,extension,"narrative"+extension),Attach(arrayBytes,extension).Single(),extension);
				Assert.AreSame(arrayBytes,ClaimAttachPages.GetToAttach(arrayBytes,extension,"a",isPicturesOnly:false,isPagesPrinted:false,"test").Single().FileBytes,"another connection");
				Assert.IsTrue(ClaimAttachPages.GetToAttach(arrayBytes,extension,"narrative"+extension,isPicturesOnly:true,isPagesPrinted:false,"test").All(x => x.Extension==".png"),extension);
			}
			byte[] arrayBytesPng=Encoding.ASCII.GetBytes("a picture is never looked into");
			Assert.AreSame(arrayBytesPng,ClaimAttachPages.GetToAttach(arrayBytesPng,".png","photo.png",isPicturesOnly:true,isPagesPrinted:false,"test").Single().FileBytes);
		}

		[TestMethod]
		public void AFaxOfGroup3_GoesAsAPicture() {
			foreach((byte[] arrayBytes,int compression) in new[] { (MakeTiff(EncoderValue.CompressionCCITT3),TiffCompressions.FAX_GROUP_3),(MakeTiffFaxRle(),TiffCompressions.FAX_GROUP_3_RLE) }) {
				Assert.IsTrue(TiffCompressions.TryRead(arrayBytes,out List<int> listCompressions));
				CollectionAssert.AreEqual(new[] { compression },listCompressions);
				(byte[] fileBytes,string extension,string displayedFileName)=Attach(arrayBytes,".tif").Single();
				Assert.AreEqual((".png","narrative.png"),(extension,displayedFileName));
				using Bitmap bitmap=new Bitmap(new MemoryStream(fileBytes));
				Assert.AreEqual((new Size(200,100),true,false),(bitmap.Size,bitmap.GetPixel(100,20).GetBrightness()<0.5f,bitmap.GetPixel(100,80).GetBrightness()<0.5f));
			}
		}

		///<summary>By its own directory, whichever order its bytes have. A file that ends early or goes round in a circle is not understood, and is not sent as it is.</summary>
		[TestMethod]
		public void ATiffsCompressions_AreReadFromIt() {
			byte[] Make(bool isLittle,int placeNext) {
				byte[] arrayBytes=new byte[26];
				void Put(int place,int value,int count) {
					for(int i=0;i<count;i++) {
						arrayBytes[place+(isLittle ? i : count-1-i)]=(byte)(value>>(8*i));
					}
				}
				arrayBytes[0]=arrayBytes[1]=(byte)(isLittle ? 'I' : 'M');
				Put(2,42,2);
				Put(4,8,4);//the page
				Put(8,1,2);//entries
				Put(10,259,2);
				Put(12,3,2);
				Put(14,1,4);
				Put(18,3,2);
				Put(22,placeNext,4);
				return arrayBytes;
			}
			foreach(bool isLittle in new[] { true,false }) {
				Assert.IsTrue(TiffCompressions.TryRead(Make(isLittle,0),out List<int> listCompressions));
				CollectionAssert.AreEqual(new[] { 3 },listCompressions);
				Assert.IsFalse(TiffCompressions.TryRead(Make(isLittle,8),out _),"the page again");
				Assert.IsFalse(TiffCompressions.TryRead(Make(isLittle,5000),out _),"behind its end");
				Assert.IsFalse(TiffCompressions.TryRead(Make(isLittle,0).Take(20).ToArray(),out _),"cut");
			}
			Assert.IsFalse(TiffCompressions.TryRead(new byte[0],out _));
			Assert.IsTrue(ClaimAttachPages.NeedsPictures("scan.tif",Encoding.ASCII.GetBytes("not a TIFF at all"),"test"));
		}

		[TestMethod]
		public void APdfThatNeedsAPassword_IsRefused_WithWhatToDo() {
			string refusal=GetRefusal(MakePdf(1,x => {
				x.SecuritySettings.UserPassword="sample-1";
				x.SecuritySettings.OwnerPassword="sample-2";
			}),".pdf");
			StringAssert.Contains(refusal,"needs a password");
			StringAssert.Contains(refusal,"print it to a PDF");
		}

		///<summary>Whoever attaches it can read it, so its pages go as pictures, as before the API printed them.</summary>
		[TestMethod]
		public void APdfThatMayNotBePrinted_GoesAsPictures() {
			byte[] MakeProtected(bool mayPrint) => MakePdf(2,x => {
				x.SecuritySettings.OwnerPassword="sample-2";
				x.SecuritySettings.PermitPrint=mayPrint;
			});
			CollectionAssert.AreEqual(new[] { "narrative page 1 of 2.png","narrative page 2 of 2.png" },Attach(MakeProtected(false),".pdf").Select(x => x.DisplayedFileName).ToArray());
			Assert.AreEqual(".pdf",Attach(MakeProtected(true),".pdf").Single().Extension,"protected, but it may be printed");
		}

		[TestMethod]
		public void APdfWithTooManyPages_IsRefused_WithWhatToDo() {
			byte[] arrayBytes=MakePdf(PdfPagePictures.MAX_PAGES+1);
			Assert.IsTrue(ClaimAttachPages.NeedsPictures("a.pdf",arrayBytes,"test"));
			StringAssert.Contains(GetRefusal(arrayBytes,".pdf"),"more than 200 pages. Divide it");
			Assert.IsFalse(ClaimAttachPages.NeedsPictures("a.pdf",MakePdf(PdfPagePictures.MAX_PAGES),"test"));
		}

		///<summary>What was typed and ticked is on the picture. Without this it was drawn empty, and nothing said so.</summary>
		[TestMethod]
		public void AForm_WhoseEntriesHaveNoPictures_GoesAsAPicture_WithTheEntries() {
			byte[] arrayBytes=MakeForm("Fractured cusp",isTicked:true);
			Assert.AreEqual(PdfFormState.Missing,PdfFormAppearances.GetState(arrayBytes,"test"));
			(byte[] fileBytes,string extension,string _)=Attach(arrayBytes,".pdf").Single();
			Assert.AreEqual(".png",extension);
			Assert.IsTrue(HasInk(fileBytes,_rectangleField),"the text");
			Assert.IsTrue(HasInk(fileBytes,_rectangleBox),"the cross");
			byte[] arrayBytesTextOnly=Attach(MakeForm("Fractured cusp",isTicked:false),".pdf").Single().FileBytes;
			Assert.IsTrue(HasInk(arrayBytesTextOnly,_rectangleField) && !HasInk(arrayBytesTextOnly,_rectangleBox));
			//A program can call the ticked state what it likes; PDFium alone draws nothing then.
			Assert.IsTrue(HasInk(Attach(MakeForm("",isTicked:true,nameTicked:"/1"),".pdf").Single().FileBytes,_rectangleBox),"another name");
		}

		///<summary>An ordinary form, whose entries bring their pictures along, while the API prints pictures only. PDFium's page has none of a form's fields: they were missing, and nothing said so.</summary>
		[TestMethod]
		public void AForm_WithItsPictures_HasTheEntriesOnItsPagesToo() {
			byte[] fileBytes=ClaimAttachPages.GetToAttach(MakeForm("Fractured cusp",isTicked:true,hasAppearance:true),".pdf","a.pdf",isPicturesOnly:true,isPagesPrinted:false,"test").Single().FileBytes;
			Assert.IsTrue(HasInk(fileBytes,_rectangleField),"the text");
			Assert.IsTrue(HasInk(fileBytes,_rectangleBox),"the box");
			fileBytes=ClaimAttachPages.GetToAttach(MakeForm("",isTicked:false),".pdf","a.pdf",isPicturesOnly:true,isPagesPrinted:false,"test").Single().FileBytes;
			Assert.IsFalse(HasInk(fileBytes,_rectangleField) || HasInk(fileBytes,_rectangleBox),"nothing is filled in");
		}

		///<summary>The form asks whoever shows it for the pictures: PDFium makes them, also without a font in the form.</summary>
		[TestMethod]
		public void AForm_ThatAsksForThePictures_GoesAsAPicture_WithTheText() {
			byte[] arrayBytes=MakeForm("Fractured cusp",isTicked:false,isAsked:true);
			Assert.AreEqual(PdfFormState.MadeWhenDrawn,PdfFormAppearances.GetState(arrayBytes,"test"));
			(byte[] fileBytes,string extension,string _)=Attach(arrayBytes,".pdf").Single();
			Assert.AreEqual(".png",extension);
			Assert.IsTrue(HasInk(fileBytes,_rectangleField));
		}

		[TestMethod]
		public void AForm_ThatIsEmpty_OrHasItsPictures_GoesAsItIs() {
			foreach(byte[] arrayBytes in new[] { MakeForm("",isTicked:false),MakeForm("Fractured cusp",isTicked:true,hasAppearance:true) }) {
				Assert.AreEqual(PdfFormState.Complete,PdfFormAppearances.GetState(arrayBytes,"test"));
				Assert.AreSame(arrayBytes,Attach(arrayBytes,".pdf").Single().FileBytes);
			}
			Assert.AreEqual(PdfFormState.NotKnown,PdfFormAppearances.GetState(Encoding.ASCII.GetBytes("%PDF-1.7 not really"),"test"));
		}

		///<summary>A text file of the patient's images is attached as a PDF made from it: while the API prints pictures only, as that PDF's pages. It went as a PDF, which Edit Claim then refused.</summary>
		[TestMethod]
		public void ATextFile_WhileTheApiPrintsPicturesOnly_GoesAsPictures() {
			byte[] arrayBytesPdf=ClaimAttachFiles.MakePdfFromText(Encoding.UTF8.GetBytes("Narrative for tooth 30"));
			(byte[] _,string extension,string displayedFileName)=ClaimAttachPages.GetToAttach(arrayBytesPdf,".pdf","notes.pdf",isPicturesOnly:true,isPagesPrinted:false,"test").Single();
			Assert.AreEqual((".png","notes.png"),(extension,displayedFileName));
		}
	}
}
