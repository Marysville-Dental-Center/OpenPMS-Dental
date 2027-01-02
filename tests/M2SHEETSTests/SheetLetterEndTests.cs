// The end of a letter (docs/specs/sheet-fit.md): "Sincerely,", the name and the last line of the text on one page, above the bottom margin, on paper and in a PDF alike. Synthetic data only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Linq;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace M2SHEETSTests {
	[TestClass]
	public class SheetLetterEndTests {
		[TestInitialize]
		public void TestInitialize() {
			Samples.UseUsEnglish();
			Samples.RequireFonts("Arial");
		}

		///<summary>The places of the built-in patient letter, or of the letter to a referral.</summary>
		private static Sheet NewLetter(string text,SheetTypeEnum sheetType=SheetTypeEnum.PatientLetter,int yPosFoot=0) {
			bool isPatient=sheetType!=SheetTypeEnum.ReferralLetter;
			SheetField NewField(string name,string value,int yPos,int width,int height=19) {
				SheetField field=Samples.TextField(value,xPos:100,yPos:yPos,width:width,height:height);
				field.FieldName=name;
				return field;
			}
			SheetField fieldText=NewField("",text,isPatient ? 385 : 404,650,isPatient ? 200 : 19);
			fieldText.GrowthBehavior=GrowthBehaviorEnum.DownGlobal;
			int yPosClosing=isPatient ? 604 : 442;
			List<SheetField> listFields=new List<SheetField> { NewField("","Example Dental",100,320),NewField("","Dear Jane,",isPatient ? 347 : 366,280),fieldText,NewField("","Sincerely,",yPosClosing,100),NewField("","Alex Sample, DDS",yPosClosing+76,320) };
			if(yPosFoot>0) {
				listFields.Add(NewField("","The foot",yPosFoot,320));
			}
			return new Sheet { SheetType=sheetType,FontName="Arial",FontSize=11f,Width=850,Height=1100,Description="Synthetic",Parameters=new List<SheetParameter>(),SheetFields=listFields };
		}

		private static string Lines(int count) {
			return string.Join("\r\n",Enumerable.Range(1,count).Select(x => "Line "+x+" of "+count));
		}

		private static int GetPage(int yPos) {
			return yPos<=1040 ? 1 : (yPos-41)/1000+1;
		}

		private static int CountPages(Sheet sheet) {
			return Sheets.CalculatePageCount(sheet,new Margins(0,0,40,60));
		}

		private static SheetField Find(Sheet sheet,string text) {
			return sheet.SheetFields.Single(x => x.FieldValue==text);
		}

		///<summary>Checks the end of a letter that is laid out, and returns its number of pages.</summary>
		private static int AssertEnd(Sheet sheet,string text,bool isPaper,string what) {
			List<SheetField> listPieces=sheet.SheetFields.Where(x => x.GrowthBehavior==GrowthBehaviorEnum.DownGlobal).OrderBy(x => x.YPos).ToList();
			Assert.AreEqual(text,string.Concat(listPieces.Select(x => x.FieldValue)),what);
			SheetField fieldLast=listPieces.Last();
			int bottomText=fieldLast.YPos+(int)Math.Ceiling(fieldLast.Height*(isPaper ? 1.04 : 1));
			SheetField closing=Find(sheet,"Sincerely,");
			SheetField name=Find(sheet,"Alex Sample, DDS");
			Assert.AreEqual(76,name.YPos-closing.YPos,what);
			Assert.IsTrue(closing.YPos-bottomText>=11 && (fieldLast.Height==200 || closing.YPos-bottomText<=19),what+": "+(closing.YPos-bottomText)+" from the text to the closing");
			int page=GetPage(name.YPos);
			Assert.AreEqual(page,GetPage(name.YPos+name.Height),what+": the name is above the margin, "+name.YPos);
			Assert.AreEqual(page,GetPage(closing.YPos),what);
			Assert.AreEqual(page,GetPage(bottomText),what);
			Assert.AreEqual(page,GetPage(fieldLast.YPos+(fieldLast.Height==200 ? 0 : fieldLast.Height-10)),what+": the last line is with them");
			Assert.AreEqual(page,CountPages(sheet),what);
			return page;
		}

		[TestMethod]
		[DataRow(SheetTypeEnum.PatientLetter)]
		[DataRow(SheetTypeEnum.ReferralLetter)]
		public void TheClosing_TheName_AndTheLastLine_AreOnOnePage_OnPaperAndInAPdf(SheetTypeEnum sheetType) {
			HashSet<int> hashSetPages=new HashSet<int>();
			for(int count=1;count<=160;count++) {
				string text=Lines(count);
				int[] arrayPages=new[] { true,false }.Select(x => AssertEnd(SheetTextFit.LayOutCopy(NewLetter(text,sheetType),isPdf:!x),text,x,sheetType+", "+count+" lines, "+(x ? "paper" : "PDF"))).ToArray();
				Assert.AreEqual(arrayPages[0],arrayPages[1],sheetType+", "+count+" lines: as many papers as pages of the PDF");
				hashSetPages.Add(arrayPages[0]);
			}
			Assert.AreEqual(4,hashSetPages.Count);
		}

		///<summary>The line that goes with the closing is the last one that is seen, also within a paragraph, and with the empty lines that were typed behind it.</summary>
		[TestMethod]
		public void TheLastLine_OfALongParagraph() {
			string paragraph=string.Join(" ",Enumerable.Repeat("Thank you for the time that you took at your visit and for your questions.",7));
			int countMoved=0;
			for(int lines=14;lines<=36;lines++) {
				foreach(string end in new[] { "","\r\n\r\n" }) {
					string text=Lines(lines)+"\r\n"+paragraph+end;
					foreach(bool isPaper in new[] { true,false }) {
						Sheet sheet=SheetTextFit.LayOutCopy(NewLetter(text),isPdf:!isPaper);
						List<SheetField> listPieces=sheet.SheetFields.Where(x => x.GrowthBehavior==GrowthBehaviorEnum.DownGlobal).OrderBy(x => x.YPos).ToList();
						Assert.AreEqual(text.TrimEnd(),string.Concat(listPieces.Select(x => x.FieldValue)).TrimEnd());
						int page=GetPage(Find(sheet,"Alex Sample, DDS").YPos+19);
						Assert.AreEqual(page,GetPage(Find(sheet,"Sincerely,").YPos),lines+" "+isPaper);
						Assert.AreEqual(page,GetPage(listPieces.Last().YPos+15),lines+" "+isPaper);
						Assert.IsFalse(string.IsNullOrWhiteSpace(listPieces.Last().FieldValue));
						if(listPieces.Count>1 && listPieces.Last().Height<25) {
							string last=listPieces.Last().FieldValue.Trim();
							Assert.IsTrue(last.Length>0 && last.Length<110 && paragraph.EndsWith(last,StringComparison.Ordinal) && !paragraph.EndsWith("x"+last,StringComparison.Ordinal),last);
							countMoved++;
						}
					}
				}
			}
			Assert.IsTrue(countMoved>=4,countMoved.ToString());
		}

		///<summary>What a practice's own letter has at its foot, in the margin, makes no second paper, and neither does a closing that the layout itself has there.</summary>
		[TestMethod]
		public void AFoot_InTheMargin_MakesNoSecondPaper() {
			foreach(bool isPaper in new[] { true,false }) {
				string text=Lines(11);
				Sheet sheet=SheetTextFit.LayOutCopy(NewLetter(text,yPosFoot:1050),isPdf:!isPaper);
				Assert.AreEqual(1,CountPages(sheet));
				Assert.AreEqual(1050,Find(sheet,"The foot").YPos);
				text=Lines(13);
				sheet=SheetTextFit.LayOutCopy(NewLetter(text,yPosFoot:1050),isPdf:!isPaper);
				Assert.IsTrue(Find(sheet,"The foot").YPos>1050,"Else this shows nothing.");
				Assert.AreEqual(1,CountPages(sheet));
				sheet=NewLetter("One line");
				Find(sheet,"Alex Sample, DDS").YPos=1070;
				Assert.AreEqual(1,CountPages(SheetTextFit.LayOutCopy(sheet,isPdf:!isPaper)));
			}
		}

		///<summary>An empty field below the name is not seen: it moves nothing, and makes no paper.</summary>
		[TestMethod]
		public void AnEmptyField_BelowTheName_DoesNotCount() {
			foreach((int lines,int pages) in new[] { (28,1),(36,2),(85,2) }) {
				foreach(bool isPaper in new[] { true,false }) {
					Sheet sheet=NewLetter(Lines(lines));
					SheetField fieldEmpty=Samples.TextField("",xPos:100,yPos:705,width:650,height:300);
					sheet.SheetFields.Add(fieldEmpty);
					sheet=SheetTextFit.LayOutCopy(sheet,isPdf:!isPaper);
					Assert.AreEqual(pages,CountPages(sheet),lines+" "+isPaper);
				}
			}
		}

		///<summary>Only letters: any other sheet that ends above the paper's edge has one page, as before.</summary>
		[TestMethod]
		public void OtherSheets_HaveTheirPagesAsBefore() {
			foreach(SheetTypeEnum sheetType in new[] { SheetTypeEnum.Consent,SheetTypeEnum.PatientForm,SheetTypeEnum.ReferralSlip }) {
				Sheet sheet=SheetTextFit.LayOutCopy(NewLetter(Lines(34),sheetType),isPdf:false);
				Assert.IsTrue(Find(sheet,"Alex Sample, DDS").YPos>1040,"Else this shows nothing.");
				Assert.AreEqual(1,CountPages(sheet),sheetType.ToString());
			}
		}

		///<summary>As the program prints: SheetPrintingJob's own layout and page event. Each paper has something above the bottom margin, and nothing in it.</summary>
		[TestMethod]
		public void ThePrinter_GetsTheSamePages() {
			const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
			Type typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true)!;
			foreach((int lines,int papers) in new[] { (30,1),(34,2),(93,3) }) {
				Sheet sheetPrinted=NewLetter(Lines(lines));
				object job=Activator.CreateInstance(typeJob,nonPublic:true)!;
				typeJob.GetField("_isPrinting",FLAGS)!.SetValue(job,true);//as TryPrint
				typeJob.GetMethod("LayOut",FLAGS)!.Invoke(job,new object[] { sheetPrinted,1 });
				Assert.IsFalse(sheetPrinted.IsBottomMarginKept,"It may be changed and printed again.");
				bool hasMorePages=true;
				int count=0;
				while(hasMorePages && count<9) {
					count++;
					using Bitmap bitmap=new Bitmap(850,1100);
					bitmap.SetResolution(100,100);
					using Graphics g=Graphics.FromImage(bitmap);
					g.Clear(Color.White);
					Rectangle rectangle=new Rectangle(0,0,850,1100);
					PrintPageEventArgs e=new PrintPageEventArgs(g,rectangle,rectangle,new PageSettings());
					typeJob.GetMethod("pd_PrintPage",FLAGS)!.Invoke(job,new object?[] { null,e });
					hasMorePages=e.HasMorePages;
					bool HasInk(int top,int bottom) => Enumerable.Range(top,bottom-top).Any(y => Enumerable.Range(95,400).Any(x => bitmap.GetPixel(x,y).GetBrightness()<0.5f));
					Assert.IsTrue(HasInk(0,1045),lines+" lines, paper "+count);
					Assert.IsFalse(HasInk(1045,1100),lines+" lines, paper "+count+": the bottom margin is empty");
				}
				Assert.AreEqual(papers,count,lines+" lines");
			}
		}

		///<summary>A letter is printed, its text is made shorter in the window, and it is printed again: nothing of the first print stays.</summary>
		[TestMethod]
		public void ALetter_ThatWasMadeIntoAPdf_HasTheEdgeOfThePaperAgain() {
			Sheet sheet=NewLetter(Lines(40));
			Assert.AreEqual(2,new SheetDrawingJob().CreatePdf(sheet).PageCount);
			Assert.IsFalse(sheet.IsBottomMarginKept);
		}
	}
}
