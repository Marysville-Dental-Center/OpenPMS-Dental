// PERIO-MARKS (docs/specs/perio-marks.md): the shapes of the four perio marks, and the two of them that the graphical chart draws.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	[TestClass]
	public class PerioMarkTests {
		private const int CELLS=40;

		[TestMethod]
		public void Shapes_StayInTheirBox() {
			foreach(BleedingFlags bleedingFlag in PerioMarkShapes.ArrayInOrder) {
				foreach(bool isSolid in new[] { false,true }) {
					foreach(PointF pointF in PerioMarkShapes.Get(bleedingFlag,isSolid).Concat(PerioMarkShapes.GetEdges(bleedingFlag,isSolid)).SelectMany(x => x)) {
						Assert.IsTrue(pointF.X>=-.001f && pointF.X<=1.001f && pointF.Y>=-.001f && pointF.Y<=1.001f,bleedingFlag+" "+pointF);
					}
				}
			}
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => PerioMarkShapes.Get(BleedingFlags.None,false));
		}

		[TestMethod]
		public void Shapes_AreToldApartWithoutTheirColor() {
			//A color-blind reader and a gray print see only which part of the box is filled.
			foreach(bool isSolid in new[] { false,true }) {
				List<bool[]> listFilled=PerioMarkShapes.ArrayInOrder.Select(x => GetFilled(x,isSolid)).ToList();
				for(int i=0;i<listFilled.Count;i++) {
					for(int j=i+1;j<listFilled.Count;j++) {
						double differing=listFilled[i].Zip(listFilled[j],(a,b) => a!=b).Count(x => x)/(double)listFilled[i].Length;
						Assert.IsTrue(differing>.1,PerioMarkShapes.ArrayInOrder[i]+" and "+PerioMarkShapes.ArrayInOrder[j]+" (solid "+isSolid+") differ only in "+differing.ToString("P0"));
					}
				}
			}
		}

		[TestMethod]
		public void GraphicalChart_TheTwoMarksOfASite_StandBesideEachOther() {
			ToothChartData tcData=CreateExam();
			for(int intTooth=1;intTooth<=32;intTooth++) {
				float width=tcData.GetPerioMarkWidth(intTooth,isBoth:true);
				Assert.IsTrue(width>=.65f,"Tooth "+intTooth+": each of two is at least about as wide as a droplet of before (0.68), and higher: "+width);
				Assert.IsTrue(tcData.GetPerioMarkWidth(intTooth,isBoth:false)>=1.2f,"Tooth "+intTooth+": one alone is about twice as wide.");
			}
			ToothScene scene=ToothSceneBuilder.Build(tcData);
			foreach(string toothNum in new[] { "3","8","24","30" }) {
				RectangleF rectangleBleeding=GetBounds(scene,"bleeding "+toothNum+" B");
				RectangleF rectangleSuppuration=GetBounds(scene,"suppuration "+toothNum+" B");
				Assert.IsTrue(rectangleBleeding.Right<=rectangleSuppuration.Left+1f,"Tooth "+toothNum+": "+rectangleBleeding+" "+rectangleSuppuration);
			}
		}

		///<summary>With hyperplasia the probing bar begins on the crown, at the marks' height: they stand beside it, one alone too, and every bar is seen whole.</summary>
		[TestMethod]
		public void GraphicalChart_WithHyperplasia_NoMarkHidesTheProbingBar() {
			foreach(BleedingFlags bleedingFlags in new[] { BleedingFlags.Blood,BleedingFlags.Suppuration,BleedingFlags.Blood|BleedingFlags.Suppuration }) {
				ToothChartData tcData=CreateExam();
				foreach(int intTooth in new[] { 3,8,24,30 }) {
					tcData.ListPerioMeasure.Find(x => x.IntTooth==intTooth).Bvalue=(int)bleedingFlags;
					tcData.ListPerioMeasure.Add(new PerioMeasure { IntTooth=intTooth,SequenceType=PerioSequenceType.Probing,ToothValue=-1,MBvalue=3,Bvalue=3,DBvalue=3,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
					tcData.ListPerioMeasure.Add(new PerioMeasure { IntTooth=intTooth,SequenceType=PerioSequenceType.GingMargin,ToothValue=-1,MBvalue=103,Bvalue=103,DBvalue=103,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
				}
				ToothScene scene=ToothSceneBuilder.Build(tcData);
				foreach(int intTooth in new[] { 3,8,24,30 }) {
					RectangleF rectangleBar=GetBounds(scene,"probing "+intTooth+" B");
					foreach(ToothSceneItem2D item in scene.Items2D.Where(x => x.Source==ToothSceneBuilder.SourcePerioMarkEdge+"bleeding "+intTooth+" B" || x.Source==ToothSceneBuilder.SourcePerioMarkEdge+"suppuration "+intTooth+" B")) {
						RectangleF rectangleMark=GetBounds(scene,item.Source);
						Assert.IsTrue(rectangleMark.Top<rectangleBar.Bottom && rectangleMark.Bottom>rectangleBar.Top,"They are at one height: else this shows nothing.");
						Assert.IsTrue(rectangleMark.Right<=rectangleBar.Left+1f || rectangleMark.Left>=rectangleBar.Right-1f,item.Source+" "+rectangleMark+" and its bar "+rectangleBar);
					}
				}
			}
		}

		///<summary>With hyperplasia the marks of two sites share the room between their bars: none hides another.</summary>
		[TestMethod]
		public void GraphicalChart_WithHyperplasia_TheMarksOfNeighboringSitesDoNotOverlap() {
			const int BOTH=(int)(BleedingFlags.Blood|BleedingFlags.Suppuration);
			ToothChartData tcData=CreateExam();
			foreach(int intTooth in new[] { 3,30 }) {
				PerioMeasure perioMeasure=tcData.ListPerioMeasure.Find(x => x.IntTooth==intTooth);
				perioMeasure.MBvalue=BOTH;
				perioMeasure.DBvalue=BOTH;
				tcData.ListPerioMeasure.Add(new PerioMeasure { IntTooth=intTooth,SequenceType=PerioSequenceType.Probing,ToothValue=-1,MBvalue=3,Bvalue=3,DBvalue=3,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
				tcData.ListPerioMeasure.Add(new PerioMeasure { IntTooth=intTooth,SequenceType=PerioSequenceType.GingMargin,ToothValue=-1,MBvalue=103,Bvalue=103,DBvalue=103,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
			}
			ToothScene scene=ToothSceneBuilder.Build(tcData);
			foreach(int intTooth in new[] { 3,30 }) {
				List<RectangleF> listMarks=new[] { "MB","B","DB" }.SelectMany(x => new[] { "bleeding "+intTooth+" "+x,"suppuration "+intTooth+" "+x }).Select(x => GetBounds(scene,x)).OrderBy(x => x.Left).ToList();
				for(int i=1;i<listMarks.Count;i++) {
					Assert.IsTrue(listMarks[i-1].Right<=listMarks[i].Left+1f,"Tooth "+intTooth+": "+listMarks[i-1]+" "+listMarks[i]);
				}
			}
		}

		[TestMethod]
		public void GraphicalChart_AMarkIsItsColorWithinADarkerEdge() {
			ToothScene scene=ToothSceneBuilder.Build(CreateExam());
			foreach((string prefix,string name) in new[] { ("","bleeding 3 B"),("","suppuration 3 B"),(ToothSceneBuilder.SourceLegend,"bleeding"),(ToothSceneBuilder.SourceLegend,"suppuration") }) {
				string source=prefix+name;
				string sourceEdge=prefix+ToothSceneBuilder.SourcePerioMarkEdge+name;
				int indexMark=scene.Items2D.ToList().FindIndex(x => x.Source==source);
				int indexEdge=scene.Items2D.ToList().FindIndex(x => x.Source==sourceEdge);
				Assert.IsTrue(indexEdge>=0 && indexMark==indexEdge+1,source+": the edge first, the color over it.");
				RectangleF rectangleEdge=GetBounds(scene,sourceEdge);
				rectangleEdge.Inflate(.1f,.1f);
				Assert.IsTrue(rectangleEdge.Contains(GetBounds(scene,source)),source);
				Assert.IsTrue(scene.Items2D[indexEdge].Color.GetBrightness()<scene.Items2D[indexMark].Color.GetBrightness(),source);
			}
		}

		private static ToothChartData CreateExam() {
			ToothChartData tcData=WpfSceneTests.CreateData(ChartScenes.SizePerio.Size);
			tcData.PerioMode=true;
			tcData.ColorBleeding=Color.Red;
			tcData.ColorSuppuration=Color.Gold;
			foreach(int intTooth in new[] { 3,8,24,30 }) {
				tcData.ListPerioMeasure.Add(new PerioMeasure { IntTooth=intTooth,SequenceType=PerioSequenceType.BleedSupPlaqCalc,ToothValue=-1,MBvalue=0,DBvalue=0,MLvalue=0,Lvalue=0,DLvalue=0,
					Bvalue=(int)(BleedingFlags.Blood|BleedingFlags.Suppuration) });
			}
			return tcData;
		}

		private static RectangleF GetBounds(ToothScene scene,string source) {
			List<PointF> listPoints=scene.Items2D.Single(x => x.Source==source).Polygons.SelectMany(x => x).ToList();
			return RectangleF.FromLTRB(listPoints.Min(x => x.X),listPoints.Min(x => x.Y),listPoints.Max(x => x.X),listPoints.Max(x => x.Y));
		}

		///<summary>Which of the box's cells the mark fills.</summary>
		private static bool[] GetFilled(BleedingFlags bleedingFlag,bool isSolid) {
			List<PointF[]> listPolygons=PerioMarkShapes.Get(bleedingFlag,isSolid);
			bool[] arrayFilled=new bool[CELLS*CELLS];
			for(int i=0;i<arrayFilled.Length;i++) {
				PointF pointF=new PointF((i%CELLS+.5f)/CELLS,(i/CELLS+.5f)/CELLS);
				arrayFilled[i]=listPolygons.Any(x => IsInside(x,pointF));
			}
			return arrayFilled;
		}

		private static bool IsInside(PointF[] arrayPolygon,PointF pointF) {
			bool isInside=false;
			for(int i=0,j=arrayPolygon.Length-1;i<arrayPolygon.Length;j=i++) {
				PointF a=arrayPolygon[i];
				PointF b=arrayPolygon[j];
				if((a.Y>pointF.Y)!=(b.Y>pointF.Y) && pointF.X<(b.X-a.X)*(pointF.Y-a.Y)/(b.Y-a.Y)+a.X) {
					isInside=!isInside;
				}
			}
			return isInside;
		}
	}
}
