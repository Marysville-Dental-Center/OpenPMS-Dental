// SCRIBE-4b (docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-4b.md): endodontic measurements among what is said at an exam or of a treatment. EndoReader
// reads a phrase that is nothing but measurements; this file finds those phrases and refuses the ones an exam can hold too: "fourteen distal, fifteen" is two places of an exam,
// and would read as a working length of 15 mm. What is found is a line for the visit's note, never a procedure.
// What is said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>Measurements found in a text.</summary>
	public sealed class EndoFound {
		///<summary>The words, and their place in the text.</summary>
		public string Words { get; internal set; }="";
		public int Start { get; internal set; }
		public int Length { get; internal set; }
		///<summary>As the database has it, "" when it was not said.</summary>
		public string ToothNum { get; internal set; }="";
		///<summary>For the note, "" while the tooth is not known.</summary>
		public string Line { get; internal set; }="";

		public override string ToString() {
			return nameof(EndoFound);
		}
	}

	public static class EndoSaid {
		private static readonly Regex _regexWords=new Regex(@"\b(mm|millimet(er|re)s?|working|length|canals?|file|reference|cusp|incisal edge|half|point)\b|[0-9]\.[0-9]",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.NonBacktracking);

		///<summary>These measurements can be nothing else: a canal has a name of its own (MB, DL), or a word of endodontics is with them.</summary>
		public static bool IsSure(EndoReading endoReading,string words) {
			return endoReading.ListCanals.Any(x => x.Canal.Length>1 || x.ReferencePoint!="" || x.FileSize!=0) || _regexWords.IsMatch(words);
		}

		///<summary>All in a whole recording. A tooth said in the sentence before ("Tooth thirty.") counts; toothNum: the tooth it was dictated of, "" for none.</summary>
		public static List<EndoFound> Find(string text,ToothNumberingNomenclature numbering,string toothNum="") {
			List<EndoFound> listFound=new List<EndoFound>();
			EndoReader endoReader=new EndoReader(numbering);
			endoReader.SetTooth(toothNum);
			foreach((int start,int length) in SpokenSentences.Split(text)) {
				string words=text.Substring(start,length);
				EndoReading endoReading=endoReader.Read(words);
				if(!endoReading.IsRead && !endoReading.IsToothMissing) {
					if(endoReading.ToothNum=="") {
						endoReader.SetTooth(toothNum);//something else was said
					}
					continue;
				}
				if(endoReading.IsToothMissing) {
					if(IsSure(ReadOf(words,"1",numbering),words)) {
						listFound.Add(new EndoFound { Words=words,Start=start,Length=length });
					}
				}
				else if(IsSure(endoReading,words)) {
					listFound.Add(new EndoFound { Words=words,Start=start,Length=length,ToothNum=endoReading.ToothNum,Line=endoReading.Line });
				}
			}
			return listFound;
		}

		///<summary>The words read as of this tooth, which a person chose.</summary>
		public static EndoReading ReadOf(string words,string toothNum,ToothNumberingNomenclature numbering) {
			EndoReader endoReader=new EndoReader(numbering);
			endoReader.SetTooth(toothNum);
			return endoReader.Read(words);
		}

		///<summary>The same measurements are in this text already: an item of a draft kept them as its words.</summary>
		public static bool IsIn(EndoFound endoFound,string text,ToothNumberingNomenclature numbering) {
			if(text=="") {
				return false;
			}
			if(GetLetters(text).Contains(GetLetters(endoFound.Words),StringComparison.Ordinal)) {
				return true;
			}
			string lengths=GetLengths(ReadOf(endoFound.Words,"1",numbering));
			return lengths!="" && SpokenSentences.Split(text).Select(x => ReadOf(text.Substring(x.Start,x.Length),"1",numbering)).Any(x => GetLengths(x)==lengths);
		}

		private static string GetLengths(EndoReading endoReading) {
			return string.Join(";",endoReading.ListCanals.Select(x => x.Canal+x.Length.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)));
		}

		///<summary>Two texts with the same are the same words.</summary>
		internal static string GetLetters(string text) {
			return new string(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
		}
	}
}
