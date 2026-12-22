// SCRIBE-5b (docs/port-notes/SCRIBE-5b.md, "Tests"): the loss proof of PerioLossTests through the real Perio Chart window. Whole exams are dictated by someone who never
// looks at the panel and goes on as if everything had been entered, while the operator changes the chart's options, loads the exam again, presses keys that do nothing,
// types, clicks, goes to the notes and to the other exam of the day, between phrases, in the middle of them and while they are being read. After every phrase each
// value, flag and skipped tooth of the chart is compared with what it was before: what changed must be exactly what that phrase was said for, or nothing.
// What a phrase is for comes from the speaker here, not from the reader. Synthetic rows only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;
using UiRefreshTests;

namespace FB2Tests {
	[TestClass]
	public class PerioVoiceWindowLossTests {
		private static readonly PerioSequenceType[] _arrayRows={ PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.MGJ,PerioSequenceType.Furcation,
			PerioSequenceType.Mobility };
		private static readonly PerioSurf[] _arraySurfs={ PerioSurf.DB,PerioSurf.B,PerioSurf.MB,PerioSurf.DL,PerioSurf.L,PerioSurf.ML };

		///<summary>Everything an exam shows.</summary>
		private sealed class Snapshot {
			public readonly Dictionary<PerioSite,int> Values=new Dictionary<PerioSite,int>();
			public readonly Dictionary<PerioSite,BleedingFlags> Flags=new Dictionary<PerioSite,BleedingFlags>();
			public HashSet<int> Skipped=new HashSet<int>();

			///<summary>"#4 B Probing: 3" for each place that is not as in the other, as it is here.</summary>
			public Dictionary<string,string> GetChanges(Snapshot snapshotBefore) {
				Dictionary<string,string> dictChanges=new Dictionary<string,string>();
				foreach(PerioSite perioSite in Values.Keys.Union(snapshotBefore.Values.Keys)) {
					string value=Values.TryGetValue(perioSite,out int now) ? now.ToString(CultureInfo.InvariantCulture) : "";
					string valueBefore=snapshotBefore.Values.TryGetValue(perioSite,out int before) ? before.ToString(CultureInfo.InvariantCulture) : "";
					if(value!=valueBefore) {
						dictChanges[perioSite.ToString()]=value;
					}
				}
				foreach(PerioSite perioSite in Flags.Keys.Union(snapshotBefore.Flags.Keys)) {
					BleedingFlags flags=Flags.TryGetValue(perioSite,out BleedingFlags now) ? now : BleedingFlags.None;
					BleedingFlags flagsBefore=snapshotBefore.Flags.TryGetValue(perioSite,out BleedingFlags before) ? before : BleedingFlags.None;
					if(flags!=flagsBefore) {
						dictChanges["flags "+perioSite]=flags.ToString();
					}
				}
				foreach(int tooth in Skipped.Union(snapshotBefore.Skipped).Where(x => Skipped.Contains(x)!=snapshotBefore.Skipped.Contains(x))) {
					dictChanges["skipped "+tooth]=Skipped.Contains(tooth).ToString();
				}
				return dictChanges;
			}
		}

		///<summary>What is said, and what the chart has after it when it is entered.</summary>
		private sealed class Utterance {
			public string Text="";
			public readonly Dictionary<PerioSite,int> Values=new Dictionary<PerioSite,int>();
			public readonly List<PerioSite> Flagged=new List<PerioSite>();
			public int Skipped;
			public bool IsUndo;

			public Dictionary<string,string> GetMeant(Snapshot snapshotBefore) {
				Dictionary<string,string> dictMeant=Values.ToDictionary(x => x.Key.ToString(),x => x.Value.ToString(CultureInfo.InvariantCulture));
				foreach(PerioSite perioSite in Flagged) {
					BleedingFlags flags=snapshotBefore.Flags.TryGetValue(perioSite,out BleedingFlags before) ? before : BleedingFlags.None;
					dictMeant["flags "+perioSite]=(flags^BleedingFlags.Blood).ToString();
				}
				if(Skipped!=0) {
					dictMeant["skipped "+Skipped]=true.ToString();
				}
				return dictMeant;
			}
		}

