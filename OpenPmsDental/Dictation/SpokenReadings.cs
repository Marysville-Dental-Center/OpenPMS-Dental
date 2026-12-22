// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3): says the last perio readings aloud ("repeat"), with the voice of Windows on this computer,
// as the voice commands of the Perio Chart do. Nothing leaves the computer, and what is said is never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Speech.Synthesis;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class SpokenReadings {
		///<summary>Returns at once. actionDone is called on a pool thread once it was said, or could not be (a computer without a voice or a speaker).</summary>
		public static void Say(string text,Action actionDone) {
			Task.Run(() => {
				try {
					using SpeechSynthesizer speechSynthesizer=new SpeechSynthesizer();
					speechSynthesizer.SetOutputToDefaultAudioDevice();
					speechSynthesizer.SelectVoiceByHints(VoiceGender.Female);
					speechSynthesizer.Speak(text);
				}
				catch(Exception ex) when(!(ex is OutOfMemoryException)) {
					ApiLog.Write("Voice charting: the readings could not be said aloud: "+ex.GetType().Name);
				}
				finally {
					actionDone();
				}
			});
		}
	}
}
