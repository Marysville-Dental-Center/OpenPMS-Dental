// What the words of a dictated treatment name (SCRIBE-4b; docs/port-notes/SCRIBE-4b.md, "After the review"): teeth, areas, surfaces and kinds of work, and whether they say plainly that
// it was done. A language model wrote the item beside these words, and the API finds its quote in the dictation; neither says that the item is what the words are about. Used only to
// doubt: a tooth nobody said is marked, and a completed line ticks itself only when nothing here speaks against it. What is not understood here is never taken for a yes.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What some words name. Immutable once read.</summary>
	public sealed class TreatmentSaid {
		private static readonly HashSet<string> _hashSetBeforeTeeth=NewSet("on at tooth teeth number numbers");
		private static readonly HashSet<string> _hashSetRange=NewSet("to through thru until till");
		///<summary>What a number counts or measures when it stands before one of these: no tooth.</summary>
		private static readonly HashSet<string> _hashSetCounted=NewSet("carpule carpules cartridge cartridges canals unit units surface surfaces roots posts pins crowns fillings "
			+"composites amalgams implants film films bitewing bitewings pa pas x xray xrays image images visit visits appointment appointments day days week weeks month months year "
			+"years minute minutes hour hours seconds mm millimeter millimeters millimetre millimetres cm mg milligram milligrams ml milliliter milliliters cc percent % times quadrant quadrants "
			+"tablet tablets teeth sutures suture point");
		///<summary>What a number is of when it stands after one of these: no tooth.</summary>
		private static readonly HashSet<string> _hashSetNumbered=NewSet("priority size file shade code room visit phase quadrant quad sextant times vita length reference point class grade stage mb db ml dl mb2 "
			+"about under over");
		///<summary>A side of the tooth said for what was injected or measured there: no surface that was filled.</summary>
		private static readonly HashSet<string> _hashSetNoSurface=NewSet("infiltration infiltrations block canal canals root roots cusp cusps anesthesia anesthetic wall side margin margins contact contacts");
		private static readonly HashSet<string> _hashSetExtraction=NewSet("extract extracted extraction extractions");
		private readonly HashSet<string> _hashSetTeeth=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetNumbers=new HashSet<string>(StringComparer.Ordinal);
		private readonly HashSet<string> _hashSetAreas=new HashSet<string>(StringComparer.Ordinal);
		private readonly List<string> _listSurfaces=new List<string>();
		private readonly List<WorkWord> _listWorks=new List<WorkWord>();

		private static HashSet<string> NewSet(string words) {
			return new HashSet<string>(words.Split(' '),StringComparer.Ordinal);
		}

		///<summary>Said to be teeth ("on three", "teeth 3 through 5", "tooth A"), as the database has them.</summary>
		public IReadOnlyCollection<string> Teeth {
			get {
				return _hashSetTeeth;
			}
		}

		///<summary>UR UL LL LR, U and L (also of a quadrant), 1 to 6.</summary>
		public IReadOnlyCollection<string> Areas {
			get {
				return _hashSetAreas;
			}
		}

		///<summary>The surfaces, those said together in one: "MO", "DO". Facial and buccal are both B.</summary>
		public IReadOnlyList<string> Surfaces {
			get {
				return _listSurfaces;
			}
		}

		public IReadOnlyList<WorkWord> Works {
			get {
				return _listWorks;
			}
		}

		public bool IsExtraction { get; private set; }

		public override string ToString() {
			return nameof(TreatmentSaid);
		}

		#region Compared with an item
		///<summary>Teeth are named, and one of these is not among them. A number that may be a tooth ("MO, 14") counts for it.</summary>
		public bool IsOtherTeeth(IEnumerable<string> listTeeth) {
			return _hashSetTeeth.Count>0 && listTeeth.Any(x => !_hashSetTeeth.Contains(x) && !_hashSetNumbers.Contains(x));
		}

		///<summary>Each of these is named, or is a number that may be it while no other tooth is named.</summary>
		public bool AreTeethNamed(IEnumerable<string> listTeeth) {
			return listTeeth.All(x => _hashSetTeeth.Count>0 ? _hashSetTeeth.Contains(x) : _hashSetNumbers.Contains(x));
		}

		///<summary>An area of its kind is named, and it is another one: "upper left" for UR, "upper" for L or LR.</summary>
		public bool IsOtherArea(string area) {
			if(area=="") {
				return false;
			}
			if(char.IsAsciiDigit(area[0])) {
				return _hashSetAreas.Any(x => char.IsAsciiDigit(x[0])) && !_hashSetAreas.Contains(area);
			}
			List<string> listQuadrants=_hashSetAreas.Where(x => x.Length==2).ToList();
			if(area.Length==2 && listQuadrants.Count>0) {
				return !listQuadrants.Contains(area);
			}
			List<string> listArches=_hashSetAreas.Where(x => x=="U" || x=="L").ToList();
			return listArches.Count>0 && !listArches.Contains(area.Substring(0,1));
		}

		public bool IsAreaNamed(string area) {
			return _hashSetAreas.Contains(area);
		}

		///<summary>Surfaces are named, and one of these is not among them.</summary>
		public bool IsOtherSurfaces(string surfaces) {
			return _listSurfaces.Count>0 && ToSaid(surfaces).Any(x => !_listSurfaces.Exists(y => y.Contains(x,StringComparison.Ordinal)));
		}

		///<summary>These surfaces are named, and no others.</summary>
		public bool AreSurfacesNamed(string surfaces) {
			return _listSurfaces.Count>0 && _listSurfaces.TrueForAll(x => new HashSet<char>(x).SetEquals(ToSaid(surfaces)));
		}

		private static string ToSaid(string surfaces) {
			return surfaces.Replace('F','B').Replace('V','B');
		}
		#endregion Compared with an item

		#region Read
		public static TreatmentSaid Read(string words,ToothNumberingNomenclature numbering) {
			TreatmentSaid treatmentSaid=new TreatmentSaid();
			List<SpokenToken> listTokens=SpokenDental.Tokenize(words);
			treatmentSaid.ReadTeeth(words,listTokens,numbering);
			treatmentSaid.ReadAreas(listTokens);
			treatmentSaid.ReadSurfaces(words,listTokens);
			treatmentSaid.ReadWorks(listTokens);
			return treatmentSaid;
		}

		private static string GetText(List<SpokenToken> listTokens,int index) {
			return index>=0 && index<listTokens.Count ? listTokens[index].Text : "";
		}

		///<summary>A number that counts or measures something, or is a part of "A2" or "1:100000".</summary>
		private static bool IsNoTooth(string words,List<SpokenToken> listTokens,int index) {
			SpokenToken token=listTokens[index];
			int end=token.Start+token.Length;
			return _hashSetCounted.Contains(GetText(listTokens,index+1)) || _hashSetNumbered.Contains(GetText(listTokens,index-1))
				|| (token.IsDigits && token.Start>0 && char.IsLetter(words[token.Start-1]))
				|| (end+1<words.Length && (words[end]==':' || words[end]=='.') && char.IsAsciiDigit(words[end+1]))
				|| (token.Start>1 && (words[token.Start-1]==':' || words[token.Start-1]=='.') && char.IsAsciiDigit(words[token.Start-2]));
		}

		///<summary>A tooth where one can stand; null for none. isFirst: right after "on" or "tooth", where "to" and "for" are misheard numbers.</summary>
		private static SpokenTooth? ReadTooth(string words,List<SpokenToken> listTokens,int index,ToothNumberingNomenclature numbering,bool isFirst) {
			if(index>=listTokens.Count) {
				return null;
			}
			SpokenToken token=listTokens[index];
			bool isCapital=token.Length==1 && char.IsUpper(words[token.Start]);//"on A", and not "on a ..."
			SpokenTooth? spokenTooth=isCapital || numbering==ToothNumberingNomenclature.Palmer ? SpokenDental.ReadPrimaryLetter(listTokens,index,numbering) : null;
			if(spokenTooth!=null) {
				return spokenTooth;
			}
			if((SpokenDental.IsNumberByMishearing(token) && !isFirst) || (token.Number!=null && IsNoTooth(words,listTokens,index))) {
				return null;
			}
			return SpokenDental.ReadToothNumber(listTokens,index,numbering);
		}

		private void ReadTeeth(string words,List<SpokenToken> listTokens,ToothNumberingNomenclature numbering) {
			int i=0;
			while(i<listTokens.Count) {
				bool isBefore=_hashSetBeforeTeeth.Contains(listTokens[i].Text);
				int first=isBefore ? i+1 : i;
				while(isBefore && _hashSetBeforeTeeth.Contains(GetText(listTokens,first))) {
					first++;//"on tooth number"
				}
				SpokenTooth? spokenTooth=isBefore || numbering==ToothNumberingNomenclature.Palmer ? ReadTooth(words,listTokens,first,numbering,isFirst:isBefore) : null;
				if(spokenTooth!=null) {
					i=ReadList(words,listTokens,first,spokenTooth,numbering);
					continue;
				}
				if(!isBefore && listTokens[i].Number!=null) {
					SpokenTooth? spokenToothBare=ReadTooth(words,listTokens,i,numbering,isFirst:false);
					if(spokenToothBare!=null) {
						_hashSetNumbers.Add(spokenToothBare.ToothNum);
					}
				}
				i++;
			}
		}

		///<summary>"Three, five and seven", "three to five", "3-5", "three MO and fourteen DO", from its first tooth. The place after it.</summary>
		private int ReadList(string words,List<SpokenToken> listTokens,int index,SpokenTooth spokenToothFirst,ToothNumberingNomenclature numbering) {
			string toothNumLast=spokenToothFirst.ToothNum;
			_hashSetTeeth.Add(toothNumLast);
			index+=spokenToothFirst.CountTokens;
			while(index<listTokens.Count) {
				int next=index;
				SpokenDental.ReadSurfaces(listTokens,next,out int countSurfaces);
				next+=countSurfaces;
				if(next>=listTokens.Count) {
					return index;
				}
				SpokenToken tokenBefore=listTokens[next-1];
				string between=words.Substring(tokenBefore.Start+tokenBefore.Length,listTokens[next].Start-tokenBefore.Start-tokenBefore.Length).Trim();
				bool isRange=_hashSetRange.Contains(listTokens[next].Text) || (countSurfaces==0 && (between=="-" || between=="\u2013"));
				if(_hashSetRange.Contains(listTokens[next].Text)) {
					next++;
				}
				while(new[] { "and","also","tooth","teeth","number","on" }.Contains(GetText(listTokens,next),StringComparer.Ordinal)) {
					next++;
				}
				SpokenTooth? spokenTooth=ReadTooth(words,listTokens,next,numbering,isFirst:false);
				if(spokenTooth==null) {
					return index;
				}
				_hashSetTeeth.Add(spokenTooth.ToothNum);
				if(isRange) {
					_hashSetTeeth.UnionWith(DictationDraftReader.GetRange(toothNumLast,spokenTooth.ToothNum)??new List<string>());
				}
				toothNumLast=spokenTooth.ToothNum;
				index=next+spokenTooth.CountTokens;
			}
			return index;
		}

		private void ReadAreas(List<SpokenToken> listTokens) {
			string[] arrayOrdinals={ "first","second","third","fourth","fifth","sixth" };
			for(int i=0;i<listTokens.Count;i++) {
				string word=listTokens[i].Text;
				string wordNext=GetText(listTokens,i+1);
				string quadrant=SpokenDental.ReadQuadrant(listTokens,i,out _);
				if(quadrant!="" && (word.Length>1 || word=="u")) {//"L R" can be two surfaces
					AddQuadrant(quadrant);
				}
				string arch=word=="upper" || word=="maxillary" ? "U" : word=="lower" || word=="mandibular" ? "L" : "";
				if(arch!="") {
					_hashSetAreas.Add(arch);
				}
				if(arch!="" && wordNext=="and" && SpokenDental.ReadQuadrant(listTokens,Math.Min(i+2,listTokens.Count-1),out _) is string quadrantOther && quadrantOther!="") {
					AddQuadrant(arch+quadrantOther.Substring(1));//"upper and lower right"
				}
				if((word=="right" || word=="left") && wordNext=="side") {
					AddQuadrant("U"+(word=="right" ? "R" : "L"));
					AddQuadrant("L"+(word=="right" ? "R" : "L"));
				}
				if(word=="quadrants" || (word=="full" && wordNext=="mouth")) {//"all four quadrants"
					new[] { "UR","UL","LL","LR" }.ToList().ForEach(AddQuadrant);
				}
				if(word=="both" && wordNext=="arches") {
					_hashSetAreas.Add("U");
					_hashSetAreas.Add("L");
				}
				if((word=="quadrant" || word=="quad") && i+1<listTokens.Count && listTokens[i+1].Number is int quadrantNum && quadrantNum>=1 && quadrantNum<=4) {
					AddQuadrant(new[] { "UR","UL","LL","LR" }[quadrantNum-1]);
				}
				if(word=="sextant") {
					int sextant=i+1<listTokens.Count ? listTokens[i+1].Number??0 : 0;
					int ordinal=Array.IndexOf(arrayOrdinals,GetText(listTokens,i-1))+1;
					sextant=ordinal>0 ? ordinal : sextant;
					if(sextant>=1 && sextant<=6) {
						_hashSetAreas.Add(sextant.ToString(System.Globalization.CultureInfo.InvariantCulture));
					}
				}
			}
		}

		private void AddQuadrant(string quadrant) {
			_hashSetAreas.Add(quadrant);
			_hashSetAreas.Add(quadrant.Substring(0,1));
		}

		private void ReadSurfaces(string words,List<SpokenToken> listTokens) {
			int i=0;
			int endBefore=-1;
			while(i<listTokens.Count) {
				string surfaces=SpokenDental.ReadSurfaces(listTokens,i,out int countTokens);
				string source=surfaces=="" ? "" : words.Substring(listTokens[i].Start,listTokens[i].Length);
				//"I", "a do", "mid": a word of its own unless it is written as surfaces are.
				bool isWord=countTokens==1 && source.Length<=3 && source!="" && (source=="I" || source.Any(x => char.IsLower(x)));
				if(surfaces=="" || (isWord && !new[] { "mo","mod","ob","ol","mob","mol","dob","dol" }.Contains(listTokens[i].Text,StringComparer.Ordinal))
					|| _hashSetNoSurface.Contains(GetText(listTokens,i+countTokens)))
				{
					i+=Math.Max(1,countTokens);
					continue;
				}
				surfaces=ToSaid(surfaces);
				bool isOneMore=endBefore>=0 && _listSurfaces.Count>0 && Enumerable.Range(endBefore,i-endBefore).All(x => GetText(listTokens,x)=="and" || GetText(listTokens,x)=="the")
					&& !surfaces.Any(x => _listSurfaces[_listSurfaces.Count-1].Contains(x,StringComparison.Ordinal));
				if(isOneMore) {//"mesial and distal" is one filling, "MO and DO" are two
					_listSurfaces[_listSurfaces.Count-1]+=surfaces;
				}
				else {
					_listSurfaces.Add(surfaces);
				}
				i+=countTokens;
				endBefore=i;
			}
		}

		private void ReadWorks(List<SpokenToken> listTokens) {
			int i=0;
			while(i<listTokens.Count) {
				IsExtraction|=_hashSetExtraction.Contains(listTokens[i].Text);
				List<WorkMatch> listWorkMatches=WorkWords.Match(x => x<listTokens.Count ? listTokens[x].Text : null,i);
				bool isPostOp=listTokens[i].Text=="post" && new[] { "op","operative","surgery","surgical","treatment" }.Contains(GetText(listTokens,i+1),StringComparer.Ordinal);
				if(listWorkMatches.Count==0 || isPostOp) {
					i++;
					continue;
				}
				_listWorks.AddRange(listWorkMatches.Select(x => x.Word).Where(x => !_listWorks.Contains(x)));
				i+=listWorkMatches[0].CountTokens;
			}
		}
		#endregion Read

		#region Said to be done
		private static readonly HashSet<string> _hashSetDone=NewSet("completed finished did done placed extracted delivered seated cemented inserted performed obturated");
		///<summary>Words with which it may be something else than done: a plan, a doubt, a part of it, another time or place, a correction.</summary>
		private static readonly HashSet<string> _hashSetNotDone=NewSet("plan plans planned planning need needs needed needing will would shall should could can may might must going gonna not never cannot future next "
			+"later tomorrow soon if unless until whether maybe perhaps possibly probably almost nearly partially partly want wants wanted schedule schedules scheduled recommend recommends recommended "
			+"consider discuss discussed propose proposed refer referred be or attempted attempt tried try started start began begun stopped aborted incomplete unfinished unable deferred postponed "
			+"cancelled canceled declined refused elsewhere another ago previously prior yesterday last earlier correction sorry mean meant actually scratch temporary temp provisional interim prep prepped "
			+"preparation preparations impression impressions monday tuesday wednesday thursday friday saturday sunday");
		private static readonly HashSet<string> _hashSetNone=NewSet("complication complications problem problems issue issues bleeding pain sensitivity swelling caries decay anesthetic anesthesia further more");
		private static readonly HashSet<string> _hashSetClauseWords=NewSet("and then but also so");
		private const int COUNT_AROUND=4;

		///<summary>The words say plainly that it was done: with a word of that ("completed", "placed"), and with nothing in them, or right around them in their sentence, that may make
		///it a plan, a question, a refusal or another day's. text: the dictation; listQuotes: the words' places in it; arrayOther: what else the draft took of it.</summary>
		public static bool IsSaidDone(string text,IReadOnlyList<DictationQuote> listQuotes,params string[] arrayOther) {
			if(listQuotes.Count==0 || arrayOther.Any(x => HasNotDone(SpokenDental.Tokenize(x)))) {
				return false;
			}
			bool isDone=false;
			foreach(DictationQuote dictationQuote in listQuotes) {
				int end=dictationQuote.Start+dictationQuote.Length;
				List<SpokenToken> listTokens=SpokenDental.Tokenize(text.Substring(dictationQuote.Start,dictationQuote.Length));
				if(HasNotDone(listTokens) || text.Substring(dictationQuote.Start,dictationQuote.Length).Contains('?',StringComparison.Ordinal)) {
					return false;
				}
				isDone|=listTokens.Exists(x => _hashSetDone.Contains(x.Text));
				foreach((int start,int length) in SpokenSentences.Split(text).Where(x => x.Start<end && dictationQuote.Start<x.Start+x.Length)) {
					if(start+length<text.Length && text[start+length]=='?') {
						return false;
					}
					int startBefore=Math.Min(start,dictationQuote.Start);
					string before=text.Substring(startBefore,dictationQuote.Start-startBefore);
					before=before.Substring(before.LastIndexOfAny(new[] { ',',';',':' })+1);
					string after=end>=start+length ? "" : text.Substring(end,start+length-end);
					int indexAfter=after.IndexOfAny(new[] { ',',';',':' });
					after=indexAfter<0 ? after : after.Substring(0,indexAfter);
					List<SpokenToken> listBefore=SpokenDental.Tokenize(before);
					listBefore=listBefore.Skip(listBefore.FindLastIndex(x => _hashSetClauseWords.Contains(x.Text))+1).TakeLast(COUNT_AROUND).ToList();
					List<SpokenToken> listAfter=SpokenDental.Tokenize(after).TakeWhile(x => !_hashSetClauseWords.Contains(x.Text)).Take(COUNT_AROUND).ToList();
					if(HasNotDone(listBefore) || HasNotDone(listAfter)) {
						return false;
					}
				}
			}
			return isDone;
		}

		private static bool HasNotDone(List<SpokenToken> listTokens) {
			for(int i=0;i<listTokens.Count;i++) {
				string word=listTokens[i].Text.Replace('\u2019','\'');
				if(_hashSetNotDone.Contains(word) || word.EndsWith("n't",StringComparison.Ordinal) || word.EndsWith("'ll",StringComparison.Ordinal)
					|| (word=="no" && !_hashSetNone.Contains(GetText(listTokens,i+1))))//"no, fifteen", and not "no complications"
				{
					return true;
				}
			}
			return false;
		}
		#endregion Said to be done
	}
}
