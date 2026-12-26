// BUGS-INSURANCE-5 (docs/port-notes/BUGS-INSURANCE-5.md): coverage of a patient who is gone, positions of coverage that are not 1, 2, 3, and a discount plan or adjustment type that is gone, on the
// scratch database. Windows are built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalTests;
using static M2INSPLANTests.InsTestData;

namespace M2INSPLANTests {
	[TestClass]
	public class OldRowsDbTests {
		[TestInitialize]
		public void TestInitialize() {
			InsPlanDb.Begin();
		}

		#region A patient who is gone
		private static Covered CoverAndForget(long planNum) {
			Covered covered=Cover(planNum);
			DataCore.NonQ("DELETE FROM patient WHERE PatNum="+covered.Patient.PatNum);
			return covered;
		}

		private static string GetHasIns(Covered covered) {
			return Scalar("SELECT HasIns FROM patient WHERE PatNum="+covered.Patient.PatNum);
		}

		[TestMethod]
		public void RefreshForFam_OfNobody_IsEmpty() {
			Assert.AreEqual(0,InsSubs.RefreshForFam(new Family()).Count);
			Assert.AreEqual(0,InsSubs.RefreshForFam(Patients.GetFamily(CoverAndForget(NewPlan().PlanNum).Patient.PatNum)).Count);
		}

		///<summary>Saving a plan works out the estimates of everybody on it.</summary>
		[TestMethod]
		public void Estimates_OfAPatientWhoIsGone_DoNotStopThoseOfTheOthers() {
			long planNum=NewPlan().PlanNum;
			Covered coveredGone=CoverAndForget(planNum);
			Covered covered=Cover(planNum);
			Assert.AreEqual("",GetHasIns(covered));
			InsPlans.ComputeEstimatesForPatNums(new List<long> { coveredGone.Patient.PatNum,covered.Patient.PatNum });
			Assert.AreEqual("I",GetHasIns(covered));
		}

		[TestMethod]
		public void Coverage_OfAPatientWhoIsGone_IsDropped() {
			Covered covered=CoverAndForget(NewPlan().PlanNum);
			PatPlans.Delete(covered.PatPlan.PatPlanNum);
			Assert.AreEqual(0,Count("patplan WHERE PatNum="+covered.Patient.PatNum));
		}

		[TestMethod]
		public void MoveSubscribers_OneIsGone_MovesTheOthersToo() {
			long planNumFrom=NewPlan().PlanNum;
			long planNumInto=NewPlan().PlanNum;
			CoverAndForget(planNumFrom);
			Covered covered=Cover(planNumFrom);
			Assert.AreEqual(2,InsSubs.MoveSubscribers(planNumFrom,planNumInto));
			Assert.AreEqual(planNumInto,GetSub(PatPlans.GetPatPlansForPat(covered.Patient.PatNum).Single().InsSubNum).PlanNum);
			Assert.AreEqual(1,Count("insplan WHERE PlanNum="+planNumFrom+" AND IsHidden=1"),"The move came to its end.");
		}

		[TestMethod]
		public void RecalcEstimates_OfDatabaseMaintenance_GoesOnAfterAPatientWhoIsGone() {
			long planNum=NewPlan().PlanNum;
			Covered coveredGone=CoverAndForget(planNum);
			Covered covered=Cover(planNum);
			DatabaseMaintenances.RecalcEstimates(new[] { coveredGone,covered }.Select(x => new Procedure { PatNum=x.Patient.PatNum }).ToList());
			Assert.AreEqual("I",GetHasIns(covered));
		}
		#endregion A patient who is gone

