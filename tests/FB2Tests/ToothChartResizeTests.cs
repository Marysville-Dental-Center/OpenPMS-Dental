// FB-3b (docs/specs/fb3-revisions.md, section 3): the tooth chart's size from its grip, without a window or a database. The rectangles are the
// standard Chart layout's at 100% (tooth chart 0,1 410x307; treatment entry 412,1 674 wide; Progress Notes 412,263 674 wide, fixed to the
// bottom; the date slider and the treatment notes under the tooth chart; Patient Info fixed to the bottom) in modules of several widths.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;

namespace FB2Tests {
	[TestClass]
	public class ToothChartResizeTests {
		private static readonly Rectangle _rectangleChart=new Rectangle(0,1,410,307);
		private static readonly ToothChartPart _partTabs=new ToothChartPart { Bounds=new Rectangle(412,1,674,259) };
		private static readonly ToothChartPart _partNotes=new ToothChartPart { Bounds=new Rectangle(412,263,674,636),IsAnchoredBottom=true,HeightMinimum=100 };
		private static readonly ToothChartPart _partSlider=new ToothChartPart { Bounds=new Rectangle(0,310,410,27) };
		private static readonly ToothChartPart _partTreatmentNotes=new ToothChartPart { Bounds=new Rectangle(0,339,410,69) };
		private static readonly ToothChartPart _partPatientInfo=new ToothChartPart { Bounds=new Rectangle(0,410,410,489),IsAnchoredBottom=true,HeightMinimum=100 };

		private static List<ToothChartPart> GetParts() {
			return new List<ToothChartPart> { _partTabs,_partNotes,_partSlider,_partTreatmentNotes,_partPatientInfo };
		}

		[TestMethod]
		public void Place_RightOfTheChart_UnderItInItsColumn_OrElsewhere() {
			Assert.AreEqual(EnumToothChartPartPlace.Right,ToothChartResize.GetPlace(_rectangleChart,_partTabs.Bounds));
			Assert.AreEqual(EnumToothChartPartPlace.Right,ToothChartResize.GetPlace(_rectangleChart,_partNotes.Bounds));
			Assert.AreEqual(EnumToothChartPartPlace.Below,ToothChartResize.GetPlace(_rectangleChart,_partSlider.Bounds));
			Assert.AreEqual(EnumToothChartPartPlace.Below,ToothChartResize.GetPlace(_rectangleChart,_partPatientInfo.Bounds));
			Assert.AreEqual(EnumToothChartPartPlace.Other,ToothChartResize.GetPlace(_rectangleChart,new Rectangle(0,0,1500,1)),"above the chart");
		}

		[TestMethod]
		public void Larger_MovesTheRightPartsRight_AndThePartsUnderItDown_AsWideAsIt() {
			Size sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.2);
			Assert.AreEqual(new Size(492,368),sizeChart,"the proportions kept");
			Assert.AreEqual(new Rectangle(494,1,674,259),ToothChartResize.GetPartBounds(_rectangleChart,_partTabs,sizeChart,1700));
			Assert.AreEqual(new Rectangle(494,263,674,636),ToothChartResize.GetPartBounds(_rectangleChart,_partNotes,sizeChart,1700),"moved right, unchanged inside");
			Assert.AreEqual(new Rectangle(0,371,492,27),ToothChartResize.GetPartBounds(_rectangleChart,_partSlider,sizeChart,1700));
			Assert.AreEqual(new Rectangle(0,400,492,69),ToothChartResize.GetPartBounds(_rectangleChart,_partTreatmentNotes,sizeChart,1700));
			Assert.AreEqual(new Rectangle(0,471,492,428),ToothChartResize.GetPartBounds(_rectangleChart,_partPatientInfo,sizeChart,1700),"keeps its bottom");
		}

		[TestMethod]
		public void TodaysSize_MovesNothing() {
			foreach(ToothChartPart part in GetParts()) {
				Assert.AreEqual(part.Bounds,ToothChartResize.GetPartBounds(_rectangleChart,part,_rectangleChart.Size,1700));
			}
		}

		[TestMethod]
		public void Maximum_TheRightPartsReachTheModulesRightEdge_OrTheBottomPartKeeps100() {
			//A module 1700 wide: the right parts' room is 1700-1086=614 px, so 1+614/410; Patient Info's room is 489-100=389, so 1+389/307.
			double ratioMax=ToothChartResize.GetRatioMaximum(_rectangleChart,GetParts(),new Size(1700,900));
			Assert.AreEqual(1+389/307.0,ratioMax,1e-9,"Patient Info's least height is reached first");
			ratioMax=ToothChartResize.GetRatioMaximum(_rectangleChart,GetParts(),new Size(1200,900));
			Assert.AreEqual(1+114/410.0,ratioMax,1e-9,"the module's right edge is reached first");
			Assert.AreEqual(1,ToothChartResize.GetRatioMaximum(_rectangleChart,GetParts(),new Size(1000,900)),"no room: today's size");
		}

