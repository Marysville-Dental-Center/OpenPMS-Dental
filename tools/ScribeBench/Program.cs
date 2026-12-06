// ScribeBench: the benchmark that chooses the default dictation model (SCRIBE-0, docs/specs/scribing.md section 8.1; results in
// docs/reports/2026-11-29-scribe-benchmark.md). Not shipped.
//   ScribeBench audio <folder>                     the synthetic corpus as 16 kHz 16-bit mono WAV files, with corpus.json
//   ScribeBench run --models <file>[,<file>...] --audio <folder> --out <results.jsonl> [--configs gpu:none,gpu:dental,cpu:dental,...]
//                   [--repeat <n>] [--threads <n>] [--cpu-limit <n>]  one child process per model and configuration, one at a time, below-normal priority
//   ScribeBench one --model <file> --backend gpu|cpu|vulkan-cpu --prompt none|dental --audio <folder> --threads <n> [--limit <n>]
//                                                  one measurement, a JSON line on standard output (run starts it)
//   ScribeBench report <results.jsonl>             the results as Markdown tables (medians of repeats)
// Models come from whisper.cpp's model repository on Hugging Face (ggerganov/whisper.cpp), downloaded by the operator into a folder outside the
// repository. Nothing here downloads anything; the only other program it starts is nvidia-smi, where present, to read GPU memory.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Speech.AudioFormat;
using System.Speech.Synthesis;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Speech;
using Whisper.net.LibraryLoader;

namespace ScribeBench {
	public class ClipRecord {
		public string File { get; set; }="";
		public string Voice { get; set; }="";
		public string Sentence { get; set; }="";
		public string Spoken { get; set; }="";
		public double Seconds { get; set; }
	}

	public class RunResult {
		public string Model { get; set; }="";
		public string Sha256 { get; set; }="";
		public long ModelBytes { get; set; }
		public string Backend { get; set; }="";
		public string Prompt { get; set; }="";
		public int Threads { get; set; }
		public string EngineBackend { get; set; }="";
		public string Device { get; set; }="";
		public string Fallback { get; set; }="";
		public string ModelType { get; set; }="";
		public double LoadSeconds { get; set; }
		public double AudioSeconds { get; set; }
		public double TranscribeSeconds { get; set; }
		public double Rtf { get; set; }
		public double LatencyMedianSeconds { get; set; }
		public double LatencyMaxSeconds { get; set; }
		public long PeakWorkingSetBytes { get; set; }
		public long PrivateBytes { get; set; }
		public long GpuMemoryBytes { get; set; }
		///<summary>The buffers whisper.cpp reports it allocated (the model's and one transcription state's), in MB: on the GPU's memory when the
		///backend is the GPU.</summary>
		public double EngineBuffersMb { get; set; }
		public double Wer { get; set; }
		public double WerLow { get; set; }
		public double WerHigh { get; set; }
		public double DentalErrorRate { get; set; }
		public double DentalLow { get; set; }
		public double DentalHigh { get; set; }
		public int Clips { get; set; }
		public int ReferenceWords { get; set; }
		public int DentalTerms { get; set; }
		public double CpuLoadBeforePercent { get; set; }
		public string StartedUtc { get; set; }="";
		public List<string> Samples { get; set; }=new List<string>();
	}

	public static class Program {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions { WriteIndented=false };

		public static int Main(string[] args) {
			if(args.Length==0) {
				return Usage();
			}
			try {
				switch(args[0]) {
					case "audio":
						return args.Length==2 ? MakeAudio(args[1]) : Usage();
					case "run":
						return Run(ParseOptions(args));
					case "one":
						return RunOne(ParseOptions(args));
					case "report":
						return args.Length==2 ? Report(args[1]) : Usage();
					default:
						return Usage();
				}
			}
			catch(Exception ex) when(ex is IOException || ex is InvalidDataException || ex is SpeechEngineException || ex is ArgumentException
				|| ex is UnauthorizedAccessException || ex is JsonException || ex is InvalidOperationException)
			{
				Console.Error.WriteLine(ex.GetType().Name+": "+ex.Message);
				return 1;
			}
		}

