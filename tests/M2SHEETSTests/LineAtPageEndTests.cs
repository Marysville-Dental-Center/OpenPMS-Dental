// A line that stands exactly at a page's end is on that page, and on no other: on paper (the program's own page event) and in a PDF. Synthetic data only; no database.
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
using PdfSharp.Pdf;

namespace M2SHEETSTests {
	[TestClass]
	public class LineAtPageEndTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		[TestInitialize]
		public void TestInitialize() {
			Samples.UseUsEnglish();
			Samples.RequireFonts("Arial");
		}

		///<summary>Three pages (1040, 2040 and what follows), with a level line.</summary>
		private static Sheet NewSheet(int yPosLine) {
			SheetField sheetFieldLine=Samples.TextField("",xPos:100,yPos:yPosLine,width:300,height:0);
			sheetFieldLine.FieldType=SheetFieldType.Line;
			return new Sheet { SheetType=SheetTypeEnum.PatientLetter,FontName="Arial",FontSize=11f,Width=850,Height=1100,Description="Synthetic",Parameters=new List<SheetParameter>(),
				SheetFields=new List<SheetField> { sheetFieldLine,Samples.TextField("The end",yPos:2500) } };
		}

		[TestMethod]
		public void EachLine_BelongsToOnePage() {
			Margins margins=new Margins(0,0,40,60);
			foreach(int yPos in Enumerable.Range(1030,21).Concat(Enumerable.Range(2030,21))) {
				Sheet sheet=NewSheet(yPos);
				List<int> listPages=Enumerable.Range(0,3).Where(x => SheetDrawingJob.FieldOnCurPageHelper(sheet.SheetFields[0],sheet,margins,1000*x,x)).ToList();
				CollectionAssert.AreEqual(new[] { yPos<=1040 ? 0 : yPos<=2040 ? 1 : 2 },listPages,"a line at "+yPos);
			}
		}

		[TestMethod]
		public void Paper_ShowsTheLineOnce() {
			foreach((int yPos,int page,int row) in new[] { (1039,0,1039),(1040,0,1040),(1041,1,41),(2040,1,1040) }) {
				List<(int page,int row)> listRows=Print(NewSheet(yPos));
				CollectionAssert.AreEqual(new[] { (page,row) },listRows,"a line at "+yPos+": "+string.Join(" ",listRows));
			}
		}

		///<summary>The pages as SheetPrintingJob gives them to the printer. Returns where a level line is: page and row, in hundredths of an inch.</summary>
		private static List<(int page,int row)> Print(Sheet sheet) {
			Type typeJob=typeof(FormOpenDental).Assembly.GetType("OpenPmsDental.SheetPrintingJob",true)!;
			object job=Activator.CreateInstance(typeJob,nonPublic:true)!;
			typeJob.GetMethod("LayOut",FLAGS)!.Invoke(job,new object[] { sheet,1 });
			List<(int page,int row)> listRows=new List<(int page,int row)>();
			for(int page=0;page<5;page++) {
				using Bitmap bitmap=new Bitmap(850,1100);
				bitmap.SetResolution(100,100);
				Graphics g=Graphics.FromImage(bitmap);//the page event disposes it
				g.Clear(Color.White);
				PrintPageEventArgs printPageEventArgs=new PrintPageEventArgs(g,new Rectangle(0,0,850,1100),new Rectangle(0,0,850,1100),new PageSettings());
				typeJob.GetMethod("pd_PrintPage",FLAGS)!.Invoke(job,new object?[] { null,printPageEventArgs });
				for(int y=0;y<1100;y++) {
					if(Enumerable.Range(110,200).All(x => bitmap.GetPixel(x,y).R<160)) {
						listRows.Add((page,y));
					}
				}
				if(!printPageEventArgs.HasMorePages) {
					break;
				}
			}
			return listRows;
		}

		[TestMethod]
		public void Pdf_ShowsTheLineOnce() {
			foreach(int yPos in new[] { 1039,1040,1041,2040 }) {
				using PdfDocument pdfDocument=new SheetDrawingJob().CreatePdf(NewSheet(yPos));
				Assert.AreEqual(3,pdfDocument.PageCount);
				//the line goes from 100 to 400 hundredths of an inch: 72 to 288 points
				int count=pdfDocument.Pages.Cast<PdfPage>().Select(x => System.Text.Encoding.ASCII.GetString(x.Contents.CreateSingleContent().Stream.UnfilteredValue))
					.Sum(x => System.Text.RegularExpressions.Regex.Matches(x,@"\b72 [\d.]+ m\s+288 [\d.]+ l\b").Count);
				Assert.AreEqual(1,count,"a line at "+yPos);
			}
		}
	}
}
