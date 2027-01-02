// PARITY-WEB (docs/specs/parity-web.md, section 12): beside Play and Stop of a recording or voicemail: Pause, where it is, and a slider to go to a place. Only while one plays.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	public partial class CtrlSoundPlace:UserControl {
		private readonly DispatcherTimer _dispatcherTimer=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(200) };
		private CommSoundPlayer? _commSoundPlayer;
		private bool _isFilling;

		public CtrlSoundPlace() {
			InitializeComponent();
			Visibility=Visibility.Collapsed;
			_dispatcherTimer.Tick+=(sender,e) => ShowPlace();
			Unloaded+=(sender,e) => _dispatcherTimer.Stop();
		}

		///<summary>After each change of the player, on the window's thread.</summary>
		public void Follow(CommSoundPlayer? commSoundPlayer) {
			_commSoundPlayer=commSoundPlayer;
			if(commSoundPlayer==null || !commSoundPlayer.IsPlaying) {
				_dispatcherTimer.Stop();
				Visibility=Visibility.Collapsed;
				return;
			}
			butPause.Text=Lans.g(this,commSoundPlayer.IsPaused ? "Resume" : "Pause");
			Visibility=Visibility.Visible;
			_dispatcherTimer.Start();
			ShowPlace();
		}

		private void ShowPlace() {
			if(_commSoundPlayer==null) {
				return;
			}
			TimeSpan length=_commSoundPlayer.Length;
			TimeSpan position=_commSoundPlayer.Position;
			_isFilling=true;
			slider.Maximum=Math.Max(length.TotalSeconds,0.1);
			if(!slider.IsMouseCaptureWithin) {//not under the user's hand
				slider.Value=position.TotalSeconds;
			}
			_isFilling=false;
			labelPlace.Text=CommSoundPlayer.GetPlaceText(position,length);
		}

		private void slider_ValueChanged(object sender,RoutedPropertyChangedEventArgs<double> e) {
			if(!_isFilling && _commSoundPlayer!=null) {
				_commSoundPlayer.Position=ODTimeSpan.FromSeconds(e.NewValue);
			}
		}

		private void butPause_Click(object? sender,EventArgs e) {
			_commSoundPlayer?.TogglePause();
		}
	}
}