		private static int Usage() {
			Console.Error.WriteLine("ScribeBench audio <folder> | run --models <files> --audio <folder> --out <file> [--configs ...] [--repeat n] [--threads n]"
				+" | one --model <file> --backend gpu|cpu|vulkan-cpu --prompt none|dental --audio <folder> --threads n | report <results.jsonl>");
			return 2;
		}

		private static Dictionary<string,string> ParseOptions(string[] args) {
			Dictionary<string,string> dict=new Dictionary<string,string>(StringComparer.Ordinal);
			for(int i=1;i<args.Length;i++) {
				if(!args[i].StartsWith("--",StringComparison.Ordinal) || i+1>=args.Length) {
					throw new ArgumentException("Expected --name value, not "+args[i]);
				}
				dict[args[i].Substring(2)]=args[i+1];
				i++;
			}
			return dict;
		}

		private static string Get(Dictionary<string,string> dict,string name,string? defaultValue=null) {
			string? value;
			if(dict.TryGetValue(name,out value)) {
				return value;
			}
			if(defaultValue!=null) {
				return defaultValue;
			}
			throw new ArgumentException("--"+name+" is missing.");
		}

		#region audio
		private static int MakeAudio(string folder) {
			Directory.CreateDirectory(folder);
			List<ClipRecord> listClips=new List<ClipRecord>();
			using(SpeechSynthesizer speechSynthesizer=new SpeechSynthesizer()) {
				List<string> listVoices=speechSynthesizer.GetInstalledVoices().Where(x => x.Enabled && x.VoiceInfo.Culture.Name.StartsWith("en",StringComparison.Ordinal))
					.Select(x => x.VoiceInfo.Name).OrderBy(x => x,StringComparer.Ordinal).ToList();
				//Windows lists a voice twice when it has both its desktop (SAPI) and its newer (OneCore) form: "Microsoft David Desktop" and
				//"Microsoft David". One of each voice: the newer form.
				listVoices=listVoices.Where(x => !(x.EndsWith(" Desktop",StringComparison.Ordinal) && listVoices.Contains(x.Substring(0,x.Length-" Desktop".Length)))).ToList();
				if(listVoices.Count==0) {
					throw new InvalidOperationException("No English voice of Windows speech synthesis is installed.");
				}
				SpeechAudioFormatInfo speechAudioFormatInfo=new SpeechAudioFormatInfo(SpeechAudio.SampleRate,AudioBitsPerSample.Sixteen,AudioChannel.Mono);
				speechSynthesizer.SelectVoice(listVoices[0]);
				speechSynthesizer.SetOutputToWaveFile(Path.Combine(folder,"warmup.wav"),speechAudioFormatInfo);
				speechSynthesizer.Speak(Corpus.WarmUp);
				for(int v=0;v<listVoices.Count;v++) {
					speechSynthesizer.SelectVoice(listVoices[v]);
					for(int s=0;s<Corpus.Sentences.Length;s++) {
						string fileName="v"+v.ToString(CultureInfo.InvariantCulture)+"-s"+s.ToString("00",CultureInfo.InvariantCulture)+".wav";
						string spoken=Corpus.GetSpoken(Corpus.Sentences[s]);
						speechSynthesizer.SetOutputToWaveFile(Path.Combine(folder,fileName),speechAudioFormatInfo);
						speechSynthesizer.Speak(spoken);
						speechSynthesizer.SetOutputToNull();
						float[] samples=WavReader.ReadSamples(File.ReadAllBytes(Path.Combine(folder,fileName)));
						listClips.Add(new ClipRecord { File=fileName,Voice=listVoices[v],Sentence=Corpus.Sentences[s],Spoken=spoken,
							Seconds=(double)samples.Length/SpeechAudio.SampleRate });
					}
				}
				speechSynthesizer.SetOutputToNull();
			}
			File.WriteAllText(Path.Combine(folder,"corpus.json"),JsonSerializer.Serialize(listClips,new JsonSerializerOptions { WriteIndented=true }));
			Console.WriteLine("Wrote "+listClips.Count+" clips, "+listClips.Sum(x => x.Seconds).ToString("0.0",CultureInfo.InvariantCulture)+" s of audio, to "+folder);
			return 0;
		}
		#endregion

