// SCRIBE-1b (docs/specs/scribe-1-dictation.md, sections 3 and 9; docs/port-notes/SCRIBE-1b.md): records one microphone to dictation's WAV file. One
// thread of its own opens the device, reads, converts and writes; what a caller asks (pause, stop, cancel) wakes it, and what the device had captured
// before that moment still belongs to the state before it, so nothing said is cut off. Nothing of the sound is ever logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Speech;

namespace OpenPmsDental {
	///<summary>Records one microphone at a time. Start waits for the device to open (a Bluetooth microphone can take a second or more) and Stop for
	///the last piece to be written, so a window calls both off its UI thread; the other members return at once. Events come on the recording's
	///thread: a handler posts to its window (BeginInvoke) and never waits for it.</summary>
	public sealed class MicrophoneRecorder:IDictationRecorder {
		private static readonly TimeSpan _timeSpanStart=TimeSpan.FromSeconds(15);
		private readonly Func<string,IDictationCapture> _funcOpenCapture;
		private readonly Func<string,PcmWavFile> _funcCreateFile;
		private readonly object _lock=new object();
		private DictationSession? _dictationSession;
		private bool _isDisposed;

		public event Action<float>? LevelChanged;
		public event Action<short[]>? SamplesRecorded;
		public event Action<DictationRecording>? EndedEarly;

		public MicrophoneRecorder():this(WasapiDictationCapture.Open,PcmWavFile.Create) {
		}

		///<summary>funcOpenCapture opens a microphone by its DeviceId ("" is the default) or throws DictationCaptureException; funcCreateFile creates the
		///file. Both run on the recording's thread.</summary>
		public MicrophoneRecorder(Func<string,IDictationCapture> funcOpenCapture,Func<string,PcmWavFile> funcCreateFile) {
			_funcOpenCapture=funcOpenCapture;
			_funcCreateFile=funcCreateFile;
		}

		///<summary>SCRIBE-5b: a recorder for live phrases (SamplesRecorded). It is started with the file path "" and writes no sound anywhere.</summary>
		public static MicrophoneRecorder CreateLive() {
			return new MicrophoneRecorder(WasapiDictationCapture.Open,CreateNoFile);
		}

		///<summary>Takes the samples as a file does, and keeps none.</summary>
		public static PcmWavFile CreateNoFile(string path) {
			if(path!="") {
				throw new ArgumentException("Live phrases have no file.",nameof(path));
			}
			return new PcmWavFile(Stream.Null);
		}

		///<summary>The length recorded so far, without the pauses.</summary>
		public TimeSpan Elapsed {
			get { return Current?.Elapsed ?? TimeSpan.Zero; }
		}

		public bool IsRecording {
			get { return Current?.IsRecording ?? false; }
		}

		public bool IsPaused {
			get { return Current?.IsPaused ?? false; }
		}

		private DictationSession? Current {
			get {
				lock(_lock) {
					return _dictationSession;
				}
			}
		}

		public string Start(string deviceId,string filePath) {
			DictationSession dictationSession;
			lock(_lock) {
				if(_isDisposed) {
					throw new ObjectDisposedException(nameof(MicrophoneRecorder));
				}
				if(_dictationSession!=null && !_dictationSession.IsEnded) {
					return "A recording is already under way.";
				}
				dictationSession=new DictationSession(_funcOpenCapture,_funcCreateFile,deviceId,filePath);
				dictationSession.LevelChanged=level => LevelChanged?.Invoke(level);
				dictationSession.SamplesRecorded=samples => SamplesRecorded?.Invoke(samples);
				dictationSession.EndedEarly=dictationRecording => EndedEarly?.Invoke(dictationRecording);
				_dictationSession=dictationSession;
			}
			string problem=dictationSession.Start(_timeSpanStart);
			if(problem!="") {
				lock(_lock) {
					if(_dictationSession==dictationSession) {
						_dictationSession=null;
					}
				}
			}
			return problem;
		}

		public void Pause() {
			Current?.SetPaused(true);
		}

		public void Resume() {
			Current?.SetPaused(false);
		}

		///<summary>Ends the recording. When it had already ended on its own (EndedEarly), what that gave, again. With no recording: Cancelled, no file.</summary>
		public DictationRecording Stop() {
			return Current?.End(DictationRecorderEnd.Stopped) ?? new DictationRecording { End=DictationRecorderEnd.Cancelled };
		}

