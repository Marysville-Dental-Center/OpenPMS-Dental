// What the actions of the ledger and of accounting share: the family they stand on, the windows as the Account module opens them, and the sums that must agree by themselves after each action that
// moves money (docs/specs/api-ledger.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using UnitTestsCore;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	internal static class LedgerWindows {
		///<summary>Two of the start's types of payment, and the unearned type of prepayments.</summary>
		public const long CHECK=69;
		public const long CASH=70;
		public const long PREPAYMENT=283;
		public const long MISC_NEG=1;
		public const long MISC_POS=2;

		#region Rows
		///<summary>A guarantor, a member, and a completed procedure of 200.00 of each, ten days ago.</summary>
		public static void ArrangeFamily(TrialContext trialContext) {
			SetPrefs((PrefName.PayPlansVersion,"1"));//as a new practice; an action that needs another sets it after this
			Patient patient=Rows.NewPatient();
			Patient patientMember=Rows.NewPatient(fName:"Kim",guarantor:patient.PatNum);
			trialContext.Keys["patient"]=patient.PatNum;
			trialContext.Keys["member"]=patientMember.PatNum;
			trialContext.Keys["procedure"]=NewWork(patient,"D2391","3",200);
			trialContext.Keys["procedureMember"]=NewWork(patientMember,"D2391","14",200);
		}

		public static long NewWork(Patient patient,string code,string tooth,double fee,int daysAgo=10,ProcStat procStat=ProcStat.C) {
			return ProcedureT.CreateProcedure(patient,code,procStat,tooth,fee,DateTime.Today.AddDays(-daysAgo),provNum:patient.PriProv,clinicNum:Rows.CLINIC).ProcNum;
		}

		///<summary>A payment with one split on a procedure, or on nothing.</summary>
		public static long NewPayment(long patNum,double amount,long procNum=0,int daysAgo=0,long payType=CHECK,long unearnedType=0,long adjNum=0) {
			return PaymentT.MakePayment(patNum,amount,DateTime.Today.AddDays(-daysAgo),provNum:unearnedType==0 ? Patients.GetPat(patNum).PriProv : 0,procNum:procNum,payType:payType,
				clinicNum:Rows.CLINIC,unearnedType:unearnedType,adjNum:adjNum).PayNum;
		}

		public static long NewAdjustment(long patNum,double amount,int daysAgo=0,long procNum=0,long adjType=0) {
			return AdjustmentT.MakeAdjustment(patNum,amount,DateTime.Today.AddDays(-daysAgo),DateTime.Today.AddDays(-daysAgo),procNum,Patients.GetPat(patNum).PriProv,
				adjType==0 ? (amount<0 ? MISC_NEG : MISC_POS) : adjType,Rows.CLINIC).AdjNum;
		}

		///<summary>Settings that the action stands on. They stay for the actions after it, so each action names its own.</summary>
		public static void SetPrefs(params (PrefName,string)[] arrayPrefs) {
			RoutedConnection.Arrange(() => {//also in the middle of an action it isn't the action's: no save of a setting, which the audit trail would have
				foreach((PrefName prefName,string value) in arrayPrefs) {
					Prefs.UpdateRaw(prefName.ToString(),value);
				}
			});
			Prefs.RefreshCache();
		}
		#endregion Rows

		///<summary>The action without the old rows whose key is here, with the reason why staff cannot do it on them.</summary>
		public static TrialAction Without(TrialAction trialAction,params (long Key,string Reason)[] arrayRows) {
			foreach((long key,string reason) in arrayRows) {
				trialAction.RowsLeftOut.Add(key,reason);
			}
			return trialAction;
		}

		#region Changed back
		///<summary>What an action of the ledger changes or deletes: the rows of the family, and the deposit.</summary>
		private const string OF_FAMILY="PatNum IN (SELECT PatNum FROM patient WHERE Guarantor={patient})";
		///<summary>In Kept: whether the action has an old row of the start, whose account has faults on purpose.</summary>
		private const string OLD="is an old row";
		///<summary>In Kept while one of two actions at once goes: what is owed then has the other one or not. SayAfter looks at the sums when both have ended.</summary>
		private const string RACE="is one of two at once";
		///<summary>Whoever sees the account ages it: the account that an action shows afterwards needs no right of the action.</summary>
		private static readonly string[] _arrayAging=new[] { "updateAccountAging","updateFamiliesAging","runAging" };
		public const string PATIENT_GONE="its patient is gone, so no account lists it";
		private static readonly (string Table,string Where)[] _arrayRowsLedger=new[] { ("adjustment",OF_FAMILY),("payment",OF_FAMILY),("paysplit",OF_FAMILY),("payplan",OF_FAMILY),
			("payplancharge",OF_FAMILY),("payplanlink","PayPlanNum={payplan}"),("creditcard",OF_FAMILY),("repeatcharge",OF_FAMILY),("recurringcharge",OF_FAMILY),
			("statementprod","StatementNum={statement}"),("deposit","DepositNum={deposit}"),("payterminal","PayTerminalNum={terminal}") };
		private static readonly (string Table,string Where)[] _arrayRowsAccounting=new[] { ("account","AccountNum={account}"),("transaction","TransactionNum={transaction}"),
			("journalentry","TransactionNum={transaction}"),("reconcile","ReconcileNum={reconcile}"),("transactioninvoice","TransactionInvoiceNum={transactioninvoice}"),
			("deposit","DepositNum={deposit}") };

		///<summary>The action with ChangeBack: its rows as Arrange left them, to the second. The rights to change and delete are asked for the row's own date, or only when a value changes: who may
		///not do it has to be refused for that, and not because the row is gone or has the values already. An action that names no permission has the one of the module it happens in.</summary>
		public static TrialAction WithChangeBack(TrialAction trialAction) {
			return WithChangeBack(trialAction,EnumPermType.AccountModule,_arrayRowsLedger);
		}

		public static TrialAction WithChangeBackOfAccounting(TrialAction trialAction) {
			return WithChangeBack(trialAction,EnumPermType.Accounting,_arrayRowsAccounting);
		}

		private static TrialAction WithChangeBack(TrialAction trialAction,EnumPermType permTypeModule,(string Table,string Where)[] arrayRows) {
			string[] arrayOpen=permTypeModule==EnumPermType.AccountModule ? trialAction.OpenToAnybody.Concat(_arrayAging).ToArray() : trialAction.OpenToAnybody.ToArray();
			if(trialAction.ChangeBack!=null || trialAction.Name.StartsWith("Database Maintenance",StringComparison.Ordinal)) {
				trialAction.OpenToAnybody=arrayOpen;
				return trialAction;
			}
			TrialAction trialActionNew=new TrialAction(trialAction.Name,x => {
				trialAction.Arrange(x);
				x.Kept[OLD]=trialAction.KindsOf!="";
				Keep(x,trialAction.KindsOf=="" ? arrayRows : new[] { (trialAction.KindsOf,"{key}={"+trialAction.KindsOf+"}") });
			},trialAction.Act) { KindsOf=trialAction.KindsOf,User=trialAction.User,Permission=trialAction.Permission==EnumPermType.None ? permTypeModule : trialAction.Permission,
				DaysAgo=trialAction.DaysAgo,Read=trialAction.Read,Between=trialAction.Between,ChangesNothing=trialAction.ChangesNothing,ChangeBack=PutBack,
				OpenToAnybody=arrayOpen };
			foreach(KeyValuePair<long,string> rowLeftOut in trialAction.RowsLeftOut) {
				trialActionNew.RowsLeftOut.Add(rowLeftOut.Key,rowLeftOut.Value);
			}
			return trialActionNew;
		}

		private static void Keep(TrialContext trialContext,(string Table,string Where)[] arrayRows) {
			List<(string Delete,string Insert)> listCommands=new List<(string Delete,string Insert)>();
			foreach((string table,string whereKeys) in arrayRows) {
				string where=trialContext.Keys.Aggregate(whereKeys,(x,key) => x.Replace("{"+key.Key+"}",POut.Long(key.Value)));
				string[] arrayColumns=DataCore.GetTable("SHOW COLUMNS FROM "+table).Rows.Cast<DataRow>().Select(x => "`"+x["Field"]+"`").ToArray();
				where=where.Replace("{key}",arrayColumns[0]);//the first column is the table's key
				if(where.Contains('{')) {
					continue;//the action has none
				}
				string values=string.Join(",",DataCore.GetTable("SELECT CONCAT('(',CONCAT_WS(',',"+string.Join(",",arrayColumns.Select(x => "QUOTE("+x+")"))+"),')') Line FROM "+table+" WHERE "+where)
					.Rows.Cast<DataRow>().Select(x => x["Line"].ToString()));
				listCommands.Add(("DELETE FROM "+table+" WHERE "+where,values=="" ? "" : "INSERT INTO "+table+" ("+string.Join(",",arrayColumns)+") VALUES "+values));
			}
			trialContext.Kept["rows"]=listCommands;
		}

		private static void PutBack(TrialContext trialContext) {
			foreach((string delete,string insert) in (List<(string Delete,string Insert)>)trialContext.Kept["rows"]) {
				DataCore.NonQ(delete);
				if(insert!="") {
					DataCore.NonQ(insert);
				}
			}
		}
		#endregion Changed back

		#region Windows
		///<summary>Opens the window as the program does, does the action in it and presses the button. "" closes it without.</summary>
		public static DialogResult Show(TrialContext trialContext,Form form,Action<Form> action,string close="butSave_Click") {
			trialContext.Windows[form.GetType().Name]=x => {
				action(x);
				if(close!="") {
					Press(x,close);
				}
			};
			DialogResult dialogResult=form.ShowDialog();
			trialContext.Say("Closed with",dialogResult);
			return dialogResult;
		}

		public static void Pick(Form form,string list,int index) {
			Get<OpenPmsDental.UI.ListBox>(form,list).SelectedIndex=index;
		}

		///<summary>The row of a list by its text.</summary>
		public static void Pick(Form form,string list,string text) {
			OpenPmsDental.UI.ListBox listBox=Get<OpenPmsDental.UI.ListBox>(form,list);
			for(int i=0;i<listBox.Items.Count;i++) {
				if(listBox.Items.GetTextShowingAt(i)==text) {
					listBox.SelectedIndex=i;
					return;
				}
			}
			throw new ControlIsOffException(text+" is not in "+list);
		}

		///<summary>The Account module's Payment button (ControlAccount.toolBarButPay_Click).</summary>
		public static void AddPayment(TrialContext trialContext,long patNum,double amount,Action<Form> action,string close="butSave_Click",bool isIncomeTransfer=false,double unearnedAmt=0,
			List<AccountEntry>? listPayFirst=null)
		{
			Patient patient=Patients.GetPat(patNum);
			Payment payment=new Payment { PayDate=DateTime.Today,PatNum=patNum,ClinicNum=patient.ClinicNum,DateEntry=DateTime.Today,PayType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum,
				PaymentSource=CreditCardSource.None,ProcessStatus=ProcessStat.OfficeProcessed,PayAmt=amount };
			using FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patNum),payment,false) { IsNew=true,IsIncomeTransfer=isIncomeTransfer };
			formPayment.UnearnedAmt=unearnedAmt;
			formPayment.ListAccountEntriesPayFirst=listPayFirst??new List<AccountEntry>();
			Payments.InsertForWindow(payment);
			Show(trialContext,formPayment,action,close);
			SayPayment(trialContext,payment.PayNum);
			CheckSums(trialContext,patNum);
		}

		///<summary>A payment double-clicked in the account.</summary>
		public static void EditPayment(TrialContext trialContext,long payNum,Action<Form> action,string close="butSave_Click") {
			Payment payment=Payments.GetPayment(payNum);
			Patient patient=Patients.GetPat(payment.PatNum);
			using FormPayment formPayment=new FormPayment(patient,Patients.GetFamily(patient.PatNum),payment,false) { IsNew=false };
			Show(trialContext,formPayment,action,close);
			SayPayment(trialContext,payNum);
			CheckSums(trialContext,patient.PatNum);
		}

		private static void SayPayment(TrialContext trialContext,long payNum) {
			Payment? payment=payNum==0 ? null : Payments.GetPayment(payNum);
			trialContext.Say("The payment afterwards",payment==null ? "none" : payment.PayAmt.ToStringNetFx("F2")+" in "+PaySplits.GetForPayment(payNum).Count+" splits");
		}

		///<summary>What Add Split of the payment opens.</summary>
		public static void AddSplit(TrialContext trialContext,Form formPayment,double amount,Action<Form>? action=null) {
			trialContext.Windows[nameof(FormPaySplitEdit)]=x => {
				Type(x,"textAmount",amount.ToStringNetFx("F2"));
				action?.Invoke(x);
				Press(x,"butSave_Click");
			};
			Press(formPayment,"butAddManualSplit_Click");
		}

		///<summary>The Account module with a patient, as the main window has it, without that window.</summary>
		public static void InAccount(TrialContext trialContext,long patNum,Action<ControlAccount> action) {
			using Form form=new Form { ShowInTaskbar=false };
			using ControlAccount controlAccount=new ControlAccount { Dock=DockStyle.Fill };
			form.Controls.Add(controlAccount);
			form.CreateControl();
			_=controlAccount.Handle;
			controlAccount.InitializeOnStartup();
			controlAccount.ModuleSelected(patNum);
			WindowParts.WaitForReads(() => Get<DataSet?>(controlAccount,"_dataSetMain")!=null);
			WaitForAging(controlAccount);
			action(controlAccount);
			CheckSums(trialContext,patNum);
		}

		///<summary>Marks the lines of the account that hold these keys. column: "ProcNum", "PayNum", "AdjNum", "PayPlanChargeNum".</summary>
		public static void SelectLines(ControlAccount controlAccount,string column,params long[] arrayKeys) {
			DataTable dataTable=Get<DataSet>(controlAccount,"_dataSetMain").Tables["account"]!;
			GridOD gridOD=Get<GridOD>(controlAccount,"gridAccount");
			gridOD.SetAll(false);
			int count=0;
			for(int i=0;i<dataTable.Rows.Count;i++) {
				if(arrayKeys.Contains(PIn.Long(dataTable.Rows[i][column].ToString()))) {
					gridOD.SetSelected(i,true);
					count++;
				}
			}
			if(count<arrayKeys.Length) {
				throw new InvalidOperationException("The account has "+count+" of the "+arrayKeys.Length+" lines.");
			}
		}

		///<summary>A click on an entry of the account's menus: the handler looks at the entry, and two of them can have the same one.</summary>
		public static void ClickMenu(ControlAccount controlAccount,string menuItem,string handler="") {
			Press(controlAccount,(handler=="" ? menuItem : handler)+"_Click",Get<object>(controlAccount,menuItem),EventArgs.Empty);
		}
		#endregion Windows

		#region Sums
		///<summary>CheckSums for the accounts that a tool or an old row changed. The API ages the families together with the save, the program when somebody opens the account next: after this both have.</summary>
		public static void ShowAccounts(TrialContext trialContext,params long[] arrayPatNums) {
			foreach(long patNum in arrayPatNums.Where(x => Patients.GetPat(x)!=null).GroupBy(x => Patients.GetPat(x).Guarantor).Select(x => x.First())) {
				CheckSums(trialContext,patNum);
			}
		}

		///<summary>What must be true of the family after each action that moves money, on each side by itself: the splits make up the payment, what the claims were paid makes up the check, and the
		///aging says what the account does. It throws when it is not, so that two sides that are wrong alike are found as well. It shows the account first, which stores the aging, as the program does.
		///The old rows are wrong on purpose (a payment that is not its splits): of those it only says what the account and the aging have, which must be the same on both sides.</summary>
		public static void CheckSums(TrialContext trialContext,long patNum) {
			if(trialContext.Kept.ContainsKey(RACE)) {
				return;
			}
			bool isOld=patNum/100000==70 || trialContext.Kept.TryGetValue(OLD,out object? old) && (bool)old;//the old rows are 70nnnnn
			Family family=Patients.GetFamily(patNum);
			List<long> listPatNums=family.GetPatNums();
			AccountModules.LoadData loadData=AccountModules.GetAll(family.Guarantor.PatNum,DateTime.MinValue,DateTime.MaxValue,true,false,false,false,false,false);
			string patNums=string.Join(",",listPatNums.Select(x => POut.Long(x)));
			string wrong=DataCore.GetScalar("SELECT COUNT(*) FROM payment p WHERE p.PayNum IN (SELECT PayNum FROM paysplit WHERE PatNum IN ("+patNums+") UNION SELECT PayNum FROM payment WHERE PatNum IN ("+patNums+")) "
				+"AND ABS(p.PayAmt-COALESCE((SELECT SUM(s.SplitAmt) FROM paysplit s WHERE s.PayNum=p.PayNum),0))>0.005");
			if(wrong!="0" && !isOld) {
				throw new InvalidOperationException(wrong+" payments of the family are not the sum of their splits.");
			}
			wrong=DataCore.GetScalar("SELECT COUNT(*) FROM claimpayment c WHERE c.ClaimPaymentNum IN (SELECT ClaimPaymentNum FROM claimproc WHERE PatNum IN ("+patNums+") AND ClaimPaymentNum>0) "
				+"AND ABS(c.CheckAmt-COALESCE((SELECT SUM(i.InsPayAmt) FROM claimproc i WHERE i.ClaimPaymentNum=c.ClaimPaymentNum),0))>0.005");
			if(wrong!="0" && !isOld) {
				throw new InvalidOperationException(wrong+" checks of insurance are not the sum of what they paid.");
			}
			decimal account=0;
			foreach(DataTable dataTable in loadData.DataSetMain.Tables.Cast<DataTable>().Where(x => x.TableName.StartsWith("account",StringComparison.Ordinal))) {
				account+=dataTable.Rows.Cast<DataRow>().Sum(x => (decimal)x["chargesDouble"]-(decimal)x["creditsDouble"]);
			}
			Patient guarantor=Patients.GetPat(family.Guarantor.PatNum);
			trialContext.Say("The family owes",account.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+" by the account, "+guarantor.BalTotal.ToStringNetFx("F2")+" by the aging");
			double sumPatients=listPatNums.Sum(x => Patients.GetPat(x).EstBalance);
			if(!isOld && (Math.Abs((double)account-guarantor.BalTotal)>0.005 || Math.Abs((double)account-sumPatients)>0.005)) {
				throw new InvalidOperationException("The aging does not say what the account does: "+account+", family "+guarantor.BalTotal+", patients "+sumPatients+".");
			}
		}

		///<summary>One of two actions at once.</summary>
		public static void InRace(TrialContext trialContext,Action action) {
			trialContext.Kept[RACE]=true;
			try {
				action();
			}
			finally {
				trialContext.Kept.Remove(RACE);
			}
		}
		#endregion Sums
	}
}
