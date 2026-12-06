// The speech layer's engine on Whisper.net 1.9.1, the .NET binding of whisper.cpp, with its Vulkan and CPU runtimes. Package SCRIBE-0
// (docs/specs/scribing.md, section 8.1). The program never downloads a model: Whisper.net's WhisperGgmlDownloader is not used here (SpeechTests
// reads this folder for it).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Whisper.net;
using Whisper.net.LibraryLoader;
using Whisper.net.Logger;

namespace OpenPmsDentalBusiness.Speech {
	//OpenPmsDentalBusiness has a Task class (the task list); here Task is the TPL's.
	using Task=System.Threading.Tasks.Task;

	///<summary>Loads whisper.cpp models through Whisper.net. Whisper.net loads its native library once per process and keeps the choice in its own
	///RuntimeOptions; this factory sets the order before the first load (Vulkan then CPU, or CPU alone) and reads back what was loaded. It keeps no
	///static state of its own; the program keeps one factory.</summary>
	public class WhisperSpeechEngineFactory:ISpeechEngineFactory {
		///<summary>The highest Vulkan device number accepted.</summary>
		public const int MaxGpuDevice=15;
		///<summary>Loads in one process take turns: Whisper.net's native log is process-wide, and each load reads its own lines from it.</summary>
		private static readonly object _lockLoad=new object();
		private readonly SpeechLimits _speechLimits;
		private readonly Action<string> _actionLog;

		public WhisperSpeechEngineFactory(SpeechLimits? speechLimits=null,Action<string>? actionLog=null) {
			_speechLimits=speechLimits??new SpeechLimits();
			_actionLog=actionLog??SpeechLog.Write;
		}

		public Task<ISpeechEngine> LoadAsync(string modelPath,SpeechDevice speechDevice,int gpuDevice=0,CancellationToken cancellationToken=default) {
			return Task.Run(() => Load(modelPath,speechDevice,gpuDevice,cancellationToken),cancellationToken);
		}

		private ISpeechEngine Load(string modelPath,SpeechDevice speechDevice,int gpuDevice,CancellationToken cancellationToken) {
			string pathModel;
			try {
				pathModel=SpeechInputChecks.CheckModelFile(modelPath,_speechLimits);
				if(gpuDevice<0 || gpuDevice>MaxGpuDevice) {
					throw new SpeechEngineException("The GPU device must be 0 to "+MaxGpuDevice+", not "+gpuDevice+".");
				}
			}
			catch(SpeechEngineException ex) {
				_actionLog("Model refused: "+ex.Message);
				throw;
			}
			cancellationToken.ThrowIfCancellationRequested();
			lock(_lockLoad) {
				if(RuntimeOptions.LoadedLibrary==null) {
					RuntimeOptions.RuntimeLibraryOrder=speechDevice==SpeechDevice.Cpu
						? new List<RuntimeLibrary> { RuntimeLibrary.Cpu }
						: new List<RuntimeLibrary> { RuntimeLibrary.Vulkan,RuntimeLibrary.Cpu };
				}
				WhisperLoadLog whisperLoadLog=new WhisperLoadLog();
				WhisperFactory whisperFactory;
				using(LogProvider.AddLogger(whisperLoadLog.Add)) {
					WhisperFactoryOptions whisperFactoryOptions=new WhisperFactoryOptions();
					whisperFactoryOptions.UseGpu=speechDevice==SpeechDevice.GpuThenCpu;
					whisperFactoryOptions.GpuDevice=gpuDevice;
					try {
						whisperFactory=WhisperFactory.FromPath(pathModel,whisperFactoryOptions);
					}
					catch(Exception ex) when(ex is WhisperModelLoadException || ex is DllNotFoundException || ex is EntryPointNotFoundException
						|| ex is BadImageFormatException || ex is InvalidOperationException || ex is NotSupportedException)
					{
						string message="The model could not be loaded: "+pathModel+" ("+ex.GetType().Name+": "+ex.Message+")";
						_actionLog(message);
						throw new SpeechEngineException(message,ex);
					}
				}
				RuntimeLibrary? runtimeLibrary=RuntimeOptions.LoadedLibrary;
				WhisperLoadResult whisperLoadResult=whisperLoadLog.GetResult(speechDevice,gpuDevice,runtimeLibrary);
				_actionLog("Model loaded: "+pathModel+", runtime "+(runtimeLibrary?.ToString()??"unknown")+", backend "+whisperLoadResult.Backend
					+(whisperLoadResult.DeviceName=="" ? "" : ", device "+whisperLoadResult.DeviceName)
					+(whisperLoadResult.FallbackReason=="" ? "" : ", "+whisperLoadResult.FallbackReason));
				return new WhisperSpeechEngine(whisperFactory,whisperLoadResult,_speechLimits,_actionLog);
			}
		}
	}

	///<summary>What a load found: the backend, the GPU's name and the model's type, read from whisper.cpp's own log lines of that load.</summary>
	public class WhisperLoadResult {
		public SpeechBackend Backend { get; }
		public string DeviceName { get; }
		public string FallbackReason { get; }
		public string ModelType { get; }