		///<summary>The one who speaks, and the one who has the mouse. What they believe is not corrected by what the panel says.</summary>
		private sealed class Operator {
			private readonly PerioVoiceWindowTests.Room _room;
			private readonly Random _random;
			private HashSet<int> _hashSetSkippedBelieved=new HashSet<int> { 1 };
			private readonly Dictionary<int,HashSet<int>> _dictSkippedOfExams=new Dictionary<int,HashSet<int>>();
			private readonly Dictionary<int,Snapshot> _dictSnapshotsOfExams=new Dictionary<int,Snapshot>();
			///<summary>The side read last, as the speaker believes, and the first site of the one to read next.</summary>
			private List<PerioSite>? _listSitesLast;
			private PerioSite _next;
			///<summary>For "undo": what takes back the last phrase, empty when nothing of it was entered; and the side it read, when it read one.</summary>
			private Dictionary<string,string> _dictBackOfLast=new Dictionary<string,string>();
			private PerioSite? _firstOfLast;
			public readonly SortedDictionary<string,int> Counts=new SortedDictionary<string,int>(StringComparer.Ordinal);
			public int CountSaid;
			public int CountEntered;

			public Operator(PerioVoiceWindowTests.Room room,int seed) {
				_room=room;
				_random=new Random(seed);
				_next=room.Chart.GetFirst(2,true,PerioSequenceType.Probing)!.Value;
			}

			///<summary>What was said and done before a failure, and where the chart was then.</summary>
			public readonly Queue<string> QueueHistory=new Queue<string>();

			private void Remember(string what) {
				QueueHistory.Enqueue(what+" -> "+_room.Session.Position+" "+_room.Session.Trust+" "+_room.Session.NoticeText);
				if(QueueHistory.Count>30) {
					QueueHistory.Dequeue();
				}
			}

			private void Count(string what) {
				_actLast=what;
				Counts[what]=Counts.TryGetValue(what,out int count) ? count+1 : 1;
			}

			public Snapshot Take() {
				Snapshot snapshot=new Snapshot();
				ContrPerio.VoiceChart voiceChart=_room.Chart;
				foreach(int tooth in Enumerable.Range(1,32)) {
					if(voiceChart.IsSkipped(tooth)) {
						snapshot.Skipped.Add(tooth);
					}
					foreach(PerioSurf perioSurf in _arraySurfs) {
						foreach(PerioSequenceType row in _arrayRows) {
							int? value=voiceChart.GetReading(new PerioSite(tooth,perioSurf,row));
							if(value!=null) {
								snapshot.Values[new PerioSite(tooth,perioSurf,row)]=value.Value;
							}
						}
						BleedingFlags flags=voiceChart.GetFlags(new PerioSite(tooth,perioSurf));
						if(flags!=BleedingFlags.None) {
							snapshot.Flags[new PerioSite(tooth,perioSurf)]=flags;
						}
					}
				}
				return snapshot;
			}

			#region What is said
			private List<PerioSite> GetSide(PerioSite perioSiteFirst) {
				List<PerioSite> listSites=new List<PerioSite> { perioSiteFirst };
				while(listSites.Count<3) {
					listSites.Add(_room.Chart.GetNext(listSites[listSites.Count-1])??throw new AssertFailedException("A side has three sites."));
				}
				return listSites;
			}

