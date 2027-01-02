// Tests of the tooth chart's model (package TC-0): the .obj import, the mirrored teeth, the fan triangulation, the mouse hit test, the drag fill-in
// and the perio geometry, pinned to today's values so the WPF chart can reuse them unchanged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using SparksToothChart;

namespace ToothChartImageTests {
	[TestClass]
	public class ModelTests {
		#region Recorded values
		///<summary>Today's import (ToothGraphic.ImportObj) of every tooth ID: VertexNormals, groups, faces, triangles, the group types in file order
		///and the first 16 hex digits of the SHA-256 of the model (GetModelHash). Recorded on 2026-11-08 from the build of TC-0 commit (5); recorded
		///again on 2026-12-22 for LINGUAL-V (owner, 2026-12-22: "Build it"), which carves the lingual Class V group LV after the import: one group
		///more, faces moved from the enamel (from L on teeth 21 and 28), the same VertexNormals, faces and triangles; and on 2026-12-31 for L5-SEEN
		///(staff: L5 was not seen on upper teeth), which cuts the faces at the band's edges: VertexNormals, faces and triangles more, and the groups
		///LLV, MLV and DLV. The model's own VertexNormals come first, as before (CountVertexNormalsModel).</summary>
		private static readonly string[] _arrayModels={
			"1\t608\t12\t504\t860\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t767389b9f32f02a8",
			"2\t605\t12\t499\t862\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\td4e3ecbeca6c6671",
			"3\t650\t12\t516\t900\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t6d4f97467f9d95bf",
			"4\t369\t14\t268\t524\tB,Buildup,Canals,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,LLV\tda8eea1f794c13a4",
			"5\t399\t13\t307\t548\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,LLV\t9db1517c78237483",
			"6\t316\t18\t236\t438\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\t3fffaf07b7249be4",
			"7\t284\t18\t227\t422\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\tdcdceb0977966224",
			"8\t301\t18\t214\t396\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\tb8543577f4867b98",
			"9\t301\t18\t214\t396\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\ta1ba4d5617ed5da1",
			"10\t284\t18\t227\t422\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\te80834bc4c5d2806",
			"11\t316\t18\t236\t438\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\tebe18a0b2b2e635c",
			"12\t399\t13\t307\t548\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,LLV\t0a4af79042df4cf4",
			"13\t369\t14\t268\t524\tB,Buildup,Canals,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,LLV\t9e9a1b0c18ed36f4",
			"14\t650\t12\t516\t900\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\tc0fadd4ecf373ba3",
			"15\t605\t12\t499\t862\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t7b02269c171d1500",
			"16\t608\t12\t504\t860\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\te608a9415b9be5e9",
			"17\t591\t12\t444\t776\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t85872f8ea461e5ca",
			"18\t598\t12\t449\t782\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\tcd803398c379d568",
			"19\t613\t12\t464\t794\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t684ccd937b04a9a4",
			"20\t417\t12\t290\t538\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,LV,LLV\t952ab16f9bb16e66",
			"21\t379\t15\t254\t478\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,DLV,LLV,MLV\t62ea5d30b26acd65",
			"22\t313\t17\t241\t436\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,LV,DLV,LLV,MLV\tab3854f37694e6aa",
			"23\t267\t18\t187\t346\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\t0121248e6ec47162",
			"24\t267\t18\t187\t346\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\t0121248e6ec47162",
			"25\t267\t18\t187\t346\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\tef78ec13df9584be",
			"26\t267\t18\t187\t346\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,None,LV,DLV,LLV,MLV\tef78ec13df9584be",
			"27\t313\t17\t241\t436\tBuildup,Cementum,D,DF,Enamel,EnamelF,F,I,IF,L,M,MF,V,LV,DLV,LLV,MLV\t582e350e459c4e59",
			"28\t379\t15\t254\t478\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,None,LV,DLV,LLV,MLV\t8da8e9308d4d12d0",
			"29\t417\t12\t290\t538\tB,Buildup,Cementum,D,Enamel,EnamelF,L,M,O,V,LV,LLV\tff4eaef980d30acd",
			"30\t613\t12\t464\t794\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\tf81d8ab17895bfd8",
			"31\t598\t12\t449\t782\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\tbc2ca814915634e6",
			"32\t591\t12\t444\t776\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t685e11c9f5a4651c",
			"A\t616\t12\t499\t866\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t06e3e2045d5299e7",
			"B\t575\t12\t487\t848\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\tf4178ba8185e3fff",
			"C\t315\t14\t235\t438\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t4b9d689b95b11ef1",
			"D\t291\t14\t230\t430\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t095a19ee570e8e1a",
			"E\t301\t14\t214\t396\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t9518385e6293fe72",
			"F\t301\t14\t214\t396\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\tdf6cdf4417a9592c",
			"G\t291\t14\t230\t430\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\te38bef6e38a10fdc",
			"H\t315\t14\t235\t438\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t27f286a67a96c8dc",
			"I\t575\t12\t487\t848\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\ta1e4181d5088f7cd",
			"J\t616\t12\t499\t866\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\td2cc9831badb7e52",
			"K\t592\t11\t448\t766\tB,Buildup,Cementum,D,Enamel,L,M,O,V,LV,LLV\t49c0fccc60ab0516",
			"L\t521\t12\t413\t712\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\t514101db7084fcfb",
			"M\t319\t14\t244\t442\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t64742925dd331c0d",
			"N\t270\t14\t188\t350\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\tf77d167144612be6",
			"O\t270\t14\t188\t350\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\tf77d167144612be6",
			"P\t270\t14\t188\t350\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t3b73480e14942609",
			"Q\t270\t14\t188\t350\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t3b73480e14942609",
			"R\t319\t14\t244\t442\tBuildup,Cementum,D,Enamel,F,I,L,M,V,None,LV,DLV,LLV,MLV\t92aa8c660215c9af",
			"S\t521\t12\t413\t712\tB,Buildup,Cementum,D,Enamel,L,M,O,V,None,LV,LLV\te67245d912d179f7",
			"T\t592\t11\t448\t766\tB,Buildup,Cementum,D,Enamel,L,M,O,V,LV,LLV\t0c67f3eaff4a7ce9",
			"implant\t1874\t2\t496\t960\tImplant,LV\t5f2418df673dc4dd",
		};

