// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, "It names no drug, dose or prescription that is not in the visit's notes"): the
// program's own check of a visit summary, whatever the API or the model says: a drug's name, a strength or a dose that is not in what the summary was
// written from is found again after every change, and must be taken out or confirmed one by one before the summary goes out. A drug is known by a list
// of what dentists give and patients take, by the practice's own medications and prescriptions, and by how drug names end. It prefers one too many to
// one too few: confirming is one click. No window, nothing logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A drug, a strength or a dose at a place of a text.</summary>
	public sealed class AftercareFinding {
		public int Start { get; }
		public int Length { get; }
		public string Text { get; }

		public AftercareFinding(int start,string text) {
			Start=start;
			Length=text.Length;
			Text=text;
		}
	}

	public sealed class AftercareCheck {
		private const string _drugs="acetaminophen,paracetamol,tylenol,ibuprofen,advil,motrin,aspirin,bayer,naproxen,aleve,excedrin,ketorolac,toradol,diclofenac,"
			+"celecoxib,celebrex,meloxicam,etodolac,hydrocodone,vicodin,norco,lortab,oxycodone,percocet,codeine,tramadol,ultram,morphine,"
			+"amoxicillin,augmentin,clavulanate,penicillin,ampicillin,azithromycin,zithromax,clarithromycin,erythromycin,clindamycin,cleocin,cephalexin,keflex,"
			+"metronidazole,flagyl,doxycycline,tetracycline,minocycline,arestin,atridox,ciprofloxacin,levofloxacin,"
			+"chlorhexidine,peridex,periogard,benzocaine,orajel,anbesol,lidocaine,xylocaine,articaine,septocaine,mepivacaine,bupivacaine,marcaine,prilocaine,epinephrine,"
			+"triazolam,halcion,diazepam,valium,lorazepam,ativan,midazolam,alprazolam,xanax,hydroxyzine,diphenhydramine,benadryl,"
			+"dexamethasone,prednisone,prednisolone,methylprednisolone,medrol,triamcinolone,kenalog,"
			+"nystatin,fluconazole,diflucan,clotrimazole,acyclovir,valacyclovir,valtrex,"
			+"warfarin,coumadin,clopidogrel,plavix,apixaban,eliquis,rivaroxaban,xarelto,dabigatran,pradaxa,heparin,"
			+"pilocarpine,cevimeline,alendronate,fosamax,denosumab,prolia,insulin,metformin,omeprazole,famotidine,loperamide,ondansetron";
		private const string _number=@"(?:\d+(?:[.,/]\d+)?|one|two|three|four|five|six|half an?|an?)(?:\s*(?:-|to|or)\s*(?:\d+(?:[.,]\d+)?|two|three|four|five|six))?";
		private static readonly Regex _regexDose=new Regex(@"(?<![\p{L}\p{N}.])"+_number
			+@"\s*-?\s*(?:mg|mcg|µg|g|grams?|milligrams?|micrograms?|ml|milliliters?|millilitres?|cc|iu|units?|tablets?|tabs?|pills?|capsules?|caps?|caplets?|lozenges?|teaspoons?|tsp|tablespoons?|tbsp|puffs?)"
			+@"(?![\p{L}\p{N}])",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		private static readonly Regex _regexPercent=new Regex(@"(?<![\p{L}\p{N}.])\d+(?:[.,]\d+)?\s*%",RegexOptions.CultureInvariant);
		private static readonly Regex _regexWord=new Regex(@"\p{L}[\p{L}\p{N}]*",RegexOptions.CultureInvariant);
		private static readonly Regex _regexEnding=new Regex(@"^\p{L}{3,}(?:cillin|mycin|cycline|floxacin|conazole|dazole|azepam|azolam|codone|profen|oxicam|coxib|statin|clovir|sartan|prazole|xaban)$",
			RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
		///<summary>Words of the practice's own drug names that are not drugs by themselves.</summary>
		private static readonly HashSet<string> _hashSetNoDrugs=new HashSet<string>(("adult,aqueous,buffered,calcium,capsule,capsules,chewable,child,children,"
			+"cream,daily,delayed,dental,drops,elixir,every,extended,extra,fluoride,forte,generic,gluconate,hours,liquid,mouth,mouthwash,needed,night,ointment,paste,pediatric,"
			+"potassium,powder,prescription,relief,release,rinse,sodium,solution,spray,strength,suspension,syrup,tablet,tablets,teeth,toothpaste,topical,vitamin,"
			+"vitamins,water,without").Split(','),StringComparer.OrdinalIgnoreCase);
		private readonly HashSet<string> _hashSetDrugs;

		///<summary>listNamesMore: the practice's medications and prescriptions as it names them ("Amoxicillin 500mg caps").</summary>
		public AftercareCheck(IEnumerable<string> listNamesMore) {
			_hashSetDrugs=new HashSet<string>(_drugs.Split(','),StringComparer.OrdinalIgnoreCase);
			_hashSetDrugs.UnionWith(listNamesMore.SelectMany(x => _regexWord.Matches(x).Select(y => y.Value)).Where(x => x.Length>4 && !_hashSetNoDrugs.Contains(x)));
		}

		///<summary>What textSources does not have, in the text's order. Of listConfirmed each entry lets one such place pass.</summary>
		public List<AftercareFinding> Find(string text,string textSources,IEnumerable<string> listConfirmed) {
			HashSet<string> hashSetSourceWords=_regexWord.Matches(textSources).Select(x => x.Value).ToHashSet(StringComparer.OrdinalIgnoreCase);
			HashSet<string> hashSetSourceDoses=FindDoses(textSources).Select(x => Normalize(x.Value)).ToHashSet(StringComparer.Ordinal);
			List<string> listLeft=listConfirmed.Select(Normalize).ToList();
			return _regexWord.Matches(text).Where(x => (_hashSetDrugs.Contains(x.Value) || _regexEnding.IsMatch(x.Value)) && !hashSetSourceWords.Contains(x.Value))
				.Concat(FindDoses(text).Where(x => !hashSetSourceDoses.Contains(Normalize(x.Value))))
				.OrderBy(x => x.Index).Where(x => !listLeft.Remove(Normalize(x.Value))).Select(x => new AftercareFinding(x.Index,x.Value)).ToList();
		}

		private static IEnumerable<Match> FindDoses(string text) {
			return _regexDose.Matches(text).Concat(_regexPercent.Matches(text));
		}

		///<summary>"600 mg" and "600mg" are one.</summary>
		private static string Normalize(string text) {
			return string.Concat(text.Where(x => !char.IsWhiteSpace(x))).ToLowerInvariant();
		}
	}
}
