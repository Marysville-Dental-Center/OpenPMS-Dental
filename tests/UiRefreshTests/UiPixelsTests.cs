// SCALED-SCREEN (docs/port-notes/SCALED-SCREEN.md): on a scaled screen a window's Graphics can have another resolution than a new Bitmap. A finished picture is put on it pixel for pixel, and text is as large as Windows draws it.
// The two resolutions are set here, so that the tests say the same on every screen. No window and no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class UiPixelsTests {
		[TestMethod]
		public void APicture_IsAsLargeAsItsPixels_WhateverItsResolution() {
			foreach(float dpiPicture in new[] { 96f,120f,144f }) {
				Assert.AreEqual(new Rectangle(7,5,100,20),GetPainted(dpiPicture,(g,bitmap) => UiPixels.Draw(g,bitmap,7,5)),dpiPicture+" dpi");
			}
			Assert.AreEqual(80,GetPainted(120,(g,bitmap) => g.DrawImageUnscaled(bitmap,7,5)).Width,"What the frames of text boxes and the scroll bars were at 125%.");
		}

		///<summary>Where a red picture of 100 x 20 was painted on a white one of 96 dpi.</summary>
		private static Rectangle GetPainted(float dpiPicture,Action<Graphics,Bitmap> actionDraw) {
			using Bitmap bitmap=new Bitmap(100,20);
			bitmap.SetResolution(dpiPicture,dpiPicture);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.Red);
			}
			using Bitmap bitmapWindow=new Bitmap(200,60);
			bitmapWindow.SetResolution(96,96);
			using(Graphics g=Graphics.FromImage(bitmapWindow)) {
				g.Clear(Color.White);
				actionDraw(g,bitmap);
			}
			List<Point> listPoints=Enumerable.Range(0,bitmapWindow.Width).SelectMany(x => Enumerable.Range(0,bitmapWindow.Height).Select(y => new Point(x,y)))
				.Where(x => bitmapWindow.GetPixel(x.X,x.Y).G<128).ToList();
			return Rectangle.FromLTRB(listPoints.Min(x => x.X),listPoints.Min(x => x.Y),listPoints.Max(x => x.X)+1,listPoints.Max(x => x.Y)+1);
		}

		[TestMethod]
		public void TheFontFactor_IsTheScreensDpiThroughThatOfTheGraphics() {
			using Bitmap bitmap=new Bitmap(10,10);
			float dpiScreen=bitmap.VerticalResolution;
			using(Graphics g=Graphics.FromImage(bitmap)) {
				Assert.AreEqual(1f,UiPixels.GetFontFactor(g),0.001f);
			}
			bitmap.SetResolution(dpiScreen/1.25f,dpiScreen/1.25f);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				Assert.AreEqual(1.25f,UiPixels.GetFontFactor(g),0.01f);
			}
		}

		[TestMethod]
		public void ARadioButtonsText_IsAsLargeAsWithTheScreensDpi() {
			using RadioButton radioButton=new RadioButton { Text="Existing, other provider",Size=new Size(300,30),Font=new Font("Segoe UI",9f) };
			int GetRight(float dpi,float fontFactor) {
				using Bitmap bitmap=new Bitmap(300,30);
				bitmap.SetResolution(dpi,dpi);
				using(Graphics g=Graphics.FromImage(bitmap)) {
					UiRadioLook.PaintRadio(g,new Rectangle(0,0,300,30),radioButton,1.25f,isHovering:false,fontFactor);
				}
				return Enumerable.Range(0,300).Last(x => Enumerable.Range(0,30).Any(y => bitmap.GetPixel(x,y).GetBrightness()<0.5f));
			}
			int right=GetRight(120,1f);
			Assert.IsTrue(Math.Abs(right-GetRight(96,1.25f))<=2,right+" and "+GetRight(96,1.25f));
			Assert.IsTrue(GetRight(96,1f)<right-15,"Too small without the factor.");
		}

		[TestMethod]
		public void APartOfAPicture_IsAsLargeAsItsPixels() {
			Assert.AreEqual(new Rectangle(7,5,60,12),GetPainted(120,(g,bitmap) => UiPixels.Draw(g,bitmap,7,5,new Rectangle(20,4,60,12))));
			Assert.AreEqual(48,GetPainted(120,(g,bitmap) => g.DrawImage(bitmap,7,5,new Rectangle(20,4,60,12),GraphicsUnit.Pixel)).Width,"What the call without a size does.");
		}

		///<summary>A picture that is drawn at a point only is as large as the resolution written in it says. On a window it goes through UiPixels.Draw. What is left draws on paper, or on a bitmap of the same resolution
		///(docs/port-notes/SCALED-SCREEN.md, "Every place").</summary>
		[TestMethod]
		public void NoWindowIsPaintedByAPicturesOwnResolution() {
			List<string> listFound=new List<string>();
			foreach(string folder in new[] { "CodeBase","OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD","SparksToothChart" }) {
				foreach(string path in Directory.GetFiles(Path.Combine(RepoPaths.Root(),folder),"*.cs",SearchOption.AllDirectories).Where(x => !Regex.IsMatch(x,@"\\(bin|obj)\\")).OrderBy(x => x,StringComparer.Ordinal)) {
					if(Path.GetFileName(path)=="UiPixels.cs") {
						continue;
					}
					string text=string.Join("\n",File.ReadAllLines(path).Where(x => !x.TrimStart().StartsWith("//")));
					foreach(Match match in Regex.Matches(text,@"\.(DrawImageUnscaled|DrawImage)\(")) {
						List<string> listArguments=GetArguments(text,match.Index+match.Length);
						bool isAtAPoint=match.Groups[1].Value=="DrawImageUnscaled" || listArguments.Count==3 || (listArguments.Count==5 && listArguments[4].StartsWith("GraphicsUnit"))
							|| (listArguments.Count==2 && Regex.IsMatch(listArguments[1],"[Pp]oint|drawLoc"));
						if(isAtAPoint) {
							listFound.Add(Path.GetFileName(path)+": "+listArguments[0]);
						}
					}
				}
			}
			List<string> listAllowed=new List<string> { "PrintPanel.cs: backImage" }//from one bitmap of the control to a larger one
				.Concat(new[] { "FormClaimEdit.cs: bitmap","FormPerio.cs: bitmapGrid","FormPrntScrn.cs: _bitmapTemp","FormPrntScrn.cs: imageTemp" })//saved pictures and paper
				.Concat(Enumerable.Repeat("ControlApptPanel.cs: bitmapIcon",10)).Append("ControlApptPanel.cs: bitmap")//on the bitmap of an appointment, and of the bubble
				.Append("ImageHelper.cs: bitmapOriginal")
				.Concat(Enumerable.Repeat("GridOD.cs: img",2)).Concat(Enumerable.Repeat("GridOld.cs: img",2))//SheetDrawRow: paper and PDF
				.Append("ToothChartWrapper.cs: bitmap2D").Append("CtrlEFormFill.xaml.cs: bitmapImage").ToList();
			CollectionAssert.AreEquivalent(listAllowed,listFound,string.Join("\n",listFound));
		}

		private static List<string> GetArguments(string text,int index) {
			List<string> listArguments=new List<string>();
			int depth=0;
			int start=index;
			for(int i=index;i<text.Length;i++) {
				char c=text[i];
				if(c=='(' || c=='[' || c=='{') {
					depth++;
				}
				else if(depth==0 && (c==',' || c==')')) {
					listArguments.Add(text.Substring(start,i-start).Trim());
					start=i+1;
					if(c==')') {
						break;
					}
				}
				else if(c==')' || c==']' || c=='}') {
					depth--;
				}
			}
			return listArguments;
		}
	}
}
