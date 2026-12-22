// SCRIBE-5b: voice charting at work without a microphone, an API or a window: PerioVoiceSession on the program's own Perio Chart grid. What is said is given as
// sound whose loudness says which words they are, so that the cutter, the queue and its joining are the real ones; the transcription reads the words back from
// the sound, and can be held, lost or refused. The window's thread is the test's own: it does what was posted to it when the test says so.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace SpeechReaderTests {
	///<summary>A microphone that gives what the test says into it.</summary>
	public sealed class FakeLiveRecorder:IDictationRecorder {
		public event Action<float>? LevelChanged;
		public event Action<short[]>? SamplesRecorded;
		public event Action<DictationRecording>? EndedEarly;
		public TimeSpan Elapsed => TimeSpan.Zero;
		public bool IsRecording { get; private set; }
		public bool IsPaused { get; private set; }
		public bool IsDisposed { get; private set; }
		public string DeviceId { get; private set; }="";
		public string Problem { get; set; }="";

		public string Start(string deviceId,string filePath) {
			Assert.AreEqual("",filePath,"Nothing said is ever written to a file.");
			DeviceId=deviceId;
			IsRecording=Problem=="";
			return Problem;
		}

		public void Give(short[] samples) {
			if(IsRecording && !IsPaused) {
				SamplesRecorded?.Invoke(samples);
				LevelChanged?.Invoke(samples.Any(x => x!=0) ? 0.3f : 0);
			}
		}

		public void Lose() {
			IsRecording=false;
			EndedEarly?.Invoke(new DictationRecording { End=DictationRecorderEnd.DeviceLost });
		}

		public void Pause() {
			IsPaused=true;
		}

		public void Resume() {
			IsPaused=false;
		}

		public DictationRecording Stop() {
			IsRecording=false;
			return new DictationRecording { End=DictationRecorderEnd.Stopped };
		}

		public void Cancel() {
			IsRecording=false;
		}

		public void Dispose() {
			IsRecording=false;
			IsDisposed=true;
		}
	}

	///<summary>The chart as the session sees it, with a part of it answered wrongly.</summary>
	public class ChartOver:IPerioVoiceChart {
		private readonly IPerioVoiceChart _chart;
		///<summary>What Do does instead, when it is set.</summary>
		public Func<PerioAction,bool>? FuncDo { get; set; }
		public Func<PerioSite,bool>? FuncSelect { get; set; }

		public ChartOver(IPerioVoiceChart chart) {
			_chart=chart;
		}

		public PerioSite? Current => _chart.Current;
		public bool IsThreeAtATime => _chart.IsThreeAtATime;
		public PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row) => _chart.GetFirst(tooth,isFacial,row);
		public PerioSite? GetNext(PerioSite perioSite) => _chart.GetNext(perioSite);
		public PerioSite? GetPrevious(PerioSite perioSite) => _chart.GetPrevious(perioSite);
		public PerioSite? GetBeside(PerioSite perioSite,bool isRight) => _chart.GetBeside(perioSite,isRight);
		public PerioSite? GetFirstEmpty() => _chart.GetFirstEmpty();
		public bool IsSkipped(int tooth) => _chart.IsSkipped(tooth);
		public int? GetReading(PerioSite perioSite) => _chart.GetReading(perioSite);
		public BleedingFlags GetFlags(PerioSite perioSite) => _chart.GetFlags(perioSite);
		public long ExamNum => _chart.ExamNum;
		public string ExamProblem => _chart.ExamProblem;
		public bool IsCovered => _chart.IsCovered;
		public string GetProblem(IReadOnlyList<PerioAction> listPerioActions) => _chart.GetProblem(listPerioActions);
		public bool Do(PerioAction perioAction) => FuncDo==null ? _chart.Do(perioAction) : FuncDo(perioAction);
		public bool Select(PerioSite perioSite) => FuncSelect==null ? _chart.Select(perioSite) : FuncSelect(perioSite);
		public void SetTriplets(bool isOn) => _chart.SetTriplets(isOn);
		public void CreateExam(bool isCopy) => _chart.CreateExam(isCopy);
	}

	public sealed class PerioVoiceRig:IDisposable {
		///<summary>The words "lost" and "offline" and "paused" stand for no answer.</summary>
		public const string Lost="(lost)";
		public const string Offline="(offline)";
		public const string Busy="(busy)";
		private const int AmplitudeFirst=9000;
		private readonly ConcurrentQueue<Action> _queueWindow=new ConcurrentQueue<Action>();
		private readonly List<string> _listSaid=new List<string>();
		private readonly ManualResetEventSlim _manualResetEventAnswers=new ManualResetEventSlim(true);
		private int _countUnderWay;
		private int _countAsked;
		private int _threadId;
		public ManualTime Time { get; }=new ManualTime();
		public DrivenGrid Grid { get; }
		public ContrPerio.VoiceChart Chart { get; }
		public PerioVoiceSession Session { get; }
		public FakeLiveRecorder Recorder { get; private set; }=new FakeLiveRecorder();
		public List<string> ListLog { get; }=new List<string>();
		public List<string> ListSpoken { get; }=new List<string>();
		public List<string> ListPrompts { get; }=new List<string>();
		///<summary>Called when "repeat" has been said; null calls it at once.</summary>
		public Action? ActionSpoken { get; private set; }
		public bool IsSpeakingHeld { get; set; }
		public SpeechTranscriber? Transcriber { get; set; }=new SpeechTranscriber { State="Ready" };
		public string ProblemMicrophone { get; set; }="";
		public int CountActivity { get; private set; }
		public int CountEnded { get; private set; }
		public int CountOpened { get; private set; }
		public TimeSpan ToneTime { get; set; }
		public TimeSpan IdleTime { get; set; }=TimeSpan.FromMinutes(5);

		public int CountAsked => Volatile.Read(ref _countAsked);

		public PerioVoiceRig(DrivenGrid drivenGrid,EnumAdvanceSequence enumAdvanceSequence=EnumAdvanceSequence.MaxFirst,
			ToothNumberingNomenclature numbering=ToothNumberingNomenclature.Universal,Func<IPerioVoiceChart,IPerioVoiceChart>? funcChart=null,params int[] skipped)
		{
			_threadId=Environment.CurrentManagedThreadId;
			Grid=drivenGrid;
			Chart=GridPath.Load(drivenGrid,enumAdvanceSequence,skipped);
			Session=new PerioVoiceSession(new PerioVoiceOptions(funcChart==null ? Chart : funcChart(Chart),MakeRecorder,Transcribe) {
				Numbering=numbering,TimeProvider=Time,ActionLog=ListLog.Add,ActionBackground=x => {
					Interlocked.Increment(ref _countUnderWay);
					ThreadPool.QueueUserWorkItem(y => {
						try {
							x();
						}
						finally {
							Interlocked.Decrement(ref _countUnderWay);
						}
					});
				},
				ActionInvoke=_queueWindow.Enqueue,ActionActivity=() => CountActivity++,FuncToneTime=() => ToneTime,FuncIdleTime=() => IdleTime,
				FuncReadTranscriber=() => Transcriber,
				ActionSpeak=(text,actionDone) => {
					ListSpoken.Add(text);
					if(IsSpeakingHeld) {
						ActionSpoken=actionDone;
						return;
					}
					actionDone();
				},
			});
			Session.Ended+=() => CountEnded++;
			Session.MicrophoneOpened+=() => CountOpened++;
			Grid.OperatorMoved+=Grid_OperatorMoved;
			Grid.OperatorTyped+=Grid_OperatorTyped;
			Grid.OptionChosen+=Grid_OptionChosen;
		}

		private void Grid_OperatorMoved(object? sender,EventArgs e) {
			Session.PositionSet();
		}

		private void Grid_OperatorTyped(bool isOnAnotherSide) {
			Session.ValueTyped(isOnAnotherSide);
		}

		private void Grid_OptionChosen(object? sender,EventArgs e) {
			Session.OptionChanged();
		}

		private IDictationRecorder MakeRecorder() {
			Assert.AreNotEqual(_threadId,Environment.CurrentManagedThreadId,"The microphone is opened off the window's thread.");
			Recorder=new FakeLiveRecorder { Problem=ProblemMicrophone };
			return Recorder;
		}

		#region The transcription computer
		private PhraseAnswer Transcribe(SpokenPhrase spokenPhrase,string prompt,CancellationToken cancellationToken) {
			Interlocked.Increment(ref _countAsked);
			lock(ListPrompts) {
				ListPrompts.Add(prompt);
			}
			_manualResetEventAnswers.Wait(cancellationToken);
			List<int> listIndexes=new List<int>();
			foreach(short sample in spokenPhrase.Samples) {
				int index=Math.Abs((int)sample)-AmplitudeFirst;
				if(index>=0 && (listIndexes.Count==0 || listIndexes[listIndexes.Count-1]!=index)) {
					listIndexes.Add(index);
				}
			}
			string text;
			lock(_listSaid) {
				text=string.Join(" ",listIndexes.Select(x => _listSaid[x]));
			}
			if(text.Contains(Offline)) {
				return PhraseAnswer.FromErrorCode("transcriber_offline");
			}
			if(text.Contains(Busy)) {
				return PhraseAnswer.FromErrorCode("transcriber_paused");
			}
			return text.Contains(Lost) ? PhraseAnswer.FromErrorCode("phrase_timeout") : PhraseAnswer.FromText(text);
		}

		///<summary>Answers are on their way, and do not come before Answer.</summary>
		public void Hold() {
			_manualResetEventAnswers.Reset();
		}

		public void Answer() {
			_manualResetEventAnswers.Set();
		}
		#endregion The transcription computer

		#region The operator
		public PerioVoiceRig Start() {
			Session.Start("");
			Pump(() => Session.State!=PerioVoiceState.Starting);
			return this;
		}

		///<summary>Speaks, without a pause after it: the phrase goes on.</summary>
		public void Speak(string text,int milliseconds=300) {
			int index;
			lock(_listSaid) {
				_listSaid.Add(text);
				index=_listSaid.Count-1;
			}
			short amplitude=(short)(AmplitudeFirst+index%20000);
			Give(milliseconds,x => x%2==0 ? amplitude : (short)-amplitude);
		}

		public void BeQuiet(int milliseconds=700) {
			Give(milliseconds,x => 0);
		}

		private void Give(int milliseconds,Func<int,short> funcSample) {
			for(int i=0;i<milliseconds/20;i++) {
				Recorder.Give(Enumerable.Range(0,PhraseCutter.SAMPLE_RATE/50).Select(funcSample).ToArray());
			}
		}

		///<summary>Says a phrase, and gives its answer when it came.</summary>
		public PerioVoiceRig Say(params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				Speak(text);
				BeQuiet();
				Settle();
			}
			return this;
		}

		///<summary>Says it, and it must be entered.</summary>
		public PerioVoiceRig Do(params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				Say(text);
				Assert.IsTrue(Session.IsLastEntered,"Not entered: "+text+": "+Session.NoticeText+" "+Session.EndText);
			}
			return this;
		}

		///<summary>A click, and the moment that passes before anybody can speak of it.</summary>
		public void Click(int tooth,PerioSurf perioSurf,PerioSequenceType row=PerioSequenceType.Probing) {
			Grid.Click(new PerioSite(tooth,perioSurf,row));
			BeQuiet(200);
		}

		///<summary>Everything said was answered, and what came of it done.</summary>
		public void Settle() {
			Pump(() => !Session.HasUnanswered() && Volatile.Read(ref _countUnderWay)==0);
		}

		public void Pump(Func<bool> funcIsDone) {
			Stopwatch stopwatch=Stopwatch.StartNew();
			while(true) {
				while(_queueWindow.TryDequeue(out Action? action)) {
					action();
				}
				if(funcIsDone() && _queueWindow.IsEmpty) {
					return;
				}
				if(stopwatch.Elapsed>TimeSpan.FromSeconds(20)) {
					Assert.Fail("Nothing came in 20 seconds. State "+Session.State+". "+string.Join("; ",ListLog));
				}
				Thread.Sleep(1);
			}
		}

		///<summary>Time goes by with the window's timer.</summary>
		public void Wait(double seconds) {
			Time.Advance(TimeSpan.FromSeconds(seconds));
			Session.Tick();
			Pump(() => true);
		}
		#endregion The operator

		#region The chart
		///<summary>"3F 3-2-3b": what is on the grid, side by side as the operator reads them along the path; x for an empty place.</summary>
		public string Describe(params PerioSequenceType[] arrayRows) {
			List<string> listSides=new List<string>();
			foreach(PerioSequenceType row in arrayRows.Length>0 ? arrayRows : new[] { PerioSequenceType.Probing,PerioSequenceType.GingMargin,PerioSequenceType.MGJ,
				PerioSequenceType.Furcation,PerioSequenceType.Mobility })
			{
				foreach(int tooth in Enumerable.Range(1,32)) {
					foreach(bool isFacial in new[] { true,false }) {
						List<PerioSite> listSites=GetSites(tooth,isFacial,row);
						if(listSites.All(x => Chart.GetReading(x)==null && Chart.GetFlags(x)==BleedingFlags.None)) {
							continue;
						}
						listSides.Add((row==PerioSequenceType.Probing ? "" : row+" ")+tooth+(isFacial ? "F" : "L")+" "
							+string.Join("-",listSites.Select(x => (Chart.GetReading(x)?.ToString()??"x")+(row==PerioSequenceType.Probing ? GetFlags(x) : ""))));
					}
				}
			}
			return string.Join("; ",listSides);
		}

		private string GetFlags(PerioSite perioSite) {
			BleedingFlags flags=Chart.GetFlags(perioSite);
			return ((flags & BleedingFlags.Blood)!=0 ? "b" : "")+((flags & BleedingFlags.Suppuration)!=0 ? "s" : "")+((flags & BleedingFlags.Plaque)!=0 ? "p" : "")
				+((flags & BleedingFlags.Calculus)!=0 ? "c" : "");
		}

		private List<PerioSite> GetSites(int tooth,bool isFacial,PerioSequenceType row) {
			List<PerioSite> listSites=new List<PerioSite>();
			PerioSite? perioSite=Chart.GetFirst(tooth,isFacial,row);
			while(perioSite!=null && perioSite.Value.Tooth==tooth && perioSite.Value.IsFacial==isFacial && !listSites.Contains(perioSite.Value) && listSites.Count<3) {
				listSites.Add(perioSite.Value);
				if(row==PerioSequenceType.Mobility) {
					break;
				}
				perioSite=Chart.GetNext(perioSite.Value);
			}
			return listSites;
		}

		public string Position => Session.Position?.ToString()??"";
		#endregion The chart

		public void Dispose() {
			Grid.OperatorMoved-=Grid_OperatorMoved;
			Grid.OperatorTyped-=Grid_OperatorTyped;
			Grid.OptionChosen-=Grid_OptionChosen;
			Answer();
			Session.Dispose();
			_manualResetEventAnswers.Dispose();
		}
	}
}
