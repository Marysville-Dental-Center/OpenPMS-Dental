// The ledger area (docs/specs/api-ledger.md; port note MA-ROUTE-LEDGER): adjustments, payments, refunds, income transfers and deposits. Payment plans are in LedgerPlansActions, charges that come
// by themselves in LedgerChargesActions, saved cards in LedgerCardsActions, Database Maintenance in LedgerMaintenanceActions. No card company is ever called: the start has them all off.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.LedgerWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class LedgerActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Adjustments
			new TrialAction("An adjustment is added",ArrangeFamily,x => AddAdjustment(x,0,form => {
				Type(form,"textAmount","50");
				Pick(form,"listTypePos","Misc Pos Adjustment");
				Type(form,"textNote","Example note");
			})) { Permission=EnumPermType.AdjustmentCreate },
			new TrialAction("A discount is given on a procedure",ArrangeFamily,x => AddAdjustment(x,x.Keys["procedure"],form => {
				Type(form,"textAmount","20");
				Pick(form,"listTypeNeg","Cash Discount");
			})) { Permission=EnumPermType.ProcCompleteAddAdj,DaysAgo=10 },
			new TrialAction("An adjustment's amount and note are changed",ArrangeAdjustment,x => EditAdjustment(x,form => {
				Type(form,"textAmount","75.50");
				Type(form,"textNote","Changed\r\non two lines");
			})) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("An adjustment becomes a discount",ArrangeAdjustment,x => EditAdjustment(x,form => {
				Pick(form,"listTypePos",-1);
				Pick(form,"listTypeNeg","Cash Discount");
			})) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("An adjustment is deleted",ArrangeAdjustment,x => EditAdjustment(x,form => { },"butDelete_Click")) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("An adjustment with a payment on it is deleted",x => {
				ArrangeAdjustment(x);
				NewPayment(x.Keys["patient"],50,adjNum:x.Keys["adjustment"]);
			},x => EditAdjustment(x,form => { },"butDelete_Click")) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("An adjustment is deleted that somebody put a payment on meanwhile",x => {
				ArrangeAdjustment(x);
				x.Keys["payment"]=NewPayment(x.Keys["patient"],50);
			},x => EditAdjustment(x,form => DataCore.NonQ("UPDATE paysplit SET AdjNum="+POut.Long(x.Keys["adjustment"])+" WHERE PayNum="+POut.Long(x.Keys["payment"])),"butDelete_Click")) {
				Permission=EnumPermType.AdjustmentEdit,DaysAgo=2,ChangeBack=x => { } },//only the program deletes it, so only its side has a row to put back
			new TrialAction("An adjustment is saved without a change",ArrangeAdjustment,x => EditAdjustment(x,form => { })) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("An adjustment is saved that somebody changed meanwhile",ArrangeAdjustment,x => EditAdjustment(x,form => {
				DataCore.NonQ("UPDATE adjustment SET AdjNote='From the other desk',SecDateTEdit=NOW()+INTERVAL 1 SECOND WHERE AdjNum="+POut.Long(x.Keys["adjustment"]));
				Type(form,"textAmount","60");
			})) { Permission=EnumPermType.AdjustmentEdit,DaysAgo=2 },
			new TrialAction("Two procedures get an adjustment each",ArrangeTwoProcedures,x => {
				using FormAdjMulti formAdjMulti=new FormAdjMulti(Patients.GetPat(x.Keys["patient"]),new List<long> { x.Keys["procedure"],x.Keys["second"] });
				Show(x,formAdjMulti,form => {
					Pick(form,"listTypeNeg","Cash Discount");
					Type(form,"textAmt","10");
					Press(form,"butAdd_Click");
				});
				CheckSums(x,x.Keys["patient"]);
			}) { Permission=EnumPermType.AdjustmentCreate },
			new TrialAction("Sales tax is added to two procedures",x => {
				ArrangeTwoProcedures(x);
				SetPrefs((PrefName.SalesTaxPercentage,"8.5"));
			},x => InAccount(x,x.Keys["patient"],control => {
				SelectLines(control,"ProcNum",x.Keys["procedure"],x.Keys["second"]);
				ClickMenu(control,"menuItemSalesTax");
			})) { Permission=EnumPermType.AdjustmentCreate },
			new TrialAction("Sales tax is asked for again",x => {
				ArrangeTwoProcedures(x);
				SetPrefs((PrefName.SalesTaxPercentage,"8.5"));
				Adjustments.CreateAdjustmentForSalesTax(OpenPmsDentalBusiness.Procedures.GetOneProc(x.Keys["procedure"],false),true);
			},x => InAccount(x,x.Keys["patient"],control => {
				SelectLines(control,"ProcNum",x.Keys["procedure"],x.Keys["second"]);
				ClickMenu(control,"menuItemSalesTax");
			})) { Permission=EnumPermType.AdjustmentCreate,ChangesNothing="the tax is there" },
			new TrialAction("The note of an old adjustment is changed",x => { },x => {
				Adjustment adjustment=Adjustments.GetOne(x.Keys["adjustment"]);
				using FormAdjust formAdjust=new FormAdjust(Patients.GetPat(adjustment.PatNum)??new Patient(),adjustment);
				Show(x,formAdjust,form => Type(form,"textNote","Note of the trial"));
				ShowAccounts(x,adjustment.PatNum);
			}) { KindsOf="adjustment",User=TrialUser.Administrator },
			#endregion Adjustments

			#region Payments
			new TrialAction("A payment is entered for the oldest procedure",ArrangeTwoProcedures,x => AddPayment(x,x.Keys["patient"],0,form => {
				Pick(form,"listPayType","Cash");
				Type(form,"textAmount","150");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A payment is entered and saved without a split",ArrangeFamily,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","120");
				Type(form,"textCheckNum","1001");
				Type(form,"textBankBranch","99-1234");
				Type(form,"textNote","Paid at the desk");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("One payment pays for two members and leaves some unearned",ArrangeFamily,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","450");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A payment is entered with a split typed by hand",ArrangeFamily,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","35");
				AddSplit(x,form,35);
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A prepayment is entered",ArrangeFamily,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","80");
				Press(form,"butPrePay_Click");
			},"")) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("Planned work is paid ahead",x => {
				ArrangePlanned(x);
				SetPrefs((PrefName.PrePayAllowedForTpProcs,"1"));
			},x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","90");
				OpenPmsDental.UI.TabControl tabControl=Get<OpenPmsDental.UI.TabControl>(form,"tabControlCharges");
				tabControl.SelectedTab=Get<OpenPmsDental.UI.TabPage>(form,"tabPageTreatPlan");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A payment is given up after its splits were made",ArrangeFamily,x => AddPayment(x,x.Keys["patient"],0,form => {
				Type(form,"textAmount","150");
				Press(form,"butPay_Click");
			},"")) { Permission=EnumPermType.PaymentCreate,ChangesNothing="the window is closed without Save" },
			new TrialAction("A payment's type and note are changed",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => {
				Pick(form,"listPayType","Cash");
				Type(form,"textNote","It was cash");
			})) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment's amount is changed",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => {
				Press(form,"butDeleteAllSplits_Click");
				Type(form,"textAmount","130");
				Press(form,"butPay_Click");
			})) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("The amount of a payment's split is changed",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => {
				x.Windows[nameof(FormPaySplitEdit)]=split => {
					Type(split,"textAmount","60");
					Press(split,"butSave_Click");
				};
				DoubleClickSplit(form);
				Type(form,"textAmount","60");
			})) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment's split is changed, but the payment is not saved",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => {
				x.Windows[nameof(FormPaySplitEdit)]=split => {
					Type(split,"textAmount","60");
					Press(split,"butSave_Click");
				};
				DoubleClickSplit(form);
			},"")) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment's day is changed",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => Type(form,"textDate",DateTime.Today.AddDays(-1).ToShortDateString()))) {
				Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment is deleted",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => Press(form,"butDeletePayment_Click"),"")) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment that is on a deposit slip is not deleted",x => {
				ArrangePaid(x);
				x.Keys["deposit"]=NewDeposit(x);
			},x => EditPayment(x,x.Keys["payment"],form => Press(form,"butDeletePayment_Click"),"")) { Permission=EnumPermType.PaymentEdit,DaysAgo=3,ChangesNothing="the window refuses" },
			new TrialAction("A payment is saved that somebody changed meanwhile",ArrangePaid,x => EditPayment(x,x.Keys["payment"],form => {
				DataCore.NonQ("UPDATE payment SET CheckNum='2002',SecDateTEdit=NOW()+INTERVAL 1 SECOND WHERE PayNum="+POut.Long(x.Keys["payment"]));
				Type(form,"textNote","It was cash");
			})) { Permission=EnumPermType.PaymentEdit,DaysAgo=3 },
			new TrialAction("A payment of nothing becomes a transfer without splits",x => {
				ArrangeFamily(x);
				Payment payment=PaymentT.MakePaymentNoSplits(x.Keys["patient"],0,DateTime.Today,payType:CHECK,clinicNum:Rows.CLINIC);
				x.Keys["payment"]=payment.PayNum;
				long provNum=Patients.GetPat(x.Keys["patient"]).PriProv;
				PaySplitT.CreateSplit(Rows.CLINIC,x.Keys["patient"],payment.PayNum,0,DateTime.MinValue,x.Keys["procedure"],provNum,50,0,datePay:DateTime.Today);
				PaySplitT.CreateSplit(Rows.CLINIC,x.Keys["patient"],payment.PayNum,0,DateTime.MinValue,0,provNum,-50,0,datePay:DateTime.Today);
			},x => EditPayment(x,x.Keys["payment"],form => {
				Press(form,"butDeleteAllSplits_Click");
				Get<OpenPmsDental.UI.CheckBox>(form,"checkPayTypeNone").Checked=true;
				Press(form,"checkPayTypeNone_Click");
			})) { Permission=EnumPermType.PaymentEdit },
			Without(new TrialAction("The note of an old payment is changed",x => { },x => {
				Payment payment=Payments.GetPayment(x.Keys["payment"]);
				Family family=Patients.GetFamily(payment.PatNum);
				using FormPayment formPayment=new FormPayment(family.GetPatient(payment.PatNum),family,payment,false) { IsNew=false };
				Show(x,formPayment,form => Type(form,"textNote","Note of the trial"));
				ShowAccounts(x,payment.PatNum);
			}) { KindsOf="payment",User=TrialUser.Administrator },(7001502,PATIENT_GONE)),
			Without(new TrialAction("The payment of an old split is saved again",x => { },x => {
				PaySplit paySplit=PaySplits.GetOne(x.Keys["paysplit"]);
				Payment payment=Payments.GetPayment(paySplit.PayNum);
				Family family=Patients.GetFamily(payment.PatNum);
				using FormPayment formPayment=new FormPayment(family.GetPatient(payment.PatNum),family,payment,false) { IsNew=false };
				Show(x,formPayment,form => Type(form,"textNote","Note of the trial"));
				ShowAccounts(x,payment.PatNum);
			}) { KindsOf="paysplit",User=TrialUser.Administrator },(7001510,PATIENT_GONE),(7001511,PATIENT_GONE),(7001508,"its payment is gone, so no window opens it"),
				(7001509,"it has no payment, so no window opens it")),
			#endregion Payments

			#region Refunds and transfers
			new TrialAction("A payment is refunded",ArrangePaid,x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayment)]=form => Press(form,"butSave_Click");
				SelectLines(control,"PayNum",x.Keys["payment"]);
				ClickMenu(control,"menuItemAddRefund");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A payment is refunded whose splits have the dates of their procedures",x => {
				ArrangePaid(x);
				DataCore.NonQ("UPDATE paysplit SET ProcDate=CURDATE()-INTERVAL 10 DAY WHERE PayNum="+POut.Long(x.Keys["payment"]));
			},x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayment)]=form => Press(form,"butSave_Click");
				SelectLines(control,"PayNum",x.Keys["payment"]);
				ClickMenu(control,"menuItemAddRefund");
			})) { Permission=EnumPermType.PaymentCreate },
			//No card company is asked: what the program notes of its answer is made up, as the terminal's program would give it
			new TrialAction("A card payment is voided whose splits have the dates of their procedures",x => {
				ArrangePaid(x);
				DataCore.NonQ("UPDATE paysplit SET ProcDate=CURDATE()-INTERVAL 10 DAY WHERE PayNum="+POut.Long(x.Keys["payment"]));
				DataCore.NonQ("UPDATE payment SET PaymentSource="+POut.Enum(CreditCardSource.XServer)+",PayNote='XCTRANSACTIONID=15042616' WHERE PayNum="+POut.Long(x.Keys["payment"]));
			},x => EditPayment(x,x.Keys["payment"],form => {
				Payment payment=Get<Payment>(form,"_payment").Clone();
				double amount=payment.PayAmt=Payments.GetPayment(payment.PayNum).PayAmt;//while the window is open its own has none
				Press(form,"StartCard",OpenPmsDentalBusiness.Api.Ledger.CardKinds.Void,CreditCardSource.XServer,(decimal)amount,"",null,"15042616",null,null,false,false);
				Press(form,"InsertVoidPayment",payment,Get<List<PaySplit>>(form,"_listPaySplits"),"","RESULT=SUCCESS\r\nTYPE=Void\r\nXCTRANSACTIONID=15042616\r\nAPPROVEDAMOUNT="
					+amount.ToStringNetFx("F2"),CreditCardSource.XServer,0d);
			},"")) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A refund is given up",ArrangePaid,x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayment)]=form => { };
				SelectLines(control,"PayNum",x.Keys["payment"]);
				ClickMenu(control,"menuItemAddRefund");
			})) { Permission=EnumPermType.PaymentCreate,ChangesNothing="the window is closed without Save" },
			new TrialAction("A payment is refunded because the work was not performed",x => {
				ArrangePaid(x);
				SetPrefs((PrefName.RefundAdjustmentType,POut.Long(MISC_NEG)));
			},x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormAdjMulti)]=form => Press(form,"butSave_Click");
				x.Windows[nameof(FormPayment)]=form => Press(form,"butSave_Click");
				SelectLines(control,"PayNum",x.Keys["payment"]);
				ClickMenu(control,"menuItemAddRefundWorkNotPerformed","menuItemAddRefund");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("Money paid ahead is refunded after the work was completed",x => {
				ArrangePaidAhead(x);
				//The account shows only the part of a payment that is not kept for planned work: 20.00 of it are for work that was done.
				Payment payment=Payments.GetPayment(x.Keys["payment"]);
				PaySplits.Insert(new PaySplit { PayNum=payment.PayNum,PatNum=payment.PatNum,ProcNum=x.Keys["procedure"],ProvNum=Patients.GetPat(payment.PatNum).PriProv,ClinicNum=Rows.CLINIC,
					SplitAmt=20,DatePay=payment.PayDate });
				DataCore.NonQ("UPDATE payment SET PayAmt=110 WHERE PayNum="+POut.Long(payment.PayNum));
			},x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayment)]=form => Press(form,"butSave_Click");
				SelectLines(control,"PayNum",x.Keys["payment"]);
				ClickMenu(control,"menuItemAddRefund");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A payment made ahead is deleted after the work was completed",ArrangePaidAhead,
				x => EditPayment(x,x.Keys["payment"],form => Press(form,"butDeletePayment_Click"),"")) { Permission=EnumPermType.PaymentEdit,DaysAgo=20 },
			new TrialAction("A payment made ahead is lowered after the work was completed",ArrangePaidAhead,x => EditPayment(x,x.Keys["payment"],form => {
				x.Windows[nameof(FormPaySplitEdit)]=split => {
					Type(split,"textAmount","30");
					Press(split,"butSave_Click");
				};
				DoubleClickSplit(form);
				Type(form,"textAmount","30");
			})) { Permission=EnumPermType.PaymentEdit,DaysAgo=20 },
			new TrialAction("Income is transferred from a prepayment",ArrangeUnearned,x => TransferIncome(x,"butTransfer_Click")) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("Income is transferred, the oldest first",ArrangeUnearned,x => TransferIncome(x,"butFIFO_Click")) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("Unearned money is allocated to a procedure",ArrangeUnearned,x => InAccount(x,x.Keys["patient"],control => {
				x.Windows[nameof(FormPayment)]=form => Press(form,"butSave_Click");
				SelectLines(control,"ProcNum",x.Keys["procedure"]);
				ClickMenu(control,"menuItemAllocateUnearned");
			})) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A transfer is made in the payment window",ArrangeUnearned,x => AddPayment(x,x.Keys["patient"],0,form => Press(form,"butPay_Click"),isIncomeTransfer:true)) {
				Permission=EnumPermType.PaymentCreate },
			new TrialAction("A transfer is typed by hand",ArrangeUnearned,x => AddPayment(x,x.Keys["patient"],0,form => {
				Press(form,"butDeleteAllSplits_Click");
				AddSplit(x,form,40);
				AddSplit(x,form,-40,split => {
					OpenPmsDental.UI.ComboBox comboBox=Get<OpenPmsDental.UI.ComboBox>(split,"comboUnearnedTypes");
					comboBox.SetSelectedDefNum(PREPAYMENT);
					Press(split,"comboUnearnedTypes_SelectionChangeCommitted");
				});
			},isIncomeTransfer:true)) { Permission=EnumPermType.PaymentCreate },
			new TrialAction("A transfer is deleted",x => {
				ArrangeUnearned(x);
				Payment payment=PaymentT.MakePaymentNoSplits(x.Keys["patient"],0,DateTime.Today,clinicNum:Rows.CLINIC);
				x.Keys["payment"]=payment.PayNum;
				PaySplitT.CreateSplit(Rows.CLINIC,x.Keys["patient"],payment.PayNum,0,DateTime.MinValue,x.Keys["procedure"],Patients.GetPat(x.Keys["patient"]).PriProv,40,0,datePay:DateTime.Today);
				PaySplitT.CreateSplit(Rows.CLINIC,x.Keys["patient"],payment.PayNum,0,DateTime.MinValue,0,0,-40,PREPAYMENT,datePay:DateTime.Today);
			},x => EditPayment(x,x.Keys["payment"],form => Press(form,"butDeletePayment_Click"),"")) { Permission=EnumPermType.PaymentEdit },
			#endregion Refunds and transfers

			#region Deposits
			new TrialAction("A deposit slip is made of a payment and an insurance check",x => {
				ArrangePaid(x);
				ArrangeCheck(x);
			},x => {
				Deposit deposit=new Deposit { DateDeposit=DateTime.Today,BankAccountInfo="Example Bank 0001" };//as the list of deposits opens it
				using FormDepositEdit formDepositEdit=new FormDepositEdit(deposit) { IsNew=true };
				Show(x,formDepositEdit,form => {
					Type(form,"textDateStart",DateTime.Today.AddDays(-7).ToShortDateString());
					Press(form,"butRefresh_Click");
					SelectRows<Payment>(form,"gridPat","_listPaymentsPat",y => y.PayNum==x.Keys["payment"]);
					SelectRows<ClaimPayment>(form,"gridIns","_listClaimPayments",y => y.ClaimPaymentNum==x.Keys["check"]);
					Press(form,"ComputeAmt");
					Type(form,"textMemo","Example memo");
					Type(form,"textBatch","7");
				});
				SayDeposit(x,deposit.DepositNum);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.DepositSlips },
			new TrialAction("A deposit slip's memo and day are changed",x => {
				ArrangePaid(x);
				x.Keys["deposit"]=NewDeposit(x);
			},x => {
				using FormDepositEdit formDepositEdit=new FormDepositEdit(Deposits.GetOne(x.Keys["deposit"]));
				Show(x,formDepositEdit,form => {
					Type(form,"textMemo","Taken to the bank");
					Type(form,"textDate",DateTime.Today.AddDays(-1).ToShortDateString());
				});
				SayDeposit(x,x.Keys["deposit"]);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.DepositSlips },
			new TrialAction("A deposit slip is deleted",x => {
				ArrangePaid(x);
				x.Keys["deposit"]=NewDeposit(x);
			},x => {
				using FormDepositEdit formDepositEdit=new FormDepositEdit(Deposits.GetOne(x.Keys["deposit"]));
				Show(x,formDepositEdit,form => Press(form,"butDelete_Click"),"");
				CheckSums(x,x.Keys["patient"]);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.DepositSlips },
			new TrialAction("The memo of an old deposit slip is changed",x => { },x => {
				using FormDepositEdit formDepositEdit=new FormDepositEdit(Deposits.GetOne(x.Keys["deposit"]));
				Show(x,formDepositEdit,form => Type(form,"textMemo","Note of the trial"));
			}) { KindsOf="deposit",User=TrialUser.Administrator },
			#endregion Deposits
		};

		///<summary>Money of one family at two desks.</summary>
		public static readonly TrialRace[] Races=new[] {
			new TrialRace("Two payments of one family at once",ArrangeFamily,x => PayInRace(x,"patient","150"),x => PayInRace(x,"member","60"),SayMoney) { Permission=EnumPermType.AccountModule },
			new TrialRace("A payment beside an insurance payment",x => {
				ArrangeFamily(x);
				ArrangeClaim(x);
			},x => PayInRace(x,"patient","150"),x => InRace(x,() => ReceiveClaimWithCheck(x)),SayMoney) { Permission=EnumPermType.AccountModule },
			new TrialRace("An income transfer beside a payment",ArrangeUnearned,x => InRace(x,() => TransferIncome(x,"butTransfer_Click")),x => PayInRace(x,"member","60"),SayMoney) { Permission=EnumPermType.AccountModule },
		};

		#region Rows
		private static void ArrangeTwoProcedures(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["second"]=NewWork(Patients.GetPat(trialContext.Keys["patient"]),"D2391","5",100,daysAgo:4);
		}

		private static void ArrangeAdjustment(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["adjustment"]=NewAdjustment(trialContext.Keys["patient"],50,daysAgo:2);
		}

		private static void ArrangePlanned(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["planned"]=NewWork(Patients.GetPat(trialContext.Keys["patient"]),"D2391","12",90,daysAgo:0,procStat:ProcStat.TP);
		}

		///<summary>A payment of 100.00 on the patient's procedure, three days ago.</summary>
		private static void ArrangePaid(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["payment"]=NewPayment(trialContext.Keys["patient"],100,trialContext.Keys["procedure"],daysAgo:3);
		}

		///<summary>A prepayment of 120.00 that nobody used.</summary>
		private static void ArrangeUnearned(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["payment"]=NewPayment(trialContext.Keys["patient"],120,daysAgo:3,unearnedType:PREPAYMENT);
		}

		///<summary>Work of 90.00 that was paid ahead 20 days ago and completed five days ago: completing it has moved the money onto the work.</summary>
		private static void ArrangePaidAhead(TrialContext trialContext) {
			ArrangePlanned(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			SetPrefs((PrefName.PrePayAllowedForTpProcs,"1"));
			trialContext.Keys["payment"]=PaymentT.MakePayment(patient.PatNum,90,DateTime.Today.AddDays(-20),provNum:patient.PriProv,procNum:trialContext.Keys["planned"],payType:CHECK,
				clinicNum:Rows.CLINIC,unearnedType:PrefC.GetLong(PrefName.TpUnearnedType)).PayNum;
			Procedure procedure=OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys["planned"],true);
			Procedure procedureOld=procedure.Copy();
			procedure.ProcStatus=ProcStat.C;
			procedure.ProcDate=DateTime.Today.AddDays(-5);
			OpenPmsDentalBusiness.Procedures.Update(procedure,procedureOld);
		}

		private static long NewDeposit(TrialContext trialContext) {
			long depositNum=Deposits.Insert(new Deposit { DateDeposit=DateTime.Today.AddDays(-2),Amount=100,BankAccountInfo="Example Bank 0001" });
			DataCore.NonQ("UPDATE payment SET DepositNum="+POut.Long(depositNum)+" WHERE PayNum="+POut.Long(trialContext.Keys["payment"]));
			return depositNum;
		}

		///<summary>A claim of the patient's procedure, sent.</summary>
		private static void ArrangeClaim(TrialContext trialContext) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(patient,"Example Dental");
			insuranceInfo.AddBenefit(BenefitT.CreatePercentForProc(insuranceInfo.PriInsPlan.PlanNum,OpenPmsDentalBusiness.ProcedureCodes.GetCodeNum("D2391"),50));
			trialContext.Keys["claim"]=ClaimT.CreateClaim(new List<Procedure> { OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys["procedure"],false) },insuranceInfo).ClaimNum;
		}

		///<summary>That claim received, with 40.00 paid by a check that is on no deposit slip.</summary>
		private static void ArrangeCheck(TrialContext trialContext) {
			ArrangeClaim(trialContext);
			ReceiveClaimWithCheck(trialContext);
		}

		private static void ReceiveClaimWithCheck(TrialContext trialContext) {
			Claim claim=Claims.GetClaim(trialContext.Keys["claim"]);
			List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaim(claim.ClaimNum);
			listClaimProcs[0].InsPayAmt=40;
			ClaimT.ReceiveClaim(claim,listClaimProcs);
			trialContext.Keys["check"]=ClaimPaymentT.CreateClaimPayment(DateTime.Today,40,"3003","99-1234","","Example Dental",DateTime.Today,
				Defs.GetDefsForCategory(DefCat.InsurancePaymentType,true)[0].DefNum,0,0).ClaimPaymentNum;
			DataCore.NonQ("UPDATE claimpayment SET ClinicNum="+POut.Long(Rows.CLINIC)+" WHERE ClaimPaymentNum="+POut.Long(trialContext.Keys["check"]));
			ClaimPaymentT.AttachClaimProcsToClaimPayment(ClaimProcs.RefreshForClaim(claim.ClaimNum),trialContext.Keys["check"]);
		}
		#endregion Rows

		#region Clicks
		///<summary>The Account module's Adjustment button, with no procedure marked or with one.</summary>
		public static void AddAdjustment(TrialContext trialContext,long procNum,Action<Form> action,string close="butSave_Click") {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			if(procNum!=0 && !Security.IsAuthorized(EnumPermType.ProcCompleteAddAdj,Procedures.GetDateForPermCheck(Procedures.GetOneProc(procNum,false)))) {//as the account does for the procedure that is selected
				return;
			}
			Adjustment adjustment=new Adjustment { DateEntry=DateTime.Today,AdjDate=DateTime.Today,ProcDate=DateTime.Today,ProvNum=patient.PriProv,PatNum=patient.PatNum,ClinicNum=patient.ClinicNum,
				ProcNum=procNum };
			using FormAdjust formAdjust=new FormAdjust(patient,adjustment) { IsNew=true };
			Show(trialContext,formAdjust,action,close);
			trialContext.SayKey("The new adjustment","adjustment",adjustment.AdjNum);
			CheckSums(trialContext,patient.PatNum);
		}

		public static void EditAdjustment(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			Adjustment adjustment=Adjustments.GetOne(trialContext.Keys["adjustment"]);
			using FormAdjust formAdjust=new FormAdjust(Patients.GetPat(adjustment.PatNum),adjustment);
			Show(trialContext,formAdjust,action,close);
			CheckSums(trialContext,adjustment.PatNum);
		}

		///<summary>The Income Transfer Manager.</summary>
		private static void TransferIncome(TrialContext trialContext,string button) {
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			using FormIncomeTransferManage formIncomeTransferManage=new FormIncomeTransferManage(Patients.GetFamily(patient.PatNum),patient);
			Show(trialContext,formIncomeTransferManage,form => Press(form,button),"");
			trialContext.Say("Transfers of the family",Payments.GetTransfers(Patients.GetFamily(patient.PatNum).GetPatNums()).Count);
			CheckSums(trialContext,patient.PatNum);
		}

		private static void SelectRows<T>(Form form,string grid,string list,Func<T,bool> func) {
			List<T> listRows=Get<List<T>>(form,list);
			GridOD gridOD=Get<GridOD>(form,grid);
			gridOD.SetAll(false);
			int index=listRows.FindIndex(x => func(x));
			if(index<0) {
				throw new InvalidOperationException("The deposit slip does not list the payment that was made for it.");
			}
			gridOD.SetSelected(index,true);
		}

		private static void SayDeposit(TrialContext trialContext,long depositNum) {
			trialContext.SayKey("The deposit","deposit",depositNum);
			double amount=Deposits.GetOne(depositNum).Amount;
			double sum=Payments.GetForDeposit(depositNum).Sum(x => x.PayAmt)+ClaimPayments.GetForDeposit(depositNum).Sum(x => x.CheckAmt);
			trialContext.Say("Its amount",amount.ToStringNetFx("F2"));
			if(!CompareDouble.IsEqual(amount,sum)) {
				throw new InvalidOperationException("The deposit slip of "+amount+" has payments of "+sum+".");
			}
		}

		///<summary>A payment for one member, without the words that would name who was first.</summary>
		private static void PayInRace(TrialContext trialContext,string payer,string amount) {
			InRace(trialContext,() => AddPayment(trialContext,trialContext.Keys[payer],0,form => {
				Type(form,"textAmount",amount);
				Press(form,"butPay_Click");
			}));
		}

		///<summary>The first split of the payment: the first click selects it, and the window takes the selected one away for the changed one.</summary>
		private static void DoubleClickSplit(Form form) {
			Get<GridOD>(form,"gridSplits").SetSelected(0,true);
			Press(form,"gridSplits_CellDoubleClick",form,new ODGridClickEventArgs(0,0,MouseButtons.Left));
		}

		///<summary>What the two must agree on: what was paid, what is owed, how many rows, and the sums.</summary>
		private static void SayMoney(TrialContext trialContext) {
			long patNum=trialContext.Keys["patient"];
			List<long> listPatNums=Patients.GetFamily(patNum).GetPatNums();
			string patNums=string.Join(",",listPatNums.Select(x => POut.Long(x)));
			trialContext.Say("Payments",DataCore.GetScalar("SELECT CONCAT(COUNT(*),' of ',COALESCE(SUM(PayAmt),0)) FROM payment WHERE PatNum IN ("+patNums+")"));
			trialContext.Say("Splits",DataCore.GetScalar("SELECT CONCAT(COUNT(*),' of ',COALESCE(SUM(SplitAmt),0)) FROM paysplit WHERE PatNum IN ("+patNums+")"));
			trialContext.Say("Insurance",DataCore.GetScalar("SELECT COALESCE(SUM(InsPayAmt),0) FROM claimproc WHERE PatNum IN ("+patNums+")"));
			CheckSums(trialContext,patNum);
		}
		#endregion Clicks
	}
}
