// The lingual Class V band on the tooth (docs/specs/lingual-class-v.md, section 3; package LINGUAL-V; owner, 2026-12-22): every tooth gets the LV
// group, cut from its enamel on the side away from its V band, and what the band takes from L (on front teeth from M and D too) is a group of its
// own, which both surfaces paint. L5-SEEN (staff, 2026-12-31): the band is seen in the occlusal view on every tooth, upper and lower. The surface L5
// paints it and not L; a crown paints it with the enamel. Nothing is added to or lost from the model: the cut faces cover what the whole ones did.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SparksToothChart;
using SparksToothChart.Wpf3D;

namespace ToothChartImageTests {
	[TestClass]
	public class LingualClassVModelTests {
		private static readonly Color _colorPaint=Color.FromArgb(255,200,30,30);

		private static IEnumerable<string> GetToothIds() {
			for(int i=1;i<=32;i++) {
				yield return i.ToString();
			}
			for(char c='A';c<='T';c++) {
				yield return c.ToString();
			}
		}

		private static readonly ToothGroupType[] _arrayBand={ ToothGroupType.LV,ToothGroupType.LLV,ToothGroupType.MLV,ToothGroupType.DLV };

		[TestMethod]
		public void EveryTooth_HasTheBand_BehindTheModelsGroups_OnTheSideAwayFromV() {
			foreach(string toothID in GetToothIds()) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				int indexBand=toothGraphic.Groups.FindIndex(x => _arrayBand.Contains(x.GroupType));
				Assert.AreEqual(ToothGroupType.LV,toothGraphic.Groups[indexBand].GroupType,toothID);
				Assert.IsTrue(toothGraphic.Groups.Skip(indexBand).All(x => _arrayBand.Contains(x.GroupType)),toothID+": after the model's groups, so their places do not change.");
				Assert.AreEqual(toothGraphic.Groups.Count-indexBand,toothGraphic.Groups.Skip(indexBand).Select(x => x.GroupType).Distinct().Count(),toothID+": each once.");
				Assert.IsTrue(toothGraphic.Groups.All(x => x.Faces.Count>0),toothID+": no group is left empty.");
				Assert.AreEqual(ToothGraphic.IsAnterior(toothID) || toothID=="21" || toothID=="28",toothGraphic.Groups.Any(x => x.GroupType==ToothGroupType.MLV || x.GroupType==ToothGroupType.DLV),toothID);
				float[] arrayV=GetAverageNormalAcross(toothGraphic,toothGraphic.GetGroup(ToothGroupType.V));
				foreach(ToothGroup toothGroup in toothGraphic.Groups.Skip(indexBand).Where(x => x.GroupType==ToothGroupType.LV || x.GroupType==ToothGroupType.LLV)) {
					float[] arrayLingual=GetAverageNormalAcross(toothGraphic,toothGroup);
					Assert.IsTrue(arrayV[0]*arrayLingual[0]+arrayV[1]*arrayLingual[1]<-0.5f,toothID+" "+toothGroup.GroupType+": faces away from V.");
				}
			}
		}

		///<summary>L5-SEEN: staff saw nothing on the upper back teeth. Their lingual side is widest about as far above the gum line as V is high, and hid a band of that height from above.</summary>
		[TestMethod]
		public void EveryTooth_TheBandIsSeenFromAbove_UpperAndLower() {
			List<string> listSeen=new List<string>();
			List<string> listTooLittle=new List<string>();
			foreach(string toothID in GetToothIds()) {
				double seen=GetSeenMm(new ToothGraphic(toothID),_arrayBand);
				double least=toothID[0]>='A' ? 0.9 : 1.5;//primary teeth are smaller
				listSeen.Add(toothID+" "+seen.ToString("0.0",CultureInfo.InvariantCulture));
				if(seen<least) {
					listTooLittle.Add(listSeen.Last());
				}
			}
			Console.WriteLine("Seen from above, mm: "+string.Join(", ",listSeen));
			Assert.AreEqual(0,listTooLittle.Count,"Hardly seen (mm): "+string.Join(", ",listTooLittle));
		}

