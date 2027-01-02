// CRM-1: recordings and voicemail played from memory (docs/specs/crm.md, section 11.4). The program checks only the answer's media type and size
// here, before a player sees the bytes; the player (NAudio, declared from NuGet, in the program) is behind ICommSoundOutput. Nothing is written to a
// file; the bytes are freed when the sound stops, ends or the player is disposed. The answer is untrusted: bounded, its type checked, refused as a
// whole with the reason. (The design review replaced an earlier PlaySound path and a hand-written MP3 frame parser: section 11.4, 11.9.)
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;

namespace OpenPmsDentalBusiness.Api.Comm {
	///<summary>The kinds of audio the API serves (11.4).</summary>
	public enum CommAudioKind {
		Wav,
		Mp3,
	}

	///<summary>Checks a media answer before it is played.</summary>
	public static class CommAudio {
		public const int MaxBytes=ApiTransport.MaxAnswerBytes;
		public const string MessageTooLong="This recording is longer than Open PMS can play (more than 16 MB).";
		public const string MessageGone="The phone system no longer has this recording.";

		///<summary>The kind of an answer of the API, or null with the problem for the user: an empty or too large answer, or a media type that is not
		///audio/wav or audio/mpeg. A WAV must start with its RIFF WAVE header; an MP3 is left to the player's decoder.</summary>
		public static CommAudioKind? Check(string mediaType,byte[] bytes,out string problem) {
			problem="";
			if(bytes.Length==0) {
				problem="Open PMS cannot play this recording: it is empty.";
				return null;
			}
			if(bytes.Length>MaxBytes) {
				problem=MessageTooLong;
				return null;
			}
			switch(mediaType) {
				case "audio/wav":
					if(bytes.Length<12 || bytes[0]!='R' || bytes[1]!='I' || bytes[2]!='F' || bytes[3]!='F'
						|| bytes[8]!='W' || bytes[9]!='A' || bytes[10]!='V' || bytes[11]!='E')
					{
						problem="Open PMS cannot play this recording: it says it is a WAV file but is not one.";
						return null;
					}
					return CommAudioKind.Wav;
				case "audio/mpeg":
					return CommAudioKind.Mp3;
				default:
					problem="Open PMS cannot play this recording (its format is "+ApiTransport.CleanText(mediaType,60)+").";
					return null;
			}
		}
	}

	///<summary>Where a checked sound goes: NAudio's wave-out device in the program, a recorder in the tests.</summary>
	public interface ICommSoundOutput {
		///<summary>Starts playing the bytes of the kind (asynchronously); "" or the problem for the user (a format the decoder cannot open).
		///actionEnded is called when the sound ends on its own.</summary>
		string Play(byte[] bytes,CommAudioKind commAudioKind,Action actionEnded);
		void Stop();
		///<summary>PARITY-WEB: the sound waits at its place until Resume. Nothing plays: nothing happens.</summary>
		void Pause();
		void Resume();
		///<summary>Where the sound is now; set, it goes on from there. Zero when nothing plays.</summary>
		TimeSpan Position { get; set; }
		TimeSpan Length { get; }
	}

	///<summary>Plays one sound at a time from memory (11.4). Play replaces what plays; Stop, the natural end and Dispose free its bytes.</summary>
	public sealed class CommSoundPlayer:IDisposable {
		private readonly ICommSoundOutput _commSoundOutput;
		private byte[]? _arrayPlaying;

		public CommSoundPlayer(ICommSoundOutput commSoundOutput) {
			_commSoundOutput=commSoundOutput;
		}

		///<summary>CRM-1b: raised when a sound starts or stops (Stop, the natural end, a failure), so Stop is enabled only while one plays. The natural
		///end comes on the output's thread: a window marshals to its own.</summary>
		public event EventHandler? PlayingChanged;

		public bool IsPlaying {
			get {
				return _arrayPlaying!=null;
			}
		}

		public bool IsPaused { get; private set; }
		public TimeSpan Length => IsPlaying ? _commSoundOutput.Length : TimeSpan.Zero;

		///<summary>Set: never before the beginning or behind the end.</summary>
		public TimeSpan Position {
			get {
				return IsPlaying ? _commSoundOutput.Position : TimeSpan.Zero;
			}
			set {
				if(IsPlaying) {
					_commSoundOutput.Position=value<TimeSpan.Zero ? TimeSpan.Zero : value>Length ? Length : value;
				}
			}
		}

		///<summary>Pauses what plays, or goes on with it.</summary>
		public void TogglePause() {
			if(!IsPlaying) {
				return;
			}
			if(IsPaused) {
				_commSoundOutput.Resume();
			}
			else {
				_commSoundOutput.Pause();
			}
			IsPaused=!IsPaused;
			PlayingChanged?.Invoke(this,EventArgs.Empty);
		}

		///<summary>"0:12 / 1:05".</summary>
		public static string GetPlaceText(TimeSpan position,TimeSpan length) {
			string Show(TimeSpan timeSpan) => ((int)timeSpan.TotalMinutes).ToString()+":"+timeSpan.Seconds.ToString("00");
			return Show(position)+" / "+Show(length);
		}

		///<summary>Plays an answer of the API; returns "" or the problem for the user.</summary>
		public string Play(ApiMedia apiMedia) {
			Stop();
			CommAudioKind? commAudioKind=CommAudio.Check(apiMedia.MediaType,apiMedia.Bytes,out string problem);
			if(commAudioKind==null) {
				return problem;
			}
			_arrayPlaying=apiMedia.Bytes;
			IsPaused=false;
			string problemPlay=_commSoundOutput.Play(apiMedia.Bytes,commAudioKind.Value,() => {
				_arrayPlaying=null;
				PlayingChanged?.Invoke(this,EventArgs.Empty);
			});
			if(problemPlay!="") {
				Stop();
				return problemPlay;
			}
			PlayingChanged?.Invoke(this,EventArgs.Empty);
			return problemPlay;
		}

		public void Stop() {
			if(_arrayPlaying==null) {
				return;
			}
			_commSoundOutput.Stop();
			_arrayPlaying=null;
			PlayingChanged?.Invoke(this,EventArgs.Empty);
		}

		public void Dispose() {
			Stop();
		}
	}
}
