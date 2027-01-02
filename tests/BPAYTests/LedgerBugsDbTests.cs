// The ledger's calculations and saves that BUGS-LEDGER corrected (docs/specs/api-ledger.md, section 9, bugs 9 to 29): payment plans, deposits, late charges, adjustments and
// the lines of the Audit Trail. Windows are open but never seen. Synthetic data on a scratch database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPAYTests {
	[TestClass]
	public class LedgerBugsDbTests {
		private long _payType;

		[TestInitialize]
		public void TestInitialize() {
			BPayDb.Begin();
			BPayDb.LogInWith(EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.AccountModule,EnumPermType.PayPlanEdit,EnumPermType.DepositSlips,EnumPermType.AdjustmentCreate,
				EnumPermType.AdjustmentEdit,EnumPermType.Setup,EnumPermType.Reports);
			_payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true).First().DefNum;
		}

		private static string Logs(EnumPermType enumPermType,long patNum) {
			return string.Join("|",DataCore.GetTable("SELECT LogText FROM securitylog WHERE PermType="+POut.Int((int)enumPermType)+" AND PatNum="+POut.Long(patNum)
				+" ORDER BY SecurityLogNum").Rows.Cast<DataRow>().Select(x => x["LogText"].ToString()));
		}

		private static int Count(string table,string where) {
			return PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM "+table+" WHERE "+where));
		}

		#region Texts of the Audit Trail
		[TestMethod]
		public void PaymentLines_NameNobody() {
			Patient patient=BPayDb.CreatePatient("Names");
			Payment payment=PaymentT.MakePayment(patient.PatNum,12,payType:_payType);
			Payment paymentOld=payment.Clone();
			paymentOld.PayAmt=11;
			string text=Payments.GetSecuritylogEntryText(payment,paymentOld,isNew:true)+Payments.GetSecuritylogEntryText(payment,paymentOld,isNew:false)
				+PaySplits.GetSecurityLogMsgDelete(PaySplits.GetForPayment(payment.PayNum)[0],payment);
			Assert.IsFalse(text.Contains(patient.LName) || text.Contains(patient.FName),text);
			StringAssert.Contains(text,RecordReferenceText.Of(RecordKind.Patient,patient.PatNum));
		}

		[TestMethod]
		public void CardLines_HoldNoToken() {
			Patient patient=BPayDb.CreatePatient("Token");
			CreditCard creditCardOld=CreditCardT.CreateCard(patient.PatNum,0,DateTime.Today,0);
			creditCardOld.XChargeToken="tokenXold";
			creditCardOld.PayConnectToken="tokenPold";
			creditCardOld.PaySimpleToken="";
			CreditCard creditCard=creditCardOld.Copy();
			creditCard.XChargeToken="tokenXnew";
			creditCard.PayConnectToken="";
			creditCard.PaySimpleToken="tokenSnew";
			CreditCards.InsertAuditTrailEntry(creditCard,creditCardOld);
			string text=Logs(EnumPermType.CreditCardEdit,patient.PatNum);
			Assert.IsFalse(text.Contains("tokenX") || text.Contains("tokenP") || text.Contains("tokenS"),text);
			StringAssert.Contains(text,"XChargeToken");
			StringAssert.Contains(text,"PayConnectToken");
			StringAssert.Contains(text,"PaySimpleToken");
		}
		#endregion Texts of the Audit Trail

		#region Old payment plans
		private PayPlan NewStaticPlan(Patient patient) {
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,300,DateTime.Today,patient.PatNum);
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DateTime.Today,Principal=300,
				ChargeType=PayPlanChargeType.Debit,Note="",ProvNum=patient.PriProv });
			return payPlan;
		}

		private static Adjustment PlanAdjustment(Patient patient) {
			return new Adjustment { AdjAmt=-25,AdjDate=DateTime.Today,DateEntry=DateTime.Today,PatNum=patient.PatNum,ProvNum=patient.PriProv,AdjNote="Payment plan adjustment",
				AdjType=Defs.GetNegativeAdjTypes()[0].DefNum };
		}

		[TestMethod]
		public void OldPlan_PrintThenOk_AdjustsTheAccountOnce() {
			Patient patient=BPayDb.CreatePatient("PlanAdj");
			PayPlan payPlan=NewStaticPlan(patient);
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(payPlan);
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					LedgerWindowRig.Get<List<Adjustment>>(formPayPlan,"_listAdjustments").Add(PlanAdjustment(patient));
					LedgerWindowRig.Call(formPayPlan,"SaveData",true);//Print
					LedgerWindowRig.Call(formPayPlan,"SaveData",false);//OK
				});
			});
			Assert.AreEqual(1,Count("adjustment","PatNum="+POut.Long(patient.PatNum)),"-25.00 once, not -50.00.");
		}

		///<summary>A plan dated 30 days ago, the books locked until 10 days ago (docs/specs/api-ledger.md, section 9, bug 62): typing today's date lets nobody save or delete it. Closing it asks no lock.</summary>
		[TestMethod]
		public void PlanStoredInLockedTime_TypingANewerDate_NeitherSavesNorDeletesIt() {
			DateTime dateLocked=DateTime.Today.AddDays(-30);
			Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-10),false));
			Prefs.UpdateString(PrefName.SecurityLockIncludesAdmin,"1");
			Cache.Refresh(InvalidType.Prefs);
			try {
				foreach(bool isDynamic in new[] { false,true }) {
					Patient patient=BPayDb.CreatePatient("PlanLock");
					PayPlan payPlan=isDynamic ? NewDynamicPlan(patient,new List<Procedure> { BPayDb.CreateProcedure(patient,ProcStat.C,100) }) : NewStaticPlan(patient);
					DataCore.NonQ("UPDATE payplan SET PayPlanDate="+POut.Date(dateLocked)+" WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));
					payPlan=PayPlans.GetOne(payPlan.PayPlanNum);
					payPlan.IsNew=false;
					bool isClosingRefused=true;
					List<string> listMessages=LedgerWindowRig.Run(() => {
						Form form=isDynamic ? (Form)new FormPayPlanDynamic(payPlan) : new FormPayPlan(payPlan);
						LedgerWindowRig.WithOpen(form,() => {
							LedgerWindowRig.Get<Control>(form,"textDate").Text=DateTime.Today.ToShortDateString();
							if(!isDynamic) {
								isClosingRefused=(bool)LedgerWindowRig.Call(form,"HasErrors",true,true)!;
							}
							LedgerWindowRig.Call(form,"butSave_Click");
							LedgerWindowRig.Call(form,"butDelete_Click");
						});
					},text => text.Contains("&Yes") ? DialogResult.Yes : DialogResult.OK);
					string messages=(isDynamic ? "Dynamic" : "Static")+"\n"+string.Join("\n",listMessages);
					PayPlan payPlanAfter=PayPlans.GetOne(payPlan.PayPlanNum);
					Assert.IsNotNull(payPlanAfter,messages);
					Assert.AreEqual(dateLocked,payPlanAfter.PayPlanDate,messages);
					Assert.AreEqual(2,listMessages.Count(x => x.Contains("Locked by Administrator")),messages);
					Assert.AreEqual(isDynamic,isClosingRefused,"Closing asks no lock.\n"+messages);
				}
			}
			finally {
				Prefs.UpdateString(PrefName.SecurityLockDate,"");
				Prefs.UpdateString(PrefName.SecurityLockIncludesAdmin,"0");
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		///<summary>What is mistyped in the windows of payment plans is named, and nothing is done: an amount counted as 0, and a date as no date.</summary>
		[TestMethod]
		public void Plan_WithSomethingMistyped_DoesNothing() {
			foreach((bool isDynamic,string control,string text,string method,string box) in new[] {
				(false,"textAmount","3OO","butSave_Click","amount for 'Total Amount'"),
				(false,"textAmount","3OO","gridCharges_CellDoubleClick","amount for 'Total Amount'"),
				(false,"textCompletedAmt","1OO","butAdj_Click","amount for 'Tx Completed Amt'"),
				(false,"textDate","13/45/2026","butDelete_Click","date for 'Date of Agreement'"),
				(true,"textDate","13/45/2026","butDelete_Click","date for 'Date of Agreement'"),
				(true,"textDateFirstPay","13/45/2026","butTemplates_Click","date for 'Date of First Payment'") })
			{
				string what=(isDynamic ? "Dynamic " : "Static ")+method;
				Patient patient=BPayDb.CreatePatient("PlanTyped");
				PayPlan payPlan=PayPlans.GetOne((isDynamic ? NewDynamicPlan(patient,new List<Procedure> { BPayDb.CreateProcedure(patient,ProcStat.C,100) }) : NewStaticPlan(patient)).PayPlanNum);
				List<string> listWindows=new List<string>();
				List<string> listMessages=LedgerWindowRig.Run(() => {
					Form form=isDynamic ? (Form)new FormPayPlanDynamic(payPlan) : new FormPayPlan(payPlan);
					LedgerWindowRig.WithOpen(form,() => {
						LedgerWindowRig.Get<Control>(form,control).Text=text;
						if(method=="gridCharges_CellDoubleClick") {
							int row=LedgerWindowRig.Get<GridOD>(form,"gridCharges").ListGridRows.FindIndex(x => x.Tag is PayPlanCharge);
							LedgerWindowRig.Call(form,method,null,new ODGridClickEventArgs(0,row,MouseButtons.Left));
						}
						else {
							LedgerWindowRig.Call(form,method);
						}
						Assert.AreEqual(DialogResult.None,form.DialogResult,what);
						Assert.AreEqual(text,LedgerWindowRig.Get<Control>(form,control).Text,what);
					});
				},text => DialogResult.OK,form => {
					listWindows.Add(form.GetType().Name);
					return false;
				});
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("Please enter a valid "+box+".",StringComparison.Ordinal)),what+": "+string.Join(" | ",listMessages));
				Assert.AreEqual(0,listWindows.Count,what+" opened "+string.Join(", ",listWindows));
				Assert.IsNotNull(PayPlans.GetOne(payPlan.PayPlanNum),what);
			}
		}

		///<summary>Create Schedule in locked time: refused before the old schedule is taken out of the window, where the next Save would have stored the plan without it.</summary>
		[TestMethod]
		public void OldPlan_CreateScheduleInLockedTime_KeepsTheOldOne() {
			Patient patient=BPayDb.CreatePatient("PlanSched");
			PayPlan payPlan=NewStaticPlan(patient);
			Prefs.UpdateString(PrefName.SecurityLockDate,POut.Date(DateTime.Today.AddDays(-10),false));
			Prefs.UpdateString(PrefName.SecurityLockIncludesAdmin,"1");
			Cache.Refresh(InvalidType.Prefs);
			try {
				List<string> listMessages=LedgerWindowRig.Run(() => {
					FormPayPlan formPayPlan=new FormPayPlan(payPlan);
					LedgerWindowRig.WithOpen(formPayPlan,() => {
						foreach((string control,string text) in new[] { ("textDate",DateTime.Today.AddDays(-30).ToShortDateString()),("textAmount","300"),("textPaymentCount","3"),("textPeriodPayment","") }) {
							LedgerWindowRig.Get<Control>(formPayPlan,control).Text=text;
						}
						LedgerWindowRig.Call(formPayPlan,"butCreateSched_Click");
						Assert.AreEqual(1,LedgerWindowRig.Get<List<PayPlanCharge>>(formPayPlan,"_listPayPlanCharges").Count(x => x.ChargeType==PayPlanChargeType.Debit));
					});
				},text => DialogResult.OK);
				Assert.AreEqual(1,listMessages.Count(x => x.Contains("Locked by Administrator")),string.Join("\n",listMessages));
				Assert.IsFalse(listMessages.Any(x => x.Contains("Replace existing")),"Refused before the question.");
			}
			finally {
				Prefs.UpdateString(PrefName.SecurityLockDate,"");
				Prefs.UpdateString(PrefName.SecurityLockIncludesAdmin,"0");
				Cache.Refresh(InvalidType.Prefs);
			}
		}

		[TestMethod]
		public void OldPlan_DeletedByAnother_AdjustsNothing() {
			Patient patient=BPayDb.CreatePatient("PlanGone");
			PayPlan payPlan=NewStaticPlan(patient);
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(payPlan);
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					LedgerWindowRig.Get<List<Adjustment>>(formPayPlan,"_listAdjustments").Add(PlanAdjustment(patient));
					DataCore.NonQ("DELETE FROM payplan WHERE PayPlanNum="+POut.Long(payPlan.PayPlanNum));
					LedgerWindowRig.Call(formPayPlan,"SaveData",false);
				});
			});
			Assert.AreEqual(0,Count("adjustment","PatNum="+POut.Long(patient.PatNum)));
		}

		[TestMethod]
		public void OldPlan_NewPrintedThenCancelled_LeavesNoAdjustment() {
			Patient patient=BPayDb.CreatePatient("PlanCancel");
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,0,DateTime.Today,patient.PatNum);
			LedgerWindowRig.Run(() => {
				FormPayPlan formPayPlan=new FormPayPlan(payPlan) { IsNew=true };
				LedgerWindowRig.WithOpen(formPayPlan,() => {
					LedgerWindowRig.Get<List<Adjustment>>(formPayPlan,"_listAdjustments").Add(PlanAdjustment(patient));
					LedgerWindowRig.Call(formPayPlan,"SaveData",true);//Print
					formPayPlan.Close();
				});
			});
			Assert.AreEqual(0,Count("payplan","PayPlanNum="+POut.Long(payPlan.PayPlanNum)));
			Assert.AreEqual(0,Count("adjustment","PatNum="+POut.Long(patient.PatNum)),"The plan is gone, and so is its adjustment.");
		}

		///<summary>1,100.00, a down payment of 100.00 made today, then 10 payments of 100.00. After one regular payment 9 are left: 900.00 in 9 charges of 100.00.</summary>
		[TestMethod]
		public void OldPlan_Recalculated_TheDownPaymentIsNotOneOfThePayments() {
			Patient patient=BPayDb.CreatePatient("Recalc");
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,0,DateTime.Today,patient.PatNum);
			PayPlanTerms payPlanTerms=new PayPlanTerms { PrincipalAmount=1100,DownPayment=100,APR=0,PayCount=10,DateFirstPayment=DateTime.Today,Frequency=PayPlanFrequency.Monthly,RoundDec=2,
				DateInterestStart=DateTime.MinValue };
			payPlanTerms.PeriodPayment=PayPlanEdit.CalculatePeriodPayment(0,PayPlanFrequency.Monthly,0,10,2,1100,100);
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge>();
			Family family=Patients.GetFamily(patient.PatNum);
			PayPlanEdit.CreateScheduleCharges(payPlanTerms,payPlan,family,0,0,listPayPlanCharges);
			Assert.AreEqual(11,listPayPlanCharges.Count);
			List<PaySplit> listPaySplits=new List<PaySplit> { new PaySplit { PatNum=patient.PatNum,SplitAmt=200,DatePay=DateTime.Today,PayPlanNum=payPlan.PayPlanNum } };//both paid
			payPlanTerms.PrincipalAmount=1100;
			PayPlanEdit.PayPlanRecalculationData payPlanRecalculationData=PayPlanEdit.PayPlanRecalculationData.CreateRecalculationData(payPlanTerms,payPlan,family,0,0,listPayPlanCharges,
				listPaySplits,isPrepay:false,isRecalculateInterest:false);
			PayPlanEdit.RecalculateScheduleCharges(payPlanTerms,payPlanRecalculationData);
			List<double> listFuture=listPayPlanCharges.Where(x => x.ChargeDate>DateTime.Today).Select(x => x.Principal).ToList();
			Assert.AreEqual("100 100 100 100 100 100 100 100 100",string.Join(" ",listFuture));
		}

		///<summary>1,000.00 at 7%, nothing paid when the first charge was due: the next charge's interest grows. It is a whole number of cents.</summary>
		[TestMethod]
		public void OldPlan_Recalculated_IncreasedInterestIsInCents() {
			Patient patient=BPayDb.CreatePatient("Interest");
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,0,DateTime.Today,patient.PatNum);
			PayPlanTerms payPlanTerms=new PayPlanTerms { PrincipalAmount=1000,DownPayment=0,APR=7,PayCount=10,DateFirstPayment=DateTime.Today,Frequency=PayPlanFrequency.Monthly,RoundDec=2,
				DateInterestStart=DateTime.MinValue };
			payPlanTerms.PeriodPayment=PayPlanEdit.CalculatePeriodPayment(7,PayPlanFrequency.Monthly,0,10,2,1000,0);
			List<PayPlanCharge> listPayPlanCharges=new List<PayPlanCharge>();
			Family family=Patients.GetFamily(patient.PatNum);
			PayPlanEdit.CreateScheduleCharges(payPlanTerms,payPlan,family,0,0,listPayPlanCharges);
			PayPlanEdit.PayPlanRecalculationData payPlanRecalculationData=PayPlanEdit.PayPlanRecalculationData.CreateRecalculationData(payPlanTerms,payPlan,family,0,0,listPayPlanCharges,
				new List<PaySplit>(),isPrepay:false,isRecalculateInterest:true);
			PayPlanEdit.RecalculateScheduleCharges(payPlanTerms,payPlanRecalculationData);
			PayPlanCharge payPlanChargeNext=listPayPlanCharges.Where(x => x.ChargeDate>DateTime.Today).OrderBy(x => x.ChargeDate).First();
			//(1,000.00 - 97.41 of the first charge's principal, and its 103.24 not paid) x 7% / 12 = 5.8673...
			StringAssert.Contains(payPlanChargeNext.Note,"$0.60");//5.27 before
			Assert.AreEqual(5.87,payPlanChargeNext.Interest,0.0000001);
		}
		#endregion Old payment plans

		#region Dynamic payment plans
		private static PayPlan NewDynamicPlan(Patient patient,List<Procedure> listProcedures,double payAmt=20,double downPayment=0,
			DynamicPayPlanTPOptions dynamicPayPlanTPOptions=DynamicPayPlanTPOptions.TreatAsComplete)
		{
			return PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,downPayment,0,payAmt,listProcedures,new List<Adjustment>(),PayPlanFrequency.Monthly,
				dynamicPayPlanTPOptions:dynamicPayPlanTPOptions,runService:false,doInsertChargeForToday:false);
		}

		private static PayPlanCharge AddCharge(PayPlan payPlan,Procedure procedure,double principal) {
			PayPlanCharge payPlanCharge=new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=payPlan.PatNum,Guarantor=payPlan.Guarantor,ChargeDate=DateTime.Today,Principal=principal,
				ChargeType=PayPlanChargeType.Debit,Note="",LinkType=PayPlanLinkType.Procedure,FKey=procedure.ProcNum };
			payPlanCharge.PayPlanChargeNum=PayPlanCharges.Insert(payPlanCharge);
			return payPlanCharge;
		}

		[TestMethod]
		public void DynamicPlan_RemovingProduction_KeepsPaidChargesAndOtherPlansCharges() {
			Patient patient=BPayDb.CreatePatient("Remove");
			Procedure procedurePaid=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			Procedure procedureFree=BPayDb.CreateProcedure(patient,ProcStat.C,60);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedurePaid,procedureFree });
			PayPlan payPlanOther=NewDynamicPlan(patient,new List<Procedure> { procedureFree });
			PayPlanCharge payPlanChargePaid=AddCharge(payPlan,procedurePaid,20);
			PayPlanCharge payPlanChargeFree=AddCharge(payPlan,procedureFree,20);
			PayPlanCharge payPlanChargeOther=AddCharge(payPlanOther,procedureFree,20);
			Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,20,payType:_payType);
			PaySplitT.CreateOne(patient.PatNum,20,payment.PayNum,0,procNum:procedurePaid.ProcNum,payPlanNum:payPlan.PayPlanNum,payPlanChargeNum:payPlanChargePaid.PayPlanChargeNum);
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(PayPlans.GetOne(payPlan.PayPlanNum));
			PayPlanEdit.RemoveProductionFromDynamicPaymentPlan(dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.ToList(),dynamicPaymentPlanModuleData);
			Assert.IsNotNull(PayPlanCharges.GetOne(payPlanChargePaid.PayPlanChargeNum),"It is paid: it stays with its production.");
			Assert.IsNotNull(PayPlanCharges.GetOne(payPlanChargeOther.PayPlanChargeNum),"Another plan's.");
			Assert.IsNull(PayPlanCharges.GetOne(payPlanChargeFree.PayPlanChargeNum));
			Assert.AreEqual(procedurePaid.ProcNum,PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum).Single().FKey);
			StringAssert.Contains(Logs(EnumPermType.PayPlanChargeEdit,patient.PatNum),"$20.00");
		}

		///<summary>A plan of two procedures and a link to a third that is no longer there, waiting for completion: 100.00 is complete, 60.00 is planned. 100.00 is charged.</summary>
		[TestMethod]
		public void DynamicPlan_ALinkToAProcedureThatIsGone_DoesNotShiftTheOthers() {
			Patient patient=BPayDb.CreatePatient("Gone");
			Procedure procedureGone=BPayDb.CreateProcedure(patient,ProcStat.C,40);
			Procedure procedureComplete=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			Procedure procedurePlanned=BPayDb.CreateProcedure(patient,ProcStat.TP,60);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedureGone,procedurePlanned,procedureComplete },payAmt:1000,
				dynamicPayPlanTPOptions:DynamicPayPlanTPOptions.AwaitComplete);
			DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+POut.Long(procedureGone.ProcNum));
			payPlan=PayPlans.GetOne(payPlan.PayPlanNum);
			List<PayPlanLink> listPayPlanLinks=PayPlanLinks.GetListForPayplan(payPlan.PayPlanNum).OrderBy(x => x.PayPlanLinkNum).ToList();
			PayPlanTerms payPlanTerms=PayPlanEdit.GetPayPlanTerms(payPlan,listPayPlanLinks);
			List<PayPlanCharge> listExpected=PayPlanEdit.GetListExpectedCharges(new List<PayPlanCharge>(),payPlanTerms,Patients.GetFamily(patient.PatNum),listPayPlanLinks,payPlan,false,
				listPaySplits:new List<PaySplit>());
			Assert.AreEqual(100,listExpected.Sum(x => x.Principal),0.001,"The complete procedure, and not the planned one.");
			List<PayPlanCharge> listAwaiting=PayPlanEdit.GetListExpectedChargesAwaitingCompletion(new List<PayPlanCharge>(),payPlanTerms,Patients.GetFamily(patient.PatNum),listPayPlanLinks,
				payPlan,false,listPaySplits:new List<PaySplit>());
			Assert.AreEqual(60,listAwaiting.Sum(x => x.Principal),0.001);
			Assert.IsTrue(listAwaiting.All(x => x.FKey==procedurePlanned.ProcNum));
		}

		///<summary>Print of a plan that was never saved: 200.00 of planned treatment, a down payment of 50.00.</summary>
		[TestMethod]
		public void DynamicPlan_PrintBeforeSaving_StoresNoCharge() {
			Prefs.UpdateBool(PrefName.PayPlansUseSheets,false);
			Cache.Refresh(InvalidType.Prefs);
			Patient patient=BPayDb.CreatePatient("Print");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.TP,200);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedure },payAmt:20,dynamicPayPlanTPOptions:DynamicPayPlanTPOptions.AwaitComplete);
			payPlan=PayPlans.GetOne(payPlan.PayPlanNum);
			payPlan.DownPayment=50;
			PayPlans.Update(payPlan);
			LedgerWindowRig.Run(() => {
				FormPayPlanDynamic formPayPlanDynamic=new FormPayPlanDynamic(payPlan);
				LedgerWindowRig.WithOpen(formPayPlanDynamic,() => {
					LedgerWindowRig.Set(formPayPlanDynamic,"_isScheduleMissing",false);//as when the OpenPMS API answered
					LedgerWindowRig.Call(formPayPlanDynamic,"butPrint_Click");
				});
			});
			Assert.AreEqual(0,Count("payplancharge","PayPlanNum="+POut.Long(payPlan.PayPlanNum)));
		}

		[TestMethod]
		public void OverchargedPlans_TheOffsetIsInTheAuditTrail() {
			Patient patient=BPayDb.CreatePatient("Over");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedure });
			LedgerWindowRig.Run(() => {
				FormRpDPPOvercharged formRpDPPOvercharged=new FormRpDPPOvercharged();
				LedgerWindowRig.WithOpen(formRpDPPOvercharged,() => {
					DataTable table=new DataTable();
					foreach(string name in new[] { "PayPlanNum","PatNum","ProvNum","ClinicNum","amtOverCharged","FKey","LinkType" }) {
						table.Columns.Add(name);
					}
					table.Rows.Add(payPlan.PayPlanNum,patient.PatNum,0,0,"15",procedure.ProcNum,((int)PayPlanLinkType.Procedure).ToString());
					GridOD gridMain=LedgerWindowRig.Get<GridOD>(formRpDPPOvercharged,"gridMain");
					gridMain.BeginUpdate();
					if(gridMain.Columns.Count==0) {//the report has not run
						gridMain.Columns.Add(new GridColumn("Start Date",65));
					}
					gridMain.ListGridRows.Clear();
					GridRow gridRow=new GridRow { Tag=table.Rows[0] };
					gridRow.Cells.Add("");
					gridMain.ListGridRows.Add(gridRow);
					gridMain.EndUpdate();
					LedgerWindowRig.Call(formRpDPPOvercharged,"butFix_Click");//nothing selected: it took them all
					Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM payplancharge WHERE IsOffset=1 AND PayPlanNum="+POut.Long(payPlan.PayPlanNum)));
					gridMain.SetSelected(0,true);
					LedgerWindowRig.Call(formRpDPPOvercharged,"butFix_Click");
				});
			},text => text.Contains("offsetting debits") ? DialogResult.Yes : text.Contains("Please select the overcharged items first.") ? DialogResult.OK : (DialogResult?)null);
			Assert.AreEqual("-15",DataCore.GetScalar("SELECT Principal FROM payplancharge WHERE IsOffset=1 AND PayPlanNum="+POut.Long(payPlan.PayPlanNum)));
			StringAssert.Contains(Logs(EnumPermType.PayPlanChargeEdit,patient.PatNum),"$15.00");
		}

		///<summary>One plan with a procedure that is no longer in the database stopped the report for the whole practice.</summary>
		[TestMethod]
		public void OverchargedPlans_AProcedureThatIsGone_DoesNotStopTheReport() {
			Patient patientGone=BPayDb.CreatePatient("Gone");
			Procedure procedureGone=BPayDb.CreateProcedure(patientGone,ProcStat.C,60);
			PayPlan payPlanGone=NewDynamicPlan(patientGone,new List<Procedure> { procedureGone });
			DataCore.NonQ("DELETE FROM procedurelog WHERE ProcNum="+POut.Long(procedureGone.ProcNum));
			Patient patient=BPayDb.CreatePatient("Overcharged");
			Procedure procedure=BPayDb.CreateProcedure(patient,ProcStat.C,100);
			PayPlan payPlan=NewDynamicPlan(patient,new List<Procedure> { procedure });
			PayPlanCharges.Insert(PayPlanEdit.CreateDebitChargeDynamic(payPlan,Patients.GetFamily(patient.PatNum),0,0,130,0,DateTime.Today,"",procedure.ProcNum,PayPlanLinkType.Procedure));
			DataTable table=RpDPPOvercharged.GetDPPOvercharged(DateTime.Today.AddMonths(-1),DateTime.Today,new List<long>(),new List<long>(),0);
			List<DataRow> listDataRows=table.Rows.Cast<DataRow>().ToList();
			Assert.IsFalse(listDataRows.Any(x => PIn.Long(x["PayPlanNum"].ToString())==payPlanGone.PayPlanNum));
			Assert.AreEqual(30,PIn.Double(listDataRows.Single(x => PIn.Long(x["PayPlanNum"].ToString())==payPlan.PayPlanNum)["amtOvercharged"].ToString()),0.001);
		}
		#endregion Dynamic payment plans

		#region Late charges
		///<summary>A statement with an adjustment of 40.00 and a plan charge of 30.00 and 5.00 interest: 40.00 and 35.00 are still owed.</summary>
		[TestMethod]
		public void LateCharge_CountsAdjustmentsAndAWholePlanCharge() {
			Patient patient=BPayDb.CreatePatient("Late");
			Adjustment adjustment=AdjustmentT.MakeAdjustment(patient.PatNum,40,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patient.PatNum,30,DateTime.Today.AddDays(-5),patient.PatNum);
			long payPlanChargeNum=PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DateTime.Today.AddDays(-5),
				Principal=30,Interest=5,ChargeType=PayPlanChargeType.Debit,Note="",ProvNum=patient.PriProv });
			PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DateTime.Today.AddDays(-5),Principal=30,
				ChargeType=PayPlanChargeType.Credit,Note="",ProvNum=patient.PriProv });
			FamilyProdBalances familyProdBalances=new FamilyProdBalances(patient.PatNum);
			Assert.AreEqual(40m,familyProdBalances.GetAmountForStatementProdIfExists(new StatementProd { ProdType=ProductionType.Adjustment,FKey=adjustment.AdjNum }));
			Assert.AreEqual(35m,familyProdBalances.GetAmountForStatementProdIfExists(new StatementProd { ProdType=ProductionType.PayPlanCharge,FKey=payPlanChargeNum }));
			Assert.AreEqual(0m,familyProdBalances.GetAmountForStatementProdIfExists(new StatementProd { ProdType=ProductionType.PayPlanCharge,FKey=payPlanChargeNum }),"Counted once.");
			Assert.AreEqual(0m,familyProdBalances.GetAmountForStatementProdIfExists(new StatementProd { ProdType=ProductionType.Adjustment,FKey=adjustment.AdjNum }),"Counted once.");
		}

		private static long MakeStatement(Patient patient,DateTime dateSent,long superFamily,params long[] arrayAdjNums) {
			return MakeStatement(patient,dateSent,superFamily,ProductionType.Adjustment,arrayAdjNums);
		}

		///<summary>A sent statement with these items on it. superFamily: the head of the super family that it is for, 0 for one family's.</summary>
		private static long MakeStatement(Patient patient,DateTime dateSent,long superFamily,ProductionType productionType,params long[] arrayFKeys) {
			long statementNum=OpenPmsDentalBusiness.Crud.StatementCrud.Insert(new Statement { PatNum=patient.PatNum,SuperFamily=superFamily,DateSent=dateSent,IsSent=true,Mode_=StatementMode.Mail,
				Note="",NoteBold="",EmailSubject="",EmailBody="",ShortGUID="",StatementURL="",StatementShortURL="",DateRangeFrom=dateSent.AddDays(-30),DateRangeTo=dateSent });
			foreach(long fKey in arrayFKeys) {
				OpenPmsDentalBusiness.Crud.StatementProdCrud.Insert(new StatementProd { StatementNum=statementNum,ProdType=productionType,FKey=fKey });
			}
			return statementNum;
		}

		///<summary>Late Charges with 10% and no minimum, for the statements of these guarantors: who was charged, and how much, as "PatNum=amount".</summary>
		private static string RunLateCharges(params Patient[] arrayPatients) {
			List<StatementData> listStatementDatas=GetStatementsDue(arrayPatients);
			List<long> listAdjNums=null;
			LedgerWindowRig.Run(() => {
				using FormLateCharges formLateCharges=new FormLateCharges();
				foreach((string field,string text) in new[] { ("textChargePercent","10"),("textMinCharge","0"),("textMaxCharge","100") }) {
					LedgerWindowRig.Get<Control>(formLateCharges,field).Text=text;
				}
				listAdjNums=(List<long>)LedgerWindowRig.Call(formLateCharges,"CreateLateCharges",listStatementDatas,DateTime.Today,DateTime.Today);
			});
			return string.Join(" ",listAdjNums.Select(x => Adjustments.GetOne(x)).Select(x => x.PatNum+"="+x.AdjAmt.ToStringNetFx("n2")));
		}

		private static List<StatementData> GetStatementsDue(params Patient[] arrayPatients) {
			return StatementData.GetListStatementDataForLateCharges(false,false,0.01m,DateTime.Today.AddDays(-60),DateTime.Today,arrayPatients.Select(x => x.BillingType).Distinct().ToList())
				.FindAll(x => arrayPatients.Any(y => y.PatNum==x.PatNumGuarantor));
		}

		private static Adjustment MakeOwed(Patient patient,double amount) {
			DataCore.NonQ("UPDATE patient SET BalTotal=BalTotal+"+POut.Double(amount)+" WHERE PatNum="+POut.Long(patient.PatNum));//the window looks at the aged balance
			return AdjustmentT.MakeAdjustment(patient.PatNum,amount,adjType:Defs.GetPositiveAdjTypes()[0].DefNum,provNum:patient.PriProv);
		}

		private static void UseLateChargeType() {
			Prefs.UpdateLong(PrefName.LateChargeAdjustmentType,Defs.GetPositiveAdjTypes()[0].DefNum);
			Cache.Refresh(InvalidType.Prefs);
		}

		///<summary>Bug 85 (owner, 2026-12-25: "Yes, every family"): a super family's statement has the items of several families, and all of them count; the head of the super family is charged, as before. An item that
		///is on its own family's statement too counts once, and a second run finds nothing more of the two statements.</summary>
		[TestMethod]
		public void LateCharge_OfASuperFamilysStatement_CountsTheItemsOfEveryFamily_Once() {
			UseLateChargeType();
			Patient patientHead=BPayDb.CreatePatient("SuperHead");
			Patient patientOther=BPayDb.CreatePatient("SuperOther");
			DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(patientHead.PatNum)+" WHERE PatNum IN("+POut.Long(patientHead.PatNum)+","+POut.Long(patientOther.PatNum)+")");
			long adjNumHead=MakeOwed(patientHead,40).AdjNum;
			long adjNumOther=MakeOwed(patientOther,25).AdjNum;
			long adjNumOtherOnly=MakeOwed(patientOther,30).AdjNum;
			MakeStatement(patientHead,DateTime.Today.AddDays(-35),patientHead.PatNum,adjNumHead,adjNumOther);
			MakeStatement(patientOther,DateTime.Today.AddDays(-34),0,adjNumOther,adjNumOtherOnly);
			Assert.AreEqual(patientHead.PatNum+"=6.50 "+patientOther.PatNum+"=3.00",RunLateCharges(patientHead,patientOther),"10% of 40 and 25 on the older one; on the other one only what is not counted yet.");
			Assert.AreEqual(0,GetStatementsDue(patientHead,patientOther).Count,"Every item has its late charge.");
			Assert.AreEqual("",RunLateCharges(patientHead,patientOther));
		}

		///<summary>A payment plan's charge whose patient and guarantor are in two families is in both families' lists. It counts once, whichever family has it: on a super family's statement, and on the older one of
		///two families' own statements.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void LateCharge_OfAPlanBetweenTwoFamilies_CountsOnce(bool isSuperFamily) {
			UseLateChargeType();
			Patient patientHead=BPayDb.CreatePatient("PlanGuar"+isSuperFamily);
			Patient patientOther=BPayDb.CreatePatient("PlanPat"+isSuperFamily);
			PayPlan payPlan=PayPlanT.CreatePayPlanNoCharges(patientOther.PatNum,30,DateTime.Today.AddDays(-40),patientHead.PatNum);
			PayPlanCharge make(double principal,double interest,PayPlanChargeType payPlanChargeType) => new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patientOther.PatNum,Guarantor=patientHead.PatNum,
				ChargeDate=DateTime.Today.AddDays(-40),Principal=principal,Interest=interest,ChargeType=payPlanChargeType,Note="",ProvNum=patientOther.PriProv };
			long payPlanChargeNum=PayPlanCharges.Insert(make(30,5,PayPlanChargeType.Debit));
			PayPlanCharges.Insert(make(30,0,PayPlanChargeType.Credit));
			foreach(Patient patient in new[] { patientHead,patientOther }) {
				Assert.AreEqual(35m,new FamilyProdBalances(patient.PatNum).GetAmountForStatementProdIfExists(new StatementProd { ProdType=ProductionType.PayPlanCharge,FKey=payPlanChargeNum }),"It is in both lists.");
				DataCore.NonQ("UPDATE patient SET BalTotal=35 WHERE PatNum="+POut.Long(patient.PatNum));
			}
			if(isSuperFamily) {
				DataCore.NonQ("UPDATE patient SET SuperFamily="+POut.Long(patientHead.PatNum)+" WHERE PatNum IN("+POut.Long(patientHead.PatNum)+","+POut.Long(patientOther.PatNum)+")");
				MakeStatement(patientHead,DateTime.Today.AddDays(-35),patientHead.PatNum,ProductionType.PayPlanCharge,payPlanChargeNum);
				MakeStatement(patientOther,DateTime.Today.AddDays(-34),0,ProductionType.PayPlanCharge,payPlanChargeNum);
			}
			else {
				MakeStatement(patientHead,DateTime.Today.AddDays(-35),0,ProductionType.PayPlanCharge,payPlanChargeNum);
				MakeStatement(patientOther,DateTime.Today.AddDays(-34),0,ProductionType.PayPlanCharge,payPlanChargeNum);
			}
			Assert.AreEqual(patientHead.PatNum+"=3.50",RunLateCharges(patientHead,patientOther));
			Assert.AreEqual("",RunLateCharges(patientHead,patientOther));
		}

		///<summary>A patient who is in another family now: the older statement, of the family before, has the item and can't count it. It counts on the statement of the family that owes it.</summary>
		[TestMethod]
		public void LateCharge_OfAPatientWhoChangedFamilies_CountsForTheFamilyThatOwesIt() {
			UseLateChargeType();
			Patient patientBefore=BPayDb.CreatePatient("FamilyBefore");
			Patient patientNow=BPayDb.CreatePatient("FamilyNow");
			long adjNumBefore=MakeOwed(patientBefore,25).AdjNum;
			long adjNumMoved=MakeOwed(patientNow,40).AdjNum;
			MakeStatement(patientBefore,DateTime.Today.AddDays(-35),0,adjNumBefore,adjNumMoved);
			MakeStatement(patientNow,DateTime.Today.AddDays(-34),0,adjNumMoved);
			Assert.AreEqual(patientBefore.PatNum+"=2.50 "+patientNow.PatNum+"=4.00",RunLateCharges(patientBefore,patientNow));
			Assert.AreEqual("",RunLateCharges(patientBefore,patientNow));
		}

		///<summary>One family's statement is charged as before.</summary>
		[TestMethod]
		public void LateCharge_OfOneFamilysStatement_IsAsBefore() {
			UseLateChargeType();
			Patient patient=BPayDb.CreatePatient("OneFamily");
			MakeStatement(patient,DateTime.Today.AddDays(-35),0,MakeOwed(patient,40).AdjNum,MakeOwed(patient,15).AdjNum);
			Assert.AreEqual(patient.PatNum+"=5.50",RunLateCharges(patient));
			Assert.AreEqual("",RunLateCharges(patient));
		}

		///<summary>Bug 86: an adjustment that got a late charge on an earlier statement keeps it when a later statement, with a procedure on it too, gets one: else the undo of the earlier day would not find its
		///charge any more.</summary>
		[TestMethod]
		public void LateCharge_OfALaterStatement_LeavesTheEarlierOnesItemsAlone() {
			Patient patient=BPayDb.CreatePatient("TwoMonths");
			long statementNum1=MakeStatement(patient,DateTime.Today.AddDays(-65),0,501001);
			long statementNum2=MakeStatement(patient,DateTime.Today.AddDays(-35),0,501001);
			StatementProds.UpdateLateChargeAdjNumForMany(900001,new List<long>(),new List<long> { 501001 },new List<long>(),DateTime.Today.AddDays(-60));
			StatementProds.UpdateLateChargeAdjNumForMany(900002,new List<long> { 501002 },new List<long> { 501001 },new List<long> { 501003 },DateTime.Today);
			Assert.AreEqual("900001 900002",string.Join(" ",new[] { statementNum1,statementNum2 }.Select(x => DataCore.GetScalar("SELECT LateChargeAdjNum FROM statementprod WHERE StatementNum="+POut.Long(x)))));
		}

		[TestMethod]
		public void LateCharge_OfAGuarantorInCollections_TheTransworldLineNamesTheAdjustment() {
			Def defCollections=DefT.CreateDefinition(DefCat.BillingTypes,"Collections"+Guid.NewGuid().ToString("N").Substring(0,6),"C");
			Cache.Refresh(InvalidType.Defs);
			long adjType=Defs.GetPositiveAdjTypes()[0].DefNum;
			Prefs.UpdateLong(PrefName.LateChargeAdjustmentType,adjType);
			Cache.Refresh(InvalidType.Prefs);
			Programs.InsertIfMissing(ProgramName.Transworld,"Transworld");
			DataCore.NonQ("UPDATE program SET Enabled=1 WHERE ProgName='Transworld'");
			Cache.Refresh(InvalidType.Programs);
			long programNum=Programs.GetProgramNum(ProgramName.Transworld);
			foreach((string desc,string value) in new[] { ("SftpServerAddress","sftp.example.com"),("SftpUsername","u"),("SelectedServices","0"),
				(ProgramProperties.PropertyDescs.TransWorld.SyncExcludePosAdjType,adjType.ToString()) })
			{
				ProgramPropertyT.UpdateProgramProperty(ProgramName.Transworld,desc,value);
			}
			try {
				Patient patient=BPayDb.CreatePatient("Tsi");
				DataCore.NonQ("UPDATE patient SET BalTotal=500,BillingType="+POut.Long(Defs.GetDefsForCategory(DefCat.BillingTypes,true).First(x => x.ItemValue.ToLower()=="c").DefNum)
					+" WHERE PatNum="+POut.Long(patient.PatNum));
				TsiTransLogs.Insert(new TsiTransLog { PatNum=patient.PatNum,TransType=TsiTransType.PL,AccountBalance=500,ClientId="",RawMsgText="",TransJson="" });
				List<long> listNone=new List<long>();
				long adjNum1=Adjustments.CreateLateChargeAdjustment(10,DateTime.Today,patient.PriProv,patient.PatNum,DateTime.Today,DateTime.Today,listNone,listNone,listNone);
				long adjNum2=Adjustments.CreateLateChargeAdjustment(12,DateTime.Today,patient.PriProv,patient.PatNum,DateTime.Today,DateTime.Today,listNone,listNone,listNone);
				string lines=string.Join(" ",DataCore.GetTable("SELECT FKey,TransAmt FROM tsitranslog WHERE TransType="+POut.Int((int)TsiTransType.Excluded)+" AND PatNum="
					+POut.Long(patient.PatNum)+" ORDER BY TsiTransLogNum").Rows.Cast<DataRow>().Select(x => x["FKey"]+"="+x["TransAmt"]));
				Assert.AreEqual(adjNum1+"=10 "+adjNum2+"=12",lines);
			}
			finally {
				DataCore.NonQ("UPDATE program SET Enabled=0 WHERE ProgName='Transworld'");
				Cache.Refresh(InvalidType.Programs);
			}
		}
		#endregion Late charges

		#region Deposits
		private static (Payment payment,ClaimPayment claimPayment) NewMoney(Patient patient,long payType) {
			Payment payment=PaymentT.MakePayment(patient.PatNum,80,payType:payType);
			ClaimPayment claimPayment=ClaimPaymentT.CreateClaimPayment(DateTime.Today,120,"77","","","Example Dental",DateTime.Today,
				Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true).First(x => x.ItemValue=="").DefNum,0,0);
			return (payment,claimPayment);
		}

		private static FormDepositEdit OpenDeposit() {
			return new FormDepositEdit(new Deposit { DateDeposit=DateTime.Today,BankAccountInfo="",Memo="",Batch="" }) { IsNew=true };
		}

		private static void Only(FormDepositEdit formDepositEdit,Payment payment,ClaimPayment claimPayment) {
			GridOD gridPat=LedgerWindowRig.Get<GridOD>(formDepositEdit,"gridPat");
			GridOD gridIns=LedgerWindowRig.Get<GridOD>(formDepositEdit,"gridIns");
			gridPat.SetAll(false);
			gridIns.SetAll(false);
			gridPat.SetSelected(LedgerWindowRig.Get<List<Payment>>(formDepositEdit,"_listPaymentsPat").FindIndex(x => x.PayNum==payment.PayNum),true);
			gridIns.SetSelected(LedgerWindowRig.Get<List<ClaimPayment>>(formDepositEdit,"_listClaimPayments").FindIndex(x => x.ClaimPaymentNum==claimPayment.ClaimPaymentNum),true);
			LedgerWindowRig.Call(formDepositEdit,"ComputeAmt");
		}

		private static void SetUpDeposits() {
			Prefs.UpdateString(PrefName.DateDepositsStarted,POut.Date(DateTime.Today.AddDays(-30),false));
			Cache.Refresh(InvalidType.Prefs);
			DataCore.NonQ("UPDATE definition SET ItemValue='' WHERE Category IN("+POut.Int((int)DefCat.PaymentTypes)+","+POut.Int((int)DefCat.InsurancePaymentType)+")");
			Cache.Refresh(InvalidType.Defs);
		}

		///<summary>The insurance payment refuses once (the amount on file was changed while it was put on a deposit): a second Save goes on with the same deposit.</summary>
		[TestMethod]
		public void Deposit_InsurancePaymentRefused_TheNextSaveIsTheSameDeposit() {
			SetUpDeposits();
			Patient patient=BPayDb.CreatePatient("Dep");
			(Payment payment,ClaimPayment claimPayment)=NewMoney(patient,_payType);
			long depositNumBefore=PIn.Long(DataCore.GetScalar("SELECT COALESCE(MAX(DepositNum),0) FROM deposit"));
			//The refusal: the check's amount in the database is another one once the deposit is made (a trigger, as a second computer would).
			DataCore.NonQ("CREATE TRIGGER bledg_refuse AFTER INSERT ON deposit FOR EACH ROW UPDATE claimpayment SET CheckAmt=121,DepositNum=NEW.DepositNum WHERE ClaimPaymentNum="
				+POut.Long(claimPayment.ClaimPaymentNum));
			List<string> listMessages;
			try {
				listMessages=LedgerWindowRig.Run(() => {
					FormDepositEdit formDepositEdit=OpenDeposit();
					LedgerWindowRig.WithOpen(formDepositEdit,() => {
						Only(formDepositEdit,payment,claimPayment);
						LedgerWindowRig.Call(formDepositEdit,"butSave_Click");
						DataCore.NonQ("UPDATE claimpayment SET CheckAmt=120,DepositNum=0 WHERE ClaimPaymentNum="+POut.Long(claimPayment.ClaimPaymentNum));
						LedgerWindowRig.Call(formDepositEdit,"butSave_Click");
					});
				});
			}
			finally {
				DataCore.NonQ("DROP TRIGGER bledg_refuse");
			}
			Assert.AreEqual(1,Count("deposit","DepositNum>"+POut.Long(depositNumBefore)),string.Join("\n",listMessages));
			long depositNum=PIn.Long(DataCore.GetScalar("SELECT MAX(DepositNum) FROM deposit"));
			Assert.AreEqual(depositNum,Payments.GetPayment(payment.PayNum).DepositNum);
			Assert.AreEqual(depositNum,ClaimPayments.GetOne(claimPayment.ClaimPaymentNum).DepositNum);
			Assert.IsTrue(listMessages.Any(x => x.Contains("Example Dental") && x.Contains("Not on it")),"Says which one was not attached.\n"+string.Join("\n",listMessages));
		}

		[TestMethod]
		public void Deposit_AttachesThePayment_AndKeepsWhatAnotherChanged() {
			SetUpDeposits();
			Patient patient=BPayDb.CreatePatient("DepKeep");
			(Payment payment,ClaimPayment claimPayment)=NewMoney(patient,_payType);
			LedgerWindowRig.Run(() => {
				FormDepositEdit formDepositEdit=OpenDeposit();
				LedgerWindowRig.WithOpen(formDepositEdit,() => {
					Only(formDepositEdit,payment,claimPayment);
					DataCore.NonQ("UPDATE payment SET PayNote='Written meanwhile',CheckNum='4711' WHERE PayNum="+POut.Long(payment.PayNum));
					LedgerWindowRig.Call(formDepositEdit,"butSave_Click");
				});
			});
			Payment paymentStored=Payments.GetPayment(payment.PayNum);
			Assert.AreNotEqual(0,paymentStored.DepositNum);
			Assert.AreEqual("Written meanwhile",paymentStored.PayNote);
			Assert.AreEqual("4711",paymentStored.CheckNum);
		}

		[TestMethod]
		public void Deposit_ThePaymentsAmountChangedMeanwhile_NothingIsWritten() {
			SetUpDeposits();
			Patient patient=BPayDb.CreatePatient("DepAmt");
			(Payment payment,ClaimPayment claimPayment)=NewMoney(patient,_payType);
			long countBefore=Count("deposit","1=1");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormDepositEdit formDepositEdit=OpenDeposit();
				LedgerWindowRig.WithOpen(formDepositEdit,() => {
					Only(formDepositEdit,payment,claimPayment);
					DataCore.NonQ("UPDATE payment SET PayAmt=95 WHERE PayNum="+POut.Long(payment.PayNum));
					LedgerWindowRig.Call(formDepositEdit,"butSave_Click");
				});
			});
			Assert.AreEqual(95,Payments.GetPayment(payment.PayNum).PayAmt,0.001,"The other user's amount.");
			Assert.AreEqual(countBefore,Count("deposit","1=1"));
			Assert.IsTrue(listMessages.Any(x => x.Contains("Refresh")),string.Join("\n",listMessages));
		}
		#endregion Deposits

		#region Cards and adjustments
		[TestMethod]
		public void SameLastFour_AnotherYear_IsAnotherCard() {
			Patient patient=BPayDb.CreatePatient("SameToken");
			string token="tok"+Guid.NewGuid().ToString("N");
			foreach(int year in new[] { 2030,2031 }) {
				CreditCards.Insert(new CreditCard { PatNum=patient.PatNum,CCNumberMasked="XXXXXXXXXXXX1111",CCExpiration=new DateTime(year,5,1),PayConnectToken=token,Procedures="",
					CCSource=CreditCardSource.PayConnect });
			}
			Assert.AreEqual(2,CreditCards.GetPayConnectTokenCount(token));
		}

		[TestMethod]
		public void AdjustmentOfZero_ByWhoMayCreateAdjustments_IsSavedWithoutAFalseRefusal() {
			BPayDb.LogInWith(EnumPermType.AdjustmentCreate);
			Prefs.UpdateInt(PrefName.RigorousAdjustments,(int)RigorousAdjustments.DontEnforce);
			Cache.Refresh(InvalidType.Prefs);
			Patient patient=BPayDb.CreatePatient("Zero");
			List<string> listMessages=LedgerWindowRig.Run(() => {
				FormAdjust formAdjust=new FormAdjust(patient,new Adjustment { PatNum=patient.PatNum,ProvNum=patient.PriProv,AdjDate=DateTime.Today,ProcDate=DateTime.Today,DateEntry=DateTime.Today })
					{ IsNew=true };
				LedgerWindowRig.WithOpen(formAdjust,() => {
					LedgerWindowRig.Get<Control>(formAdjust,"textAmount").Text="0";
					object listTypePos=LedgerWindowRig.Get<object>(formAdjust,"listTypePos");
					listTypePos.GetType().GetProperty("SelectedIndex")!.SetValue(listTypePos,0);
					LedgerWindowRig.Call(formAdjust,"butSave_Click");
				});
			});
			Assert.AreEqual(1,Count("adjustment","PatNum="+POut.Long(patient.PatNum)),string.Join("\n",listMessages));
			Assert.IsFalse(listMessages.Any(x => x.Contains("Not authorized")),string.Join("\n",listMessages));
		}
		#endregion Cards and adjustments
	}
}
