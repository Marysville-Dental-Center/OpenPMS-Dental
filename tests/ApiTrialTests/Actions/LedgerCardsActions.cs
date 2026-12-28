// The ledger area (docs/specs/api-ledger.md; port note MA-ROUTE-LEDGER): cards on file, the rows of an X-Charge file, payment terminals and a recurring charge that is pending. No card company is
// ever called: the start has them all off, and nothing here charges a card. The numbers are masked ones that no card has.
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
using OpenPmsDentalBusiness.Api.Ledger;
using UnitTestsCore;
using static ApiTrialTests.Actions.LedgerWindows;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class LedgerCardsActions {
		public static readonly TrialAction[] Actions=new[] {
			#region Cards on file
			//A number is never typed: a new card comes from a card company, which is not called here, or is the copy of one on file.
			new TrialAction("A card with a recurring charge is used again for another one",x => {
				ArrangeCard(x);
				DataCore.NonQ("UPDATE creditcard SET ChargeAmt=25,DateStart=CURDATE()-INTERVAL 30 DAY,ChargeFrequency='0|5' WHERE CreditCardNum="+POut.Long(x.Keys["creditcard"]));//the 5th of each month
			},x => ManageCards(x,form => {
				x.Windows[nameof(FormCreditCardEdit)]=card => {
					Type(card,"textAddress","1 First Street");
					Press(card,"butSave_Click");
				};
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"butReuseCard_Click");
			})),
			new TrialAction("A card's day and address are changed",ArrangeCard,x => EditCard(x,form => {
				Type(form,"textExpDate","0931");
				Type(form,"textAddress","2 Second Street");
			})),
			new TrialAction("A card is saved that somebody changed meanwhile",ArrangeCard,x => EditCard(x,form => {
				DataCore.NonQ("UPDATE creditcard SET Address='From the other desk' WHERE CreditCardNum="+POut.Long(x.Keys["creditcard"]));
				Type(form,"textZip","97302");
			})),
			new TrialAction("A card is deleted",ArrangeCard,x => EditCard(x,form => { },"butDelete_Click")),
			new TrialAction("A card that a payment plan charges is deleted",x => {
				ArrangeCard(x);
				PayPlan payPlan=PayPlanT.CreatePayPlanWithCredits(x.Keys["patient"],50,DateTime.Today.AddMonths(-2),Patients.GetPat(x.Keys["patient"]).PriProv,
					new List<Procedure> { OpenPmsDentalBusiness.Procedures.GetOneProc(x.Keys["procedure"],false) },clinicNum:Rows.CLINIC);
				DataCore.NonQ("UPDATE creditcard SET PayPlanNum="+POut.Long(payPlan.PayPlanNum)+",ChargeAmt=50 WHERE CreditCardNum="+POut.Long(x.Keys["creditcard"]));
			},x => EditCard(x,form => { },"butDelete_Click")),
			new TrialAction("The first card goes down in the list",ArrangeTwoCards,x => ManageCards(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"butDown_Click");
			})),
			new TrialAction("The second card goes up in the list",ArrangeTwoCards,x => ManageCards(x,form => {
				Get<GridOD>(form,"gridMain").SetSelected(1,true);
				Press(form,"butUp_Click");
			})),
			new TrialAction("A card is moved to another patient",x => {
				ArrangeTwoCards(x);
				CreditCardT.CreateCard(x.Keys["member"],0,DateTime.MinValue,0);
			},x => ManageCards(x,form => {
				x.Windows[nameof(FrmPatientSelect)]=select => {
					FrmPatientSelect frmPatientSelect=(FrmPatientSelect)GetWindow(select);
					frmPatientSelect.PatNumSelected=x.Keys["member"];
					frmPatientSelect.IsDialogOK=true;
				};
				Get<GridOD>(form,"gridMain").SetSelected(0,true);
				Press(form,"butMoveTo_Click");
			})),
			new TrialAction("The usual procedures are set for all cards",x => {
				ArrangeTwoCards(x);
				DataCore.NonQ("UPDATE creditcard SET ExcludeProcSync=1 WHERE CreditCardNum="+POut.Long(x.Keys["second"]));
				SetPrefs((PrefName.DefaultCCProcs,"D1110,D0120"));
			},x => {
				using FormDefaultCCProcs formDefaultCCProcs=new FormDefaultCCProcs();
				Show(x,formDefaultCCProcs,form => Press(form,"butSync_Click"),"");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The address of an old card is changed",x => { },x => EditCard(x,form => Type(form,"textAddress","3 Third Street"))) {
				KindsOf="creditcard",User=TrialUser.Administrator },
			#endregion Cards on file

			#region What came from card companies
			new TrialAction("The rows of an X-Charge file are read",x => {
				ArrangeFamily(x);
				XChargeTransactions.Insert(MakeXCharge(x,"1",20));
			},x => {
				List<XChargeTransaction> listXChargeTransactions=new List<XChargeTransaction> { MakeXCharge(x,"1",20),MakeXCharge(x,"2",35.5),MakeXCharge(x,"3",-10) };
				if(LedgerCalls.IsOn()) {
					CreditCardSaves.ImportXChargeTransactions(listXChargeTransactions);
					return;
				}
				foreach(XChargeTransaction xChargeTransaction in listXChargeTransactions) {//FormXChargeReconcile.butImport_Click, after the file is chosen
					XChargeTransaction? xChargeTransactionStored=XChargeTransactions.GetOneMatch(xChargeTransaction.BatchNum,xChargeTransaction.ItemNum,xChargeTransaction.PatNum,
						xChargeTransaction.TransactionDateTime,xChargeTransaction.TransType);
					if(xChargeTransactionStored!=null) {
						XChargeTransactions.Delete(xChargeTransactionStored.XChargeTransactionNum);
					}
					XChargeTransactions.Insert(xChargeTransaction);
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A pending recurring charge is deleted",x => ArrangeRecurring(x,RecurringChargeStatus.NotYetCharged),DeletePending) { User=TrialUser.Administrator,Permission=EnumPermType.PaymentCreate },
			new TrialAction("A recurring charge that went through meanwhile is not deleted",x => ArrangeRecurring(x,RecurringChargeStatus.NotYetCharged),x => {
				DataCore.NonQ("UPDATE recurringcharge SET ChargeStatus="+POut.Int((int)RecurringChargeStatus.ChargeSuccessful)+" WHERE RecurringChargeNum="+POut.Long(x.Keys["recurringcharge"]));
				x.Say("Deleted",RecurringCharges.DeletePending(x.Keys["recurringcharge"]));
			}) { User=TrialUser.Administrator,Permission=EnumPermType.PaymentCreate },
			#endregion What came from card companies

			#region Payment terminals
			new TrialAction("A payment terminal is added",x => { },x => EditTerminal(x,null,form => {
				Type(form,"textName","Front desk");
				Type(form,"textId","EXAMPLE-01");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A payment terminal is changed",ArrangeTerminal,x => EditTerminal(x,GetTerminal(x),form => Type(form,"textName","Second desk"))) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("A payment terminal is deleted",ArrangeTerminal,x => EditTerminal(x,GetTerminal(x),form => { },"butDelete_Click")) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			#endregion Payment terminals
		};

		#region Rows
		private static void ArrangeCard(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			trialContext.Keys["creditcard"]=CreditCardT.CreateCard(trialContext.Keys["patient"],0,DateTime.MinValue,0).CreditCardNum;
		}

		private static void ArrangeTwoCards(TrialContext trialContext) {
			ArrangeCard(trialContext);
			trialContext.Keys["second"]=CreditCardT.CreateCard(trialContext.Keys["patient"],0,DateTime.MinValue,0).CreditCardNum;
			DataCore.NonQ("UPDATE creditcard SET ItemOrder=1,CCNumberMasked='XXXXXXXXXXXX5678' WHERE CreditCardNum="+POut.Long(trialContext.Keys["second"]));
		}

		private static void ArrangeRecurring(TrialContext trialContext,RecurringChargeStatus recurringChargeStatus) {
			ArrangeCard(trialContext);
			trialContext.Keys["recurringcharge"]=RecurringChargeT.CreateRecurringCharge(trialContext.Keys["patient"],recurringChargeStatus,50,trialContext.Keys["creditcard"]).RecurringChargeNum;
			DataCore.NonQ("UPDATE recurringcharge SET ClinicNum="+POut.Long(Rows.CLINIC)+" WHERE RecurringChargeNum="+POut.Long(trialContext.Keys["recurringcharge"]));
		}

		private static XChargeTransaction MakeXCharge(TrialContext trialContext,string item,double amount) {
			return new XChargeTransaction { TransType="CCPurchase",Amount=amount,CCEntry="Keyed",PatNum=trialContext.Keys["patient"],Result="APPROVED",ClerkID="EXAMPLE",ResultCode="000",Expiration="0830",
				CCType="VISA",CreditCardNum="XXXXXXXXXXXX1234",BatchNum="7",ItemNum=item,ApprCode="000001",TransactionDateTime=DateTime.Today.AddDays(-1).AddHours(10),BatchTotal=45.5 };
		}

		private static void ArrangeTerminal(TrialContext trialContext) {
			PayTerminal payTerminal=new PayTerminal { Name="Example desk",TerminalID="EXAMPLE-02",ClinicNum=Rows.CLINIC,CCIntegration="" };
			trialContext.Keys["terminal"]=PayTerminals.Insert(payTerminal);
		}

		private static PayTerminal GetTerminal(TrialContext trialContext) {
			return OpenPmsDentalBusiness.Crud.PayTerminalCrud.SelectOne(trialContext.Keys["terminal"]);
		}
		#endregion Rows

		#region Clicks
		private static void EditCard(TrialContext trialContext,Action<Form> action,string close="butSave_Click") {
			CreditCard creditCard=CreditCards.GetOne(trialContext.Keys["creditcard"]);
			trialContext.Keys["patient"]=creditCard.PatNum;
			using FormCreditCardEdit formCreditCardEdit=new FormCreditCardEdit(Patients.GetPat(creditCard.PatNum)) { CreditCardCur=creditCard };
			Show(trialContext,formCreditCardEdit,action,close);
			SayCards(trialContext,"patient");
		}

		private static void ManageCards(TrialContext trialContext,Action<Form> action) {
			using FormCreditCardManage formCreditCardManage=new FormCreditCardManage(Patients.GetPat(trialContext.Keys["patient"]));
			Show(trialContext,formCreditCardManage,action,"");
			SayCards(trialContext,"patient");
			SayCards(trialContext,"member");
		}

		///<summary>As the lists of cards show them.</summary>
		private static void SayCards(TrialContext trialContext,string patient) {
			trialContext.Say("Cards of the "+patient,string.Join(", ",CreditCards.RefreshAll(trialContext.Keys[patient]).OrderBy(x => x.ItemOrder).ThenBy(x => x.CCNumberMasked).Select(x => x.CCNumberMasked)));
		}

		///<summary>Delete Pending of the recurring charges' history.</summary>
		private static void DeletePending(TrialContext trialContext) {
			using FormRecurringChargesHistory formRecurringChargesHistory=new FormRecurringChargesHistory();
			Show(trialContext,formRecurringChargesHistory,form => {
				Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
				Press(form,"butRefresh_Click");
				GridOD gridOD=Get<GridOD>(form,"gridMain");
				int index=gridOD.ListGridRows.ToList().FindIndex(x => ((RecurringCharge)x.Tag).RecurringChargeNum==trialContext.Keys["recurringcharge"]);
				if(index<0) {
					throw new InvalidOperationException("The window does not list the recurring charge.");
				}
				gridOD.SetSelected(index,true);
				Press(form,"menuItemDeletePending_Click");
			},"");
		}

		private static void EditTerminal(TrialContext trialContext,PayTerminal? payTerminal,Action<Form> action,string close="butSave_Click") {
			using FormPayTerminalEdit formPayTerminalEdit=new FormPayTerminalEdit(payTerminal,"",Rows.CLINIC);
			Show(trialContext,formPayTerminalEdit,action,close);
		}
		#endregion Clicks
	}
}
