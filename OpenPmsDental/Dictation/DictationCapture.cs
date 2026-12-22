// SCRIBE-1b (docs/specs/scribe-1-dictation.md, section 3): the sound of one microphone, behind a small seam so the recorder is tested without one, and
// the seam over Windows (WASAPI, through NAudio's audio client). The loop that reads it is the recorder's own: NAudio's ready-made WasapiCapture and
// WasapiRecorder leave their loop at Stop before reading what the device still holds, which would cut the end of the last word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Runtime.InteropServices;
using System.Threading;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	///<summary>A microphone could not be opened, or it is gone. The message is for staff.</summary>
	public sealed class DictationCaptureException:Exception {
		public DictationCaptureException(string message,Exception? innerException=null):base(message,innerException) {
		}
	}

	///<summary>A microphone that is open. Used by one thread. Each method throws DictationCaptureException when the device is gone.</summary>
	public interface IDictationCapture:IDisposable {
		DictationCaptureFormat Format { get; }
		///<summary>Set when there is something to read.</summary>
		WaitHandle DataReady { get; }
		void Start();
		///<summary>Copies the next piece of sound (whole frames) into the buffer, made larger when it must be. Its bytes, 0 when there is none now.</summary>
		int Read(ref byte[] buffer);
		///<summary>Ends capturing. What was captured until then can still be read.</summary>
		void Stop();
	}

	///<summary>A microphone of Windows in shared mode, in the format Windows mixes it in.</summary>
	public sealed class WasapiDictationCapture:IDictationCapture {
		///<summary>How much Windows keeps for a reader that is late (a slow disk): two seconds, in its units of 100 ns.</summary>
		private const long BufferDuration=2*10000000L;
		private const int HResultAccessDenied=unchecked((int)0x80070005);
		private const int HResultNotFound=unchecked((int)0x80070490);
		private const int HResultInvalid=unchecked((int)0x80070057);//an ID kept on another computer
		private const int HResultServiceNotRunning=unchecked((int)0x88890010);

		private readonly MMDevice _mmDevice;
		private readonly AudioClient _audioClient;
		private readonly EventWaitHandle _eventWaitHandle=new EventWaitHandle(false,EventResetMode.AutoReset);
		private AudioCaptureClient? _audioCaptureClient;
		private bool _isDisposed;
		private bool _hasRead;
		///<summary>Times Windows said that sound was lost before a piece.</summary>
		private int _countBreaks;

		public DictationCaptureFormat Format { get; }

		public WaitHandle DataReady {
			get { return _eventWaitHandle; }
		}

		///<summary>deviceId "" is Windows' default microphone. Throws DictationCaptureException.</summary>
		public static IDictationCapture Open(string deviceId) {
			MMDevice? mmDevice=null;
			AudioClient? audioClient=null;
			try {
				using(MMDeviceEnumerator mmDeviceEnumerator=new MMDeviceEnumerator()) {
					if(deviceId!="") {
						mmDevice=mmDeviceEnumerator.GetDevice(deviceId);
					}
					else if(!mmDeviceEnumerator.TryGetDefaultAudioEndpoint(DataFlow.Capture,Role.Console,out mmDevice)) {
						throw new DictationCaptureException("This computer has no microphone.");
					}
				}
				audioClient=mmDevice.CreateAudioClient();
				WasapiDictationCapture wasapiDictationCapture=new WasapiDictationCapture(mmDevice,audioClient);
				mmDevice=null;//the capture's now
				audioClient=null;
				return wasapiDictationCapture;
			}
			catch(Exception ex) when(ex is COMException || ex is ArgumentException || ex is UnauthorizedAccessException) {
				throw GetException(ex);
			}
			finally {
				audioClient?.Dispose();
				mmDevice?.Dispose();
			}
		}

		private WasapiDictationCapture(MMDevice mmDevice,AudioClient audioClient) {
			_mmDevice=mmDevice;
			_audioClient=audioClient;
			try {
				WaveFormat waveFormat=audioClient.MixFormat;
				Format=GetFormat(waveFormat);
				audioClient.Initialize(AudioClientShareMode.Shared,AudioClientStreamFlags.EventCallback,BufferDuration,0,waveFormat,Guid.Empty);
				audioClient.SetEventHandle(_eventWaitHandle.SafeWaitHandle.DangerousGetHandle());//the handle outlives the client (Dispose)
				_audioCaptureClient=audioClient.AudioCaptureClient;
			}
			catch {
				_eventWaitHandle.Dispose();//Open disposes the client and the device
				throw;
			}
		}

		public void Start() {
			Call(() => _audioClient.Start());
		}

		public int Read(ref byte[] buffer) {
			try {
				AudioCaptureClient audioCaptureClient=_audioCaptureClient ?? throw new ObjectDisposedException(nameof(WasapiDictationCapture));
				if(audioCaptureClient.GetNextPacketSize()==0) {
					return 0;
				}
				using CaptureBufferLease captureBufferLease=audioCaptureClient.GetBufferLease(Format.BytesPerFrame);
				int count=captureBufferLease.Buffer.Length;
				if(buffer.Length<count) {
					buffer=new byte[count];
				}
				if((captureBufferLease.Flags & AudioClientBufferFlags.Silent)!=0) {
					Array.Clear(buffer,0,count);//Windows leaves the bytes of a silent piece undefined
				}
				else {
					captureBufferLease.Buffer.CopyTo(buffer);
				}
				if(_hasRead && (captureBufferLease.Flags & AudioClientBufferFlags.DataDiscontinuity)!=0) {
					_countBreaks++;
				}
				_hasRead=true;
				return count;
			}
			catch(COMException ex) {
				throw GetException(ex);
			}
		}

		public void Stop() {
			Call(() => _audioClient.Stop());
		}

		public void Dispose() {
			if(_isDisposed) {
				return;
			}
			_isDisposed=true;
			if(_countBreaks>0) {
				ApiLog.Write("Dictation: Windows lost sound "+_countBreaks+" times during a recording.");
			}
			_audioCaptureClient=null;
			_audioClient.Dispose();//and its capture client
			_mmDevice.Dispose();
			_eventWaitHandle.Dispose();
		}

		private static void Call(Action action) {
			try {
				action();
			}
			catch(COMException ex) {
				throw GetException(ex);
			}
		}

		private static DictationCaptureFormat GetFormat(WaveFormat waveFormat) {
			WaveFormat waveFormatStandard=waveFormat.AsStandardWaveFormat();//an extensible format as the plain one it stands for
			DictationSampleType? dictationSampleType=null;
			if(waveFormatStandard.Encoding==WaveFormatEncoding.IeeeFloat && waveFormatStandard.BitsPerSample==32) {
				dictationSampleType=DictationSampleType.Float32;
			}
			else if(waveFormatStandard.Encoding==WaveFormatEncoding.Pcm) {
				switch(waveFormatStandard.BitsPerSample) {
					case 16:
						dictationSampleType=DictationSampleType.Pcm16;
						break;
					case 24:
						dictationSampleType=DictationSampleType.Pcm24;
						break;
					case 32:
						dictationSampleType=DictationSampleType.Pcm32;
						break;
				}
			}
			if(dictationSampleType!=null) {
				DictationCaptureFormat dictationCaptureFormat=new DictationCaptureFormat(waveFormat.SampleRate,waveFormat.Channels,dictationSampleType.Value);
				if(dictationCaptureFormat.IsSupported() && dictationCaptureFormat.BytesPerFrame==waveFormat.BlockAlign) {
					return dictationCaptureFormat;
				}
			}
			throw new DictationCaptureException("Open PMS cannot record in this microphone's format.");
		}

		private static DictationCaptureException GetException(Exception ex) {
			string message;
			if(ex is AudioDeviceDisconnectedException || ex is ArgumentException || ex.HResult==HResultNotFound || ex.HResult==HResultInvalid) {
				message="The microphone is not connected.";
			}
			else if(ex is AudioDeviceInUseException) {
				message="Another program is using the microphone for itself only.";
			}
			else if(ex is UnauthorizedAccessException || ex.HResult==HResultAccessDenied) {
				message="Windows does not let programs use the microphone. Turn it on in Windows' Settings, Privacy & security, Microphone.";
			}
			else if(ex.HResult==HResultServiceNotRunning) {
				message="Windows' audio service is not running.";
			}
			else {
				message="The microphone could not be used (Windows' code 0x"+ex.HResult.ToString("X8")+").";
			}
			return new DictationCaptureException(message,ex);
		}
	}
}