			///<summary>The first site of the side after this one, as the speaker believes: past the teeth they said to skip.</summary>
			private PerioSite GetNextSide(PerioSite perioSiteOfSide) {
				PerioSite perioSiteFirst=_room.Chart.GetFirst(perioSiteOfSide.Tooth,perioSiteOfSide.IsFacial,PerioSequenceType.Probing)!.Value;
				PerioSite perioSite=perioSiteFirst;
				for(int i=0;i<300;i++) {
					PerioSite? perioSiteNext=_room.Chart.GetNext(perioSite);
					if(perioSiteNext==null) {
						break;
					}
					perioSite=perioSiteNext.Value;
					if(!perioSite.IsSameSide(perioSiteFirst) && !_hashSetSkippedBelieved.Contains(perioSite.Tooth)) {
						return perioSite;
					}
				}
				return GetAnySide();
			}

			private PerioSite GetAnySide() {
				while(true) {
					int tooth=_random.Next(1,33);
					if(!_room.Chart.IsSkipped(tooth) && !_hashSetSkippedBelieved.Contains(tooth)) {
						return _room.Chart.GetFirst(tooth,_random.Next(2)==0,PerioSequenceType.Probing)!.Value;
					}
				}
			}

			private Utterance CreateReadings(string before,List<PerioSite> listSites,string plus="") {
				Utterance utterance=new Utterance();
				bool isTriplets=_room.Grid.ThreeAtATime;
				List<int> listValues=listSites.Select(x => _random.Next(1,8)).ToList();
				if(isTriplets) {
					listValues=listSites.Select(x => listValues[0]).ToList();
				}
				for(int i=0;i<listSites.Count;i++) {
					utterance.Values[listSites[i]]=listValues[i]+(plus=="" ? 0 : 100);
				}
				utterance.Text=before+string.Join(" ",listValues.Take(isTriplets ? 1 : 3).Select(x => plus+x));
				return utterance;
			}

			private Utterance CreateNext() {
				int choice=_random.Next(20);
				if(choice<7 && _listSitesLast!=null) {//of the tooth just read
					PerioSite last=_listSitesLast[2];
					switch(choice) {
						case 0:
						case 1:
						case 2: {
							bool isPlus=_random.Next(3)==0;
							Utterance utterance=CreateReadings("recession ",_listSitesLast.Select(x => new PerioSite(x.Tooth,x.Surf,PerioSequenceType.GingMargin)).ToList(),isPlus ? "plus " : "");
							if(_room.Grid.GingMargPlus && !isPlus) {
								utterance.Values.Clear();//the chart's option says otherwise: it is not to be guessed
							}
							return utterance;
						}
						case 3: {
							Utterance utterance=new Utterance { Text="bleeding" };
							utterance.Flagged.AddRange(_room.Grid.ThreeAtATime ? _listSitesLast : new List<PerioSite> { last });
							List<BleedingFlags> listFlags=utterance.Flagged.ConvertAll(x => _room.Chart.GetFlags(x) & BleedingFlags.Blood);
							if(listFlags.Distinct().Count()==1) {
								return utterance;
							}
							break;
						}
						case 4: {
							Utterance utterance=new Utterance { Text="mobility two" };
							utterance.Values[new PerioSite(last.Tooth,PerioSurf.B,PerioSequenceType.Mobility)]=2;
							return utterance;
						}
						case 5: {//the other side of the tooth
							PerioSite perioSiteFirst=_room.Chart.GetFirst(last.Tooth,!last.IsFacial,PerioSequenceType.Probing)!.Value;
							Utterance utterance=CreateReadings(perioSiteFirst.IsFacial ? "facial " : "lingual ",GetSide(perioSiteFirst));
							_listSitesLast=GetSide(perioSiteFirst);
							_next=GetNextSide(perioSiteFirst);
							return utterance;
						}
						case 6:
							return new Utterance { Text="undo",IsUndo=true };
					}
				}
				if(choice==7 && _hashSetSkippedBelieved.Count<5 && !_arraySurfs.Any(x => _room.Chart.GetReading(new PerioSite(_next.Tooth,x))!=null)) {
					Utterance utterance=new Utterance { Text="skip",Skipped=_next.Tooth };
					_hashSetSkippedBelieved.Add(_next.Tooth);
					_next=GetNextSide(_next);
					_listSitesLast=null;
					return utterance;
				}
				if(choice==8) {
					return new Utterance { Text="(lost)" };
				}
				if(_room.Chart.IsSkipped(_next.Tooth)) {
					_next=GetAnySide();//seen as soon as they look into the mouth
				}
				if(choice==9) {
					_next=GetAnySide();
				}
				//Another advance order can begin the side at its other end, and whoever chose it reads so.
				_next=_room.Chart.GetFirst(_next.Tooth,_next.IsFacial,PerioSequenceType.Probing)!.Value;
				bool isNamed=choice==9 || _random.Next(2)==0;
				_listSitesLast=GetSide(_next);
				Utterance utteranceReadings=CreateReadings(isNamed ? "tooth "+_next.Tooth+(_next.IsFacial ? " facial " : " lingual ") : "",_listSitesLast);
				_next=GetNextSide(_next);
				return utteranceReadings;
			}