		public void Cancel() {
			Current?.End(DictationRecorderEnd.Cancelled);
		}

		///<summary>Stops a recording that still runs; its file stays, whole.</summary>
		public void Dispose() {
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
			}
			Stop();
		}
	}

	///<summary>One recording, from opening the device to the closed file.</summary>
	[SuppressMessage("Design","CA1001",Justification="A late caller may still set an event: the handles go with the session.")]
	internal sealed class DictationSession {
		private const int WaitMilliseconds=100;
		///<summary>A microphone in use gives sound all the time, silence too. This many waits in a row without any: it is gone (5 seconds).</summary>
		private const int WaitsEmptyMax=50;
		///<summary>How long a caller waits for the thread before it closes the file itself (a driver that hangs).</summary>
		private static readonly TimeSpan _timeSpanEnd=TimeSpan.FromSeconds(3);
		private const int SamplesPerLevel=PcmWavFile.SampleRate/10;

		private readonly Func<string,IDictationCapture> _funcOpenCapture;
		private readonly Func<string,PcmWavFile> _funcCreateFile;
		private readonly string _deviceId;
		private readonly string _filePath;
		private readonly AutoResetEvent _autoResetEventAsked=new AutoResetEvent(false);
		private readonly ManualResetEventSlim _manualResetEventStarted=new ManualResetEventSlim(false);
		private readonly ManualResetEventSlim _manualResetEventEnded=new ManualResetEventSlim(false);
		///<summary>Guards what callers ask and the result. Never held while a device or a handler is waited for.</summary>
		private readonly object _lockState=new object();
		///<summary>Guards the converter and the file: the recording's thread, or a caller that closes the file because that thread hangs.</summary>
		private readonly object _lockFile=new object();
		//Guarded by _lockState
		private DictationRecorderEnd? _endAsked;
		private bool _isPauseAsked;
		private bool _isStarted;
		private string _problemStart="";
		private DictationRecording? _dictationRecording;
		//Guarded by _lockFile
		private PcmWavFile? _pcmWavFile;
		private DictationConverter? _dictationConverter;
		private readonly DictationJoin _dictationJoin=new DictationJoin();
		private bool _isFileEnded;
		//The recording's thread only
		private float _levelMax;
		private int _levelCount;
		private float _peak;
		private long _samples;

		public Action<float>? LevelChanged;
		public Action<short[]>? SamplesRecorded;
		public Action<DictationRecording>? EndedEarly;

		public DictationSession(Func<string,IDictationCapture> funcOpenCapture,Func<string,PcmWavFile> funcCreateFile,string deviceId,string filePath) {
			_funcOpenCapture=funcOpenCapture;
			_funcCreateFile=funcCreateFile;
			_deviceId=deviceId;
			_filePath=filePath;
		}

		public TimeSpan Elapsed {
			get { return PcmWavFile.GetLength(Interlocked.Read(ref _samples)*PcmWavFile.BytesPerSample); }
		}

		public bool IsRecording {
			get {
				lock(_lockState) {
					return _isStarted && _endAsked==null && _dictationRecording==null;
				}
			}
		}

		public bool IsPaused {
			get {
				lock(_lockState) {
					return _isStarted && _endAsked==null && _dictationRecording==null && _isPauseAsked;
				}
			}
		}

		public bool IsEnded {
			get {
				lock(_lockState) {
					return _dictationRecording!=null || _problemStart!="";
				}
			}
		}

		public string Start(TimeSpan timeSpanMax) {
			Thread thread=new Thread(Run) { IsBackground=true,Name="Dictation recording" };
			thread.Start();
			bool isAnswered=_manualResetEventStarted.Wait(timeSpanMax);
			lock(_lockState) {
				if(!isAnswered && !_isStarted && _problemStart=="") {
					_problemStart="The microphone does not answer. Turn it off and on, or plug it in again.";//the thread, when it comes back, sees this
				}
				return _problemStart;
			}
		}

		public void SetPaused(bool isPaused) {
			lock(_lockState) {
				_isPauseAsked=isPaused;
			}
			_autoResetEventAsked.Set();
		}

		public DictationRecording End(DictationRecorderEnd dictationRecorderEnd) {
			bool isFirst;
			lock(_lockState) {
				if(!_isStarted) {
					if(_problemStart=="") {
						_problemStart="The recording was stopped before it began.";//the thread, still opening the microphone, sees this
					}
					return new DictationRecording { End=DictationRecorderEnd.Cancelled };
				}
				isFirst=_endAsked==null;
				_endAsked=_endAsked ?? dictationRecorderEnd;//EndedEarly is not raised any more
				if(_dictationRecording!=null) {
					return GetResult(isFirst && dictationRecorderEnd==DictationRecorderEnd.Cancelled);
				}
			}
			_autoResetEventAsked.Set();
			if(!_manualResetEventEnded.Wait(_timeSpanEnd)) {
				ApiLog.Write("Dictation: the microphone's driver did not answer at the end of a recording.");
				EndFile(dictationRecorderEnd);
			}
			lock(_lockState) {
				return GetResult(isFirst && dictationRecorderEnd==DictationRecorderEnd.Cancelled);
			}
		}

		///<summary>The result, under _lockState. isCancelled: a recording that ended on its own just before it was cancelled is not wanted either.</summary>
		private DictationRecording GetResult(bool isCancelled) {
			if(_dictationRecording==null) {
				return new DictationRecording { End=DictationRecorderEnd.WriteFailed,FilePath=_filePath };
			}
			if(isCancelled && _dictationRecording.End!=DictationRecorderEnd.Cancelled) {
				DeleteFile();
				_dictationRecording=new DictationRecording { End=DictationRecorderEnd.Cancelled,PeakLevel=_dictationRecording.PeakLevel };
			}
			return _dictationRecording;
		}

		private void Run() {
			IDictationCapture? dictationCapture=null;
			try {
				dictationCapture=Open();
				if(dictationCapture!=null) {
					Record(dictationCapture);
				}
			}
			finally {
				dictationCapture?.Dispose();
			}
		}

		///<summary>Opens the microphone, then creates the file, then starts: a microphone that cannot be opened leaves no file. Null when it did not
		///start.</summary>
		private IDictationCapture? Open() {
			string problem;
			IDictationCapture? dictationCapture=null;
			bool isFileCreated=false;
			try {
				dictationCapture=_funcOpenCapture(_deviceId);
				lock(_lockFile) {
					_dictationConverter=new DictationConverter(dictationCapture.Format);
					_pcmWavFile=_funcCreateFile(_filePath);
				}
				isFileCreated=true;
				dictationCapture.Start();
				lock(_lockState) {
					_isStarted=_problemStart=="";//else the caller has given up waiting
					problem=_problemStart;
				}
			}
			catch(DictationCaptureException ex) {
				problem=ex.Message;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a recording's file could not be created: "+ex.GetType().Name);
				problem="Open PMS could not create the recording's file on this computer.";
			}
			catch(Exception ex) {//the last catch of this thread: anything else would end the program
				ApiLog.Write("Dictation: a recording did not start: "+ex.GetType().Name);
				problem="The microphone could not be used.";
			}
			if(problem=="") {
				_manualResetEventStarted.Set();
				return dictationCapture;
			}
			lock(_lockFile) {
				_pcmWavFile?.Dispose();
				_isFileEnded=true;
			}
			if(isFileCreated) {
				DeleteFile();
			}
			lock(_lockState) {
				if(_problemStart=="") {
					_problemStart=problem;
				}
			}
			_manualResetEventStarted.Set();
			dictationCapture?.Dispose();
			return null;
		}

		private void Record(IDictationCapture dictationCapture) {
			DictationRecorderEnd dictationRecorderEnd;
			try {
				dictationRecorderEnd=RecordUntilAsked(dictationCapture);
			}
			catch(DictationCaptureException) {
				dictationRecorderEnd=DictationRecorderEnd.DeviceLost;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a recording could not be written: "+ex.GetType().Name);
				dictationRecorderEnd=DictationRecorderEnd.WriteFailed;
			}
			catch(Exception ex) {//the last catch of this thread: what was recorded is kept, and the program runs on
				ApiLog.Write("Dictation: a recording ended with an error: "+ex.GetType().Name);
				dictationRecorderEnd=DictationRecorderEnd.DeviceLost;
			}
			bool isAsked;
			lock(_lockState) {
				isAsked=_endAsked!=null;
				if(_endAsked==DictationRecorderEnd.Cancelled) {
					dictationRecorderEnd=DictationRecorderEnd.Cancelled;//whatever happened while it was cancelled
				}
			}
			EndFile(dictationRecorderEnd);
			if(isAsked) {
				return;
			}
			DictationRecording dictationRecording;
			lock(_lockState) {
				if(_endAsked!=null) {
					return;//Stop came in the meantime and gives the result
				}
				dictationRecording=_dictationRecording!;
			}
			Raise(() => EndedEarly?.Invoke(dictationRecording));
		}

		private DictationRecorderEnd RecordUntilAsked(IDictationCapture dictationCapture) {
			WaitHandle[] waitHandles=new WaitHandle[] { _autoResetEventAsked,dictationCapture.DataReady };
			byte[] buffer=new byte[0];
			bool isPaused=false;
			int waitsEmpty=0;
			while(true) {
				int index=WaitHandle.WaitAny(waitHandles,WaitMilliseconds);
				DictationRecorderEnd? endAsked;
				bool isPauseAsked;
				lock(_lockState) {
					endAsked=_endAsked;
					isPauseAsked=_isPauseAsked;
				}
				if(endAsked!=null) {
					dictationCapture.Stop();
				}
				//What the device holds now was said before the caller asked: it is read in the state before.
				bool isAnyRead=false;
				int count;
				while((count=dictationCapture.Read(ref buffer))>0) {
					isAnyRead=true;
					if(!isPaused) {
						Add(buffer.AsSpan(0,count));
					}
				}
				if(endAsked!=null) {
					return endAsked.Value;
				}
				if(isPauseAsked!=isPaused) {
					isPaused=isPauseAsked;
					SwitchPause(isPaused,dictationCapture.Format);
				}
				if(isAnyRead) {
					waitsEmpty=0;
				}
				else if(index==WaitHandle.WaitTimeout && ++waitsEmpty>=WaitsEmptyMax) {
					throw new DictationCaptureException("The microphone gives no sound any more.");
				}
			}
		}

		private void Add(ReadOnlySpan<byte> bytes) {
			short[] samples;
			lock(_lockFile) {
				if(_isFileEnded) {
					return;
				}
				samples=_dictationConverter!.Convert(bytes);
				_pcmWavFile!.Write(_dictationJoin.Add(samples));
			}
			Report(samples);
		}

		///<summary>Each stretch between two pauses is converted for itself, so it keeps its exact length; the joint is faded, so it does not click.</summary>
		private void SwitchPause(bool isPaused,DictationCaptureFormat dictationCaptureFormat) {
			short[] samples=Array.Empty<short>();
			lock(_lockFile) {
				if(_isFileEnded) {
					return;
				}
				if(isPaused) {
					samples=_dictationConverter!.Finish();
					_pcmWavFile!.Write(_dictationJoin.Add(samples));
					_pcmWavFile.Write(_dictationJoin.EndStretch(isFaded:true));
				}
				else {
					_dictationConverter=new DictationConverter(dictationCaptureFormat);
					_dictationJoin.StartFaded();
				}
			}
			Report(samples);
		}

		///<summary>Tells what was recorded: the time, the samples and the level.</summary>
		private void Report(short[] samples) {
			if(samples.Length==0) {
				return;
			}
			Interlocked.Add(ref _samples,samples.Length);
			Raise(() => SamplesRecorded?.Invoke(samples));
			for(int i=0;i<samples.Length;i++) {
				_levelMax=Math.Max(_levelMax,Math.Abs((int)samples[i])/32768f);
				if(++_levelCount<SamplesPerLevel) {
					continue;
				}
				float level=_levelMax;
				lock(_lockState) {
					_peak=Math.Max(_peak,level);
				}
				_levelMax=0;
				_levelCount=0;
				Raise(() => LevelChanged?.Invoke(level));
			}
		}

		///<summary>A handler's error must not end the recording, nor the program.</summary>
		private static void Raise(Action action) {
			try {
				action();
			}
			catch(Exception ex) {
				ApiLog.Write("Dictation: a window's handler failed during a recording: "+ex.GetType().Name);
			}
		}

		///<summary>Closes the file, once, whoever comes first, and keeps the result.</summary>
		private void EndFile(DictationRecorderEnd dictationRecorderEnd) {
			if(!Monitor.TryEnter(_lockFile,_timeSpanEnd)) {
				return;//the disk hangs; the file is repaired when it is next found
			}
			try {
				if(_isFileEnded) {
					return;
				}
				_isFileEnded=true;
				TimeSpan length=TimeSpan.Zero;
				if(dictationRecorderEnd==DictationRecorderEnd.Cancelled) {
					_pcmWavFile!.Dispose();
					DeleteFile();
				}
				else {
					if(dictationRecorderEnd!=DictationRecorderEnd.WriteFailed && !TryClose()) {
						dictationRecorderEnd=DictationRecorderEnd.WriteFailed;
					}
					length=dictationRecorderEnd==DictationRecorderEnd.WriteFailed ? SaveWhatIsThere()
						: PcmWavFile.GetLength(_pcmWavFile!.SampleCount*PcmWavFile.BytesPerSample);
				}
				lock(_lockState) {
					_dictationRecording=new DictationRecording {
						FilePath=dictationRecorderEnd==DictationRecorderEnd.Cancelled ? "" : _filePath,
						Length=length,
						End=dictationRecorderEnd,
						PeakLevel=Math.Max(_peak,_levelMax),
					};
				}
			}
			finally {
				Monitor.Exit(_lockFile);
				_manualResetEventEnded.Set();
			}
		}

		private bool TryClose() {
			try {
				_pcmWavFile!.Write(_dictationJoin.Add(_dictationConverter!.Finish()));
				_pcmWavFile.Write(_dictationJoin.EndStretch(isFaded:false));
				_pcmWavFile.Close();
				return true;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a recording could not be closed: "+ex.GetType().Name);
				return false;
			}
		}

		///<summary>After a failed write: the file with what did reach the disk, whole if Windows lets it.</summary>
		private TimeSpan SaveWhatIsThere() {
			try {
				_pcmWavFile!.Dispose();
				if(_filePath=="") {
					return TimeSpan.Zero;//live phrases: there is no file
				}
				return PcmWavFile.Repair(_filePath,out string _) ?? TimeSpan.Zero;
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a recording's file could not be repaired: "+ex.GetType().Name);
				return TimeSpan.Zero;
			}
		}

		private void DeleteFile() {
			if(_filePath=="") {
				return;//live phrases: there is no file
			}
			try {
				File.Delete(_filePath);
			}
			catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
				ApiLog.Write("Dictation: a cancelled recording's file could not be deleted: "+ex.GetType().Name);
			}
		}
	}

	///<summary>Joins the stretches between pauses: the last 5 ms before a pause fade out and the first 5 ms after it fade in, so the joint has no click.
	///It adds and drops no sample; it holds the last 5 ms back until it knows whether a pause follows.</summary>
	public sealed class DictationJoin {
		public const int FadeSamples=PcmWavFile.SampleRate/200;

		private short[] _held=Array.Empty<short>();
		///<summary>How far the fade in has come; FadeSamples when none is under way.</summary>
		private int _fadeIn=FadeSamples;

		///<summary>The next stretch fades in.</summary>
		public void StartFaded() {
			_fadeIn=0;
		}

		///<summary>What can be written now.</summary>
		public short[] Add(short[] samples) {
			short[] all=new short[_held.Length+samples.Length];
			_held.CopyTo(all,0);
			samples.CopyTo(all,_held.Length);
			for(int i=_held.Length;i<all.Length && _fadeIn<FadeSamples;i++) {
				all[i]=Fade(all[i],++_fadeIn);
			}
			int count=Math.Max(0,all.Length-FadeSamples);
			_held=all.AsSpan(count).ToArray();
			return all.AsSpan(0,count).ToArray();
		}

		///<summary>The held samples, faded out before a pause.</summary>
		public short[] EndStretch(bool isFaded) {
			short[] samples=_held;
			_held=Array.Empty<short>();
			for(int i=0;isFaded && i<samples.Length;i++) {
				samples[i]=Fade(samples[i],samples.Length-i);
			}
			return samples;
		}

		private static short Fade(short sample,int step) {
			return (short)(sample*step/(FadeSamples+1));
		}
	}
}
