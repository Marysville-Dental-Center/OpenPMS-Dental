// The speech layer's input checks (SCRIBE-0, docs/specs/scribing.md section 8.1; CLAUDE.md, untrusted input) and what a load reports, read from
// whisper.cpp's log lines. None of these touch the native engine.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Speech;
using Whisper.net.LibraryLoader;
using Whisper.net.Logger;

namespace SpeechTests {
	[TestClass]
	public class SpeechInputTests {
		private static string NewTempFile(byte[] content) {
			string folder=Path.Combine(Path.GetTempPath(),"SpeechTests-"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(folder);
			string path=Path.Combine(folder,"model.bin");
			File.WriteAllBytes(path,content);
			return path;
		}

		private static void DeleteTemp(string path) {
			try {
				Directory.Delete(Path.GetDirectoryName(path)!,true);
			}
			catch(IOException) {
			}
			catch(UnauthorizedAccessException) {
			}
		}

		[TestMethod]
		public void ModelFile_Missing_IsRefused() {
			SpeechEngineException ex=Assert.ThrowsExactly<SpeechEngineException>(
				() => SpeechInputChecks.CheckModelFile(Path.Combine(Path.GetTempPath(),"no-such-model-"+Guid.NewGuid().ToString("N")+".bin"),new SpeechLimits()));
			StringAssert.Contains(ex.Message,"missing");
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckModelFile("",new SpeechLimits()));
		}

		[TestMethod]
		public void ModelFile_WithoutTheMagic_IsRefused() {
			string path=NewTempFile(new byte[] { 0x50,0x4B,0x03,0x04,1,2,3,4 });
			try {
				SpeechEngineException ex=Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckModelFile(path,new SpeechLimits()));
				StringAssert.Contains(ex.Message,"not a whisper.cpp model");
			}
			finally {
				DeleteTemp(path);
			}
		}

		[TestMethod]
		public void ModelFile_TooLarge_IsRefused_AndOneWithTheMagic_Passes() {
			string path=NewTempFile(new byte[] { 0x6c,0x6d,0x67,0x67,0x9a,0xca,0,0,0,0,0,0 });
			try {
				Assert.AreEqual(Path.GetFullPath(path),SpeechInputChecks.CheckModelFile(path,new SpeechLimits()));
				SpeechEngineException ex=Assert.ThrowsExactly<SpeechEngineException>(
					() => SpeechInputChecks.CheckModelFile(path,new SpeechLimits { MaxModelBytes=8 }));
				StringAssert.Contains(ex.Message,"larger than 8 bytes");
			}
			finally {
				DeleteTemp(path);
			}
		}

		[TestMethod]
		public async Task Factory_RefusesABadModel_BeforeTheNativeLibraryIsTouched() {
			List<string> listLog=new List<string>();
			string path=NewTempFile(new byte[] { 1,2,3,4,5,6,7,8 });
			try {
				WhisperSpeechEngineFactory whisperSpeechEngineFactory=new WhisperSpeechEngineFactory(actionLog: x => { lock(listLog) { listLog.Add(x); } });
				await Assert.ThrowsExactlyAsync<SpeechEngineException>(() => whisperSpeechEngineFactory.LoadAsync(path,SpeechDevice.GpuThenCpu));
				await Assert.ThrowsExactlyAsync<SpeechEngineException>(() => whisperSpeechEngineFactory.LoadAsync(path,SpeechDevice.Cpu,gpuDevice:-1));
				Assert.IsTrue(listLog.Exists(x => x.StartsWith("Model refused: The file is not a whisper.cpp model",StringComparison.Ordinal)),string.Join("\n",listLog));
			}
			finally {
				DeleteTemp(path);
			}
		}