		#region run
		private static int Run(Dictionary<string,string> dictOptions) {
			List<string> listModels=Get(dictOptions,"models").Split(',').Select(x => x.Trim()).Where(x => x!="").ToList();
			string audio=Get(dictOptions,"audio");
			string pathOut=Get(dictOptions,"out");
			List<string> listConfigs=Get(dictOptions,"configs","gpu:none,gpu:dental,cpu:dental").Split(',').Select(x => x.Trim()).ToList();
			int repeat=int.Parse(Get(dictOptions,"repeat","1"),CultureInfo.InvariantCulture);
			string threads=Get(dictOptions,"threads","8");
			//--cpu-limit n: the CPU runs transcribe n clips only (every k-th), as each takes a whisper.cpp pass over 30 seconds of audio.
			string cpuLimit=Get(dictOptions,"cpu-limit","0");
			string exe=Environment.ProcessPath??throw new InvalidOperationException("No process path.");
			using(Process processSelf=Process.GetCurrentProcess()) {
				processSelf.PriorityClass=ProcessPriorityClass.BelowNormal;
			}
			for(int r=0;r<repeat;r++) {
				foreach(string model in listModels) {
					foreach(string config in listConfigs) {
						string[] arrayParts=config.Split(':');
						if(arrayParts.Length!=2) {
							throw new ArgumentException("A configuration is backend:prompt, not "+config);
						}
						double cpuLoad=MeasureCpuLoadPercent();
						Console.WriteLine(DateTime.Now.ToString("HH:mm:ss",CultureInfo.InvariantCulture)+" "+Path.GetFileName(model)+" "+config+" (CPU load "
							+cpuLoad.ToString("0",CultureInfo.InvariantCulture)+"%)");
						string arguments="one --model \""+model+"\" --backend "+arrayParts[0]+" --prompt "+arrayParts[1]+" --audio \""+audio+"\" --threads "+threads+(arrayParts[0]=="gpu" ? "" : " --limit "+cpuLimit);
						string? line=RunChild(exe,arguments,out long gpuBytes,out string errors);
						if(line==null) {
							Console.WriteLine("  failed: "+errors);
							continue;
						}
						RunResult runResult=JsonSerializer.Deserialize<RunResult>(line)??throw new JsonException("No result.");
						runResult.GpuMemoryBytes=gpuBytes;
						runResult.CpuLoadBeforePercent=cpuLoad;
						File.AppendAllText(pathOut,JsonSerializer.Serialize(runResult,_jsonSerializerOptions)+Environment.NewLine);
						Console.WriteLine("  "+runResult.EngineBackend+" "+runResult.Device+" load "+F(runResult.LoadSeconds)+" s, RTF "+F(runResult.Rtf)
							+", WER "+P(runResult.Wer)+", dental "+P(runResult.DentalErrorRate));
					}
				}
			}
			return 0;
		}