		[TestMethod]
		public void StripAlongTheFoot_FixedToTheBottomOnly_StaysAndDoesNotLimitTheChart() {
			//The image tabs: under the chart and wider than it, 20 px high, fixed to the bottom only (less than the least height of 100).
			ToothChartPart partImageTabs=new ToothChartPart { Bounds=new Rectangle(0,880,1086,20),IsAnchoredBottom=true,IsAnchoredTop=false,HeightMinimum=100 };
			Assert.AreEqual(EnumToothChartPartPlace.Below,ToothChartResize.GetPlace(_rectangleChart,partImageTabs.Bounds),"under it by its bounds");
			Assert.AreEqual(EnumToothChartPartPlace.Other,ToothChartResize.GetPlace(_rectangleChart,partImageTabs),"but it stays");
			List<ToothChartPart> listParts=GetParts();
			listParts.Add(partImageTabs);
			Assert.AreEqual(1+389/307.0,ToothChartResize.GetRatioMaximum(_rectangleChart,listParts,new Size(1700,900)),1e-9,"the maximum as without it");
			Size sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.2);
			Assert.AreEqual(partImageTabs.Bounds,ToothChartResize.GetPartBounds(_rectangleChart,partImageTabs,sizeChart,1700));
		}

		[TestMethod]
		public void Clamp_NeverSmallerThanToday_NorLargerThanTheRoom() {
			Assert.AreEqual(1,ToothChartResize.Clamp(0.5,2));
			Assert.AreEqual(2,ToothChartResize.Clamp(2.5,2));
			Assert.AreEqual(1.5,ToothChartResize.Clamp(1.5,2));
			Assert.AreEqual(1,ToothChartResize.Clamp(double.NaN,2));
		}

		[TestMethod]
		public void Corner_FollowsThePointer_TheLargerDirection() {
			Assert.AreEqual(1.5,ToothChartResize.GetRatioForCorner(_rectangleChart,new Point(615,200)),1e-9);
			Assert.AreEqual((614-1)/307.0,ToothChartResize.GetRatioForCorner(_rectangleChart,new Point(100,614)),1e-9);
		}

		[TestMethod]
		public void File_OneLinePerUser_BadLinesSkipped_TodaysSizeNotKept() {
			List<string> listProblems=new List<string>();
			Dictionary<long,double> dictRatios=ToothChartResize.Parse("3,1.25\r\nx,2\r\n4,0.5\r\n\r\n5,1.5\n6,9",listProblems);
			Assert.AreEqual(2,dictRatios.Count);
			Assert.AreEqual(1.25,ToothChartResize.Get(dictRatios,3));
			Assert.AreEqual(1.5,ToothChartResize.Get(dictRatios,5));
			Assert.AreEqual(1,ToothChartResize.Get(dictRatios,7),"none kept: today's size");
			CollectionAssert.AreEqual(new[] { "line 2 is not a tooth chart size","line 3 is not a tooth chart size","line 6 is not a tooth chart size" },listProblems);
			dictRatios=ToothChartResize.Put(dictRatios,3,1);
			dictRatios=ToothChartResize.Put(dictRatios,8,1.3333333);
			Assert.AreEqual("5,1.5\r\n8,1.3333\r\n",ToothChartResize.Format(dictRatios));
		}

		///<summary>FB-4b (docs/specs/fb4-revisions.md, section 3): treatment entry and Progress Notes with a least width (524) keep their right edge and
		///get narrower as the chart grows, then move right; the chart can grow by their spare width too.</summary>
		[TestMethod]
		public void LeastWidth_TheRightPartsGetNarrowerFirst_ThenMoveRight() {
			ToothChartPart partTabs=new ToothChartPart { Bounds=_partTabs.Bounds,WidthMinimum=524 };
			ToothChartPart partNotes=new ToothChartPart { Bounds=_partNotes.Bounds,IsAnchoredBottom=true,HeightMinimum=100,WidthMinimum=524 };
			Size sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.2);//82 px wider
			Assert.AreEqual(new Rectangle(494,1,592,259),ToothChartResize.GetPartBounds(_rectangleChart,partTabs,sizeChart,1086),"no room at the module's edge: its right edge kept");
			Assert.AreEqual(new Rectangle(494,263,592,636),ToothChartResize.GetPartBounds(_rectangleChart,partNotes,sizeChart,1086));
			sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.5);//205 px wider: 150 narrower, then 55 moved
			Assert.AreEqual(new Rectangle(617,1,524,259),ToothChartResize.GetPartBounds(_rectangleChart,partTabs,sizeChart,1086),"never under its least width");
			Assert.AreEqual(150,ToothChartResize.GetWidthGivable(partNotes));
			Assert.AreEqual(0,ToothChartResize.GetWidthGivable(_partNotes),"no least width: keeps its width");
			Assert.AreEqual(0,ToothChartResize.GetWidthGivable(new ToothChartPart { Bounds=new Rectangle(0,0,300,10),WidthMinimum=400 }),"never wider");
		}

		///<summary>FB-4e (docs/specs/fb4-revisions.md, section 8): with room at the module's right edge, the parts on the right move into it at their
		///width first (Progress Notes keeps its columns), and get narrower only for the rest.</summary>
		[TestMethod]
		public void LeastWidth_TheRoomAtTheRightEdgeFirst_ThenNarrower() {
			ToothChartPart partNotes=new ToothChartPart { Bounds=_partNotes.Bounds,IsAnchoredBottom=true,HeightMinimum=100,WidthMinimum=524 };
			Size sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.2);//82 px wider; a module 1200 wide has 114 px of room
			Assert.AreEqual(new Rectangle(494,263,674,636),ToothChartResize.GetPartBounds(_rectangleChart,partNotes,sizeChart,1200),"moved, its width kept");
			sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,1.5);//205 px wider: 114 moved into the room, then 91 narrower
			Assert.AreEqual(new Rectangle(617,263,583,636),ToothChartResize.GetPartBounds(_rectangleChart,partNotes,sizeChart,1200),"its right edge at the module's");
			sizeChart=ToothChartResize.GetChartSize(_rectangleChart.Size,2);//410 px wider in a module 1900 wide: room for all of it
			Assert.AreEqual(new Rectangle(822,263,674,636),ToothChartResize.GetPartBounds(_rectangleChart,partNotes,sizeChart,1900));
		}

		///<summary>FB-4e: Patient Info as the sheet layout leaves it in the program (fixed to the top, 23 px short of the module's foot) is the lowest
		///part under the chart, so it gives up height; it was held, and the chart could grow by 7% only.</summary>
		[TestMethod]
		public void LowestPartUnderTheChart_GivesUpHeight() {
			ToothChartPart partPatientInfo=new ToothChartPart { Bounds=new Rectangle(0,410,410,466),HeightMinimum=100 };
			List<ToothChartPart> listParts=new List<ToothChartPart> { _partTabs,_partNotes,_partSlider,_partTreatmentNotes,partPatientInfo };
			Assert.AreEqual(1+(900-876)/307.0,ToothChartResize.GetRatioMaximum(_rectangleChart,listParts,new Size(1700,900)),1e-9,"held: as in 0.5");
			ToothChartResize.SetLowestBelowGivesHeight(_rectangleChart,listParts);
			Assert.IsTrue(partPatientInfo.IsAnchoredBottom);
			Assert.IsFalse(_partTreatmentNotes.IsAnchoredBottom,"the parts above it keep their height");
			Assert.AreEqual(1+366/307.0,ToothChartResize.GetRatioMaximum(_rectangleChart,listParts,new Size(1700,900)),1e-9,"down to its least height");
		}

		[TestMethod]
		public void LeastWidth_TheMaximumCountsTheSpareWidth() {
			List<ToothChartPart> listParts=new List<ToothChartPart> {
				new ToothChartPart { Bounds=_partTabs.Bounds,WidthMinimum=524 },
				new ToothChartPart { Bounds=_partNotes.Bounds,IsAnchoredBottom=true,HeightMinimum=100,WidthMinimum=524 },
				_partSlider,_partTreatmentNotes,_partPatientInfo,
			};
			//A module 1200 wide: 114 px of room at the right edge and 150 px of spare width, so 1+264/410 (it was 1+114/410).
			Assert.AreEqual(1+264/410.0,ToothChartResize.GetRatioMaximum(_rectangleChart,listParts,new Size(1200,900)),1e-9);
			//No room at the right edge: the spare width alone (it was today's size).
			Assert.AreEqual(1+150/410.0,ToothChartResize.GetRatioMaximum(_rectangleChart,listParts,new Size(1086,900)),1e-9);
		}
	}
}
