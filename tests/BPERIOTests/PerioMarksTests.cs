// PERIO-MARKS (docs/specs/perio-marks.md): where the marks for plaque, calculus, bleeding and suppuration stand above a number of the Perio Chart, and how they are drawn. Without a database; the whole grid with
// its marks is in ContrPerioTests.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace BPERIOTests {
	[TestClass]
	public class PerioMarksTests {
		private const BleedingFlags ALL=BleedingFlags.Plaque|BleedingFlags.Calculus|BleedingFlags.Blood|BleedingFlags.Suppuration;

		[TestMethod]
		public void Boxes_OfEveryCombination_StandSideBySideInTheirRoom() {
			foreach(RectangleF rectangleFRoom in new[] { new RectangleF(101,51,11,4.5f),new RectangleF(40,20,24,9),new RectangleF(40,20,42,16) }) {
				for(int i=1;i<=(int)ALL;i++) {
					BleedingFlags bleedingFlags=(BleedingFlags)i & ALL;
					List<(BleedingFlags bleedingFlag,RectangleF rectangleF)> listBoxes=PerioMarks.GetBoxes(rectangleFRoom,bleedingFlags);
					CollectionAssert.AreEquivalent(Enum.GetValues(typeof(BleedingFlags)).Cast<BleedingFlags>().Where(x => x!=BleedingFlags.None && (bleedingFlags & x)==x).ToList(),
						listBoxes.Select(x => x.bleedingFlag).ToList(),"Each mark of the site once.");
					for(int b=0;b<listBoxes.Count;b++) {
						RectangleF rectangleF=listBoxes[b].rectangleF;
						Assert.IsTrue(rectangleF.Left>=rectangleFRoom.Left-.01f && rectangleF.Right<=rectangleFRoom.Right+.01f && rectangleF.Top>=rectangleFRoom.Top && rectangleF.Bottom<=rectangleFRoom.Bottom+.01f,
							bleedingFlags+" in "+rectangleFRoom+": "+rectangleF);
						Assert.IsTrue(b==0 || listBoxes[b-1].rectangleF.Right<=rectangleF.Left+.01f,bleedingFlags+": two marks overlap.");
					}
				}
			}
			Assert.AreEqual(0,PerioMarks.GetBoxes(new RectangleF(0,0,24,9),BleedingFlags.None).Count);
		}

		[TestMethod]
		public void Boxes_OneMarkAlone_IsTheLargest() {
			RectangleF rectangleFRoom=new RectangleF(0,0,24,9);
			Assert.AreEqual(9f,PerioMarks.GetBoxes(rectangleFRoom,BleedingFlags.Blood)[0].rectangleF.Width,"As wide as high.");
			Assert.IsTrue(PerioMarks.GetBoxes(rectangleFRoom,ALL).All(x => x.rectangleF.Width>5f),"Four share the width.");
		}

		[TestMethod]
		public void Draw_UsesThePracticesColors() {
			PerioMarkColors perioMarkColors=new PerioMarkColors(Color.FromArgb(10,120,200),Color.FromArgb(200,90,10),Color.FromArgb(150,0,150),Color.FromArgb(0,160,160));
			using Bitmap bitmap=new Bitmap(100,24);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				PerioMarks.Draw(g,new RectangleF(2,2,96,20),ALL,perioMarkColors);
			}
			foreach(BleedingFlags bleedingFlag in new[] { BleedingFlags.Plaque,BleedingFlags.Calculus,BleedingFlags.Blood,BleedingFlags.Suppuration }) {
				Assert.IsTrue(CountPixels(bitmap,perioMarkColors.Get(bleedingFlag))>30,bleedingFlag+" in the practice's own color.");
			}
		}

		[TestMethod]
		public void Draw_ARingHasItsHole_WhereTheSizeAllows() {
			foreach((float size,bool isRing) in new[] { (4f,false),(9f,true),(16f,true) }) {
				using Bitmap bitmap=new Bitmap(24,24);
				using(Graphics g=Graphics.FromImage(bitmap)) {
					g.Clear(Color.White);
					PerioMarks.DrawOne(g,new RectangleF(4,4,size,size),BleedingFlags.Suppuration,Color.Black);
				}
				int middle=(int)(4+size/2);
				Assert.AreEqual(isRing,bitmap.GetPixel(middle,middle).GetBrightness()>.3f,"At "+size+" pixels.");
			}
		}

		[TestMethod]
		public void DrawOnButton_IsTheLegend_TheMarkOnWhite() {
			foreach(Size size in new[] { new Size(12,20),new Size(18,30) }) {
				foreach(BleedingFlags bleedingFlag in new[] { BleedingFlags.Plaque,BleedingFlags.Calculus,BleedingFlags.Blood,BleedingFlags.Suppuration }) {
					using Bitmap bitmap=new Bitmap(size.Width,size.Height);
					using(Graphics g=Graphics.FromImage(bitmap)) {
						g.Clear(Color.RoyalBlue);
						PerioMarks.DrawOnButton(g,new Rectangle(Point.Empty,size),bleedingFlag,Color.RoyalBlue);
					}
					Assert.AreEqual(Color.White.ToArgb(),bitmap.GetPixel(size.Width/2,3).ToArgb(),"White above the mark.");
					Assert.AreEqual(Color.White.ToArgb(),bitmap.GetPixel(size.Width/2,size.Height-4).ToArgb(),"White below the mark.");
					Assert.AreEqual(Color.RoyalBlue.ToArgb(),bitmap.GetPixel(0,0).ToArgb(),"The button's own border stays.");
					Assert.IsTrue(CountPixels(bitmap,Color.RoyalBlue)>2*(size.Width+size.Height)-4,bleedingFlag+": the mark is in the button's color.");
				}
			}
		}

		[TestMethod]
		public void FormPerio_ShowsTheMarksOnItsColorButtonsAndPrint() {
			string code=TestDb.ReadRepoFile("OpenPmsDental","Forms","FormPerio.cs");
			foreach(string button in new[] { "(butColorPlaque,BleedingFlags.Plaque)","(butColorCalculus,BleedingFlags.Calculus)","(butColorBleed,BleedingFlags.Blood)","(butColorPus,BleedingFlags.Suppuration)" }) {
				StringAssert.Contains(code,button);
			}
			StringAssert.Contains(code,"button.Paint+=(sender,e) => PerioMarks.DrawOnButton(");
			Assert.IsFalse(code.Contains("FillEllipse("),"The print's lines name each mark by its shape, not by a round dot.");
		}

		private static int CountPixels(Bitmap bitmap,Color color) {
			int count=0;
			for(int y=0;y<bitmap.Height;y++) {
				for(int x=0;x<bitmap.Width;x++) {
					if(bitmap.GetPixel(x,y).ToArgb()==color.ToArgb()) {
						count++;
					}
				}
			}
			return count;
		}
	}
}