		///<summary>The 25 model files and the 53 tooth IDs each is loaded for (ToothGraphic.ImportObj).</summary>
		private static readonly Dictionary<string,string[]> _dictFiles=new Dictionary<string,string[]> {
			{ "tooth1",new[] { "1","16" } },{ "tooth2",new[] { "2","15" } },{ "tooth3",new[] { "3","14" } },{ "tooth4",new[] { "4","13" } },
			{ "tooth5",new[] { "5","12" } },{ "tooth6",new[] { "6","11" } },{ "tooth7",new[] { "7","10" } },{ "tooth8",new[] { "8","9" } },
			{ "tooth32",new[] { "17","32" } },{ "tooth31",new[] { "18","31" } },{ "tooth30",new[] { "19","30" } },{ "tooth29",new[] { "20","29" } },
			{ "tooth28",new[] { "21","28" } },{ "tooth27",new[] { "22","27" } },{ "tooth25",new[] { "23","24","25","26" } },
			{ "toothA",new[] { "A","J" } },{ "toothB",new[] { "B","I" } },{ "toothC",new[] { "C","H" } },{ "toothD",new[] { "D","G" } },
			{ "toothE",new[] { "E","F" } },{ "toothP",new[] { "N","O","P","Q" } },{ "toothR",new[] { "M","R" } },{ "toothS",new[] { "L","S" } },
			{ "toothT",new[] { "K","T" } },{ "implant",new[] { "implant" } },
		};
		#endregion Recorded values

		#region Helpers
		private static Dictionary<string,ToothGraphic> _dictModels;

		///<summary>Every tooth ID's model, loaded once (53 models; the import is slow).</summary>
		private static ToothGraphic GetModel(string toothID) {
			if(_dictModels==null) {
				Dictionary<string,ToothGraphic> dict=new Dictionary<string,ToothGraphic>();
				foreach(string id in _dictFiles.Values.SelectMany(x => x)) {
					dict[id]=new ToothGraphic(id);
				}
				_dictModels=dict;
			}
			return _dictModels[toothID];
		}

		///<summary>The SHA-256 of the model: each VertexNormal's vertex and normal as six floats, then per group its type, face count and each face's
		///index count and indices, all little-endian.</summary>
		private static string GetModelHash(ToothGraphic toothGraphic) {
			using MemoryStream memoryStream=new MemoryStream();
			using BinaryWriter binaryWriter=new BinaryWriter(memoryStream);
			foreach(VertexNormal vertexNormal in toothGraphic.VertexNormals) {
				binaryWriter.Write(vertexNormal.Vertex.X);
				binaryWriter.Write(vertexNormal.Vertex.Y);
				binaryWriter.Write(vertexNormal.Vertex.Z);
				binaryWriter.Write(vertexNormal.Normal.X);
				binaryWriter.Write(vertexNormal.Normal.Y);
				binaryWriter.Write(vertexNormal.Normal.Z);
			}
			foreach(ToothGroup toothGroup in toothGraphic.Groups) {
				binaryWriter.Write((int)toothGroup.GroupType);
				binaryWriter.Write(toothGroup.Faces.Count);
				foreach(Face face in toothGroup.Faces) {
					binaryWriter.Write(face.IndexList.Count);
					foreach(int index in face.IndexList) {
						binaryWriter.Write(index);
					}
				}
			}
			binaryWriter.Flush();
			using SHA256 sha256=SHA256.Create();
			return string.Concat(sha256.ComputeHash(memoryStream.ToArray()).Select(x => x.ToString("x2")));
		}

		///<summary>True for the teeth ImportObj mirrors in X: 9-24 and the primary teeth over them (F-J, K-O).</summary>
		private static bool IsMirrored(string toothID) {
			return toothID!="implant" && ToothGraphic.IdToInt(toothID)>=9 && ToothGraphic.IdToInt(toothID)<=24;
		}

		///<summary>A chart's data with all 52 teeth and the implant, sized 410x307, as the Chart module has it.</summary>
		private static ToothChartData NewChartData() {
			ToothChartData toothChartData=null;
			StaRunner.Run(() => {
				using ToothChartWrapper wrapper=new ToothChartWrapper();
				toothChartData=wrapper.TcData;
			});
			toothChartData.SizeControl=new Size(410,307);
			return toothChartData;
		}

		///<summary>The control pixel at a point in scene millimetres: the inverse of ToothChartData.PointPixToMm, rounded to whole pixels as a mouse
		///event gives them.</summary>
		private static Point PointFromMm(ToothChartData toothChartData,float xMm,float yMm) {
			float x=(xMm+toothChartData.SizeOriginalProjection.Width/2f)*toothChartData.ScaleMmToPix+toothChartData.RectTarget.X;
			float y=(toothChartData.SizeOriginalProjection.Height/2f-yMm)*toothChartData.ScaleMmToPix+toothChartData.RectTarget.Y;
			return new Point((int)Math.Round(x),(int)Math.Round(y));
		}

