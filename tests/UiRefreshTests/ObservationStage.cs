// SCRIBE-2b: what the Chart's Dictation tab is shown and tested with, without a microphone, an API or a main window: PerioVoiceStage's host, whose microphone gives sound when
// the test asks and whose transcription computer answers with the words the test gives, and the real Chart module in it. For the gallery (ObservationsGallery) and the tests
// over a scratch database (tests/FB2Tests/ObservationsTabTests.cs, which compiles this file too). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Charting;

namespace UiRefreshTests {
	internal sealed class ObservationStage:IDisposable {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		public PerioVoiceStage Stage { get; }=new PerioVoiceStage();
		public ControlChart Chart { get; }
		///<summary>What the Chart said in messages.</summary>
		public List<string> ListMessages { get; }=new List<string>();
		///<summary>The questions asked before a patient was left, and the answers to give, in turn; Stay when there is none left.</summary>
		public List<string> ListQuestions { get; }=new List<string>();
		public Queue<ChartLeaveAnswer> QueueAnswers { get; }=new Queue<ChartLeaveAnswer>();

		///<summary>The Chart is made and initialized; its patient is chosen with ModuleSelected.</summary>
		public ObservationStage(ControlChart controlChart) {
			Chart=controlChart;
			Chart.ActionShowDictationMessage=ListMessages.Add;
			Chart.FuncAskLeave=(question,textStay,canAdd) => {
				ListQuestions.Add(question);
				return QueueAnswers.Count==0 ? ChartLeaveAnswer.Stay : QueueAnswers.Dequeue();
			};
			Chart.StartDictation(Stage.Host);
			Stage.ObservationPlace=Chart;
		}

		public DictationHost Host {
			get {
				return Stage.Host;
			}
		}

		public ObservationSession Session {
			get {
				return ((IObservationPlace)Chart).Session;
			}
		}

		public ChartDictationControl Tab {
			get {
				return (ChartDictationControl)typeof(ControlChart).GetField("_chartDictationControl",FLAGS)!.GetValue(Chart)!;
			}
		}

		///<summary>The lines as the tab shows them.</summary>
		public List<IChartLine> Lines {
			get {
				return (List<IChartLine>)typeof(ChartDictationControl).GetField("_listLines",FLAGS)!.GetValue(Tab)!;
			}
		}

		///<summary>Waits for it, as the window does: the answers come as messages of its thread.</summary>
		public void Pump(Func<bool> funcIsDone) {
			Stage.Pump(() => {
				System.Windows.Forms.Application.DoEvents();
				return funcIsDone();
			});
		}

		public void Open() {
			Chart.Observations_Open();
		}

		///<summary>A click on one of the tab's buttons, by the name of its field.</summary>
		public void Click(string name) {
			object control=typeof(ChartDictationControl).GetField(name,FLAGS)!.GetValue(Tab)!;
			MethodInfo methodInfo=control.GetType().GetMethod("OnClick",FLAGS,null,new[] { typeof(EventArgs) },null)!;
			methodInfo.Invoke(control,new object[] { EventArgs.Empty });
		}

		public void Start() {
			Click("butVoice");
			Pump(() => Session.State!=PerioVoiceState.Starting && (Session.IsOn || !Host.IsObserving));
		}

		public void Say(params string[] arrayTexts) {
			foreach(string text in arrayTexts) {
				Stage.Speak(text);
				Pump(() => !Session.HasUnanswered());
			}
		}

		///<summary>Four seconds without a word: what waited for more is read.</summary>
		public void Quiet() {
			Session.Tick();
			Stage.PassTime(5);
			Session.Tick();
			Pump(() => true);
		}

		public void Stop() {
			Host.StopObservations();
			Pump(() => !Session.IsOn);
		}

		public IChartLine Line(string placeText,int index=0) {
			return Lines.Where(x => x.PlaceText==placeText).ElementAt(index);
		}

		public void Select(string placeText,int index=0) {
			Tab.SelectLine(Line(placeText,index).Key);
		}

		public void Choose(string text) {
			ChartLineChoice chartLineChoice=Tab.LineSelectedNow!.ListChoices.First(x => x.Text==text);
			Raise("ChoiceClick",chartLineChoice);
		}

		public void Tick(string placeText,int index=0) {
			Raise("TickClick",Line(placeText,index));
		}

		private void Raise(string nameEvent,object argument) {
			((Delegate)typeof(ChartDictationControl).GetField(nameEvent,FLAGS)!.GetValue(Tab)!).DynamicInvoke(argument);
		}

		public void Dispose() {
			Stage.Dispose();
		}
	}
}
