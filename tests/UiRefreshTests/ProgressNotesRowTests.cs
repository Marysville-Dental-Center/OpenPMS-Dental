// The rows of the Chart's Progress Notes (GridOld) on a screen at 125% and more: every line of a description and of a note under it is painted whole, the rows are found by a click and by scrolling, the
// printout is the one of a screen at 100%, and many notes take no longer. The program measures at 96 dpi whatever the screen and paints at the screen's (docs/port-notes/SCALED-SCREEN.md); the tests set both
// themselves, so they say the same on every computer. OPMS_GRIDOLD_GALLERY names a folder for pictures, OPMS_GRIDOLD_NAME is "before" or "after". No database, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	[TestClass]
	public class ProgressNotesRowTests {
		private const int WIDTH=500;
		private static readonly float[] _arrayScales={ 1f,1.25f,1.5f,1.75f };
		private static readonly string[] _arrayWords=("Exam and cleaning with fluoride varnish on all surfaces and a talk about brushing twice a day, no bleeding on probing, the patient will call for the next visit and brings "
			+"the list of medications along").Split(' ');

		#region The list
		private static object? Call(GridOld gridOld,string method,params object[] arrayParameters) {
			return typeof(GridOld).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(gridOld,arrayParameters);
		}

		private static T GetField<T>(GridOld gridOld,string name) {
			return (T)typeof(GridOld).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(gridOld)!;
		}

		///<summary>From one word to all of them, so that some just fit into a line and others need one more; every third with a note under it that has as many.</summary>
		private static GridOld NewProgressNotes(float scale,int height,int countRows) {
			GridOld gridOld=new GridOld();
			gridOld.TranslationName="";
			gridOld.Title="Progress Notes";
			gridOld.Bounds=new Rectangle(0,0,(int)(WIDTH*scale),(int)(height*scale));
			gridOld.SetScaleAndFont(scale,1f);
			gridOld.BeginUpdate();
			gridOld.NoteSpanStart=1;
			gridOld.NoteSpanStop=2;
			gridOld.Columns.Add(new GridColumn("Date",80));
			gridOld.Columns.Add(new GridColumn("Description",200));
			gridOld.Columns.Add(new GridColumn("Prov",60));
			for(int i=0;i<countRows;i++) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("01/05/2026");
				gridRow.Cells.Add(string.Join(" ",_arrayWords.Take(i%_arrayWords.Length+1)));
				gridRow.Cells.Add("DOC1");
				gridRow.Note=i%3==2 ? string.Join(" ",_arrayWords.Skip(3).Concat(_arrayWords).Take(i%_arrayWords.Length+1)) : "";
				gridRow.Cells[1].Bold=i%7==6 ? YN.Yes : YN.Unknown;//the Chart makes cells bold, never a row
				gridOld.ListGridRows.Add(gridRow);
			}
			gridOld.EndUpdate();
			Measure(gridOld);
			return gridOld;
		}

		///<summary>As the program does, whatever this process has taken for the screen.</summary>
		private static void Measure(GridOld gridOld) {
			using Bitmap bitmap=new Bitmap(10,10);
			bitmap.SetResolution(96,96);
			using Graphics g=Graphics.FromImage(bitmap);
			Call(gridOld,"ComputeRows",g);
			Call(gridOld,"LayoutScrollsAndFonts");
		}

		private static Bitmap Paint(GridOld gridOld,float scale) {
			Bitmap bitmap=new Bitmap(gridOld.Width,gridOld.Height);
			bitmap.SetResolution(96*scale,96*scale);
			using Graphics g=Graphics.FromImage(bitmap);
			using PaintEventArgs paintEventArgs=new PaintEventArgs(g,new Rectangle(Point.Empty,bitmap.Size));
			Call(gridOld,"OnPaint",paintEventArgs);
			return bitmap;
		}

		private static int GetTop(GridOld gridOld,int row) {
			return (int)Call(gridOld,"OriginY")!-gridOld.ScrollValue+gridOld.ListGridRows[row].State.YPos;
		}
		#endregion The list

		#region Every line is painted
		///<summary>"" when the painted text is the same as the text painted alone with room enough. left, top, height: where the list paints it.</summary>
		private static string GetWhatIsLost(Bitmap bitmap,string text,Font font,StringFormat stringFormat,int left,int top,int width,int height) {
			using Bitmap bitmapAlone=new Bitmap(width,height+400);
			bitmapAlone.SetResolution(bitmap.HorizontalResolution,bitmap.VerticalResolution);
			Color colorBack=bitmap.GetPixel(left+width-3,top+1);
			using(Graphics g=Graphics.FromImage(bitmapAlone)) {
				g.TextRenderingHint=TextRenderingHint.ClearTypeGridFit;
				g.Clear(colorBack);
				using SolidBrush brush=new SolidBrush(Color.Black);
				g.DrawString(text,font,brush,new Rectangle(0,0,width,height+400),stringFormat);
			}
			int bottomInk=-1,countInk=0,countPainted=0;
			for(int y=0;y<bitmapAlone.Height;y++) {
				for(int x=2;x<width-2;x++) {
					if(bitmapAlone.GetPixel(x,y).GetBrightness()>0.5f) {
						continue;
					}
					countInk++;
					bottomInk=y;
					if(y<height && bitmap.GetPixel(left+x,top+y).GetBrightness()<=0.5f) {
						countPainted++;
					}
				}
			}
			Assert.IsTrue(countInk>0,"the text alone has no ink: "+text);
			if(bottomInk<height && countPainted>=countInk*0.98) {//ClearType rounds a few pixels otherwise beside a line
				return "";
			}
			return "a text of "+text.Length+" characters ends at "+(bottomInk+1)+" pixels and has "+height+"; "+(100*countPainted/countInk)+"% of it is painted";
		}

		[TestMethod]
		public void EveryLineOfARowAndOfItsNote_IsPainted_AtEveryScale() {
			List<string> listProblems=new List<string>();
			int countControls=0;
			IconRendererTests.RunSta(() => {
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,8000,_arrayWords.Length*2);
					using Bitmap bitmap=Paint(gridOld,scale);
					using StringFormat stringFormat=(StringFormat)GetField<StringFormat>(gridOld,"_stringFormat").Clone();
					stringFormat.FormatFlags=0;
					stringFormat.Alignment=StringAlignment.Near;
					int countLinesMost=0;
					for(int i=0;i<gridOld.ListGridRows.Count;i++) {
						GridRow gridRow=gridOld.ListGridRows[i];
						int top=GetTop(gridOld,i);
						Assert.IsTrue(top+gridRow.State.HeightMain+gridRow.State.HeightNote<bitmap.Height,"the picture has every row");
						Font font=GetField<Font>(gridOld,gridRow.Cells[1].Bold==YN.Yes ? "_fontCellBold" : "_fontCell");
						countLinesMost=Math.Max(countLinesMost,(int)(gridRow.State.HeightMain/(15*scale)));
						string lost=GetWhatIsLost(bitmap,gridRow.Cells[1].Text,font,stringFormat,gridOld.Columns[1].State.XPos,top+1,gridOld.Columns[1].State.Width,gridRow.State.HeightMain);
						if(lost!="") {
							listProblems.Add(scale+", row "+i+": "+lost);
						}
						if(gridRow.Note=="") {
							Assert.AreEqual(0,gridRow.State.HeightNote);
							continue;
						}
						lost=GetWhatIsLost(bitmap,gridRow.Note,GetField<Font>(gridOld,"_fontCell"),stringFormat,gridOld.Columns[1].State.XPos,top+gridRow.State.HeightMain+1,gridOld.Columns[2].State.Right-gridOld.Columns[1].State.XPos,
							gridRow.State.HeightNote);
						if(lost!="") {
							listProblems.Add(scale+", the note of row "+i+": "+lost);
						}
					}
					Assert.IsTrue(countLinesMost>=4,"long texts too: "+countLinesMost);
					GridRow gridRowLong=gridOld.ListGridRows[_arrayWords.Length-1];
					gridRowLong.State.HeightMain-=(int)(12*scale);
					using Bitmap bitmapCut=Paint(gridOld,scale);
					if(GetWhatIsLost(bitmapCut,gridRowLong.Cells[1].Text,GetField<Font>(gridOld,gridRowLong.Cells[1].Bold==YN.Yes ? "_fontCellBold" : "_fontCell"),stringFormat,gridOld.Columns[1].State.XPos,
						GetTop(gridOld,_arrayWords.Length-1)+1,gridOld.Columns[1].State.Width,gridRowLong.State.HeightMain)!="") {
						countControls++;
					}
				}
			});
			Assert.AreEqual("",string.Join("\n",listProblems));
			Assert.AreEqual(_arrayScales.Length,countControls,"a row that was made too low is found");
		}

		[TestMethod]
		public void ARowIsAsHighAsItsText_AtEveryScale() {
			IconRendererTests.RunSta(() => {
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,3000,_arrayWords.Length);
					using Bitmap bitmap=new Bitmap(10,10);
					bitmap.SetResolution(96*scale,96*scale);
					using Graphics g=Graphics.FromImage(bitmap);
					foreach(GridRow gridRow in gridOld.ListGridRows) {
						Font font=GetField<Font>(gridOld,gridRow.Cells[1].Bold==YN.Yes ? "_fontCellBold" : "_fontCell");
						float heightText=g.MeasureString(gridRow.Cells[1].Text,font,gridOld.Columns[1].State.Width).Height;
						Assert.AreEqual(heightText,gridRow.State.HeightMain,3*scale,"scale "+scale+", "+gridRow.Cells[1].Text.Length+" characters");
					}
				}
			});
		}
		#endregion Every line is painted

		#region The rows are found, printed and quick
		[TestMethod]
		public void AClickAndScrolling_FindTheirRow_AtEveryScale() {
			IconRendererTests.RunSta(() => {
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,300,60);
					int xDescription=gridOld.Columns[1].State.XPos+20;
					for(int i=0;i<gridOld.ListGridRows.Count;i++) {
						gridOld.ScrollToIndex(i);
						int top=GetTop(gridOld,i);
						int height=gridOld.ListGridRows[i].State.HeightMain+gridOld.ListGridRows[i].State.HeightNote;
						Assert.IsTrue(top>=(int)Call(gridOld,"OriginY")! && top+height<gridOld.Height,"scale "+scale+", row "+i+" is in sight");
						foreach(int y in new[] { top+3,top+height-2 }) {//its first line, and the last one of its note
							Assert.AreEqual(i,gridOld.PointToRow(y),"scale "+scale+", row "+i+", y "+(y-top)+" of "+height);
							Call(gridOld,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,xDescription,y,0));
							Call(gridOld,"OnMouseUp",new MouseEventArgs(MouseButtons.Left,1,xDescription,y,0));
							CollectionAssert.AreEqual(new[] { i },gridOld.SelectedIndices,"scale "+scale+", a click on row "+i);
						}
					}
					gridOld.ScrollToEnd();
					int rowLast=gridOld.ListGridRows.Count-1;
					Assert.IsTrue(GetTop(gridOld,rowLast)+gridOld.ListGridRows[rowLast].State.HeightMain+gridOld.ListGridRows[rowLast].State.HeightNote<gridOld.Height,"scale "+scale+": the end of the list is in sight");
				}
			});
		}

		private static string Print(GridOld gridOld) {
			using MemoryStream memoryStream=new MemoryStream();
			for(int page=0;page<20;page++) {
				using Bitmap bitmap=new Bitmap(850,1100);
				bitmap.SetResolution(100,100);
				int yPos;
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.Clear(Color.White);
					yPos=gridOld.PrintPage(g,page,new Rectangle(50,50,750,1000),100,true);
				}
				bitmap.Save(memoryStream,ImageFormat.Png);
				if(yPos!=-1) {
					return (page+1)+" pages, "+Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
				}
			}
			Assert.Fail("the printout does not end");
			return "";
		}

		///<summary>As the Chart prints: the list is set to 100% first and gets its scale again.</summary>
		[TestMethod]
		public void ThePrintout_IsTheSame_AtEveryScale_AndTheRowsAreAsBefore() {
			IconRendererTests.RunSta(() => {
				List<string> listPrintouts=new List<string>();
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,300,60);
					int[] arrayHeights=gridOld.ListGridRows.Select(x => x.State.HeightMain*10000+x.State.HeightNote).ToArray();
					Size size=gridOld.Size;
					gridOld.Size=new Size(WIDTH,300);
					gridOld.SetScaleAndFont(1f,1f);
					listPrintouts.Add(Print(gridOld));
					gridOld.Size=size;
					gridOld.SetScaleAndFont(scale,1f);
					Measure(gridOld);
					CollectionAssert.AreEqual(arrayHeights,gridOld.ListGridRows.Select(x => x.State.HeightMain*10000+x.State.HeightNote).ToArray(),"the rows after the printout, at "+scale);
				}
				Console.WriteLine("The printout: "+listPrintouts[0]);
				Assert.AreNotEqual('1',listPrintouts[0][0],"more than one page");
				Assert.AreEqual(1,listPrintouts.Distinct().Count(),string.Join("\n",listPrintouts));
			});
		}

		private static int[] GetHeights(GridOld gridOld) {
			return gridOld.ListGridRows.Select(x => x.State.HeightMain*10000+x.State.HeightNote).ToArray();
		}

		///<summary>As the list does by itself, with the letters that it has now.</summary>
		private static void MeasureOnTheScreen(GridOld gridOld) {
			using Graphics g=gridOld.CreateGraphics();
			Call(gridOld,"ComputeRows",g);
		}

		///<summary>Another zoom, and back: the rows are at once what they are after the list is filled again. They were measured in the letters of the zoom before.</summary>
		[TestMethod]
		public void AnotherZoom_MeasuresTheRowsInItsOwnLetters() {
			IconRendererTests.RunSta(() => {
				foreach(float scale in new[] { 1f,1.5f }) {
					using GridOld gridOld=NewProgressNotes(scale,300,60);
					int[] arrayHeightsBefore=null!;
					foreach(float zoom in new[] { 1.2f,0.8f,1f,1.4f }) {
						gridOld.SetScaleAndFont(scale,zoom);
						int[] arrayHeights=GetHeights(gridOld);
						if(arrayHeightsBefore!=null) {
							CollectionAssert.AreNotEqual(arrayHeightsBefore,arrayHeights,"the zoom counts");
						}
						MeasureOnTheScreen(gridOld);
						CollectionAssert.AreEqual(GetHeights(gridOld),arrayHeights,"scale "+scale+", zoom "+zoom);
						arrayHeightsBefore=arrayHeights;
					}
				}
			});
		}

		///<summary>The first printout and one more of the same list, whose heights are those that the first one left. isAsTheChart: the size and letters of 100% before each page, and its own again
		///after it, as the Chart does; else the list sees to it itself, and has the width of 100% all along, for its last column takes what is left.</summary>
		private static string PrintTwice(GridOld gridOld,float scale,float zoom,bool isAsTheChart) {
			using MemoryStream memoryStream=new MemoryStream();
			string pages="";
			for(int i=0;i<2;i++) {
				int yPos=-1;
				for(int page=0;yPos==-1;page++) {
					Assert.IsTrue(page<20,"the printout ends");
					using Bitmap bitmap=new Bitmap(850,1100);
					bitmap.SetResolution(100,100);
					Size size=gridOld.Size;
					if(isAsTheChart) {
						gridOld.Size=new Size(WIDTH,300);
						gridOld.SetScaleAndFont(1f,1f);
					}
					using(Graphics g=Graphics.FromImage(bitmap)) {
						g.Clear(Color.White);
						yPos=gridOld.PrintPage(g,page,new Rectangle(50,50,750,1000),100,true);
					}
					if(isAsTheChart) {
						gridOld.Size=size;
						gridOld.SetScaleAndFont(scale,zoom);
					}
					bitmap.Save(memoryStream,ImageFormat.Png);
					pages+=yPos==-1 ? "+" : yPos+" ";
				}
			}
			return pages+Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(memoryStream.ToArray()));
		}

		///<summary>Every page is measured as at 100%. The pages after the first one were measured in the letters of the zoom, or on the screen in place of the paper.</summary>
		[TestMethod]
		public void ThePrintout_IsTheSame_AtEveryZoom_OnEveryPage() {
			IconRendererTests.RunSta(() => {
				List<string> listPrintouts=new List<string>();
				foreach((float scale,float zoom) in new[] { (1f,1f),(1f,1.2f),(1f,0.8f),(1.5f,1f),(1.5f,1.2f) }) {
					foreach(bool isAsTheChart in new[] { false,true }) {
						using GridOld gridOld=NewProgressNotes(scale,300,60);
						gridOld.Size=isAsTheChart ? new Size((int)(WIDTH*scale*zoom),(int)(300*scale*zoom)) : new Size(WIDTH,300);
						gridOld.SetScaleAndFont(scale,zoom);
						Call(gridOld,"ComputeColumns");
						MeasureOnTheScreen(gridOld);
						int[] arrayHeights=GetHeights(gridOld);
						listPrintouts.Add(PrintTwice(gridOld,scale,zoom,isAsTheChart));
						CollectionAssert.AreEqual(arrayHeights,GetHeights(gridOld),"the rows on the screen after the printout, scale "+scale+", zoom "+zoom);
					}
				}
				StringAssert.StartsWith(listPrintouts[0],"+","more than one page");
				Assert.AreEqual(1,listPrintouts.Distinct().Count(),string.Join("\n",listPrintouts));
			});
		}

		///<summary>At 100% nothing about the measuring has changed, so its time is the time from before. The time is written into the test's output.</summary>
		[TestMethod]
		public void ManyNotes_AreMeasured_AsFastAsAt100() {
			IconRendererTests.RunSta(() => {
				Dictionary<float,double> dictMilliseconds=new Dictionary<float,double>();
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,300,5000);
					double best=double.MaxValue;
					for(int i=0;i<5;i++) {
						Stopwatch stopwatch=Stopwatch.StartNew();
						Measure(gridOld);
						best=Math.Min(best,stopwatch.Elapsed.TotalMilliseconds);
					}
					dictMilliseconds[scale]=best;
				}
				string times=string.Join(", ",dictMilliseconds.Select(x => Math.Round(x.Key*100)+"%: "+Math.Round(x.Value)+" ms"));
				Console.WriteLine("5000 notes: "+times);
				Assert.IsTrue(dictMilliseconds.Values.Max()<dictMilliseconds[1f]*2+50,times);
			});
		}
		#endregion The rows are found, printed and quick

		[TestMethod]
		public void Pictures() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_GRIDOLD_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_GRIDOLD_GALLERY names the folder.");
			}
			Directory.CreateDirectory(folder!);
			IconRendererTests.RunSta(() => {
				foreach(float scale in _arrayScales) {
					using GridOld gridOld=NewProgressNotes(scale,700,20);
					using Bitmap bitmap=Paint(gridOld,scale);
					bitmap.Save(Path.Combine(folder!,"progress-notes-"+(Environment.GetEnvironmentVariable("OPMS_GRIDOLD_NAME")??"after")+"-"+Math.Round(scale*100)+".png"),ImageFormat.Png);
				}
			});
		}
	}
}
