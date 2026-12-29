// READS-S3 (docs/specs/api-reads.md, sections 1.1 and 15.4): the Family module's change of patient for its budget (ReadBudgets.tsv). The program's own open screen asks and takes the answer, on a thread that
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
using OpenPmsDentalBusiness.Api.PatientsArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class FamilyScreens {
		private static readonly ConditionalWeakTable<ReadRig,Families> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Families>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Family, change of patient",x => Of(x).Show(0),x => Of(x).ReadDirect()) { Prepare=x => Of(x).Show(1) };
		}

		private static Families Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => new Families(x));
		}

		///<summary>Two patients, served by the rig's stand-in; where times are taken they are those of FamilyDb, in a scratch database behind the rig's relay.</summary>
		private sealed class Families {
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly ApiScreen<FamilyModuleQuestion,FamilyModuleData> _apiScreen;
			private readonly long[] _arrayPatNums=new long[] { 10,20 };

			public Families(ReadRig readRig) {
				Func<long,FamilyFacts?> funcGetFacts=FamilyPractice.MakeFamily;
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				if(readRig.Database=="") {
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
				}
				else {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					FamilyDb familyDb=FamilyDb.Fill();
					_arrayPatNums=new[] { familyDb.Anna.PatNum,familyDb.Dora.PatNum };
					Dictionary<long,FamilyFacts> dictFacts=_arrayPatNums.ToDictionary(x => x,x => familyDb.GetFacts(x));
					funcGetFacts=x => dictFacts[x];
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				FamilyPractice familyPractice=new FamilyPractice(readRig.Server) { FuncGetFacts=funcGetFacts };
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",familyPractice.Num,DateTimeOffset.Now),out _);
				_apiScreen=new ApiScreen<FamilyModuleQuestion,FamilyModuleData>(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },"The Family module",(x,y) => new FamilyModuleData(x,y),_ => { },(x,ex) => { });
				readRig.ListAtEnd.Add(() => {
					_apiScreen.Dispose();
					apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
				});
			}

			public void Show(int index) {
				_apiScreen.Ask(new FamilyModuleQuestion(_arrayPatNums[index],Enum.GetValues<FamilyModuleParts>().Aggregate((x,y) => x|y)));
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(_apiScreen.State!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The patient was not shown.");
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void ReadDirect() {
				FamilyDb.ReadDirect(_arrayPatNums[0]);
			}
		}
	}
}