		///<summary>Starts the child at below-normal priority, samples its GPU memory with nvidia-smi every half second where nvidia-smi is present, and
		///returns its last standard output line (the JSON result) or null when it failed.</summary>
		private static string? RunChild(string exe,string arguments,out long gpuBytesMax,out string errors) {
			gpuBytesMax=0;
			ProcessStartInfo processStartInfo=new ProcessStartInfo(exe,arguments);
			processStartInfo.UseShellExecute=false;
			processStartInfo.RedirectStandardOutput=true;
			processStartInfo.RedirectStandardError=true;
			processStartInfo.CreateNoWindow=true;
			using(Process process=Process.Start(processStartInfo)??throw new InvalidOperationException("The child did not start.")) {
				try {
					process.PriorityClass=ProcessPriorityClass.BelowNormal;
				}
				catch(InvalidOperationException) {
					//It has already ended; its result says why.
				}
				Task<string> taskOut=process.StandardOutput.ReadToEndAsync();
				Task<string> taskErr=process.StandardError.ReadToEndAsync();
				string? nvidiaSmi=FindNvidiaSmi();
				while(!process.WaitForExit(500)) {
					if(nvidiaSmi!=null) {
						gpuBytesMax=Math.Max(gpuBytesMax,ReadGpuBytes(nvidiaSmi,process.Id));
					}
				}
				process.WaitForExit();
				string output=taskOut.Result;
				errors=taskErr.Result.Trim();
				if(process.ExitCode!=0) {
					return null;
				}
				string? last=output.Split(new[] { '\r','\n' },StringSplitOptions.RemoveEmptyEntries).LastOrDefault();
				return last;
			}
		}