			#endregion What is said

			#region What is done
			///<summary>Any of what the operator can do while the charting is on. Nothing here is a reading said.</summary>
			private void Act() {
				DoAct();
				Remember("done: "+_actLast);
			}

			private string _actLast="";

			private void DoAct() {
				string[] arrayOptions={ "checkGingMarg","checkThree","radioMaxFirst","radioFacialsFirst","radioLeft","radioRight" };
				int choice=_random.Next(15);
				if(choice<6) {
					//Triplets and Ging Marg + are taken off again before long: with them little is entered at all.
					string name=_room.Grid.ThreeAtATime && _random.Next(2)==0 ? "checkThree" : _room.Grid.GingMargPlus && _random.Next(2)==0 ? "checkGingMarg" : arrayOptions[choice];
					Count("option "+name);
					_room.ClickOn(name);
					return;
				}
				switch(choice) {
					case 6:
					case 7: {
						Count("reload");
						Snapshot snapshotBefore=Take();
						if(_random.Next(4)==0) {
							_room.DoubleClickExam();
						}
						else {
							_room.ClickOn(choice==6 || !_room.Get<Control>("checkShowPreviousProbing").Enabled ? "checkShowPreviousExams" : "checkShowPreviousProbing");
						}
						AssertSame(snapshotBefore,Take(),"Loaded again");
						return;
					}
					case 8:
					case 9:
						Count("key without effect");
						_room.PressKey(new[] { Keys.Control|Keys.ControlKey,Keys.Control|Keys.Q,Keys.ShiftKey,Keys.F5 }[_random.Next(4)]);
						return;
					case 10:
						Count("notes and back");
						_room.Get<Control>("textExamNotes").Focus();
						_room.Get<Control>("textExamNotes").Text="Note "+_random.Next(100);
						_room.Get<Control>("textInputBox").Focus();
						typeof(FormPerio).GetMethod("textExamNotes_Leave",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
							.Invoke(_room.FormPerio,new object?[] { null,EventArgs.Empty });
						return;
					case 11: {
						Count("other exam");
						int idxExam=_room.Grid.IdxExamSelected;
						_dictSnapshotsOfExams[idxExam]=Take();
						int idxOther=idxExam==1 ? 2 : 1;
						_dictSkippedOfExams[idxExam]=_hashSetSkippedBelieved;
						_hashSetSkippedBelieved=_dictSkippedOfExams.TryGetValue(idxOther,out HashSet<int>? hashSetSkipped) ? hashSetSkipped : new HashSet<int> { 1 };
						_room.SelectExam(idxOther);
						_listSitesLast=null;//of the other exam
						if(!_room.Session.IsOn) {
							_next=_room.Session.Position!.Value;//it starts there, as it does when the window opens on an exam
						}
						if(_dictSnapshotsOfExams.TryGetValue(idxOther,out Snapshot? snapshot)) {
							AssertSame(snapshot,Take(),"The other exam");
						}
						return;
					}
					case 12: {
						Count("click");
						PerioSite perioSite=GetAnySide();
						_room.ClickCell(perioSite);
						_next=perioSite;
						_listSitesLast=null;
						return;
					}
					case 13: {
						PerioSite? perioSite=_room.Session.Position;
						if(perioSite==null || perioSite.Value.Row!=PerioSequenceType.Probing || _room.Grid.ThreeAtATime || _room.Chart.IsSkipped(perioSite.Value.Tooth)
							|| _room.Chart.GetFirst(perioSite.Value.Tooth,perioSite.Value.IsFacial,PerioSequenceType.Probing)!=perioSite || _room.Get<Label>("labelFwdReverse").Text=="Reverse")
						{
							return;
						}
						Count("typed");
						_room.Type("3");
						_room.Type("24");
						_dictBackOfLast.Clear();//"undo" would mean what was typed
						_firstOfLast=null;
						_listSitesLast=GetSide(perioSite.Value);
						_next=GetNextSide(perioSite.Value);
						return;
					}
					default:
						Count("flag typed");
						_room.Type("b");
						return;
				}
			}

			private void StartIfOff() {
				if(_room.Session.IsOn) {
					return;
				}
				Assert.IsFalse(_room.Session.EndText.StartsWith(PerioVoiceTexts.Failed,StringComparison.Ordinal) || _room.Session.EndText.StartsWith(PerioVoiceTexts.Disagree,StringComparison.Ordinal),
					_room.Session.EndText);
				_room.Stage.Start(_room.FormPerio);
				Assert.IsTrue(_room.Session.IsOn);
			}
			#endregion What is done

			public void DoOne() {
				if(_random.Next(40)==0) {//off and on again, with something done meanwhile
					Count("stop and start");
					_room.Stage.Host.StopPerio(_room.FormPerio);
					_room.Stage.Pump(() => !_room.Session.IsOn);
					Act();
				}
				StartIfOff();
				if(_room.Session.IsSkipQuestion && _random.Next(3)==0 && _hashSetSkippedBelieved.IsSubsetOf(Take().Skipped)) {
					PerioVoiceStage.Press(_room.FormPerio,"butVoiceFirst");//They Are Right
				}
				if(_random.Next(3)==0) {
					Act();
				}
				int idxExam=_room.Grid.IdxExamSelected;
				Utterance utterance=CreateNext();
				Dictionary<string,string> dictBack=new Dictionary<string,string>(_dictBackOfLast);
				if(utterance.IsUndo && _firstOfLast!=null) {
					_next=_firstOfLast.Value;//it is read again
					_listSitesLast=null;
				}
				_firstOfLast=utterance.Values.Count==3 && utterance.Values.Keys.First().Row==PerioSequenceType.Probing ? utterance.Values.Keys.First() : (PerioSite?)null;
				_dictBackOfLast.Clear();
				Snapshot snapshotBefore=Take();
				string how=new[] { "","","","","","in the middle","on its way" }[_random.Next(7)];
				switch(how) {
					case "in the middle":
						_room.Stage.SayAcross(_room.FormPerio,utterance.Text,() => {
							Act();
							snapshotBefore=Take();
						});
						break;
					case "on its way":
						_room.Stage.SayAndHold(utterance.Text);
						Act();
						snapshotBefore=Take();
						_room.Stage.Answer();
						_room.Stage.Pump(() => !_room.Session.HasUnanswered());
						break;
					default:
						_room.Stage.Say(_room.FormPerio,utterance.Text);
						break;
				}
				CountSaid++;
				Snapshot snapshotAfter=Take();
				string where="\""+utterance.Text+"\""+(how=="" ? "" : ", an act "+how)+", exam "+idxExam+", phrase "+CountSaid+": ";
				Dictionary<string,string> dictChanges=snapshotAfter.GetChanges(snapshotBefore);
				bool isEntered=dictChanges.Count>0;
				Remember(where);
				if(isEntered) {
					Assert.AreEqual(idxExam,_room.Grid.IdxExamSelected,where+"said for the other exam");
					Dictionary<string,string> dictMeant=utterance.IsUndo ? dictBack : utterance.GetMeant(snapshotBefore);
					foreach(KeyValuePair<string,string> pair in dictChanges) {
						Assert.IsTrue(dictMeant.TryGetValue(pair.Key,out string? meant),where+"entered where it was not said for: "+pair.Key+" is "+pair.Value);
						Assert.AreEqual(meant,pair.Value,where+pair.Key);
					}
					foreach(PerioSite perioSite in utterance.Values.Keys) {
						Assert.AreEqual(utterance.Values[perioSite],_room.Chart.GetReading(perioSite),where+"a phrase in part");
					}
					CountEntered++;
				}
				if(isEntered && !utterance.IsUndo) {
					_dictBackOfLast=snapshotBefore.GetChanges(snapshotAfter);
				}
			}

			private static void AssertSame(Snapshot snapshotBefore,Snapshot snapshotAfter,string what) {
				Dictionary<string,string> dictChanges=snapshotAfter.GetChanges(snapshotBefore);
				Assert.AreEqual(0,dictChanges.Count,what+": "+string.Join("; ",dictChanges.Take(5).Select(x => x.Key+" is "+x.Value)));
			}
		}