		[TestMethod]
		public void Audio_Empty_TooLong_OrNotANumber_IsRefused() {
			SpeechLimits speechLimits=new SpeechLimits { MaxAudio=TimeSpan.FromSeconds(1) };
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckAudio(new float[0],speechLimits));
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckAudio(new float[16001],speechLimits));
			SpeechInputChecks.CheckAudio(new float[16000],speechLimits);
			float[] arraySamples=new float[100];
			arraySamples[50]=float.NaN;
			StringAssert.Contains(Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckAudio(arraySamples,speechLimits)).Message,"at 50");
			arraySamples[50]=float.PositiveInfinity;
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckAudio(arraySamples,speechLimits));
		}

		[TestMethod]
		public void Pcm16_ToSamples() {
			float[] arraySamples=SpeechAudio.FromPcm16(new byte[] { 0x00,0x00,0xff,0x7f,0x00,0x80,0x00,0x40 });
			CollectionAssert.AreEqual(new[] { 0f,32767f/32768f,-1f,0.5f },arraySamples);
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechAudio.FromPcm16(new byte[3]));
			Assert.AreEqual(TimeSpan.FromSeconds(2),SpeechAudio.GetDuration(32000));
		}

		[TestMethod]
		public void Language_TwoOrThreeLowerCaseLetters() {
			Assert.AreEqual("en",SpeechInputChecks.CheckLanguage("en"));
			Assert.AreEqual("yue",SpeechInputChecks.CheckLanguage("yue"));
			foreach(string? bad in new[] { null,"","EN","e","english","en-US","e\u0000" }) {
				Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckLanguage(bad),bad??"null");
			}
		}

		[TestMethod]
		public void Prompt_CleanedAndBounded() {
			Assert.AreEqual("",SpeechInputChecks.CleanPrompt(null,new SpeechLimits()));
			Assert.AreEqual("Tooth 14 MOD, mesial.",SpeechInputChecks.CleanPrompt("  Tooth\t14\r\n MOD,\u0007 ​mesial.  ",new SpeechLimits()));
			Assert.AreEqual("abcde",SpeechInputChecks.CleanPrompt("abcdefgh",new SpeechLimits { MaxPromptChars=5 }));
			//A surrogate pair is never cut in half.
			Assert.AreEqual("abcd",SpeechInputChecks.CleanPrompt("abcd\U0001F600",new SpeechLimits { MaxPromptChars=5 }));
		}

		[TestMethod]
		public void Threads_ZeroToTheLimit() {
			Assert.AreEqual(0,SpeechInputChecks.CheckThreads(0,new SpeechLimits()));
			Assert.AreEqual(8,SpeechInputChecks.CheckThreads(8,new SpeechLimits()));
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckThreads(-1,new SpeechLimits()));
			Assert.ThrowsExactly<SpeechEngineException>(() => SpeechInputChecks.CheckThreads(65,new SpeechLimits()));
		}

		///<summary>The lines whisper.cpp 1.8.5 wrote for a load of small on the GPU on this project's build PC (two Vulkan devices).</summary>
		private static readonly string[] _arrayLinesGpu={
			"whisper_init_with_params_no_state: use gpu    = 1",
			"ggml_vulkan: Found 2 Vulkan devices:",
			"ggml_vulkan: 0 = NVIDIA RTX A1000 (NVIDIA) | uma: 0 | fp16: 1 | bf16: 1 | warp size: 32 | shared memory: 49152 | int dot: 1 | matrix cores: NV_coopmat2",
			"ggml_vulkan: 1 = Intel(R) UHD Graphics 630 (Intel Corporation) | uma: 1 | fp16: 1 | bf16: 0 | warp size: 32 | shared memory: 32768 | int dot: 0 | matrix cores: none",
			"whisper_model_load: type          = 3 (small)",
			"whisper_model_load:      Vulkan0 total size =   487.01 MB",
			"whisper_model_load: model size    =  487.01 MB",
		};

		private static WhisperLoadLog NewLog(IEnumerable<string> lines) {
			WhisperLoadLog whisperLoadLog=new WhisperLoadLog();
			foreach(string line in lines) {
				whisperLoadLog.Add(WhisperLogLevel.Info,line+"\n");
			}
			return whisperLoadLog;
		}

		[TestMethod]
		public void LoadLog_ModelOnVulkan0_IsTheGpu_WithItsName() {
			WhisperLoadResult whisperLoadResult=NewLog(_arrayLinesGpu).GetResult(SpeechDevice.GpuThenCpu,0,RuntimeLibrary.Vulkan);
			Assert.AreEqual(SpeechBackend.Gpu,whisperLoadResult.Backend);
			Assert.AreEqual("NVIDIA RTX A1000",whisperLoadResult.DeviceName);
			Assert.AreEqual("",whisperLoadResult.FallbackReason);
			Assert.AreEqual("small",whisperLoadResult.ModelType);
		}

		[TestMethod]
		public void LoadLog_ModelNotOnTheAskedDevice_IsTheCpu_WithTheReason() {
			WhisperLoadResult whisperLoadResult=NewLog(_arrayLinesGpu).GetResult(SpeechDevice.GpuThenCpu,1,RuntimeLibrary.Vulkan);
			Assert.AreEqual(SpeechBackend.Cpu,whisperLoadResult.Backend);
			StringAssert.Contains(whisperLoadResult.FallbackReason,"not on Vulkan device 1");
			WhisperLoadResult whisperLoadResultNone=NewLog(new[] { "whisper_model_load:      CPU total size =   487.01 MB" })
				.GetResult(SpeechDevice.GpuThenCpu,0,RuntimeLibrary.Vulkan);
			Assert.AreEqual(SpeechBackend.Cpu,whisperLoadResultNone.Backend);
			StringAssert.Contains(whisperLoadResultNone.FallbackReason,"no Vulkan GPU was found");
		}

		[TestMethod]
		public void LoadLog_CpuRuntime_IsTheCpu_WithTheReasonOnlyWhenTheGpuWasAsked() {
			WhisperLoadResult whisperLoadResult=NewLog(_arrayLinesGpu).GetResult(SpeechDevice.GpuThenCpu,0,RuntimeLibrary.Cpu);
			Assert.AreEqual(SpeechBackend.Cpu,whisperLoadResult.Backend);
			StringAssert.Contains(whisperLoadResult.FallbackReason,"the Cpu runtime is loaded");
			WhisperLoadResult whisperLoadResultCpu=NewLog(_arrayLinesGpu).GetResult(SpeechDevice.Cpu,0,RuntimeLibrary.Vulkan);
			Assert.AreEqual(SpeechBackend.Cpu,whisperLoadResultCpu.Backend);
			Assert.AreEqual("",whisperLoadResultCpu.FallbackReason);
		}

		[TestMethod]
		public void LoadLog_BoundsWhatItKeeps() {
			WhisperLoadLog whisperLoadLog=new WhisperLoadLog();
			whisperLoadLog.Add(WhisperLogLevel.Info,new string('x',5000));
			for(int i=0;i<3000;i++) {
				whisperLoadLog.Add(WhisperLogLevel.Debug,"line "+i);
			}
			whisperLoadLog.Add(WhisperLogLevel.Info,null);
			List<string> listLines=whisperLoadLog.GetLines();
			Assert.AreEqual(2000,listLines.Count);
			Assert.AreEqual(400,listLines[0].Length);
		}
	}
}
