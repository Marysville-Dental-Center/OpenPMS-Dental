// A lingual Class V surface, and V shown as B5 (docs/specs/lingual-class-v.md; package LINGUAL-V; owner, 2026-12-22): the surfaces as shown and
// as read back (B5 and F5 for a facial Class V, 5 in Canada, L5 for a lingual one), the mark kept in proclingualclassv on the FB-2 scratch
// database, the Chart's progress notes and the Treatment Plan module's Add Procedures. Synthetic patients only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class LingualClassVTests {
		#region Surfaces as shown and read back (no database)
		[TestMethod]
		public void Display_FacialClassV_IsB5OnABackTooth_F5OnAFrontTooth() {
			InCulture("en-US",() => {
				Assert.AreEqual("B5",Tooth.SurfTidyFromDbToDisplay("V","30"));
				Assert.AreEqual("F5",Tooth.SurfTidyFromDbToDisplay("V","8"));
				Assert.AreEqual("MODB5",Tooth.SurfTidyFromDbToDisplay("MODV","3"));
				Assert.AreEqual("B5",Tooth.SurfTidyFromDbToDisplay("V",""),"No tooth: shown as on a back tooth.");
				Assert.AreEqual("MOD",Tooth.SurfTidyFromDbToDisplay("MOD","3"),"Other surfaces as saved.");
				Assert.IsNull(Tooth.SurfTidyFromDbToDisplay(null,"3"));
			});
		}

		[TestMethod]
		public void Display_LingualClassV_IsL5_OnlyWhenMarked() {
			InCulture("en-US",() => {
				Assert.AreEqual("L",Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV("L",false),"19"));
				Assert.AreEqual("L5",Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV("L",true),"19"));
				Assert.AreEqual("MOL5",Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV("MOL",true),"3"));
				Assert.AreEqual("B5L5",Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV("VL",true),"30"),"Both Class Vs.");
				Assert.AreEqual("MOD",Tooth.SurfMarkLingualClassV("MOD",true),"A mark without L changes nothing.");
				Assert.AreEqual("L5",Tooth.SurfMarkLingualClassV("L5",true),"Marked once.");
				Assert.AreEqual("",Tooth.SurfMarkLingualClassV("",true));
			});
		}

		[TestMethod]
		public void Display_Canada_FacialClassVStays5_LingualIsL5() {
			InCulture("en-CA",() => {
				Assert.AreEqual("5",Tooth.SurfTidyFromDbToDisplay("V","30"));
				Assert.AreEqual("V",Tooth.SurfTidyFromDbToDisplay("F","8"),"Vestibular, as Open Dental shows it.");
				Assert.AreEqual("5L5",Tooth.SurfTidyFromDbToDisplay(Tooth.SurfMarkLingualClassV("VL",true),"30"));
				Assert.AreEqual("5L",Tooth.SurfTidyFromDbToDisplay("VL","30"),"The facial Class V and the whole lingual surface.");
			});
		}

		[TestMethod]
		public void ReadBack_TheLabels_AreTheSurfacesTheyName() {
			InCulture("en-US",() => {
				Assert.AreEqual("V",Tooth.SurfTidyFromDisplayToDb("B5","30"));
				Assert.AreEqual("V",Tooth.SurfTidyFromDisplayToDb("F5","8"));
				Assert.AreEqual("V",Tooth.SurfTidyFromDisplayToDb("F5","30"),"Either label names the facial Class V.");
				Assert.AreEqual("V",Tooth.SurfTidyFromDisplayToDb("V","30"),"V still works when typed.");
				Assert.AreEqual("L",Tooth.SurfTidyFromDisplayToDb("L5","19"));
				Assert.AreEqual("MOL",Tooth.SurfTidyFromDisplayToDb("MOL5","3"));
				Assert.AreEqual("VL",Tooth.SurfTidyFromDisplayToDb("B5L5","30"));
				Assert.AreEqual("BV",Tooth.SurfTidyFromDisplayToDb("B5B","30"),"B5 and B are two surfaces.");
				Assert.AreEqual("VL",Tooth.SurfTidyFromDisplayToDb("l5b5","30"),"Typed in lower case.");
				Assert.IsTrue(Tooth.HasLingualClassV("MOL5"));
				Assert.IsTrue(Tooth.HasLingualClassV("l5"));
				Assert.IsFalse(Tooth.HasLingualClassV("MOL"));
				Assert.IsFalse(Tooth.HasLingualClassV(""));
				Assert.AreEqual("VL",Tooth.ReadClassVLabels("b5L5"));
			});
		}

		[TestMethod]
		public void ReadBack_Canada_5IsTheFacialClassV_L5TheLingual() {
			InCulture("en-CA",() => {
				Assert.AreEqual("V",Tooth.SurfTidyFromDisplayToDb("5","30"));
				Assert.AreEqual("L",Tooth.SurfTidyFromDisplayToDb("L5","30"),"L5 is the lingual Class V (before, typed L5 was L and a facial Class V).");
				Assert.AreEqual("VL",Tooth.SurfTidyFromDisplayToDb("5L","30"),"The facial Class V and the whole lingual surface.");
				Assert.AreEqual("VL",Tooth.SurfTidyFromDisplayToDb("5L5","30"));
				Assert.AreEqual("F",Tooth.SurfTidyFromDisplayToDb("V","8"),"Vestibular on a front tooth, as before.");
			});
		}

		[TestMethod]
		public void TidyForDisplay_KeepsTheLabels_AndTidiesAsBefore() {
			InCulture("en-US",() => {
				Assert.AreEqual("L5",Tooth.SurfTidyForDisplay("l5","19"));
				Assert.AreEqual("B5",Tooth.SurfTidyForDisplay("v","30"));
				Assert.AreEqual("F5",Tooth.SurfTidyForDisplay("B5","8"),"The facial Class V shown as on the tooth it is on.");
				Assert.AreEqual("MO",Tooth.SurfTidyForDisplay("OM","3"),"Open Dental's order.");
				Assert.AreEqual("MD",Tooth.SurfTidyForDisplay("MOD","8"),"No O on a front tooth.");
				Assert.AreEqual("MODBB5L",Tooth.SurfTidyForDisplay("LVBDOM","3"),"B, then the facial Class V, then L, in Open Dental's order.");
			});
			InCulture("en-CA",() => {
				Assert.AreEqual("5",Tooth.SurfTidyForDisplay("5","30"));
				Assert.AreEqual("V5",Tooth.SurfTidyForDisplay("5V","8"),"Vestibular, then the Class V, as Open Dental tidied them.");
			});
		}

		[TestMethod]
		public void Claims_StillSendTheLingualSurface_AndTheFacialAsBOrF() {
			InCulture("en-US",() => {
				Assert.AreEqual("L",Tooth.SurfTidyForClaims("L","19"));
				Assert.AreEqual("B",Tooth.SurfTidyForClaims("V","30"));
				Assert.AreEqual("F",Tooth.SurfTidyForClaims("V","8"));
			});
		}
		#endregion Surfaces as shown and read back (no database)

		#region The mark on the scratch database
		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
		}

		[TestMethod]
		public void Mark_IsKept_Read_AndCleared() {
			Patient patient=PatientT.CreatePatient(lName:"Zlingv"+Guid.NewGuid().ToString("N").Substring(0,6),fName:"Lee");
			Procedure procedureL=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"19",100,surf:"L");
			Procedure procedureMol=ProcedureT.CreateProcedure(patient,"D2393",ProcStat.TP,"3",150,surf:"MOL");
			Procedure procedureMo=ProcedureT.CreateProcedure(patient,"D2392",ProcStat.TP,"14",120,surf:"MO");
			Assert.AreEqual(0,ProcLingualClassVs.GetForPat(patient.PatNum).Count);
			ProcLingualClassVs.SetFromDisplay(procedureL.ProcNum,procedureL.Surf,"L5");
			ProcLingualClassVs.SetFromDisplay(procedureMol.ProcNum,procedureMol.Surf,"MOL5");
			ProcLingualClassVs.SetFromDisplay(procedureMo.ProcNum,procedureMo.Surf,"MOL5");//no L saved: not marked
			ProcLingualClassVs.Set(procedureL.ProcNum,true);//twice: still one row
			CollectionAssert.AreEquivalent(new[] { procedureL.ProcNum,procedureMol.ProcNum },ProcLingualClassVs.GetForPat(patient.PatNum).ToList());
			CollectionAssert.AreEquivalent(new[] { procedureL.ProcNum },
				ProcLingualClassVs.GetForProcs(new List<long> { procedureL.ProcNum,procedureMo.ProcNum,0 }).ToList());
			Assert.AreEqual("L5",ProcLingualClassVs.SurfToDisplay(procedureL));
			Assert.AreEqual("MOL5",ProcLingualClassVs.SurfToDisplay(procedureMol));
			Assert.AreEqual("MO",ProcLingualClassVs.SurfToDisplay(procedureMo));
			ProcLingualClassVs.SetFromDisplay(procedureMol.ProcNum,procedureMol.Surf,"MOL");//L again: cleared
			CollectionAssert.AreEquivalent(new[] { procedureL.ProcNum },ProcLingualClassVs.GetForPat(patient.PatNum).ToList());
			Procedure procedureCopy=procedureL.Copy();
			procedureCopy.ProcNum=0;
			Assert.AreEqual("L",ProcLingualClassVs.SurfToDisplay(procedureCopy),"A copy not saved carries no mark.");
		}

		[TestMethod]
		public void ProgressNotes_ShowL5AndB5_AndCarryTheMarkForTheToothChart() {
			Patient patient=PatientT.CreatePatient(lName:"Zlingv"+Guid.NewGuid().ToString("N").Substring(0,6),fName:"Ray");
			Procedure procedureL=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"19",100,surf:"L");
			Procedure procedureV=ProcedureT.CreateProcedure(patient,"D2391",ProcStat.TP,"30",100,surf:"V");
			ProcLingualClassVs.Set(procedureL.ProcNum,true);
			InCulture("en-US",() => {
				DataTable table=ChartModules.GetProgNotes(patient.PatNum,false);
				DataRow rowL=table.Select().Single(x => x["ProcNum"].ToString()==procedureL.ProcNum.ToString());
				DataRow rowV=table.Select().Single(x => x["ProcNum"].ToString()==procedureV.ProcNum.ToString());
				Assert.AreEqual("L5",rowL["surf"].ToString());
				Assert.AreEqual("L",rowL["Surf"].ToString(),"Surf stays as saved.");
				Assert.AreEqual("1",rowL["LingualClassV"].ToString());
				Assert.AreEqual("B5",rowV["surf"].ToString());
				Assert.AreEqual("",rowV["LingualClassV"].ToString());
			});
		}

		[TestMethod]
		public void AddProcedures_TypedL5_MarksTheProcedure_B5AndF5AreTheFacialClassV() {
			ProcedureCode procedureCode=ProcedureCodes.GetProcCode("D2391");
			Assert.AreEqual(TreatmentArea.Surf,procedureCode.TreatArea);
			InCulture("en-US",() => {
				List<ProcAddPlacement> listPlacements=ProcAddHelper.GetPlacements(procedureCode,"19","L5",ToothNumberingNomenclature.Universal,out string error);
				Assert.AreEqual("",error);
				Assert.AreEqual("L",listPlacements.Single().Surf);
				Assert.IsTrue(listPlacements.Single().IsLingualClassV);
				listPlacements=ProcAddHelper.GetPlacements(procedureCode,"30","B5",ToothNumberingNomenclature.Universal,out error);
				Assert.AreEqual("",error);
				Assert.AreEqual("V",listPlacements.Single().Surf);
				Assert.IsFalse(listPlacements.Single().IsLingualClassV);
				listPlacements=ProcAddHelper.GetPlacements(procedureCode,"30","F5",ToothNumberingNomenclature.Universal,out error);
				Assert.AreEqual("",error,"F5 names the facial Class V on any tooth.");
				Assert.AreEqual("V",listPlacements.Single().Surf);
				listPlacements=ProcAddHelper.GetPlacements(procedureCode,"30","V",ToothNumberingNomenclature.Universal,out error);
				Assert.AreEqual("",error,"V still works when typed.");
				listPlacements=ProcAddHelper.GetPlacements(procedureCode,"8","O",ToothNumberingNomenclature.Universal,out error);
				Assert.AreEqual(0,listPlacements.Count);
				StringAssert.Contains(error,"O","A letter that does not fit the tooth is still refused.");
			});
		}
		#endregion The mark on the scratch database

		private static void InCulture(string cultureName,Action action) {
			CultureInfo cultureInfoBefore=Thread.CurrentThread.CurrentCulture;
			try {
				Thread.CurrentThread.CurrentCulture=new CultureInfo(cultureName);
				action();
			}
			finally {
				Thread.CurrentThread.CurrentCulture=cultureInfoBefore;
			}
		}
	}
}
