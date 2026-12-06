// FB-2d-1 part B (docs/specs/fb2d-windows-beside-the-program.md, section 3.1): Perio Chart full screen. The fit factors without a window:
// a room smaller than today's draws today's chart; a maximised window on a 1920 x 1080 and a 2560 x 1440 screen grows the rows about 1.5 times
// and the site columns about twice, the same at 100% and 150%; the grown chart fits its room; the typed numbers are about three quarters of
// a probing row, about 12 to 13 point instead of 7.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace FB2Tests {
	[TestClass]
	public class PerioChartFitTests {
		//The chart's sizes at factor 1 and 100% (ContrPerio.ComputeSizes): label column 72, one tooth 33 (three sites of 11), probing rows 15,
		//short rows 12, tooth rows 16, each with a 1-pixel line.
		private const int WidthLeft=72;
		private const int WidthTooth=33;
		private const int HeightProb=15;
		private const int HeightShort=12;
		private const int HeightTooth=16;
		//24 probing rows, 20 short rows (the 24.4 auto Att Ging rows included), 2 tooth rows, and the double line between the arches.
		private const int RowsProb=24;
		private const int RowsShort=20;
		private const int RowsTooth=2;

		private static int HeightDrawn(int heightProb,int heightShort,int heightTooth) {
			return RowsProb*(heightProb+1)+RowsShort*(heightShort+1)+RowsTooth*(heightTooth+1)+1;
		}

		private static int Scale(int value,float scale) {
			return (int)System.Math.Round(value*scale);
		}

		///<summary>The room the chart gets in a window of clientWidth by clientHeight at a scale: the window less the exam panel on the left
		///(393), the panel on the right (238) and the margins, as FormPerio's anchors give it.</summary>
		private static (int width,int height) ChartRoom(int clientWidth,int clientHeight,float scale) {
			return (clientWidth-Scale(393+238,scale),clientHeight-Scale(8+54,scale));
		}

		private static PerioChartFit Fit(int clientWidth,int clientHeight,float scale) {
			(int width,int height)=ChartRoom(clientWidth,clientHeight,scale);
			return PerioChartFit.Compute(width,height,Scale(WidthLeft,scale),Scale(WidthTooth,scale),
				HeightDrawn(Scale(HeightProb,scale),Scale(HeightShort,scale),Scale(HeightTooth,scale))+1);
		}

		[TestMethod]
		public void Compute_RoomOfToday_FactorsOne() {
			//Today's 608 x 685 chart: a few pixels more than it draws, too few to grow it.
			PerioChartFit fit=PerioChartFit.Compute(608,685,WidthLeft,WidthTooth,HeightDrawn(HeightProb,HeightShort,HeightTooth)+1);
			Assert.IsFalse(fit.IsGrown,"The chart in today's room is drawn as today.");
			Assert.AreEqual(1f,fit.HeightFactor);
			Assert.AreEqual(1f,fit.WidthFactor);
		}

		[TestMethod]
		public void Compute_RoomSmallerThanToday_NeverSmaller() {
			PerioChartFit fit=PerioChartFit.Compute(300,200,WidthLeft,WidthTooth,HeightDrawn(HeightProb,HeightShort,HeightTooth)+1);
			Assert.AreEqual(PerioChartFit.None,fit);
		}

		[TestMethod]
		public void Compute_NoSizes_FactorsOne() {
			Assert.AreEqual(PerioChartFit.None,PerioChartFit.Compute(0,0,WidthLeft,WidthTooth,700));
			Assert.AreEqual(PerioChartFit.None,PerioChartFit.Compute(1200,900,0,WidthTooth,700));
		}

		[TestMethod]
		public void Compute_Maximised1920x1080_RowsAboutOneAndAHalf_SquaresAboutTwice() {
			//A maximised window on a 1920 x 1080 screen with the taskbar: a client of about 1920 x 1009.
			PerioChartFit fit=Fit(1920,1009,1f);
			Assert.IsTrue(fit.HeightFactor>1.3f && fit.HeightFactor<1.6f,"Height factor "+fit.HeightFactor);
			Assert.IsTrue(fit.WidthFactor>1.8f && fit.WidthFactor<2.6f,"Width factor "+fit.WidthFactor);
			int site=PerioChartFit.GrowToothWidth(WidthTooth,fit.WidthFactor)/3;
			Assert.IsTrue(site>=2*11,"Each square is about twice as wide as today's 11 pixels: "+site);
		}

		[TestMethod]
		public void Compute_SameRoomAt150Percent_SameFactors() {
			PerioChartFit fit100=Fit(1920,1009,1f);
			PerioChartFit fit150=Fit(2880,1514,1.5f);
			//The 1-pixel lines do not scale and the row heights round to whole pixels, so the factors differ by a few percent.
			Assert.AreEqual(fit100.HeightFactor,fit150.HeightFactor,0.08f);
			Assert.AreEqual(fit100.WidthFactor,fit150.WidthFactor,0.08f);
		}

		[TestMethod]
		public void Compute_LargerScreen_LargerChart() {
			PerioChartFit fit1080=Fit(1920,1009,1f);
			PerioChartFit fit1440=Fit(2560,1369,1f);
			Assert.IsTrue(fit1440.HeightFactor>fit1080.HeightFactor);
			Assert.IsTrue(fit1440.WidthFactor>fit1080.WidthFactor);
		}

		[TestMethod]
		public void Grown_ChartFitsItsRoom() {
			foreach((int width,int height,float scale) in new[] { (1920,1009,1f),(2560,1369,1f),(2880,1514,1.5f),(1366,728,1f),(1280,800,1.25f) }) {
				(int roomWidth,int roomHeight)=ChartRoom(width,height,scale);
				PerioChartFit fit=Fit(width,height,scale);
				if(!fit.IsGrown) {
					continue;//a room smaller than today's: the window scrolls nothing and keeps today's chart, as before
				}
				int heightGrown=HeightDrawn(PerioChartFit.GrowLength(Scale(HeightProb,scale),fit.HeightFactor),
					PerioChartFit.GrowLength(Scale(HeightShort,scale),fit.HeightFactor),PerioChartFit.GrowLength(Scale(HeightTooth,scale),fit.HeightFactor));
				int widthGrown=1+PerioChartFit.GrowLength(Scale(WidthLeft,scale),fit.HeightFactor)+1
					+PerioChartFit.TeethAcross*PerioChartFit.GrowToothWidth(Scale(WidthTooth,scale),fit.WidthFactor)+1;
				//A direction that did not grow keeps today's size (a short screen: the window is no shorter than today's).
				Assert.IsTrue(fit.HeightFactor==1f || heightGrown<=roomHeight,$"{width} x {height} at {scale}: height {heightGrown} in {roomHeight}");
				Assert.IsTrue(fit.WidthFactor==1f || widthGrown<=roomWidth,$"{width} x {height} at {scale}: width {widthGrown} in {roomWidth}");
			}
		}

		[TestMethod]
		public void GrowToothWidth_MultipleOfThree_NeverSmaller() {
			for(float factor=0.5f;factor<3.2f;factor+=0.07f) {
				int width=PerioChartFit.GrowToothWidth(WidthTooth,factor);
				Assert.AreEqual(0,width%3,"Three sites of the same width at factor "+factor);
				Assert.IsTrue(width>=WidthTooth);
			}
			Assert.AreEqual(66,PerioChartFit.GrowToothWidth(33,2f));
		}

		[TestMethod]
		public void GrowLength_NeverSmaller() {
			Assert.AreEqual(15,PerioChartFit.GrowLength(15,1f));
			Assert.AreEqual(15,PerioChartFit.GrowLength(15,0.5f));
			Assert.AreEqual(22,PerioChartFit.GrowLength(15,1.5f));
		}

		[TestMethod]
		public void NumberPixels_ThreeQuartersOfTheRow_AboutTwelveToThirteenPoint() {
			PerioChartFit fit=Fit(1920,1009,1f);
			int heightProb=PerioChartFit.GrowLength(HeightProb,fit.HeightFactor);
			float pixels=PerioChartFit.NumberPixels(heightProb);
			Assert.AreEqual(heightProb*0.75f,pixels,0.001f);
			float points=pixels*72f/96f;
			Assert.IsTrue(points>=11f && points<=14f,"The typed numbers are about 12 to 13 point instead of 7: "+points);
		}
	}
}
