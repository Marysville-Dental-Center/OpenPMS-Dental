// HALF-FILLED (docs/port-notes/TYPED-TEXT.md): a sheet whose pictures get no answer opens without them, with its signature boxes. Before, the rest of its opening did not run. Synthetic data only, no
// database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Document=OpenPmsDentalBusiness.Document;
using Label=System.Windows.Forms.Label;
using Sheet=OpenPmsDentalBusiness.Sheet;
using SheetField=OpenPmsDentalBusiness.SheetField;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SheetPictureUnreadTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic;

		///<summary>The practice's picture, an image and a mount of the patient. A failure of the server and a refusal are the same here.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(503,false)]
		[DataRow(403,false)]
		[DataRow(503,true)]
		public void PicturesThatAreNotRead_AreLeftOut_AndTheSheetIsLaidOut(int status,bool isInTerminal) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				tasksKit.Server.FuncRaw=x => new FakeRawAnswer { Status=status,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not read\",\"status\":"+status+"}") };
				Sheet sheet=new Sheet { SheetNum=77,PatNum=5,Width=400,Height=500,SheetFields=new List<SheetField> {
					new SheetField { FieldType=SheetFieldType.Image,FieldName="logo.png",FieldValue="",Width=60,Height=40 },
					new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue="12",Width=60,Height=40 },
					new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue="MountNum:13",Width=60,Height=40 },
					new SheetField { FieldType=SheetFieldType.SigBox,FieldName="sig",FieldValue="",Width=200,Height=60,IsRequired=true } } };
				ApiSendAsyncTests.RunInWindow(form => {
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet,IsInTerminal=isInTerminal };
					Assert.AreNotEqual(IntPtr.Zero,formSheetFillEdit.Handle);
					MethodInfo methodInfo=typeof(FormSheetFillEdit).GetMethod("LoadImages",FLAGS)!;
					methodInfo.Invoke(formSheetFillEdit,null);
					methodInfo.Invoke(formSheetFillEdit,null);//as after a save
					typeof(FormSheetFillEdit).GetMethod("LayoutFields",FLAGS)!.Invoke(formSheetFillEdit,null);
					Assert.HasCount(1,(List<SignatureBoxWrapper>)typeof(FormSheetFillEdit).GetField("_listSignatureBoxWrappers",FLAGS)!.GetValue(formSheetFillEdit)!);
					Control panelMain=(Control)typeof(FormSheetFillEdit).GetField("panelMain",FLAGS)!.GetValue(formSheetFillEdit)!;
					Assert.HasCount(1,panelMain.Controls.OfType<Label>().Where(x => x.Text=="A picture of this form is not shown.").ToList(),"Beside the signature.");
					return Task.CompletedTask;
				});
				Assert.AreEqual(isInTerminal ? "" : "A picture of this form could not be read.",string.Join(" | ",tasksKit.ListShown));
				Assert.AreNotEqual(0,tasksKit.Server.GetRequests().Count,"It asked.");
				Assert.AreEqual("logo.png:|1:12|1:MountNum:13|sig:",string.Join("|",sheet.SheetFields.Select(x => x.FieldName+":"+x.FieldValue)),"What a save stores.");
				Assert.IsTrue(sheet.SheetFields.All(x => x.BitmapLoaded==null));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The layout opens without a picture that is broken, so that it can be taken off there. No answer at all goes on to the net under every window, which closes it (OpeningWindow).</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow("store_unavailable",true)]
		[DataRow("database_unavailable",false)]
		public void ALayout_OpensWithoutABrokenPicture(string code,bool isOpen) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				SheetDef sheetDef=new SheetDef { SheetDefNum=3,Width=400,Height=500,SheetFieldDefs=new List<SheetFieldDef> {
					new SheetFieldDef { FieldType=SheetFieldType.Image,FieldName="logo.png",Width=60,Height=40 },new SheetFieldDef { FieldType=SheetFieldType.Image,FieldName="other.png",Width=60,Height=40 } } };
				ApiSendAsyncTests.RunInWindow(form => {
					using FormSheetDefEdit formSheetDefEdit=new FormSheetDefEdit(sheetDef);
					ApiRows.FuncGetSessionOverride=() => throw new ApiException("getPracticeFile",503,code,"","Not given.");
					MethodInfo methodInfo=typeof(FormSheetDefEdit).GetMethod("LoadImages",FLAGS)!;
					if(isOpen) {
						methodInfo.Invoke(formSheetDefEdit,null);
					}
					else {
						Assert.IsInstanceOfType<ApiException>(Assert.ThrowsExactly<TargetInvocationException>(() => methodInfo.Invoke(formSheetDefEdit,null)).InnerException);
					}
					return Task.CompletedTask;
				});
				Assert.AreEqual(isOpen ? "A picture of this sheet could not be read. Its place is empty." : "",string.Join(" | ",tasksKit.ListShown));
				Assert.HasCount(2,sheetDef.SheetFieldDefs);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>The images of a lab order: one that is locked or damaged stays in the list. Before, the window did not open because of it.</summary>
		[TestMethod]
		[Timeout(120000)]
		[DataRow(503,"store_unavailable")]
		[DataRow(409,"file_damaged")]
		public void ALabOrdersImages_AreListed_WithOneThatIsNotRead(int status,string code) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				TasksKit.FillDefs();
				ApiSendAsyncTests.RunInWindow(form => {
					using FormEhrLabImageEdit formEhrLabImageEdit=new FormEhrLabImageEdit(5,3);
					typeof(FormEhrLabImageEdit).GetField("_listPatientDocuments",FLAGS)!.SetValue(formEhrLabImageEdit,
						new List<Document> { new Document { DocNum=12,PatNum=5,FileName="sample.jpg",Description="Sample" } });
					ApiRows.FuncGetSessionOverride=() => throw new ApiException("getDocumentFile",status,code,"","Not given.");
					typeof(FormEhrLabImageEdit).GetMethod("FillGrid",FLAGS)!.Invoke(formEhrLabImageEdit,null);
					GridOD gridMain=(GridOD)typeof(FormEhrLabImageEdit).GetField("gridMain",FLAGS)!.GetValue(formEhrLabImageEdit)!;
					Assert.AreEqual("Sample",gridMain.ListGridRows.Single().Cells[3].Text);
					return Task.CompletedTask;
				});
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>On paper, in the PDF, in the e-mail's attachment and in the copy filed in Imaging, which are all drawn here. A logo that is not there leaves its place blank on a statement or a letter, as in 0.5.3; from a
		///signed form, and a patient's own picture from any sheet, nothing is left out without a word: one that is gone or damaged has a frame with a word, and one that cannot be read now stops the page.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(404,"file_missing",SheetFieldType.Image,false,"blank")]
		[DataRow(503,"store_unavailable",SheetFieldType.Image,false,"blank")]
		[DataRow(409,"file_damaged",SheetFieldType.Image,false,"blank")]
		[DataRow(503,"database_unavailable",SheetFieldType.Image,false,"stopped")]
		[DataRow(404,"file_missing",SheetFieldType.Image,true,"a word")]
		[DataRow(503,"store_unavailable",SheetFieldType.Image,true,"stopped")]
		[DataRow(409,"file_damaged",SheetFieldType.Image,true,"a word")]
		[DataRow(404,"not_found",SheetFieldType.PatImage,false,"a word")]
		[DataRow(503,"store_unavailable",SheetFieldType.PatImage,false,"stopped")]
		[DataRow(409,"file_damaged",SheetFieldType.PatImage,false,"a word")]
		public void OnThePage_APictureThatIsMissing(int status,string code,SheetFieldType sheetFieldType,bool isSigned,string expected) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				tasksKit.Server.FuncRaw=x => new FakeRawAnswer { Status=status,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not read\",\"status\":"+status+",\"code\":\""+code+"\"}") };
				Sheet sheet=new Sheet { SheetNum=77,PatNum=5,Width=300,Height=300,SheetFields=new List<SheetField> {
					new SheetField { FieldType=sheetFieldType,FieldName="logo.png",FieldValue=sheetFieldType==SheetFieldType.PatImage ? "12" : "",XPos=10,YPos=10,Width=200,Height=100 },
					new SheetField { FieldType=SheetFieldType.SigBox,FieldName="",FieldValue=isSigned ? "0synthetic" : "",XPos=10,YPos=200,Width=200,Height=60 } } };
				using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(300,300);
				using System.Drawing.Graphics g=System.Drawing.Graphics.FromImage(bitmap);
				g.Clear(System.Drawing.Color.White);
				//By its name: the method also takes a page of a PDF, whose library this project does not have.
				string result;
				try {
					typeof(SheetDrawingJob).GetMethod("DrawFieldPicture")!.Invoke(new SheetDrawingJob(),new object?[] { sheet.SheetFields[0],sheet,g,null });
					int CountDark(int x1,int y1,int x2,int y2) => Enumerable.Range(x1,x2-x1).Sum(x => Enumerable.Range(y1,y2-y1).Count(y => bitmap.GetPixel(x,y).GetBrightness()<0.6f));
					result=CountDark(0,0,300,300)==0 ? "blank" : CountDark(10,10,211,11)>190 && CountDark(12,12,209,109)>20 ? "a word" : "something else";
				}
				catch(TargetInvocationException ex) when(ex.InnerException is ApiException) {
					result="stopped";
				}
				Assert.AreEqual(expected,result);
				Assert.AreNotEqual(0,tasksKit.Server.GetRequests().Count,"It asked.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>A statement and a signed form go the whole way, on paper and into a PDF: first the layout, which asks for the logo too, then the page. The layout alone stopped every statement with a locked logo.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(503,"store_unavailable",false,true)]
		[DataRow(409,"file_damaged",false,true)]
		[DataRow(409,"file_damaged",true,true)]
		[DataRow(503,"store_unavailable",true,false)]
		[DataRow(503,"database_unavailable",false,false)]
		public void AWholeSheet_GoesFromItsLayoutToThePage_WithALogoThatIsNotRead(int status,string code,bool isSigned,bool isPrinted) {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				tasksKit.Server.FuncRaw=x => new FakeRawAnswer { Status=status,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not read\",\"status\":"+status+",\"code\":\""+code+"\"}") };
				Sheet MakeSheet() {
					Sheet sheet=new Sheet { SheetType=isSigned ? SheetTypeEnum.Consent : SheetTypeEnum.Statement,PatNum=5,Width=300,Height=400,FontName="Arial",FontSize=10,Description="Synthetic",
						Parameters=new List<SheetParameter>(),SheetFields=new List<SheetField> {
							new SheetField { FieldType=SheetFieldType.Image,FieldName="logo.png",FieldValue="",FontName="Arial",FontSize=10,XPos=10,YPos=10,Width=200,Height=100 },
							new SheetField { FieldType=SheetFieldType.StaticText,FieldName="",FieldValue="Synthetic text",FontName="Arial",FontSize=10,XPos=10,YPos=150,Width=200,Height=20 } } };
					if(isSigned) {
						sheet.SheetFields.Add(new SheetField { FieldType=SheetFieldType.SigBox,FieldName="",FieldValue="0synthetic",FontName="Arial",FontSize=10,XPos=10,YPos=250,Width=200,Height=60 });
					}
					return sheet;
				}
				void OnPaper() {
					Type type=typeof(PrinterL).Assembly.GetType("OpenPmsDental.SheetPrintingJob",throwOnError:true)!;
					object sheetPrintingJob=Activator.CreateInstance(type,nonPublic:true)!;
					type.GetMethod("LayOut",FLAGS)!.Invoke(sheetPrintingJob,new object?[] { MakeSheet(),1 });
					using System.Drawing.Bitmap bitmap=new System.Drawing.Bitmap(300,400);
					using System.Drawing.Graphics g=System.Drawing.Graphics.FromImage(bitmap);
					g.Clear(System.Drawing.Color.White);
					System.Drawing.Rectangle rectangle=new System.Drawing.Rectangle(0,0,300,400);
					type.GetMethod("pd_PrintPage",FLAGS)!.Invoke(sheetPrintingJob,
						new object?[] { null,new System.Drawing.Printing.PrintPageEventArgs(g,rectangle,rectangle,new System.Drawing.Printing.PageSettings()) });
					int CountDark(int y1,int y2) => Enumerable.Range(0,300).Sum(x => Enumerable.Range(y1,y2-y1).Count(y => bitmap.GetPixel(x,y).GetBrightness()<0.6f));
					Assert.IsTrue(CountDark(145,180)>20,"The text of the sheet.");
					Assert.AreEqual(isSigned,CountDark(0,120)>100,"The frame with the word; else a blank place.");
				}
				void AsPdf() {
					//By name, as above: this project does not have the library of the PDF.
					using IDisposable pdfDocument=(IDisposable)typeof(SheetDrawingJob).GetMethod("CreatePdf")!.Invoke(new SheetDrawingJob(),new object?[] { MakeSheet(),null,null,null,null,null })!;
					using System.IO.MemoryStream memoryStream=new System.IO.MemoryStream();
					pdfDocument.GetType().GetMethod("Save",new[] { typeof(System.IO.Stream),typeof(bool) })!.Invoke(pdfDocument,new object?[] { memoryStream,false });
					StringAssert.Contains(System.Text.Encoding.ASCII.GetString(memoryStream.ToArray()),"/Type/Font","The text of the sheet.");
				}
				ApiSendAsyncTests.RunInWindow(form => {
					foreach(Action action in new Action[] { OnPaper,AsPdf }) {
						if(isPrinted) {
							action();
							continue;
						}
						Assert.IsInstanceOfType<ApiException>(Assert.ThrowsExactly<TargetInvocationException>(action).InnerException,"No page without it.");
					}
					return Task.CompletedTask;
				});
				Assert.AreNotEqual(0,tasksKit.Server.GetRequests().Count,"It asked.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		///<summary>Before, nothing came out of the printer, and nobody was told.</summary>
		[TestMethod]
		public void APageThatGotNoAnswer_IsSaidNotToBePrinted() {
			using TasksKit tasksKit=new TasksKit();
			PrinterL.TellNotPrinted(new ApiException("getPracticeFile",503,"store_unavailable","","The file cannot be read."));
			PrinterL.TellNotPrinted(new InvalidOperationException("Another fault stays with who prints."));
			PrinterL.TellNotPrinted(null);
			StringAssert.StartsWith(tasksKit.ListShown.Single(),"It was not printed.");
		}

		///<summary>Without any answer each picture could wait a minute, so the first one is the last that is asked for.</summary>
		[TestMethod]
		[Timeout(120000)]
		public void WithoutAnyAnswer_TheOtherPicturesAreNotAskedFor() {
			using TasksKit tasksKit=new TasksKit();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Images;
			try {
				int countAsked=0;
				Sheet sheet=new Sheet { SheetNum=77,PatNum=5,Width=400,Height=500,SheetFields=Enumerable.Range(1,4)
					.Select(x => new SheetField { FieldType=SheetFieldType.PatImage,FieldName="1",FieldValue=x.ToString(),Width=60,Height=40 }).ToList() };
				ApiSendAsyncTests.RunInWindow(form => {
					using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=sheet };
					ApiRows.FuncGetSessionOverride=() => {
						countAsked++;
						throw new ApiException("getDocument",0,"","","No answer.");
					};
					typeof(FormSheetFillEdit).GetMethod("LoadImages",FLAGS)!.Invoke(formSheetFillEdit,null);
					return Task.CompletedTask;
				});
				Assert.AreEqual(1,countAsked);
				Assert.HasCount(1,tasksKit.ListShown);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}