		private static void AddMeasure(ToothChartData toothChartData,int intTooth,PerioSequenceType perioSequenceType,int mb,int b,int db,int ml,int l,
			int dl)
		{
			PerioMeasure perioMeasure=new PerioMeasure();
			perioMeasure.IntTooth=intTooth;
			perioMeasure.SequenceType=perioSequenceType;
			perioMeasure.MBvalue=mb;
			perioMeasure.Bvalue=b;
			perioMeasure.DBvalue=db;
			perioMeasure.MLvalue=ml;
			perioMeasure.Lvalue=l;
			perioMeasure.DLvalue=dl;
			toothChartData.ListPerioMeasure.Add(perioMeasure);
		}

		private static void AssertPoint(float xExpected,float yExpected,PointF pointActual,string message) {
			Assert.AreEqual(xExpected,pointActual.X,0.0001,message+" x");
			Assert.AreEqual(yExpected,pointActual.Y,0.0001,message+" y");
		}
		#endregion Helpers

		#region Import
		[TestMethod]
		public void Import_FiftyThreeToothIdsOnTwentyFiveModelFiles() {
			List<string> listFiles=Directory.GetFiles(TestPaths.ModelsFolder,"*.obj").Select(x => Path.GetFileNameWithoutExtension(x)).ToList();
			CollectionAssert.AreEquivalent(_dictFiles.Keys.ToList(),listFiles,"SparksToothChart\\Resources holds the 25 models.");
			List<string> listIds=_dictFiles.Values.SelectMany(x => x).ToList();
			Assert.AreEqual(53,listIds.Count);
			Assert.AreEqual(53,listIds.Distinct().Count());
			CollectionAssert.AreEquivalent(listIds,_arrayModels.Select(x => x.Split('\t')[0]).ToList());
		}

		[TestMethod]
		public void Import_GivesTodaysCountsAndModelPerToothId() {
			List<string> listDifferent=new List<string>();
			foreach(string line in _arrayModels) {
				string[] arrayFields=line.Split('\t');
				ToothGraphic toothGraphic=GetModel(arrayFields[0]);
				string actual=arrayFields[0]+"\t"+toothGraphic.VertexNormals.Count+"\t"+toothGraphic.Groups.Count+"\t"
					+toothGraphic.Groups.Sum(x => x.Faces.Count)+"\t"+toothGraphic.Groups.Sum(x => x.Faces.Sum(y => y.IndexList.Count-2))+"\t"
					+string.Join(",",toothGraphic.Groups.Select(x => x.GroupType.ToString()))+"\t"+GetModelHash(toothGraphic).Substring(0,16);
				if(actual!=line) {
					listDifferent.Add("expected "+line+"\r\n  actual "+actual);
				}
			}
			Assert.AreEqual(0,listDifferent.Count,string.Join("\r\n",listDifferent));
		}

		[TestMethod]
		public void Import_MatchesTheObjFile_GroupsFacesAndVertexNormalPairs() {
			//Every "g" line starts a group, every "f" line is a face, and each distinct vertex/normal index pair of the faces is one VertexNormal.
			foreach(KeyValuePair<string,string[]> pair in _dictFiles) {
				string[] arrayLines=File.ReadAllLines(Path.Combine(TestPaths.ModelsFolder,pair.Key+".obj"));
				int countGroups=arrayLines.Count(x => x.StartsWith("g"));
				int countFaces=arrayLines.Count(x => x.StartsWith("f"));
				HashSet<string> hashSetPairs=new HashSet<string>();
				foreach(string line in arrayLines.Where(x => x.StartsWith("f"))) {
					foreach(string item in line.Split(' ').Skip(1)) {
						string[] arrayParts=item.Split('/');
						hashSetPairs.Add(arrayParts[0]+"/"+arrayParts[2]);
					}
				}
				foreach(string toothID in pair.Value) {
					ToothGraphic toothGraphic=GetModel(toothID);
					//LINGUAL-V (owner, 2026-12-22): the lingual Class V band is cut after the import, from faces of the file's groups, which then are more
					//(LingualClassVModelTests compares their areas).
					Assert.AreEqual(countGroups,toothGraphic.Groups.FindIndex(x => x.GroupType==ToothGroupType.LV),toothID+" groups");
					Assert.IsTrue(toothGraphic.Groups.Sum(x => x.Faces.Count)>=countFaces,toothID+" faces");
					Assert.AreEqual(hashSetPairs.Count,toothGraphic.CountVertexNormalsModel,toothID+" vertex/normal pairs");
				}
			}
		}

