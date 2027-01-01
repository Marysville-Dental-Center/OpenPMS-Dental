// READS-CHART (docs/port-notes/READS-CHART.md, section 4): the Perio Chart with a scratch database and the stand-in of the API: it looks the same read from either; one call fills it, and none is made for another
// exam, a copy or a save that brings the exams along; what somebody else charted never goes over what is typed. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using System.Windows.Forms;
using BPROCTests;
using CodeBase;
using DataConnectionBase;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using Crud=OpenPmsDentalBusiness.Crud;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PerioWindowTests {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.FlattenHierarchy;
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static B.Patient _patient=null!;
		private static long _perioExamNumOld;
		private static long _perioExamNumNew;

		#region The practice
		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!B.Prefs.DictIsNull()) {
				B.Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsPerioWindow").FullName;
			B.LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			long provNum=B.Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum;
			_patient=new B.Patient { LName="Sampleton",FName="Perio",PatStatus=B.PatientStatus.Patient,PriProv=provNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			foreach((string procCode,B.ToothPaintingType paintType,string toothNum,bool isHidden) in new[] { ("TIMP",B.ToothPaintingType.Implant,"8",false),("TIMP",B.ToothPaintingType.Implant,"9",true),
				("TCRN",B.ToothPaintingType.CrownDark,"8",false),("TCRN",B.ToothPaintingType.CrownDark,"14",false) })
			{
				long codeNum=B.PIn.Long(B.DataCore.GetScalar("SELECT COALESCE(MAX(CodeNum),0) FROM procedurecode WHERE ProcCode='"+procCode+"'"));
				if(codeNum==0) {
					codeNum=Crud.ProcedureCodeCrud.Insert(new B.ProcedureCode { ProcCode=procCode,Descript=procCode,AbbrDesc=procCode,PaintType=paintType,ProcCat=B.Defs.GetDefsForCategory(B.DefCat.ProcCodeCats,true)[0].DefNum });
				}
				Crud.ProcedureCrud.Insert(new B.Procedure { PatNum=_patient.PatNum,CodeNum=codeNum,ProcStatus=B.ProcStat.C,ProcDate=new DateTime(2026,1,5),DateEntryC=new DateTime(2026,1,5),ToothNum=toothNum,HideGraphics=isHidden,
					ProvNum=provNum });
			}
			Crud.ToothInitialCrud.Insert(new B.ToothInitial { PatNum=_patient.PatNum,ToothNum="17",InitialType=B.ToothInitialType.Missing });
			_perioExamNumOld=AddExam(new DateTime(2026,1,6),provNum,"First exam.",new[] { 1 },(B.PerioSequenceType.Probing,3,4),(B.PerioSequenceType.Mobility,5,2));
			_perioExamNumNew=AddExam(new DateTime(2026,3,6),provNum,"Second exam.\r\nIn two lines.",new[] { 1,16 },(B.PerioSequenceType.Probing,3,5),(B.PerioSequenceType.GingMargin,3,1),
				(B.PerioSequenceType.BleedSupPlaqCalc,3,1),(B.PerioSequenceType.MGJ,20,6));
			B.Cache.Refresh(B.InvalidType.AllLocal);
		}

		private static long AddExam(DateTime dateExam,long provNum,string note,int[] arrayTeethSkipped,params (B.PerioSequenceType perioSequenceType,int tooth,int value)[] arrayReadings) {
			long perioExamNum=Crud.PerioExamCrud.Insert(new B.PerioExam { PatNum=_patient.PatNum,ExamDate=dateExam,ProvNum=provNum,Note=note });
			B.DataCore.NonQ("UPDATE perioexam SET DateTMeasureEdit="+B.POut.DateT(dateExam.AddHours(9))+" WHERE PerioExamNum="+perioExamNum);
			B.PerioMeasures.SetSkipped(perioExamNum,arrayTeethSkipped.ToList());
			foreach((B.PerioSequenceType perioSequenceType,int tooth,int value) in arrayReadings) {
				bool isMobility=perioSequenceType==B.PerioSequenceType.Mobility;
				Crud.PerioMeasureCrud.Insert(new B.PerioMeasure { PerioExamNum=perioExamNum,SequenceType=perioSequenceType,IntTooth=tooth,ToothValue=isMobility ? value : -1,MBvalue=isMobility ? -1 : value,Bvalue=isMobility ? -1 : value,
					DBvalue=isMobility ? -1 : value,MLvalue=-1,Lvalue=-1,DLvalue=-1 });
			}
			return perioExamNum;
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				B.LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			B.Prefs.ClearCache();//the other tests of this assembly have no database
			B.Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}
		#endregion The practice

		#region The stand-in
		///<summary>getPerioChart, made while the program still reads the database, and savePerioExam, which keeps what it is sent.</summary>
		internal sealed class PerioPractice:ScreenPractice {
			public JsonObject Chart;

			internal static JsonObject MakeChart(long patNum) {
				JsonObject jsonObject=ToNode(new PerioChart { PatNum=patNum,CrownTeeth=new List<int> { 8,14 },ImplantTeeth=new List<int> { 8 },MissingTeeth=new List<string> { "17" },Exams=B.PerioExams.Refresh(patNum)
					.Select(x => new PerioChartExamsItem { PerioExamNum=x.PerioExamNum,PatNum=x.PatNum,ExamDate=DateOnly.FromDateTime(x.ExamDate),ProvNum=x.ProvNum,Note=x.Note,DateTMeasureEdit=x.DateTMeasureEdit,
						ETag="\"e"+x.PerioExamNum+"\"",SkippedTeeth=B.PerioMeasures.GetSkipped(x.PerioExamNum).ToList(),
						Measures=B.PerioMeasures.GetAllForExam(x.PerioExamNum).Where(y => y.SequenceType!=B.PerioSequenceType.SkipTooth).Select(ToReading).ToList() }).ToList() });
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) };
				return jsonObject;
			}

			public PerioPractice(PatientsKit patientsKit):base(patientsKit.Server) {
				Chart=MakeChart(_patient.PatNum);
				foreach(B.PerioExam perioExam in B.PerioExams.Refresh(_patient.PatNum)) {
					string path="/perioexams/"+perioExam.PerioExamNum;
					patientsKit.Lists.Documents[path]=ClinicalKit.ToJson(perioExam);
				}
				patientsKit.Lists.Serve(ApiOperations.SavePerioExam,call => {
					Change();
					JsonObject jsonObjectExam=GetExam(_perioExamNumNew);
					jsonObjectExam["DateTMeasureEdit"]=DateTimeOffset.Now.ToString("yyyy-MM-ddTHH:mm:sszzz");
					JsonArray jsonArray=jsonObjectExam["Measures"]!.AsArray();
					foreach(JsonNode? jsonNode in JsonNode.Parse(patientsKit.Server.GetRequests().Last(x => x.Method=="PUT").Body)!["Measures"]!.AsArray()) {
						foreach(JsonNode? jsonNodeOld in jsonArray.Where(x => (string)x!["SequenceType"]! ==(string)jsonNode!["SequenceType"]! && (int)x["IntTooth"]! ==(int)jsonNode["IntTooth"]!).ToList()) {
							jsonArray.Remove(jsonNodeOld);
						}
						jsonArray.Add(jsonNode!.DeepClone());
					}
					patientsKit.Lists.Documents["/perioexams/"+_perioExamNumNew]["DateTMeasureEdit"]=(string)jsonObjectExam["DateTMeasureEdit"]!;
					return jsonObjectExam.DeepClone().AsObject();
				},call => "/perioexams/"+_perioExamNumNew);
			}

			public JsonObject GetExam(long perioExamNum) => Chart["Exams"]!.AsArray().Select(x => x!.AsObject()).Single(x => (long)x["PerioExamNum"]! ==perioExamNum);

			private static ApiPerioReading ToReading(B.PerioMeasure x) {
				return new ApiPerioReading { SequenceType=x.SequenceType.ToString(),IntTooth=x.IntTooth,ToothValue=x.ToothValue,MBvalue=x.MBvalue,Bvalue=x.Bvalue,DBvalue=x.DBvalue,MLvalue=x.MLvalue,Lvalue=x.Lvalue,DLvalue=x.DLvalue };
			}

			protected override bool IsOfScreen(string path) => path.EndsWith("/PerioChart",StringComparison.Ordinal);

			protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
				return path!="" && !path.EndsWith("/patients/"+_patient.PatNum+"/PerioChart",StringComparison.Ordinal) ? null : Chart.DeepClone().AsObject();
			}
		}

		private sealed class Rig:IDisposable {
			private readonly PatientsKit? _kit;
			private readonly ApiEventStream? _apiEventStream;
			public readonly PerioPractice? Practice;
			public readonly FormPerio Window;

			public Rig(bool isApi,B.Patient? patient=null,Action<PerioPractice>? actionBefore=null,bool isWaited=true,Func<DictationHost>? funcDictationHost=null) {
				ScratchDb.Connect(_dbName);
				if(isApi) {
					_kit=new PatientsKit();
					Practice=new PerioPractice(_kit);
					ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Clinical;
					_apiEventStream=new ApiEventStream((x,y) => throw new InvalidOperationException(),TimeProvider.System,isPosition:true,_ => { });
					_apiEventStream.History.NotePosition(new ApiEventPosition("s1",Practice.Num,DateTimeOffset.Now),out _);
					ApiScreenSurroundings.FuncGetStreamOverride=_ => System.Threading.Tasks.Task.FromResult(_apiEventStream);
					PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
					actionBefore?.Invoke(Practice);
				}
				B.Security.CurUser=null;//the kit's is not in the database
				B.Cache.Refresh(B.InvalidType.Security);
				B.Security.CurUser=B.Userods.GetFirstOrDefault(x => !x.IsHidden);
				FormOpenDental.PatNumCur=_patient.PatNum;
				Window=new FormPerio(patient??_patient) { FuncDictationHost=funcDictationHost??(() => null!),FuncIsUserBusy=() => false,ShowInTaskbar=false,Opacity=0 };
				Window.Show();
				if(isWaited) {
					WaitUntil(() => Exams.ListGridRows.Count==2,"the exams");
				}
				Pump(50);
			}

			public PatientsKit Kit => _kit!;
			public ContrPerio Grid => WindowRig.Get<ContrPerio>(Window,"contrPerio");
			public GridOD Exams => WindowRig.Get<GridOD>(Window,"gridODExam");
			public TextBoxBase Note => WindowRig.Get<TextBoxBase>(Window,"textExamNotes");

			public static void WaitUntil(Func<bool> func,string what) {
				DateTime dateTimeEnd=DateTime.Now.AddSeconds(20);
				while(!func()) {
					Assert.IsTrue(DateTime.Now<dateTimeEnd,"Did not happen: "+what);
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public static void Pump(int ms) {
				DateTime dateTimeEnd=DateTime.Now.AddMilliseconds(ms);
				while(DateTime.Now<dateTimeEnd) {
					Application.DoEvents();
					Thread.Sleep(5);
				}
			}

			public void ClickExam(int idx) {
				Exams.SetSelected(idx,true);
				typeof(FormPerio).GetMethod("gridODExam_CellClick",FLAGS)!.Invoke(Window,new object?[] { null,null });
			}

			///<summary>Somebody else charted, and the event of it comes.</summary>
			public void Happens() {
				Practice!.Change();
				ApiEvent apiEvent=new ApiEvent { EventNum=Practice.Num,Type="periomeasure.updated",PatNum=_patient.PatNum };
				if(_apiEventStream!.History.Add(apiEvent,out _)) {
					CoveredWindowReads<PerioChartQuestion,PerioChartData> coveredWindowReads=WindowRig.Get<CoveredWindowReads<PerioChartQuestion,PerioChartData>>(Window,"_windowReads");
					(coveredWindowReads.Saved as IApiEventFollower)?.Hear(new ApiEventNews(ApiEventNewsKind.Event,apiEvent,"s1"));
				}
			}

			public List<string> TakeCalls() {
				List<string> listCalls=_kit!.Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Split('?')[0].Substring("/api/v1".Length)).ToList();
				_kit.Server.ClearRequests();
				return listCalls;
			}

			///<summary>The exams, the note, the counts, and every cell of the chart with its flags; the teeth with an implant.</summary>
			public string GetText() {
				Array arrayCells=WindowRig.Get<Array>(Grid,"_perioCellArray");
				List<string> listLines=new List<string> { Window.Text,string.Join("\n",Exams.ListGridRows.Select(x => string.Join(" | ",x.Cells.Select(y => y.Text))))+" selected "+Exams.GetSelectedIndex(),"Note: "+Note.Text,
					"Implants: "+string.Join(",",Enumerable.Range(1,32).Where(Grid.IsImplant)),"Skipped: "+string.Join(",",Grid.GetSkippedTeeth().OrderBy(x => x)) };
				listLines.AddRange(GetAll(Window).Where(x => x is TextBox && x.Name!="").Select(x => x.Name+": "+x.Text));
				foreach(FieldInfo fieldInfo in arrayCells.GetType().GetElementType()!.GetFields(FLAGS).OrderBy(x => x.Name)) {
					listLines.Add(fieldInfo.Name+": "+string.Join(";",arrayCells.Cast<object?>().Select(x => x==null ? "" : fieldInfo.GetValue(x)?.ToString())));
				}
				return string.Join("\n",listLines);
			}

			private static IEnumerable<Control> GetAll(Control control) => control.Controls.Cast<Control>().SelectMany(x => new[] { x }.Concat(GetAll(x)));

			public void Dispose() {
				Window.Dispose();
				ApiScreenSurroundings.FuncGetStreamOverride=null;
				PracticeClock.FuncGetPracticeTimeOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
				_apiEventStream?.Dispose();
				_kit?.Dispose();
			}
		}

		///<summary>What this thread asks the database in the action.</summary>
		private static List<string> GetCommands(Action action) {
			List<string> listCommands=new List<string>();
			QueryMonitor queryMonitor=new QueryMonitor { IsMonitoring=true };
			queryMonitor.Fired+=e => {
				if(e.Tag is DbQueryObj dbQueryObj) {
					listCommands.Add(dbQueryObj.Command);
				}
			};
			QueryMonitor.Monitor=queryMonitor;
			try {
				action();
			}
			finally {
				QueryMonitor.Monitor=null;//this thread's own
			}
			return listCommands;
		}
		#endregion The stand-in

		[TestMethod]
		[Timeout(180000)]
		public void ItLooksTheSame_FromTheDatabase_AndFromTheApi_ForEachExam() {
			WindowRig.Run(() => {
				List<string> listTexts=new List<string>();
				foreach(bool isApi in new[] { false,true }) {
					using Rig rig=new Rig(isApi);
					string text=rig.GetText();
					rig.ClickExam(0);
					listTexts.Add(text+"\n\n"+rig.GetText());
				}
				Assert.AreEqual(listTexts[0],listTexts[1]);
				StringAssert.Contains(listTexts[1],"Implants: 8\nSkipped: 1,16");
			});
		}

		///<summary>READS-EHR, part 8: for claims, the tooth chart and the dictation, which ask without the window.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ReadingsWithoutTheWindow_AreTheSame_FromTheDatabase_AndFromTheApi() {
			WindowRig.Run(() => {
				static string Show(List<B.PerioMeasure> listPerioMeasures) => string.Join("; ",listPerioMeasures.Select(x => string.Join(",",x.PerioExamNum,x.SequenceType,x.IntTooth,x.ToothValue,x.MBvalue,x.Bvalue,x.DBvalue,x.MLvalue,
					x.Lvalue,x.DLvalue)).OrderBy(x => x,StringComparer.Ordinal));
				string ShowAll() => string.Join(Environment.NewLine,"patient "+Show(B.PerioMeasures.GetForPatient(_patient.PatNum)),"old "+Show(B.PerioMeasures.GetAllForExam(_perioExamNumOld)),
					"new "+Show(B.PerioMeasures.GetAllForExam(_perioExamNumNew)),"skipped "+string.Join(",",B.PerioMeasures.GetSkipped(_perioExamNumNew).OrderBy(x => x)),"nobody "+Show(B.PerioMeasures.GetForPatient(0)),
					"note "+B.PerioExams.GetOnePerioExam(_perioExamNumNew).Note);
				ScratchDb.Connect(_dbName);
				string direct=ShowAll();
				StringAssert.Contains(direct,"skipped 1,16");
				using Rig rig=new Rig(isApi:true);
				Assert.AreEqual(direct,ShowAll());
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void Opening_IsOneCall_AnotherExamNone_AndNothingAsksTheDatabase() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				Assert.AreEqual("GET /patients/"+_patient.PatNum+"/PerioChart",string.Join(", ",rig.TakeCalls()));
				List<string> listCommands=GetCommands(() => {
					rig.ClickExam(0);
					Assert.AreEqual("First exam.",rig.Note.Text);
					rig.ClickExam(1);
					Rig.Pump(200);
				});
				Assert.AreEqual("",string.Join("\n",listCommands));
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls()));
			});
		}

		///<summary>A colleague has marked a tooth in the same exam, and nothing told this window yet: Skip Teeth here leaves theirs, and shows it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ATooth_ThatAColleagueMarkedAsSkipped_StaysSo() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				JsonObject jsonObjectExam=rig.Practice!.GetExam(_perioExamNumNew);
				rig.Kit.Lists.Serve(ApiOperations.SetPerioExamSkippedTeeth,call => {
					rig.Practice.Change();
					jsonObjectExam["SkippedTeeth"]=call.Body["ToothNums"]!.DeepClone();
					return jsonObjectExam.DeepClone();
				},_ => null!);
				CollectionAssert.AreEquivalent(new[] { 1,16 },rig.Grid.GetSkippedTeeth());
				jsonObjectExam["SkippedTeeth"]=new JsonArray(1,16,30);
				WindowRig.Get<System.Collections.ArrayList>(rig.Grid,"selectedTeeth").Add(5);
				rig.Grid.ToggleSkip(_perioExamNumNew);
				Assert.AreEqual("[1,5,16,30]",JsonNode.Parse(rig.Kit.Server.GetRequests().Last(x => x.Method=="PUT").Body)!["ToothNums"]!.ToJsonString());
				CollectionAssert.AreEquivalent(new[] { 1,5,16,30 },rig.Grid.GetSkippedTeeth());
			});
		}

		///<summary>Without what is worked out only when an exam is chosen, both ways: the counts, and where on the tooth a cell is.</summary>
		private static string WithoutCounts(string text) => string.Join("\n",text.Split('\n').Where(x => !new[] { "textCount","IsFacial","ProbingPosition","ToothNum" }.Any(y => x.StartsWith(y,StringComparison.Ordinal))));

		///<summary>The answer of the save brings the exams, which are what the window shows already: the cell stays where it is.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ASave_BringsTheExamsAlong_AndNothingIsReadAgain() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.TakeCalls();
				rig.Grid.ButtonPressedNumber(4);
				rig.Grid.ButtonPressedNumber(3);
				Assert.IsTrue(rig.Grid.HasUnsavedReadings);
				string cells=string.Join(",",rig.Grid.ListColRowsSelected.Select(x => x.Col+"/"+x.Row));
				B.PerioExam perioExam=rig.Grid.ListPerioExams[1];
				Assert.IsFalse(rig.Grid.SaveCurExam(perioExam));
				Assert.IsFalse(rig.Grid.HasUnsavedReadings);
				string text=rig.GetText();
				Rig.Pump(300);
				Assert.AreEqual("GET /perioexams/"+_perioExamNumNew+", PUT /perioexams/"+_perioExamNumNew+"/Measures",string.Join(", ",rig.TakeCalls()));
				Assert.AreEqual(text,rig.GetText());
				Assert.AreEqual(cells,string.Join(",",rig.Grid.ListColRowsSelected.Select(x => x.Col+"/"+x.Row)));
				rig.ClickExam(0);
				rig.ClickExam(1);
				Assert.AreEqual(WithoutCounts(text),WithoutCounts(rig.GetText()),"What was saved is in the window's own exams.");
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls()));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void ChartedElsewhere_ItShowsByItself_ButNeverOverWhatIsTyped() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Practice!.GetExam(_perioExamNumOld)["Note"]="Changed elsewhere.";
				rig.Happens();
				Rig.WaitUntil(() => rig.Exams.ListGridRows[0].Cells[2].Text=="Changed elsewhere.","the other note");
				Assert.AreEqual(1,rig.Exams.GetSelectedIndex(),"The exam shown stays.");
				rig.Note.Text="Being typed.";
				rig.Practice.GetExam(_perioExamNumOld)["Note"]="Changed again.";
				rig.TakeCalls();
				rig.Happens();
				Rig.WaitUntil(() => rig.TakeCalls().Count>0,"the question");
				Rig.Pump(500);
				Assert.AreEqual("Being typed.",rig.Note.Text);
				Assert.AreEqual("Changed elsewhere.",rig.Exams.ListGridRows[0].Cells[2].Text);
			});
		}

		private static B.PerioExam GetExamNew() => Crud.PerioExamCrud.SelectOne(_perioExamNumNew);

		///<summary>TYPED-TEXT: the exam's note is typed and its save is refused: before, the window closed without a word more, and another exam or a new one took its place in the box.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ANoteThatIsRefused_StaysInItsBox_AndTheWindowOpen() {
			List<string> listMessages=WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Kit.AddDocument(ApiRowTables.Get<B.PerioExam>(),ApiRowTables.Get<B.PerioExam>().Update!,GetExamNew());
				Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit.Server.FuncRaw;
				rig.Kit.Server.FuncRaw=x => RefuseExam(x,funcRaw);
				rig.Note.Text="Typed while the server was away.";
				rig.TakeCalls();
				rig.ClickExam(0);
				Assert.AreEqual(1,rig.Exams.GetSelectedIndex());
				Assert.AreEqual("Typed while the server was away.",rig.Note.Text);
				WindowRig.Call(rig.Window,"butAdd_Click");
				WindowRig.Call(rig.Window,"butCopyPrevious_Click");
				Assert.IsFalse(rig.TakeCalls().Any(x => x.StartsWith("POST ",StringComparison.Ordinal)),"No new exam.");
				WindowRig.CallThis(rig.Window,"FillGrid",true);//as after a box of the window
				Assert.AreEqual("Typed while the server was away.",rig.Note.Text);
				rig.Window.Close();
				Assert.IsTrue(rig.Window.Visible,"The question whether it closes all the same was answered with No.");
				rig.Kit.Server.FuncRaw=funcRaw;
				rig.TakeCalls();
				rig.Window.Close();
				Assert.IsFalse(rig.Window.Visible);
				Assert.AreEqual("Typed while the server was away.",(string?)rig.Kit.Lists.Documents["/perioexams/"+_perioExamNumNew]["Note"]);
			});
			Assert.AreEqual(5,listMessages.Count,"Four refusals and one question: "+string.Join(" | ",listMessages));
		}

		private static FakeRawAnswer? RefuseExam(RecordedRequest recordedRequest,Func<RecordedRequest,FakeRawAnswer?>? funcRaw) {
			return !recordedRequest.PathAndQuery.EndsWith("/perioexams/"+_perioExamNumNew,StringComparison.Ordinal) ? funcRaw?.Invoke(recordedRequest) : new FakeRawAnswer { Status=503,
				ContentType="application/problem+json",Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
		}

		///<summary>With the server away for everything, a note and readings typed, and settings of the window changed: the X (Alt+F4 is the same close) and a patient who is changed ask once, and Yes closes. Nobody is kept in
		///the window.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(false)]
		[DataRow(true)]
		public void WithTheServerAway_YesClosesTheWindow_AndItAsksOnce(bool isByPatientChange) {
			int countReadAgain=0;
			void ReadAgain(object? sender,ValidEventArgs e) {//as the main window, which reads the lists again
				countReadAgain++;
				throw NotRead(503);
			}
			DataValid.EventInvalid+=ReadAgain;
			List<string> listMessages;
			try {
				listMessages=CloseWithTheServerAway(isByPatientChange);
			}
			finally {
				DataValid.EventInvalid-=ReadAgain;
			}
			Assert.IsTrue(countReadAgain>0,"The setting was changed.");
			Assert.AreEqual(1,listMessages.Count(x => x.Contains("Close the window and lose them?",StringComparison.Ordinal)),string.Join(" | ",listMessages));
			Assert.AreEqual(3,listMessages.Count,"The note's refusal, the readings' and the question: "+string.Join(" | ",listMessages));
		}

		private static List<string> CloseWithTheServerAway(bool isByPatientChange) {
			return WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				rig.Kit.Server.FuncRaw=x => new FakeRawAnswer { Status=503,ContentType="application/problem+json",
					Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"The database cannot be reached\",\"status\":503}") };
				rig.Note.Text="Typed while the server was away.";
				rig.Grid.ButtonPressedNumber(4);
				Assert.IsTrue(rig.Grid.HasUnsavedReadings);
				RadioButton radioButton=WindowRig.Get<RadioButton>(rig.Window,"radioFacialsFirst");
				radioButton.Checked=!radioButton.Checked;
				if(isByPatientChange) {
					rig.Window.CloseByProgram();
				}
				else {
					rig.Window.Close();
				}
				Assert.IsFalse(rig.Window.Visible);
			},form => {//the rig presses No
				System.Windows.Forms.Button? button=form.Controls.OfType<System.Windows.Forms.Button>().FirstOrDefault(x => x.Text=="&Yes");
				button?.BeginInvoke(new Action(() => button.PerformClick()));
				return button!=null;
			});
		}

		///<summary>A window of the program with nothing in it, never seen.</summary>
		private sealed class PlainWindow:FormODBase {
			public PlainWindow() {
				ShowInTaskbar=false;
				Opacity=0;
				InitializeLayoutManager();
			}
		}

		private static ApiException NotRead(int status) => new ApiException(ApiOperations.SavePerioExam.OperationId,status,"","","The lists were not read.");

		///<summary>Outside a closing the caller still hears that the lists were not read, and so does a window that a closing one has opened; after it the closing goes on as one. A closing that was cancelled is over.</summary>
		[TestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void ListsThatCannotBeReadAgain_StopNoWindowFromClosing_AndAreSaidOtherwise(bool isModal) {
			static void ReadAgain(object? sender,ValidEventArgs e) => throw NotRead(503);
			DataValid.EventInvalid+=ReadAgain;
			try {
				WindowRig.Run(() => {
					bool isCancelled=true;
					int countOpened=0;
					int countSaid=0;
					using PlainWindow formODBase=new PlainWindow();
					formODBase.FormClosing+=(sender,e) => {
						DataValid.SetInvalid(B.InvalidType.Defs);
						using(PlainWindow formOpened=new PlainWindow()) {
							formOpened.Shown+=(sender2,e2) => {
								countOpened++;
								try {
									DataValid.SetInvalid(B.InvalidType.Defs);
								}
								catch(ApiException) {
									countSaid++;
								}
								formOpened.Close();
							};
							formOpened.FormClosing+=(sender2,e2) => DataValid.SetInvalid(B.InvalidType.Defs);
							formOpened.ShowDialog();
						}
						DataValid.SetInvalid(B.InvalidType.Defs);
						e.Cancel=isCancelled;
					};
					formODBase.FormClosed+=(sender,e) => DataValid.SetInvalid(B.InvalidType.Defs);
					void CloseTwice() {
						Assert.ThrowsExactly<ApiException>(() => DataValid.SetInvalid(B.InvalidType.Defs));
						formODBase.Close();
						Assert.IsTrue(formODBase.Visible,"Cancelled.");
						Assert.ThrowsExactly<ApiException>(() => DataValid.SetInvalid(B.InvalidType.Defs));
						isCancelled=false;
						formODBase.Close();
					}
					if(isModal) {
						Exception? exception=null;//one that leaves a handler would be Windows Forms' own window
						formODBase.Shown+=(sender,e) => {
							try {
								CloseTwice();
							}
							catch(Exception ex) {
								exception=ex;
								isCancelled=false;
								formODBase.Close();
							}
						};
						formODBase.ShowDialog();
						Assert.IsNull(exception,exception?.ToString());
					}
					else {
						formODBase.Show();
						CloseTwice();
					}
					Assert.IsFalse(formODBase.Visible);
					Assert.AreEqual(2,countOpened);
					Assert.AreEqual(2,countSaid,"The window that is opened on the way closes nothing.");
					Assert.ThrowsExactly<ApiException>(() => DataValid.SetInvalid(B.InvalidType.Defs));
				},form => form is PlainWindow);//they close themselves
			}
			finally {
				DataValid.EventInvalid-=ReadAgain;
			}
		}

		///<summary>The server's absence alone is passed over: a refusal, an answer that cannot be used and a fault of the program are seen, also while a window closes.</summary>
		[TestMethod]
		public void OnlyTheAbsenceOfTheServer_IsPassedOver() {
			Exception exception=NotRead(503);
			void ReadAgain(object? sender,ValidEventArgs e) => throw exception;
			DataValid.EventInvalid+=ReadAgain;
			try {
				foreach(int status in new[] { 0,401,500,503 }) {
					exception=NotRead(status);
					DataValid.WhileClosing(() => DataValid.SetInvalid(B.InvalidType.Defs));
				}
				foreach(Exception exceptionSeen in new Exception[] { NotRead(200),NotRead(403),new InvalidOperationException("A fault.") }) {
					exception=exceptionSeen;
					Exception? exceptionCaught=null;
					try {
						DataValid.WhileClosing(() => DataValid.SetInvalid(B.InvalidType.Defs));
					}
					catch(Exception ex) {
						exceptionCaught=ex;
					}
					Assert.AreSame(exceptionSeen,exceptionCaught);
				}
			}
			finally {
				DataValid.EventInvalid-=ReadAgain;
			}
		}

		///<summary>TYPED-TEXT: the program logs off by itself: no message stands on the screen, the window closes, and the user reads the text at the next sign-in.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow("refused")]
		[DataRow("lost")]
		public void AtAForcedLogOff_TheWindowClosesWithoutAQuestion_AndTheNoteWaitsForItsUser(string answer) {
			int countSaves=0;
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				List<string> listMessages=WindowRig.Run(() => {
					using Rig rig=new Rig(isApi:true);
					rig.Kit.AddDocument(ApiRowTables.Get<B.PerioExam>(),ApiRowTables.Get<B.PerioExam>().Update!,GetExamNew());
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit.Server.FuncRaw;
					rig.Kit.Server.FuncRaw=x => {
						if(x.Method=="GET" || !x.PathAndQuery.EndsWith("/perioexams/"+_perioExamNumNew,StringComparison.Ordinal)) {
							return funcRaw?.Invoke(x);//the save reads the exam first: without an answer to that, no save would go out, and neither row would try what it is about
						}
						Interlocked.Increment(ref countSaves);
						return answer=="lost" ? new FakeRawAnswer { IsAnswerLost=true } : new FakeRawAnswer { Status=403,ContentType="application/problem+json",
							Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":403,\"code\":\"permission_denied\"}") };
					};
					rig.Note.Text="Typed before the log-off.";
					PatientNoteL.IsLogOffForced=true;
					rig.Window.Close();
					Assert.IsFalse(rig.Window.Visible);
					Assert.AreEqual(0,listTold.Count);
					PatientNoteL.TellWaiting();
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				Assert.IsTrue(countSaves>0,"The save itself went out.");
				StringAssert.Contains(listTold.Single(),"Typed before the log-off.");
				Assert.AreEqual(answer=="lost",listTold[0].Contains("This note may have been saved, or not."),listTold[0]);
				Assert.AreEqual(answer!="lost",listTold[0].Contains("This note was not saved:"),listTold[0]);
				StringAssert.Contains(listTold.Single(),_patient.GetNameLF());
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>TYPED-TEXT: the last readings at the program's own log-off: refused they were not saved, and without an answer they may have been.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow("refused")]
		[DataRow("lost")]
		public void AtAForcedLogOff_TheLastReadingsAreTold_ToTheirUser(string answer) {
			List<string> listTold=new List<string>();
			PatientNoteL.ActionShowOverride=listTold.Add;
			try {
				List<string> listMessages=WindowRig.Run(() => {
					using Rig rig=new Rig(isApi:true);
					Func<RecordedRequest,FakeRawAnswer?>? funcRaw=rig.Kit.Server.FuncRaw;
					rig.Kit.Server.FuncRaw=x => x.Method=="GET" || !x.PathAndQuery.EndsWith("/perioexams/"+_perioExamNumNew+"/Measures",StringComparison.Ordinal) ? funcRaw?.Invoke(x)
						: answer=="lost" ? new FakeRawAnswer { IsAnswerLost=true } : new FakeRawAnswer { Status=403,ContentType="application/problem+json",
							Body=System.Text.Encoding.UTF8.GetBytes("{\"type\":\"about:blank\",\"title\":\"Not now.\",\"status\":403,\"code\":\"permission_denied\"}") };
					rig.Grid.ButtonPressedNumber(4);
					Assert.IsTrue(rig.Grid.HasUnsavedReadings);
					PatientNoteL.IsLogOffForced=true;
					rig.Window.Close();
					Assert.IsFalse(rig.Window.Visible);
					PatientNoteL.TellWaiting();
				});
				Assert.AreEqual(0,listMessages.Count,string.Join(" | ",listMessages));
				StringAssert.Contains(listTold.Single(),_patient.GetNameLF());
				Assert.AreEqual(answer=="lost",listTold[0].Contains("The last readings of this exam may have been saved, or not."),listTold[0]);
				Assert.AreEqual(answer!="lost",listTold[0].Contains("The last readings of this exam were not saved:"),listTold[0]);
			}
			finally {
				PatientNoteL.ActionShowOverride=null;
				PatientNoteL.IsLogOffForced=false;
			}
		}

		///<summary>TYPED-TEXT: a colleague saved another note of the same exam while this one was typed: before, it was written over.</summary>
		[TestMethod]
		[Timeout(180000)]
		[DataRow(true)]
		[DataRow(false)]
		public void ANoteThatAColleagueSavedToo_IsAskedAbout(bool isReplaced) {
			List<string> listQuestions=new List<string>();
			ChangedElsewhereL.FuncAskOverride=x => {
				listQuestions.Add(x);
				return isReplaced;
			};
			try {
				WindowRig.Run(() => {
					using Rig rig=new Rig(isApi:true);
					JsonObject jsonObject=rig.Kit.AddDocument(ApiRowTables.Get<B.PerioExam>(),ApiRowTables.Get<B.PerioExam>().Update!,GetExamNew());
					rig.Note.Text="Typed here.";
					jsonObject["Note"]="Saved by a colleague.";
					rig.Practice!.GetExam(_perioExamNumNew)["Note"]="Saved by a colleague.";
					rig.TakeCalls();
					rig.Happens();
					Rig.WaitUntil(() => rig.TakeCalls().Count>0,"the question");
					Rig.Pump(300);
					WindowRig.Call(rig.Window,"textExamNotes_Leave");
					Assert.AreEqual(isReplaced ? "Typed here." : "Saved by a colleague.",rig.Note.Text);
					Assert.AreEqual(isReplaced ? "Typed here." : "Saved by a colleague.",(string?)jsonObject["Note"]);
				});
			}
			finally {
				ChangedElsewhereL.FuncAskOverride=null;
			}
			StringAssert.Contains(listQuestions.Single(),"Typed here.");
			StringAssert.Contains(listQuestions.Single(),"Saved by a colleague.");
		}

		[TestMethod]
		public void AnExamWithoutItsReadings_IsRefused() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				foreach(string name in new[] { "Measures","SkippedTeeth" }) {
					JsonObject jsonObject=rig.Practice!.Chart.DeepClone().AsObject();
					jsonObject["Exams"]!.AsArray()[0]!.AsObject().Remove(name);
					Assert.ThrowsExactly<ApiException>(() => new PerioChartData(new PerioChartQuestion(_patient.PatNum),jsonObject),name);
				}
				JsonObject jsonObjectWithout=rig.Practice!.Chart.DeepClone().AsObject();
				jsonObjectWithout.Remove("ImplantTeeth");
				Assert.ThrowsExactly<ApiException>(() => new PerioChartData(new PerioChartQuestion(_patient.PatNum),jsonObjectWithout));
			});
		}

		[TestMethod]
		[Timeout(180000)]
		public void NoAnswer_IsSaid_AndTheExamsComeLater_AndTheWindowCanBeClosedMeanwhile() {
			WindowRig.Run(() => {
				using(Rig rig=new Rig(isApi:true,actionBefore:x => x.IsDown=true,isWaited:false)) {
					Rig.Pump(800);
					Assert.AreEqual(0,rig.Exams.ListGridRows.Count);
					Assert.IsFalse(rig.Grid.Enabled);
					rig.Practice!.IsDown=false;
					Rig.WaitUntil(() => rig.Exams.ListGridRows.Count==2,"the exams");
					Rig.Pump(100);
					Assert.IsTrue(rig.Grid.Enabled);
				}
				using(Rig rig=new Rig(isApi:true,actionBefore:x => x.IsDown=true,isWaited:false)) {
					rig.Window.Close();
					Assert.IsFalse(rig.Window.Visible);
				}
			});
		}

		///<summary>The exams have come, and the list of providers that their filling needs does not. The window always saves as it closes: not what was never shown.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void TheFillingGetsNoAnswer_TheWindowCloses_AndSavesNothing() {
			List<Exception> listSaid=new List<Exception>();
			WindowRig.Run(() => {
				Application.ThreadException+=(sender,e) => listSaid.Add(e.Exception);//of this thread, which ends with the test
				using ManualResetEventSlim holdReads=new ManualResetEventSlim();
				using Rig rig=new Rig(isApi:true,actionBefore:x => x.HoldReads=holdReads,isWaited:false);
				using ListsAway listsAway=new ListsAway(B.InvalidType.Providers,nameof(B.Providers));
				holdReads.Set();
				Rig.WaitUntil(() => rig.Window.IsDisposed,"the end of the window");
				Assert.AreEqual("",string.Join(", ",rig.TakeCalls().Where(x => !x.StartsWith("GET",StringComparison.Ordinal))));
			});
			Assert.AreEqual(503,((ApiException)listSaid.Single()).Status);
		}

		///<summary>The worn Perio button was pressed for this window: the press ends with it.</summary>
		[TestMethod]
		[Timeout(180000)]
		public void ClosedBeforeTheExamsCome_ThePressOfTheWornButtonEnds() {
			WindowRig.Run(() => {
				using DictationHostRig dictationHostRig=new DictationHostRig();
				dictationHostRig.WearDevices();
				dictationHostRig.Host.Start();
				using Rig rig=new Rig(isApi:true,actionBefore:x => x.IsDown=true,isWaited:false,funcDictationHost:() => dictationHostRig.Host);
				dictationHostRig.Desk.PatNumSelected=_patient.PatNum;
				dictationHostRig.Desk.PerioOpened=rig.Window;
				dictationHostRig.Press(DictationHostRig.ButtonPerio);
				Assert.AreEqual(0,dictationHostRig.ListTones.Count);
				rig.Window.CloseByProgram();//as for another patient
				Assert.AreEqual(1,dictationHostRig.ListTones.Count);
				Assert.AreEqual(OpenPmsDentalBusiness.Api.Speech.DictationTone.NotStarted,dictationHostRig.ListTones[0]);
			});
		}

		///<summary>The graphical chart draws an implant, and a crown on it, from the procedures: as the answer lists them.</summary>
		[TestMethod]
		public void TheTeethDrawn_AreThoseOfTheProcedures() {
			WindowRig.Run(() => {
				using Rig rig=new Rig(isApi:true);
				PerioTeeth perioTeeth=PerioTeeth.FromProcedures(B.Procedures.Refresh(_patient.PatNum),x => B.ProcedureCodes.GetProcCode(x));
				PerioTeeth perioTeethApi=new PerioChartData(new PerioChartQuestion(_patient.PatNum),rig.Practice!.Chart.DeepClone().AsObject()).TeethDrawn;
				CollectionAssert.AreEquivalent(perioTeeth.TeethWithImplant.ToList(),perioTeethApi.TeethWithImplant.ToList());
				CollectionAssert.AreEquivalent(perioTeeth.TeethWithCrown.ToList(),perioTeethApi.TeethWithCrown.ToList());
				CollectionAssert.AreEquivalent(new[] { 8,14 },perioTeeth.TeethWithCrown.ToList());
			});
		}
	}
}
