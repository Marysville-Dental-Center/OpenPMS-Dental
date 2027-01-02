// PLAN-RECKON (docs/specs/payment-plans-reckoning.md): a printed payment plan has every charge that the plan has, so its balance is the plan's. Made-up amounts only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.SheetFramework;
using UnitTestsCore;

namespace PayPlanTests {
	[TestClass]
	public class PayPlanPrintedTests {
		[TestInitialize]
		public void TestInitialize() {
			PayPlanDb.Begin();
			Security.CurUser=Security.CurUser??new Userod();
		}

		private static DataTable Print(PayPlan payPlan) {
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.PaymentPlan,Parameters=new List<SheetParameter>() };
			sheet.Parameters.Add(new SheetParameter(true,"payplan") { ParamValue=payPlan });
			if(payPlan.IsDynamic) {
				sheet.Parameters.Add(new SheetParameter(false,SheetDataTableUtil.ParamPayPlanChargesToCome) { ParamValue=new List<PayPlanCharge>() });
			}
			return SheetDataTableUtil.GetDataTableForGridType(sheet,null,"PayPlanMain",null,null);
		}

		private static void AddDebit(PayPlan payPlan,DateTime date,double principal,string note="") {
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=payPlan.PatNum,Guarantor=payPlan.PatNum,ChargeDate=date,Principal=principal,Note=note,ChargeType=PayPlanChargeType.Debit });
		}

		[TestMethod]
		public void OlderPlan_RecalculatedCharges_AndAnyNote_AreOnThePaper_AndInItsBalance() {
			Patient patient=PayPlanDb.CreatePatient("PrintedOlder");
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,400,DateTime.Today.AddMonths(-3));
			DateTime dateFirst=DateTime.Today.AddMonths(-3);
			AddDebit(payPlan,dateFirst,100);
			AddDebit(payPlan,dateFirst.AddMonths(1),100,"Payment expected by phone");
			AddDebit(payPlan,dateFirst.AddMonths(1),-30);
			AddDebit(payPlan,dateFirst.AddMonths(2),50,"Recalculated based on pay on principal");
			AddDebit(payPlan,dateFirst.AddMonths(3),100);
			PaymentT.MakePayment(patient.PatNum,150,dateFirst.AddMonths(2),payPlan.PayPlanNum);
			PaymentT.MakePayment(patient.PatNum,-20,dateFirst.AddMonths(2).AddDays(1),payPlan.PayPlanNum);
			DataTable table=Print(payPlan);
			List<string> listDescriptions=table.Select().Select(x => x["Description"].ToString()).ToList();
			Assert.AreEqual(8,table.Rows.Count,"five charges, two payments, the totals");
			CollectionAssert.Contains(listDescriptions,"Recalculated based on pay on principal");
			Assert.IsTrue(listDescriptions.Any(x => x.EndsWith(" Payment expected by phone")));
			Assert.IsTrue(listDescriptions.Any(x => x.StartsWith("#4")) && !listDescriptions.Any(x => x.StartsWith("#5")),"the charges are numbered without the recalculated one and without the money given back");
			Assert.AreEqual(100+100-30+50+100-150+20,PIn.Double(table.Rows[6]["Balance"].ToString()),0.001);
			Assert.AreEqual(350,PIn.Double(table.Rows[7]["Due"].ToString()),0.001);
		}

		[TestMethod]
		public void DynamicPlan_ADayThatTakesBackACharge_LowersThePapersBalance() {
			Patient patient=PayPlanDb.CreatePatient("PrintedOffset");
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,300,DateTime.Today.AddMonths(-2));
			PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today.AddMonths(-2),0,0,100,new List<Procedure>(),new List<Adjustment> { adjustment },PayPlanFrequency.Monthly,
				runService:false,doInsertChargeForToday:false);
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DateTime.Today.AddMonths(-1),Principal=100,ChargeType=PayPlanChargeType.Debit,
				LinkType=PayPlanLinkType.Adjustment,FKey=adjustment.AdjNum };
			PayPlanCharges.Insert(payPlanCharge);
			PayPlanChargeT.CreateOffsettingCharge(40,payPlanCharge);
			DataTable table=Print(payPlan);
			Assert.AreEqual(3,table.Rows.Count,"the charge, the day that takes back $40, the totals");
			Assert.AreEqual(-40,PIn.Double(table.Rows[1]["Due"].ToString()),0.001);
			Assert.AreEqual(60,PIn.Double(table.Rows[1]["Balance"].ToString()),0.001);
			Assert.AreEqual(60,PIn.Double(table.Rows[2]["Due"].ToString()),0.001);
		}
	}
}
