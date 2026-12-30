// SCRIBE-1 (docs/specs/scribe-1-dictation.md, section 3): the words a transcription is primed with, so the practice's own terms come out spelled as its
// notes spell them. Written like a chart note, at most MaxLength characters, the most important terms last (the recognizer leans most on the end of
// it). It takes no patient: every input is the practice's own (the procedure codes' abbreviations, a provider's name, the tooth numbering). Built once
// per sign-in, off the UI thread. It is never logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Api.Speech {
	public static class SpeechPrompt {
		public const int MaxLength=400;
		///<summary>A longer abbreviation is a description, not a term; it is left out.</summary>
		public const int MaxTermLength=30;
		///<summary>How many of the practice's codes are asked for; what does not fit is dropped, the least used first.</summary>
		public const int CountTerms=60;
		///<summary>The codes counted are those completed in this many days.</summary>
		public const int DaysCounted=180;
		private const string _surfaces="Surfaces MO, DO, MOD, MODBL, OB, OL, MB, DB.";

		///<summary>listTermsMostUsedFirst: the abbreviations of the practice's procedure codes, the most used first. providerName: the speaking provider's
		///as staff write it, "" for none.</summary>
		public static string Build(IEnumerable<string> listTermsMostUsedFirst,string providerName,ToothNumberingNomenclature toothNumbering) {
			string name=CleanTerm(providerName,60);
			string start=(name=="" ? "" : name.TrimEnd('.')+". ")+GetNumbering(toothNumbering)+" "+_surfaces;
			List<string> listTerms=new List<string>();
			HashSet<string> hashSetTerms=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			int length=start.Length+2;//the space before the terms and the full stop after them
			foreach(string term in listTermsMostUsedFirst) {
				string termClean=CleanTerm(term,int.MaxValue);
				if(termClean=="" || termClean.Length>MaxTermLength || !hashSetTerms.Add(termClean)) {
					continue;
				}
				if(length+termClean.Length+2>MaxLength) {
					break;
				}
				listTerms.Add(termClean);
				length+=termClean.Length+2;
			}
			if(listTerms.Count==0) {
				return start;
			}
			listTerms.Reverse();
			return start+" "+string.Join(", ",listTerms)+".";
		}

		private static string GetNumbering(ToothNumberingNomenclature toothNumbering) {
			switch(toothNumbering) {
				case ToothNumberingNomenclature.FDI:
					return "Teeth #11 to #48, #51 to #85.";
				case ToothNumberingNomenclature.Haderup:
					return "Teeth 8+ to +8, 8- to -8.";
				case ToothNumberingNomenclature.Palmer:
					return "Teeth UR8 to UL8, LR8 to LL8.";
				default:
					return "Teeth #1 to #32, #A to #T.";
			}
		}

		///<summary>One line of printable characters with single spaces, cut to maxLength.</summary>
		private static string CleanTerm(string? term,int maxLength) {
			string text=new string((term??"").Select(x => char.IsControl(x) ? ' ' : x).ToArray());
			text=string.Join(" ",text.Split(' ',StringSplitOptions.RemoveEmptyEntries));
			return text.Length<=maxLength ? text : text.Substring(0,maxLength).TrimEnd();
		}

		///<summary>The practice's own terms, the most used first. Call it on a background thread, once per sign-in. Through the OpenPMS API (API-READS) none when it doesn't answer them (hasPracticeTerms,
		///SpeechSetup.HasPracticeTerms) or not now: a dictation goes on without them.</summary>
		public static List<string> ReadTerms(Func<ApiSession> funcSession,bool hasPracticeTerms) {
			if(!ApiRouting.IsReadRouted(ApiArea.Procedures)) {
				return ProcedureCodes.GetAbbrsMostUsed(DateTime.Today.AddDays(-DaysCounted),CountTerms);
			}
			if(!hasPracticeTerms) {
				return new List<string>();
			}
			try {
				return new SpeechClient(funcSession).GetPracticeTerms();
			}
			catch(ApiException ex) {
				ApiLog.Write("Dictation: the practice's terms could not be read: "+ex.ToLogLine());
				return new List<string>();
			}
		}

		///<summary>The prompt of this practice for a provider (0: no name in it). listTerms: ReadTerms.</summary>
		public static string BuildForPractice(long provNum,List<string> listTerms) {
			string providerName=provNum==0 ? "" : Providers.GetFormalName(provNum);
			return Build(listTerms,providerName,(ToothNumberingNomenclature)PrefC.GetInt(PrefName.UseInternationalToothNumbers));
		}
	}
}
