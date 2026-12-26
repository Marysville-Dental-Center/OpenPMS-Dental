// SCRIBE-1d (docs/specs/scribe-1-dictation.md, sections 7 and 8): "Press the button" of Setup > Chart > Dictation, without its window. The program's one button
// source hears every device only from Start to Dispose; Dispose always puts back the devices it listens to otherwise. No key press is logged or kept
// but the one learned.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>Learns one button. Made, started and disposed on the UI thread, where the source raises its presses.</summary>
	public sealed class DictationButtonLearner:IDisposable {
		private readonly IDictationButtonSource _dictationButtonSource;
		private readonly IReadOnlyCollection<string> _listKeysAfter;
		private readonly string _deviceKeyWanted;
		private readonly string _nameWanted;
		private bool _isStarted;
		private bool _isDisposed;

		///<summary>The press learned; null until then.</summary>
		public DictationButtonPress? Press { get; private set; }
		///<summary>The button was learned; no later press counts.</summary>
		public event Action<DictationButtonPress>? Learned;
		///<summary>A press that is not the one wanted, in staff words.</summary>
		public event Action<string>? Refused;

		///<summary>listKeysAfter: the devices listened to outside the prompt (DictationDevices.GetKeysListened). deviceKeyWanted: only this device's
		///buttons, "" for any device's; nameWanted: its name, for staff.</summary>
		public DictationButtonLearner(IDictationButtonSource dictationButtonSource,IReadOnlyCollection<string> listKeysAfter,string deviceKeyWanted,
			string nameWanted)
		{
			_dictationButtonSource=dictationButtonSource;
			_listKeysAfter=listKeysAfter;
			_deviceKeyWanted=deviceKeyWanted;
			_nameWanted=nameWanted;
		}

		public void Start() {
			if(_isStarted || _isDisposed) {
				return;
			}
			_isStarted=true;
			_dictationButtonSource.Pressed+=OnPressed;
			_dictationButtonSource.SetDevices(null);
		}

		private void OnPressed(DictationButtonPress dictationButtonPress) {
			if(Press!=null) {
				return;
			}
			string name=DictationSetupTexts.CleanName(dictationButtonPress.DeviceName);
			if(dictationButtonPress.DeviceKey=="") {
				Refused?.Invoke("Windows does not say which device that button is on, so it cannot be assigned.");
				return;
			}
			if(_deviceKeyWanted!="" && !string.Equals(dictationButtonPress.DeviceKey,_deviceKeyWanted,StringComparison.Ordinal)) {
				Refused?.Invoke("That button is on another device: "+name+". Press one on "+_nameWanted+".");
				return;
			}
			Press=dictationButtonPress;
			Learned?.Invoke(dictationButtonPress);
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			if(_isStarted) {
				_dictationButtonSource.Pressed-=OnPressed;
				_dictationButtonSource.SetDevices(_listKeysAfter);
			}
		}
	}
}
