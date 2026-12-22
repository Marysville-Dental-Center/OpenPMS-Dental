// SCRIBE-7 (docs/specs/scribe-orders-documents-visits.md, section 2, "It names no drug, dose or prescription that is not in the visit's notes"; docs/port-notes/SCRIBE-7.md,
// "After the review"): the program's own check of a visit summary, whatever the API or the model says. It finds every mention of a medicine, a strength or
// dose, and of how often or how long a medicine is taken. In aftercare each is confirmed by a person, whatever the notes say, and none may be kept for
// other patients; in the rest of a summary one is not asked about only where the same phrase, the medicine with its dose and times, stands in a text it was
// written from, in a sentence that says neither an allergy nor a "not". A drug is known by a list of what dentists give and patients take, by the
// practice's own medications and prescriptions, and by how drug names end. It prefers one too many to one too few: confirming is one click. The minutes on
// the gauze and the rinsing three times a day are no medicine's. No window, nothing logged.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>A medicine, a strength or dose, or how often or how long one is taken, at a place of a text.</summary>
	public sealed class AftercareFinding {
		public int Start { get; }
		public int Length { get; }
		public string Text { get; }
		///<summary>What it says and of which medicine, however it is written: "ibuprofen|800mg". The same for the same thing said again.</summary>
		public string Key { get; }

		public AftercareFinding(int start,string text,string key) {
			Start=start;
			Length=text.Length;
			Text=text;
			Key=key;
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
			+"pilocarpine,cevimeline,alendronate,fosamax,denosumab,prolia,insulin,metformin,omeprazole,famotidine,loperamide,ondansetron,peroxide,melatonin";
		private const RegexOptions _options=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
		private const string _numberWord="zero|one|two|three|four|five|six|seven|eight|nine|ten|eleven|twelve|thirteen|fourteen|fifteen|sixteen|seventeen|eighteen|nineteen|"
			+"twenty|thirty|forty|fifty|sixty|seventy|eighty|ninety|hundred|thousand|half|quarter|couple|few|several|dozen|double|an?";
		private const string _numberPart=@"(?:\d{1,9}(?:[.,/]\d{1,9}){0,3}|\.\d{1,9}|[\u00BC\u00BD\u00BE]|(?:"+_numberWord+@")(?!\p{L}))";
		//Every repetition is bounded: a text of nothing but numbers, which a hostile draft can be, is still read in a moment on the UI thread.
		///<summary>"400", "one (1)", "eight hundred", "1 to 2", "one and a half", "a couple of".</summary>
		private const string _number=_numberPart+@"(?:(?:\s*[-\u2013(]\s*|\s+(?:to|or|and)\s+|\s+)"+_numberPart+@"\)?){0,5}(?:\s+of(?!\p{L}))?";
		private const string _before=@"(?<![\p{L}\p{N}.])";
		private const string _after=@"(?![\p{L}\p{N}])";
		private const string _unit=@"(?:mg|mgs|mcg|ug|\u00B5g|\u03BCg|g|gm|grams?|milligrams?|micrograms?|ml|mls|milliliters?|millilitres?|cc|iu|units?|ounces?|oz|percent|per\s+cent)";
		private const string _count=@"(?:tablets?|tabs?|pills?|capsules?|caps?|caplets?|lozenges?|teaspoons?|teaspoonfuls?|tsps?|tablespoons?|tablespoonfuls?|tbsps?|puffs?|drops|sprays?|patch|patches|"
			+@"sachets?|doses?|carpules?|suppositor(?:y|ies))";
		private const string _time=@"(?:minutes?|mins?|hours?|hrs?|days?|nights?|weeks?|wks?|months?)";
		private static readonly Regex _regexDose=new Regex(_before+_number+@"(?:\s*-?\s*"+_unit+@"|\s*%|\s*-?\s*(?:[\p{L}-]+\s+){0,2}"+_count+")"+_after,_options);
		///<summary>"ibuprofen 800": right after a medicine's name.</summary>
		private static readonly Regex _regexBareDose=new Regex(@"\G[\s,(]{0,5}(\d{1,9}(?:[.,]\d{1,9}){0,3})(?![\p{L}\p{N}])(?!\s*(?:[-\u2013/x%]|to\s|or\s|times|"+_time+"))",_options);
		private static readonly Regex _regexOften=new Regex(_before+"(?:"
			+"(?:"+_number+@"\s*(?:times|x)|once|twice|thrice|"+_number+@")\s*(?:a|per|each|every|/)\s*(?:day|night|week|hour)"
			+"|(?:"+_number+@"\s*(?:times|x)|once|twice|thrice)\s*(?:daily|nightly|weekly|hourly)"
			+"|"+_number+@"\s*(?:times|x(?!-?\s?rays?))|twice|thrice"
			+@"|(?:every|each)\s+(?:other\s+)?(?:"+_number+@"\s*-?\s*)?(?:hours?|hrs?|h|minutes?|mins?|days?|nights?|mornings?|evenings?|weeks?|meals?|bedtime)"
			+"|"+_number+@"\s*-?\s*hourly|daily|nightly|(?:a|per)\s+day"
			+@"|(?:as|when|if)\s+needed|at\s+bed\s?time|before\s+bed|morning\s+and\s+(?:night|evening)|around\s+the\s+clock|between\s+doses"
			+"|"+_number+@"\s*(?:hours?|hrs?)\s+apart"
			+")"+_after,_options);
		///<summary>A prescription's own abbreviations, which are of a medicine wherever they stand.</summary>
		private static readonly Regex _regexSig=new Regex(_before+@"(?:q\.?\s*\d+(?:\s*-\s*\d+)?\s*h(?:ours?|rs?)?|q\.?d|q\.?h\.?s|b\.?i\.?d|t\.?i\.?d|q\.?i\.?d|p\.?r\.?n)"+_after,_options);
		private static readonly Regex _regexLong=new Regex(_before+"(?:"+_number+@"\s*-?\s*"+_time
			+@"|until\s+(?:(?:they|it)\s+(?:are|is)|(?:\p{L}+\s+){1,4}(?:are|is))\s+(?:all\s+)?(?:gone|finished|used\s+up|empty)|overnight)"+_after,_options);
		private static readonly Regex _regexWord=new Regex(@"\p{L}[\p{L}\p{N}]*",RegexOptions.CultureInvariant);
		private static readonly Regex _regexEnding=new Regex(@"^\p{L}{3,}(?:cillin|mycin|cycline|floxacin|conazole|dazole|azepam|azolam|codone|profen|oxicam|coxib|statin|clovir|sartan|prazole|xaban)$",_options);
		private static readonly Regex _regexClass=new Regex(_before+@"(?:antibiotics?|pain\s*-?\s*(?:killers?|relievers?|medicines?|medications?|meds|pills?|tablets?)|anti-?\s?inflammator(?:y|ies)"
			+@"|nsaids?|opioids?|narcotics?|steroids?|blood\s+thinners?|sedatives?|antihistamines?)"+_after,_options);
		///<summary>A sentence with one of these speaks of taking a medicine. Not "take it easy", nor "it can take 2 weeks".</summary>
		private static readonly Regex _regexTaking=new Regex(_before+@"(?:tak(?:e|en|ing)(?!\s+(?:it\s+easy|care|off|out|your\s+t(?:ime|emperature)|small|place|turns|an?\s+(?:break|rest|nap|shower|bath|walk|deep|seat|look|x-?ray)))"
			+@"(?!\s+(?:(?:about|around|up\s+to|another|at\s+least|only|roughly|longer\s+than)\s+)*"+_number+@"\s*-?\s*"+_time+@")|swallow|dos(?:e|es|age|ing)|tablets?|pills?|capsules?|medicines?|medications?|meds"
			+@"|prescri\p{L}+|ointment|refills?)"+_after,_options);
		private static readonly Regex _regexRepeat=new Regex(_before+@"(?:repeat|do\s+(?:this|so)|use\s+it|not\s+more|no\s+more|maximum|at\s+most)"+_after,_options);
		private static readonly Regex _regexAllergy=new Regex(@"allerg|intoleran|hypersensitiv|sensitiv\p{L}*\s+to\s+(?!cold|hot|heat|air|sweet|touch|percussion|bit|chew|pressure|temperature|light)|reaction|anaphyla|adverse|side\s+effect"
			+@"|contraindicat|\bADRs?\b|\bhives\b|\brash\b",_options);
		private static readonly Regex _regexAgainst=new Regex(@"\b(?:not|no|never|avoid|avoids|cannot|without|stop|stopped|stops|refused|refuses|declined|declines|unable|instead|discontinued?|hold)\b|n['\u2019]t\b",_options);
		///<summary>Words of the practice's own drug names that are not drugs by themselves.</summary>
		private static readonly HashSet<string> _hashSetNoDrugs=new HashSet<string>(("adult,aqueous,buffered,calcium,capsule,capsules,chewable,child,children,"
			+"cream,daily,delayed,dental,drops,elixir,every,extended,extra,fluoride,forte,generic,gluconate,hours,liquid,mouth,mouthwash,needed,night,ointment,paste,pediatric,"
			+"potassium,powder,prescription,relief,release,rinse,sodium,solution,spray,strength,suspension,syrup,tablet,tablets,teeth,toothpaste,topical,vitamin,"
			+"vitamins,water,without").Split(','),StringComparer.OrdinalIgnoreCase);
		private static readonly Dictionary<string,decimal> _dictNumbers=MakeNumbers();
		private readonly HashSet<string> _hashSetDrugs;
		private string _textSources="";
		private List<Phrase> _listPhrasesSource=new List<Phrase>();

		///<summary>listNamesMore: the practice's medications and prescriptions as it names them ("Amoxicillin 500mg caps").</summary>
		public AftercareCheck(IEnumerable<string> listNamesMore) {
			_hashSetDrugs=new HashSet<string>(_drugs.Split(','),StringComparer.OrdinalIgnoreCase);
			_hashSetDrugs.UnionWith(listNamesMore.SelectMany(x => _regexWord.Matches(x).Select(y => y.Value)).Where(x => x.Length>4 && !_hashSetNoDrugs.Contains(x)));
		}

		#region For the summary
		///<summary>Every mention, in the text's order.</summary>
		public List<AftercareFinding> FindAll(string text) {
			return ToFindings(ReadPhrases(text,isSource:false));
		}

		///<summary>Those of a phrase that stands nowhere in textSources as it is said here. "Do not take ..." is always asked about: the notes' words are the same
		///when they say to take it.</summary>
		public List<AftercareFinding> FindNew(string text,string textSources) {
			if(textSources!=_textSources) {//read once, not at every keystroke in the summary
				_listPhrasesSource=ReadPhrases(textSources,isSource:true).Where(x => !x.IsAgainst).ToList();
				_textSources=textSources;
			}
			return ToFindings(ReadPhrases(text,isSource:false).Where(x => x.IsAgainst || !_listPhrasesSource.Any(y => y.Drug==x.Drug && x.Says.IsSubsetOf(y.Says))));
		}

		private static List<AftercareFinding> ToFindings(IEnumerable<Phrase> enumerablePhrases) {
			return enumerablePhrases.SelectMany(x => x.Mentions.Select(y => new AftercareFinding(y.Start,y.Text,x.Drug+"|"+y.Says))).OrderBy(x => x.Start).ToList();
		}
		#endregion For the summary

		#region Reading a text
		private sealed class Mention {
			public int Start;
			public string Text="";
			public bool IsDrug;
			///<summary>What it says, however it is written.</summary>
			public string Says="";
			public int End {
				get {
					return Start+Text.Length;
				}
			}
		}

		///<summary>A medicine with its dose and times; Drug "" where none is named.</summary>
		private sealed class Phrase {
			public string Drug="";
			public readonly List<Mention> Mentions=new List<Mention>();
			///<summary>Its sentence is about an allergy or an intolerance, or says not to take it.</summary>
			public bool IsAgainst;
			public HashSet<string> Says {
				get {
					return Mentions.Where(x => !x.IsDrug).Select(x => x.Says).ToHashSet(StringComparer.Ordinal);
				}
			}
		}

		///<summary>isSource: a sentence that names no medicine is not taken for one about the medicine before it, and allergies are looked for.</summary>
		private List<Phrase> ReadPhrases(string text,bool isSource) {
			List<Phrase> listPhrases=new List<Phrase>();
			bool isInAllergies=false;
			int endBefore=0;
			Phrase? phraseBefore=null;
			foreach((int start,int length) in TextSentences.Split(text)) {
				string sentence=text.Substring(start,length);
				if(isSource) {
					bool isAllergy=_regexAllergy.IsMatch(sentence);
					string between=text.Substring(endBefore,start-endBefore);
					bool isLine=start==0 || between.Contains('\n');
					if(isInAllergies && isLine && (between.Count(x => x=='\n')>1 || sentence.Contains(':'))) {
						isInAllergies=false;//an empty line, or another heading
					}
					if(isAllergy && (sentence.EndsWith(':') || !sentence.Contains(' '))) {
						isInAllergies=true;//a heading, and what is listed under it
					}
					endBefore=start+length;
				}
				bool isAboutMedicine=phraseBefore!=null && !isSource && _regexRepeat.IsMatch(sentence);
				List<Mention> listMentions=FindMentions(sentence,start,isAboutMedicine,phraseBefore!=null && !isSource);
				List<Phrase> listOfSentence=listMentions.Where(x => x.IsDrug).Select(x => {
					Phrase phrase=new Phrase { Drug=x.Says };
					phrase.Mentions.Add(x);
					return phrase;
				}).ToList();
				foreach(Mention mention in listMentions.Where(x => !x.IsDrug)) {
					//Of the medicine nearest to it; in a sentence that names none, of the one the sentence before it spoke of.
					Phrase? phrase=listOfSentence.Where(x => x.Mentions[0].IsDrug).OrderBy(x => GetDistance(x.Mentions[0],mention)).FirstOrDefault()
						??listOfSentence.FirstOrDefault()??(isSource ? null : phraseBefore);
					if(phrase==null) {
						phrase=new Phrase();
						listOfSentence.Add(phrase);
					}
					phrase.Mentions.Add(mention);
				}
				foreach(Phrase phrase in listOfSentence) {
					phrase.IsAgainst=isInAllergies || _regexAllergy.IsMatch(sentence) || _regexAgainst.IsMatch(sentence.Substring(0,phrase.Mentions[0].Start-start));
				}
				listPhrases.AddRange(listOfSentence);
				phraseBefore=listOfSentence.LastOrDefault()??(listMentions.Count>0 ? phraseBefore : null);
			}
			return listPhrases;
		}

		private static int GetDistance(Mention mentionDrug,Mention mention) {
			return mention.Start>=mentionDrug.End ? mention.Start-mentionDrug.End : mentionDrug.Start-mention.End;
		}

		///<summary>isMedicineBefore: the sentence before named a medicine, so one that begins with a dose or a time is still about it.</summary>
		private List<Mention> FindMentions(string sentence,int startSentence,bool isAboutMedicine,bool isMedicineBefore) {
			List<Mention> listMentions=new List<Mention>();
			void Add(int start,string text,bool isDrug,bool isTime) {
				int countTrimmed=text.Length-text.TrimEnd().Length;
				text=text.Substring(0,text.Length-countTrimmed);
				if(!listMentions.Any(x => start<x.End && start+text.Length>x.Start)) {
					listMentions.Add(new Mention { Start=start,Text=text,IsDrug=isDrug,Says=isDrug ? text.ToLowerInvariant() : (isTime ? "t:" : "d:")+Normalize(text) });
				}
			}
			foreach(Match match in _regexClass.Matches(sentence)) {
				Add(match.Index,match.Value,isDrug:true,isTime:false);
			}
			foreach(Match match in _regexWord.Matches(sentence).Where(x => _hashSetDrugs.Contains(x.Value) || _regexEnding.IsMatch(x.Value))) {
				Add(match.Index,match.Value,isDrug:true,isTime:false);
			}
			foreach(Match match in _regexSig.Matches(sentence)) {
				Add(match.Index,match.Value,isDrug:false,isTime:true);
			}
			List<Match> listDoses=_regexDose.Matches(sentence).ToList();
			List<(int start,string text)> listTimes=_regexOften.Matches(sentence).Concat(_regexLong.Matches(sentence)).Select(x => (x.Index,x.Value)).ToList();
			bool isOfMedicine=isAboutMedicine || listMentions.Count>0 || listDoses.Count>0 || _regexTaking.IsMatch(sentence);
			if(!isOfMedicine && isMedicineBefore) {
				isOfMedicine=listTimes.Any(x => x.start<=4);//"Every 6 hours.", "For 7 days."
			}
			if(isOfMedicine) {//else it is how long to bite on the gauze
				foreach((int start,string text) in listTimes) {
					Add(start,text,isDrug:false,isTime:true);
				}
			}
			foreach(Match match in listDoses) {
				Add(match.Index,match.Value,isDrug:false,isTime:false);
			}
			foreach(Mention mention in listMentions.Where(x => x.IsDrug).ToList()) {
				Match match=_regexBareDose.Match(sentence,mention.End);
				if(match.Success) {
					Add(match.Groups[1].Index,match.Groups[1].Value,isDrug:false,isTime:false);
				}
			}
			foreach(Mention mention in listMentions) {
				mention.Start+=startSentence;
			}
			return listMentions.OrderBy(x => x.Start).ToList();
		}
		#endregion Reading a text

		#region What a dose or a time says
		private static Dictionary<string,decimal> MakeNumbers() {
			Dictionary<string,decimal> dictNumbers=new Dictionary<string,decimal>(StringComparer.Ordinal) { { "\u00BC",0.25m },{ "\u00BD",0.5m },{ "\u00BE",0.75m },{ "half",0.5m },{ "a",1 },{ "an",1 } };
			string[] arrayOnes="zero,one,two,three,four,five,six,seven,eight,nine,ten,eleven,twelve,thirteen,fourteen,fifteen,sixteen,seventeen,eighteen,nineteen".Split(',');
			for(int i=0;i<arrayOnes.Length;i++) {
				dictNumbers[arrayOnes[i]]=i;
			}
			string[] arrayTens="twenty,thirty,forty,fifty,sixty,seventy,eighty,ninety".Split(',');
			for(int i=0;i<arrayTens.Length;i++) {
				dictNumbers[arrayTens[i]]=20+10*i;
			}
			return dictNumbers;
		}

		private static readonly Regex _regexToken=new Regex(@"\d+(?:[.,/]\d+)*|\.\d+|[\u00BC\u00BD\u00BE%]|\p{L}+",RegexOptions.CultureInvariant);
		private static readonly Dictionary<string,string> _dictWords=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ "milligram","mg" },{ "mgs","mg" },{ "microgram","mcg" },{ "ug","mcg" },{ "\u00B5g","mcg" },{ "\u03BCg","mcg" },{ "gram","g" },{ "gm","g" },{ "milliliter","ml" },{ "millilitre","ml" },
			{ "mls","ml" },{ "cc","ml" },{ "percent","%" },{ "tab","tablet" },{ "cap","capsule" },{ "teaspoon","tsp" },{ "teaspoonful","tsp" },{ "tablespoon","tbsp" },{ "tablespoonful","tbsp" },
			{ "ounce","oz" },{ "hr","hour" },{ "h","hour" },{ "min","minute" },{ "wk","week" },{ "x","time" },{ "each","every" },{ "bed","bedtime" },
		};
		private static readonly Dictionary<string,string> _dictTimes=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ "daily","1 time day" },{ "every day","1 time day" },{ "once day","1 time day" },{ "once daily","1 time day" },{ "qd","1 time day" },{ "twice day","2 time day" },{ "twice daily","2 time day" },
			{ "bid","2 time day" },{ "tid","3 time day" },{ "qid","4 time day" },{ "3 time daily","3 time day" },{ "4 time daily","4 time day" },{ "2 time daily","2 time day" },
			{ "prn","needed" },{ "as needed","needed" },{ "if needed","needed" },{ "when needed","needed" },{ "qhs","every bedtime" },{ "at bedtime","every bedtime" },{ "before bedtime","every bedtime" },
		};

		///<summary>"eight hundred milligrams" and "800mg" are one, "q6h" and "every six hours"; so are "one (1) tablet" and "1 tablet". What it does not know
		///stays as it is written, and is then asked about once more than it need be.</summary>
		private static string Normalize(string text) {
			string textLower=text.ToLowerInvariant();
			textLower=Regex.Replace(textLower,@"\bq\.?\s*(?=\d)","every ",RegexOptions.CultureInvariant);
			textLower=Regex.Replace(textLower,@"(?<=\b\p{L})\.(?=\p{L}\b)","",RegexOptions.CultureInvariant);//"t.i.d"
			textLower=Regex.Replace(textLower,@"\bper\s+cent\b","percent",RegexOptions.CultureInvariant);
			List<string> listTokens=_regexToken.Matches(textLower).Select(x => x.Value).ToList();
			List<string> listParts=new List<string>();
			for(int i=0;i<listTokens.Count;) {
				if(TryReadNumber(listTokens,ref i,out decimal value)) {
					string number=value.ToString("0.####",CultureInfo.InvariantCulture);
					if(listParts.Count==0 || listParts[listParts.Count-1]!=number) {//"one (1)"
						listParts.Add(number);
					}
					continue;
				}
				string word=listTokens[i++];
				word=_dictWords.GetValueOrDefault(word,word);
				word=word.Length>3 && word.EndsWith('s') && word!="doses" ? word.Substring(0,word.Length-1) : word;
				word=_dictWords.GetValueOrDefault(word,word);
				if(word!="of" && word!="per" && word!="a" && word!="an") {
					listParts.Add(word);
				}
			}
			string says=string.Join(" ",listParts);
			return _dictTimes.GetValueOrDefault(says,says);
		}

		///<summary>A number in figures, or in words as far as they make one ("one and a half", "eight hundred"). An "a" that is none ("3 times a day") is left out.</summary>
		private static bool TryReadNumber(List<string> listTokens,ref int index,out decimal value) {
			value=0;
			string token=listTokens[index];
			if(char.IsDigit(token[0]) || token[0]=='.') {
				index++;
				string[] arrayParts=token.Split('/');
				if(arrayParts.Length==2 && TryParse(arrayParts[0],out decimal above) && TryParse(arrayParts[1],out decimal below) && below!=0) {
					value=above/below;
					return true;
				}
				if(!TryParse(token,out value)) {
					index--;
					return false;
				}
				return true;
			}
			if(!_dictNumbers.TryGetValue(token,out value) || (index>0 && (token=="a" || token=="an"))) {
				return false;
			}
			index++;
			while(index<listTokens.Count) {
				string next=listTokens[index];
				if(next=="hundred") {
					value*=100;
				}
				else if(next=="thousand") {
					value*=1000;
				}
				else if(next=="and" && index+2<listTokens.Count && listTokens[index+1]=="a" && listTokens[index+2]=="half") {
					value+=0.5m;
					index+=2;
				}
				else if(next=="half" && value==1) {
					value=0.5m;//"a half"
				}
				else if(next=="a" && token=="half") {
					//"half a tablet"
				}
				else if(value>=20 && value%10==0 && _dictNumbers.TryGetValue(next,out decimal ones) && ones>=1 && ones<value && (value<100 ? ones<10 : ones<100) && next.Length>2) {
					value+=ones;
				}
				else {
					break;
				}
				index++;
			}
			return true;
		}

		///<summary>"1,000" is a thousand, "0,5" a half.</summary>
		private static bool TryParse(string text,out decimal value) {
			text=Regex.IsMatch(text,@"^\d{1,3}(?:,\d{3})+(?:\.\d+)?$",RegexOptions.CultureInvariant) ? text.Replace(",","",StringComparison.Ordinal) : text.Replace(',','.');
			return decimal.TryParse(text,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out value);
		}
		#endregion What a dose or a time says
	}
}
