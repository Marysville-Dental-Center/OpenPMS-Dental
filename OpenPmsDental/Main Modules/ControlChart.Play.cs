// PARITY-WEB (docs/specs/parity-web.md, section 5): the teeth through time, played: Play beside the date under the tooth chart goes through the days of the date slider up to today. Nothing is asked of the server:
// the chart is drawn from the rows that are there, as when somebody moves the slider.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;

namespace OpenPmsDental {
	///<summary>How the days are played, without the module, so that it can be tested on its own.</summary>
	public static class ToothChartPlayRules {
		///<summary>All of it in about this long.</summary>
		private const int MS_ALL=12000;

		///<summary>How long each day shows: a quarter of a second to one second.</summary>
		public static int GetInterval(int countDays) {
			return Math.Clamp(MS_ALL/Math.Max(1,countDays),250,1000);
		}

		///<summary>The day to begin with: the one shown, or the first one from today or a day after it. -1 when there is nothing to play.</summary>
		public static int GetStart(int idxShown,int idxToday) {
			if(idxToday<=0) {
				return -1;
			}
			return idxShown<idxToday ? idxShown : 0;
		}
	}

	public partial class ControlChart {
		private Timer? _timerPlay;
		///<summary>Play itself moves the slider.</summary>
		private bool _isPlayMoving;

		private bool IsPlaying => _timerPlay!=null;

		private void butPlayDates_Click(object? sender,EventArgs e) {
			if(IsPlaying) {
				Play_Stop();
				return;
			}
			int idxStart=_listDateTimesProcedures==null ? -1 : ToothChartPlayRules.GetStart(trackToothProcDates.Value,GetIdxToday());
			if(idxStart==-1) {
				return;
			}
			_timerPlay=new Timer { Interval=ToothChartPlayRules.GetInterval(GetIdxToday()-idxStart+1) };
			_timerPlay.Tick+=(sender2,e2) => Play_Next();
			butPlayDates.Text=Lan.g(this,"Stop");
			Play_Show(idxStart);
			_timerPlay?.Start();
		}

		private int GetIdxToday() {
			return _listDateTimesProcedures.FindIndex(x => x==DateTime.Today);
		}

		private void Play_Next() {
			if(IsDisposed || !Visible) {
				_timerPlay?.Dispose();
				_timerPlay=null;
				return;
			}
			int idxToday=GetIdxToday();
			if(trackToothProcDates.Value>=idxToday) {
				Play_Stop();
				return;
			}
			Play_Show(trackToothProcDates.Value+1);
			if(trackToothProcDates.Value>=idxToday) {
				Play_Stop();
			}
		}

		private void Play_Show(int idx) {
			_isPlayMoving=true;
			try {
				trackToothProcDates.Value=idx;//draws the day (trackToothProcDates_ValueChanged)
			}
			finally {
				_isPlayMoving=false;
			}
		}

		///<summary>The day that shows stays. Also when nothing plays.</summary>
		private void Play_Stop() {
			if(_timerPlay==null) {
				return;
			}
			_timerPlay.Dispose();
			_timerPlay=null;
			butPlayDates.Text=Lan.g(this,"Play");
		}

		///<summary>Whether there are days before today to play.</summary>
		private void Play_Enable() {
			butPlayDates.Enabled=trackToothProcDates.Enabled && _listDateTimesProcedures!=null && ToothChartPlayRules.GetStart(0,GetIdxToday())!=-1;
		}
	}
}
