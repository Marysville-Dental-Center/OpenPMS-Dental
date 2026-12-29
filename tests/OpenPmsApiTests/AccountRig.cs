// READS-RD6 (docs/specs/api-reads.md, sections 4 and 15; docs/port-notes/READS-RD6.md, part 1): what the tests of the open Account share: getAccountModule from a stand-in, with a long account in pages, and
// the program's Account without its window. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>getAccountModule over accounts of adjustments, one a day.</summary>
	internal sealed class AccountPractice:ScreenPractice {
		public const string PATH="/api/v1/accountmodules/";
		private readonly object _lock=new object();
		private readonly Dictionary<long,List<decimal>> _dictCharges=new Dictionary<long,List<decimal>>();
		///<summary>Entries that one answer has.</summary>
		public int CountInPage=1000;

		public AccountPractice(FakeApiServer fakeApiServer):base(fakeApiServer) {
		}

		public void Add(long patNum,params decimal[] arrayCharges) {
			lock(_lock) {
				if(!_dictCharges.TryGetValue(patNum,out List<decimal>? listCharges)) {
					_dictCharges[patNum]=listCharges=new List<decimal>();
				}
				listCharges.AddRange(arrayCharges);
			}
		}

		protected override bool IsOfScreen(string path) {
			return path.StartsWith(PATH,StringComparison.Ordinal);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			long patNum=long.Parse(path=="" ? dictQuery["PatNum"] : path.Substring(PATH.Length),CultureInfo.InvariantCulture);
			DateOnly dateBefore=dictQuery.TryGetValue("EntriesBefore",out string? before) ? DateOnly.Parse(before,CultureInfo.InvariantCulture) : DateOnly.MaxValue;
			decimal balance=0;
			List<AccountEntry> listEntries=new List<AccountEntry>();
			lock(_lock) {
				foreach(decimal charge in _dictCharges.GetValueOrDefault(patNum)??new List<decimal>()) {
					balance+=charge;
					listEntries.Add(new AccountEntry { Type="Adjustment",PatNum=patNum,Date=new DateOnly(2026,1,1).AddDays(listEntries.Count),Charge=charge,Balance=balance,
						Adjustment=new AccountEntryAdjustment { AdjNum=patNum*1000+listEntries.Count,AdjType=AccountRig.ADJ_TYPE } });
				}
			}
			List<AccountEntry> listOfPage=listEntries.Where(x => x.Date<dateBefore).TakeLast(CountInPage).ToList();
			B.Patient patient=new B.Patient { PatNum=patNum,Guarantor=patNum,LName="Sampleton",FName="Pat "+patNum.ToString(CultureInfo.InvariantCulture) };
			JsonObject jsonObject=new JsonObject {
				["PatNum"]=patNum,["IsFamily"]=dictQuery.ContainsKey("IsFamily"),["ETags"]=new JsonArray(),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },
				["Family"]=new JsonObject { ["Guarantor"]=patNum,["Members"]=new JsonArray(ApiRowValues.ToJson(ApiRowTables.Get<B.Patient>(),patient)) },
				["MemberFacts"]=new JsonArray(ToNode(new PatientMemberFacts { PatNum=patNum })),["OtherPatients"]=new JsonArray(),
				["PatientNote"]=ApiRowValues.ToJson(ApiRowTables.Get<B.PatientNote>(),new B.PatientNote { PatNum=patNum }),
				["Aging"]=ToNode(new AccountModuleAging { BalTotal=balance }),["InsEstimates"]=new JsonArray(),["Unearned"]=new JsonArray(),["ProblemProcs"]=new JsonArray(),
				["PayPlans"]=new JsonArray(),["RepeatCharges"]=new JsonArray(),["Balances"]=new JsonArray(ToNode(new AccountModuleBalancesItem { PatNum=patNum,Balance=balance })),
				["Entries"]=ToArray(listOfPage.Select(ToNode)),
			};
			if(listOfPage.Count>0 && listOfPage[0].Date>listEntries[0].Date) {
				jsonObject["EntriesNext"]=listOfPage[0].Date!.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			return jsonObject;
		}
	}

	///<summary>The kit's session, a clock of its own, and a queue in place of the window's thread.</summary>
	internal sealed class AccountRig:IDisposable {
		public const long ADJ_TYPE=77;
		private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
		public readonly AppointmentsApiKit Kit=new AppointmentsApiKit();
		public readonly AccountPractice Practice;
		public readonly TimersClock Clock=new TimersClock();
		public readonly ApiEventStream Stream;
		public readonly AccountModuleScreen Screen;
		public readonly List<AccountModuleData> ListDrawn=new List<AccountModuleData>();
		public readonly List<AccountModuleData> ListOlder=new List<AccountModuleData>();
		public readonly List<ScreenLoadState> ListStates=new List<ScreenLoadState>();
		///<summary>Once, at the next drawing: what happens between an answer and its older entries.</summary>
		public Action? ActionWhenDrawn;
		public Exception? ExceptionFailed;
		public long SignIn=1;

		public AccountRig() {
			List<B.Def> listDefs=Enumerable.Range(0,20).Select(x => new B.Def { DefNum=x+1,Category=B.DefCat.AccountColors,ItemOrder=x,ItemName="Color "+x.ToString(CultureInfo.InvariantCulture) }).ToList();
			listDefs.Add(new B.Def { DefNum=ADJ_TYPE,Category=B.DefCat.AdjTypes,ItemName="Synthetic adjustment",ItemValue="+" });
			B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(listDefs,"Def"));
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>()));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			Practice=new AccountPractice(Kit.Server);
			Stream=new ApiEventStream((x,y) => throw new InvalidOperationException(),Clock,isPosition:true,_ => { });
			Stream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.UnixEpoch),out _);
			Screen=new AccountModuleScreen(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(Stream),FuncGetSignIn=() => SignIn,FuncGetTimeZone=() => TimeZoneInfo.Utc,
				TimeProvider_=Clock,ActionInvoke=_queueWindow.Enqueue },Drawn,ListOlder.Add,(x,ex) => {
					ListStates.Add(x);
					ExceptionFailed=ex;
				});
		}

		private void Drawn(AccountModuleData accountModuleData) {
			ListDrawn.Add(accountModuleData);
			Action? action=ActionWhenDrawn;
			ActionWhenDrawn=null;
			action?.Invoke();
		}

		public void RunWindow() {
			while(_queueWindow.TryDequeue(out Action? action)) {
				action();
			}
		}

		///<summary>Some seconds pass, with whatever is asked and drawn in them; as many more as the program needs until it has an answer to the question.</summary>
		public void Settle(int seconds=10) {
			for(int i=0;i<seconds;i++) {
				PassASecond();
			}
			PassUntil(() => Screen.Question==null || Screen.State!=ScreenLoadState.Loading,"an answer");
			RunWindow();
		}

		///<summary>As Settle, and until the older pages are here too. The program works on an answer in threads of its own, so on a busy computer a page is not here after so many seconds of the test's clock.</summary>
		public void SettleAll(int seconds=10) {
			Settle(seconds);
			PassUntil(() => Screen.Shown?.IsOlderLeft==false,"the older pages");
			RunWindow();
		}

		private void PassASecond() {
			for(int i=0;i<4;i++) {
				Thread.Sleep(3);
				ApiEventsFollowedTests.WaitUntil(() => !Practice.IsReading,"the reads");
				RunWindow();
			}
			Clock.Advance(TimeSpan.FromSeconds(1));
		}

		private void PassUntil(Func<bool> func,string what) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(!func()) {
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(20)) {
					Assert.Fail("Timed out waiting: "+what);
				}
				PassASecond();
			}
		}

		///<summary>Opens an account, and forgets what that took.</summary>
		public void Open(long patNum) {
			Screen.Ask(new AccountModuleQuestion(patNum));
			Settle();
			Assert.AreEqual(ScreenLoadState.Shown,Screen.State,ExceptionFailed?.ToString()??"");
			Forget();
		}

		public void Forget() {
			ListDrawn.Clear();
			ListOlder.Clear();
			ListStates.Clear();
			Kit.Server.ClearRequests();
		}

		///<summary>The questions for accounts: the patient, what else was asked, and Openpms-Background.</summary>
		public List<string> GetAsked() {
			return Kit.Server.GetRequests().Where(x => x.Method=="GET").Select(x => (x.PathAndQuery.Replace(AccountPractice.PATH,"")+" "+x.GetHeader("Openpms-Background")).TrimEnd()).ToList();
		}

		public string[] GetCharges() {
			return Screen.Shown!.LoadData.DataSetMain.Tables["account"]!.Rows.Cast<DataRow>().Select(x => Convert.ToDecimal(x["chargesDouble"],CultureInfo.InvariantCulture).ToString("0",CultureInfo.InvariantCulture))
				.ToArray();
		}

		///<summary>The event of a change arrives.</summary>
		public void Happens(long num,long patNum) {
			ApiEvent apiEvent=new ApiEvent { EventNum=num,Type="adjustment.created",PatNum=patNum };
			if(Stream.History.Add(apiEvent,out _)) {
				(Screen.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
			}
		}

		public void Dispose() {
			Screen.Dispose();
			Stream.Dispose();
			Kit.Dispose();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			B.Defs.ClearCache();
			B.Providers.ClearCache();
			B.Clinics.ClearCache();
		}
	}
}
