// READS-G10: insurance payments and deposits (docs/port-notes/READS-INSPAY.md): the two lists, one of each, the claims without a payment and the payments that a new deposit is made of. What the note calls different
// from the database is told where the program's own way is made here into what the windows show with the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbClaimPayment=OpenPmsDentalBusiness.ClaimPayment;
using DbClaimPaySplit=OpenPmsDentalBusiness.ClaimPaySplit;
using DbDeposit=OpenPmsDentalBusiness.Deposit;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPayment=OpenPmsDentalBusiness.Payment;
using LedgerDepositListData=OpenPmsDentalBusiness.Api.Ledger.DepositListData;

namespace ApiTrialTests.Reads {
	public static class InsPaymentReads {
		public const string LIST="Insurance Payments, the list";
		public const string PAYMENT="Insurance Payment (EOB)";
		public const string OUTSTANDING="Insurance Payment (EOB), the outstanding claims";
		public const string DEPOSITS="Deposits";
		public const string DEPOSIT="Edit Deposit Slip";
		public const string DEPOSIT_NEW="Edit Deposit Slip, a new one";
		private const string TABLE=ReadResult.NAME+".";
		private static readonly DateTime _dateFirst=new DateTime(1,1,1);
		private static readonly EnumPermType[] _arrayRightsPayments={ EnumPermType.InsPayCreate,EnumPermType.InsPayEdit };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(LIST) { Operations=new[] { ApiOperations.ListInsurancePayments },Rights=_arrayRightsPayments,Cases=GetLists };
			yield return new ReadTrial(PAYMENT) { Operations=new[] { ApiOperations.GetClaimPaymentEdit },Rights=_arrayRightsPayments.Append(EnumPermType.ClaimView).ToArray(),
				Cases=x => GetPayments(x).Select(y => new ReadCase("ClaimPaymentNum "+y,() => ShowPayment(x,y),() => ShowPayment(InsurancePaymentReads.Read(y,hasSecondaryClaims:true)))
					{ Rules=new ReadRules { Keys={ [TABLE+"Payment"]="ClaimPaymentNum",[TABLE+"Claims"]="ClaimNum",[TABLE+"SecondaryClaims"]="PatNum,ProcDate" } } }) };
			yield return new ReadTrial(OUTSTANDING) { Operations=new[] { ApiOperations.ListOutstandingClaims },Rights=_arrayRightsPayments,
				Cases=x => GetCarriers(x).Select(y => new ReadCase(y.name,() => ShowOutstanding(x,y.carrierName),() => ShowClaims("Claims",ReadAll(new OutstandingClaimsQuestion(y.carrierName),(a,b) => new OutstandingClaimsData(a,b)).ListClaims))
					{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="ClaimNum" } } }) };
			yield return new ReadTrial(DEPOSITS) { Operations=new[] { ApiOperations.GetDepositList },Rights=new[] { EnumPermType.DepositSlips,EnumPermType.Accounting },Cases=GetDepositLists };
			yield return new ReadTrial(DEPOSIT) { Operations=new[] { ApiOperations.GetDepositWhole },Rights=_arrayRightsPayments.Prepend(EnumPermType.DepositSlips).ToArray(),
				Cases=x => GetDeposits(x).Select(y => new ReadCase("DepositNum "+y,() => ShowDeposit(y),() => ShowDeposit(DepositReads.Read(y))) { Rules=GetRulesOfDeposit() }) };
			yield return new ReadTrial(DEPOSIT_NEW) { Operations=new[] { ApiOperations.GetNewDepositEdit },Rights=new[] { EnumPermType.DepositSlips },Cases=GetNewDeposits };
		}

		///<summary>As the lists read it: the newest answer, and then the older ones until none is left.</summary>
		private static TData ReadAll<TQuestion,TData>(TQuestion question,Func<TQuestion,JsonObject,TData> funcMake) where TQuestion:IApiScreenAsked where TData:IApiPagedData<TQuestion> {
			JsonObject Send(TQuestion questionNow) => SetupListCalls.Send<JsonObject>(questionNow.MakeCall()).Value!;
			TData data=funcMake(question,Send(question));
			while(data.IsOlderLeft) {
				TQuestion questionOlder=data.MakeQuestionForOlder();
				data.AddOlder(questionOlder,Send(questionOlder));
			}
			return data;
		}

		///<summary>What the clinic box can have: 0 is "All", also for a user who is limited to clinics: theirs, and what has none.</summary>
		private static List<long> GetClinicNums(ReadData readData) {
			return readData.GetClinicNums().Prepend(0).Distinct().ToList();
		}

		private static List<long> GetLimit(ReadData readData,long clinicNum) {
			return Clinics.GetClinicNumsLimit(readData.User,clinicNum==0 ? -1 : clinicNum);
		}

		#region Tables
		private static DataTable MakeTable(string name,params string[] arrayColumns) {
			DataTable table=new DataTable(name);
			foreach(string column in arrayColumns) {
				table.Columns.Add(column,typeof(object));
			}
			return table;
		}

		///<summary>A sum of doubles can end in a digit that no window shows.</summary>
		private static decimal ToMoney(double amount) {
			return (decimal)amount;
		}

		///<summary>A row of an earlier version can have a number below 0 for no clinic; the API answers none, and no window tells the two apart.</summary>
		private static DbClaimPayment WithClinic(DbClaimPayment claimPayment) {
			claimPayment.ClinicNum=Math.Max(0,claimPayment.ClinicNum);
			return claimPayment;
		}

		private static DataTable ShowClaims(string name,IEnumerable<DbClaimPaySplit> listClaims) {
			DataTable table=MakeTable(name,"ClaimNum","PatNum","PatName","Carrier","DateClaim","ProvAbbr","ClinicDesc","ClaimStatus","ClaimIdentifier","FeeBilled","InsPayAmt","PaymentRow","ClaimPaymentNum");
			foreach(DbClaimPaySplit claimPaySplit in listClaims) {
				table.Rows.Add(claimPaySplit.ClaimNum,claimPaySplit.PatNum,claimPaySplit.PatName,claimPaySplit.Carrier,claimPaySplit.DateClaim,claimPaySplit.ProvAbbr,claimPaySplit.ClinicDesc,claimPaySplit.ClaimStatus,
					claimPaySplit.ClaimIdentifier,ToMoney(claimPaySplit.FeeBilled),ToMoney(claimPaySplit.InsPayAmt),claimPaySplit.PaymentRow,claimPaySplit.ClaimPaymentNum);
			}
			return table;
		}
		#endregion Tables

		#region Insurance payments
		///<summary>Of everything, of the last year as the window opens, of one day, and of the group that most have; for each clinic.</summary>
		private static IEnumerable<ReadCase> GetLists(ReadData readData) {
			DateTime dateLast=readData.Now.Date.AddYears(3);
			List<(DateTime dateFrom,DateTime dateTo,long payGroup)> listAsked=new List<(DateTime,DateTime,long)> { (_dateFirst,dateLast,0),(readData.Now.Date.AddYears(-1),readData.Now.Date,0) };
			listAsked.AddRange(readData.GetDates("SELECT CheckDate FROM claimpayment WHERE CheckDate>'1880-01-01' GROUP BY CheckDate ORDER BY COUNT(*) DESC,CheckDate LIMIT 1").Select(x => (x,x,0L)));
			listAsked.AddRange(readData.GetNums("SELECT PayGroup FROM claimpayment WHERE PayGroup!=0 GROUP BY PayGroup ORDER BY COUNT(*) DESC,PayGroup LIMIT 1").Select(x => (_dateFirst,dateLast,x)));
			foreach(long clinicNum in GetClinicNums(readData)) {
				foreach((DateTime dateFrom,DateTime dateTo,long payGroup) in listAsked) {
					yield return new ReadCase(dateFrom.ToString("yyyy-MM-dd")+" to "+dateTo.ToString("yyyy-MM-dd")+", ClinicNum "+clinicNum+", PayGroup "+payGroup,() => {
						DataTable table=ClaimPayments.GetForDateRange(dateFrom,dateTo,GetLimit(readData,clinicNum),payGroup);
						return ShowList(OpenPmsDentalBusiness.Crud.ClaimPaymentCrud.TableToList(table).Zip(table.Select(),(x,y) => (x,y["hasEobAttach"].ToString()=="1")).ToList());
					},() => ShowList(ReadAll(new InsurancePaymentListQuestion(dateFrom,dateTo,clinicNum,payGroup),(x,y) => new InsurancePaymentListData(x,y)).ListPayments))
						{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="ClaimPaymentNum" },OrderColumns={ [ReadResult.NAME]="CheckDate" } } };
				}
			}
		}

		private static DataTable ShowList(IReadOnlyList<(DbClaimPayment claimPayment,bool hasEob)> listPayments) {
			DataTable table=FamilyReads.MakeRows("Payments",listPayments.Select(x => (DbClaimPayment?)WithClinic(x.claimPayment)));
			table.Columns.Add("HasEob",typeof(object));
			for(int i=0;i<listPayments.Count;i++) {
				table.Rows[i]["HasEob"]=listPayments[i].hasEob;
			}
			return table;
		}

		///<summary>With the most claims, with numbers that have a gap, with an EOB, on a deposit alone and with others, with a claim to a further insurance, without claims, and one that is not there.</summary>
		private static IEnumerable<long> GetPayments(ReadData readData) {
			List<long> listClaimPaymentNums=new List<long>();
			void Add(string command) => listClaimPaymentNums.AddRange(readData.GetNums(command));
			const string PAYMENTS="SELECT claimpayment.ClaimPaymentNum FROM claimpayment INNER JOIN claimproc ON claimproc.ClaimPaymentNum=claimpayment.ClaimPaymentNum ";
			Add(PAYMENTS+"GROUP BY claimpayment.ClaimPaymentNum ORDER BY COUNT(DISTINCT claimproc.ClaimNum) DESC,claimpayment.ClaimPaymentNum LIMIT 5");
			Add(PAYMENTS+"GROUP BY claimpayment.ClaimPaymentNum HAVING MAX(PaymentRow)>COUNT(DISTINCT claimproc.ClaimNum) ORDER BY claimpayment.ClaimPaymentNum LIMIT 2");
			Add("SELECT DISTINCT claimpayment.ClaimPaymentNum FROM claimpayment INNER JOIN eobattach ON eobattach.ClaimPaymentNum=claimpayment.ClaimPaymentNum ORDER BY claimpayment.ClaimPaymentNum LIMIT 2");
			foreach(string count in new[] { "=1",">1" }) {
				Add("SELECT MIN(ClaimPaymentNum) FROM claimpayment WHERE DepositNum IN (SELECT DepositNum FROM deposit) GROUP BY DepositNum HAVING COUNT(*)"+count+" ORDER BY DepositNum LIMIT 2");
			}
			Add(PAYMENTS+"INNER JOIN claimproc other ON other.ProcNum=claimproc.ProcNum AND other.ProcNum!=0 INNER JOIN claim ON claim.ClaimNum=other.ClaimNum AND claim.ClaimType='S' AND claim.ClaimNum!=claimproc.ClaimNum "
				+"GROUP BY claimpayment.ClaimPaymentNum ORDER BY claimpayment.ClaimPaymentNum LIMIT 2");
			Add("SELECT ClaimPaymentNum FROM claimpayment WHERE ClaimPaymentNum NOT IN (SELECT ClaimPaymentNum FROM claimproc) ORDER BY ClaimPaymentNum LIMIT 2");
			Add("SELECT MAX(ClaimPaymentNum)+1000 FROM claimpayment");
			return listClaimPaymentNums.Distinct();
		}

		///<summary>From the database: the claims numbered without a gap, as the window does it when it opens, each with its own clinic and not that of its procedures; the claims to a further insurance once for each patient
		///and day (READS-INSPAY, "What is different from the database").</summary>
		private static DataSet? ShowPayment(ReadData readData,long claimPaymentNum) {
			DbClaimPayment? claimPayment=ClaimPayments.GetOne(claimPaymentNum);
			if(claimPayment==null) {
				return null;
			}
			List<DbClaimPaySplit> listClaims=Claims.GetAttachedToPayment(claimPaymentNum).OrderBy(x => x.PaymentRow).ThenBy(x => x.ClaimNum).ToList();
			for(int i=0;i<listClaims.Count;i++) {
				listClaims[i].PaymentRow=i+1;
				listClaims[i].ClinicDesc=Clinics.GetDesc(readData.GetNums("SELECT ClinicNum FROM claim WHERE ClaimNum="+listClaims[i].ClaimNum)[0]);
			}
			List<(DateTime dateProc,long patNum,string patName)> listSecondaryClaims=new List<(DateTime,long,string)>();
			if(listClaims.Count>0) {
				foreach(DataRow dataRow in Claims.GetSecondaryClaims(listClaims).Rows) {
					DbPatient patient=Patients.GetPat(PIn.Long(dataRow["PatNum"].ToString()));
					listSecondaryClaims.Add((PIn.Date(dataRow["ProcDate"].ToString()),patient.PatNum,patient.LName+", "+patient.FName));
				}
			}
			return ShowPayment(claimPayment,EobAttaches.Exists(claimPaymentNum),Deposits.GetOne(claimPayment.DepositNum),ClaimPayments.HasAutoDeposit(claimPayment),listClaims,listClaims.Sum(x => x.InsPayAmt),
				listSecondaryClaims.Distinct().OrderBy(x => x.patNum).ThenBy(x => x.dateProc));
		}

		private static DataSet? ShowPayment(InsurancePaymentData? insurancePaymentData) {
			return insurancePaymentData==null ? null : ShowPayment(insurancePaymentData.CopyPayment(),insurancePaymentData.HasEob,insurancePaymentData.Deposit,insurancePaymentData.HasAutoDeposit,
				insurancePaymentData.ListClaims,insurancePaymentData.TotalAttached,insurancePaymentData.ListSecondaryClaims!);
		}

		private static DataSet ShowPayment(DbClaimPayment claimPayment,bool hasEob,DbDeposit? deposit,bool hasAutoDeposit,IEnumerable<DbClaimPaySplit> listClaims,double totalAttached,
			IEnumerable<(DateTime dateProc,long patNum,string patName)> listSecondaryClaims)
		{
			DataSet dataSet=new DataSet();
			dataSet.Tables.Add(FamilyReads.MakeRows("Payment",new[] { (DbClaimPayment?)WithClinic(claimPayment) }));
			DataTable table=MakeTable("Facts","HasEob","DepositNum","DateDeposit","DepositAccountNum","Amount","Batch","HasAutoDeposit","TotalAttached");
			table.Rows.Add(hasEob,deposit?.DepositNum??0,deposit?.DateDeposit??DateTime.MinValue,deposit?.DepositAccountNum??0,ToMoney(deposit?.Amount??0),deposit?.Batch??"",hasAutoDeposit,ToMoney(totalAttached));
			dataSet.Tables.Add(table);
			dataSet.Tables.Add(ShowClaims("Claims",listClaims));
			table=MakeTable("SecondaryClaims","PatNum","ProcDate","PatName");
			foreach((DateTime dateProc,long patNum,string patName) in listSecondaryClaims) {
				table.Rows.Add(patNum,dateProc,patName);
			}
			dataSet.Tables.Add(table);
			return dataSet;
		}

		///<summary>All, the carrier with the most sent claims by its whole name and by a part of it, and a name that nobody has.</summary>
		private static IEnumerable<(string name,string carrierName)> GetCarriers(ReadData readData) {
			yield return ("all","");
			foreach(long carrierNum in readData.GetNums("SELECT insplan.CarrierNum FROM claim INNER JOIN insplan ON insplan.PlanNum=claim.PlanNum INNER JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum WHERE ClaimStatus='S' AND CarrierName!='' "
				+"GROUP BY insplan.CarrierNum ORDER BY COUNT(*) DESC,insplan.CarrierNum LIMIT 2"))
			{
				string carrierName=Carriers.GetCarrier(carrierNum).CarrierName;
				yield return ("CarrierNum "+carrierNum,carrierName);
				yield return ("the first letters of CarrierNum "+carrierNum+", in capitals",carrierName.Substring(0,Math.Min(3,carrierName.Length)).ToUpperInvariant());
			}
			yield return ("no carrier has this name","No such carrier");
		}

		///<summary>From the database it is of every clinic, for every user; with the API of those that the user may use, and of none (READS-INSPAY).</summary>
		private static DataTable ShowOutstanding(ReadData readData,string carrierName) {
			List<long> listClinicNums=Clinics.GetClinicNumsOfAll(readData.User);
			List<DbClaimPaySplit> listClaims=Claims.GetOutstandingClaims(carrierName,PrefC.DateClaimReceivedAfter);
			if(listClinicNums.Count>0) {
				HashSet<long> hashSetClaimNums=readData.GetNums("SELECT ClaimNum FROM claim WHERE TRUE "+Clinics.GetAndInClinics("ClinicNum",listClinicNums)).ToHashSet();
				listClaims.RemoveAll(x => !hashSetClaimNums.Contains(x.ClaimNum));
			}
			return ShowClaims("Claims",listClaims);
		}
		#endregion Insurance payments

		#region Deposits
		private static IEnumerable<ReadCase> GetDepositLists(ReadData readData) {
			foreach(long clinicNum in GetClinicNums(readData)) {
				foreach(bool isUnattached in new[] { false,true }) {
					yield return new ReadCase("ClinicNum "+clinicNum+(isUnattached ? ", without an accounting transaction" : ""),() => ShowDeposits(readData,clinicNum,isUnattached),
						() => ShowDeposits(ReadAll(new DepositListQuestion(clinicNum==0 ? null : new List<long> { clinicNum },isUnattached),(x,y) => new LedgerDepositListData(x,y)).ListDeposits))
						{ Rules=new ReadRules { Keys={ [ReadResult.NAME]="DepositNum" },OrderColumns={ [ReadResult.NAME]="DateDeposit" } } };
				}
			}
		}

		///<summary>From the database a deposit without a payment is missing, and the clinics are counted among those asked for and without the insurance payments of a type that is not deposited or is gone. With the
		///API it is there, and all its payments count (READS-INSPAY).</summary>
		private static DataTable ShowDeposits(ReadData readData,long clinicNum,bool isUnattached) {
			Dictionary<long,string> dictClinics=Deposits.GetForClinics(new List<long>(),isUnattached).ToDictionary(x => x.DepositNum,x => x.ClinicAbbr);
			HashSet<long> hashSetDepositNums=Deposits.GetForClinics(GetLimit(readData,clinicNum),isUnattached).Select(x => x.DepositNum).ToHashSet();
			List<long> listLimit=GetLimit(readData,clinicNum);
			foreach(long depositNum in readData.GetNums("SELECT DISTINCT DepositNum FROM claimpayment LEFT JOIN definition ON DefNum=PayType WHERE DepositNum!=0 AND COALESCE(ItemValue,'gone')!=''")) {
				List<long> listClinicNums=readData.GetNums("SELECT GREATEST(ClinicNum,0) FROM payment WHERE DepositNum="+depositNum+" UNION SELECT GREATEST(ClinicNum,0) FROM claimpayment WHERE DepositNum="+depositNum);
				dictClinics[depositNum]=listClinicNums.Count>1 ? "("+listClinicNums.Count+")" : listClinicNums[0]==0 ? "(None)" : Clinics.GetAbbr(listClinicNums[0]);
				if(listLimit.Count==0 || listLimit.Intersect(listClinicNums).Any()) {
					hashSetDepositNums.Add(depositNum);
				}
			}
			List<DbDeposit> listDeposits=(isUnattached ? Deposits.GetUnattached() : Deposits.Refresh()).FindAll(x => hashSetDepositNums.Contains(x.DepositNum) || !dictClinics.ContainsKey(x.DepositNum));
			listDeposits.ForEach(x => x.ClinicAbbr=dictClinics.TryGetValue(x.DepositNum,out string? clinicAbbr) ? clinicAbbr : "");
			return ShowDeposits(listDeposits);
		}

		private static DataTable ShowDeposits(IReadOnlyList<DbDeposit> listDeposits) {
			DataTable table=FamilyReads.MakeRows("Deposits",listDeposits.Select(x => (DbDeposit?)x));
			if(!table.Columns.Contains("ClinicAbbr")) {//no column of the table
				table.Columns.Add("ClinicAbbr",typeof(object));
			}
			for(int i=0;i<listDeposits.Count;i++) {
				table.Rows[i]["ClinicAbbr"]=listDeposits[i].ClinicAbbr;
			}
			return table;
		}

		///<summary>With the most payments of each kind, with an accounting transaction, and without a payment.</summary>
		private static IEnumerable<long> GetDeposits(ReadData readData) {
			return new[] { "INNER JOIN payment ON payment.DepositNum=deposit.DepositNum GROUP BY deposit.DepositNum ORDER BY COUNT(*) DESC,deposit.DepositNum LIMIT 3",
					"INNER JOIN claimpayment ON claimpayment.DepositNum=deposit.DepositNum INNER JOIN definition ON definition.DefNum=claimpayment.PayType AND definition.ItemValue='' GROUP BY deposit.DepositNum ORDER BY COUNT(*) DESC,deposit.DepositNum LIMIT 3",
					"INNER JOIN transaction ON transaction.DepositNum=deposit.DepositNum GROUP BY deposit.DepositNum HAVING COUNT(*)=1 ORDER BY deposit.DepositNum LIMIT 2",
					"WHERE deposit.DepositNum NOT IN (SELECT DepositNum FROM payment UNION SELECT DepositNum FROM claimpayment) ORDER BY deposit.DepositNum LIMIT 1" }
				.SelectMany(x => readData.GetNums("SELECT deposit.DepositNum FROM deposit "+x)).Distinct();
		}

		private static ReadRules GetRulesOfDeposit() {
			return new ReadRules { Keys={ [TABLE+"Deposit"]="DepositNum",[TABLE+"Payments"]="PayNum",[TABLE+"ClaimPayments"]="ClaimPaymentNum" } };
		}

		private static DataSet ShowDeposit(long depositNum) {
			Transaction? transaction=Transactions.GetAttachedToDeposit(depositNum);
			JournalEntry? journalEntry=transaction==null ? null : JournalEntries.GetForTrans(transaction.TransactionNum).Find(x => Accounts.GetAccount(x.AccountNum).AcctType==AccountType.Asset);
			DataSet dataSet=MakePayments(Payments.GetForDeposit(depositNum),ClaimPayments.GetForDeposit(depositNum));
			AddDeposit(dataSet,Deposits.GetOne(depositNum),transaction?.TransactionNum??0,journalEntry?.AccountNum??0,journalEntry?.DateDisplayed??DateTime.MinValue,journalEntry?.DebitAmt??0);
			return dataSet;
		}

		private static DataSet ShowDeposit(DepositData depositData) {
			DataSet dataSet=MakePayments(depositData);
			AddDeposit(dataSet,depositData.Deposit,depositData.TransactionNum,depositData.AccountNum,depositData.DateAccounting,depositData.AccountingAmt);
			return dataSet;
		}

		private static void AddDeposit(DataSet dataSet,DbDeposit deposit,long transactionNum,long accountNum,DateTime dateAccounting,double accountingAmt) {
			dataSet.Tables.Add(FamilyReads.MakeRows("Deposit",new[] { (DbDeposit?)deposit }));
			DataTable table=MakeTable("Accounting","TransactionNum","AccountNum","DateAccounting","AccountingAmt");
			table.Rows.Add(transactionNum,accountNum,dateAccounting,ToMoney(accountingAmt));
			dataSet.Tables.Add(table);
		}

		private static DataSet MakePayments(DepositAnswer depositAnswer) {
			return MakePayments(depositAnswer.ListPayments,depositAnswer.ListClaimPayments,depositAnswer.GetPatientName);
		}

		private static DataSet MakePayments(IReadOnlyList<DbPayment> listPayments,IReadOnlyList<DbClaimPayment> listClaimPayments) {
			DbPatient[] arrayPatients=Patients.GetMultPats(listPayments.Select(x => x.PatNum).ToList());
			return MakePayments(listPayments,listClaimPayments,x => Patients.GetOnePat(arrayPatients,x).GetNameLF());
		}

		private static DataSet MakePayments(IReadOnlyList<DbPayment> listPayments,IReadOnlyList<DbClaimPayment> listClaimPayments,Func<long,string> funcGetName) {
			DataTable table=MakeTable("Payments","PayNum","PayDate","PatNum","PatName","PayType","CheckNum","BankBranch","PayAmt","ClinicNum");
			foreach(DbPayment payment in listPayments) {
				table.Rows.Add(payment.PayNum,payment.PayDate,payment.PatNum,funcGetName(payment.PatNum),payment.PayType,payment.CheckNum,payment.BankBranch,ToMoney(payment.PayAmt),Math.Max(0,payment.ClinicNum));
			}
			DataTable tableClaimPayments=MakeTable("ClaimPayments","ClaimPaymentNum","CheckDate","CarrierName","PayType","CheckNum","BankBranch","CheckAmt","ClinicNum");
			foreach(DbClaimPayment claimPayment in listClaimPayments) {
				tableClaimPayments.Rows.Add(claimPayment.ClaimPaymentNum,claimPayment.CheckDate,claimPayment.CarrierName,claimPayment.PayType,claimPayment.CheckNum,claimPayment.BankBranch,ToMoney(claimPayment.CheckAmt),
					Math.Max(0,claimPayment.ClinicNum));
			}
			return new DataSet { Tables={ table,tableClaimPayments } };
		}

		///<summary>Of every type that the window offers, and of the most common one of each kind; for each clinic. Not the slip that was printed before it is saved: a draft is its user's alone.</summary>
		private static IEnumerable<ReadCase> GetNewDeposits(ReadData readData) {
			List<long> GetTypes(DefCat defCat) => Defs.GetDefsForCategory(defCat,isShort:true).FindAll(x => x.ItemValue=="").Select(x => x.DefNum).ToList();
			List<long> listPayTypes=GetTypes(DefCat.PaymentTypes);
			List<long> listInsPayTypes=GetTypes(DefCat.InsurancePaymentType);
			List<long> GetMost(string table,List<long> listTypes) => readData.GetNums("SELECT PayType FROM "+table+" WHERE DepositNum=0 AND PayType IN ("+string.Join(",",listTypes)+") GROUP BY PayType ORDER BY COUNT(*) DESC,PayType LIMIT 1");
			List<(string name,DateTime dateFrom,List<long> listPayTypes,List<long> listInsPayTypes)> listAsked=new List<(string,DateTime,List<long>,List<long>)> {
				("all types",_dateFirst,listPayTypes,listInsPayTypes),
				("all types, of the last 15 days",readData.Now.Date.AddDays(-15),listPayTypes,listInsPayTypes),
				("one type of each",_dateFirst,GetMost("payment",listPayTypes),GetMost("claimpayment",listInsPayTypes)),
			};
			foreach(long clinicNum in GetClinicNums(readData)) {
				foreach((string name,DateTime dateFrom,List<long> listPayTypesAsked,List<long> listInsPayTypesAsked) in listAsked) {
					yield return new ReadCase("ClinicNum "+clinicNum+", "+name,
						() => MakePayments(Payments.GetForDeposit(dateFrom,GetLimit(readData,clinicNum),listPayTypesAsked),ClaimPayments.GetForDeposit(dateFrom,GetLimit(readData,clinicNum),listInsPayTypesAsked)),
						() => MakePayments(new NewDepositData(SetupListCalls.Send<JsonObject>(new NewDepositQuestion(dateFrom,clinicNum,0,listPayTypesAsked,listInsPayTypesAsked).MakeCall()).Value!))) { Rules=GetRulesOfDeposit() };
				}
			}
		}
		#endregion Deposits
	}
}
