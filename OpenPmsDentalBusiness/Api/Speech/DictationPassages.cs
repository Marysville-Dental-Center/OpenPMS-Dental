// SCRIBE-API (docs/port-notes/SCRIBE-API.md): the passages of a dictation, what was said in one go and when, by which it is played from a place in its text
// (SpeechJob.Segments; Feature Segments), without a window. The API's list is untrusted: every passage's words must be in the transcript, each after the
// one before, and the times in order, else none is used; one that begins after the recording ends is left out. Where a passage ends in the recording is not
// used. A place is one of the text as transcribed, or of the text as the user corrected it: Edit follows the typing, and a passage of which fewer than half
// of the words are left is no place any more. No window; no word of it is logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	public sealed class DictationPassages {
		public const int MaxPassages=20000;
		///<summary>The longest recording the API takes, for a job that does not say its length.</summary>
		private const int _maxSeconds=5400;
		private readonly DictationDraftText _textTranscribed;
		private readonly DictationDraftText _textCorrected;
		///<summary>When each begins, in order; the spans of both texts are in the same order.</summary>
		private readonly List<TimeSpan> _listStarts;

		private DictationPassages(string textShown,List<(int start,int length)> listPlaces,List<TimeSpan> listStarts) {
			_textTranscribed=MakeText(textShown,listPlaces);
			_textCorrected=MakeText(textShown,listPlaces);
			_listStarts=listStarts;
		}

		private static DictationDraftText MakeText(string textShown,List<(int start,int length)> listPlaces) {
			return new DictationDraftText(textShown,listPlaces.Select(x => new DictationDraftSpan(x.start,x.length,textShown.Substring(x.start,x.length),
				Array.Empty<DictationQuote>(),DictationMark.None)).ToList(),Array.Empty<string>(),isUntilConfirmed:true);
		}

		///<summary>Of a Ready job read whole; null for one without passages, or with a list that cannot be right (logged, without its words).</summary>
		public static DictationPassages? Read(SpeechJob speechJob,Action<string>? actionLog=null) {
			string transcript=speechJob.Transcript??"";
			if(speechJob.Segments==null || speechJob.Segments.Count==0 || transcript=="") {
				return null;
			}
			List<(int start,int length)> listPlaces=new List<(int start,int length)>();
			List<TimeSpan> listStarts=new List<TimeSpan>();
			DictationDraftReader.Reading reading=new DictationDraftReader.Reading(transcript);
			string problem=speechJob.Segments.Count>MaxPassages ? "too many" : "";
			decimal secondsBefore=0;
			int from=0;
			foreach(SpeechJobSegmentsItem? segment in problem=="" ? speechJob.Segments : new List<SpeechJobSegmentsItem>()) {
				if(segment==null || segment.Start<secondsBefore) {
					problem="their times are not in order";
					break;
				}
				secondsBefore=segment.Start;
				string words=(segment.Text??"").Trim();
				int index=transcript.IndexOf(words,from,StringComparison.Ordinal);
				if(index<0) {
					problem="one is not in the text after the one before";
					break;
				}
				from=index+words.Length;
				DictationQuote? place=words=="" ? null : reading.GetPlaceShown(index,words.Length);
				if(place!=null && segment.Start<(speechJob.AudioSeconds??_maxSeconds) && segment.Start<_maxSeconds) {
					listPlaces.Add((place.Start,place.Length));
					listStarts.Add(TimeSpan.FromTicks((long)(segment.Start*TimeSpan.TicksPerSecond)));
				}
			}
			if(problem!="") {
				(actionLog??ApiLog.Write)("Dictation (speech job "+speechJob.JobNum.ToString(CultureInfo.InvariantCulture)+"): its passages are not used: "+problem);
				return null;
			}
			return listPlaces.Count==0 ? null : new DictationPassages(reading.TextShown,listPlaces,listStarts);
		}

		public int Count {
			get {
				return _listStarts.Count;
			}
		}

		///<summary>The user corrected the dictated text: the whole of it as it is now.</summary>
		public void Edit(string textCorrected) {
			_textCorrected.Edit(textCorrected);
		}

		///<summary>When the passage at this place of the text begins; null where there is none: between two, or in words that were not dictated so.</summary>
		public TimeSpan? FindStart(int index,bool isCorrected) {
			DictationDraftText text=isCorrected ? _textCorrected : _textTranscribed;
			DictationDraftSpan? span=text.FindAt(index);
			return span==null || span.IsRewritten ? (TimeSpan?)null : _listStarts[IndexOf(text,span)];
		}

		///<summary>The place of the passage heard at this time of the recording; length 0 for none.</summary>
		public (int start,int length) GetPlace(TimeSpan time,bool isCorrected) {
			int index=_listStarts.FindLastIndex(x => x<=time);
			DictationDraftSpan? span=index<0 ? null : (isCorrected ? _textCorrected : _textTranscribed).Spans[index];
			return span==null || span.IsRewritten ? (0,0) : (span.Start,span.Length);
		}

		private static int IndexOf(DictationDraftText text,DictationDraftSpan span) {
			for(int i=0;i<text.Spans.Count;i++) {
				if(ReferenceEquals(text.Spans[i],span)) {
					return i;
				}
			}
			throw new ArgumentException("Not a passage of this text.",nameof(span));
		}
	}
}
