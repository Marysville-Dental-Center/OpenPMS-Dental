// READS-CHART (docs/specs/api-reads.md, sections 1.1 and 15.4): the Chart module's change of patient for its budget (ReadBudgets.tsv). The program's own open screen asks and takes the answer, on a thread that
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
using OpenPmsDentalBusiness.Api.Clinical;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	internal static class ChartScreens {
		private static readonly ConditionalWeakTable<ReadRig,Charts> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Charts>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Chart, change of patient",x => Of(x).Show(0),x => ReadScreen.Direct(Of(x).ReadDirect)) { Prepare=x => Of(x).Show(1) };
		}

		private static Charts Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => {
				Charts? charts=null;
				ReadScreen.Direct(() => charts=new Charts(x));
				return charts!;
			});
		}

		///<summary>Two patients, served by the rig's stand-in; where times are taken they are those of ChartDb, in a scratch database behind the rig's relay.</summary>
		private sealed class Charts {
			private Exception? _exceptionLast;
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly ApiScreen<ChartModuleQuestion,ChartModuleData> _apiScreen;
			private readonly long[] _arrayPatNums=new long[] { 10,20 };

			public Charts(ReadRig readRig) {
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				ChartPractice chartPractice=new ChartPractice(readRig.Server);
				if(readRig.Database=="") {
					B.Defs.FillCacheFromTable(B.Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
					B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
					B.Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { new B.Userod { UserNum=7,UserName="Example" } },"Userod"));//the notes' lines name who wrote them
					foreach(long patNum in _arrayPatNums) {
						chartPractice.DictAnswers[(patNum,false,false)]=ChartPractice.MakeEmpty(patNum);
					}
				}
				else {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					ChartDb chartDb=ChartDb.Fill();
					_arrayPatNums=new[] { chartDb.Anna.PatNum,chartDb.Dora.PatNum };
					chartPractice.Read(chartDb);
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				OpenPmsDentalBusiness.Api.Rows.ApiRows.FuncGetSessionOverride=() => readRig.Session;
				ApiEventStream apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				apiEventStream.History.NotePosition(new ApiEventPosition("s1",chartPractice.Num,DateTimeOffset.Now),out _);
				_apiScreen=new ApiScreen<ChartModuleQuestion,ChartModuleData>(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },"The Chart module",(x,y) => new ChartModuleData(x,y),_ => { },(x,ex) => _exceptionLast=ex??_exceptionLast);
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

			public void Show(int index) {
				_apiScreen.Ask(new ChartModuleQuestion(_arrayPatNums[index],Enum.GetValues<ChartModuleParts>().Where(x => x!=ChartModuleParts.OrthoChart && x!=ChartModuleParts.Images).Aggregate((x,y) => x|y)));
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(_apiScreen.State!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The patient was not shown. "+_exceptionLast);
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
				_apiScreen.Shown!.MakeProgNotes(new B.ChartModuleFilters(true));
			}

			///<summary>What the module asks the database for one patient: its lists, the progress notes, the plans and the pop-ups.</summary>
			public void ReadDirect() {
				long patNum=_arrayPatNums[0];
				B.PatientData patientData=new B.PatientData { PatNum=patNum };
				patientData.FillIfNeeded(Enum.GetValues<B.EnumPdTable>().Where(x => x!=B.EnumPdTable.OrthoChart && x!=B.EnumPdTable.Document && x!=B.EnumPdTable.Mount).ToArray());
				B.ChartModules.GetProgNotes(patNum,false,new B.ChartModuleFilters(true));
				B.Popups.GetForPatient(patientData.Patient);
			}
		}
	}
}
