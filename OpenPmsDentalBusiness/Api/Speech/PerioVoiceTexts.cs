// SCRIBE-5b (docs/specs/scribe-structured-entry.md, sections 1 and 3): what staff read and hear while they chart by voice, and the words a phrase is
// transcribed with (PerioPrompt). No window, database or API. What was said is patient data: it is shown, never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class PerioVoiceTexts {
		public const string Start="Start Voice Charting";
		public const string Stop="Stop Voice Charting";
		public const string UseThisComputer="Use This Computer's Speech Recognition";
		public const string OffState="Off";
		public const string Starting="Starting the microphone";
		public const string Listening="Listening";
		public const string Paused="Paused: not listening";
		public const string PausedByVoice="Say \"start listening\", or press Resume.";
		public const string Speaking="Speaking: not listening";
		public const string Finishing="Reading the last words";
		public const string Covered="Not entered: a window was open over the chart.";
		public const string OtherExam="Not entered: said before the exam was changed.";
		public const string NoSound="No sound from the microphone. Check Setup > Dictation.";
		public const string ButtonDropped="The button was not done: the position was changed first.";
		public const string NoFeedback="Entries are not said aloud here. Say \"repeat\" to hear the last ones.";
		public const string NothingToRepeat="Nothing to repeat.";
		public const string SayToothAndSide="Say the tooth and side";
		public const string SaySide="Say facial or lingual";
		public const string SayTooth="Say the tooth";
		public const string OrClick="Nothing is entered until then. You can also click a cell.";
		#region The worn Perio button with no exam of today
		public const string ExamAdded="Today's exam was added.";
		public const string ExamAlreadyThere="Today's exam was already there, so none was added.";
		public const string ExamNotAdded="Today's exam could not be added.";
		#endregion The worn Perio button with no exam of today
		#region Why it does not start, or ended
		public const string NoExam="Add an exam first. Then start voice charting.";
		public const string ReadOnlyExam="You cannot change this exam, so nothing can be charted in it.";
		public const string ExamGone="No exam is selected any more, so voice charting stopped.";
		public const string ExamNowReadOnly="You cannot change the exam selected now, so voice charting stopped.";
		public const string Offline="The transcription computer is off.";
		public const string Busy="The transcription computer is busy with another program.";
		public const string Loading="The transcription computer is getting ready. Try again in a minute.";
		public const string MicrophoneFailed="The microphone could not be used.";
		public const string NotCaught="Voice charting stopped: three phrases in a row were not caught.";
		public const string Disconnected="The microphone was disconnected, so voice charting stopped.";
		public const string Disagree="Voice charting stopped: the chart does not show what was heard. Check the marked places.";
		public const string Failed="Voice charting stopped: Open PMS could not enter what was heard. Check the last readings.";
		public const string LastWordsLost="The last words were not entered.";
		#endregion Why it does not start, or ended
		private static readonly string[] _arrayNumbers={ "zero","one","two","three","four","five","six","seven","eight","nine","ten","eleven","twelve","thirteen",
			"fourteen","fifteen","sixteen","seventeen","eighteen","nineteen" };

		///<summary>Why it paused itself, after so many minutes (DictationComputerSettings.PerioPauseMinutes).</summary>
		public static string GetPausedIdle(TimeSpan timeSpanIdle) {
			int minutes=(int)Math.Round(timeSpanIdle.TotalMinutes);
			return "Paused: nothing was charted for "+minutes.ToString(CultureInfo.InvariantCulture)+(minutes==1 ? " minute." : " minutes.");
		}

		///<summary>Why nothing can be charted by voice while the transcription computer is as it says; "" when it can, or its state is not known.</summary>
		public static string GetTranscriberProblem(SpeechTranscriber? speechTranscriber) {
			switch(speechTranscriber?.State) {
				case "Offline":
					return Offline;
				case "PausedForOtherProgram":
					return Busy;
				case "Loading":
					return Loading;
				default:
					return "";
			}
		}

		///<summary>Whether this reason is the transcription computer's, or the way to it: this computer's own speech recognition still works then.</summary>
		public static bool IsTranscriberProblem(string text) {
			return new[] { Offline,Busy,Loading,NotCaught,SpeechEntry.TextNotAnswering,SpeechEntry.TextNotServed }
				.Any(x => text.StartsWith(x,StringComparison.Ordinal));
		}

		public static string GetTooth(int tooth,ToothNumberingNomenclature numbering) {
			return Tooth.Display(tooth.ToString(CultureInfo.InvariantCulture),numbering);
		}

		public static string GetSide(PerioSite perioSite) {
			return perioSite.IsFacial ? "facial" : "lingual";
		}

		///<summary>The row in force. gingMarginTerm: the chart's own name for its gingival margin rows.</summary>
		public static string GetRow(PerioSequenceType row,string gingMarginTerm) {
			switch(row) {
				case PerioSequenceType.GingMargin:
					return gingMarginTerm=="Recession" ? "Recession" : "Gingival margin";
				case PerioSequenceType.Furcation:
					return "Furcation";
				case PerioSequenceType.Mobility:
					return "Mobility";
				case PerioSequenceType.MGJ:
					return "MGJ";
				default:
					return "Probing";
			}
		}

		///<summary>"mesial", "middle" or "distal"; "" for mobility, which is the tooth's.</summary>
		public static string GetPlace(PerioSite perioSite) {
			if(perioSite.Row==PerioSequenceType.Mobility) {
				return "";
			}
			switch(perioSite.Surf) {
				case PerioSurf.MB:
				case PerioSurf.ML:
					return "mesial";
				case PerioSurf.DB:
				case PerioSurf.DL:
					return "distal";
				default:
					return "middle";
			}
		}

		///<summary>The sites by tooth and side: "14 facial", "14 facial and 15 facial".</summary>
		public static string GetSides(IEnumerable<PerioSite> listPerioSites,ToothNumberingNomenclature numbering) {
			List<string> listSides=listPerioSites.Select(x => GetTooth(x.Tooth,numbering)+" "+GetSide(x)).Distinct().ToList();
			return listSides.Count<2 ? string.Concat(listSides) : string.Join(", ",listSides.Take(listSides.Count-1))+" and "+listSides[listSides.Count-1];
		}

		///<summary>"Skipped teeth: 1, 16, 17 and 32. Is that right?"</summary>
		public static string GetSkippedQuestion(IReadOnlyList<int> listTeeth,ToothNumberingNomenclature numbering) {
			if(listTeeth.Count==0) {
				return "No teeth are marked skipped. Is that right?";
			}
			List<string> listNames=listTeeth.Select(x => GetTooth(x,numbering)).ToList();
			string names=listNames.Count==1 ? listNames[0] : string.Join(", ",listNames.Take(listNames.Count-1))+" and "+listNames[listNames.Count-1];
			return "Skipped teeth: "+names+". Is that right?";
		}

		///<summary>Why nothing of a phrase was entered; "" for what needs no word.</summary>
		public static string GetNotRead(PerioReading perioReading) {
			string heard="Heard "+string.Join(" ",perioReading.NumbersHeard.Select(GetNumber));
			switch(perioReading.Reason) {
				case PerioNotReadReason.None:
				case PerioNotReadReason.Paused:
					return "";
				case PerioNotReadReason.Lost:
					return "Did not catch that.";
				case PerioNotReadReason.Ambiguous:
					return "Not entered: it can mean two things.";
				case PerioNotReadReason.CountOfReadings:
					return perioReading.NumbersHeard.Count==0 ? "Not entered: a side has three readings." : heard+": say one side at a time.";
				case PerioNotReadReason.PastEndOfSide:
					return heard+": only "+(perioReading.SitesLeft==1 ? "one place is" : "two places are")+" left on this side.";
				case PerioNotReadReason.ValueOutOfRange:
					return perioReading.NumbersHeard.Count==0 ? "Not entered: too high for this row." : heard+": too high for this row.";
				case PerioNotReadReason.ToothNotKnown:
					return "Not entered: the tooth is not known.";
				case PerioNotReadReason.SideNotKnown:
					return "Not entered: the side is not known.";
				case PerioNotReadReason.WhichTooth:
					return "Not entered: which tooth?";
				case PerioNotReadReason.WhichSite:
					return "Not entered: say mesial, distal or the side with it.";
				case PerioNotReadReason.ToothSkipped:
					return "Not entered: that tooth is marked skipped.";
				case PerioNotReadReason.ToothHasReadings:
					return "Not skipped: that tooth has readings.";
				case PerioNotReadReason.EndOfPath:
					return "Not entered: the chart ends here.";
				case PerioNotReadReason.NoSuchRow:
					return "Not entered: that side has no such row.";
				case PerioNotReadReason.SaidTwice:
					return "Not entered: one place was said twice.";
				case PerioNotReadReason.WhichRow:
					return "Not entered: say the row with the readings, such as \"probing\".";
				case PerioNotReadReason.NoPosition:
					return "Not entered: no cell is selected.";
				case PerioNotReadReason.PositionChanged:
					return "Not entered: the chart moved meanwhile.";
				case PerioNotReadReason.SpokenBeforeMove:
					return "Not entered: said before the position was changed.";
				case PerioNotReadReason.NothingToUndo:
					return "Nothing to undo.";
				case PerioNotReadReason.ChangedSince:
					return "Not undone: it was changed by hand since.";
				default:
					return "Not understood.";
			}
		}

		///<summary>What must be said before anything is entered again, in large; "" while the position is known.</summary>
		public static string GetWanted(PerioTrust perioTrust) {
			switch(perioTrust) {
				case PerioTrust.None:
					return SayToothAndSide;
				case PerioTrust.SideUnknown:
					return SaySide;
				case PerioTrust.ToothDoubted:
					return SayTooth;
				default:
					return "";
			}
		}

		///<summary>A reading as the chart shows it: 101 to 109 are above the CEJ, "+1" to "+9".</summary>
		public static string GetNumber(int value) {
			return value>100 ? "+"+(value-100).ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>What "repeat" says aloud: the numbers as words, since a speech engine reads some figures oddly. "" when there is nothing to repeat.</summary>
		public static string GetSpoken(IReadOnlyList<PerioReadingAt> listPerioReadingsAt) {
			return string.Join(", ",listPerioReadingsAt.Select(x => (x.Value>100 ? "plus " : "")+GetNumberWord(x.Value>100 ? x.Value-100 : x.Value)));
		}

		private static string GetNumberWord(int value) {
			return value>=0 && value<_arrayNumbers.Length ? _arrayNumbers[value] : value.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>What was heard, fit to show: one line, no control characters, not longer than a phrase of a few seconds can be.</summary>
		public static string GetHeard(string words) {
			return ApiTransport.CleanText(words,120);
		}
	}

	///<summary>The words a live phrase of the Perio Chart is transcribed with, so that numbers come as figures and the chart's words are spelled as the reader knows
	///them. Nothing of the patient's. A recognizer given noise may answer with its prompt, so the prompt holds nothing that reads as an entry, and a text that is
	///a piece of it is no text (IsEcho).</summary>
	public static class PerioPrompt {
		private const string Words="Periodontal charting. Tooth, facial, buccal, lingual, palatal, distal, mesial. Calculus, bleeding, plaque, suppuration. Mobility, "
			+"furcation, MGJ, recession, gingival margin, probing. Next tooth, skip, missing, undo, repeat, back, stop. Numbers 0 1 2 3 4 5 6 7 8 9 10 11 12 13 14 15.";
		///<summary>So many words in the prompt's own order are the prompt's, not the operator's.</summary>
		private const int CountEcho=4;

		public static string Get(ToothNumberingNomenclature numbering) {
			switch(numbering) {
				case ToothNumberingNomenclature.FDI:
					return Words+" Teeth 11 to 48.";
				case ToothNumberingNomenclature.Haderup:
					return Words+" Teeth 8+ to +8, 8- to -8.";
				case ToothNumberingNomenclature.Palmer:
					return Words+" Teeth UR8 to UL8, LR8 to LL8.";
				default:
					return Words+" Teeth 1 to 32.";
			}
		}

		///<summary>Whether the whole text is a piece of the prompt, of four words or more.</summary>
		public static bool IsEcho(string text,string prompt) {
			List<string> listWords=GetWords(text);
			if(listWords.Count<CountEcho) {
				return false;
			}
			List<string> listPrompt=GetWords(prompt);
			for(int i=0;i+listWords.Count<=listPrompt.Count;i++) {
				if(listPrompt.Skip(i).Take(listWords.Count).SequenceEqual(listWords,StringComparer.Ordinal)) {
					return true;
				}
			}
			return false;
		}

		private static List<string> GetWords(string text) {
			string words=new string(text.ToLowerInvariant().Select(x => char.IsLetterOrDigit(x) ? x : ' ').ToArray());
			return words.Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries).ToList();
		}
	}
}