		[TestMethod]
		[DataRow(1)]
		[DataRow(2)]
		[DataRow(3)]
		[DataRow(4)]
		[DataRow(5)]
		[DataRow(6)]
		[DataRow(7)]
		[DataRow(8)]
		public void WhateverTheOperatorDoes_NoReadingIsWhereItWasNotSaidFor(int seed) {
			PerioVoiceWindowTests.Run(() => {
				//More of them when asked: OPMS_PERIO_VOICE_EXAMS is how many for each line above.
				int count=int.TryParse(Environment.GetEnvironmentVariable("OPMS_PERIO_VOICE_EXAMS"),NumberStyles.None,CultureInfo.InvariantCulture,out int countAsked) ? Math.Max(1,countAsked) : 1;
				SortedDictionary<string,int> dictCounts=new SortedDictionary<string,int>(StringComparer.Ordinal);
				int countSaid=0;
				int countEntered=0;
				string only=Environment.GetEnvironmentVariable("OPMS_PERIO_VOICE_EXAM")??"";//one that failed, by its number
				for(int i=0;i<count;i++) {
					if(only!="" && only!=(seed+1000*i).ToString(CultureInfo.InvariantCulture)) {
						continue;
					}
					using PerioVoiceWindowTests.Room room=new PerioVoiceWindowTests.Room(hasTwoToday:true);
					Operator operatorOfRoom=new Operator(room,seed+1000*i);
					room.Stage.Start(room.FormPerio);
					try {
						for(int k=0;k<150;k++) {
							operatorOfRoom.DoOne();
						}
					}
					catch(Exception ex) when(ex is AssertFailedException) {
						throw new AssertFailedException("Exam "+(seed+1000*i)+": "+ex.Message+"\n"+string.Join("\n",operatorOfRoom.QueueHistory),ex);
					}
					countSaid+=operatorOfRoom.CountSaid;
					countEntered+=operatorOfRoom.CountEntered;
					foreach(KeyValuePair<string,int> pair in operatorOfRoom.Counts) {
						dictCounts[pair.Key]=(dictCounts.TryGetValue(pair.Key,out int value) ? value : 0)+pair.Value;
					}
				}
				Console.WriteLine("Phrases said "+countSaid+", entered "+countEntered+". "+string.Join(", ",dictCounts.Select(x => x.Key+" "+x.Value)));
				Assert.IsTrue(countEntered>countSaid/5,"So little was entered that it proves little: "+countEntered+" of "+countSaid);
				Assert.IsTrue(dictCounts.Count>=12 && dictCounts["reload"]>2,"Every act came: "+string.Join(", ",dictCounts.Keys));
			});
		}
	}
}
