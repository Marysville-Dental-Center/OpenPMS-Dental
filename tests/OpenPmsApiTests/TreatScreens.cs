// READS-TP (docs/port-notes/READS-TP.md, part 1): the Treatment Plan module's reading for the budget (ReadBudgets.tsv): the whole way from the question to what the module draws. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.TreatPlansArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class TreatScreens {
		private static readonly ConditionalWeakTable<ReadRig,Plans> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Plans>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Treatment Plan, change of patient",x => Of(x).Show(0),x => ReadScreen.Direct(Of(x).ReadDirect)) { Prepare=x => Of(x).Show(1) };
		}

		private static Plans Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => {
				Plans? plans=null;
				ReadScreen.Direct(() => plans=new Plans(x));
				return plans!;
			});
		}

		///<summary>Two patients, served by the rig's stand-in; where times are taken they are those of TreatDb, in a scratch database behind the rig's relay.</summary>
		private sealed class Plans {
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData> _apiScreen;
			private readonly long[] _arrayPatNums=new long[] { 10,20 };

			public Plans(ReadRig readRig) {
				Func<long,JsonObject?> funcGetAnswer=MakeEmpty;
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
					TreatDb treatDb=TreatDb.Fill();
					_arrayPatNums=new[] { treatDb.Tina.PatNum,treatDb.Dave.PatNum };
					Dictionary<long,JsonObject?> dictAnswers=_arrayPatNums.ToDictionary(x => x,x => TreatDb.GetAnswer(x,DateTime.Today));
					funcGetAnswer=x => dictAnswers[x];
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				TreatPractice treatPractice=new TreatPractice(readRig.Server,(x,y) => funcGetAnswer(x));
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",treatPractice.Num,DateTimeOffset.Now),out _);
				_apiScreen=new ApiScreen<TreatPlanModuleQuestion,TreatPlanModuleData>(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },"The Treatment Plan module",(x,y) => new TreatPlanModuleData(x,y),_ => { },(x,ex) => { });
				readRig.ListAtEnd.Add(() => {
					_apiScreen.Dispose();
					apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
				});
			}

			///<summary>A patient with nothing.</summary>
			private static JsonObject MakeEmpty(long patNum) {
				return new JsonObject { ["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(JsonValue.Create(patNum)) },["ETags"]=new JsonArray(),["AsOf"]=DateTime.Today.ToString("yyyy-MM-dd",System.Globalization.CultureInfo.InvariantCulture),
					["IsInStep"]=true,["IsSortedByTooth"]=false,["Patient"]=B.Api.Rows.ApiRowValues.ToJson(B.Api.Rows.ApiRowTables.Get<B.Patient>(),PatientsKit.MakePatient(patNum)),["HasInvalidPatPlans"]=false,
					["InvalidPatPlans"]=new JsonArray(),["PatPlans"]=new JsonArray(),["DiscountPlanSub"]=null,["DiscountPlan"]=null,["TreatPlans"]=new JsonArray(),
					["Summary"]=new JsonObject { ["Coverages"]=new JsonArray(),["DiscountPlanUsed"]=null },["PreAuths"]=new JsonArray(),["PopUps"]=new JsonArray() };
			}

			public void Show(int index) {
				_apiScreen.Ask(new TreatPlanModuleQuestion(_arrayPatNums[index],DateTime.Today));
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(_apiScreen.State!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The patient was not shown.");
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void ReadDirect() {
				TreatDb.ReadDirect(_arrayPatNums[0]);
			}
		}
	}
}