		#region Positions
		[TestMethod]
		[DataRow("1,1,2",0,"1,2",DisplayName="Two are first, one of them is dropped")]
		[DataRow("1,1,2",2,"1,2",DisplayName="Two are first, the last is dropped")]
		[DataRow("0,0,1",0,"1,2",DisplayName="Two have no position")]
		[DataRow("1,3,4",0,"1,2",DisplayName="One is missing")]
		[DataRow("2,3,5",2,"1,2",DisplayName="None is first")]
		[DataRow("1,2,3",1,"1,2",DisplayName="As it should be, the second is dropped")]
		[DataRow("1,2,3",2,"1,2",DisplayName="As it should be, the last is dropped")]
		public void Drop_TheOthersAreNumberedFromOne_InTheirOrder(string ordinals,int indexDropped,string ordinalsAfter) {
			Covered covered=Cover(NewPlan().PlanNum);
			List<long> listPatPlanNums=new List<long> { covered.PatPlan.PatPlanNum };
			string[] arrayOrdinals=ordinals.Split(',');
			for(int i=0;i<arrayOrdinals.Length;i++) {
				if(i>0) {
					InsSub insSub=new InsSub { PlanNum=NewPlan().PlanNum,Subscriber=covered.Patient.PatNum,SubscriberID="SUB"+Next(),BenefitNotes="",SubscNote="" };
					InsSubs.Insert(insSub);
					listPatPlanNums.Add(NewPatPlan(covered.Patient.PatNum,insSub.InsSubNum).PatPlanNum);
				}
				DataCore.NonQ("UPDATE patplan SET Ordinal="+arrayOrdinals[i]+" WHERE PatPlanNum="+listPatPlanNums[i]);
			}
			string GetLogs() => Scalar("SELECT GROUP_CONCAT(FKey,':',OldValue,'>',NewValue ORDER BY InsEditPatLogNum) FROM inseditpatlog WHERE FieldName='Ordinal' AND FKey IN("
				+string.Join(",",listPatPlanNums)+")");
			PatPlans.Delete(listPatPlanNums[indexDropped]);
			Assert.AreEqual(ordinalsAfter,Scalar("SELECT GROUP_CONCAT(Ordinal ORDER BY PatPlanNum) FROM patplan WHERE PatNum="+covered.Patient.PatNum));
			List<int> listStay=Enumerable.Range(0,3).Where(x => x!=indexDropped).ToList();
			Assert.AreEqual(string.Join(",",listStay.Select((x,i) => new { Num=listPatPlanNums[x],Old=arrayOrdinals[x],New=(i+1).ToString() }).Where(x => x.Old!=x.New)
				.Select(x => x.Num+":"+x.Old+">"+x.New)),GetLogs(),"Each that moved is in the log, once.");
		}
		#endregion Positions

		#region A discount plan or adjustment type that is gone
		private static DiscountPlanSub NewDiscountPlanSub(bool isPlanThere) {
			long discountPlanNum=987654321;
			if(isPlanThere) {
				DiscountPlan discountPlan=new DiscountPlan { Description="Synthetic Discount",DefNum=987654321,PlanNote="" };
				DiscountPlans.Insert(discountPlan);
				discountPlanNum=discountPlan.DiscountPlanNum;
			}
			DiscountPlanSub discountPlanSub=new DiscountPlanSub { DiscountPlanNum=discountPlanNum,PatNum=NewPatient().PatNum,SubNote="Pays in January." };
			DiscountPlanSubs.Insert(discountPlanSub);
			return discountPlanSub;
		}

		[TestMethod]
		[DataRow(false,"Discount plan not found","",DisplayName="The plan is gone")]
		[DataRow(true,"Synthetic Discount","Adjustment type not found",DisplayName="The adjustment type is gone")]
		public void FamilyModule_ShowsTheRest(bool isPlanThere,string description,string adjType) {
			DiscountPlanSub discountPlanSub=NewDiscountPlanSub(isPlanThere);
			Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
				using ControlFamily controlFamily=new ControlFamily();
				void Set(string field,object value) => typeof(ControlFamily).GetField(field,BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(controlFamily,value);
				Set("_patient",Patients.GetPat(discountPlanSub.PatNum));
				Set("_discountPlanSub",discountPlanSub);
				Set("_loadData",FamilyModules.GetLoadData(discountPlanSub.PatNum,false));
				BoxlessWindow.Call(controlFamily,"FillInsData");
				GridOD gridOD=BoxlessWindow.Get<GridOD>(controlFamily,"gridIns");
				string GetText(string label) => gridOD.ListGridRows.First(x => x.Cells[0].Text==label).Cells[1].Text;
				Assert.AreEqual(description,GetText("Description"));
				Assert.AreEqual(adjType,GetText("Adjustment Type"));
				Assert.AreEqual("Pays in January.",GetText("Subscriber Note"));
			}));
		}

		///<summary>A double click on the plan in the Family module, which opens now.</summary>
		[TestMethod]
		public void EditDiscountPlanOfPatient_OpensWithoutTheAdjustmentType() {
			Assert.AreEqual(BoxStop.None,BoxlessWindow.Run(() => {
				using FormDiscountPlanSubEdit formDiscountPlanSubEdit=new FormDiscountPlanSubEdit { DiscountPlanSubCur=NewDiscountPlanSub(true) };
				BoxlessWindow.Call(formDiscountPlanSubEdit,"FormDiscountPlanSubEdit_Load",formDiscountPlanSubEdit,EventArgs.Empty);
				Assert.AreEqual("Synthetic Discount",BoxlessWindow.Get<Control>(formDiscountPlanSubEdit,"textDescript").Text);
				Assert.AreEqual("Adjustment type not found",BoxlessWindow.Get<Control>(formDiscountPlanSubEdit,"textAdjustmentType").Text);
				Assert.AreEqual("Pays in January.",BoxlessWindow.Get<Control>(formDiscountPlanSubEdit,"textSubNote").Text);
			}));
		}
		#endregion A discount plan or adjustment type that is gone
	}
}
