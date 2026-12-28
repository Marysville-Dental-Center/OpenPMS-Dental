// The ledger's checks of Database Maintenance, and its two tools beside the checks (docs/specs/api-ledger.md): each check fixes the old rows of the start that it finds, and one it is given here.
// They come last in the list, because they put right what the other actions need wrong. After them only the aging of a guarantor who has another guarantor (LEDGER 46), whom an aging of all
// families in a later action would meet again.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.Actions.LedgerWindows;

namespace ApiTrialTests.Actions {
	public static class LedgerMaintenanceActions {
		///<summary>A key that no table has.</summary>
		private const string GONE="6999999";

		public static readonly TrialAction[] Actions=new[] {
			Make(nameof(DatabaseMaintenances.InsPayPlanWithNonZeroGuarantor),"UPDATE payplan SET PlanNum=1 WHERE PayPlanNum={payplan}"),
			Make(nameof(DatabaseMaintenances.InsPayPlanWithPatientPayments),"UPDATE payplan SET PlanNum=1,Guarantor=0 WHERE PayPlanNum={payplan}","UPDATE paysplit SET PayPlanNum={payplan} WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaymentDetachMissingDeposit),"UPDATE payment SET DepositNum="+GONE+" WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaymentMissingPaySplit),"DELETE FROM paysplit WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PayPlanChargeWithInvalidPayPlanNum),"UPDATE payplancharge SET PayPlanNum="+GONE+" WHERE PayPlanNum={payplan}",
				"UPDATE creditcard SET PayPlanNum="+GONE+" WHERE CreditCardNum={creditcard}"),
			Make(nameof(DatabaseMaintenances.PaySplitAttachedToDeletedProc),"UPDATE procedurelog SET ProcStatus=6 WHERE ProcNum={procedure}"),
			Make(nameof(DatabaseMaintenances.PaySplitAttachedToItself),"UPDATE paysplit SET FSplitNum=SplitNum WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaySplitTransfersWithNoUnearnedType),"UPDATE paysplit SET FSplitNum=(SELECT s.SplitNum FROM (SELECT SplitNum FROM paysplit WHERE PayNum={prepayment}) s) WHERE PayNum={transfer} AND SplitAmt<0"),
			Make(nameof(DatabaseMaintenances.PaySplitUnearnedAttachedToCompletedProcedures),"UPDATE paysplit SET ProcNum={procedureMember} WHERE PayNum={prepayment}"),
			Make(nameof(DatabaseMaintenances.PaySplitWithInvalidPayNum),"DELETE FROM payment WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaySplitWithInvalidPayPlanChargeNum),"UPDATE paysplit SET PayPlanChargeNum="+GONE+" WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaySplitWithInvalidPayPlanNum),"UPDATE paysplit SET PayPlanNum="+GONE+" WHERE PayNum={payment}"),
			Make(nameof(DatabaseMaintenances.PaymentIncomeTransferIssues),"UPDATE payment SET PayType=69 WHERE PayNum={transfer}"),
			new TrialAction("Database Maintenance takes payments off plans of the wrong kind",x => {
				Arrange(x);
				Run(x,"UPDATE payplan SET PlanNum=1,Guarantor=0 WHERE PayPlanNum={payplan}");
				Run(x,"UPDATE paysplit SET PayPlanNum={payplan} WHERE PayNum={payment}");
			},x => {
				x.Say("The window's text",DatabaseMaintenances.DetachInvalidPaymentPlanPayments());
				ShowAccounts(x,x.Keys["patient"],7001701,7001702);
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("Database Maintenance moves income transfers to the day of the conversion",Arrange,
				x => {
					x.Say("The window's text",DatabaseMaintenances.FixConversionPaymentDates(new List<long> { x.Keys["transfer"] },DateTime.Today.AddDays(-5)));
					ShowAccounts(x,x.Keys["patient"]);
				}) {
				User=TrialUser.Administrator,Permission=EnumPermType.Setup },

			#region A guarantor who has another guarantor
			new TrialAction("All families are aged, one with a guarantor who has another guarantor",x => {
				ArrangeGuarantors(x,balA:0,balB:0);
				SetPrefs((PrefName.DateLastAging,POut.Date(DateTime.Today.AddDays(-1),false)));
			},x => LedgerServedBefore.Do(() => {
				using FormFinanceCharges formFinanceCharges=new FormFinanceCharges();//it ages when it opens
				Show(x,formFinanceCharges,form => { },"");
			})) { User=TrialUser.Administrator,Permission=EnumPermType.Setup },
			new TrialAction("The account of a patient is shown whose guarantor has another guarantor",x => ArrangeGuarantors(x,balA:50,balB:0),x => SayAccount(x,"dependant")),
			new TrialAction("The account of a guarantor is shown who is the guarantor of another guarantor",x => ArrangeGuarantors(x,balA:0,balB:200),x => SayAccount(x,"patient")),
			new TrialAction("Two families are aged, one with a guarantor who has another guarantor",x => {
				ArrangeGuarantors(x,balA:0,balB:200);
				Patient patientOther=Rows.NewPatient(fName:"Lee");
				x.Keys["other"]=patientOther.PatNum;
				NewWork(patientOther,"D2391","3",200);
			},x => {
				StatementRunL.UpdateAging(null,new List<long> { x.Keys["patient"],x.Keys["other"] });//as the windows of an insurance payment for several patients do
				x.Say("Aged","2 families");
			}) { User=TrialUser.Administrator,Permission=EnumPermType.InsPayCreate },
			#endregion A guarantor who has another guarantor
		};

		///<summary>The dependant's guarantor is the member, whose guarantor is the patient. Each has work of 200.00. balA and balB: what the last aging stored for the dependant and the member.</summary>
		private static void ArrangeGuarantors(TrialContext trialContext,double balA,double balB) {
			ArrangeFamily(trialContext);
			Patient patient=Rows.NewPatient(fName:"Sam",guarantor:trialContext.Keys["member"]);
			trialContext.Keys["dependant"]=patient.PatNum;
			NewWork(patient,"D2391","3",200);
			foreach(string shown in new[] { "patient","dependant" }) {//as before a last aging: the account stores what each owes, and only that is the program's in every build
				AccountModules.GetAll(trialContext.Keys[shown],DateTime.MinValue,DateTime.MaxValue,false,false,false,false,false,false);
			}
			foreach((string key,double bal) in new[] { ("dependant",balA),("member",balB) }) {
				DataCore.NonQ("UPDATE patient SET BalTotal="+POut.Double(bal)+",Bal_0_30="+POut.Double(bal)+" WHERE PatNum="+POut.Long(trialContext.Keys[key]));
			}
		}

		private static void SayAccount(TrialContext trialContext,string key) {
			AccountModules.LoadData loadData=AccountModules.GetAll(trialContext.Keys[key],DateTime.MinValue,DateTime.MaxValue,false,false,false,false,false,false);
			trialContext.Say("Lines of the account",loadData.DataSetMain.Tables.Cast<System.Data.DataTable>().Where(x => x.TableName.StartsWith("account",StringComparison.Ordinal)).Sum(x => x.Rows.Count));
		}

		///<summary>arrayCommands: what makes the wrong row; {payment} is the key of that row.</summary>
		private static TrialAction Make(string check,params string[] arrayCommands) {
			return new TrialAction("Database Maintenance fixes "+check,x => {
				Arrange(x);
				foreach(string command in arrayCommands) {
					Run(x,command);
				}
			},x => {
				MethodInfo methodInfo=typeof(DatabaseMaintenances).GetMethod(check)!;
				try {
					x.Say("The window's text",methodInfo.Invoke(null,methodInfo.GetParameters().Length==2 ? new object[] { true,DbmMode.Fix } : new object[] { true,DbmMode.Fix,0L }));
				}
				catch(TargetInvocationException ex) when(ex.InnerException!=null) {
					ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
				}
			}) { User=TrialUser.Administrator,Permission=EnumPermType.Setup };
		}

		private static void Run(TrialContext trialContext,string command) {
			DataCore.NonQ(trialContext.Keys.Aggregate(command,(x,key) => x.Replace("{"+key.Key+"}",POut.Long(key.Value))));
		}

		///<summary>A payment of 100.00 on the patient's procedure, a prepayment of 120.00, a transfer of 40.00 from it, a payment plan for the procedure and a card.</summary>
		private static void Arrange(TrialContext trialContext) {
			ArrangeFamily(trialContext);
			Patient patient=Patients.GetPat(trialContext.Keys["patient"]);
			trialContext.Keys["payment"]=NewPayment(patient.PatNum,100,trialContext.Keys["procedure"],daysAgo:3);
			trialContext.Keys["prepayment"]=NewPayment(patient.PatNum,120,daysAgo:3,unearnedType:PREPAYMENT);
			long payNum=PaymentT.MakePaymentNoSplits(patient.PatNum,0,DateTime.Today,clinicNum:Rows.CLINIC).PayNum;
			trialContext.Keys["transfer"]=payNum;
			PaySplitT.CreateSplit(Rows.CLINIC,patient.PatNum,payNum,0,DateTime.MinValue,trialContext.Keys["procedure"],patient.PriProv,40,0,datePay:DateTime.Today);
			PaySplitT.CreateSplit(Rows.CLINIC,patient.PatNum,payNum,0,DateTime.MinValue,0,0,-40,0,datePay:DateTime.Today);
			trialContext.Keys["payplan"]=PayPlanT.CreatePayPlanWithCredits(patient.PatNum,50,DateTime.Today.AddMonths(-2),patient.PriProv,
				new List<Procedure> { OpenPmsDentalBusiness.Procedures.GetOneProc(trialContext.Keys["procedure"],false) },clinicNum:Rows.CLINIC).PayPlanNum;
			trialContext.Keys["creditcard"]=CreditCardT.CreateCard(patient.PatNum,0,DateTime.MinValue,0).CreditCardNum;
		}
	}
}