		///<summary>L-BAR (owner, 2026-12-31): on the lower premolars, too, L is an upright bar and L5 a band across, so nobody takes one for the other. The models draw that L as a band.</summary>
		[TestMethod]
		public void LowerPremolars_LIsAnUprightBar_AndL5ABandAcross() {
			ToothGroupType[] arrayL={ ToothGroupType.L,ToothGroupType.LLV };
			foreach(string toothID in new[] { "20","21","28","29","19","30" }) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				double widthL=GetWidthMm(toothGraphic,arrayL);
				double widthL5=GetWidthMm(toothGraphic,_arrayBand);
				Assert.IsTrue(widthL<widthL5*0.7,toothID+": L "+widthL+" mm wide, L5 "+widthL5+" mm");
				Assert.IsTrue(GetHeightMm(toothGraphic,arrayL)>GetHeightMm(toothGraphic,_arrayBand)+0.8,toothID+": L reaches up the cusp.");
			}
		}

		///<summary>Across the crown, from the mesial to the distal side.</summary>
		private static double GetWidthMm(ToothGraphic toothGraphic,ToothGroupType[] arrayGroupTypes) {
			List<float> listX=toothGraphic.Groups.Where(x => arrayGroupTypes.Contains(x.GroupType)).SelectMany(x => x.Faces).SelectMany(x => x.IndexList).Select(x => toothGraphic.VertexNormals[x].Vertex.X).ToList();
			return listX.Max()-listX.Min();
		}

		///<summary>How far up from the gum line, on a lower tooth.</summary>
		private static double GetHeightMm(ToothGraphic toothGraphic,ToothGroupType[] arrayGroupTypes) {
			return toothGraphic.Groups.Where(x => arrayGroupTypes.Contains(x.GroupType)).SelectMany(x => x.Faces).SelectMany(x => x.IndexList).Max(x => toothGraphic.VertexNormals[x].Vertex.Y);
		}

		///<summary>The cut faces cover what the faces of the model file did, group by group (a face with four corners that isn't flat is split another way once it is cut: a few thousandths).</summary>
		[TestMethod]
		public void Cutting_AddsAndLosesNothing() {
			foreach((string toothID,string file) in new[] { ("3","tooth3"),("14","tooth3"),("5","tooth5"),("8","tooth8"),("20","tooth29"),("25","tooth25"),("27","tooth27"),("J","toothA"),("M","toothR") }) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				Dictionary<string,double> dictAreas=ReadAreas(Path.Combine(TestPaths.ModelsFolder,file+".obj"));
				if(toothID=="20") {//L-BAR: L and the enamel have another border than in the model
					dictAreas["g cube1_Enamel2"]+=dictAreas["g cube1_L"];
					Assert.AreEqual(dictAreas["g cube1_Enamel2"],new[] { ToothGroupType.Enamel,ToothGroupType.LV,ToothGroupType.L,ToothGroupType.LLV }.Sum(x => GetArea(toothGraphic,x)),dictAreas["g cube1_Enamel2"]*0.005,toothID);
					continue;
				}
				foreach((ToothGroupType groupType,ToothGroupType groupTypeBand,string name) in new[] { (ToothGroupType.Enamel,ToothGroupType.LV,"g cube1_Enamel2"),(ToothGroupType.L,ToothGroupType.LLV,"g cube1_L"),
					(ToothGroupType.M,ToothGroupType.MLV,"g cube1_M"),(ToothGroupType.D,ToothGroupType.DLV,"g cube1_D"),(ToothGroupType.V,ToothGroupType.None,"g cube1_V") })
				{
					double area=GetArea(toothGraphic,groupType)+(groupTypeBand==ToothGroupType.None ? 0 : GetArea(toothGraphic,groupTypeBand));
					Assert.AreEqual(dictAreas[name],area,dictAreas[name]*0.005,toothID+" "+groupType);
				}
				int countFaces=toothGraphic.Groups.Sum(x => x.Faces.Count);
				Assert.AreEqual(countFaces,toothGraphic.Groups.SelectMany(x => x.Faces).Distinct().Count(),toothID+": a face is in one group.");
			}
		}

		[TestMethod]
		public void L5_PaintsTheBand_NotTheLingualSurface_AndLTheOtherWay() {
			ToothGraphic toothGraphic=new ToothGraphic("19");
			Color colorEnamel=toothGraphic.GetGroup(ToothGroupType.LV).PaintColor;
			toothGraphic.SetSurfaceColors("L5",_colorPaint);
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor);
			Assert.AreNotEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.L).PaintColor);
			toothGraphic=new ToothGraphic("19");
			toothGraphic.SetSurfaceColors("MOL",_colorPaint);
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.L).PaintColor);
			Assert.AreEqual(colorEnamel,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor);
			toothGraphic=new ToothGraphic("30");
			toothGraphic.SetSurfaceColors("VL5",_colorPaint);
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.V).PaintColor,"Both Class Vs.");
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor);
		}

		///<summary>Where the band lies on L, M or D, both paint it, and neither leaves a hole in the other.</summary>
		[TestMethod]
		public void WhatTheBandSharesWithASurface_IsPaintedByBoth() {
			foreach((string toothID,string surface,ToothGroupType groupType,ToothGroupType groupTypeShared) in new[] { ("3","L",ToothGroupType.L,ToothGroupType.LLV),("21","L",ToothGroupType.L,ToothGroupType.LLV),
				("8","L",ToothGroupType.L,ToothGroupType.LLV),("8","M",ToothGroupType.M,ToothGroupType.MLV),("25","D",ToothGroupType.D,ToothGroupType.DLV) })
			{
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				toothGraphic.SetSurfaceColors(surface,_colorPaint);
				Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(groupType).PaintColor,toothID+surface);
				Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(groupTypeShared).PaintColor,toothID+surface+": the whole surface.");
				Assert.AreNotEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor,toothID+surface+": no more than the surface.");
				toothGraphic=new ToothGraphic(toothID);
				toothGraphic.SetSurfaceColors("L5",_colorPaint);
				Assert.IsTrue(toothGraphic.Groups.Where(x => _arrayBand.Contains(x.GroupType)).All(x => x.PaintColor==_colorPaint),toothID+": the whole band.");
				Assert.AreNotEqual(_colorPaint,toothGraphic.GetGroup(groupType).PaintColor,toothID+surface+": only the band.");
			}
		}

		///<summary>As ToothChartWrapper.SetCrown and SetPontic paint one.</summary>
		[TestMethod]
		public void ACrown_PaintsTheWholeBand() {
			foreach(string toothID in GetToothIds()) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				toothGraphic.SetSurfaceColors("MODBLFIV",_colorPaint);
				toothGraphic.SetGroupColor(ToothGroupType.Enamel,_colorPaint);
				Assert.IsTrue(toothGraphic.Groups.Where(x => _arrayBand.Contains(x.GroupType)).All(x => x.PaintColor==_colorPaint),toothID);
			}
		}

		[TestMethod]
		public void TheEnamelColour_PaintsTheBandToo_SoACrownHasNoGap() {
			ToothGraphic toothGraphic=new ToothGraphic("3");
			toothGraphic.SetGroupColor(ToothGroupType.Enamel,_colorPaint);
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor);
			Assert.IsTrue(toothGraphic.GetGroup(ToothGroupType.LV).Visible);
		}

		private static double GetArea(ToothGraphic toothGraphic,ToothGroupType groupType) {
			ToothGroup toothGroup=toothGraphic.GetGroup(groupType);
			if(toothGroup==null) {
				return 0;
			}
			List<int> listTriangles=toothGroup.GetTriangleIndices();
			double area=0;
			for(int i=0;i+2<listTriangles.Count;i+=3) {
				Vertex3f[] arrayCorners=listTriangles.GetRange(i,3).Select(x => toothGraphic.VertexNormals[x].Vertex).ToArray();
				area+=GetArea(arrayCorners[0],arrayCorners[1],arrayCorners[2]);
			}
			return area;
		}

		private static double GetArea(Vertex3f a,Vertex3f b,Vertex3f c) {
			double x1=(double)b.X-a.X,y1=(double)b.Y-a.Y,z1=(double)b.Z-a.Z,x2=(double)c.X-a.X,y2=(double)c.Y-a.Y,z2=(double)c.Z-a.Z;
			double x=y1*z2-z1*y2,y=z1*x2-x1*z2,z=x1*y2-y1*x2;
			return Math.Sqrt(x*x+y*y+z*z)/2;
		}

		///<summary>The area of each group of a model file, by its "g" line.</summary>
		private static Dictionary<string,double> ReadAreas(string path) {
			List<Vertex3f> listVertices=new List<Vertex3f>();
			Dictionary<string,double> dictAreas=new Dictionary<string,double>();
			string group="";
			foreach(string line in File.ReadAllLines(path)) {
				string[] arrayItems=line.Split(' ');
				if(arrayItems[0]=="v") {
					listVertices.Add(new Vertex3f(float.Parse(arrayItems[1],CultureInfo.InvariantCulture),float.Parse(arrayItems[2],CultureInfo.InvariantCulture),float.Parse(arrayItems[3],CultureInfo.InvariantCulture)));
				}
				else if(arrayItems[0]=="g") {
					group=line;
					dictAreas[group]=0;
				}
				else if(arrayItems[0]=="f") {
					Vertex3f[] arrayCorners=arrayItems.Skip(1).Where(x => x!="").Select(x => listVertices[int.Parse(x.Split('/')[0],CultureInfo.InvariantCulture)-1]).ToArray();
					for(int i=1;i+1<arrayCorners.Length;i++) {
						dictAreas[group]+=GetArea(arrayCorners[0],arrayCorners[i],arrayCorners[i+1]);
					}
				}
			}
			return dictAreas;
		}

		///<summary>How high these groups together are in the occlusal view, in mm, in the middle of what is seen of it: the tooth is drawn as the chart turns it, ten points to the mm, with what lies in front hiding what lies behind.
		///</summary>
		private static double GetSeenMm(ToothGraphic toothGraphic,ToothGroupType[] arrayGroupTypes) {
			const int points=10;
			const int size=240;
			float[,] arrayDepth=new float[size,size];
			bool[,] arrayIsSeen=new bool[size,size];
			for(int i=0;i<size*size;i++) {
				arrayDepth[i%size,i/size]=float.NegativeInfinity;
			}
			ChartMatrix matrix=ToothSceneBuilder.GetOcclusalRotation(toothGraphic.ToothID);
			foreach(ToothGroup toothGroup in toothGraphic.Groups.Where(x => x.Visible && x.GroupType!=ToothGroupType.None)) {
				List<int> listTriangles=toothGroup.GetTriangleIndices();
				for(int i=0;i+2<listTriangles.Count;i+=3) {
					double[] x=new double[3];
					double[] y=new double[3];
					double[] z=new double[3];
					for(int k=0;k<3;k++) {
						Vertex3f vertex=toothGraphic.VertexNormals[listTriangles[i+k]].Vertex;
						matrix.TransformCoordinate(vertex.X,vertex.Y,vertex.Z,out float xView,out float yView,out float zView);
						x[k]=xView*points+size/2;
						y[k]=yView*points+size/2;
						z[k]=zView;
					}
					double area=(x[1]-x[0])*(y[2]-y[0])-(x[2]-x[0])*(y[1]-y[0]);
					if(area==0) {
						continue;
					}
					for(int column=Math.Max(0,(int)x.Min());column<=Math.Min(size-1,(int)x.Max());column++) {
						for(int row=Math.Max(0,(int)y.Min());row<=Math.Min(size-1,(int)y.Max());row++) {
							double part0=((x[1]-column-0.5)*(y[2]-row-0.5)-(x[2]-column-0.5)*(y[1]-row-0.5))/area;
							double part1=((x[2]-column-0.5)*(y[0]-row-0.5)-(x[0]-column-0.5)*(y[2]-row-0.5))/area;
							double depth=part0*z[0]+part1*z[1]+(1-part0-part1)*z[2];
							if(part0<0 || part1<0 || part0+part1>1 || depth<=arrayDepth[column,row]) {
								continue;
							}
							arrayDepth[column,row]=(float)depth;
							arrayIsSeen[column,row]=arrayGroupTypes.Contains(toothGroup.GroupType);
						}
					}
				}
			}
			List<int> listHeights=Enumerable.Range(0,size).Select(x => Enumerable.Range(0,size).Count(y => arrayIsSeen[x,y])).Where(x => x>0).ToList();
			//the middle half of its width
			return listHeights.Count==0 ? 0 : listHeights.Skip(listHeights.Count/4).Take(listHeights.Count-listHeights.Count/4*2).Average()/points;
		}

		///<summary>The group's average normal across the tooth (X and Z), of unit length.</summary>
		private static float[] GetAverageNormalAcross(ToothGraphic toothGraphic,ToothGroup toothGroup) {
			float x=0;
			float z=0;
			foreach(int index in toothGroup.Faces.SelectMany(f => f.IndexList)) {
				x+=toothGraphic.VertexNormals[index].Normal.X;
				z+=toothGraphic.VertexNormals[index].Normal.Z;
			}
			float length=(float)Math.Sqrt(x*x+z*z);
			return new[] { x/length,z/length };
		}
	}
}
