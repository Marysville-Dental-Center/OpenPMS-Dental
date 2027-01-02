// READS-RD6 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-RD6.md, part 1): the Account from getAccountModule, everything the module shows in one answer. The answer has facts; the words,
// colours and names are made here, with the same words as AccountModules.GetAccount has for what it reads from the database, so that the module fills the same grids either way.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	///<summary>What an answer has beside the account itself. The names are the specification's.</summary>
	[Flags]
	public enum AccountModuleParts {
		None=0,
		CommLog=1,
		Insurance=2,
		HiddenSplits=4,
		Ortho=8,
		SuperFamily=16,
		PatFields=32,
		Breakdown=64,
		Signatures=128,
		ServiceDateView=256,
		PopUps=512,
	}

	///<summary>One question for the account of a patient or a family. Two are equal when they ask the same.</summary>
	public sealed class AccountModuleQuestion:IApiScreenAsked,IEquatable<AccountModuleQuestion> {
		private const string NAME_PARTS="Parts";
		public long PatNum { get; }
		///<summary>The entries and payment plans of the whole family. Notes, insurance, custom fields and repeating charges stay those of PatNum.</summary>
		public bool IsFamily { get; }
		///<summary>Year 1 for no limit. What lies before it is the balance forward.</summary>
		public DateTime DateFrom { get; }
		///<summary>Year 1 for no limit.</summary>
		public DateTime DateTo { get; }
		///<summary>False for the service date view, which stands in place of the entries.</summary>
		public bool HasEntries { get; set; }=true;
		public AccountModuleParts Parts { get; set; }
		///<summary>For the older entries alone: the days before this one. Year 1 for the first question.</summary>
		public DateTime EntriesBefore { get; private set; }
		///<summary>For the older rows of the communication log alone. Year 1 for the first question.</summary>
		public DateTime CommLogBefore { get; private set; }

		public AccountModuleQuestion(long patNum,bool isFamily=false,DateTime dateFrom=default,DateTime dateTo=default) {
			PatNum=patNum;
			IsFamily=isFamily;
			DateFrom=dateFrom.Year<1880 ? DateTime.MinValue : dateFrom.Date;
			DateTo=dateTo.Year<1880 || dateTo.Date==DateTime.MaxValue.Date ? DateTime.MinValue : dateTo.Date;
		}

		///<summary>What came before is left out, as it is of the first answer.</summary>
		public bool IsForOlder => EntriesBefore.Year>1880 || CommLogBefore.Year>1880;

		///<summary>The question for what is older than an answer to this one. Year 1: nothing older is wanted.</summary>
		public AccountModuleQuestion MakeForOlder(DateTime entriesBefore,DateTime commLogBefore) {
			return new AccountModuleQuestion(PatNum,IsFamily,DateFrom,DateTo) { HasEntries=HasEntries,Parts=Parts,EntriesBefore=entriesBefore,CommLogBefore=commLogBefore };
		}

		public bool Has(AccountModuleParts accountModuleParts) {
			return (Parts & accountModuleParts)==accountModuleParts;
		}

		///<summary>By the names of the specification, without the patient, who is in the path.</summary>
		public KeyValuePair<string,string>[] ToParameters() {
			List<KeyValuePair<string,string>> listParameters=new List<KeyValuePair<string,string>>();
			void AddDate(string name,DateTime date) {
				if(date.Year>1880) {
					listParameters.Add(KeyValuePair.Create(name,AppointmentCalls.ToDate(date)));
				}
			}
			if(IsFamily) {
				listParameters.Add(KeyValuePair.Create("IsFamily","true"));
			}
			AddDate("DateFrom",DateFrom);
			AddDate("DateTo",DateTo);
			AddDate("EntriesBefore",EntriesBefore);
			AddDate("CommLogBefore",CommLogBefore);
			if(!HasEntries) {
				listParameters.Add(KeyValuePair.Create("Entries","false"));
			}
			if(Parts!=AccountModuleParts.None) {
				listParameters.Add(KeyValuePair.Create(NAME_PARTS,string.Join(",",Enum.GetValues<AccountModuleParts>().Where(x => x!=AccountModuleParts.None && Has(x)))));
			}
			return listParameters.ToArray();
		}

		public ApiCall MakeCall() {
			return new ApiCall(ApiOperations.GetAccountModule) { PathValues=new Dictionary<string,long> { ["PatNum"]=PatNum },Query=ToParameters() };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		///<summary>The other patients of the account come with each answer.</summary>
		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:new[] { PatNum }).WithRequest(ToParameters().Select(x => x.Key),funcIsPreferenceOn:x => PrefC.GetBool(Enum.Parse<PrefName>(x)),key:PatNum);
		}

		private string GetText() {
			return PatNum+"?"+string.Join("&",ToParameters().Select(x => x.Key+"="+x.Value));
		}

		public bool Equals(AccountModuleQuestion? other) {
			return other!=null && (ReferenceEquals(this,other) || GetText()==other.GetText());
		}

		public override bool Equals(object? obj) {
			return Equals(obj as AccountModuleQuestion);
		}

		public override int GetHashCode() {
			return StringComparer.Ordinal.GetHashCode(GetText());
		}
	}

	///<summary>An answer, made into what the module fills its grids from. It is made off the window's thread; afterwards only one thread uses it.</summary>
	public sealed partial class AccountModuleData:IApiPagedData<AccountModuleQuestion> {
		private readonly AccountPatientNames _accountPatientNames;
		private readonly decimal? _balanceForward;
		private readonly long _guarantor;
		private List<AccountEntry> _listEntries;
		///<summary>Of the older pages that have come, while more are left.</summary>
		private List<AccountEntry> _listEntriesOlder=new List<AccountEntry>();

		public AccountModuleQuestion Question { get; }
		///<summary>As AccountModules.GetAll gives it, as far as the answer goes: the tables, the family, the notes and the repeating charges. The figures of the guarantor and the members' balances are the
		///answer's, not those stored last.</summary>
		public AccountModules.LoadData LoadData { get; }
		public AccountModuleAging Aging { get; }
		///<summary>What makes the aging's insurance estimate and write-offs, by claim procedure.</summary>
		public IReadOnlyList<AccountModuleInsEstimatesItem> InsEstimates { get; }
		///<summary>The family's unearned money by patient and type, without the hidden types.</summary>
		public IReadOnlyList<AccountModuleUnearnedItem> Unearned { get; }
		///<summary>With what was charged too much, and the kind of each. In the order of the table "payplan".</summary>
		public IReadOnlyList<AccountPayPlan> PayPlans { get; }
		///<summary>The procedures that are not complete though they are on a claim of the entries.</summary>
		public IReadOnlyList<AccountModuleProblemProcsItem> ProblemProcs { get; }
		public IReadOnlyList<PatientMemberFacts> MemberFacts { get; }
		///<summary>Older entries are left: those before this day. Year 1 when all are here.</summary>
		public DateTime DateEntriesNext { get; private set; }

		///<summary>Throws ApiException when something that was asked for is missing or cannot be read.</summary>
		public AccountModuleData(AccountModuleQuestion accountModuleQuestion,JsonObject jsonObject) {
			AccountModule accountModule=ReadParts(jsonObject);
			Question=accountModuleQuestion;
			AccountModuleFamily accountModuleFamily=Check(accountModule.Family,"Family");
			MemberFacts=Check(accountModule.MemberFacts,"MemberFacts");
			Aging=Check(accountModule.Aging,"Aging");
			InsEstimates=Check(accountModule.InsEstimates,"InsEstimates");
			Unearned=Check(accountModule.Unearned,"Unearned");
			PayPlans=Check(accountModule.PayPlans,"PayPlans");
			ProblemProcs=Check(accountModule.ProblemProcs,"ProblemProcs");
			Check(accountModule.PatientNote,"PatientNote");
			Check(accountModule.RepeatCharges,"RepeatCharges");
			List<AccountModuleBalancesItem> listBalances=Check(accountModule.Balances,"Balances");
			_listEntries=accountModuleQuestion.HasEntries ? Check(accountModule.Entries,"Entries") : new List<AccountEntry>();
			_balanceForward=accountModule.BalanceForward;
			_guarantor=accountModuleFamily.Guarantor;
			DateEntriesNext=ApiMaintenance.FromDate(accountModule.EntriesNext);
			string operationId=ApiOperations.GetAccountModule.OperationId;
			Dictionary<long,double> dictBalances=listBalances.ToDictionary(x => x.PatNum,x => (double)x.Balance);
			List<Patient> listPatients=AppointmentPeriodTables.ReadRows<Patient>(jsonObject["Family"]!["Members"],operationId).OrderBy(x => x.PatNum!=_guarantor).ToList();//the module takes the first for the guarantor
			if(listPatients.All(x => x.PatNum!=accountModuleQuestion.PatNum)) {
				throw ApiRowValues.MakeInvalidAnswer(operationId,"the patient");
			}
			foreach(Patient patient in listPatients) {
				PatientMemberFacts patientMemberFacts=MemberFacts.FirstOrDefault(x => x.PatNum==patient.PatNum)??throw ApiRowValues.MakeInvalidAnswer(operationId,"MemberFacts");
				PatientsArea.PatientEditReads.TakeAge(patient,patientMemberFacts.AgeYears);
				patient.Specialty=patientMemberFacts.Specialty==null ? "" : Defs.GetName(DefCat.ClinicSpecialty,patientMemberFacts.Specialty.Value);//else it is read when the title bar asks for it
				patient.EstBalance=dictBalances.GetValueOrDefault(patient.PatNum);
				if(patient.PatNum==_guarantor) {
					patient.Bal_0_30=(double)Aging.Bal0To30;
					patient.Bal_31_60=(double)Aging.Bal31To60;
					patient.Bal_61_90=(double)Aging.Bal61To90;
					patient.BalOver90=(double)Aging.BalOver90;
					patient.BalTotal=(double)Aging.BalTotal;
					patient.InsEst=(double)(Aging.InsEst+Aging.InsWriteOffEst);
				}
			}
			_accountPatientNames=new AccountPatientNames(listPatients,Check(accountModule.OtherPatients,"OtherPatients"));
			LoadData=new AccountModules.LoadData {
				DataSetMain=new DataSet(),
				Fam=new Family(listPatients),
				PatNote=(PatientNote)ApiRowValues.FromRead(ApiRowTables.Get<PatientNote>(),jsonObject["PatientNote"]!.AsObject(),operationId),
				ArrRepeatCharges=AppointmentPeriodTables.ReadRows<RepeatCharge>(jsonObject["RepeatCharges"],operationId).OrderBy(x => x.DateStart).ToArray(),
				//The program knows a merged patient by the links; the answer says it.
				ListMergeLinks=MemberFacts.Where(x => x.IsMerged).Select(x => new PatientLink { PatNumFrom=x.PatNum,LinkType=PatientLinkType.Merge }).ToList(),
			};
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeEntries(_listEntries,_accountPatientNames,Question.Has(AccountModuleParts.Breakdown)));
			SetBalanceForward();
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeBalances(LoadData.Fam,listBalances));
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakePayPlans(PayPlans,_accountPatientNames));
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeMisc(LoadData.PatNote.FamFinancial,_balanceForward??0,InsEstimates.Where(x => x.PatNum==accountModuleQuestion.PatNum).Sum(x => x.InsPayEst+x.WriteOff),Aging.Unearned));
			LoadParts(accountModule,jsonObject);
		}

		private static AccountModule ReadParts(JsonObject jsonObject) {
			try {
				return jsonObject.Deserialize<AccountModule>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"a part");//the reason could quote a value
			}
		}

		private static T Check<T>(T? value,string name) where T:class {
			return value??throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,name);//missing is not empty
		}

		///<summary>What is shown is the newest part of a long account. The figures are of all of it.</summary>
		public bool IsOlderLeft => DateEntriesNext.Year>1880 || DateCommLogNext.Year>1880;

		public AccountModuleQuestion MakeQuestionForOlder() {
			return Question.MakeForOlder(DateEntriesNext,DateCommLogNext);
		}

		///<summary>What is older, which is put before the others: the entries, the communication log or both, as the question for it said (MakeForOlder). The caller has seen to it that both answers are
		///of the same state.</summary>
		public void AddOlder(AccountModuleQuestion accountModuleQuestionOlder,JsonObject jsonObject) {
			AccountModule accountModule=ReadParts(jsonObject);
			if(accountModuleQuestionOlder.EntriesBefore.Year>1880) {
				TakeOlderEntries(accountModule);
			}
			if(accountModuleQuestionOlder.CommLogBefore.Year>1880) {
				TakeOlderCommLog(accountModule);
			}
			if(IsOlderLeft) {
				return;//Until all are here the tables stay as they are drawn: a command takes the row of the table that the grid's row stands for.
			}
			if(_listEntriesOlder.Count>0 || Question.HasEntries) {
				_listEntries=_listEntriesOlder.Concat(_listEntries).ToList();
				LoadData.DataSetMain.Tables.Remove("account");
				LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeEntries(_listEntries,_accountPatientNames,Question.Has(AccountModuleParts.Breakdown)));
				SetBalanceForward();
			}
			AddOlderCommLog();
		}

		///<summary>The entries as somebody chooses among them for a statement: with last names except for payments, and with the notes that statements have. Only when all entries are here.</summary>
		public DataTable MakeEntriesForStatement() {
			DataTable table=AccountModuleTables.MakeEntries(_listEntries,_accountPatientNames,Question.Has(AccountModuleParts.Breakdown),PrefC.GetBool(PrefName.StatementShowNotes),PrefC.GetBool(PrefName.StatementShowAdjNotes));
			foreach(DataRow dataRow in table.Rows) {
				if(dataRow["PayNum"].ToString()!="0" || (dataRow["ClaimNum"].ToString()!="0" && dataRow["ClaimPaymentNum"].ToString()=="0")) {
					continue;//a payment and a claim have the first name alone, as AccountModules has it
				}
				dataRow["patient"]=_accountPatientNames.Get((long)dataRow["PatNum"]).GetNameLF();
			}
			return table;
		}

		private void TakeOlderEntries(AccountModule accountModule) {
			List<AccountEntry> listEntries=Check(accountModule.Entries,"Entries");
			DateTime dateNext=ApiMaintenance.FromDate(accountModule.EntriesNext);
			if(dateNext.Year>1880 && dateNext>=DateEntriesNext) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"EntriesNext");//it would be asked for without end
			}
			_listEntriesOlder=listEntries.Concat(_listEntriesOlder).ToList();
			DateEntriesNext=dateNext;
		}

		#region For the grids
		///<summary>With the columns of ClaimProcs.GetClaimProcEstimatesForPatients that the module shows.</summary>
		public DataTable GetInsEstimates() {
			DataTable table=new DataTable("InsEstimates");
			table.Columns.Add("DateService");
			table.Columns.Add("CodeNum");
			table.Columns.Add("InsPayEst");
			table.Columns.Add("WriteOff");
			foreach(AccountModuleInsEstimatesItem item in InsEstimates) {
				table.Rows.Add(ApiMaintenance.FromDate(item.DateService).ToString(),(item.CodeNum??0).ToString(),item.InsPayEst.ToString(),item.WriteOff.ToString());
			}
			return table;
		}

		///<summary>Those that are not complete though a claim has them, as far as the warning names them.</summary>
		public List<Procedure> GetProceduresNotComplete() {
			return ProblemProcs.Select(x => new Procedure { ProcNum=x.ProcNum,CodeNum=x.CodeNum,ToothNum=x.ToothNum,Surf=x.Surf,ProcDate=ApiMaintenance.FromDate(x.ProcDate) }).ToList();
		}

		///<summary>Only their numbers.</summary>
		public List<OpenPmsDentalBusiness.PayPlan> GetPayPlansOvercharged() {
			return PayPlans.Where(x => x.IsOvercharged==true).Select(x => new OpenPmsDentalBusiness.PayPlan { PayPlanNum=x.PayPlanNum??0 }).ToList();
		}

		///<summary>PLAN-RECKON: what the list says under a plan. "" for a plan with nothing to say, an installment plan and a server without the feature PayPlanReckoning.</summary>
		///<param name="isDueHidden">The practice shows no amount due of its plans (PayPlanHideDueNow): then nothing is called overdue either.</param>
		public string GetPayPlanNote(long payPlanNum,bool isDueHidden) {
			AccountPayPlan? accountPayPlan=payPlanNum==0 ? null : PayPlans.FirstOrDefault(x => x.PayPlanNum==payPlanNum);
			return accountPayPlan==null ? "" : Ledger.PayPlanStandingWords.GetNoteOfList(isDueHidden ? null : accountPayPlan.OverdueSince,accountPayPlan.PaidAhead,accountPayPlan.ToMove);
		}

		///<summary>A payment plan that is not of an insurance. False for an installment plan, which has no such number.</summary>
		public bool IsPatientPayPlan(long payPlanNum) {
			return payPlanNum!=0 && PayPlans.Any(x => x.PayPlanNum==payPlanNum && x.Type!="Insurance");
		}
		#endregion For the grids

		///<summary>The first row is the balance forward, once nothing older is left to come. As in the program there is none when it would be the only row and is 0.</summary>
		private void SetBalanceForward() {
			DataTable table=LoadData.DataSetMain.Tables["account"]!;
			if(_balanceForward==null || DateEntriesNext.Year>1880 || !Question.HasEntries || (table.Rows.Count==0 && CompareDecimal.IsZero(_balanceForward.Value))) {
				return;
			}
			DataRow dataRow=table.NewRow();
			AccountModules.SetBalForwardRow(dataRow,_balanceForward.Value,_guarantor);
			table.Rows.InsertAt(dataRow,0);
		}
	}

	///<summary>For the Service Date View window, which stands beside the Account module: the service date view of all days with the family, without the entries. The module has opened the account already.</summary>
	public sealed class ServiceDateViewQuestion:ApiListQuestion {
		private readonly AccountModuleQuestion _accountModuleQuestion;

		public ServiceDateViewQuestion(long patNum,bool isFamily)
			:this(new AccountModuleQuestion(patNum,isFamily) { HasEntries=false,Parts=AccountModuleParts.ServiceDateView })
		{
		}

		private ServiceDateViewQuestion(AccountModuleQuestion accountModuleQuestion)
			:base(ApiOperations.GetAccountModule,accountModuleQuestion.ToParameters().Select(x => (x.Key,(string?)x.Value)),isFirstPageOnly:true,path:("PatNum",accountModuleQuestion.PatNum),
				patNums:new[] { accountModuleQuestion.PatNum })
		{
			_accountModuleQuestion=accountModuleQuestion;
			IsReread=true;
		}

		///<summary>Throws ApiException when the answer cannot be used.</summary>
		public AccountModuleData Read(JsonObject jsonObject) {
			return new AccountModuleData(_accountModuleQuestion,jsonObject);
		}
	}

	public static class AccountModuleReads {
		///<summary>Whether something that the account shows is saved past the API on this computer. Nothing says then that it changed, so an account that is asked for again is read again.</summary>
		public static bool IsSavedPastApi() {
			return PatientsArea.PatientCalls.IsDirect() || !InsuranceSetup.InsuranceCalls.IsOn() || !Ledger.LedgerCalls.IsOn() || !Procs.ProceduresArea.IsOn() || !TasksArea.TaskCalls.IsOn()
				|| (ApiRouting.FuncIsRoutedOverride!=null ? !ApiRouting.FuncIsRoutedOverride(ApiArea.Claims) : ClaimsLegacySetting.TryGetOwner()!=ClaimsAreaOwner.Api);
		}

		///<summary>On the caller's thread, for what has no other way. Throws ApiException.</summary>
		public static AccountModuleData Read(AccountModuleQuestion accountModuleQuestion) {
			return new AccountModuleData(accountModuleQuestion,AppointmentCalls.Send<JsonObject>(accountModuleQuestion.MakeCall()).Value!);
		}

		///<summary>With all older entries. Each page is a call.</summary>
		public static AccountModuleData ReadWhole(AccountModuleQuestion accountModuleQuestion) {
			AccountModuleData accountModuleData=Read(accountModuleQuestion);
			while(accountModuleData.IsOlderLeft) {
				AccountModuleQuestion accountModuleQuestionOlder=accountModuleData.MakeQuestionForOlder();
				accountModuleData.AddOlder(accountModuleQuestionOlder,AppointmentCalls.Send<JsonObject>(accountModuleQuestionOlder.MakeCall()).Value!);
			}
			return accountModuleData;
		}

		///<summary>What Limited Statement Select chooses from, as AccountModules.GetSuperFamAccount gives it for these patients: up to today, one patient after the other. One question for each family.</summary>
		public static DataTable ReadEntriesForStatement(IReadOnlyList<Patient> listPatients) {
			AccountModuleParts accountModuleParts=AccountModuleParts.Signatures | (PrefC.GetBool(PrefName.StatementShowProcBreakdown) ? AccountModuleParts.Breakdown : AccountModuleParts.None);
			List<DataTable> listTables=listPatients.Select(x => x.Guarantor).Distinct()
				.Select(x => ReadWhole(new AccountModuleQuestion(x,isFamily:true,dateTo:DateTime.Today) { Parts=accountModuleParts }).MakeEntriesForStatement()).ToList();
			ILookup<long,DataRow> lookupRows=listTables.SelectMany(x => x.Rows.Cast<DataRow>()).ToLookup(x => (long)x["PatNum"]);
			DataTable table=AccountModules.MakeAccountTable();
			foreach(DataRow dataRow in listPatients.Select(x => x.PatNum).Distinct().SelectMany(x => lookupRows[x])) {
				table.ImportRow(dataRow);
			}
			return table;
		}
	}
}
