// CRM-1: the CRM's sound output (docs/specs/crm.md, 11.4; owner, 2026-11-29: "Yes, add NAudio"): a recording or voicemail decoded by Windows'
// Media Foundation from a memory stream (NAudio's StreamMediaFoundationReader, with the media type as the decoder's hint: a stream has no file name)
// and played through the default device in shared mode (WASAPI). Its own device: the program's signal sounds, which use PlaySound, neither cut it
// off nor are cut off by it. Nothing is written to a file; the stream, reader and device are released when the sound stops or ends.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Comm;

namespace OpenPmsDental {
	public sealed class NAudioSoundOutput:ICommSoundOutput {
		private readonly object _lock=new object();
		private MemoryStream? _memoryStream;
		private StreamMediaFoundationReader? _streamMediaFoundationReader;
		private WasapiOut? _wasapiOut;

		public string Play(byte[] bytes,CommAudioKind commAudioKind,Action actionEnded) {
			Stop();
			string contentType=commAudioKind==CommAudioKind.Mp3 ? "audio/mpeg" : "audio/wav";
			lock(_lock) {
				try {
					_memoryStream=new MemoryStream(bytes,writable:false);
					_streamMediaFoundationReader=new StreamMediaFoundationReader(_memoryStream,null,contentType);
					_wasapiOut=new WasapiOut(AudioClientShareMode.Shared,200);
					WasapiOut wasapiOut=_wasapiOut;
					_wasapiOut.PlaybackStopped+=(sender,e) => {
						if(e.Exception!=null) {
							ApiLog.Write("The CRM's sound stopped with an error: "+e.Exception.GetType().Name);
						}
						Release(wasapiOut);
						actionEnded();
					};
					_wasapiOut.Init(_streamMediaFoundationReader);
					_wasapiOut.Play();
					return "";
				}
				catch(Exception ex) when(ex is COMException || ex is InvalidOperationException || ex is ArgumentException || ex is IOException) {
					ApiLog.Write("The CRM could not play a "+contentType+" sound: "+ex.GetType().Name);
					ReleaseLocked();
					return "Open PMS cannot play this recording (its format is "+contentType+", and Windows could not decode it or no sound device "
						+"is available).";
				}
			}
		}

		public void Pause() {
			lock(_lock) {
				_wasapiOut?.Pause();
			}
		}

		public void Resume() {
			lock(_lock) {
				if(_wasapiOut?.PlaybackState==PlaybackState.Paused) {
					_wasapiOut.Play();
				}
			}
		}

		public TimeSpan Position {
			get {
				lock(_lock) {
					return _streamMediaFoundationReader?.CurrentTime??TimeSpan.Zero;
				}
			}
			set {
				lock(_lock) {
					if(_streamMediaFoundationReader!=null) {
						_streamMediaFoundationReader.CurrentTime=value;
					}
				}
			}
		}

		public TimeSpan Length {
			get {
				lock(_lock) {
					return _streamMediaFoundationReader?.TotalTime??TimeSpan.Zero;
				}
			}
		}

		public void Stop() {
			WasapiOut? wasapiOut;
			lock(_lock) {
				wasapiOut=_wasapiOut;
			}
			if(wasapiOut!=null) {
				wasapiOut.Stop();//raises PlaybackStopped, which releases it
			}
			lock(_lock) {
				ReleaseLocked();
			}
		}

		///<summary>Releases what played, if it is still the current sound (a new Play may already have replaced it).</summary>
		private void Release(WasapiOut wasapiOut) {
			lock(_lock) {
				if(_wasapiOut==wasapiOut) {
					ReleaseLocked();
				}
			}
		}

		private void ReleaseLocked() {
			_wasapiOut?.Dispose();
			_wasapiOut=null;
			_streamMediaFoundationReader?.Dispose();
			_streamMediaFoundationReader=null;
			_memoryStream?.Dispose();
			_memoryStream=null;
		}
	}
}
