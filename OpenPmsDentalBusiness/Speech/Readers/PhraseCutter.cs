// Cuts live speech into phrases (SCRIBE-5 and SCRIBE-2; docs/specs/scribe-structured-entry.md, section 1). It takes 16 kHz 16-bit mono samples as the recorder
// gives them, in blocks of any size, and answers the phrases that ended. What is quiet is measured against the room, whose suction and handpieces are never
// silent: the floor is the quietest moment of the last seconds, and speech is what stands above it. When it is not known whether something is speech it is
// taken for speech: a phrase sent for nothing is heard as nothing, but one never sent would be a loss no one is told of.
// The same samples give the same phrases whatever blocks they come in. Not thread safe. Nothing here is written anywhere.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>The figures of the cutter: the design's, to be tuned with real voices. Kept for each computer, whose microphone and room they belong to.</summary>
	public sealed class PhraseCutterOptions {
		///<summary>Quiet this long ends a phrase.</summary>
		public TimeSpan Quiet { get; set; }=TimeSpan.FromMilliseconds(500);
		///<summary>A phrase is cut at the latest when it is this long. The API takes at most 131,072 bytes with the WAV header.</summary>
		public TimeSpan MaxPhrase { get; set; }=TimeSpan.FromSeconds(4);
		///<summary>A phrase cut for its length is cut at the quietest moment of this much of its end.</summary>
		public TimeSpan CutSearch { get; set; }=TimeSpan.FromSeconds(1);
		///<summary>Kept before the first sound of a phrase and after its last.</summary>
		public TimeSpan Kept { get; set; }=TimeSpan.FromMilliseconds(200);
		///<summary>Speech is this much louder than the floor, in decibels.</summary>
		public double Margin { get; set; }=10;
		///<summary>The floor is the quietest moment of this long: how soon the cutter gets used to suction that was turned on.</summary>
		public TimeSpan FloorWindow { get; set; }=TimeSpan.FromSeconds(3);
		///<summary>What the floor is at most until a whole FloorWindow has been heard, in dB below full scale. The floor of the last use of this microphone
		///(PhraseCutter.Floor) spares a false first phrase in a loud room.</summary>
		public double FloorAtStart { get; set; }=-60;
		///<summary>Nothing below this is speech, however quiet the room or good the microphone's own noise gate.</summary>
		public double Minimum { get; set; }=-65;
		///<summary>Less sound than this in a phrase is a click, and no phrase. No digit is as short.</summary>
		public TimeSpan MinSound { get; set; }=TimeSpan.FromMilliseconds(60);
	}

	///<summary>One phrase of speech. The samples are the patient's: keep them in memory only.</summary>
	public sealed class SpokenPhrase {
		///<summary>Of the first sample, counted from the start of the recording.</summary>
		public long First { get; }
		///<summary>Where its first sound is, after what is kept before it.</summary>
		public long SpeechStart { get; }
		public short[] Samples { get; }

		///<summary>Of the sample after the last.</summary>
		public long End {
			get {
				return First+Samples.Length;
			}
		}

		public TimeSpan Duration {
			get {
				return PhraseCutter.GetTime(Samples.Length);
			}
		}

		public SpokenPhrase(long first,long speechStart,short[] samples) {
			First=first;
			SpeechStart=speechStart;
			Samples=samples??throw new ArgumentNullException(nameof(samples));
		}

		///<summary>This phrase and a later one as one. The quiet left out between them stays out.</summary>
		public SpokenPhrase Join(SpokenPhrase spokenPhrase) {
			if(spokenPhrase==null) {
				throw new ArgumentNullException(nameof(spokenPhrase));
			}
			if(spokenPhrase.First<End) {
				throw new ArgumentException("The phrases are not in order.",nameof(spokenPhrase));
			}
			short[] arraySamples=new short[Samples.Length+spokenPhrase.Samples.Length];
			Samples.CopyTo(arraySamples,0);
			spokenPhrase.Samples.CopyTo(arraySamples,Samples.Length);
			return new SpokenPhrase(First,SpeechStart,arraySamples);
		}
	}

	public sealed class PhraseCutter {
		public const int SAMPLE_RATE=16000;
		///<summary>What the API takes for one phrase, less a WAV header.</summary>
		public const int MAX_SAMPLES=(131072-44)/2;
		///<summary>20 ms: the step in which loudness is measured.</summary>
		private const int FRAME=320;
		///<summary>Full scale of a sine is about -3 dB; digital silence is given this.</summary>
		private const double SILENCE=-100;
		private readonly int _framesQuiet;
		private readonly int _framesFloor;
		private readonly int _framesMinSound;
		private readonly int _samplesMax;
		private readonly int _samplesCutSearch;
		private readonly int _samplesKept;
		private readonly double _margin;
		private readonly double _floorAtStart;
		private readonly double _minimum;
		///<summary>The samples from _bufferFirst on: those of the phrase going on, or what may be kept before the next.</summary>
		private readonly List<short> _listBuffer=new List<short>();
		private long _bufferFirst;
		///<summary>The frames of the last FloorWindow, for the floor.</summary>
		private readonly Queue<double> _queueLevels=new Queue<double>();
		private long _countFrames;
		private bool _isPhrase;
		private long _phraseFirst;
		private long _speechStart;
		private long _phraseEndBefore;
		///<summary>The phrase going on is the rest of one that was cut for its length, so even a little sound in it is speech.</summary>
		private bool _isRest;
		private bool _isFinished;
		private readonly List<Frame> _listFrames=new List<Frame>();

		public PhraseCutter(PhraseCutterOptions? options=null) {
			options=options??new PhraseCutterOptions();
			_framesQuiet=GetFrames(options.Quiet);
			_framesFloor=GetFrames(options.FloorWindow);
			_framesMinSound=GetFrames(options.MinSound);
			_samplesMax=GetSamples(options.MaxPhrase);
			_samplesCutSearch=GetSamples(options.CutSearch);
			_samplesKept=GetSamples(options.Kept);
			_margin=options.Margin;
			_floorAtStart=options.FloorAtStart;
			_minimum=options.Minimum;
			if(_framesQuiet<1 || _framesMinSound<1 || _framesFloor<1 || _samplesKept<0 || _samplesCutSearch<FRAME*2 || _samplesMax>MAX_SAMPLES
				|| _samplesMax<_samplesCutSearch+_samplesKept+FRAME*2 || !(_margin>0))
			{
				throw new ArgumentException("The figures of the phrase cutter do not fit together.",nameof(options));
			}
		}

		///<summary>How many samples have been given.</summary>
		public long SamplesTaken {
			get {
				return _bufferFirst+_listBuffer.Count;
			}
		}

		///<summary>The room's floor now, in dB below full scale.</summary>
		public double Floor {
			get {
				double floor=_queueLevels.Count<_framesFloor ? _floorAtStart : double.MaxValue;
				foreach(double level in _queueLevels) {
					floor=Math.Min(floor,level);
				}
				return floor;
			}
		}

		///<summary>True while someone speaks, or did less than Quiet ago.</summary>
		public bool IsInPhrase {
			get {
				return _isPhrase;
			}
		}

		public static TimeSpan GetTime(long samples) {
			return TimeSpan.FromTicks(samples*TimeSpan.TicksPerSecond/SAMPLE_RATE);
		}

		private static int GetSamples(TimeSpan timeSpan) {
			return (int)Math.Round(Math.Min(timeSpan.TotalSeconds,3600)*SAMPLE_RATE);
		}

		private static int GetFrames(TimeSpan timeSpan) {
			return (int)Math.Round(GetSamples(timeSpan)/(double)FRAME);
		}

		///<summary>Takes the next samples and gives the phrases that ended with them, usually none.</summary>
		public List<SpokenPhrase> Add(ReadOnlySpan<short> samples) {
			if(_isFinished) {
				throw new InvalidOperationException("The recording has ended.");
			}
			List<SpokenPhrase> listSpokenPhrases=new List<SpokenPhrase>();
			for(int i=0;i<samples.Length;i++) {
				_listBuffer.Add(samples[i]);
				if(SamplesTaken==(_countFrames+1)*FRAME) {
					AddFrame(listSpokenPhrases);
				}
			}
			return listSpokenPhrases;
		}

		///<summary>The recording has ended: the phrase going on, or null. The next recording gets a cutter of its own.</summary>
		public SpokenPhrase? Finish() {
			_isFinished=true;
			if(!_isPhrase || !IsEnoughSound()) {
				_isPhrase=false;
				return null;
			}
			_isPhrase=false;
			return Take(Math.Min(GetSoundEnd()+_samplesKept,SamplesTaken));
		}

		private void AddFrame(List<SpokenPhrase> listSpokenPhrases) {
			long frameFirst=_countFrames*FRAME;
			long frameEnd=frameFirst+FRAME;
			_countFrames++;
			double level=GetLevel(_listBuffer.Count-FRAME);
			_queueLevels.Enqueue(level);
			if(_queueLevels.Count>_framesFloor) {
				_queueLevels.Dequeue();
			}
			bool isLoud=level>Math.Max(Floor+_margin,_minimum);
			if(!_isPhrase) {
				if(!isLoud) {
					DropBefore(frameEnd-_samplesKept);
					return;
				}
				StartPhrase(Math.Max(Math.Max(frameFirst-_samplesKept,_phraseEndBefore),0),frameFirst,isRest:false);
			}
			_listFrames.Add(new Frame(frameFirst,level,isLoud));
			int countQuiet=0;
			while(countQuiet<_listFrames.Count && !_listFrames[_listFrames.Count-1-countQuiet].IsLoud) {
				countQuiet++;
			}
			if(countQuiet>=_framesQuiet) {
				if(IsEnoughSound()) {
					listSpokenPhrases.Add(Take(Math.Min(GetSoundEnd()+_samplesKept,frameEnd)));
				}
				EndPhrase(frameEnd);
				return;
			}
			if(frameEnd+FRAME-_phraseFirst>_samplesMax) {
				Cut(frameEnd,listSpokenPhrases);
			}
		}

		///<summary>The phrase is as long as one may be: it ends at the quietest moment of its end, and the next begins with the sample after it.</summary>
		private void Cut(long frameEnd,List<SpokenPhrase> listSpokenPhrases) {
			int idxQuietest=-1;
			double levelQuietest=double.MaxValue;
			for(int i=1;i<_listFrames.Count-1;i++) {
				if(_listFrames[i].First<frameEnd-_samplesCutSearch) {
					continue;
				}
				//Over three frames, so that the moment is a pause and not the zero crossing of a vowel.
				double level=_listFrames[i-1].Level+_listFrames[i].Level+_listFrames[i+1].Level;
				if(level<levelQuietest) {
					levelQuietest=level;
					idxQuietest=i;
				}
			}
			long cut=_listFrames[idxQuietest].First+FRAME/2;
			listSpokenPhrases.Add(Take(cut));
			List<Frame> listFramesAfter=_listFrames.GetRange(idxQuietest+1,_listFrames.Count-idxQuietest-1);
			_listFrames.Clear();
			_listFrames.AddRange(listFramesAfter);
			if(!_listFrames.Exists(x => x.IsLoud)) {
				EndPhrase(frameEnd);
				return;
			}
			StartPhrase(cut,cut,isRest:true);
		}

		private void StartPhrase(long first,long speechStart,bool isRest) {
			_isPhrase=true;
			_isRest=isRest;
			_phraseFirst=first;
			_speechStart=speechStart;
		}

		private void EndPhrase(long frameEnd) {
			_isPhrase=false;
			_listFrames.Clear();
			DropBefore(frameEnd-_samplesKept);
		}

		private bool IsEnoughSound() {
			int count=_listFrames.FindAll(x => x.IsLoud).Count;
			return count>=_framesMinSound || (_isRest && count>0);
		}

		///<summary>The sample after the last frame with sound.</summary>
		private long GetSoundEnd() {
			return _listFrames.FindLast(x => x.IsLoud).First+FRAME;
		}

		///<summary>The phrase from its first sample to the one before end. What comes next starts there at the earliest.</summary>
		private SpokenPhrase Take(long end) {
			short[] arraySamples=_listBuffer.GetRange((int)(_phraseFirst-_bufferFirst),(int)(end-_phraseFirst)).ToArray();
			SpokenPhrase spokenPhrase=new SpokenPhrase(_phraseFirst,_speechStart,arraySamples);
			_phraseEndBefore=end;
			DropBefore(end);
			return spokenPhrase;
		}

		private void DropBefore(long sample) {
			long count=Math.Max(sample,_phraseEndBefore)-_bufferFirst;
			if(count<=0) {
				return;
			}
			_listBuffer.RemoveRange(0,(int)count);
			_bufferFirst+=count;
		}

		///<summary>The loudness of a frame, in dB below full scale. A microphone's constant offset is no sound.</summary>
		private double GetLevel(int idxBuffer) {
			double sum=0;
			double sumOfSquares=0;
			for(int i=idxBuffer;i<idxBuffer+FRAME;i++) {
				sum+=_listBuffer[i];
				sumOfSquares+=(double)_listBuffer[i]*_listBuffer[i];
			}
			double mean=sum/FRAME;
			double power=sumOfSquares/FRAME-mean*mean;
			if(power<=0) {
				return SILENCE;
			}
			return Math.Max(SILENCE,10*Math.Log10(power/(32768.0*32768.0)));
		}

		private readonly struct Frame {
			public long First { get; }
			public double Level { get; }
			public bool IsLoud { get; }

			public Frame(long first,double level,bool isLoud) {
				First=first;
				Level=level;
				IsLoud=isLoud;
			}
		}
	}
}