		public WhisperLoadResult(SpeechBackend speechBackend,string deviceName,string fallbackReason,string modelType) {
			Backend=speechBackend;
			DeviceName=deviceName;
			FallbackReason=fallbackReason;
			ModelType=modelType;
		}
	}

	///<summary>The native log lines of one load, and what they say. whisper.cpp writes "ggml_vulkan: 0 = NAME (VENDOR) | ..." for each Vulkan device,
	///"whisper_model_load:      Vulkan0 total size =   487.01 MB" for the buffer that holds the model, and "type          = 3 (small)". Lines are
	///bounded and only matched, never executed or shown as they are.</summary>
	public class WhisperLoadLog {
		private const int MAX_LINES=2000;
		private const int MAX_LINE_CHARS=400;
		private static readonly Regex _regexDevice=new Regex(@"ggml_vulkan: (\d{1,2}) = ([^|(]{1,120})",RegexOptions.CultureInvariant);
		private static readonly Regex _regexModelBuffer=new Regex(@"whisper_model_load:\s+(\S{1,40}) total size",RegexOptions.CultureInvariant);
		private static readonly Regex _regexType=new Regex(@"whisper_model_load: type\s+=\s+\d+ \(([a-z0-9 .\-]{1,40})\)",RegexOptions.CultureInvariant);
		private readonly object _lock=new object();
		private readonly List<string> _listLines=new List<string>();

		///<summary>For LogProvider.AddLogger; called on native threads.</summary>
		public void Add(WhisperLogLevel whisperLogLevel,string? text) {
			if(string.IsNullOrEmpty(text)) {
				return;
			}
			lock(_lock) {
				foreach(string line in text!.Split('\n')) {
					if(_listLines.Count>=MAX_LINES) {
						return;
					}
					string lineTrimmed=line.TrimEnd('\r');
					_listLines.Add(lineTrimmed.Length>MAX_LINE_CHARS ? lineTrimmed.Substring(0,MAX_LINE_CHARS) : lineTrimmed);
				}
			}
		}

		public List<string> GetLines() {
			lock(_lock) {
				return new List<string>(_listLines);
			}
		}