		[TestMethod]
		public void Import_MirrorsTeethNineToTwentyFourInX_WithoutReversingTheWinding() {
			int countMirroredPairs=0;
			foreach(string[] arrayIds in _dictFiles.Values) {
				ToothGraphic toothGraphicFirst=GetModel(arrayIds[0]);
				foreach(string toothID in arrayIds.Skip(1)) {
					ToothGraphic toothGraphic=GetModel(toothID);
					bool isMirroredPair=IsMirrored(toothID)!=IsMirrored(arrayIds[0]);
					float sign=isMirroredPair?-1:1;
					if(isMirroredPair) {
						countMirroredPairs++;
					}
					Assert.AreEqual(toothGraphicFirst.VertexNormals.Count,toothGraphic.VertexNormals.Count,toothID);
					for(int i=0;i<toothGraphic.VertexNormals.Count;i++) {
						VertexNormal vertexNormalFirst=toothGraphicFirst.VertexNormals[i];
						VertexNormal vertexNormal=toothGraphic.VertexNormals[i];
						Assert.AreEqual(sign*vertexNormalFirst.Vertex.X,vertexNormal.Vertex.X,toothID+" vertex "+i);
						Assert.AreEqual(vertexNormalFirst.Vertex.Y,vertexNormal.Vertex.Y,toothID+" vertex "+i);
						Assert.AreEqual(vertexNormalFirst.Vertex.Z,vertexNormal.Vertex.Z,toothID+" vertex "+i);
						Assert.AreEqual(sign*vertexNormalFirst.Normal.X,vertexNormal.Normal.X,toothID+" normal "+i);
						Assert.AreEqual(vertexNormalFirst.Normal.Y,vertexNormal.Normal.Y,toothID+" normal "+i);
						Assert.AreEqual(vertexNormalFirst.Normal.Z,vertexNormal.Normal.Z,toothID+" normal "+i);
					}
					//The faces keep the file's vertex order, so a mirrored tooth's triangles wind the other way round (ToothGraphic.cs, ImportObj).
					for(int g=0;g<toothGraphic.Groups.Count;g++) {
						CollectionAssert.AreEqual(toothGraphicFirst.Groups[g].GetTriangleIndices(),toothGraphic.Groups[g].GetTriangleIndices(),toothID+" group "+g);
					}
				}
			}
			Assert.AreEqual(14+2+5+5,countMirroredPairs,"Pairs of a mirrored and an unmirrored tooth: 14 permanent, 23/24 against 25/26 (2), 5 upper "
				+"primary (F-J against E-A) and 5 lower primary (K-O against T-P).");
			Assert.IsTrue(IsMirrored("9") && IsMirrored("24") && IsMirrored("F") && IsMirrored("O"));
			Assert.IsFalse(IsMirrored("8") || IsMirrored("25") || IsMirrored("E") || IsMirrored("P") || IsMirrored("implant"));
		}
		#endregion Import

		#region Triangulation
		[TestMethod]
		public void GetTriangleIndices_MakesAFanFromTheFirstVertexOfEachFace() {
			ToothGroup toothGroup=new ToothGroup();
			Face faceQuad=new Face();
			faceQuad.IndexList.AddRange(new[] { 10,11,12,13 });
			Face faceTriangle=new Face();
			faceTriangle.IndexList.AddRange(new[] { 20,21,22 });
			Face facePentagon=new Face();
			facePentagon.IndexList.AddRange(new[] { 1,2,3,4,5 });
			toothGroup.Faces.Add(faceQuad);
			toothGroup.Faces.Add(faceTriangle);
			toothGroup.Faces.Add(facePentagon);
			CollectionAssert.AreEqual(new[] { 10,11,12, 10,12,13, 20,21,22, 1,2,3, 1,3,4, 1,4,5 },toothGroup.GetTriangleIndices());
			Assert.AreEqual(0,new ToothGroup().GetTriangleIndices().Count);
		}

		[TestMethod]
		public void GetTriangleIndices_CountsMatchTheRecordedTriangles_AndIndexTheVertexNormals() {
			foreach(string line in _arrayModels) {
				string[] arrayFields=line.Split('\t');
				ToothGraphic toothGraphic=GetModel(arrayFields[0]);
				List<int> listAll=toothGraphic.Groups.SelectMany(x => x.GetTriangleIndices()).ToList();
				Assert.AreEqual(int.Parse(arrayFields[4])*3,listAll.Count,arrayFields[0]);
				Assert.IsTrue(listAll.All(x => x>=0 && x<toothGraphic.VertexNormals.Count),arrayFields[0]);
			}
		}
		#endregion Triangulation

