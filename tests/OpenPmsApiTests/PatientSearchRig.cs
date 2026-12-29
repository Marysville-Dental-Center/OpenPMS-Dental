// READS-S1 (docs/specs/api-reads.md, section 15.4; docs/port-notes/READS-S1.md): what the tests of Select Patient share: searchPatients over made-up patients, its screens for their budgets
// (ReadBudgets.tsv), and a queue in place of the window's thread. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>searchPatients, by the last name only.</summary>
	internal sealed class PatientSearchPractice {
		private const string PATH="/api/v1/patients/Search";
		private int _countReading;
		public List<PatientSearchRow> ListRows { get; }=new List<PatientSearchRow>();
		///<summary>While set, the answers wait for it.</summary>
		public volatile ManualResetEventSlim? HoldReads;
		public volatile bool IsDown;
		///<summary>Called before each answer.</summary>
		public Action<PatientSearch>? ActionBefore;
		public bool IsReading => Volatile.Read(ref _countReading)>0;

		public PatientSearchPractice(FakeApiServer fakeApiServer,int countPatients=0) {
			fakeApiServer.FuncRaw=Answer;
			for(int i=1;i<=countPatients;i++) {
				ListRows.Add(MakeRow(i,"Sample"+i.ToString("00000",CultureInfo.InvariantCulture)));
			}
		}

		public static PatientSearchRow MakeRow(long patNum,string lName,string fName="Sam") {
			return new PatientSearchRow { PatNum=patNum,Guarantor=patNum,LName=lName,FName=fName,PatStatus="Patient",MayOpen=true,IsExactMatch=false,HmPhone="(555)555-0101",SSN="",Birthdate=new DateOnly(1980,3,4),Age=46 };
		}

		private FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			if(recordedRequest.Method!="POST" || recordedRequest.PathAndQuery!=PATH) {
				return null;
			}
			Interlocked.Increment(ref _countReading);
			try {
				HoldReads?.Wait(TimeSpan.FromSeconds(20));
				if(IsDown) {
					return new FakeRawAnswer { Status=503,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":503}") };
				}
				PatientSearch patientSearch=JsonSerializer.Deserialize<PatientSearch>(recordedRequest.Body,ApiJson.Options)!;
				ActionBefore?.Invoke(patientSearch);
				string lName=patientSearch.LName??"";
				List<PatientSearchRow> listMatching=ListRows.Where(x => patientSearch.LNameAnywhere==true ? x.LName.Contains(lName,StringComparison.OrdinalIgnoreCase)
						: x.LName.StartsWith(lName,StringComparison.OrdinalIgnoreCase))
					.OrderByDescending(x => x.PatNum==patientSearch.InitialPatNum).ThenBy(x => x.LName,StringComparer.Ordinal).ThenBy(x => x.FName,StringComparer.Ordinal).ThenBy(x => x.PatNum).ToList();
				int offset=patientSearch.Offset??0;
				int limit=patientSearch.Limit??40;
				PatientSearchResult patientSearchResult=new PatientSearchResult { Items=listMatching.Skip(offset).Take(limit).ToList(),HasMore=listMatching.Count>offset+limit,ServerDateTime=DateTimeOffset.UtcNow };
				return new FakeRawAnswer { Body=JsonSerializer.SerializeToUtf8Bytes(patientSearchResult,ApiJson.Options),DictHeaders=new Dictionary<string,string> { ["Openpms-As-Of"]="s1.100" } };
			}
			finally {
				Interlocked.Decrement(ref _countReading);
			}
		}

		public static List<PatientSearch> GetAsked(FakeApiServer fakeApiServer) {
			return fakeApiServer.GetRequests().Where(x => x.PathAndQuery==PATH).Select(x => JsonSerializer.Deserialize<PatientSearch>(x.Body,ApiJson.Options)!).ToList();
		}
	}

	///<summary>Preferences and lists without a database, as long as they are needed.</summary>
	internal sealed class PatientSearchLists:IDisposable {
		private readonly PrefsFilled _prefsFilled=new PrefsFilled();

		public PatientSearchLists() {
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def> { new B.Def { DefNum=11,Category=B.DefCat.BillingTypes,ItemName="Standard" },
				new B.Def { DefNum=12,Category=B.DefCat.ClinicSpecialty,ItemName="Ortho" } },"Def"));
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider> { new B.Provider { ProvNum=3,Abbr="DocS" },new B.Provider { ProvNum=4,Abbr="HygE" } }));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic> { new B.Clinic { ClinicNum=2,Abbr="East" } }));
			B.Sites.FillCacheFromTable(B.Crud.SiteCrud.ListToTable(new List<B.Site> { new B.Site { SiteNum=6,Description="School" } }));
			B.DisplayFields.FillCacheFromTable(B.Crud.DisplayFieldCrud.ListToTable(new List<B.DisplayField>()));
			B.RecallTypes.FillCacheFromTable(B.Crud.RecallTypeCrud.ListToTable(new List<B.RecallType> { new B.RecallType { RecallTypeNum=8,Description="PROPHY" } }));
		}

		public void Dispose() {
			B.Defs.ClearCache();
			B.Providers.ClearCache();
			B.Clinics.ClearCache();
			B.Sites.ClearCache();
			B.DisplayFields.ClearCache();
			B.RecallTypes.ClearCache();
			_prefsFilled.Dispose();
		}
	}

	///<summary>The window's thread is whoever runs the queue.</summary>
	internal sealed class QueuedThread:SynchronizationContext {
		private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();

		public override void Post(SendOrPostCallback sendOrPostCallback,object? state) {
			_blockingCollection.Add(() => sendOrPostCallback(state));
		}

		public void RunUntil(Func<bool> func,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!func()) {
				Assert.IsTrue(stopwatch.Elapsed<TimeSpan.FromSeconds(30),"Not come: "+what);
				if(_blockingCollection.TryTake(out Action? action,20)) {
					action();
				}
			}
		}

		///<summary>What comes late comes now.</summary>
		public void Settle() {
			Stopwatch stopwatch=Stopwatch.StartNew();
			RunUntil(() => stopwatch.ElapsedMilliseconds>400,"the time");
		}
	}

	///<summary>Select Patient for the budgets: its own list asks and takes the answer; drawing it is the same both ways and is not measured.</summary>
	internal static class PatientSearchScreens {
		private const int PATIENTS=2500;
		private static readonly ConditionalWeakTable<ReadRig,Window> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Window>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Select Patient opens",x => Of(x).Search(""),x => Of(x).SearchDirect("")) { Prepare=x => Of(x).Open(),Settle=x => Of(x).Settle() };
			yield return new ReadScreen("Select Patient, a letter typed",x => Of(x).Search("Sampl"),x => Of(x).SearchDirect("Sampl")) { Prepare=x => { Of(x).Open(); Of(x).Search("Samp"); },
				Settle=x => Of(x).Settle() };
			yield return new ReadScreen("Select Patient, Get All",x => Of(x).Search("",isAll:true),x => Of(x).SearchDirect("",isAll:true)) { Prepare=x => { Of(x).Open(); Of(x).Search(""); },
				Settle=x => Of(x).Settle() };
		}

		private static Window Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Window(x));
		}

		private sealed class Window {
			private readonly QueuedThread _queuedThread=new QueuedThread();
			private PatientSearchScreen? _patientSearchScreen;
			private PatientSearchFound? _patientSearchFound;

			public Window(ReadRig readRig) {
				PatientSearchPractice patientSearchPractice=new PatientSearchPractice(readRig.Server,PATIENTS);
				if(readRig.Database!="") {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => {
						ScratchDb.Drop(dbName);
						B.Prefs.ClearCache();//the other tests of this assembly have no database
					});
					if(!B.Prefs.DictIsNull()) {
						B.Prefs.ClearCache();
					}
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					string values=string.Join(",",patientSearchPractice.ListRows.Select(x => "('"+x.LName+"','Sam','(555)555-0101','1980-03-04',0)"));
					B.DataCore.NonQ("INSERT INTO patient (LName,FName,HmPhone,Birthdate,PatStatus) VALUES "+values);
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				else {
					PatientSearchLists patientSearchLists=new PatientSearchLists();
					readRig.ListAtEnd.Add(patientSearchLists.Dispose);
				}
				ApiRows.FuncGetSessionOverride=() => readRig.Session;
				readRig.ListAtEnd.Add(() => {
					_patientSearchScreen?.Dispose();
					ApiRows.FuncGetSessionOverride=null;
				});
			}

			public void Open() {
				_patientSearchScreen?.Dispose();
				_patientSearchScreen=new PatientSearchScreen(_queuedThread,x => _patientSearchFound=x,(x,ex) => { });
			}

			private static B.PtTableSearchParams MakeParams(string lName,bool isAll) {
				return new B.PtTableSearchParams(!isAll,lName,"","","",false,"","","","","",0,false,false,DateTime.MinValue,0,"","","","","","","",showMerged:true);
			}

			public void Search(string lName,bool isAll=false) {
				_patientSearchFound=null;
				_patientSearchScreen!.Ask(MakeParams(lName,isAll),isAnew:true);
				_queuedThread.RunUntil(() => _patientSearchFound?.IsRestComing==false,"the patients");
				Assert.AreEqual(isAll ? PATIENTS : 40,_patientSearchFound!.Table.Rows.Count);
			}

			public void SearchDirect(string lName,bool isAll=false) {
				Assert.AreEqual(isAll ? PATIENTS : 40,B.Patients.GetPtDataTableFromDatabase(MakeParams(lName,isAll)).Rows.Count);
			}

			public void Settle() {
				_queuedThread.Settle();
			}
		}
	}
}
