// A fake speech engine for tests (SCRIBE-0): scripted segments, each after a delay that blocks its thread as whisper.cpp does, an error at a chosen
// segment, and a record of what it saw. SCRIBE-1's window tests use it too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using OpenPmsDentalBusiness.Speech;

namespace SpeechTests {
	public class FakeSpeechEngine:ISpeechEngine {
		private readonly List<string> _listTexts;
		private readonly TimeSpan _delay;
		private readonly int _indexError;
		private int _threadIdProducer;

		public SpeechBackend Backend { get; set; }=SpeechBackend.Cpu;
		public string DeviceName { get; set; }="";
		public string FallbackReason { get; set; }="";
		public string ModelType { get; set; }="fake";
		public bool IsDisposed { get; private set; }
		public bool WasCancelled { get; private set; }
		public int SegmentsProduced { get; private set; }
		public SpeechOptions? OptionsLast { get; private set; }

		///<summary>The managed thread the last transcription ran on.</summary>
		public int ThreadIdProducer {
			get { return _threadIdProducer; }
		}

		///<summary>texts: the segments, in order; delay: how long each blocks its thread before it is handed over; indexError: the segment before which
		///the engine fails (-1: never).</summary>
		public FakeSpeechEngine(IEnumerable<string> texts,TimeSpan delay,int indexError=-1) {
			_listTexts=new List<string>(texts);
			_delay=delay;
			_indexError=indexError;
		}

		public IAsyncEnumerable<SpeechSegment> TranscribeAsync(ReadOnlyMemory<float> samples,SpeechOptions speechOptions,CancellationToken cancellationToken=default) {
			OptionsLast=speechOptions;
			return SpeechPump.RunAsync((actionSegment,cancellationTokenProduce) => {
				_threadIdProducer=Environment.CurrentManagedThreadId;
				for(int i=0;i<_listTexts.Count;i++) {
					//Blocks, as whisper_full does, and stops at its next check when cancelled.
					if(cancellationTokenProduce.WaitHandle.WaitOne(_delay)) {
						WasCancelled=true;
						cancellationTokenProduce.ThrowIfCancellationRequested();
					}
					if(i==_indexError) {
						throw new SpeechEngineException("The fake engine failed at segment "+i+".");
					}
					actionSegment(new SpeechSegment(_listTexts[i],TimeSpan.FromSeconds(i),TimeSpan.FromSeconds(i+1),0.9f));
					SegmentsProduced++;
				}
				return Task.CompletedTask;
			},cancellationToken);
		}

		public void Dispose() {
			IsDisposed=true;
		}
	}

	public class FakeSpeechEngineFactory:ISpeechEngineFactory {
		private readonly Func<string,SpeechDevice,ISpeechEngine> _funcCreate;

		public FakeSpeechEngineFactory(Func<string,SpeechDevice,ISpeechEngine> funcCreate) {
			_funcCreate=funcCreate;
		}

		public Task<ISpeechEngine> LoadAsync(string modelPath,SpeechDevice speechDevice,int gpuDevice=0,CancellationToken cancellationToken=default) {
			return Task.Run(() => _funcCreate(modelPath,speechDevice),cancellationToken);
		}
	}
}
