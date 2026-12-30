// READS-CHART (docs/specs/api-reads.md, sections 1.1 and 15.4): Edit Procedure, Group Note and the Perio Chart as they open, for their budgets (ReadBudgets.tsv). The program's own open screen asks and
// takes the answer, on a thread that stands for the window's; the filling itself is the same both ways and is not measured. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	internal static class ProcedureWindowScreens {
		private static readonly ConditionalWeakTable<ReadRig,Windows> _conditionalWeakTable=new ConditionalWeakTable<ReadRig,Windows>();

		public static IEnumerable<ReadScreen> GetAll() {
			yield return new ReadScreen("Edit Procedure opens",x => Of(x).OpenEdit(),x => ReadScreen.Direct(Of(x).ReadEditDirect)) { Prepare=x => Of(x) };
			yield return new ReadScreen("Group Note opens",x => Of(x).OpenGroup(),x => ReadScreen.Direct(Of(x).ReadGroupDirect)) { Prepare=x => Of(x) };
			yield return new ReadScreen("Perio Chart opens",x => Of(x).OpenPerio(),x => ReadScreen.Direct(Of(x).ReadPerioDirect)) { Prepare=x => Of(x) };
		}

		private static Windows Of(ReadRig readRig) {
			return _conditionalWeakTable.GetValue(readRig,x => {
				Windows? windows=null;
				ReadScreen.Direct(() => windows=new Windows(x));
				return windows!;
			});
		}

		private sealed class Practice:ScreenPractice {
			public readonly Dictionary<string,JsonObject> DictAnswers=new Dictionary<string,JsonObject>();

			public Practice(FakeApiServer fakeApiServer):base(fakeApiServer) {
			}

			protected override bool IsOfScreen(string path) => DictAnswers.ContainsKey(path);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				return DictAnswers.TryGetValue(path,out JsonObject? jsonObject) ? jsonObject.DeepClone().AsObject() : null;
			}
		}

		///<summary>One patient, served by the rig's stand-in; where times are taken it is Anna of ChartDb, in a scratch database behind the rig's relay.</summary>
		private sealed class Windows {
			private Exception? _exceptionLast;
			private readonly BlockingCollection<Action> _blockingCollection=new BlockingCollection<Action>();
			private readonly ApiEventStream _apiEventStream;
			private readonly long _patNum=10;
			private readonly long _procNum=31;
			private readonly long _procNumGroup=32;

			public Windows(ReadRig readRig) {
				if(!B.Prefs.DictIsNull()) {
					B.Prefs.ClearCache();
				}
				Practice practice=new Practice(readRig.Server);
				if(readRig.Database=="") {
					B.Prefs.FillCacheFromTable(Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
					B.Defs.FillCacheFromTable(Crud.DefCrud.ListToTable(new List<B.Def>(),"Def"));
					B.ProcedureCodes.FillCacheFromTable(Crud.ProcedureCodeCrud.ListToTable(new List<B.ProcedureCode> { new B.ProcedureCode { CodeNum=41,ProcCode=B.ProcedureCodes.GroupProcCode } },"ProcedureCode"));
					Serve(practice,MakeEditEmpty(),MakeGroupEmpty(),
						ToCovered(new PerioChart { PatNum=_patNum },_patNum));
				}
				else {
					string dbName=ScratchDb.NewName();
					readRig.ListAtEnd.Add(() => ScratchDb.Drop(dbName));
					ScratchDb.Create(dbName);
					B.Cache.Refresh(B.InvalidType.AllLocal);
					ChartDb chartDb=ChartDb.Fill();
					_patNum=chartDb.Anna.PatNum;
					_procNum=chartDb.ProcNumDone;
					_procNumGroup=AddGroup(chartDb);
					AddExams();
					Serve(practice,ProcedureWindowTests.ProcPractice.MakeEdit(_procNum),ProcedureWindowTests.ProcPractice.MakeGroup(_procNumGroup),PerioWindowTests.PerioPractice.MakeChart(_patNum));
					new DataConnection().SetDb(readRig.Database,ScratchDb.GetDatabase(dbName),"root","","","",DatabaseType.MySql,true,DevDbTls.GetSslCa("127.0.0.1"));
				}
				B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
				PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
				ApiRows.FuncGetSessionOverride=() => readRig.Session;
				_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
				_apiEventStream.History.NotePosition(new ApiEventPosition("s1",practice.Num,DateTimeOffset.Now),out _);
				readRig.ListAtEnd.Add(() => {
					_apiEventStream.Dispose();
					PracticeClock.FuncGetPracticeTimeOverride=null;
					ApiRows.FuncGetSessionOverride=null;
					B.Security.CurUser=null;
					B.Prefs.ClearCache();
					B.Defs.ClearCache();
					B.ProcedureCodes.ClearCache();
				});
			}

			private void Serve(Practice practice,JsonObject jsonObjectEdit,JsonObject jsonObjectGroup,JsonObject jsonObjectPerio) {
				practice.DictAnswers["/api/v1/procedurelogs/"+_procNum+"/EditData"]=jsonObjectEdit;
				practice.DictAnswers["/api/v1/procedurelogs/"+_procNumGroup+"/GroupNote"]=jsonObjectGroup;
				practice.DictAnswers["/api/v1/patients/"+_patNum+"/PerioChart"]=jsonObjectPerio;
			}

			private static JsonObject ToCovered(object value,long patNum) {
				JsonObject jsonObject=ScreenPractice.ToNode(value);
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) };
				return jsonObject;
			}

			private JsonObject MakeGroupEmpty() {
				JsonObject jsonObject=ToCovered(new ProcedureGroupNoteWindow { ProcNum=_procNumGroup,PatNum=_patNum,ProcStatus="EC",ETag="\"g1\"",IsLocked=false,IsSigned2=false },_patNum);
				return jsonObject;
			}

			private JsonObject MakeEditEmpty() {
				JsonObject jsonObject=ToCovered(new OpenPmsDentalBusiness.Api.ProcedureEditData { ProcNum=_procNum,PatNum=_patNum },_patNum);
				JsonObject jsonObjectProcedure=ApiRowValues.ToJson(ApiRowTables.Get<B.Procedure>(),new B.Procedure { ProcNum=_procNum,PatNum=_patNum,CodeNum=41,ProcStatus=B.ProcStat.TP });
				jsonObjectProcedure["ETag"]="\"p1\"";
				jsonObjectProcedure["IsLingualClassV"]=false;
				jsonObject["Procedure"]=jsonObjectProcedure;
				return jsonObject;
			}

			private static long AddGroup(ChartDb chartDb) {
				B.Procedure procedure=new B.Procedure { PatNum=chartDb.Anna.PatNum,CodeNum=B.ProcedureCodes.GetCodeNum(B.ProcedureCodes.GroupProcCode),ProcStatus=B.ProcStat.EC,ProcDate=ChartDb.DateDone,
					DateTP=ChartDb.DateDone,DateEntryC=ChartDb.DateDone,ProvNum=chartDb.Anna.PriProv,UnitQty=1 };
				long procNum=Crud.ProcedureCrud.Insert(procedure);
				Crud.ProcNoteCrud.Insert(new B.ProcNote { PatNum=procedure.PatNum,ProcNum=procNum,Note="Sample note of the visit." });
				foreach(long procNumLinked in new[] { chartDb.ProcNumDone,chartDb.ProcNumLocked }) {
					Crud.ProcGroupItemCrud.Insert(new B.ProcGroupItem { GroupNum=procNum,ProcNum=procNumLinked });
				}
				return procNum;
			}

			///<summary>Six exams with the depths of every tooth: the size of an answer of a patient of some years.</summary>
			private void AddExams() {
				for(int i=0;i<6;i++) {
					long perioExamNum=Crud.PerioExamCrud.Insert(new B.PerioExam { PatNum=_patNum,ExamDate=ChartDb.DateDone.AddMonths(-6*i),ProvNum=B.Providers.GetFirst(true).ProvNum });
					for(int tooth=1;tooth<=32;tooth++) {
						foreach(B.PerioSequenceType perioSequenceType in new[] { B.PerioSequenceType.Probing,B.PerioSequenceType.GingMargin }) {
							Crud.PerioMeasureCrud.Insert(new B.PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=tooth,ToothValue=-1,MBvalue=3,Bvalue=2,DBvalue=3,MLvalue=3,Lvalue=2,
								DLvalue=4 });
						}
					}
				}
			}

			private void Open<TQuestion,TData>(TQuestion question,Func<TQuestion,JsonObject,TData> funcMake) where TQuestion:class,IApiScreenAsked,IEquatable<TQuestion> where TData:class {
				using ApiScreen<TQuestion,TData> apiScreen=new ApiScreen<TQuestion,TData>(new ApiScreenSurroundings { FuncGetStream=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream),FuncGetSignIn=() => 1,
					FuncGetTimeZone=() => TimeZoneInfo.Local,ActionInvoke=_blockingCollection.Add },"The window",funcMake,_ => { },(x,ex) => _exceptionLast=ex??_exceptionLast);
				apiScreen.Ask(question);
				System.Diagnostics.Stopwatch stopwatch=System.Diagnostics.Stopwatch.StartNew();
				while(apiScreen.State!=ScreenLoadState.Shown) {
					Assert.IsTrue(stopwatch.ElapsedMilliseconds<30000,"The window was not filled. "+_exceptionLast);
					if(_blockingCollection.TryTake(out Action? action,50)) {
						action();
					}
				}
			}

			public void OpenEdit() {
				Open(new ProcedureEditQuestion(_procNum,_patNum),(x,y) => new OpenPmsDentalBusiness.Api.Procs.ProcedureEditData(x,y));
			}

			public void OpenGroup() {
				Open(new GroupNoteQuestion(_procNumGroup,_patNum),(x,y) => new GroupNoteData(x,y));
			}

			public void OpenPerio() {
				Open(new PerioChartQuestion(_patNum),(x,y) => new PerioChartData(x,y));
			}

			///<summary>What the window asks the database for as it opens.</summary>
			public void ReadEditDirect() {
				B.Procedure procedure=B.Procedures.GetOneProc(_procNum,true);
				B.Family family=B.Patients.GetFamily(_patNum);
				B.ProcEdit.GetLoadData(procedure,family.GetPatient(_patNum),family);
				B.ProcLingualClassVs.GetForProcs(new List<long> { _procNum });
				B.ToothInitials.GetPatientData(_patNum);
			}

			public void ReadGroupDirect() {
				B.Procedures.GetOneProc(_procNumGroup,true);
				List<B.ProcGroupItem> listProcGroupItems=B.ProcGroupItems.GetForGroup(_procNumGroup);
				B.Procedures.GetManyProc(listProcGroupItems.Select(x => x.ProcNum).ToList(),false);
				B.ProcLingualClassVs.GetForProcs(listProcGroupItems.Select(x => x.ProcNum).ToList());
			}

			public void ReadPerioDirect() {
				B.Procedures.Refresh(_patNum);
				B.ToothInitials.GetPatientData(_patNum);
				List<B.PerioExam> listPerioExams=B.PerioExams.Refresh(_patNum);
				B.PerioMeasures.GetForPatient(_patNum);
				listPerioExams.ForEach(x => B.PerioMeasures.GetSkipped(x.PerioExamNum));
			}
		}
	}
}
