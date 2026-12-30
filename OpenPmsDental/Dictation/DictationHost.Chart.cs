// READS-CHART (docs/port-notes/READS-CHART.md): read through the OpenPMS API, the Chart of a patient who was just chosen shows a moment later. What needs that Chart waits for it here, with a limit, and only for that
// patient: a press of the worn microphone's Perio, Observations or Treatment, and a dictation opened from My Dictations.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	public enum DictationChartState {
		///<summary>Another patient is selected, or the Chart is not on the screen.</summary>
		Elsewhere,
		///<summary>The Chart is on the screen, and its patient is still being loaded.</summary>
		OnTheWay,
		Shown,
	}

	public sealed partial class DictationHost {
		public const string TextChartTooLong="The Chart took too long to open. Please try again once it is shown.";
		public const string TextChartLeft="Another patient or module was chosen before the Chart was shown. Nothing was started.";
		public const string TextChartLoading="The Chart is still loading. Please try again once it is shown.";
		///<summary>As for the exams of the Perio Chart.</summary>
		private static readonly TimeSpan _timeSpanChartOpening=TimeSpan.FromSeconds(20);
		private static readonly TimeSpan _timeSpanChartLook=TimeSpan.FromMilliseconds(100);

		///<summary>Kept here until the Chart is shown, or until it ends. Nothing waits for it.</summary>
		private sealed class ChartOpening {
			public long PatNum;
			///<summary>The worn button that was pressed, "" for none.</summary>
			public string Button="";
			public long ProvNumPressed;
			public DateTimeOffset DateTimeEnd;
			public System.Threading.ITimer? Timer;
		}

		private ChartOpening? _chartOpening;

		///<summary>False: the Chart of the patient is not on its way, and the caller goes on. True: actionShown runs once it is shown, or actionNot with the reason why it was not.</summary>
		private bool WaitForChart(long patNum,Action actionShown,Action<string> actionNot,string button="",long provNumPressed=0) {
			if(_desk.GetChartState(patNum)!=DictationChartState.OnTheWay) {
				return false;
			}
			EndChartOpening();
			ChartOpening chartOpening=new ChartOpening { PatNum=patNum,Button=button,ProvNumPressed=provNumPressed,DateTimeEnd=_parts.TimeProvider.GetUtcNow()+_timeSpanChartOpening };
			_chartOpening=chartOpening;
			chartOpening.Timer=_parts.TimeProvider.CreateTimer(_ => _parts.ActionInvoke(() => LookForChart(chartOpening,actionShown,actionNot)),null,_timeSpanChartLook,_timeSpanChartLook);
			return true;
		}

		private void LookForChart(ChartOpening chartOpening,Action actionShown,Action<string> actionNot) {
			if(!ReferenceEquals(_chartOpening,chartOpening)) {
				return;
			}
			DictationChartState dictationChartState=_desk.GetChartState(chartOpening.PatNum);
			if(dictationChartState==DictationChartState.Elsewhere || _desk.PatNumSelected!=chartOpening.PatNum) {
				EndChartOpening();
				actionNot(TextChartLeft);
				return;
			}
			string windowInTheWay="";
			if(chartOpening.Button!="") {
				_desk.GetBlockingWindow(out windowInTheWay);//the patient's pop-up comes with the Chart: it goes on once that is closed
			}
			if(dictationChartState==DictationChartState.Shown && windowInTheWay=="") {
				EndChartOpening();
				actionShown();
				return;
			}
			if(_parts.TimeProvider.GetUtcNow()>=chartOpening.DateTimeEnd) {
				EndChartOpening();
				actionNot(windowInTheWay=="" ? TextChartTooLong : "Finish "+windowInTheWay+" first.");
			}
		}

		///<summary>Without a word: whoever ends it says why.</summary>
		private void EndChartOpening() {
			_chartOpening?.Timer?.Dispose();
			_chartOpening=null;
		}

		///<summary>A worn button pressed while the Chart is coming, as PressWhilePerioOpens: the same button ends the start, another mode's goes on as always and ends it, and the rest have nothing to act on
		///yet. True: done with.</summary>
		private bool PressWhileChartOpens(string action,long provNumPressed) {
			if(_chartOpening==null || _chartOpening.Button=="" || (SpeechButtonActions.IsMode(action) && action!=_chartOpening.Button)) {
				return false;
			}
			if(provNumPressed!=0 && _chartOpening.ProvNumPressed!=0 && provNumPressed!=_chartOpening.ProvNumPressed) {
				Refuse(DictationButtons.TextOtherProvider);
				return true;
			}
			NoteActivity();
			if(action==_chartOpening.Button) {
				EndChartOpening();
				PlayTone(DictationTone.Ended);
				return true;
			}
			PlayTone(DictationTone.NotStarted);
			return true;
		}
	}
}