		private static string? FindNvidiaSmi() {
			string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System),"nvidia-smi.exe");
			return File.Exists(path) ? path : null;
		}

		///<summary>The GPU memory nvidia-smi lists for the process, in bytes (its "used_memory" in MiB), or 0.</summary>
		private static long ReadGpuBytes(string nvidiaSmi,int processId) {
			ProcessStartInfo processStartInfo=new ProcessStartInfo(nvidiaSmi,"--query-compute-apps=pid,used_memory --format=csv,noheader,nounits");
			processStartInfo.UseShellExecute=false;
			processStartInfo.RedirectStandardOutput=true;
			processStartInfo.CreateNoWindow=true;
			try {
				using(Process process=Process.Start(processStartInfo)!) {
					string output=process.StandardOutput.ReadToEnd();
					if(!process.WaitForExit(5000)) {
						process.Kill();
						return 0;
					}
					if(output.Length>100000) {
						return 0;
					}
					long total=0;
					foreach(string line in output.Split('\n')) {
						string[] arrayParts=line.Split(',');
						if(arrayParts.Length==2 && int.TryParse(arrayParts[0].Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out int pid) && pid==processId
							&& long.TryParse(arrayParts[1].Trim(),NumberStyles.None,CultureInfo.InvariantCulture,out long mib))
						{
							total+=mib*1024*1024;
						}
					}
					return total;
				}
			}
			catch(System.ComponentModel.Win32Exception) {
				return 0;
			}
		}

		[DllImport("kernel32.dll",SetLastError=true)]
		[return: MarshalAs(UnmanagedType.Bool)]
		private static extern bool GetSystemTimes(out long idleTime,out long kernelTime,out long userTime);

		///<summary>The whole computer's CPU load over one second, in percent.</summary>
		private static double MeasureCpuLoadPercent() {
			if(!GetSystemTimes(out long idle1,out long kernel1,out long user1)) {
				return -1;
			}
			Thread.Sleep(1000);
			if(!GetSystemTimes(out long idle2,out long kernel2,out long user2)) {
				return -1;
			}
			long total=(kernel2-kernel1)+(user2-user1);//Kernel time includes idle time.
			return total<=0 ? 0 : 100.0*(total-(idle2-idle1))/total;
		}
		#endregion

		#region one
		private static int RunOne(Dictionary<string,string> dictOptions) {
			string model=Path.GetFullPath(Get(dictOptions,"model"));
			string backend=Get(dictOptions,"backend");
			string prompt=Get(dictOptions,"prompt");
			string audio=Get(dictOptions,"audio");
			int threads=int.Parse(Get(dictOptions,"threads","8"),CultureInfo.InvariantCulture);
			//--limit n: every k-th clip, so n clips spread over the voices and sentences (the slow CPU runs).
			int limit=int.Parse(Get(dictOptions,"limit","0"),CultureInfo.InvariantCulture);
			SpeechDevice speechDevice;
			switch(backend) {
				case "gpu":
					speechDevice=SpeechDevice.GpuThenCpu;
					break;
				case "cpu":
					speechDevice=SpeechDevice.Cpu;
					break;
				case "vulkan-cpu":
					//The fallback a computer without a usable GPU gets: the Vulkan build with the GPU off.
					RuntimeOptions.RuntimeLibraryOrder=new List<RuntimeLibrary> { RuntimeLibrary.Vulkan };
					speechDevice=SpeechDevice.Cpu;
					break;
				default:
					throw new ArgumentException("--backend is gpu, cpu or vulkan-cpu, not "+backend);
			}
			if(prompt!="none" && prompt!="dental") {
				throw new ArgumentException("--prompt is none or dental, not "+prompt);
			}
			List<ClipRecord> listClips=JsonSerializer.Deserialize<List<ClipRecord>>(File.ReadAllText(Path.Combine(audio,"corpus.json")))
				??throw new InvalidDataException("No corpus.json.");
			if(limit>0 && limit<listClips.Count) {
				double step=(double)listClips.Count/limit;
				listClips=Enumerable.Range(0,limit).Select(i => listClips[(int)(i*step)]).ToList();
			}
			RunResult runResult=new RunResult();
			runResult.Model=Path.GetFileName(model);
			runResult.ModelBytes=new FileInfo(model).Length;
			runResult.Sha256=GetSha256(model);
			runResult.Backend=backend;
			runResult.Prompt=prompt;
			runResult.Threads=threads;
			runResult.StartedUtc=DateTime.UtcNow.ToString("o",CultureInfo.InvariantCulture);
			StringBuilder stringBuilderLog=new StringBuilder();
			//whisper.cpp's own lines of its buffers: "whisper_model_load:      Vulkan0 total size =   487.01 MB" and the state's
			//"whisper_init_state: kv self size  =   12.58 MB", "compute buffer (encode) =   85.86 MB". Bounded; only numbers are read from them.
			List<double> listModelMb=new List<double>();
			Dictionary<string,double> dictStateMb=new Dictionary<string,double>(StringComparer.Ordinal);
			System.Text.RegularExpressions.Regex regexMb=new System.Text.RegularExpressions.Regex(@"=\s+(\d{1,6}(?:\.\d{1,3})?) MB",
				System.Text.RegularExpressions.RegexOptions.CultureInvariant);
			using IDisposable disposableLog=Whisper.net.Logger.LogProvider.AddLogger((level,message) => {
				if(string.IsNullOrEmpty(message) || message.Length>400) {
					return;
				}
				System.Text.RegularExpressions.Match match=regexMb.Match(message);
				if(!match.Success) {
					return;
				}
				double mb=double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture);
				lock(listModelMb) {
					if(message.Contains("whisper_model_load:") && message.Contains(" total size")) {
						listModelMb.Add(mb);
					}
					else if(message.Contains("whisper_init_state:") && (message.Contains(" size") || message.Contains("compute buffer"))) {
						string label=message.Substring(0,message.IndexOf('=')).Trim();
						if(!dictStateMb.ContainsKey(label)) {
							dictStateMb[label]=mb;//each label once: the first state's (the warm-up's)
						}
					}
				}
			});
			WhisperSpeechEngineFactory whisperSpeechEngineFactory=new WhisperSpeechEngineFactory(actionLog: x => stringBuilderLog.AppendLine(x));
			Stopwatch stopwatch=Stopwatch.StartNew();
			using(ISpeechEngine speechEngine=whisperSpeechEngineFactory.LoadAsync(model,speechDevice).GetAwaiter().GetResult()) {
				runResult.LoadSeconds=stopwatch.Elapsed.TotalSeconds;
				runResult.EngineBackend=speechEngine.Backend.ToString();
				runResult.Device=speechEngine.DeviceName;
				runResult.Fallback=speechEngine.FallbackReason;
				runResult.ModelType=speechEngine.ModelType;
				SpeechOptions speechOptions=new SpeechOptions { Language="en",Prompt=prompt=="dental" ? Corpus.DentalPrompt : "",Threads=threads };
				Transcribe(speechEngine,WavReader.ReadSamples(File.ReadAllBytes(Path.Combine(audio,"warmup.wav"))),speechOptions);
				List<ClipScore> listScores=new List<ClipScore>();
				List<double> listLatencies=new List<double>();
				foreach(ClipRecord clipRecord in listClips) {
					float[] samples=WavReader.ReadSamples(File.ReadAllBytes(Path.Combine(audio,clipRecord.File)));
					stopwatch.Restart();
					string text=Transcribe(speechEngine,samples,speechOptions);
					double seconds=stopwatch.Elapsed.TotalSeconds;
					listLatencies.Add(seconds);
					runResult.TranscribeSeconds+=seconds;
					runResult.AudioSeconds+=(double)samples.Length/SpeechAudio.SampleRate;
					List<NormalWord> listReference=TextNormalizer.Normalize(clipRecord.Sentence);
					List<NormalWord> listHypothesis=TextNormalizer.Normalize(text);
					ClipScore clipScore=WordScore.Score(listReference,listHypothesis);
					listScores.Add(clipScore);
					if(clipScore.Errors>0 && runResult.Samples.Count<12) {
						runResult.Samples.Add(clipRecord.File+": "+TextNormalizer.ToText(listReference)+" | "+TextNormalizer.ToText(listHypothesis));
					}
				}
				runResult.Clips=listScores.Count;
				runResult.ReferenceWords=listScores.Sum(x => x.ReferenceWords);
				runResult.DentalTerms=listScores.Sum(x => x.DentalTerms);
				runResult.Rtf=runResult.TranscribeSeconds/runResult.AudioSeconds;
				listLatencies.Sort();
				runResult.LatencyMedianSeconds=listLatencies[listLatencies.Count/2];
				runResult.LatencyMaxSeconds=listLatencies[listLatencies.Count-1];
				runResult.Wer=WordScore.GetWordErrorRate(listScores);
				(runResult.WerLow,runResult.WerHigh)=WordScore.GetBootstrapInterval(listScores,WordScore.GetWordErrorRate);
				runResult.DentalErrorRate=WordScore.GetDentalErrorRate(listScores);
				(runResult.DentalLow,runResult.DentalHigh)=WordScore.GetBootstrapInterval(listScores,WordScore.GetDentalErrorRate);
			}
			lock(listModelMb) {
				//The model once, and the state of one transcription (each transcription makes its own of the same sizes).
				runResult.EngineBuffersMb=listModelMb.Sum()+dictStateMb.Values.Sum();
			}
			using(Process processSelf=Process.GetCurrentProcess()) {
				processSelf.Refresh();
				runResult.PeakWorkingSetBytes=processSelf.PeakWorkingSet64;
				runResult.PrivateBytes=processSelf.PrivateMemorySize64;
			}
			Console.Error.Write(stringBuilderLog.ToString());
			Console.WriteLine(JsonSerializer.Serialize(runResult,_jsonSerializerOptions));
			return 0;
		}

		///<summary>One clip through the layer, as dictation would send it; the whole text.</summary>
		private static string Transcribe(ISpeechEngine speechEngine,float[] samples,SpeechOptions speechOptions) {
			return TranscribeAsync(speechEngine,samples,speechOptions).GetAwaiter().GetResult();
		}

		private static async Task<string> TranscribeAsync(ISpeechEngine speechEngine,float[] samples,SpeechOptions speechOptions) {
			StringBuilder stringBuilder=new StringBuilder();
			await foreach(SpeechSegment speechSegment in speechEngine.TranscribeAsync(samples,speechOptions).ConfigureAwait(false)) {
				stringBuilder.Append(speechSegment.Text);
			}
			return stringBuilder.ToString().Trim();
		}

		private static string GetSha256(string path) {
			using(FileStream fileStream=File.OpenRead(path))
			using(SHA256 sha256=SHA256.Create()) {
				return string.Concat(sha256.ComputeHash(fileStream).Select(x => x.ToString("x2",CultureInfo.InvariantCulture)));
			}
		}
		#endregion

		#region report
		private static int Report(string pathResults) {
			List<RunResult> listResults=File.ReadAllLines(pathResults).Where(x => x.Trim()!="")
				.Select(x => JsonSerializer.Deserialize<RunResult>(x)??throw new JsonException("An empty result.")).ToList();
			Console.WriteLine("| Model | File | Backend | Prompt | Runs | Load s | RTF | Latency median / max s | Peak RAM | GPU memory | WER (95% interval) | Dental-term errors (95% interval) |");
			Console.WriteLine("|---|---|---|---|---|---|---|---|---|---|---|---|");
			foreach(IGrouping<string,RunResult> grouping in listResults.GroupBy(x => x.Model+"|"+x.Backend+"|"+x.Prompt)) {
				List<RunResult> list=grouping.ToList();
				RunResult first=list[0];
				Console.WriteLine("| "+first.Model+" | "+Mb(first.ModelBytes)+" | "+first.Backend+(first.EngineBackend=="Gpu" ? " ("+first.Device+")" : "")
					+" | "+first.Prompt+" | "+list.Count+" | "+F(Median(list.Select(x => x.LoadSeconds)))+" | "+F(Median(list.Select(x => x.Rtf)))
					+" | "+F(Median(list.Select(x => x.LatencyMedianSeconds)))+" / "+F(Median(list.Select(x => x.LatencyMaxSeconds)))
					+" | "+Mb(list.Max(x => x.PeakWorkingSetBytes))+" | "+(first.EngineBackend=="Gpu" ? (list.Max(x => x.GpuMemoryBytes)>0 ? Mb(list.Max(x => x.GpuMemoryBytes)) : F0(list.Max(x => x.EngineBuffersMb))+" MB (whisper.cpp's buffers)") : "-")
					+" | "+P(first.Wer)+" ("+P(first.WerLow)+" - "+P(first.WerHigh)+") | "+P(first.DentalErrorRate)+" ("+P(first.DentalLow)+" - "+P(first.DentalHigh)+") |");
			}
			Console.WriteLine();
			foreach(IGrouping<string,RunResult> grouping in listResults.GroupBy(x => x.Model)) {
				RunResult first=grouping.First();
				Console.WriteLine("- "+first.Model+": "+first.ModelBytes+" bytes, SHA-256 "+first.Sha256+", type "+first.ModelType);
			}
			return 0;
		}

		private static double Median(IEnumerable<double> values) {
			List<double> list=values.OrderBy(x => x).ToList();
			return list.Count==0 ? 0 : (list.Count%2==1 ? list[list.Count/2] : (list[list.Count/2-1]+list[list.Count/2])/2);
		}

		private static string F(double value) {
			return value.ToString("0.00",CultureInfo.InvariantCulture);
		}

		private static string F0(double value) {
			return value.ToString("0",CultureInfo.InvariantCulture);
		}

		private static string P(double value) {
			return (value*100).ToString("0.0",CultureInfo.InvariantCulture)+"%";
		}

		private static string Mb(long bytes) {
			return (bytes/1048576.0).ToString("0",CultureInfo.InvariantCulture)+" MB";
		}
		#endregion
	}
}
