// The program's own interface over a speech-to-text engine, so the screens and tests do not depend on Whisper.net. Package SCRIBE-0
// (docs/specs/scribing.md, section 8.1).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OpenPmsDentalBusiness.Speech {
	//OpenPmsDentalBusiness has a Task class (the task list); here Task is the TPL's.
	using Task=System.Threading.Tasks.Task;

	///<summary>Loads models. Loading reads the whole model file and may take seconds; it runs off the calling thread.</summary>
	public interface ISpeechEngineFactory {
		///<summary>Loads the model file at modelPath (whisper.cpp's ggml format) on the device the preference asks for, falling back to the CPU for
		///GpuThenCpu when no GPU can be used. gpuDevice is whisper.cpp's Vulkan device number (0, the first, by default; the order is the Vulkan
		///driver's). A refused input or a model that does not load fails the task with SpeechEngineException.</summary>
		Task<ISpeechEngine> LoadAsync(string modelPath,SpeechDevice speechDevice,int gpuDevice=0,CancellationToken cancellationToken=default);
	}

	///<summary>A loaded model. Dispose frees it; a transcription still running is cancelled first.</summary>
	public interface ISpeechEngine:IDisposable {
		///<summary>Where the model runs.</summary>
		SpeechBackend Backend { get; }
		///<summary>The GPU's name as whisper.cpp reports it, or "" on the CPU.</summary>
		string DeviceName { get; }
		///<summary>Why the model runs on the CPU although the GPU was asked for, or "".</summary>
		string FallbackReason { get; }
		///<summary>The model's type as whisper.cpp reports it ("small", "large v3", ...), or "".</summary>
		string ModelType { get; }

		///<summary>Transcribes samples, 16 kHz mono in [-1, 1] (SpeechAudio converts 16-bit PCM), yielding each segment as soon as the engine has it.
		///The work runs on a thread-pool thread; the caller awaits and is never blocked. Cancelling ends the sequence with
		///OperationCanceledException; a refused input or an engine failure with SpeechEngineException.</summary>
		IAsyncEnumerable<SpeechSegment> TranscribeAsync(ReadOnlyMemory<float> samples,SpeechOptions speechOptions,CancellationToken cancellationToken=default);
	}
}