		#region Mouse hit test
		[TestMethod]
		public void GetToothAtPoint_FindsEveryToothAtItsCentre_InTheFacialAndOcclusalViewsAndTheNumbers() {
			ToothChartData toothChartData=NewChartData();
			Assert.AreEqual(410f/130f,toothChartData.ScaleMmToPix,0.0001,"410x307 is (barely) not wide: the scale comes from the width.");
			for(int i=1;i<=32;i++) {
				string toothID=i.ToString();
				float x=ToothGraphic.GetDefaultOrthographicXpos(i);
				float sign=ToothGraphic.IsMaxillary(toothID)?1:-1;
				foreach(float y in new[] { toothChartData.GetTransYfacial(toothID),toothChartData.GetTransYocclusal(toothID),sign*2f }) {
					Assert.AreEqual(toothID,toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x,y)),"tooth "+toothID+" at y "+y);
				}
			}
		}

		[TestMethod]
		public void GetToothAtPoint_GivesThePrimaryLetterOutsideThePermanentNumberBand() {
			ToothChartData toothChartData=NewChartData();
			foreach(int i in Enumerable.Range(4,10).Concat(Enumerable.Range(20,10))) {
				toothChartData.ListToothGraphics[i.ToString()].ShowPrimaryLetter=true;//as SetPrimary sets it
			}
			Assert.IsTrue(toothChartData.IsPermArea(5.1f) && toothChartData.IsPermArea(-4.4f));
			Assert.IsFalse(toothChartData.IsPermArea(5.2f) || toothChartData.IsPermArea(-4.5f));
			for(int i=1;i<=32;i++) {
				string toothID=i.ToString();
				float x=ToothGraphic.GetDefaultOrthographicXpos(i);
				float sign=ToothGraphic.IsMaxillary(toothID)?1:-1;
				string expectedOutside=Tooth.PermToPri(toothID)==""?toothID:Tooth.PermToPri(toothID);
				Assert.AreEqual(expectedOutside,toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x,sign*8f)),"primary band at "+toothID);
				Assert.AreEqual(expectedOutside,toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x,toothChartData.GetTransYfacial(toothID))),
					"facial view at "+toothID);
				Assert.AreEqual(toothID,toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x,sign*2f)),"permanent number band at "+toothID);
			}
			//A hidden permanent number leaves only the letter, even in the permanent band; a hidden letter only the number.
			toothChartData.ListToothGraphics["6"].HideNumber=true;
			toothChartData.ListToothGraphics["L"].HideNumber=true;
			Assert.AreEqual("C",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,ToothGraphic.GetDefaultOrthographicXpos(6),2f)));
			Assert.AreEqual("21",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,ToothGraphic.GetDefaultOrthographicXpos(21),-8f)));
		}

		[TestMethod]
		public void GetToothAtPoint_TruncatesShiftM_PinnedAsToday() {
			//GetToothAtPoint moves each tooth's position by (int)ShiftM (ToothChartData.cs, the two "(int)ListToothGraphics[tooth_id].ShiftM"), not by
			//ShiftM as the drawing does. Pinned, not fixed: the WPF chart's mouse class must give the same teeth as today (TC-3).
			ToothChartData toothChartData=NewChartData();
			float x3=ToothGraphic.GetDefaultOrthographicXpos(3);
			Assert.AreEqual(8.5f,ToothGraphic.GetDefaultOrthographicXpos(4)-x3,0.0001);
			toothChartData.ListToothGraphics["3"].ShiftM=2.9f;
			//Truncated, tooth 3 sits at x3+2 and the point at x3+5.5 is 3.5 mm from it but 3.0 mm from tooth 4. With 2.9 mm it would be tooth 3.
			Assert.AreEqual("4",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x3+5.5f,toothChartData.GetTransYfacial("3"))));
			toothChartData.ListToothGraphics["3"].ShiftM=3f;
			Assert.AreEqual("3",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x3+5.5f,toothChartData.GetTransYfacial("3"))));
			//The same on the mandibular right, where mesial is toward the midline too.
			float x30=ToothGraphic.GetDefaultOrthographicXpos(30);
			Assert.AreEqual(9f,ToothGraphic.GetDefaultOrthographicXpos(29)-x30,0.0001);
			toothChartData.ListToothGraphics["30"].ShiftM=2.9f;
			Assert.AreEqual("29",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x30+5.75f,toothChartData.GetTransYfacial("30"))));
			//On the left side a mesial shift is toward the midline as well, so it is subtracted, and a distal -1.9 truncates to -1.
			float x14=ToothGraphic.GetDefaultOrthographicXpos(14);
			toothChartData.ListToothGraphics["14"].ShiftM=-1.9f;
			Assert.AreEqual(8.5f,ToothGraphic.GetDefaultOrthographicXpos(14)-ToothGraphic.GetDefaultOrthographicXpos(13),0.0001);
			//Tooth 14 truncated sits at x14+1: the point x14-3.5 is 4.5 mm from it and 5.0 mm from tooth 13. At x14+1.9 it would be tooth 13.
			Assert.AreEqual("14",toothChartData.GetToothAtPoint(PointFromMm(toothChartData,x14-3.5f,toothChartData.GetTransYfacial("14"))));
		}
		#endregion Mouse hit test

		#region Drag fill-in
		[TestMethod]
		public void GetAffectedTeeth_FillsInTheTeethADragSkipped() {
			ToothChartData toothChartData=NewChartData();
			CollectionAssert.AreEqual(new[] { "7","4","5","6" },toothChartData.GetAffectedTeeth("3","7",2f),"The end, then the teeth between in order.");
			CollectionAssert.AreEqual(new[] { "3","4","5","6" },toothChartData.GetAffectedTeeth("7","3",2f),"Backwards: the end, then the same order.");
			CollectionAssert.AreEqual(new[] { "4" },toothChartData.GetAffectedTeeth("3","4",2f),"Neighbours: only the end.");
			CollectionAssert.AreEqual(new[] { "30" },toothChartData.GetAffectedTeeth("3","30",0f),"Another arch: only the end.");
			CollectionAssert.AreEqual(new[] { "26","27","28","29" },toothChartData.GetAffectedTeeth("30","26",-2f));
			CollectionAssert.AreEqual(new[] { "10","8","9" },toothChartData.GetAffectedTeeth("7","10",2f),"Across the midline.");
			toothChartData.ListToothGraphics["5"].HideNumber=true;
			CollectionAssert.AreEqual(new[] { "7","4","6" },toothChartData.GetAffectedTeeth("3","7",2f),"A hidden number is skipped.");
		}

		[TestMethod]
		public void GetAffectedTeeth_TakesPrimaryLettersInThePrimaryBand() {
			ToothChartData toothChartData=NewChartData();
			foreach(string toothID in new[] { "4","5","6","7" }) {
				toothChartData.ListToothGraphics[toothID].ShowPrimaryLetter=true;
			}
			CollectionAssert.AreEqual(new[] { "D","A","B","C" },toothChartData.GetAffectedTeeth("3","D",8f),"Primary band: letters.");
			CollectionAssert.AreEqual(new[] { "7","4","5","6" },toothChartData.GetAffectedTeeth("3","7",2f),"Permanent band: numbers.");
			CollectionAssert.AreEqual(new[] { "3","4","5","6" },toothChartData.GetAffectedTeeth("D","3",2f),"A letter as the start counts as its tooth.");
			toothChartData.ListToothGraphics["B"].HideNumber=true;
			CollectionAssert.AreEqual(new[] { "D","A","5","C" },toothChartData.GetAffectedTeeth("3","D",8f),"A hidden letter gives its number.");
		}
		#endregion Drag fill-in

		#region Perio geometry
		[TestMethod]
		public void Perio_FurcationPositions_AreRecorded() {
			ToothChartData toothChartData=NewChartData();
			AssertPoint(3.8f,9.5f,toothChartData.GetFurcationPos(3,PerioSurf.MB),"3 MB: 0.38 of 10 mm, mesial is toward the midline");
			AssertPoint(-3.8f,9.5f,toothChartData.GetFurcationPos(3,PerioSurf.DB),"3 DB");
			AssertPoint(0,9.5f,toothChartData.GetFurcationPos(3,PerioSurf.B),"3 B");
			AssertPoint(-3.8f,9.5f,toothChartData.GetFurcationPos(14,PerioSurf.MB),"14 MB, mirrored");
			AssertPoint(-2.88f,9.5f,toothChartData.GetFurcationPos(2,PerioSurf.DL),"2 DL: 0.32 of 9 mm");
			AssertPoint(-4.07f,-9.5f,toothChartData.GetFurcationPos(30,PerioSurf.DB),"30 DB: 0.37 of 11 mm, mandibular");
			AssertPoint(-4.07f,-9.5f,toothChartData.GetFurcationPos(19,PerioSurf.ML),"19 ML");
			AssertPoint(3.675f,-9.5f,toothChartData.GetFurcationPos(31,PerioSurf.MB),"31 MB: 0.35 of 10.5 mm");
			AssertPoint(1.96f,9.5f,toothChartData.GetFurcationPos(4,PerioSurf.MB),"4 MB: 0.28 of 7 mm");
			toothChartData.ListToothGraphics["19"].IsImplant=true;
			AssertPoint(-2f,-9.5f,toothChartData.GetFurcationPos(19,PerioSurf.ML),"An implant's sites are 2 mm from its centre.");
			AddMeasure(toothChartData,3,PerioSequenceType.Furcation,2,-1,3,0,1,-1);
			Assert.AreEqual(2,toothChartData.GetFurcationValue(3,PerioSurf.MB));
			Assert.AreEqual(0,toothChartData.GetFurcationValue(3,PerioSurf.B),"-1 (no measurement) reads as 0.");
			Assert.AreEqual(3,toothChartData.GetFurcationValue(3,PerioSurf.DB));
			Assert.AreEqual(1,toothChartData.GetFurcationValue(3,PerioSurf.L));
			Assert.AreEqual(0,toothChartData.GetFurcationValue(14,PerioSurf.MB),"No measure for the tooth.");
		}

		[TestMethod]
		public void Perio_ProbingBars_AreRecorded() {
			ToothChartData toothChartData=NewChartData();
			toothChartData.ColorProbing=Color.Green;
			toothChartData.ColorProbingRed=Color.Red;
			toothChartData.RedLimitProbing=4;
			AddMeasure(toothChartData,3,PerioSequenceType.Probing,5,3,0,-1,2,4);
			AddMeasure(toothChartData,3,PerioSequenceType.GingMargin,2,103,0,0,-1,1);
			AddMeasure(toothChartData,30,PerioSequenceType.Probing,4,2,6,1,1,1);
			AddMeasure(toothChartData,30,PerioSequenceType.GingMargin,1,0,2,0,0,0);
			LineSimple line=toothChartData.GetProbingLine(3,PerioSurf.MB,out Color color);
			Assert.AreEqual(2,line.Vertices.Count);
			AssertPoint(3.8f,2f,new PointF(line.Vertices[0].X,line.Vertices[0].Y),"3 MB from the gingival margin");
			AssertPoint(3.8f,7f,new PointF(line.Vertices[1].X,line.Vertices[1].Y),"3 MB down the pocket");
			Assert.AreEqual(Color.Red,color,"5 mm is at or past the red limit of 4.");
			line=toothChartData.GetProbingLine(3,PerioSurf.B,out color);
			AssertPoint(0,-3f,new PointF(line.Vertices[0].X,line.Vertices[0].Y),"103 is 3 mm of hyperplasia");
			AssertPoint(0,0,new PointF(line.Vertices[1].X,line.Vertices[1].Y),"3 B");
			Assert.AreEqual(Color.Green,color);
			Assert.IsNull(toothChartData.GetProbingLine(3,PerioSurf.DB,out color),"A depth of 0 draws nothing.");
			Assert.IsNull(toothChartData.GetProbingLine(3,PerioSurf.ML,out color),"-1 draws nothing.");
			line=toothChartData.GetProbingLine(3,PerioSurf.L,out color);
			AssertPoint(0,0,new PointF(line.Vertices[0].X,line.Vertices[0].Y),"-1 gingival margin reads as 0");
			AssertPoint(0,2,new PointF(line.Vertices[1].X,line.Vertices[1].Y),"3 L");
			line=toothChartData.GetProbingLine(30,PerioSurf.DB,out color);
			AssertPoint(-4.07f,-2f,new PointF(line.Vertices[0].X,line.Vertices[0].Y),"mandibular bars run down");
			AssertPoint(-4.07f,-8f,new PointF(line.Vertices[1].X,line.Vertices[1].Y),"30 DB");
			Assert.AreEqual(Color.Red,color);
			toothChartData.ListToothGraphics["30"].Visible=false;
			Assert.IsNull(toothChartData.GetProbingLine(30,PerioSurf.DB,out color),"A missing tooth draws no bars.");
			toothChartData.ListToothGraphics["30"].IsImplant=true;
			line=toothChartData.GetProbingLine(30,PerioSurf.DB,out color);
			AssertPoint(-2f,-2f,new PointF(line.Vertices[0].X,line.Vertices[0].Y),"An implant's bars are 2 mm from its centre.");
		}

		[TestMethod]
		public void Perio_BleedingAndSuppurationDroplets_AreRecorded() {
			ToothChartData toothChartData=NewChartData();
			AddMeasure(toothChartData,3,PerioSequenceType.BleedSupPlaqCalc,(int)BleedingFlags.Blood,(int)BleedingFlags.Suppuration,
				(int)(BleedingFlags.Blood|BleedingFlags.Suppuration|BleedingFlags.Plaque),0,-1,(int)BleedingFlags.Calculus);
			AddMeasure(toothChartData,30,PerioSequenceType.BleedSupPlaqCalc,(int)BleedingFlags.Blood,0,0,0,0,0);
			AssertPoint(3.8f,-1.5f,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.MB,true),"bleeding alone: in the middle of the site");
			AssertPoint(0,0,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.MB,false),"no suppuration: 0,0");
			AssertPoint(0,-1.5f,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.B,false),"suppuration alone: in the middle of the site");
			AssertPoint(-3.8f-1.2f*.52f,-1.5f,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.DB,true),"3 DB both: bleeding on the left");
			AssertPoint(-3.8f+1.2f*.52f,-1.5f,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.DB,false),"3 DB both: suppuration on the right");
			AssertPoint(0,0,toothChartData.GetBleedingOrSuppuration(3,PerioSurf.DL,true),"calculus alone draws nothing");
			AssertPoint(4.07f,1.5f,toothChartData.GetBleedingOrSuppuration(30,PerioSurf.MB,true),"mandibular marks sit 1.5 mm up");
		}

		[TestMethod]
		public void Perio_HorizontalLines_BreakAtMissingValuesAndTeeth() {
			ToothChartData toothChartData=NewChartData();
			AddMeasure(toothChartData,1,PerioSequenceType.GingMargin,1,1,1,-1,-1,-1);
			AddMeasure(toothChartData,2,PerioSequenceType.GingMargin,2,-1,2,-1,-1,-1);
			AddMeasure(toothChartData,3,PerioSequenceType.GingMargin,0,102,0,-1,-1,-1);
			AddMeasure(toothChartData,3,PerioSequenceType.MGJ,3,3,3,-1,-1,-1);
			List<LineSimple> listLines=toothChartData.GetHorizontalLines(PerioSequenceType.GingMargin,true,true);
			//Maxillary buccal runs from tooth 1 to 16, distal to mesial on the right: tooth 1 DB, B, MB, then tooth 2 DB; tooth 2's B has no value, so
			//a new line starts at its MB and runs through tooth 3; tooth 4 has none, which ends it.
			Assert.AreEqual(2,listLines.Count);
			Assert.AreEqual(4,listLines[0].Vertices.Count);
			Assert.AreEqual(4,listLines[1].Vertices.Count);
			float x1=ToothGraphic.GetDefaultOrthographicXpos(1);
			float x2=ToothGraphic.GetDefaultOrthographicXpos(2);
			float x3=ToothGraphic.GetDefaultOrthographicXpos(3);
			AssertPoint(x1-0.32f*8.5f,1,new PointF(listLines[0].Vertices[0].X,listLines[0].Vertices[0].Y),"1 DB");
			AssertPoint(x2-0.32f*9f,2,new PointF(listLines[0].Vertices[3].X,listLines[0].Vertices[3].Y),"2 DB");
			AssertPoint(x2+0.32f*9f,2,new PointF(listLines[1].Vertices[0].X,listLines[1].Vertices[0].Y),"2 MB");
			AssertPoint(x3,-2,new PointF(listLines[1].Vertices[2].X,listLines[1].Vertices[2].Y),"3 B: 102 is 2 mm of hyperplasia");
			//The mucogingival junction is measured from the gingival margin: 3 + (-2) at 3 B, 3 + 0 at the others.
			List<LineSimple> listMgj=toothChartData.GetHorizontalLines(PerioSequenceType.MGJ,true,true);
			Assert.AreEqual(1,listMgj.Count);
			CollectionAssert.AreEqual(new[] { 3f,1f,3f },listMgj[0].Vertices.Select(x => x.Y).ToList());
			//A missing tooth breaks the line, and a line needs two points.
			toothChartData.ListToothGraphics["2"].Visible=false;
			listLines=toothChartData.GetHorizontalLines(PerioSequenceType.GingMargin,true,true);
			Assert.AreEqual(2,listLines.Count);
			Assert.AreEqual(3,listLines[0].Vertices.Count,"tooth 1 alone");
			Assert.AreEqual(3,listLines[1].Vertices.Count,"tooth 3 alone");
			Assert.AreEqual(0,toothChartData.GetHorizontalLines(PerioSequenceType.GingMargin,true,false).Count,"No lingual values.");
		}

		///<summary>PERIO-MGJ: the mucogingival junction is stored from the gingival margin. Where it was not measured, the margin alone made a point: a line on the palate, where there is no junction, and lines run
		///through sites that nobody had measured.</summary>
		[TestMethod]
		public void Perio_Mgj_WhereItWasNotMeasured_HasNoPoint_WhateverTheMargin() {
			foreach(int margin in new[] { -1,0,1,2,5,102 }) {
				ToothChartData toothChartData=NewChartData();
				for(int t=1;t<=32;t++) {
					AddMeasure(toothChartData,t,PerioSequenceType.GingMargin,margin,margin,margin,margin,margin,margin);
					AddMeasure(toothChartData,t,PerioSequenceType.MGJ,4,4,4,t<=16 ? -1 : 4,t<=16 ? -1 : 4,t<=16 ? -1 : 4);
				}
				Assert.AreEqual(0,toothChartData.GetHorizontalLines(PerioSequenceType.MGJ,true,false).Count,"The palate, margin "+margin);
				foreach((bool isMaxillary,bool isBuccal) in new[] { (true,true),(false,true),(false,false) }) {
					LineSimple line=toothChartData.GetHorizontalLines(PerioSequenceType.MGJ,isMaxillary,isBuccal).Single();
					Assert.AreEqual(48,line.Vertices.Count,"Everything was measured: "+isMaxillary+", "+isBuccal+", margin "+margin);
					float y=4+PerioMeasures.AdjustGMVal(margin);
					Assert.IsTrue(line.Vertices.All(x => x.Y==(isMaxillary ? y : -y)),"Margin "+margin);
				}
			}
		}

		///<summary>One site without a value, or a skipped tooth, breaks each of the three lines there; no line runs through a point that nobody measured.</summary>
		[TestMethod]
		public void Perio_Lines_BreakAtASiteWithoutAValue_AndAtASkippedTooth() {
			foreach(PerioSequenceType perioSequenceType in new[] { PerioSequenceType.GingMargin,PerioSequenceType.CAL,PerioSequenceType.MGJ }) {
				foreach((int toothMissing,bool isMaxillary,bool isBuccal) in new[] { (4,true,true),(12,true,false),(29,false,true),(20,false,false) }) {
					string where=perioSequenceType+", tooth "+toothMissing+", "+(isBuccal ? "facial" : "lingual");
					ToothChartData toothChartData=NewChartData();
					for(int t=1;t<=32;t++) {
						int middle=t==toothMissing ? -1 : 3;
						if(perioSequenceType!=PerioSequenceType.GingMargin) {
							AddMeasure(toothChartData,t,PerioSequenceType.GingMargin,2,2,2,2,2,2);
						}
						AddMeasure(toothChartData,t,perioSequenceType,3,middle,3,3,middle,3);
					}
					List<LineSimple> listLines=toothChartData.GetHorizontalLines(perioSequenceType,isMaxillary,isBuccal);
					Assert.AreEqual(2,listLines.Count,where);
					Assert.AreEqual(47,listLines.Sum(x => x.Vertices.Count),where);
					float xMissing=ToothGraphic.GetDefaultOrthographicXpos(toothMissing);
					Assert.IsFalse(listLines.Any(x => x.Vertices.Any(y => Math.Abs(y.X-xMissing)<0.5f)),where);
					Assert.IsTrue(listLines[0].Vertices.Last().X<xMissing && listLines[1].Vertices[0].X>xMissing,where);
					toothChartData.ListToothGraphics[toothMissing.ToString()].Visible=false;
					listLines=toothChartData.GetHorizontalLines(perioSequenceType,isMaxillary,isBuccal);
					Assert.AreEqual(2,listLines.Count,where+", skipped");
					Assert.AreEqual(45,listLines.Sum(x => x.Vertices.Count),where+", skipped");
				}
			}
		}

		///<summary>A junction 1 mm from a margin that stands 2 mm above its normal line is 1 mm above it. Such a point was taken for one without a value.</summary>
		[TestMethod]
		public void Perio_Mgj_AboveTheNormalLine_IsAPointLikeEveryOther() {
			ToothChartData toothChartData=NewChartData();
			AddMeasure(toothChartData,3,PerioSequenceType.GingMargin,102,102,102,-1,-1,-1);
			AddMeasure(toothChartData,3,PerioSequenceType.MGJ,3,1,3,-1,-1,-1);
			CollectionAssert.AreEqual(new[] { 1f,-1f,1f },toothChartData.GetHorizontalLines(PerioSequenceType.MGJ,true,true).Single().Vertices.Select(x => x.Y).ToList());
		}
		#endregion Perio geometry

		[TestMethod]
		public void ModelFiles_DoNotNameSharpDX() {
			//TC-0's cut: the model holds no device objects, so the WPF chart can use it and TC-9a can delete the DirectX engine without touching it.
			foreach(string fileName in new[] { "ToothChartData.cs","ToothGraphic.cs","ToothGroup.cs","ToothGraphicCollection.cs","Face.cs","Line.cs",
				"Vertex3f.cs","VertexNormal.cs" })
			{
				string source=TestPaths.ReadSource("SparksToothChart/"+fileName);
				Assert.IsFalse(Regex.IsMatch(source,@"\bSharpDX\b"),fileName+" names SharpDX.");
			}
		}
	}
}
