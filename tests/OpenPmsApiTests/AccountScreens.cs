// READS-RD6 (docs/specs/api-reads.md, sections 1.1 and 15.4): the Account module's change of patient for its budget (ReadBudgets.tsv). The program's own open screen asks and takes the answer, on a thread that
// stands for the window's; the drawing itself is the same both ways and is not measured. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class AccountScreens {
		private static readonly ConditionalWeakTable<ReadRig,Accounts> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Accounts>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Account, change of patient",x => Of(x).Show(0),x => Of(x).ReadDirect()) { Prepare=x => Of(x).Show(1) };
		}

		private static Accounts Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Accounts(x));
		}

		///<summary>Two patients, served by the rig's stand-in; where times are taken they are those of AccountDb, in a scratch database behind the rig's relay.</summary>
		private sealed class Accounts {
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly AccountModuleScreen _apiScreen;
			private readonly long[] _arrayPatNums=new long[] { 10,20 };
			private Exception? _exception;

			public Accounts(ReadRig readRig) {
				Func<long,AccountFacts?> funcGetFacts=MakeAccount;
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				if(readRig.Database=="") {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
					B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(Enumerable.Range(0,20).Select(x => new B.Def { DefNum=x+1,Category=B.DefCat.AccountColors,ItemOrder=x,ItemName="Color" }).ToList(),"Def"));
				}
				else {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					AccountDb accountDb=AccountDb.Fill();
					_arrayPatNums=new[] { accountDb.Olga.PatNum,accountDb.Anna.PatNum };
					Dictionary<long,AccountFacts> dictFacts=new[] { accountDb.Olga,accountDb.Anna }.ToDictionary(x => x.PatNum,x => AccountDb.GetFacts(x));
					funcGetFacts=x => dictFacts[x];
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				AccountFactsPractice accountFactsPractice=new AccountFactsPractice(readRig.Server) { FuncGetFacts=funcGetFacts };
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",accountFactsPractice.Num,DateTimeOffset.Now),out _);
				_apiScreen=new AccountModuleScreen(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },_ => { },_ => { },(x,ex) => _exception=ex);
				readRig.ListAtEnd.Add(() => {
					_apiScreen.Dispose();
					apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
					B.Defs.ClearCache();
				});
			}

			private static AccountFacts MakeAccount(long patNum) {
				return new AccountFacts { Members=new List<B.Patient> { new B.Patient { PatNum=patNum,Guarantor=patNum,LName="Sampleton",FName="Pat" } },PatientNote=new B.PatientNote { PatNum=patNum } };
			}

			public void Show(int index) {
				_apiScreen.Ask(new AccountModuleQuestion(_arrayPatNums[index]) { Parts=Enum.GetValues<AccountModuleParts>().Aggregate((x,y) => x|y) });
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(_apiScreen.State!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The patient was not shown. "+_exception);
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void ReadDirect() {
				AccountDb.ReadDirect(_arrayPatNums[0]);
			}
		}
	}
}