		///<summary>The backend: the GPU when the GPU was asked for, the Vulkan build is loaded and the model's buffer is on Vulkan device gpuDevice;
		///otherwise the CPU, with the reason when the GPU was asked for.</summary>
		public WhisperLoadResult GetResult(SpeechDevice speechDevice,int gpuDevice,RuntimeLibrary? runtimeLibrary) {
			Dictionary<int,string> dictDevices=new Dictionary<int,string>();
			List<string> listBuffers=new List<string>();
			string modelType="";
			foreach(string line in GetLines()) {
				Match match=_regexDevice.Match(line);
				if(match.Success) {
					dictDevices[int.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture)]=match.Groups[2].Value.Trim();
					continue;
				}
				match=_regexModelBuffer.Match(line);
				if(match.Success) {
					listBuffers.Add(match.Groups[1].Value);
					continue;
				}
				match=_regexType.Match(line);
				if(match.Success) {
					modelType=match.Groups[1].Value;
				}
			}
			if(speechDevice==SpeechDevice.Cpu) {
				return new WhisperLoadResult(SpeechBackend.Cpu,"","",modelType);
			}
			if(runtimeLibrary!=RuntimeLibrary.Vulkan) {
				string reason=runtimeLibrary==null
					? "the native runtime that was loaded is unknown"
					: "the "+runtimeLibrary+" runtime is loaded in this program (no Vulkan driver, or the CPU was chosen first)";
				return new WhisperLoadResult(SpeechBackend.Cpu,"","GPU not used: "+reason,modelType);
			}
			string deviceBuffer="Vulkan"+gpuDevice.ToString(CultureInfo.InvariantCulture);
			if(!listBuffers.Contains(deviceBuffer)) {
				string reason=dictDevices.Count==0 ? "no Vulkan GPU was found" : "the model is not on Vulkan device "+gpuDevice;
				return new WhisperLoadResult(SpeechBackend.Cpu,"","GPU not used: "+reason,modelType);
			}
			string deviceName;
			if(!dictDevices.TryGetValue(gpuDevice,out deviceName)) {
				deviceName=deviceBuffer;
			}
			return new WhisperLoadResult(SpeechBackend.Gpu,deviceName,"",modelType);
		}
	}

	///<summary>A model loaded through Whisper.net. Each transcription builds its own processor (whisper.cpp state), runs it on a thread-pool thread
	///and hands its segments to the caller through a channel. Dispose cancels running transcriptions; the model is freed when the last one ends.
	///</summary>
	public class WhisperSpeechEngine:ISpeechEngine {
		private readonly object _lock=new object();
		private readonly WhisperFactory _whisperFactory;
		private readonly SpeechLimits _speechLimits;
		private readonly Action<string> _actionLog;
		private readonly CancellationTokenSource _cancellationTokenSourceDispose=new CancellationTokenSource();
		private int _countRunning;
		private bool _isDisposed;
		private bool _isFactoryDisposed;

		public SpeechBackend Backend { get; }
		public string DeviceName { get; }
		public string FallbackReason { get; }
		public string ModelType { get; }

		public WhisperSpeechEngine(WhisperFactory whisperFactory,WhisperLoadResult whisperLoadResult,SpeechLimits speechLimits,Action<string> actionLog) {
			_whisperFactory=whisperFactory;
			_speechLimits=speechLimits;
			_actionLog=actionLog;
			Backend=whisperLoadResult.Backend;
			DeviceName=whisperLoadResult.DeviceName;
			FallbackReason=whisperLoadResult.FallbackReason;
			ModelType=whisperLoadResult.ModelType;
		}

		public async IAsyncEnumerable<SpeechSegment> TranscribeAsync(ReadOnlyMemory<float> samples,SpeechOptions speechOptions,
			[EnumeratorCancellation] CancellationToken cancellationToken=default)
		{
			string language;
			string prompt;
			int threads;
			try {
				SpeechInputChecks.CheckAudio(samples.Span,_speechLimits);
				language=SpeechInputChecks.CheckLanguage(speechOptions.Language);
				prompt=SpeechInputChecks.CleanPrompt(speechOptions.Prompt,_speechLimits);
				threads=SpeechInputChecks.CheckThreads(speechOptions.Threads,_speechLimits);
			}
			catch(SpeechEngineException ex) {
				_actionLog("Transcription refused: "+ex.Message);
				throw;
			}
			lock(_lock) {
				if(_isDisposed) {
					throw new ObjectDisposedException(nameof(WhisperSpeechEngine));
				}
				_countRunning++;
			}
			CancellationTokenSource cancellationTokenSource=CancellationTokenSource.CreateLinkedTokenSource(cancellationToken,_cancellationTokenSourceDispose.Token);
			try {
				await foreach(SpeechSegment speechSegment in SpeechPump.RunAsync((actionSegment,cancellationTokenProduce)
					=> ProduceAsync(samples,language,prompt,threads,actionSegment,cancellationTokenProduce),cancellationTokenSource.Token).ConfigureAwait(false))
				{
					yield return speechSegment;
				}
			}
			finally {
				//The pump has waited for whisper.cpp to stop, so its state is freed and the model may go.
				cancellationTokenSource.Dispose();
				EndRun();
			}
		}

		///<summary>Runs on a thread-pool thread (SpeechPump): one whisper.cpp state for this transcription, its segments handed over as they come.
		///</summary>
		private async Task ProduceAsync(ReadOnlyMemory<float> samples,string language,string prompt,int threads,Action<SpeechSegment> actionSegment,
			CancellationToken cancellationToken)
		{
			try {
				WhisperProcessorBuilder whisperProcessorBuilder=_whisperFactory.CreateBuilder().WithLanguage(language);
				if(prompt!="") {
					whisperProcessorBuilder=whisperProcessorBuilder.WithPrompt(prompt);
				}
				if(threads>0) {
					whisperProcessorBuilder=whisperProcessorBuilder.WithThreads(threads);
				}
				using(WhisperProcessor whisperProcessor=whisperProcessorBuilder.Build()) {
					await foreach(SegmentData segmentData in whisperProcessor.ProcessAsync(samples,cancellationToken).ConfigureAwait(false)) {
						actionSegment(new SpeechSegment(segmentData.Text,segmentData.Start,segmentData.End,segmentData.Probability));
					}
				}
			}
			catch(Exception ex) when(ex is WhisperProcessingException || ex is InvalidOperationException || ex is ObjectDisposedException) {
				if(cancellationToken.IsCancellationRequested) {
					throw new OperationCanceledException("The transcription was cancelled.",ex,cancellationToken);
				}
				string message="The transcription failed ("+ex.GetType().Name+": "+ex.Message+")";
				_actionLog(message);
				throw new SpeechEngineException(message,ex);
			}
		}

		private void EndRun() {
			bool isFreeNow;
			lock(_lock) {
				_countRunning--;
				isFreeNow=_isDisposed && _countRunning==0 && !_isFactoryDisposed;
				if(isFreeNow) {
					_isFactoryDisposed=true;
				}
			}
			if(isFreeNow) {
				_whisperFactory.Dispose();
				_cancellationTokenSourceDispose.Dispose();
			}
		}

		public void Dispose() {
			bool isFreeNow;
			lock(_lock) {
				if(_isDisposed) {
					return;
				}
				_isDisposed=true;
				isFreeNow=_countRunning==0;
				if(isFreeNow) {
					_isFactoryDisposed=true;
				}
			}
			_cancellationTokenSourceDispose.Cancel();
			if(isFreeNow) {
				_whisperFactory.Dispose();
				_cancellationTokenSourceDispose.Dispose();
			}
		}
	}
}
