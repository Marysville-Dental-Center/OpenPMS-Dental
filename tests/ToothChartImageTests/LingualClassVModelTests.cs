// The lingual Class V band on the tooth (docs/specs/lingual-class-v.md, section 3; package LINGUAL-V; owner, 2026-12-22): every tooth gets the LV
// group, carved from its enamel at the height of its V band on the side away from it (from L on the lower first premolars, whose L reaches the
// gum line); the surface L5 paints it and not L; a crown paints it with the enamel. Nothing is added to or lost from the model: faces only move.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SparksToothChart;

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

		[TestMethod]
		public void EveryTooth_HasOneLingualClassVGroup_Last_OnTheSideAwayFromV() {
			List<string> listEmpty=GetToothIds().Where(x => new ToothGraphic(x).Groups.Single(y => y.GroupType==ToothGroupType.LV).Faces.Count==0).ToList();
			Assert.AreEqual(0,listEmpty.Count,"Teeth without a lingual band: "+string.Join(",",listEmpty));
			foreach(string toothID in GetToothIds()) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				List<ToothGroup> listGroupsLingual=toothGraphic.Groups.FindAll(x => x.GroupType==ToothGroupType.LV);
				Assert.AreEqual(1,listGroupsLingual.Count,toothID);
				Assert.AreSame(listGroupsLingual[0],toothGraphic.Groups.Last(),toothID+": after the model's groups, so their places do not change.");
				ToothGroup groupV=toothGraphic.Groups.First(x => x.GroupType==ToothGroupType.V);
				Assert.IsTrue(groupV.Faces.Count>0,toothID+" has a V band.");
				Assert.IsTrue(listGroupsLingual[0].Faces.Count>0,toothID+": a lingual band is carved.");
				float[] arrayV=GetAverageNormalAcross(toothGraphic,groupV);
				float[] arrayLingual=GetAverageNormalAcross(toothGraphic,listGroupsLingual[0]);
				Assert.IsTrue(arrayV[0]*arrayLingual[0]+arrayV[1]*arrayLingual[1]<-0.5f,toothID+": the band faces away from V.");
				float yMinV=groupV.Faces.SelectMany(x => x.IndexList).Min(x => toothGraphic.VertexNormals[x].Vertex.Y);
				float yMaxV=groupV.Faces.SelectMany(x => x.IndexList).Max(x => toothGraphic.VertexNormals[x].Vertex.Y);
				foreach(Face face in listGroupsLingual[0].Faces) {
					float yCentre=face.IndexList.Average(x => toothGraphic.VertexNormals[x].Vertex.Y);
					Assert.IsTrue(yCentre>=yMinV && yCentre<=yMaxV,toothID+": at the height of V's band.");
				}
			}
		}

		[TestMethod]
		public void Carving_OnlyMovesEnamelFaces_NothingAddedOrLost() {
			foreach(string toothID in GetToothIds()) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				HashSet<Face> hashSetEnamel=new HashSet<Face>(toothGraphic.Groups.Where(x => x.GroupType==ToothGroupType.Enamel).SelectMany(x => x.Faces));
				ToothGroup groupLingual=toothGraphic.Groups.Single(x => x.GroupType==ToothGroupType.LV);
				Assert.IsFalse(groupLingual.Faces.Any(x => hashSetEnamel.Contains(x)),toothID+": a face is in one group.");
				int countFaces=toothGraphic.Groups.Sum(x => x.Faces.Count);
				Assert.AreEqual(countFaces,toothGraphic.Groups.SelectMany(x => x.Faces).Distinct().Count(),toothID);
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

		[TestMethod]
		public void LowerFirstPremolars_TheBandIsCarvedFromL_SoLPaintsItToo() {
			foreach(string toothID in new[] { "21","28" }) {
				ToothGraphic toothGraphic=new ToothGraphic(toothID);
				toothGraphic.SetSurfaceColors("L",_colorPaint);
				Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor,toothID+": the whole lingual surface.");
				toothGraphic=new ToothGraphic(toothID);
				toothGraphic.SetSurfaceColors("L5",_colorPaint);
				Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor,toothID);
				Assert.AreNotEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.L).PaintColor,toothID+": only the band.");
			}
		}

		[TestMethod]
		public void TheEnamelColour_PaintsTheBandToo_SoACrownHasNoGap() {
			ToothGraphic toothGraphic=new ToothGraphic("3");
			toothGraphic.SetGroupColor(ToothGroupType.Enamel,_colorPaint);
			Assert.AreEqual(_colorPaint,toothGraphic.GetGroup(ToothGroupType.LV).PaintColor);
			Assert.IsTrue(toothGraphic.GetGroup(ToothGroupType.LV).Visible);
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
