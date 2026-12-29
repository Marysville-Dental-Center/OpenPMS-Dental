// The heights of a report's rows (OpenPmsDental/ReportingComplex/ReportMeasure.cs): the same whatever the scaling of the computer's screen, high enough for the text and no higher. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Data;
using System.Drawing;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.ReportingComplex;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ReportRowHeightTests {
		private const string TEXT_LONG="Synthetic note that is long enough to wrap in a report column of this width, twice at least";
		private const int WIDTH=150;

		private static ReportComplex MakeReport(int countRows,string note) {
			DataTable table=new DataTable();
			table.Columns.Add("Name");
			table.Columns.Add("Note");
			for(int i=0;i<countRows;i++) {
				table.Rows.Add("Sample "+(i+1),note);
			}
			ReportComplex reportComplex=new ReportComplex(false,false);
			QueryObject queryObject=reportComplex.AddQuery(table,"Synthetic");
			queryObject.AddColumn("Name",120,FieldValueType.String,new Font("Tahoma",9));
			queryObject.AddColumn("Note",WIDTH,FieldValueType.String,new Font("Tahoma",9));
			return reportComplex;
		}

		private static QueryObject GetQuery(ReportComplex reportComplex) => reportComplex.ReportObjects.Cast<ReportObject>().OfType<QueryObject>().Single();

		///<summary>In hundredths of an inch, as a screen or a printer of this resolution breaks the lines.</summary>
		private static float MeasureAt(float dpi,string text) {
			using Bitmap bitmap=new Bitmap(1,1);
			bitmap.SetResolution(dpi,dpi);
			using Graphics graphics=Graphics.FromImage(bitmap);
			using Font font=new Font("Tahoma",9);
			return graphics.MeasureString(text,font,(int)(WIDTH*dpi/100)).Height/dpi*100;
		}

		private static int GetRowHeight(string note,bool isWrapping) {
			QueryObject queryObject=GetQuery(MakeReport(1,note));
			queryObject.CalculateRowHeights(isWrapping);
			return queryObject.RowHeightValues.Single();
		}

		///<summary>A row of four lines had 96 hundredths of an inch in place of 62 on a computer with a screen at 125%, and 160 at 150%.</summary>
		[TestMethod]
		[DataRow(96f)]
		[DataRow(120f)]
		[DataRow(144f)]
		public void AWrappedRow_IsAsHighAsItsLines_WhateverTheScreen(float dpi) {
			Assert.AreEqual(MeasureAt(dpi,TEXT_LONG),GetRowHeight(TEXT_LONG,isWrapping:true),2f);
		}

		[TestMethod]
		public void ARowOfOneLine_IsNoHigherThanItsFontNeeds() {
			using Font font=new Font("Tahoma",9);
			float height=font.GetHeight(100);
			Assert.AreEqual(height,GetRowHeight("Short",isWrapping:true),1f);
			Assert.AreEqual(height,GetRowHeight(TEXT_LONG,isWrapping:false),1f);//not wrapped: one line however long
		}

		///<summary>Drawn as FormReportComplex draws a cell: nothing is missing that a cell with room to spare would show.</summary>
		[TestMethod]
		public void TheLastLineOfAWrappedCell_IsNotCut() {
			int heightRow=GetRowHeight(TEXT_LONG+" gypq",isWrapping:true);
			int Count(int height) {
				using Bitmap bitmap=new Bitmap(WIDTH*3+30,600);
				bitmap.SetResolution(300,300);
				using Graphics graphics=Graphics.FromImage(bitmap);
				graphics.Clear(Color.White);
				graphics.PageUnit=GraphicsUnit.Inch;
				graphics.PageScale=0.01f;
				using Font font=new Font("Tahoma",9);
				using StringFormat stringFormat=ReportObject.GetStringFormatAlignment(ContentAlignment.TopLeft);
				graphics.DrawString(TEXT_LONG+" gypq",font,Brushes.Black,new RectangleF(1,1,WIDTH,height-1),stringFormat);
				int count=0;
				for(int y=0;y<bitmap.Height;y++) {
					for(int x=0;x<bitmap.Width;x++) {
						count+=bitmap.GetPixel(x,y).GetBrightness()<0.5f ? 1 : 0;
					}
				}
				return count;
			}
			Assert.IsTrue(Count(heightRow)>500);
			Assert.AreEqual(Count(heightRow+40),Count(heightRow));
		}

		///<summary>This process has a screen of 96 dpi whatever the computer's, so the fault of a scaled screen shows only in the source: these methods measure with ReportMeasure alone.</summary>
		[TestMethod]
		public void Sizes_AreNeverMeasuredWithAGraphicsOfTheScreen() {
			DirectoryInfo directoryInfo=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
			while(!File.Exists(Path.Combine(directoryInfo.FullName,"CLAUDE.md"))) {
				directoryInfo=directoryInfo.Parent!;
			}
			string source=File.ReadAllText(Path.Combine(directoryInfo.FullName,"OpenPmsDental","ReportingComplex","QueryObject.cs"));
			foreach((string first,string next) in new[] { ("public void AddColumn(string dataField,int width,FieldValueType","_exportTable.Columns.Add(dataField);"),
				("public void CalculateRowHeights(bool isWrapping)","public QueryObject DeepCopyQueryObject()") })
			{
				int index=source.IndexOf(first,StringComparison.Ordinal);
				Assert.IsTrue(index>=0,first);
				string method=source.Substring(index,source.IndexOf(next,index,StringComparison.Ordinal)-index);
				StringAssert.Contains(method,"new ReportMeasure()");
				Assert.IsFalse(method.Contains("MeasureString") || method.Contains("new Bitmap("),first);
			}
		}

		///<summary>The heading of a column was measured in the screen's pixels, and taken for hundredths of an inch.</summary>
		[TestMethod]
		public void AWrappedHeading_IsAsHighAsItsLines() {
			QueryObject queryObject=GetQuery(MakeReport(1,"Short"));
			queryObject.AddColumn("Synthetic heading of three words",70,FieldValueType.String,new Font("Tahoma",9));
			using Font fontHeader=new Font("Tahoma",8,FontStyle.Bold);
			using Bitmap bitmap=new Bitmap(1,1);
			bitmap.SetResolution(300,300);
			using Graphics graphics=Graphics.FromImage(bitmap);
			float expected=graphics.MeasureString("Synthetic heading of three words",fontHeader,70*3).Height/3;
			Assert.AreEqual(expected,queryObject.ReportObjects["Synthetic heading of three wordsHeader"].Size.Height,2f);
		}
	}
}
