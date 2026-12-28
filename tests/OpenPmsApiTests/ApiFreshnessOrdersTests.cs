// API-READS, piece G3 (docs/specs/api-reads.md, section 4.1): ApiFreshness in every order. A small model of the API draws a number, writes the change, sends the event and answers in single steps; the test
// goes through all orders in which the steps of the saves, the reads, the events and the waits can follow each other, and looks at each drawing against what the model really wrote.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	using Task=System.Threading.Tasks.Task;

	[TestClass]
	public class ApiFreshnessOrdersTests {
		///<summary>What one test lets happen.</summary>
		private sealed class Scenario {
			public int SavesOfOthers;
			///<summary>One own save for each: true when it names the screen.</summary>
			public bool[] OwnSaves=Array.Empty<bool>();
			///<summary>The events of the own saves cannot be written: their answers have no number.</summary>
			public bool IsOwnWithoutNumber;
			///<summary>How often each event arrives.</summary>
			public int CopiesOfEvents=1;
			///<summary>The database is restored at some moment: another series, its numbers from 1, the changes since the backup gone.</summary>
			public bool IsRestored;
			///<summary>The screen is opened and loads for the first time in the middle of it all.</summary>
			public bool IsFirstLoad;
			///<summary>Waits may end at any moment, and not only when nothing else happens.</summary>
			public bool IsTimeFree;
			///<summary>So many reads may begin while something else could happen; the rest come at the end.</summary>
			public int ReadsBetween=2;
			///<summary>The screen that a save brings waits for the thread that draws, while anything else goes on.</summary>
			public bool IsDrawnLater;
			///<summary>The own saves are of one OK: they follow each other, and only the last names the screen.</summary>
			public bool IsOneOk;
		}

		///<summary>The API's side: a number is drawn first and written later, so a higher one can be written before a lower one.</summary>
		private sealed class Model {
			public string Series="series-1";
			public int NumLast=5;
			public readonly SortedSet<int> SetWritten=new SortedSet<int> { 1,2,3,4,5 };
			///<summary>Changes whose events could not be written, as negative numbers.</summary>
			public readonly SortedSet<int> SetWithoutNumber=new SortedSet<int>();

			///<summary>The highest number that is written with all before it.</summary>
			public int GetAsOf() {
				int num=0;
				while(SetWritten.Contains(num+1)) {
					num++;
				}
				return num;
			}

			public string[] Read() {
				return SetWritten.Concat(SetWithoutNumber).Select(x => Series+":"+x).ToArray();
			}

			public void Restore() {
				Series="series-2";
				SetWritten.Clear();
				SetWritten.UnionWith(new[] { 1,2 });
				SetWithoutNumber.Clear();
				NumLast=2;
			}
		}

		private static string GetSeries(string row) {
			return row.Substring(0,row.IndexOf(':'));
		}

		private static int GetNum(string row) {
			return int.Parse(row.Substring(row.IndexOf(':')+1));
		}

		///<summary>One run of a scenario in one order.</summary>
		private sealed class Run {
			private readonly Scenario _scenario;
			private readonly FreshnessClock _clock=new FreshnessClock();
			private readonly Model _model=new Model();
			private readonly ApiFreshness _apiFreshness;
			///<summary>Each is a sequence of steps that follow each other; steps of two sequences follow in any order.</summary>
			private readonly List<IEnumerator<bool>> _listActors=new List<IEnumerator<bool>>();
			private readonly List<ApiAsOf> _listEvents=new List<ApiAsOf>();
			private readonly HashSet<string> _setOwnAnswered=new HashSet<string>();
			private string[] _arrayShown=Array.Empty<string>();
			private bool _isReading;
			public int CountReads;
			public readonly List<string> ListSteps=new List<string>();

			public Run(Scenario scenario) {
				_scenario=scenario;
				_apiFreshness=new ApiFreshness(_clock);
				if(!scenario.IsFirstLoad) {
					ApiFreshnessCall call=_apiFreshness.TryBeginRead()!;
					Draw(call,new ApiAsOf(_model.Series,5),_model.Read());
					_clock.Advance(TimeSpan.FromMinutes(1));
				}
				for(int i=0;i<scenario.SavesOfOthers;i++) {
					_listActors.Add(SaveOfOther());
				}
				if(scenario.IsOneOk) {
					_listActors.Add(SeveralOwnSaves(scenario.OwnSaves));
				}
				else {
					foreach(bool isScreenNamed in scenario.OwnSaves) {
						_listActors.Add(OwnSave(isScreenNamed));
					}
				}
				if(scenario.IsRestored) {
					_listActors.Add(Restore());
				}
			}

			private IEnumerator<bool> SaveOfOther() {
				string series=_model.Series;
				int num=++_model.NumLast;
				Note("another save draws "+num);
				yield return true;
				Write(series,num);
			}

			private IEnumerator<bool> SeveralOwnSaves(bool[] arrayScreenNamed) {
				List<ApiFreshnessCall> listCallsWaiting=new List<ApiFreshnessCall>();
				foreach(bool isScreenNamed in arrayScreenNamed.SkipLast(1)) {
					ApiFreshnessCall call=_apiFreshness.BeginSave(true);
					int num=++_model.NumLast;
					Note("own save draws "+num+", another follows");
					yield return true;
					Write(_model.Series,num);
					yield return true;
					Note("own save "+num+" answers, another follows");
					_setOwnAnswered.Add(_model.Series+":"+num);
					_apiFreshness.SaveDone(call,new ApiAsOf(_model.Series,num),isScreenHere:false);
					listCallsWaiting.Add(call);
					yield return true;
				}
				IEnumerator<bool> last=OwnSave(arrayScreenNamed.Last());
				while(last.MoveNext()) {
					yield return true;
				}
				yield return true;
				Note("the OK ends");
				listCallsWaiting.ForEach(x => _apiFreshness.SaveAnswered(x,null));
			}

			private IEnumerator<bool> OwnSave(bool isScreenNamed) {
				ApiFreshnessCall call=_apiFreshness.BeginSave(isScreenNamed);
				string series=_model.Series;
				int num=_scenario.IsOwnWithoutNumber ? -1-_model.SetWithoutNumber.Count : ++_model.NumLast;
				Note("own save draws "+num);
				yield return true;
				if(!Write(series,num)) {
					yield return true;
					Note("own save gets no answer");
					_apiFreshness.SaveFailed(call,isOutcomeUnknown:true);
					yield break;
				}
				yield return true;
				ApiAsOf asOfScreen=new ApiAsOf(_model.Series,_model.GetAsOf());
				yield return true;
				string[] arrayRows=_model.Read();
				if(GetSeries(arrayRows[0])!=asOfScreen.Series) {
					yield return true;
					Note("own save gets no answer");//the service was stopped for the restore
					_apiFreshness.SaveFailed(call,isOutcomeUnknown:true);
					yield break;
				}
				yield return true;
				ApiAsOf? asOf=_scenario.IsOwnWithoutNumber ? (ApiAsOf?)null : new ApiAsOf(asOfScreen.Series,asOfScreen.Series==series ? Math.Max(asOfScreen.Num,num) : asOfScreen.Num);
				//The service waits for the numbers before the save's own, and leaves the screen out when they don't come. Here both follow from the order of the steps.
				bool isScreenThere=isScreenNamed && asOf!=null && asOfScreen.Num>=asOf.Value.Num;
				Note("own save "+num+" answers "+(isScreenThere ? "with" : "without")+" the screen, as of "+asOf);
				if(_model.Series==series) {
					_setOwnAnswered.Add(series+":"+num);
				}
				if(isScreenThere) {
					if(_scenario.IsDrawnLater) {
						_apiFreshness.SaveDone(call,asOf,isScreenHere:true);
						yield return true;
					}
					Draw(call,asOfScreen,arrayRows,asOf);
				}
				else {
					_apiFreshness.SaveAnswered(call,asOf);
				}
			}

			private IEnumerator<bool> Restore() {
				Note("restored");
				_model.Restore();
				_setOwnAnswered.Clear();//the backup is older than these saves
				_listEvents.Add(new ApiAsOf(_model.Series,2));//the new series is heard of
				yield break;
			}

			private IEnumerator<bool> Read(ApiFreshnessCall call) {
				string[]? arrayVersion=call.IsVersionAllowed ? _arrayShown : null;
				Note("read begins"+(arrayVersion==null ? "" : " with a version"));
				yield return true;
				ApiAsOf asOf=new ApiAsOf(_model.Series,_model.GetAsOf());
				yield return true;
				string[] arrayRows=_model.Read();
				yield return true;
				_isReading=false;
				if(GetSeries(arrayRows[0])!=asOf.Series) {
					Note("read gets no answer");
					_apiFreshness.ReadFailed(call);
					yield break;
				}
				if(arrayVersion==null || !arrayVersion.SequenceEqual(arrayRows)) {
					Note("read answers, as of "+asOf);
					Draw(call,asOf,arrayRows);
					yield break;
				}
				Note("read answers unchanged, as of "+asOf);
				if(_apiFreshness.TakeUnchanged(call,asOf)==ApiFreshnessOutcome.Unchanged) {
					Assert.IsTrue(_arrayShown.SequenceEqual(arrayRows),"'Unchanged' was believed of something else than what is shown.");
				}
			}

			private bool Write(string series,int num) {
				if(_model.Series!=series) {
					Note(num+" is lost with the former database");
					return false;
				}
				Note(num+" is written");
				if(num<0) {
					_model.SetWithoutNumber.Add(num);
					return true;
				}
				_model.SetWritten.Add(num);
				for(int i=0;i<_scenario.CopiesOfEvents;i++) {
					_listEvents.Add(new ApiAsOf(series,num));
				}
				return true;
			}

			private void Draw(ApiFreshnessCall call,ApiAsOf asOf,string[] arrayRows,ApiAsOf? asOfSave=null) {
				long numBefore=_apiFreshness.Shows?.Num??0;
				void DrawRows() {
					string series=GetSeries(arrayRows[0]);
					Assert.IsEmpty(_arrayShown.Where(x => GetSeries(x)==series && GetNum(x)<=numBefore).Except(arrayRows).ToList(),"An old state is drawn: a change that was shown is gone.");
					Assert.IsFalse(_arrayShown.Length>0 && string.CompareOrdinal(series,GetSeries(_arrayShown[0]))<0,"The former database is drawn over the new one.");
					Assert.IsEmpty(_setOwnAnswered.Except(arrayRows).ToList(),"An old state is drawn: without a save of this computer that was answered.");
					_arrayShown=arrayRows;
				}
				ApiFreshnessOutcome apiFreshnessOutcome=call.IsSave ? _apiFreshness.SaveBrought(call,asOfSave,asOf,DrawRows) : _apiFreshness.Take(call,asOf,DrawRows);
				Note(apiFreshnessOutcome.ToString());
			}

			///<summary>What can happen next.</summary>
			public List<Action> GetSteps() {
				List<Action> listSteps=new List<Action>();
				foreach(IEnumerator<bool> actor in _listActors) {
					listSteps.Add(() => {
						if(!actor.MoveNext()) {
							_listActors.Remove(actor);
						}
					});
				}
				foreach(ApiAsOf asOf in _listEvents.Distinct()) {
					listSteps.Add(() => {
						Note("event "+asOf);
						_listEvents.Remove(asOf);
						_apiFreshness.NoteEvent(asOf);
					});
				}
				TimeSpan? timeSpanWait=_apiFreshness.GetWait();
				bool isNothingElse=listSteps.Count==0;
				if(timeSpanWait==TimeSpan.Zero && (isNothingElse || CountReads<_scenario.ReadsBetween)) {
					listSteps.Add(() => {
						ApiFreshnessCall? call=_apiFreshness.TryBeginRead();
						Assert.IsNotNull(call);
						Assert.IsFalse(_isReading,"Two reads at once.");
						_isReading=true;
						CountReads++;
						_listActors.Add(Read(call));
					});
				}
				if(timeSpanWait>TimeSpan.Zero && (isNothingElse || (_scenario.IsTimeFree && CountReads<_scenario.ReadsBetween))) {
					listSteps.Add(() => {
						Note("waits "+timeSpanWait);
						_clock.Advance(timeSpanWait.Value);
					});
				}
				return listSteps;
			}

			public void CheckAtRest() {
				Assert.IsFalse(_apiFreshness.IsOutOfDate,"Nothing happens any more, and something is missing.");
				Assert.IsTrue(_arrayShown.SequenceEqual(_model.Read()),"Shown at the end: "+string.Join(" ",_arrayShown)+"; written: "+string.Join(" ",_model.Read()));
			}

			private void Note(string step) {
				ListSteps.Add(step);
			}
		}

		///<summary>Runs the scenario in every order: each run repeats the choices of the one before up to the last that has another possibility, and takes that.</summary>
		private static void RunAllOrders(Scenario scenario,int countAtLeast,Action<Run>? actionCheck=null) {
			List<(int choice,int count)> listChoices=new List<(int choice,int count)>();
			int countRuns=0;
			while(true) {
				Run run=new Run(scenario);
				int place=0;
				try {
					while(true) {
						List<Action> listSteps=run.GetSteps();
						if(listSteps.Count==0) {
							break;
						}
						Assert.IsLessThan(200,place,"The screen doesn't come to rest.");
						if(place==listChoices.Count) {
							listChoices.Add((0,listSteps.Count));
						}
						listSteps[listChoices[place].choice]();
						place++;
					}
					run.CheckAtRest();
					actionCheck?.Invoke(run);
				}
				catch(AssertFailedException ex) {
					Assert.Fail(ex.Message+"\r\nThe order, run "+countRuns+":\r\n"+string.Join("\r\n",run.ListSteps));
				}
				countRuns++;
				while(listChoices.Count>0 && listChoices[^1].choice+1==listChoices[^1].count) {
					listChoices.RemoveAt(listChoices.Count-1);
				}
				if(listChoices.Count==0) {
					break;
				}
				listChoices[^1]=(listChoices[^1].choice+1,listChoices[^1].count);
			}
			Console.WriteLine(countRuns+" orders");
			Assert.IsGreaterThanOrEqualTo(countAtLeast,countRuns);
		}

		[TestMethod]
		public void OneSaveOfAnother_EventsTwice() {
			RunAllOrders(new Scenario { SavesOfOthers=1,CopiesOfEvents=2,IsTimeFree=true },5);
		}

		[TestMethod]
		public void TwoSavesOfOthers() {
			RunAllOrders(new Scenario { SavesOfOthers=2,ReadsBetween=1 },100);
		}

		[TestMethod]
		public void OwnSaveWithoutTheScreen_AndOneOfAnother() {
			RunAllOrders(new Scenario { SavesOfOthers=1,OwnSaves=new[] { false },ReadsBetween=1 },1000);
		}

		[TestMethod]
		public void OwnSaveWithTheScreen_AndOneOfAnother() {
			RunAllOrders(new Scenario { SavesOfOthers=1,OwnSaves=new[] { true },ReadsBetween=1,IsTimeFree=true },1000);
		}

		[TestMethod]
		public void OwnSaveWithTheScreen_DrawnLater_AndOneOfAnother() {
			RunAllOrders(new Scenario { SavesOfOthers=1,OwnSaves=new[] { true },ReadsBetween=1,IsDrawnLater=true },1000);
		}

		[TestMethod]
		public void TwoOwnSavesOfOneOk() {
			RunAllOrders(new Scenario { OwnSaves=new[] { true,true },ReadsBetween=1,IsOneOk=true,IsDrawnLater=true,IsTimeFree=true },500);
			RunAllOrders(new Scenario { OwnSaves=new[] { true,false },ReadsBetween=1,IsOneOk=true },20);
		}

		[TestMethod]
		public void OwnSaveWithoutANumber_AndOneOfAnother() {
			RunAllOrders(new Scenario { SavesOfOthers=1,OwnSaves=new[] { false },IsOwnWithoutNumber=true,ReadsBetween=1 },1000);
			RunAllOrders(new Scenario { SavesOfOthers=1,OwnSaves=new[] { true },IsOwnWithoutNumber=true,ReadsBetween=1 },300);
		}

		[TestMethod]
		public void FirstLoad_WithAnOwnSaveAndItsEventTwice() {
			RunAllOrders(new Scenario { OwnSaves=new[] { false },IsFirstLoad=true,CopiesOfEvents=2 },1000);
			RunAllOrders(new Scenario { OwnSaves=new[] { true },IsFirstLoad=true,CopiesOfEvents=2 },1000);
		}

		[TestMethod]
		public void DatabaseRestored_AroundASaveOfAnother() {
			RunAllOrders(new Scenario { SavesOfOthers=1,IsRestored=true },50);
		}

		[TestMethod]
		public void DatabaseRestored_AroundAnOwnSave() {
			RunAllOrders(new Scenario { OwnSaves=new[] { true },IsRestored=true,ReadsBetween=1 },200);
			RunAllOrders(new Scenario { OwnSaves=new[] { false },IsRestored=true,ReadsBetween=1 },200);
		}

		///<summary>The budget of section 1.2: no call after a save that brings its screen, one at most after any other, wherever the event comes.</summary>
		[TestMethod]
		public void CallsAfterAnOwnSave() {
			RunAllOrders(new Scenario { OwnSaves=new[] { true },CopiesOfEvents=2 },5,run => Assert.AreEqual(0,run.CountReads));
			RunAllOrders(new Scenario { OwnSaves=new[] { true },CopiesOfEvents=2,IsDrawnLater=true },5,run => Assert.AreEqual(0,run.CountReads));
			RunAllOrders(new Scenario { OwnSaves=new[] { false },CopiesOfEvents=2 },5,run => Assert.AreEqual(1,run.CountReads));
			RunAllOrders(new Scenario { OwnSaves=new[] { true,true },IsOneOk=true,IsDrawnLater=true },5,run => Assert.AreEqual(0,run.CountReads));
			RunAllOrders(new Scenario { OwnSaves=new[] { true,false },IsOneOk=true },5,run => Assert.AreEqual(1,run.CountReads));
		}

		///<summary>Answers, events and saves on threads of their own, many times: the same checks while they really run at once.</summary>
		[TestMethod]
		public void ManyThreadsAtOnce() {
			object lockModel=new object();
			Model model=new Model();
			ApiFreshness apiFreshness=new ApiFreshness(new FastClock());
			string[] arrayShown=Array.Empty<string>();
			long numShown=0;
			HashSet<string> setOwnAnswered=new HashSet<string>();
			int countDrawing=0;
			int countDrawn=0;
			int countSaving=4;
			void Draw(ApiFreshnessCall call,ApiAsOf asOf,string[] arrayRows,ApiAsOf? asOfSave=null) {
				void DrawRows() {
					Assert.AreEqual(1,Interlocked.Increment(ref countDrawing),"Two answers are drawn at once.");
					Assert.IsEmpty(arrayShown.Where(x => GetNum(x)<=numShown).Except(arrayRows).ToList(),"An old state is drawn.");
					lock(setOwnAnswered) {
						Assert.IsEmpty(setOwnAnswered.Except(arrayRows).ToList(),"An old state is drawn, without an own save.");
					}
					arrayShown=arrayRows;
					numShown=asOf.Num;
					countDrawn++;
					Interlocked.Decrement(ref countDrawing);
				}
				if(call.IsSave) {
					apiFreshness.SaveBrought(call,asOfSave,asOf,DrawRows);
				}
				else {
					apiFreshness.Take(call,asOf,DrawRows);
				}
			}
			void Save(int seed) {
				Random random=new Random(seed);
				try {
					for(int i=0;i<100;i++) {
						bool isScreenNamed=random.Next(2)==0;
						ApiFreshnessCall? call=random.Next(2)==0 ? apiFreshness.BeginSave(isScreenNamed) : null;
						int num;
						lock(lockModel) {
							num=++model.NumLast;
						}
						Thread.SpinWait(random.Next(2000));
						lock(lockModel) {
							model.SetWritten.Add(num);
						}
						ApiAsOf asOfEvent=new ApiAsOf(model.Series,num);
						Task task=Task.Run(() => {
							apiFreshness.NoteEvent(asOfEvent);
							apiFreshness.NoteEvent(asOfEvent);
						});
						ApiAsOf asOf;
						string[] arrayRows;
						lock(lockModel) {
							asOf=new ApiAsOf(model.Series,model.GetAsOf());
							arrayRows=model.Read();
						}
						if(call!=null) {
							ApiAsOf asOfSave=new ApiAsOf(asOf.Series,Math.Max(asOf.Num,num));
							if(isScreenNamed && asOf.Num>=num) {
								Draw(call,asOf,arrayRows,asOfSave);
							}
							else {
								apiFreshness.SaveAnswered(call,asOfSave);
							}
							lock(setOwnAnswered) {
								setOwnAnswered.Add(asOfEvent.Series+":"+num);
							}
						}
						task.GetAwaiter().GetResult();
					}
				}
				finally {
					Interlocked.Decrement(ref countSaving);
				}
			}
			void Read() {
				while(Volatile.Read(ref countSaving)>0 || apiFreshness.IsOutOfDate) {
					ApiFreshnessCall? call=apiFreshness.TryBeginRead();
					if(call==null) {
						Thread.Yield();
						continue;
					}
					ApiAsOf asOf;
					lock(lockModel) {
						asOf=new ApiAsOf(model.Series,model.GetAsOf());
					}
					Thread.SpinWait(500);
					string[] arrayRows;
					lock(lockModel) {
						arrayRows=model.Read();
					}
					Draw(call,asOf,arrayRows);
				}
			}
			Task[] arrayTasks=Enumerable.Range(1,4).Select(x => Task.Run(() => Save(x))).Concat(Enumerable.Range(0,2).Select(x => Task.Run(Read))).ToArray();
			Assert.IsTrue(Task.WaitAll(arrayTasks,TimeSpan.FromMinutes(2)),"The screen doesn't come to rest.");
			CollectionAssert.AreEqual(model.Read(),arrayShown);
			Assert.IsGreaterThan(1,countDrawn);
			Console.WriteLine(countDrawn+" drawn");
		}

		///<summary>A clock a thousand times as fast, so the waits don't slow the test.</summary>
		private sealed class FastClock:TimeProvider {
			public override long TimestampFrequency => TimeProvider.System.TimestampFrequency/1000;
		}
	}
}
