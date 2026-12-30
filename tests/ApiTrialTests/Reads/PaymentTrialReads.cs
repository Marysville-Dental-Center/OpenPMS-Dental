// READS-G10: the reads of the payment windows (READS-PAYMENTS, docs/port-notes/READS-PAYMENTS.md): Edit Payment, stored and new, with what is left on each charge and the splits that the program suggests; a
// patient's saved cards; Select Payment Plan; Income Transfer Manager; Select Procedure; the lists of Online Payments, the portal's payments, CareCredit and the choices for an invoice.
// The stand-in of the API does not answer these: OpenPmsApiTests does (LedgerListsTests). Here they run direct against direct, and against the service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbAccountEntry=OpenPmsDentalBusiness.AccountEntry;
using DbAdjustment=OpenPmsDentalBusiness.Adjustment;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPayment=OpenPmsDentalBusiness.Payment;
using DbPayPlan=OpenPmsDentalBusiness.PayPlan;
using DbPayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
using DbPayPlanLink=OpenPmsDentalBusiness.PayPlanLink;
using DbPaySplit=OpenPmsDentalBusiness.PaySplit;
using DbProcedure=OpenPmsDentalBusiness.Procedure;

namespace ApiTrialTests.Reads {
	public static class PaymentTrialReads {
		public const string PAYMENT="Edit Payment";
		public const string PAYMENT_NEW="New Payment";
		public const string CARDS="Saved Cards";
		public const string FIGURES="Select Payment Plan";
		public const string TRANSFER="Income Transfer Manager";
		public const string TRANSFERS="Income Transfer Manager, the transfers made";
		public const string PROCEDURES="Select Procedure";
		public const string ONLINE="Online Payments";
		public const string PORTAL="Portal Payments";
		public const string CARECREDIT="CareCredit Transactions";
		public const string INVOICE="Invoice, what can be put on it";
		public const string EOBS="EOBs of a payment or a preauthorization";
		public const string EOB="One EOB";
		private const string TABLE=ReadResult.NAME+".";
		///<summary>For a patient whose row is gone no window opens.</summary>
		private const string OF_PATIENT=" IN (SELECT PatNum FROM patient) ";
		private static readonly EnumPermType[] _arrayRightsAccount={ EnumPermType.AccountModule };
		private static readonly EnumPermType[] _arrayRightsEobs={ EnumPermType.ClaimView };
		private static readonly EnumPermType[] _arrayRightsNew={ EnumPermType.AccountModule,EnumPermType.PaymentCreate,EnumPermType.PaymentEdit,EnumPermType.SplitCreatePastLockDate };
		private static readonly EnumPermType[] _arrayRightsPayment=_arrayRightsNew.Concat(new[] { EnumPermType.ChartModule,EnumPermType.TPModule,EnumPermType.AppointmentsModule }).ToArray();
		private static readonly EnumPermType[] _arrayRightsCharges=_arrayRightsPayment.Concat(new[] { EnumPermType.AdjustmentCreate,EnumPermType.PayPlanEdit }).ToArray();

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(PAYMENT) { Operations=new[] { ApiOperations.GetPaymentEdit },Rights=_arrayRightsPayment,Cases=x => GetPayments(x).Select(y => MakePaymentCase(x,y,0,null,false,0)) };
			yield return new ReadTrial(PAYMENT_NEW) { Operations=new[] { ApiOperations.GetNewPaymentEdit },Rights=_arrayRightsNew,Cases=GetNewPayments };
			yield return new ReadTrial(CARDS) { Operations=new[] { ApiOperations.ListCreditCards },Rights=_arrayRightsAccount,Cases=x => x.GetNums("SELECT PatNum FROM creditcard WHERE PatNum"+OF_PATIENT
				+"GROUP BY PatNum ORDER BY COUNT(*) DESC,MAX(PayPlanNum) DESC,PatNum LIMIT 6").Select(MakeCardsCase) };
			yield return new ReadTrial(FIGURES) { Operations=new[] { ApiOperations.ListPayPlanFigures },Rights=_arrayRightsAccount,Cases=x => x.GetNums("SELECT PatNum FROM payplan WHERE PatNum"+OF_PATIENT
				+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 6").Select(MakeFiguresCase) };
			yield return new ReadTrial(TRANSFER) { Operations=new[] { ApiOperations.GetAccountCharges },Rights=_arrayRightsCharges,Cases=x => GetPatientsOwing(x).SelectMany(y => new[] { x.Now.Date,x.Now.Date.AddDays(-60) }
				.Select(z => MakeTransferCase(y,z))) };
			yield return new ReadTrial(TRANSFERS) { Operations=new[] { ApiOperations.ListPayments },Rights=_arrayRightsAccount,Cases=x => x.GetNums("SELECT PatNum FROM payment WHERE PayType=0 AND PatNum"+OF_PATIENT
				+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 4").Concat(GetPatientsOwing(x).Take(1)).Distinct().Select(MakeTransfersCase) };
			yield return new ReadTrial(PROCEDURES) { Operations=new[] { ApiOperations.GetAccountCharges },Rights=_arrayRightsCharges,Cases=x => GetPatientsOwing(x).SelectMany(y => new[] { false,true }.Select(z => MakeProceduresCase(y,z))) };
			yield return new ReadTrial(ONLINE) { Operations=new[] { ApiOperations.ListOnlinePayments },Rights=_arrayRightsAccount,Cases=GetOnlineCases };
			yield return new ReadTrial(PORTAL) { Operations=new[] { ApiOperations.ListPortalPayments },Rights=_arrayRightsAccount,Cases=GetPortalCases };
			yield return new ReadTrial(CARECREDIT) { Operations=new[] { ApiOperations.ListCareCreditResponses },Rights=_arrayRightsAccount,Cases=GetCareCreditCases };
			yield return new ReadTrial(INVOICE) { Operations=new[] { ApiOperations.ListInvoiceChoices },Rights=_arrayRightsAccount,Cases=x => x.GetNums("SELECT SuperFamily FROM patient WHERE SuperFamily!=0 AND HasSuperBilling=1"
				+" AND PatNum=Guarantor AND PatStatus!="+(int)PatientStatus.Deleted+" GROUP BY SuperFamily ORDER BY COUNT(*) DESC,SuperFamily LIMIT 3").Select(MakeInvoiceCase) };
			ApiRowTable apiRowTable=ApiRowTables.Get<EobAttach>();
			yield return new ReadTrial(EOBS) { Covers=new[] { "EobAttaches.Refresh","EobAttaches.RefreshForPreAuth","EobAttaches.Exists","EobAttaches.ExistsForPreAuth" },Operations=new[] { apiRowTable.List! },
				Rights=_arrayRightsEobs,Cases=x => x.GetNums("SELECT ClaimPaymentNum FROM eobattach WHERE ClaimPaymentNum!=0 GROUP BY ClaimPaymentNum ORDER BY COUNT(*) DESC,ClaimPaymentNum DESC LIMIT 5").Select(y => MakeEobsCase(y,0))
					.Concat(x.GetNums("SELECT ClaimNumPreAuth FROM eobattach WHERE ClaimNumPreAuth!=0 GROUP BY ClaimNumPreAuth ORDER BY COUNT(*) DESC,ClaimNumPreAuth DESC LIMIT 3").Select(y => MakeEobsCase(0,y)))
					.Concat(x.GetNums("SELECT ClaimPaymentNum FROM claimpayment WHERE NOT EXISTS(SELECT 1 FROM eobattach WHERE eobattach.ClaimPaymentNum=claimpayment.ClaimPaymentNum) ORDER BY ClaimPaymentNum DESC LIMIT 1")
						.Select(y => MakeEobsCase(y,0))) };
			yield return new ReadTrial(EOB) { Covers=new[] { "EobAttaches.GetOne" },Operations=new[] { apiRowTable.Get! },Rights=_arrayRightsEobs,
				Cases=x => x.GetNums("SELECT EobAttachNum FROM eobattach ORDER BY EobAttachNum DESC LIMIT 5").Select(y => new ReadCase("EobAttachNum "+y,() => ShowEobs("",new[] { EobAttaches.GetOne(y) }))) };
		}

		#region EOBs
		private static ReadCase MakeEobsCase(long claimPaymentNum,long claimNumPreAuth) {
			return new ReadCase("ClaimPaymentNum "+claimPaymentNum+", preauthorization "+claimNumPreAuth,() => {
				DataTable table=MakeTable("Any","Is");
				table.Rows.Add(claimNumPreAuth>0 ? EobAttaches.ExistsForPreAuth(claimNumPreAuth) : EobAttaches.Exists(claimPaymentNum));
				return MakeSet(ShowEobs("Files",EobAttaches.RefreshForOwner(claimPaymentNum,claimNumPreAuth)),table);
			});
		}

		///<summary>Without the file itself, which no window takes from the row when it reads through the API.</summary>
		private static DataTable ShowEobs(string name,IEnumerable<EobAttach> listEobAttaches) {
			DataTable table=MakeTable(name,"EobAttachNum","ClaimPaymentNum","ClaimNumPreAuth","DateTCreated","FileName");
			foreach(EobAttach eobAttach in listEobAttaches) {
				table.Rows.Add(eobAttach.EobAttachNum,eobAttach.ClaimPaymentNum,eobAttach.ClaimNumPreAuth,eobAttach.DateTCreated,eobAttach.FileName);
			}
			return table;
		}
		#endregion EOBs

		#region What both ways share
		private static JsonObject Send(ApiListQuestion apiListQuestion) {
			return SetupListCalls.Send<JsonObject>(apiListQuestion.MakeCall()).Value!;
		}

		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			foreach(string column in arrayColumns) {
				table.Columns.Add(column,typeof(object));
			}
			return table;
		}

		private static DataSet MakeSet(params DataTable[] arrayTables) {
			DataSet dataSet=new DataSet();
			dataSet.Tables.AddRange(arrayTables);
			return dataSet;
		}

		///<summary>Those with the most completed work, with the most that is paid on nothing, on a payment plan, and with a planned procedure.</summary>
		private static List<long> GetPatientsOwing(ReadData readData) {
			return new[] { "SELECT PatNum FROM procedurelog WHERE ProcStatus="+(int)ProcStat.C+" AND PatNum"+OF_PATIENT+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 3",
					"SELECT PatNum FROM paysplit WHERE ProcNum=0 AND AdjNum=0 AND PayPlanNum=0 AND PatNum"+OF_PATIENT+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2",
					"SELECT PatNum FROM payplan WHERE PlanNum=0 AND PatNum"+OF_PATIENT+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 2",
					"SELECT PatNum FROM procedurelog WHERE ProcStatus="+(int)ProcStat.TP+" AND PatNum"+OF_PATIENT+"GROUP BY PatNum ORDER BY COUNT(*) DESC,PatNum LIMIT 1" }.SelectMany(readData.GetNums).Distinct().ToList();
		}

		///<summary>With what the breakdown under the grid says of each.</summary>
		private static DataTable ShowProcedures(IEnumerable<DbAccountEntry> listAccountEntries) {
			DataTable table=MakeTable("Procedures","ProcNum","ProvNum","ClinicNum","Date","AmountOriginal","AmountLeft","AdjustedUp","AdjustedDown","OnPlans","Paid","InsEst","InsPaid","WriteOff","WriteOffEst");
			decimal Round(double amount) => Math.Round((decimal)amount,2);
			foreach(DbAccountEntry accountEntry in listAccountEntries.OrderBy(x => x.Date).ThenBy(x => x.PriKey)) {
				ProcExtended procExtended=(ProcExtended)accountEntry.Tag;
				table.Rows.Add(accountEntry.PriKey,accountEntry.ProvNum,Math.Max(0,accountEntry.ClinicNum),accountEntry.Date.Date,Math.Round(accountEntry.AmountOriginal,2),Math.Round(accountEntry.AmountEnd,2),
					Round(procExtended.PositiveAdjTotal),Round(procExtended.NegativeAdjTotals),Round(procExtended.PayPlanCreditTotal),Round(procExtended.PaySplitTotal),Round(procExtended.InsEstTotal),Round(procExtended.InsPayTotal),
					Round(procExtended.WriteOffTotal),Round(procExtended.WriteOffEstTotal));
			}
			return table;
		}

		///<summary>Splits of one day are entries of an account as a transfer sees it. No split is made by their order, and the program's own sorting leaves them in any; so here they are by number.</summary>
		private static List<DbAccountEntry> OrderSplits(List<DbAccountEntry> listAccountEntries) {
			return !listAccountEntries.Exists(x => x.GetType()==typeof(DbPaySplit)) ? listAccountEntries : listAccountEntries.OrderBy(x => x.Date).ThenBy(x => x.GetType()==typeof(DbPaySplit))
				.ThenBy(x => x.GetType()==typeof(DbPaySplit) ? x.PriKey : 0).ToList();
		}

		///<summary>What is left on each charge. A charge of somebody outside the group on which nothing is left is in no window.</summary>
		private static DataTable ShowEntries(string name,IEnumerable<DbAccountEntry> listAccountEntries,IReadOnlyCollection<long>? listPatNums=null) {
			DataTable table=MakeTable(name,"Charge","PatNum","ProvNum","ClinicNum","Date","AmountOriginal","AmountLeft");
			foreach(DbAccountEntry accountEntry in listAccountEntries.Where(x => listPatNums==null || x.AmountEnd!=0 || listPatNums.Contains(x.PatNum))) {
				string part=accountEntry is FauxAccountEntry fauxAccountEntry ? fauxAccountEntry.Interest!=0 ? " interest" : " principal" : "";
				table.Rows.Add(accountEntry.TagTypeName+" "+(accountEntry.Tag is PayAsTotal payAsTotal ? "of claim "+payAsTotal.ClaimNum+" "+payAsTotal.PatNum+" "+payAsTotal.ProvNum+" "+payAsTotal.ClinicNum : accountEntry.PriKey.ToString())+part,accountEntry.PatNum,accountEntry.ProvNum,Math.Max(0,accountEntry.ClinicNum),accountEntry.Date.Date,Math.Round(accountEntry.AmountOriginal,2),
					Math.Round(accountEntry.AmountEnd,2));
			}
			return table;
		}

		private static ReadRules MakeRules(params (string table,string columns)[] arrayKeys) {
			ReadRules readRules=new ReadRules();
			foreach((string table,string columns) in arrayKeys) {
				readRules.Keys[table=="" ? ReadResult.NAME : TABLE+table]=columns;
			}
			return readRules;
		}
		#endregion What both ways share

		#region Edit Payment
		///<summary>Those with the most splits, on a payment plan, on an adjustment, transfers, in a deposit, in the accounting, of a web page of a card company, and with a split of another family.</summary>
		private static List<long> GetPayments(ReadData readData) {
			const string OF="FROM payment INNER JOIN patient ON patient.PatNum=payment.PatNum ";
			return new[] { "SELECT payment.PayNum "+OF+"INNER JOIN paysplit ON paysplit.PayNum=payment.PayNum WHERE PayType!=0 GROUP BY payment.PayNum ORDER BY COUNT(*) DESC,payment.PayNum LIMIT 4",
					"SELECT DISTINCT payment.PayNum "+OF+"INNER JOIN paysplit ON paysplit.PayNum=payment.PayNum WHERE PayPlanNum!=0 ORDER BY payment.PayNum LIMIT 2",
					"SELECT DISTINCT payment.PayNum "+OF+"INNER JOIN paysplit ON paysplit.PayNum=payment.PayNum WHERE AdjNum!=0 ORDER BY payment.PayNum LIMIT 2",
					"SELECT payment.PayNum "+OF+"WHERE PayType=0 ORDER BY payment.PayNum LIMIT 2",
					"SELECT payment.PayNum "+OF+"WHERE DepositNum!=0 ORDER BY payment.PayNum LIMIT 2",
					"SELECT payment.PayNum "+OF+"INNER JOIN transaction ON transaction.PayNum=payment.PayNum ORDER BY payment.PayNum LIMIT 2",
					"SELECT payment.PayNum "+OF+"WHERE payment.PayNum IN (SELECT PaymentNum FROM xwebresponse UNION SELECT PayNum FROM payconnectresponseweb UNION SELECT PayNum FROM carecreditwebresponse) ORDER BY payment.PayNum LIMIT 3",
					"SELECT DISTINCT payment.PayNum "+OF+"INNER JOIN paysplit ON paysplit.PayNum=payment.PayNum INNER JOIN patient other ON other.PatNum=paysplit.PatNum WHERE other.Guarantor!=patient.Guarantor ORDER BY payment.PayNum LIMIT 2" }
				.SelectMany(readData.GetNums).Distinct().ToList();
		}

		///<summary>Without an amount, and with one that is less and one that is more than what is owed; for the family, for the super family, and as a transfer.</summary>
		private static IEnumerable<ReadCase> GetNewPayments(ReadData readData) {
			List<long> listPatNums=GetPatientsOwing(readData);
			listPatNums.AddRange(readData.GetNums("SELECT payplan.Guarantor FROM payplan INNER JOIN patient ON patient.PatNum=payplan.PatNum WHERE PlanNum=0 AND payplan.Guarantor!=patient.Guarantor AND payplan.Guarantor"+OF_PATIENT
				+"ORDER BY PayPlanNum LIMIT 1"));
			foreach(long patNum in listPatNums.Distinct()) {
				yield return MakePaymentCase(readData,0,patNum,false,false,35);
				yield return MakePaymentCase(readData,0,patNum,false,false,100000);
				yield return MakePaymentCase(readData,0,patNum,false,true,0);
			}
			foreach(long patNum in readData.GetNums("SELECT patient.PatNum FROM patient INNER JOIN procedurelog ON procedurelog.PatNum=patient.PatNum WHERE SuperFamily!=0 AND ProcStatus="+(int)ProcStat.C
				+" GROUP BY patient.PatNum ORDER BY COUNT(*) DESC,patient.PatNum LIMIT 2"))
			{
				yield return MakePaymentCase(readData,0,patNum,true,false,35);
			}
		}

		private static ReadCase MakePaymentCase(ReadData readData,long payNum,long patNum,bool? isSuperFamily,bool isTransfer,double amount) {
			string name=payNum>0 ? "PayNum "+payNum : "PatNum "+patNum+(isSuperFamily==true ? ", super family" : "")+(isTransfer ? ", transfer" : ", "+amount.ToString("0",System.Globalization.CultureInfo.InvariantCulture));
			return new ReadCase(name,() => ShowPaymentDirect(readData,payNum,patNum,isSuperFamily,isTransfer,amount),() => ShowPaymentRouted(readData,payNum,patNum,isSuperFamily,isTransfer,amount)) {
				Rules=MakeRules(("Payment","PayNum"),("Splits","SplitNum"),("Facts","Fact"),("PayPlans","PayPlanNum"),("Cards","CreditCardNum"),("Attached","Charge"),("Left","Charge"),("Suggested","Row")) };
		}

		private static DbPayment MakeNew(ReadData readData,Patient patient,bool isTransfer,double amount) {
			return new DbPayment { PatNum=patient.PatNum,ClinicNum=Math.Max(0,patient.ClinicNum),PayDate=readData.Now.Date,PayAmt=amount,PayType=isTransfer ? 0 : Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum };
		}

		///<summary>As the window reads it: PaymentEdit.GetLoadData, and what is owed by the group that it chooses.</summary>
		private static DataSet ShowPaymentDirect(ReadData readData,long payNum,long patNum,bool? isSuperFamily,bool isTransfer,double amount) {
			DbPayment? paymentStored=payNum==0 ? null : Payments.GetPayment(payNum);
			Patient patient=Patients.GetPat(paymentStored?.PatNum??patNum);
			DbPayment payment=paymentStored??MakeNew(readData,patient,isTransfer,amount);
			isTransfer=isTransfer || payment.PayType==0;
			PaymentEdit.LoadData loadData=PaymentEdit.GetLoadData(patient,payment,payNum==0,isTransfer);
			List<long> listPatNums=loadData.Fam.GetPatNums();
			List<long> listPatNumsSuper=loadData.SuperFam.ListPats.Select(x => x.PatNum).ToList();
			if(isSuperFamily??loadData.ListSplits.Exists(x => !listPatNums.Contains(x.PatNum) && listPatNumsSuper.Contains(x.PatNum))) {
				listPatNums=listPatNums.Union(listPatNumsSuper).ToList();
				isSuperFamily=true;
			}
			PaymentEdit.AutoSplit Split(bool isAttachedOnly) => PaymentEdit.AutoSplitForPayment(patient.PatNum,listPatNums,loadData.ListSplits.Select(x => x.Copy()).ToList(),payment.Clone(),null,isTransfer,isPatPrefer:false,
				doAutoSplit:payNum==0 && !isTransfer && !isAttachedOnly,doIncludeExplicitCreditsOnly:isAttachedOnly);
			Deposit? deposit=payment.DepositNum==0 ? null : Deposits.GetOne(payment.DepositNum);
			(string processor,long number,double amount)? online=loadData.XWebResponse!=null ? ("XWeb",loadData.XWebResponse.XWebResponseNum,loadData.XWebResponse.Amount)
				: loadData.PayConnectResponseWeb!=null ? ("PayConnect",loadData.PayConnectResponseWeb.PayConnectResponseWebNum,loadData.PayConnectResponseWeb.Amount)
				: loadData.CareCreditWebResponse!=null ? ("CareCredit",loadData.CareCreditWebResponse.CareCreditWebResponseNum,loadData.CareCreditWebResponse.Amount) : ((string,long,double)?)null;
			return ShowPayment(paymentStored,loadData.ListSplits,isSuperFamily==true,deposit?.DateDeposit,(decimal?)deposit?.Amount,loadData.Transaction?.TransactionNum??0,online,loadData.ListValidPayPlans,loadData.ListCreditCards,
				Split,listPatNums);
		}

		private static DataSet ShowPaymentRouted(ReadData readData,long payNum,long patNum,bool? isSuperFamily,bool isTransfer,double amount) {
			if(payNum>0) {//the window that opens it has the payment's row, and so its patient and its kind
				DbPayment paymentShown=Payments.GetPayment(payNum);
				patNum=paymentShown.PatNum;
				isTransfer=paymentShown.PayType==0;
			}
			Patient patient=Patients.GetPat(patNum);
			PaymentEditData paymentEditData=PaymentEditData.Read(new PaymentEditQuestion(payNum,patNum,isSuperFamily,isTransfer));
			DbPayment payment=paymentEditData.Stored?.PaymentCur??MakeNew(readData,patient,isTransfer,amount);
			List<DbPaySplit> listPaySplits=paymentEditData.Stored?.ListPaySplits??new List<DbPaySplit>();
			PaymentEdit.LoadData loadData=paymentEditData.ToLoadData(patient,Patients.GetFamily(patNum),payment,listPaySplits.Select(x => x.Copy()).ToList());
			PaymentEdit.AutoSplit Split(bool isAttachedOnly) => PaymentEdit.AutoSplitForPayment(PaymentEdit.LinkToAccountCharges(paymentEditData.ChargeRows,patNum,loadData.ListPatNumsServed,listPaySplits.Select(x => x.Copy()).ToList(),
				payment.Clone(),null!,isTransfer,isPreferCurPat:false,doIncludeExplicitCreditsOnly:isAttachedOnly),doAutoSplit:payNum==0 && !isTransfer && !isAttachedOnly);
			PaymentOnlineTransaction? online=paymentEditData.Answer.OnlineTransaction;
			return ShowPayment(paymentEditData.Stored?.PaymentCur,listPaySplits,paymentEditData.IsSuperFamily,paymentEditData.Answer.Deposit?.DateDeposit?.ToDateTime(TimeOnly.MinValue),paymentEditData.Answer.Deposit?.Amount,
				paymentEditData.Answer.Accounting?.TransactionNum??0,online==null ? ((string,long,double)?)null : (online.Processor,online.Number,(double)online.Amount),paymentEditData.ListPayPlansValid,
				paymentEditData.SavedCards.ListCreditCards,Split,loadData.ListPatNumsServed);
		}

		private static DataSet ShowPayment(DbPayment? payment,List<DbPaySplit> listPaySplits,bool isSuperFamily,DateTime? dateDeposit,decimal? amountDeposit,long transactionNum,(string processor,long number,double amount)? online,
			List<DbPayPlan> listPayPlans,List<CreditCard> listCreditCards,Func<bool,PaymentEdit.AutoSplit> funcSplit,List<long> listPatNums)
		{
			if(payment!=null) {
				payment.ClinicNum=Math.Max(0,payment.ClinicNum);//a row of an earlier version can have a number below 0 for no clinic
			}
			listPaySplits.ForEach(x => x.ClinicNum=Math.Max(0,x.ClinicNum));
			DataTable tableFacts=MakeTable("Facts","Fact","Value");
			tableFacts.Rows.Add("IsSuperFamily",isSuperFamily);
			tableFacts.Rows.Add("DateDeposit",dateDeposit??DateTime.MinValue);
			tableFacts.Rows.Add("AmountDeposit",amountDeposit??0);
			tableFacts.Rows.Add("TransactionNum",transactionNum);
			tableFacts.Rows.Add("Online",online==null ? "" : online.Value.processor+" "+online.Value.number);
			tableFacts.Rows.Add("OnlineAmount",(decimal)(online?.amount??0));
			DataTable tablePayPlans=MakeTable("PayPlans","PayPlanNum","PatNum","Guarantor","IsDynamic");
			listPayPlans.ForEach(x => tablePayPlans.Rows.Add(x.PayPlanNum,x.PatNum,x.Guarantor,x.IsDynamic));
			DataTable tableCards=MakeTable("Cards","CreditCardNum","CCNumberMasked","CCExpiration");
			listCreditCards.ForEach(x => tableCards.Rows.Add(x.CreditCardNum,x.CCNumberMasked,x.CCExpiration));
			PaymentEdit.AutoSplit autoSplit=funcSplit(false);
			DataTable tableSuggested=MakeTable("Suggested","Row","PatNum","ProvNum","ClinicNum","ProcNum","AdjNum","PayPlanNum","PayPlanChargeNum","PayPlanDebitType","UnearnedType","SplitAmt");
			for(int i=0;i<autoSplit.ListPaySplitsSuggested.Count;i++) {
				DbPaySplit paySplit=autoSplit.ListPaySplitsSuggested[i];
				tableSuggested.Rows.Add(i,paySplit.PatNum,paySplit.ProvNum,Math.Max(0,paySplit.ClinicNum),paySplit.ProcNum,paySplit.AdjNum,paySplit.PayPlanNum,paySplit.PayPlanChargeNum,paySplit.PayPlanDebitType.ToString(),
					paySplit.UnearnedType,Math.Round((decimal)paySplit.SplitAmt,2));
			}
			return MakeSet(FamilyReads.MakeRows("Payment",new[] { payment }),FamilyReads.MakeRows("Splits",listPaySplits.Select(x => (DbPaySplit?)x)),tableFacts,tablePayPlans,tableCards,
				ShowEntries("Attached",OrderSplits(funcSplit(true).ListAccountEntries),listPatNums),ShowEntries("Left",OrderSplits(autoSplit.ListAccountEntries),listPatNums),tableSuggested);
		}
		#endregion Edit Payment

		#region Saved cards
		private static ReadCase MakeCardsCase(long patNum) {
			return new ReadCase("PatNum "+patNum,() => ShowCardsDirect(patNum),() => {
				ApiListQuestion apiListQuestion=SavedCards.Ask(patNum);
				SavedCards savedCards=SavedCards.Read(apiListQuestion,Send(apiListQuestion));
				return ShowCards(savedCards.ListAll,x => (savedCards.HasXChargeToken(x),savedCards.HasPayConnectToken(x),savedCards.HasPaySimpleToken(x)),savedCards.ListPayPlans);
			}) { Rules=MakeRules(("Cards","CreditCardNum"),("PayPlans","PayPlanNum")) };
		}

		///<summary>As Credit Card Manage and Edit Credit Card read them: with the plans that a card can pay, and a closed one that a card pays now.</summary>
		private static DataSet ShowCardsDirect(long patNum) {
			List<CreditCard> listCreditCards=CreditCards.RefreshAll(patNum);
			List<DbPayPlan> listPayPlans=PayPlans.GetValidPlansNoIns(patNum);
			listPayPlans.AddRange(PayPlans.GetMany(listCreditCards.Select(x => x.PayPlanNum).Where(x => x>0 && !listPayPlans.Exists(y => y.PayPlanNum==x)).Distinct().ToArray()));
			List<DbPayPlanCharge> listPayPlanCharges=PayPlanCharges.GetForPayPlans(listPayPlans.Select(x => x.PayPlanNum).ToList());
			return ShowCards(listCreditCards,x => (!string.IsNullOrEmpty(x.XChargeToken),!string.IsNullOrEmpty(x.PayConnectToken),!string.IsNullOrEmpty(x.PaySimpleToken)),
				listPayPlans.Select(x => (x.PayPlanNum,PayPlans.GetTotalCost(x.PayPlanNum,listPayPlanCharges).ToStringNetFx("F")+"  "+Patients.GetPat(x.PatNum).GetNameFL())).ToList());
		}

		private static DataSet ShowCards(List<CreditCard> listCreditCards,Func<CreditCard,(bool isXCharge,bool isPayConnect,bool isPaySimple)> funcGetTokens,List<(long payPlanNum,string text)> listPayPlans) {
			listCreditCards.ForEach(x => x.ClinicNum=Math.Max(0,x.ClinicNum));
			DataTable table=FamilyReads.MakeRows("Cards",listCreditCards.Select(x => (CreditCard?)x),nameof(CreditCard.CreditCardNum),nameof(CreditCard.PatNum),nameof(CreditCard.CCNumberMasked),nameof(CreditCard.CCExpiration),
				nameof(CreditCard.CardHolderName),nameof(CreditCard.Address),nameof(CreditCard.Zip),nameof(CreditCard.Note),nameof(CreditCard.PaymentType),nameof(CreditCard.ChargeAmt),nameof(CreditCard.DateStart),
				nameof(CreditCard.DateStop),nameof(CreditCard.PayPlanNum),nameof(CreditCard.ChargeFrequency),nameof(CreditCard.Procedures),nameof(CreditCard.ExcludeProcSync),nameof(CreditCard.CanChargeWhenNoBal),
				nameof(CreditCard.IsRecurringActive),nameof(CreditCard.ClinicNum),nameof(CreditCard.ItemOrder),nameof(CreditCard.CCSource));
			foreach(string column in new[] { "HasXChargeToken","HasPayConnectToken","HasPaySimpleToken" }) {
				table.Columns.Add(column,typeof(object));
			}
			for(int i=0;i<listCreditCards.Count;i++) {
				(bool isXCharge,bool isPayConnect,bool isPaySimple)=funcGetTokens(listCreditCards[i]);
				table.Rows[i]["HasXChargeToken"]=isXCharge;
				table.Rows[i]["HasPayConnectToken"]=isPayConnect;
				table.Rows[i]["HasPaySimpleToken"]=isPaySimple;
			}
			DataTable tablePayPlans=MakeTable("PayPlans","PayPlanNum","Text");
			listPayPlans.ForEach(x => tablePayPlans.Rows.Add(x.payPlanNum,x.text));
			return MakeSet(table,tablePayPlans);
		}
		#endregion Saved cards

		#region Select Payment Plan
		private static ReadCase MakeFiguresCase(long patNum) {
			List<DbPayPlan> GetPlans() => PayPlans.GetForPats(new List<long> { patNum },patNum).GroupBy(x => x.PayPlanNum).Select(x => x.First()).OrderBy(x => x.PayPlanNum).ToList();
			return new ReadCase("PatNum "+patNum,() => ShowFiguresDirect(GetPlans()),() => {
				List<PayPlanFigures> listPayPlanFigures=Send(PayPlanEditData.AskFigures(GetPlans())).Deserialize<PayPlanFigureList>(ApiJson.Options)!.Items;
				DataTable table=MakeFigures();
				listPayPlanFigures.ForEach(x => table.Rows.Add(x.PayPlanNum,x.PatientName.LName+", "+x.PatientName.FName,x.PayPlanDate?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,x.PlanCategory??0,x.IsClosed,
					Math.Round(x.TotalCost,2),Math.Round(x.Balance,2),Math.Round(x.Due,2)));
				return table;
			}) { Rules=MakeRules(("","PayPlanNum")) };
		}

		private static DataTable MakeFigures() {
			return MakeTable("Figures","PayPlanNum","Patient","PayPlanDate","PlanCategory","IsClosed","TotalCost","Balance","Due");
		}

		///<summary>As FormPayPlanSelect works them out.</summary>
		private static DataTable ShowFiguresDirect(List<DbPayPlan> listPayPlans) {
			List<long> listPayPlanNums=listPayPlans.Select(x => x.PayPlanNum).ToList();
			List<DbPayPlanCharge> listPayPlanCharges=PayPlanCharges.GetForPayPlans(listPayPlanNums);
			List<DbPaySplit> listPaySplits=PaySplits.GetForPayPlans(listPayPlanNums);
			DataTable table=MakeFigures();
			foreach(DbPayPlan payPlan in listPayPlans) {
				Patient patient=Patients.GetLim(payPlan.PatNum);
				table.Rows.Add(payPlan.PayPlanNum,patient.LName+", "+patient.FName,payPlan.PayPlanDate,payPlan.PlanCategory,payPlan.IsClosed,
					Math.Round((decimal)PayPlans.GetTotalCost(payPlan.PayPlanNum,listPayPlanCharges),2),Math.Round((decimal)PayPlans.GetBalance(payPlan.PayPlanNum,listPayPlanCharges,listPaySplits),2),
					Math.Round((decimal)PayPlans.GetDueNow(payPlan.PayPlanNum,listPayPlanCharges,listPaySplits),2));
			}
			return table;
		}
		#endregion Select Payment Plan

		#region Income Transfer Manager and Select Procedure
		private static ReadCase MakeTransferCase(long patNum,DateTime dateAsOf) {
			return new ReadCase("PatNum "+patNum+" as of "+dateAsOf.ToString("yyyy-MM-dd"),() => ShowEntries("Charges",PaymentEdit.ConstructAndLinkChargeCredits(Patients.GetFamily(patNum).GetPatNums(),patNum,new List<DbPaySplit>(),
				new DbPayment(),new List<DbAccountEntry>(),isIncomeTxfr:true,dateAsOf:dateAsOf).ListAccountEntries.Where(x => x.AmountEnd!=0)),() => {
				ApiListQuestion apiListQuestion=AccountChargeRows.AskTransfer(patNum,dateAsOf);
				return ShowEntries("Charges",AccountChargeRows.Read(apiListQuestion,Send(apiListQuestion)).GetEntriesOfTransfer().Where(x => x.AmountEnd!=0));
			}) { Rules=MakeRules(("","Charge")) };
		}

		private static ReadCase MakeTransfersCase(long patNum) {
			List<long> GetPatNums() => Patients.GetFamily(patNum).GetPatNums();
			DataTable Show(List<DbPayment> listPayments) => FamilyReads.MakeRows("Transfers",listPayments.OrderBy(x => x.PayNum).Select(x => (DbPayment?)x),nameof(DbPayment.PayNum),nameof(DbPayment.PayDate),
				nameof(DbPayment.PatNum),nameof(DbPayment.PayAmt));
			return new ReadCase("PatNum "+patNum,() => Show(Payments.GetTransfers(GetPatNums())),() => {
				ApiListQuestion apiListQuestion=LedgerLists.AskTransfers(GetPatNums());
				return Show(LedgerLists.ReadTransfers(apiListQuestion,Send(apiListQuestion)));
			}) { Rules=MakeRules(("","PayNum")) };
		}

		///<summary>Only what is attached. With all credits the two ways differ by design: the window takes the account's one rule for money that is on nothing (READS-PAYMENTS, part 6, Y2).</summary>
		private static ReadCase MakeProceduresCase(long patNum,bool isPlanned) {
			return new ReadCase("PatNum "+patNum+(isPlanned ? ", with planned ones" : ""),() => ShowProcedures(SelectProcedures(GetEntriesDirect(patNum,isPlanned))),() => {
				ApiListQuestion apiListQuestion=AccountChargeRows.AskPatient(patNum,isPlanned,isInsuranceOverpaid:false);
				return ShowProcedures(SelectProcedures(AccountChargeRows.Read(apiListQuestion,Send(apiListQuestion)).GetEntriesToSelect(isAll:false,isPlanned,new List<DbPaySplit>())));
			}) { Rules=MakeRules(("","ProcNum")) };
		}

		private static IEnumerable<DbAccountEntry> SelectProcedures(List<DbAccountEntry> listAccountEntries) {
			return listAccountEntries.Where(x => x.GetType()==typeof(ProcExtended) && x.AmountEnd!=0);
		}

		///<summary>As FormProcSelect loads them, and with the plans of the patient that somebody else pays: the window counts them only when it reads through the API (READS-PAYMENTS, YB2).</summary>
		private static List<DbAccountEntry> GetEntriesDirect(long patNum,bool isPlanned) {
			List<long> listPatNums=new List<long> { patNum };
			List<DbProcedure> listProcedures=Procedures.GetCompleteForPats(listPatNums);
			if(isPlanned) {
				listProcedures.AddRange(Procedures.GetTpForPats(listPatNums));
			}
			List<long> listProcNums=listProcedures.Select(x => x.ProcNum).ToList();
			List<DbAdjustment> listAdjustments=Adjustments.GetAdjustForPats(listPatNums);
			List<DbPayPlan> listPayPlans=PayPlans.GetForPats(listPatNums,patNum);
			List<DbPayPlanCharge> listPayPlanCharges=listPayPlans.Select(x => x.Guarantor).Distinct().SelectMany(x => PayPlanCharges.GetDueForPayPlans(listPayPlans,x)).ToList();
			List<DbClaimProc> listClaimProcs=ClaimProcs.GetForProcs(listProcNums);
			List<DbPayPlanLink> listPayPlanLinks=PayPlanLinks.GetForFKeysAndLinkType(listProcNums,PayPlanLinkType.Procedure);
			return AccountModules.GetListUnpaidAccountCharges(listProcedures,listAdjustments,PaySplits.GetForPats(listPatNums),listClaimProcs,listPayPlanCharges,ClaimProcs.GetByTotForPats(listPatNums),CreditCalcType.AllocatedOnly,
				listPayPlanLinks,new List<DbPaySplit>());
		}
		#endregion Income Transfer Manager and Select Procedure

		#region The lists of the practice
		private static IEnumerable<(DateTime dateFrom,DateTime dateTo)> GetPeriods(ReadData readData) {
			yield return (new DateTime(1990,1,1),readData.Now.Date.AddYears(1));
			yield return (readData.Now.Date.AddDays(-30),readData.Now.Date);
		}

		private static string ToName(DateTime dateFrom,DateTime dateTo) {
			return dateFrom.ToString("yyyy-MM-dd")+" to "+dateTo.ToString("yyyy-MM-dd");
		}

		///<summary>By the name as it is shown; the service gives nothing of a patient who is gone.</summary>
		private static IEnumerable<ReadCase> GetOnlineCases(ReadData readData) {
			List<CreditCardSource> listCreditCardSources=CreditCards.GetCreditCardSourcesForOnlinePayments();
			foreach((DateTime dateFrom,DateTime dateTo) in GetPeriods(readData)) {
				foreach(List<ProcessStat> listProcessStats in new[] { new List<ProcessStat> { ProcessStat.OnlinePending },Enum.GetValues(typeof(ProcessStat)).Cast<ProcessStat>().ToList() }) {
					DataTable Show(IEnumerable<(DbPayment payment,string name)> listPayments) {
						DataTable table=MakeTable("Payments","PayNum","PatNum","Name","ClinicNum","PayDate","PayAmt","PayNote","ProcessStatus");
						foreach((DbPayment payment,string name) in listPayments.OrderBy(x => x.payment.PayNum)) {
							table.Rows.Add(payment.PayNum,payment.PatNum,name,Math.Max(0,payment.ClinicNum),payment.PayDate,(decimal)payment.PayAmt,payment.PayNote,payment.ProcessStatus.ToString());
						}
						return table;
					}
					yield return new ReadCase(ToName(dateFrom,dateTo)+(listProcessStats.Count==1 ? ", pending" : ""),() => {
						List<DbPayment> listPayments=Payments.GetPaymentsUsingFilters(Clinics.GetClinicNumsOfAll(readData.User),dateFrom,dateTo,listProcessStats,listCreditCardSources);
						Dictionary<long,string> dictNames=Patients.GetMultPats(listPayments.Select(x => x.PatNum).ToList()).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().GetNameLFnoPref());
						return Show(listPayments.Select(x => (x,dictNames.GetValueOrDefault(x.PatNum,""))));
					},() => {
						ApiListQuestion apiListQuestion=LedgerLists.AskOnlinePayments(dateFrom,dateTo,listProcessStats,listCreditCardSources);
						return Show(LedgerLists.ReadOnlinePayments(apiListQuestion,Send(apiListQuestion)).Select(x => (x.Row,x.PatientName??"")));
					}) { Rules=MakeRules(("","PayNum")) };
				}
			}
		}

		///<summary>The two ways to pay on the web have words of their own for the same states, which the window shows alike. The API has the state alone.</summary>
		private static string ToState(string? status) {
			switch((XWebTransactionStatus)PIn.Int(status)) {
				case XWebTransactionStatus.EdgeExpressExpired:
					return XWebTransactionStatus.HpfExpired.ToString();
				case XWebTransactionStatus.EdgeExpressCompletePaymentApproved:
					return XWebTransactionStatus.HpfCompletePaymentApproved.ToString();
				case XWebTransactionStatus.EdgeExpressCompletePaymentApprovedPartial:
					return XWebTransactionStatus.HpfCompletePaymentApprovedPartial.ToString();
				default:
					return ((XWebTransactionStatus)PIn.Int(status)).ToString();
			}
		}

		private static IEnumerable<ReadCase> GetPortalCases(ReadData readData) {
			DataTable Show(DataTable table) {
				DataTable tableShown=MakeTable("Payments","Transaction","Patient","PatNum","Clinic","Time","MaskedAcctNum","ExpDate","Amount","PayNum","TransactionID","Status","IsPaymentThere");
				foreach(DataRow dataRow in table.Rows) {
					tableShown.Rows.Add((PIn.Long(dataRow["isXWeb"].ToString())==1 ? "XWeb " : "PayConnect ")+dataRow["ResponseNum"],PIn.String(dataRow["Patient"].ToString()),PIn.Long(dataRow["PatNum"].ToString()),
						PIn.String(dataRow["Clinic"].ToString()),PIn.DateT(dataRow["DateTUpdate"].ToString()),PIn.String(dataRow["MaskedAcctNum"].ToString()),dataRow["ExpDate"].ToString()=="01/01" ? "" : PIn.String(dataRow["ExpDate"].ToString()),//a row without the card's last month
						(decimal)PIn.Double(dataRow["Amount"].ToString()),PIn.Long(dataRow["PaymentNum"].ToString()),PIn.String(dataRow["TransactionID"].ToString()),
						PIn.Long(dataRow["isXWeb"].ToString())==1 ? ToState(dataRow["TransactionStatus"].ToString()) : PIn.String(dataRow["TransactionStatus"].ToString()),
						PIn.Long(dataRow["doesPaymentExist"].ToString()));
				}
				return tableShown;
			}
			foreach(long clinicNum in readData.GetClinicNums()) {
				List<long> listClinicNums=Clinics.GetClinicNumsLimit(readData.User,clinicNum==0 ? -1 : clinicNum);
				foreach((DateTime dateFrom,DateTime dateTo) in GetPeriods(readData)) {
					yield return new ReadCase(ToName(dateFrom,dateTo)+", ClinicNum "+clinicNum,() => Show(XWebResponses.GetApprovedTransactions(listClinicNums,dateFrom,dateTo)),
						() => Show(LedgerLists.ReadPortalPayments(new CardListFilter { DateFrom=dateFrom,DateTo=dateTo,ListClinicNums=listClinicNums }))) { Rules=MakeRules(("","Transaction")) };
				}
			}
		}

		///<summary>The window's three lists.</summary>
		private static IEnumerable<ReadCase> GetCareCreditCases(ReadData readData) {
			DataTable Show(IEnumerable<(CareCreditWebResponse row,string name)> listRows) {
				DataTable table=MakeTable("Transactions","CareCreditWebResponseNum","PatNum","Name","PayNum","ClinicNum","Amount","RefNumber","ProcessingStatus","ServiceType","TransType");
				foreach((CareCreditWebResponse row,string name) in listRows.OrderBy(x => x.row.CareCreditWebResponseNum)) {
					table.Rows.Add(row.CareCreditWebResponseNum,row.PatNum,name,row.PayNum,Math.Max(0,row.ClinicNum),(decimal)row.Amount,row.RefNumber??"",row.ProcessingStatus.ToString(),row.ServiceType.ToString(),row.TransType.ToString());
				}
				return table;
			}
			foreach(long clinicNum in readData.GetClinicNums()) {
				List<long> listClinicNums=Clinics.GetClinicNumsLimit(readData.User,clinicNum==0 ? -1 : clinicNum);
				(DateTime dateFrom,DateTime dateTo)=GetPeriods(readData).First();
				foreach((string view,Func<List<CareCreditWebResponse>> funcDirect) in new (string,Func<List<CareCreditWebResponse>>)[] {
					("Approved",() => CareCreditWebResponses.GetApprovedTransactions(listClinicNums,dateFrom,dateTo,0)),
					("BatchScreens",() => CareCreditWebResponses.GetBatchQSTransactions(listClinicNums,CareCreditWebResponses.ListQSBatchTransactions,dateFrom,dateTo,0)),
					("BatchErrors",() => CareCreditWebResponses.GetBatchErrors(listClinicNums,dateFrom,dateTo,true)) })
				{
					yield return new ReadCase(view+", ClinicNum "+clinicNum,() => {
						List<CareCreditWebResponse> listRows=funcDirect();
						Dictionary<long,string> dictNames=Patients.GetPatientNameList(listRows.Select(x => x.PatNum).ToList()).GroupBy(x => x.PatNum).ToDictionary(x => x.Key,x => x.First().Name);
						return Show(listRows.Select(x => (x,dictNames.GetValueOrDefault(x.PatNum,""))));
					},() => {
						ApiListQuestion apiListQuestion=LedgerLists.AskCareCredit(view,dateFrom,dateTo,listClinicNums,0,view=="BatchScreens" ? CareCreditWebResponses.ListQSBatchTransactions : null,isWithAcknowledged:view=="BatchErrors");
						return Show(LedgerLists.ReadCareCredit(apiListQuestion,Send(apiListQuestion)).Select(x => (x.Row,x.PatientName)));
					}) { Rules=MakeRules(("","CareCreditWebResponseNum")) };
				}
			}
		}

		private static ReadCase MakeInvoiceCase(long superFamily) {
			DataTable Show(DataTable table) {
				DataTable tableShown=MakeTable("Choices","Choice","Date","PatNum","Name","Prov","Amount","Code","Tooth","AdjType");
				foreach(DataRow dataRow in table.Rows) {
					string kind=dataRow["AdjType"].ToString()!="" ? "Adjustment " : dataRow["ChargeType"].ToString()!="" ? "PayPlanCharge " : "Procedure ";
					tableShown.Rows.Add(kind+dataRow["PriKey"],PIn.DateT(dataRow["Date"].ToString()).Date,PIn.Long(dataRow["PatNum"].ToString()),PIn.String(dataRow["PatName"].ToString()),PIn.Long(dataRow["Prov"].ToString()),
						(decimal)PIn.Double(dataRow["Amount"].ToString()),PIn.String(dataRow["Code"].ToString()),PIn.String(dataRow["Tooth"].ToString()),PIn.String(dataRow["AdjType"].ToString()));
				}
				return tableShown;
			}
			return new ReadCase("SuperFamily "+superFamily,() => Show(Patients.GetSuperFamProcAdjustsPPCharges(superFamily)),() => Show(LedgerLists.ReadInvoiceChoices(superFamily))) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="Choice" },OrderColumns={ [ReadResult.NAME]="Date" } } };
		}
		#endregion The lists of the practice
	}
}
