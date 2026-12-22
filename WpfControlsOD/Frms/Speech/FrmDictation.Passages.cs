// SCRIBE-API (docs/specs/scribe-1-dictation.md, section 2; docs/port-notes/SCRIBE-API.md): the recording played from a place in the text, where the OpenPMS
// API gives the dictation's passages with their times (DictationPassages): a click in the text as dictated plays from the passage it is in, a click on a
// sentence or blank of a draft from the first words it rests on, and the passage heard is underlined. Only a click of the mouse plays, never the cursor
// moved by a key, by typing or by selecting. Without passages, for a text that was not dictated so, and for a recording this user may not play, a click
// does what it did. The sound is DictationJobFlow's and the output's; nothing here is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;
using OpenPmsDentalBusiness.Api.Speech;
using WpfControls.UI;

namespace OpenPmsDental {
	public partial class FrmDictation {
		///<summary>Null for a dictation without them.</summary>
		private DictationPassages? _passages;
		///<summary>The job _passages were read from.</summary>
		private SpeechJob? _speechJobPassages;
		///<summary>The last press of Play or click: what an earlier one still brings, its sound or its end, is dropped.</summary>
		private int _playNum;
		///<summary>Where in the recording the sound began, and when.</summary>
		private TimeSpan _startPlaying;
		private DateTimeOffset _dateTimePlaying;

		private void InitializePassages() {
			HearClicks(textTranscript);
			HearClicks(textDictated);
			textTranscript.TextChanged+=(sender,e) => {
				if(!_isSettingText) {
					FollowPassages();
				}
			};
		}

		#region The passages
		///<summary>Reads them once for each text to check, and takes the user's corrections of it along.</summary>
		private void FollowPassages() {
			SpeechJob? speechJob=_flow.State==DictationFlowState.Ready ? _flow.Job : null;
			if(!ReferenceEquals(speechJob,_speechJobPassages)) {
				_speechJobPassages=speechJob;
				_passages=speechJob==null ? null : DictationPassages.Read(speechJob);
			}
			_passages?.Edit(_drafts!=null ? _drafts.TextDictated : textTranscript.Text);
		}

		private bool IsPlayedFromPassages {
			get {
				return _passages!=null && _options.SoundOutput!=null && (_flow.Actions & DictationActions.Play)!=0;
			}
		}

		///<summary>The upper text is the dictated one, with the user's corrections.</summary>
		private bool IsDictatedAbove {
			get {
				return _drafts==null || !_drafts.IsDraftShown;
			}
		}

		///<summary>The passage heard now is underlined in the dictated text, wherever it is shown.</summary>
		private void DrawPassage() {
			(int start,int length) place=_isPlaying && _passages!=null && _flow.State==DictationFlowState.Ready
				? _passages.GetPlace(_startPlaying+(_options.TimeProvider.GetUtcNow()-_dateTimePlaying),IsDictatedAbove) : (0,0);
			ShowPassage(_dictationMarkLayer!,textTranscript,IsDictatedAbove ? place : (0,0));
			if(_dictationMarkLayerWords!=null) {
				ShowPassage(_dictationMarkLayerWords,textDictated,IsDictatedAbove ? (0,0) : place);
			}
		}

		private static void ShowPassage(DictationMarkLayer dictationMarkLayer,TextBox textBox,(int start,int length) place) {
			if(dictationMarkLayer.Heard==place) {
				return;
			}
			dictationMarkLayer.SetHeard(place.start,place.length);
			if(place.length==0 || textBox.IsKeyboardFocusWithin) {
				return;//someone who clicked, or types, in it is not scrolled away from there
			}
			int line=textBox.textBox.GetLineIndexFromCharacterIndex(place.start);
			if(line>=0) {
				textBox.textBox.ScrollToLine(line);
			}
		}
		#endregion The passages

		#region Clicks
		private void HearClicks(TextBox textBox) {
			bool isPressedHere=false;
			textBox.textBox.PreviewMouseLeftButtonDown+=(sender,e) => isPressedHere=!IsInScrollBar(e.OriginalSource);
			textBox.textBox.PreviewMouseLeftButtonUp+=(sender,e) => {
				bool isClick=isPressedHere && textBox.SelectionLength==0;
				isPressedHere=false;
				int index=isClick ? FindCharacter(textBox,e.GetPosition(textBox.textBox)) : -1;
				if(index>=0) {
					ClickText(textBox,index);
				}
			};
		}

		///<summary>The character at a point of the box, -1 beside and below the text: a click there puts the cursor somewhere, and is about no word.</summary>
		private static int FindCharacter(TextBox textBox,Point point) {
			return textBox.textBox.GetCharacterIndexFromPoint(point,snapToText:false);
		}

		private static bool IsInScrollBar(object source) {
			for(DependencyObject? dependencyObject=source as Visual;dependencyObject!=null;dependencyObject=VisualTreeHelper.GetParent(dependencyObject)) {
				if(dependencyObject is ScrollBar) {
					return true;
				}
			}
			return false;
		}

		///<summary>A click on this character of the text above or of the dictation under a draft.</summary>
		private void ClickText(TextBox textBox,int index) {
			if(!IsPlayedFromPassages || _question!=null || _flow.IsBusy) {
				return;
			}
			TimeSpan? start;
			if(textBox==textTranscript && !IsDictatedAbove) {
				DictationDraftSpan? dictationDraftSpan=_drafts!.FindAt(index);
				if(dictationDraftSpan==null || dictationDraftSpan.Quotes.Count==0) {
					return;//nothing in the dictation says it
				}
				DictationQuote dictationQuote=dictationDraftSpan.Quotes[dictationDraftSpan==_spanShown ? _indexQuote : 0];//the one tinted below
				start=_passages!.FindStart(dictationQuote.Start,isCorrected:false);
			}
			else {
				start=_passages!.FindStart(index,isCorrected:textBox==textTranscript);
			}
			if(start!=null) {
				Play(start.Value);
			}
		}
		#endregion Clicks

		#region Playing
		private void PlayOrStop() {
			if(_isPlaying) {
				StopPlaying();
				Draw();
				return;
			}
			Play(TimeSpan.Zero);
		}

		///<summary>Plays the recording from this place on, in place of what plays.</summary>
		private void Play(TimeSpan start) {
			StopPlaying();
			_notice="";
			int playNum=++_playNum;
			_flow.Play(dictationAudio => {
				if(_isClosing || playNum!=_playNum) {
					return;
				}
				string problem=dictationAudio.Problem;
				if(problem=="" && _options.SoundOutput!=null) {
					problem=_options.SoundOutput.Play(dictationAudio.Bytes,CommAudioKind.Wav,() => Dispatcher.BeginInvoke(new Action(() => PlayingEnded(playNum))));
					_isPlaying=problem=="";
					_startPlaying=dictationAudio.Start;
					_dateTimePlaying=_options.TimeProvider.GetUtcNow();
				}
				Notice(problem);
			},start);
		}

		private void PlayingEnded(int playNum) {
			if(playNum!=_playNum) {
				return;//another plays by now
			}
			_isPlaying=false;
			if(!_isClosing) {
				Draw();
			}
		}

		private void StopPlaying() {
			_playNum++;
			if(_isPlaying) {
				_isPlaying=false;
				_options.SoundOutput?.Stop();
			}
		}
		#endregion Playing
	}
}
