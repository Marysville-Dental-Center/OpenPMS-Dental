// Every way the words of an exam can be put together (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4; the grammar as built is in
// docs/port-notes/SCRIBE-2.md). Nothing is chosen here on likelihood: Read gives the one reading that takes in every word, or says that there are several, that the words
// need more to follow, or that there is none. A word the grammar does not know ends it for the whole sentence, because it may change the meaning ("not", "or", "except").
// What is said is patient data: nothing here logs it or puts it in an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	internal enum ConditionGrammarResult {
		///<summary>One reading takes in every word.</summary>
		Read,
		///<summary>There is one, or the beginning of one, and what follows may change it.</summary>
		Open,
		Ambiguous,
		NotUnderstood,
	}

	///<summary>One phrase, sentence or several joined. Used once.</summary>
	internal sealed class ConditionGrammar {
		///<summary>More ways than this at one place, and nothing of the sentence is read.</summary>
		private const int MAX_WAYS=600;
		private readonly ToothNumberingNomenclature _numbering;
		private readonly IReadOnlyList<ConditionWord> _listWords;
		private readonly List<SpokenToken> _listTokens;
		private readonly int _count;
		private readonly Dictionary<int,List<Chain>> _dictChains=new Dictionary<int,List<Chain>>();
		private readonly Dictionary<int,List<TeethSaid>> _dictTeeth=new Dictionary<int,List<TeethSaid>>();
		private bool _isOverflow;

		///<summary>Statements one after another, to the end of the words or to a tail that is only a beginning.</summary>
		private sealed class Chain {
			public ConditionStatement? Statement;
			public Chain? Next;
			public int TailStart=-1;

			public bool IsComplete {
				get {
					return Statement==null ? TailStart<0 : Next!.IsComplete;
				}
			}

			public List<ConditionStatement> GetStatements() {
				List<ConditionStatement> list=new List<ConditionStatement>();
				for(Chain? chain=this;chain?.Statement!=null;chain=chain.Next) {
					list.Add(chain.Statement);
				}
				return list;
			}
		}

		#region Words
		private static readonly HashSet<string> _hashSetPreps=NewSet("on","at","in");
		private static readonly HashSet<string> _hashSetArticles=NewSet("a","an","the");
		private static readonly HashSet<string> _hashSetExisting=NewSet("existing","old","previous","prior");
		private static readonly HashSet<string> _hashSetSizes=NewSet("large","small","big");
		private static readonly HashSet<string> _hashSetVerbs=NewSet("has","have","had","is","are");
		private static readonly HashSet<string> _hashSetLeads=NewSet("and","also","then","next","so","ok","okay","now");
		private static readonly HashSet<string> _hashSetMissing=NewSet("missing","absent");
		private static readonly HashSet<string> _hashSetRange=NewSet("to","through","thru","until","till");
		private static readonly string[][] _arrayLeadPhrases=Phrases("there is","there are","there's","we have","i see","the patient has","patient has","he has","she has","they have");
		private static readonly string[][] _arrayVerbPhrases=Phrases("has got","has had","have had","there is","there are","there's","we have","has","have",
			"had","is","are");
		private static readonly string[][] _arrayHere=Phrases("done here","placed here","done by us","placed by us","done in this office","placed in this office","done in our office",
			"placed in our office");
		private static readonly string[][] _arrayElsewhere=Phrases("done elsewhere","placed elsewhere","from elsewhere","done somewhere else","done at another office",
			"from another office","done by another dentist","by another dentist");
		private static readonly string[][] _arrayWatch=Phrases("watch","watching","monitor");
		///<summary>What is found. "Recession" and "mobility" are not here: a number after them is their value, not a tooth.</summary>
		private static readonly string[][] _arrayHeads=Phrases("caries","decay","cavity","lesion","fracture","fractured","broken","crack","cracked","chip","chipped","failing","failed",
			"defective","leaking","leaky","worn","loose","abscess","abscessed","periapical lesion","periapical radiolucency","radiolucency","parl","abfraction","attrition","erosion",
			"abrasion","wear","wear facet","impacted","unerupted","partially erupted","supererupted","rotated","root tip","retained root","overhang","open margin","open contact",
			"food trap","sensitivity","sensitive","stain","staining","hypoplasia","hypocalcification");
		private static readonly string[][] _arrayHeadsPlural=Phrases("cavities","lesions","fractures","cracks","chips","abscesses","abfractions","wear facets","root tips","retained roots",
			"overhangs","open margins","open contacts","food traps","stains");
		///<summary>Of these, the ones said of existing work too, with the work after them ("broken amalgam").</summary>
		private static readonly HashSet<string> _hashSetDefects=NewSet("fractured","broken","cracked","chipped","failing","failed","defective","leaking","leaky","worn","loose");
		private static readonly HashSet<string> _hashSetFindingModifiers=NewSet("incipient","early","initial","deep","large","small","moderate","severe","mild","slight","minor","extensive",
			"gross","possible","suspected","active","arrested","recurrent","secondary","carious","rampant","interproximal","cervical","subgingival","dentin","enamel","pulp","existing",
			"old","vertical","horizontal","edge","aspect","surface","surfaces","heavy","light","generalized","cusp","cusps");
		private static readonly HashSet<string> _hashSetFindingSmall=NewSet("the","a","an","on","of","with","for","is","are","has","have","into","in","at","around","under");
		private static readonly HashSet<string> _hashSetSurfaceLetters=NewSet("m","o","d","b","f","l","i");
		///<summary>What may stand between the numbers of one list of teeth.</summary>
		private static readonly HashSet<string> _hashSetBetweenTeeth=NewSet("and","to","through","thru","until","till","tooth","teeth","number","numbers","plus","minus","upper","lower",
			"maxillary","mandibular","left","right","u","l","r","ur","ul","lr","ll");
		private static readonly HashSet<string> _hashSetVocabulary=GetVocabulary();

		private static HashSet<string> NewSet(params string[] arrayWords) {
			return new HashSet<string>(arrayWords,StringComparer.Ordinal);
		}

		private static string[][] Phrases(params string[] arrayPhrases) {
			//The longest first: "there is" before "is".
			return arrayPhrases.Select(x => x.Split(' ')).OrderByDescending(x => x.Length).ToArray();
		}

		private static HashSet<string> GetVocabulary() {
			HashSet<string> hashSet=NewSet("from","of","tooth","teeth","number","numbers","letter","letters","plus","minus","upper","lower","maxillary","mandibular","left","right","u","l","r",
				"ur","ul","lr","ll","arch","arches","jaw","quadrant","quad","side","both","all","wisdom","third","molars","edentulous","completely","fully","totally","congenitally","unit",
				"units","abutment","abutments","retainer","retainers","replacing","as");
			foreach(HashSet<string> hashSetOther in new[] { _hashSetPreps,_hashSetArticles,_hashSetExisting,_hashSetSizes,_hashSetVerbs,_hashSetLeads,_hashSetMissing,_hashSetRange,
				_hashSetFindingModifiers,_hashSetFindingSmall })
			{
				hashSet.UnionWith(hashSetOther);
			}
			foreach(string[][] arrayPhrases in new[] { _arrayLeadPhrases,_arrayVerbPhrases,_arrayWatch,_arrayHeads,_arrayHeadsPlural }) {
				hashSet.UnionWith(arrayPhrases.SelectMany(x => x));
			}
			return hashSet;
		}
		#endregion Words

		public ConditionGrammar(ToothNumberingNomenclature numbering,IReadOnlyList<ConditionWord> listWords) {
			_numbering=numbering;
			_listWords=listWords;
			_listTokens=listWords.Select(x => x.Token).ToList();
			_count=listWords.Count;
		}

		///<summary>The one reading, when there is one. isFinal: nothing follows that could change it.</summary>
		public ConditionGrammarResult Read(bool isFinal,out List<ConditionStatement> listStatements) {
			listStatements=new List<ConditionStatement>();
			if(_count==0) {
				return ConditionGrammarResult.NotUnderstood;
			}
			if(_listWords.Any(x => x.IsBad) || IsToothOrTwo()) {
				return ConditionGrammarResult.Ambiguous;
			}
			List<Chain> listChains=GetChains(0);
			if(_isOverflow) {
				return ConditionGrammarResult.Ambiguous;
			}
			List<Chain> listComplete=listChains.FindAll(x => x.IsComplete);
			List<Chain> listOpen=listChains.FindAll(x => !x.IsComplete);
			if(listComplete.Count==0) {
				return listOpen.Count>0 && !isFinal ? ConditionGrammarResult.Open : ConditionGrammarResult.NotUnderstood;
			}
			List<Chain> listDistinct=Distinct(listComplete);
			if(listDistinct.Count>1 && listComplete.Select(x => string.Join("/",x.GetStatements().Select(y => y.GetSignature(isWithSurfaces:false)))).Distinct().Count()==1) {
				//"Caries on three mesial, fracture on eight": only whose surface it is differs, and the comma says. A comma between teeth says nothing of that kind.
				listDistinct=Distinct(listComplete.FindAll(x => x.GetStatements().Skip(1).All(y => IsBoundary(y.Start))));
			}
			if(listDistinct.Count!=1) {
				return ConditionGrammarResult.Ambiguous;
			}
			listStatements=listDistinct[0].GetStatements();
			if(IsNumberOfTwoTeeth(listStatements)) {
				listStatements=new List<ConditionStatement>();
				return ConditionGrammarResult.Ambiguous;
			}
			if(isFinal) {
				return ConditionGrammarResult.Read;
			}
			//"Crown on fourteen, nineteen missing" may go on "one and sixteen": crowns on 14 and 19. "Missing one, sixteen" may go on too, but what was said is whole, so only its
			//last statement may be shorter in what it may be the beginning of.
			foreach(Chain chain in listOpen) {
				List<ConditionStatement> listOther=chain.GetStatements();
				for(int i=0;i<listStatements.Count && i<listOther.Count;i++) {
					if(listOther[i].End>listStatements[i].End || (listOther[i].End<listStatements[i].End && i<listStatements.Count-1)) {
						return ConditionGrammarResult.Open;
					}
				}
			}
			return ConditionGrammarResult.Read;
		}

		private static List<Chain> Distinct(List<Chain> listChains) {
			return listChains.GroupBy(x => string.Join("/",x.GetStatements().Select(y => y.GetSignature()))).Select(x => x.First()).ToList();
		}

		///<summary>"Two fourteen": tooth 14, or 2 and 14? "Twenty", "three" after a pause: 23, or 20 and 3? They sound the same, so nothing of the sentence is read.</summary>
		private bool IsToothOrTwo() {
			if(_numbering!=ToothNumberingNomenclature.Universal) {
				return false;
			}
			for(int i=0;i+1<_count;i++) {
				ConditionWord wordNext=_listWords[i+1];
				if(_listWords[i].Token.Number==2 && wordNext.Token.Number>=10 && !wordNext.IsBoundaryBefore && !wordNext.IsHyphenBefore) {
					return true;
				}
				if(IsTensAndUnit(_listWords[i],wordNext) && !wordNext.IsCommaBefore && !wordNext.IsHyphenBefore) {
					return true;
				}
			}
			return false;
		}

		#region Part of a statement alone, for a correction
		private static readonly string[][] _arrayPartLeads=Phrases("it's on","it's","its","that's","on","at","in","the");

		///<summary>The one tooth, or list, that is all of the words ("seventeen", "it's on tooth 17"), or null.</summary>
		public TeethSaid? ReadTeethOnly(int start=0) {
			List<TeethSaid> listTeethSaid=GetTeeth(SkipPartLead(start)).FindAll(x => x.End==_count);
			return _count==0 || _isOverflow || IsToothOrTwo() || _listWords.Any(x => x.IsBad) || listTeethSaid.Count!=1 ? null : listTeethSaid[0];
		}

		///<summary>The surfaces that are all of the words, or "".</summary>
		public string ReadSurfacesOnly() {
			string surfaces=SpokenDental.ReadSurfaces(_listTokens,SkipPartLead(0),out int countTokens);
			return surfaces!="" && SkipPartLead(0)+countTokens==_count ? OrderSurfaces(surfaces) : "";
		}

		///<summary>The kind of work that is all of the words, with its surfaces when they are said, or null.</summary>
		public WorkSaid? ReadWorkOnly() {
			List<WorkSaid> listWorkSaids=GetWork(SkipPartLead(0)).FindAll(x => x.End==_count);
			return listWorkSaids.Count==1 ? listWorkSaids[0] : null;
		}

		private int SkipPartLead(int index) {
			int count=MatchAny(index,_arrayPartLeads);
			return index+count;
		}
		#endregion Part of a statement alone, for a correction

		///<summary>"Missing fifteen, thirty two has a veneer": 15, and 32 has it; or 15 and 30, and 2 has it.</summary>
		private bool IsNumberOfTwoTeeth(List<ConditionStatement> listStatements) {
			for(int i=1;i<listStatements.Count;i++) {
				TeethSaid? teethSaid=listStatements[i].Teeth;
				if(_numbering!=ToothNumberingNomenclature.Universal || teethSaid==null || teethSaid.Start!=listStatements[i].StartWords || !listStatements[i-1].IsTeethLast) {
					continue;
				}
				SpokenToken token=_listWords[teethSaid.Start].Token;
				if(token.IsNumberWord && token.Number>20 && token.Number%10!=0) {
					return true;
				}
			}
			return false;
		}

		public static bool IsTensAndUnit(ConditionWord word,ConditionWord wordNext) {
			return (word.Token.Number==20 || word.Token.Number==30) && wordNext.Token.Number>=1 && wordNext.Text.Length==1 && word.Token.Number+wordNext.Token.Number<=32;
		}

		#region Statements one after another
		private List<Chain> GetChains(int index) {
			if(_dictChains.TryGetValue(index,out List<Chain>? listKnown)) {
				return listKnown;
			}
			List<Chain> listChains=new List<Chain>();
			_dictChains[index]=listChains;
			if(index==_count) {
				listChains.Add(new Chain());
				return listChains;
			}
			HashSet<string> hashSetSeen=new HashSet<string>(StringComparer.Ordinal);
			foreach(ConditionStatement statement in GetStatements(index)) {
				if(!hashSetSeen.Add(statement.End+"/"+statement.IsTeethLast+"/"+statement.IsPrepFirst+"/"+statement.GetSignature())) {
					continue;
				}
				foreach(Chain chain in GetChains(statement.End)) {
					if(CanFollow(statement,chain) && !IsTooMany(listChains.Count)) {
						listChains.Add(new Chain { Statement=statement,Next=chain });
					}
				}
			}
			if(IsTail(index)) {
				listChains.Add(new Chain { TailStart=index });
			}
			return listChains;
		}

		private bool IsTooMany(int count) {
			_isOverflow|=count>=MAX_WAYS;
			return _isOverflow;
		}

		private bool CanFollow(ConditionStatement statement,Chain chain) {
			if(chain.Statement==null && chain.TailStart<0) {
				return true;
			}
			int start=chain.Statement==null ? chain.TailStart : chain.Statement.Start;
			//"Nineteen crown on fourteen": the "on" belongs to the crown, never to what comes after it.
			if(!statement.IsTeethLast && !IsBoundary(start) && _hashSetPreps.Contains(W(start))) {
				return false;
			}
			//"Bridge three to five, pontic four" is one bridge.
			return !statement.IsBridge || chain.Statement==null || !chain.Statement.IsBridgePart;
		}

		private bool IsBoundary(int index) {
			return _listWords[index].IsBoundaryBefore || _hashSetLeads.Contains(W(index));
		}

		///<summary>True when the words from here on may be the beginning of a statement: every one is a word of the grammar, and the first can begin one.</summary>
		private bool IsTail(int index) {
			if(_hashSetVerbs.Contains(W(index)) || W(index)=="of" || W(index)=="with" || HasTwoPlaces(index)) {
				return false;
			}
			for(int i=index;i<_count;i++) {
				ConditionWord word=_listWords[i];
				if(word.IsNumber) {
					if(word.Token.Number>99 || word.Text.Length>2) {
						return false;
					}
				}
				else if(!_hashSetVocabulary.Contains(word.Text) && !WorkWords.IsPartOfOne(word.Text) && SpokenDental.ReadSurfaces(_listTokens,i,out _)==""
					&& !(word.Text.Length==1 && word.IsUpper))
				{
					return false;
				}
			}
			return true;
		}

		///<summary>"17 and 32 existing crown on 14": a statement is of one list of teeth, so these words are not the beginning of one. A bridge names its teeth twice.</summary>
		private bool HasTwoPlaces(int index) {
			index=SkipLead(index);
			if(_listWords.Skip(index).Any(x => IsBridgePartWord(x.Text,out _) || x.Text=="bridge" || x.Text=="replacing")) {
				return false;
			}
			if(index<_count && _listWords[index].IsNumber && MatchWork(index+1).Exists(x => x.IsPlural)) {
				index++;//"two crowns on 8"
			}
			int countPlaces=0;
			bool isInPlace=false;
			for(int i=index;i<_count;i++) {
				if(_listWords[i].IsNumber) {
					countPlaces+=isInPlace ? 0 : 1;
					isInPlace=true;
				}
				else if(!_hashSetBetweenTeeth.Contains(W(i))) {
					isInPlace=false;
				}
			}
			return countPlaces>1;
		}

		private List<ConditionStatement> GetStatements(int index) {
			List<ConditionStatement> listStatements=new List<ConditionStatement>();
			int start=SkipLead(index);
			if(start>=_count) {
				return listStatements;
			}
			AddWorkFirst(listStatements,start);
			AddTeethFirst(listStatements,start);
			AddMissing(listStatements,start);
			AddEdentulous(listStatements,start);
			AddArchWork(listStatements,start);
			AddQuadrantWork(listStatements,start);
			AddBridge(listStatements,start);
			AddFinding(listStatements,start,start,new FindingState());
			foreach(ConditionStatement statement in listStatements) {
				statement.Start=index;
				statement.StartWords=start;
			}
			return listStatements;
		}
		#endregion Statements one after another

		#region Small parts
		///<summary>The word at this place, or "" past the end.</summary>
		private string W(int index) {
			return index>=0 && index<_count ? _listWords[index].Text : "";
		}

		private List<WorkMatch> MatchWork(int index) {
			return WorkWords.Match(x => x<_count ? W(x) : null,index);
		}

		private bool IsAt(int index,string[] arrayPhrase) {
			for(int i=0;i<arrayPhrase.Length;i++) {
				if(W(index+i)!=arrayPhrase[i]) {
					return false;
				}
			}
			return true;
		}

		///<summary>How many words the longest of these phrases that stands here has, or 0.</summary>
		private int MatchAny(int index,string[][] arrayPhrases) {
			string[]? arrayFound=Array.Find(arrayPhrases,x => IsAt(index,x));
			return arrayFound==null ? 0 : arrayFound.Length;
		}

		private int SkipLead(int index) {
			while(_hashSetLeads.Contains(W(index))) {
				index++;
			}
			return index+MatchAny(index,_arrayLeadPhrases);
		}

		private int Skip(int index,params HashSet<string>[] arraySets) {
			while(arraySets.Any(x => x.Contains(W(index)))) {
				index++;
			}
			return index;
		}

		private bool IsNumberWithoutPrefix(TeethSaid teethSaid) {
			return teethSaid.ListRefs.Count==1 && !teethSaid.HasPrefix && teethSaid.End-teethSaid.Start==1 && _listWords[teethSaid.Start].IsNumber;
		}

		///<summary>The surfaces from here on: each number of words that can be theirs. "Do" in small letters may be the verb.</summary>
		private List<(int End,string Surfaces,ConditionDoubt Doubt)> GetSurfaces(int index) {
			List<(int,string,ConditionDoubt)> list=new List<(int,string,ConditionDoubt)>();
			SpokenDental.ReadSurfaces(_listTokens,index,out int countTokens);
			for(int i=1;i<=countTokens;i++) {
				if(Enumerable.Range(index,i).Select(x => W(x).Length>4).Distinct().Count()>1) {
					break;//"distal", "MO": the letters are of something else
				}
				string letters=SpokenDental.ReadSurfaces(_listTokens.GetRange(0,index+i),index,out _);
				bool isVerbPossible=Enumerable.Range(index,i).Any(x => W(x)=="do" && !_listWords[x].IsUpper);
				list.Add((index+i,OrderSurfaces(letters),isVerbPossible ? ConditionDoubt.MayBePlanned : ConditionDoubt.None));
			}
			return list;
		}

		internal static string OrderSurfaces(string letters) {
			return new string("MOIDBFL".Where(x => letters.IndexOf(x)>=0).ToArray());
		}

		///<summary>True for "done here", false for "done elsewhere", null when neither is said.</summary>
		private bool? ReadHere(int index,out int end) {
			int count=MatchAny(index,_arrayHere);
			if(count>0) {
				end=index+count;
				return true;
			}
			count=MatchAny(index,_arrayElsewhere);
			end=index+count;
			return count>0 ? false : (bool?)null;
		}

		///<summary>Each area here with where it ends: "upper right quadrant", "the lower arch", "upper and lower".</summary>
		private List<(int End,List<string> ListAreas)> GetAreas(int index) {
			List<(int,List<string>)> list=new List<(int,List<string>)>();
			if(W(index)=="the") {
				index++;
			}
			if(index>=_count) {
				return list;
			}
			if(W(index)=="both" && W(index+1)=="arches") {
				list.Add((index+2,new List<string> { "U","L" }));
				return list;
			}
			string quadrant=SpokenDental.ReadQuadrant(_listTokens,index,out int countTokens);
			if(quadrant!="") {
				int end=index+countTokens;
				list.Add((end,new List<string> { quadrant }));
				if(W(end)=="quadrant" || W(end)=="quad" || W(end)=="side") {
					list.Add((end+1,new List<string> { quadrant }));
				}
				return list;
			}
			string arch=GetArch(W(index));
			if(arch=="") {
				return list;
			}
			if(W(index+1)=="and" && GetArch(W(index+2))!="" && GetArch(W(index+2))!=arch) {
				int end=index+3;
				list.Add((end,new List<string> { "U","L" }));
				if(W(end)=="arches" || W(end)=="arch") {
					list.Add((end+1,new List<string> { "U","L" }));
				}
			}
			list.Add((index+1,new List<string> { arch }));
			if(W(index+1)=="arch" || W(index+1)=="jaw") {
				list.Add((index+2,new List<string> { arch }));
			}
			return list;
		}

		private static string GetArch(string word) {
			return word=="upper" || word=="maxillary" ? "U" : (word=="lower" || word=="mandibular" ? "L" : "");
		}

		private bool IsOfOneTooth(int index) {
			return W(index)=="is" || W(index)=="has";
		}

		///<summary>False when the verb after the teeth says that they are more or fewer than these.</summary>
		private bool IsVerbFor(TeethSaid teethSaid) {
			bool isOne=teethSaid.ListTeeth.Count==1;
			return isOne ? W(teethSaid.End)!="are" && W(teethSaid.End)!="have" : !IsOfOneTooth(teethSaid.End);
		}

		private static List<string> GetTeethOfArea(string area) {
			List<string> listTeeth=Enumerable.Range(1,32).Select(x => x.ToString(CultureInfo.InvariantCulture)).ToList();
			if(area.Length==2) {
				return listTeeth.FindAll(x => Tooth.GetQuadrant(x)==area);
			}
			return listTeeth.FindAll(x => Tooth.IsMaxillary(x)==(area=="U"));
		}
		#endregion Small parts

		#region Teeth
		///<summary>Every list of teeth that begins here, of each length: which one it is follows from the sentence as a whole.</summary>
		private List<TeethSaid> GetTeeth(int index) {
			if(_dictTeeth.TryGetValue(index,out List<TeethSaid>? listKnown)) {
				return listKnown;
			}
			List<TeethSaid> listTeethSaid=new List<TeethSaid>();
			AddTeeth(listTeethSaid,index,index,new List<ToothRef>());
			listTeethSaid.RemoveAll(x => !AreLettersTeeth(x) || x.ListTeeth.Distinct().Count()!=x.ListTeeth.Count);
			_dictTeeth[index]=listTeethSaid;
			return listTeethSaid;
		}

		private void AddTeeth(List<TeethSaid> listTeethSaid,int start,int index,List<ToothRef> listRefs) {
			foreach(ToothRef toothRef in GetRefs(index,listRefs.Count==0 ? null : listRefs[listRefs.Count-1])) {
				if(IsTooMany(listTeethSaid.Count)) {
					return;
				}
				toothRef.IsJoinedByWord=W(index-1)=="and";
				if(listRefs.Count>0 && toothRef.HasPrefix && !toothRef.IsJoinedByWord && !_listWords[index].IsCommaBefore) {
					continue;//"fracture on 23 tooth 27": something else of 27
				}
				List<ToothRef> listNew=new List<ToothRef>(listRefs) { toothRef };
				listTeethSaid.Add(new TeethSaid { Start=start,End=toothRef.End,ListRefs=listNew });
				int end=toothRef.End;
				if(end>=_count) {
					continue;
				}
				int next=W(end)=="and" ? end+1 : end;
				if(next<_count && !_listWords[next].IsHyphenBefore) {
					AddTeeth(listTeethSaid,start,next,listNew);
				}
				int afterCorrection=SkipCorrection(end);
				if(afterCorrection>end && !toothRef.IsRange) {
					//"Sixteen, no, seventeen": the last one said is taken back.
					AddTeeth(listTeethSaid,start,afterCorrection,listNew.GetRange(0,listNew.Count-1));
				}
			}
		}

		///<summary>After "no,", "sorry", "correction", "I mean", "make that"; the same index when none stands here. "No" needs its comma: without one "no 17" is number 17.
		///</summary>
		private int SkipCorrection(int index) {
			int end=index;
			while(true) {
				int count=MatchAny(end,ConditionWords.ArrayCorrections);
				if(count==0 && W(end)=="no" && !_listWords[end].IsDotted && end+1<_count
					&& (_listWords[end+1].IsCommaBefore || MatchAny(end+1,ConditionWords.ArrayCorrections)>0))
				{
					count=1;
				}
				if(count==0) {
					return end;
				}
				end+=count;
			}
		}

		private List<ToothRef> GetRefs(int index,ToothRef? refBefore) {
			List<ToothRef> listRefs=new List<ToothRef>();
			if(index>=_count) {
				return listRefs;
			}
			if(refBefore==null) {
				ToothRef? refWisdom=ReadWisdomTeeth(index);
				if(refWisdom!=null) {
					listRefs.Add(refWisdom);
				}
				if(W(index)=="from") {
					return GetRefs(index+1,null).FindAll(x => x.IsRange);
				}
			}
			foreach(ToothRef toothRef in GetSingles(index,refBefore)) {
				listRefs.Add(toothRef);
				int end=toothRef.End;
				if(end>=_count) {
					continue;
				}
				bool isHyphen=_listWords[end].IsHyphenBefore;
				if(!isHyphen && !_hashSetRange.Contains(W(end))) {
					continue;
				}
				if(isHyphen && toothRef.Start>0 && _listWords[toothRef.Start].IsHyphenBefore) {
					continue;//3-4-5
				}
				if(W(end)=="to" && _numbering==ToothNumberingNomenclature.Universal && toothRef.ListTeeth[0]=="1") {
					continue;//"one to sixteen" is also how "one, two, sixteen" sounds
				}
				foreach(ToothRef refLast in GetSingles(isHyphen ? end : end+1,toothRef)) {
					if(refLast.End<_count && _listWords[refLast.End].IsHyphenBefore && _listWords[refLast.End].IsNumber) {
						continue;
					}
					List<string> listBetween=GetRange(toothRef.ListTeeth[0],refLast.ListTeeth[0]);
					if(listBetween.Count>=2) {
						listRefs.Add(new ToothRef { Start=toothRef.Start,End=refLast.End,ListTeeth=listBetween,IsRange=true,HasPrefix=toothRef.HasPrefix,IsLetter=toothRef.IsLetter,
							Quadrant=refLast.Quadrant,Doubt=toothRef.Doubt });
					}
				}
			}
			return listRefs;
		}

		///<summary>The teeth from one to the other along one arch, or none: permanent teeth or primary teeth, never both.</summary>
		private static List<string> GetRange(string toothFirst,string toothLast) {
			if(Tooth.IsPrimary(toothFirst)!=Tooth.IsPrimary(toothLast) || Tooth.IsMaxillary(toothFirst)!=Tooth.IsMaxillary(toothLast)) {
				return new List<string>();
			}
			int first=Tooth.ToOrdinal(toothFirst);
			int last=Tooth.ToOrdinal(toothLast);
			List<string> listTeeth=Enumerable.Range(Math.Min(first,last),Math.Abs(last-first)+1).Select(x => Tooth.FromOrdinal(x)).ToList();
			if(first>last) {
				listTeeth.Reverse();
			}
			return listTeeth;
		}

		///<summary>"All wisdom teeth", "all four third molars", "both lower wisdom teeth". Without "all", "both" or "four" it is not said that every one is meant.</summary>
		private ToothRef? ReadWisdomTeeth(int index) {
			int i=index;
			bool isAll=W(i)=="all";
			bool isBoth=W(i)=="both";
			if(isAll || isBoth) {
				i++;
			}
			if(i<_count && _listWords[i].Token.Number==4) {
				isAll=true;
				i++;
			}
			string arch=GetArch(W(i));
			if(arch!="") {
				i++;
			}
			bool isNamed=(W(i)=="wisdom" && W(i+1)=="teeth") || (W(i)=="third" && W(i+1)=="molars");
			if(!isNamed || (!isAll && !isBoth) || (isBoth && arch=="")) {
				return null;
			}
			List<string> listTeeth=new List<string> { "1","16","17","32" }.FindAll(x => arch=="" || Tooth.IsMaxillary(x)==(arch=="U"));
			return new ToothRef { Start=index,End=i+2,ListTeeth=listTeeth,HasPrefix=true,IsRange=true };
		}

		///<summary>One tooth at this place, in each way it can be read.</summary>
		private List<ToothRef> GetSingles(int index,ToothRef? refBefore) {
			List<ToothRef> listRefs=new List<ToothRef>();
			int i=index;
			bool isLetterNamed=false;
			if(W(i)=="tooth" || W(i)=="teeth") {
				i++;
				if(W(i)=="number" || W(i)=="numbers" || (W(i)=="no" && _listWords[i].IsDotted)) {
					i++;
				}
			}
			else if(W(i)=="number" || W(i)=="numbers") {
				i++;
			}
			else if(W(i)=="letter" || W(i)=="letters") {
				i++;
				isLetterNamed=true;
			}
			else if(W(i)=="no" && _listWords[i].IsDotted && i>0 && !_listWords[i-1].IsNumber) {
				i++;//"crown on No. 14"
			}
			bool hasPrefix=i>index;
			if(i>=_count) {
				return listRefs;
			}
			ConditionDoubt doubt=ConditionDoubt.None;
			if(!hasPrefix && refBefore==null && (W(i)=="to" || W(i)=="too") && i+1<_count && !_listWords[i+1].IsCommaBefore && (i==0 || !_listWords[i-1].IsNumber)
				&& (_numbering==ToothNumberingNomenclature.Palmer || _listWords[i+1].Token.Number>=10))
			{
				i++;
				doubt=ConditionDoubt.ToothMisheard;
			}
			if(!isLetterNamed) {
				SpokenTooth? spokenTooth=SpokenDental.ReadToothNumber(_listTokens,i,_numbering);
				if(spokenTooth!=null && IsOneNumber(i,spokenTooth.CountTokens,hasPrefix)) {
					listRefs.Add(new ToothRef { Start=index,End=i+spokenTooth.CountTokens,ListTeeth=new List<string> { spokenTooth.ToothNum },HasPrefix=hasPrefix,Doubt=doubt,
						Quadrant=GetQuadrantSaid(i) });
				}
				else if(_numbering==ToothNumberingNomenclature.Palmer && refBefore!=null && refBefore.Quadrant!="" && _listWords[i].IsNumber && W(i).Length==1
					&& Tooth.IsValidEntry(refBefore.Quadrant+W(i),_numbering))
				{
					listRefs.Add(new ToothRef { Start=index,End=i+1,ListTeeth=new List<string> { Tooth.Parse(refBefore.Quadrant+W(i),_numbering) },HasPrefix=hasPrefix,
						Quadrant=refBefore.Quadrant });
				}
			}
			SpokenTooth? spokenToothPrimary=SpokenDental.ReadPrimaryLetter(_listTokens,i,_numbering);
			bool isLetterWritten=isLetterNamed || _numbering==ToothNumberingNomenclature.Palmer || _listWords[i].IsUpper;//not the "s" of "#s 3 and 4"
			if(spokenToothPrimary!=null && doubt==ConditionDoubt.None && isLetterWritten) {
				listRefs.Add(new ToothRef { Start=index,End=i+spokenToothPrimary.CountTokens,ListTeeth=new List<string> { spokenToothPrimary.ToothNum },HasPrefix=hasPrefix,
					IsLetter=_numbering!=ToothNumberingNomenclature.Palmer });
			}
			return listRefs;
		}

		private string GetQuadrantSaid(int index) {
			return _numbering==ToothNumberingNomenclature.Palmer ? SpokenDental.ReadQuadrant(_listTokens,index,out _) : "";
		}

		///<summary>The words of one tooth's number belong together, and "to" and "for" are numbers only right after "tooth" and with no number after them.</summary>
		private bool IsOneNumber(int index,int countTokens,bool hasPrefix) {
			for(int i=index;i<index+countTokens;i++) {
				if(i>index && (_listWords[i].IsCommaBefore || _listWords[i].IsHyphenBefore)) {
					return false;
				}
				if(!SpokenDental.IsNumberByMishearing(_listTokens[i])) {
					continue;
				}
				if(!hasPrefix || (index+countTokens<_count && _listWords[index+countTokens].IsNumber)) {
					return false;
				}
			}
			return true;
		}

		///<summary>Letters are teeth after "tooth" or "teeth", in a list of letters, or alone when they are capitals that are neither a surface nor a word.</summary>
		private bool AreLettersTeeth(TeethSaid teethSaid) {
			List<ToothRef> listLetters=teethSaid.ListRefs.FindAll(x => x.IsLetter);
			if(listLetters.Count==0) {
				return true;
			}
			foreach(ToothRef toothRef in listLetters) {
				ConditionWord word=_listWords[toothRef.End-1];
				int indexRef=teethSaid.ListRefs.IndexOf(toothRef);
				if(indexRef>0 && !teethSaid.ListRefs[indexRef-1].IsLetter && !toothRef.HasPrefix && !toothRef.IsJoinedByWord && _hashSetSurfaceLetters.Contains(word.Text)) {
					return false;//"nineteen, M-O-D amalgam"
				}
				if(toothRef.HasPrefix) {
					continue;
				}
				if(!word.IsUpper || !(toothRef.Start==teethSaid.Start || word.IsCommaBefore || W(toothRef.Start-1)=="and")) {
					return false;
				}
			}
			if(teethSaid.HasPrefix) {
				return true;
			}
			if(listLetters.Count>=2) {
				return listLetters.Exists(x => !_hashSetSurfaceLetters.Contains(W(x.End-1)));
			}
			string letter=W(listLetters[0].End-1);
			return !_hashSetSurfaceLetters.Contains(letter) && (letter!="a" || (teethSaid.Start>0 && !_listWords[teethSaid.Start].IsPhraseStart));
		}
		#endregion Teeth

		#region Existing work
		///<summary>One kind of work here with its surfaces: "an existing MO amalgam", "amalgam MO", "crown".</summary>
		private List<WorkSaid> GetWork(int index) {
			List<WorkSaid> listWorkSaids=new List<WorkSaid>();
			index=Skip(index,_hashSetArticles,_hashSetExisting,_hashSetSizes);
			if(index>=_count) {
				return listWorkSaids;
			}
			List<(int End,string Surfaces,ConditionDoubt Doubt)> listBefore=GetSurfaces(index);
			listBefore.Add((index,"",ConditionDoubt.None));
			foreach((int endBefore,string surfacesBefore,ConditionDoubt doubtBefore) in listBefore) {
				foreach(WorkMatch workMatch in MatchWork(endBefore)) {
					bool isOfSurfaces=workMatch.Word.Area==WorkArea.Surfaces;
					if(!isOfSurfaces && (workMatch.Word.Area!=WorkArea.Tooth || surfacesBefore!="")) {
						continue;
					}
					int end=endBefore+workMatch.CountTokens;
					listWorkSaids.Add(new WorkSaid { Word=workMatch.Word,Surfaces=surfacesBefore,End=end,IsPlural=workMatch.IsPlural,Doubt=doubtBefore });
					if(surfacesBefore!="" || !isOfSurfaces) {
						continue;
					}
					foreach((int endAfter,string surfacesAfter,ConditionDoubt doubtAfter) in GetSurfaces(end)) {
						listWorkSaids.Add(new WorkSaid { Word=workMatch.Word,Surfaces=surfacesAfter,End=endAfter,IsPlural=workMatch.IsPlural,Doubt=doubtAfter });
					}
				}
			}
			return listWorkSaids;
		}

		///<summary>One or more kinds of work of the same tooth: "root canal and crown". With a comma alone only for what is commonly on one tooth together.</summary>
		private List<List<WorkSaid>> GetWorks(int index) {
			List<List<WorkSaid>> listLists=new List<List<WorkSaid>>();
			AddWorks(listLists,index,new List<WorkSaid>());
			return listLists;
		}

		private void AddWorks(List<List<WorkSaid>> listLists,int index,List<WorkSaid> listBefore) {
			foreach(WorkSaid workSaid in GetWork(index)) {
				if(IsTooMany(listLists.Count)) {
					return;
				}
				if(listBefore.Exists(x => x.Word==workSaid.Word && x.Surfaces==workSaid.Surfaces)) {
					continue;
				}
				bool isJoinedByWord=W(index-1)=="and" || W(index-1)=="with";
				if(listBefore.Count>0 && !isJoinedByWord && !IsTogether(listBefore[listBefore.Count-1].Word,workSaid.Word)) {
					continue;
				}
				List<WorkSaid> listNew=new List<WorkSaid>(listBefore) { workSaid };
				listLists.Add(listNew);
				if(W(workSaid.End)=="and" || W(workSaid.End)=="with") {
					AddWorks(listLists,workSaid.End+1,listNew);
				}
				else if(workSaid.End<_count && _listWords[workSaid.End].IsCommaBefore) {
					AddWorks(listLists,workSaid.End,listNew);
				}
			}
		}

		private static bool IsTogether(WorkWord wordFirst,WorkWord wordSecond) {
			bool isCrownThere=wordFirst.Key.StartsWith("Crown",StringComparison.Ordinal) || wordSecond.Key.StartsWith("Crown",StringComparison.Ordinal);
			bool isUnderFirst=IsUnderCrown(wordFirst);
			bool isUnderSecond=IsUnderCrown(wordSecond);
			return (isUnderFirst && isUnderSecond) || (isCrownThere && (isUnderFirst || isUnderSecond));
		}

		private static bool IsUnderCrown(WorkWord workWord) {
			return workWord.Key=="RootCanal" || workWord.Key=="Post" || workWord.Key=="PostCore" || workWord.Key=="Buildup";
		}

		///<summary>"Existing crown on fourteen", "root canal and crown on thirty", "MO amalgam three", "two crowns on eight and nine".</summary>
		private void AddWorkFirst(List<ConditionStatement> listStatements,int start) {
			int countSaid=0;
			int index=start;
			if(_listWords[start].Token.Number is int number && number<=16) {
				countSaid=number;
				index=start+1;
			}
			foreach(List<WorkSaid> listWorks in GetWorks(index)) {
				if(countSaid>0 && (listWorks.Count!=1 || listWorks[0].IsPlural!=countSaid>1)) {
					continue;
				}
				bool? isHere=ReadHere(listWorks[listWorks.Count-1].End,out int end);
				int beforeTeeth=_hashSetPreps.Contains(W(end)) ? end+1 : end;
				if(W(beforeTeeth)=="the") {
					beforeTeeth++;
				}
				foreach(TeethSaid teethSaid in GetTeeth(beforeTeeth)) {
					if(countSaid>0 && teethSaid.ListTeeth.Count!=countSaid) {
						continue;
					}
					AddWork(listStatements,listWorks,teethSaid,teethSaid.End,isHere,isTeethLast:true,isPrepFirst:false);
					if(teethSaid.ListTeeth.Count!=1 || listWorks.Count!=1 || listWorks[0].Surfaces!="" || listWorks[0].Word.Area!=WorkArea.Surfaces) {
						continue;
					}
					foreach((int endSurfaces,string surfaces,ConditionDoubt doubt) in GetSurfaces(teethSaid.End)) {//"amalgam on three, MO"
						List<WorkSaid> listWithSurfaces=new List<WorkSaid> { new WorkSaid { Word=listWorks[0].Word,Surfaces=surfaces,End=listWorks[0].End,Doubt=doubt } };
						AddWork(listStatements,listWithSurfaces,teethSaid,endSurfaces,isHere,isTeethLast:false,isPrepFirst:false);
					}
				}
			}
		}

		///<summary>"Fourteen has a crown", "tooth 3 MO amalgam", "on thirty there is a root canal and a crown".</summary>
		private void AddTeethFirst(List<ConditionStatement> listStatements,int start) {
			bool isPrepFirst=_hashSetPreps.Contains(W(start));
			foreach(TeethSaid teethSaid in GetTeeth(isPrepFirst ? start+1 : start)) {
				int countVerb=MatchAny(teethSaid.End,_arrayVerbPhrases);
				if(!IsVerbFor(teethSaid)) {
					continue;//"3 19 has a crown": the 3 is of something else; "implants at 19 and 30 have crowns": both have
				}
				foreach(List<WorkSaid> listWorks in GetWorks(teethSaid.End+countVerb)) {
					if(countVerb==0 && !isPrepFirst && IsNumberWithoutPrefix(teethSaid) && (listWorks[0].IsPlural || teethSaid.ListTeeth[0]=="1")) {
						continue;//"three crowns", "one crown": a count
					}
					AddWork(listStatements,listWorks,teethSaid,listWorks[listWorks.Count-1].End,null,isTeethLast:false,isPrepFirst,hasVerb:countVerb>0);
				}
			}
		}

		private void AddWork(List<ConditionStatement> listStatements,List<WorkSaid> listWorks,TeethSaid teethSaid,int end,bool? isHere,bool isTeethLast,bool isPrepFirst,
			bool hasVerb=false)
		{
			ConditionStatement statement=new ConditionStatement { Kind=ConditionKind.ExistingWork,Teeth=teethSaid,ListWorks=listWorks,End=end,IsDoneHere=isHere==true,
				IsTeethLast=isTeethLast,IsPrepFirst=isPrepFirst,HasVerb=hasVerb,Doubt=listWorks.Aggregate(teethSaid.Doubt,(x,y) => x|y.Doubt) };
			listStatements.Add(statement);
			if(isHere==null) {
				AddHere(listStatements,statement);
			}
		}

		///<summary>The same statement with the "done here" or "done elsewhere" that follows it.</summary>
		private void AddHere(List<ConditionStatement> listStatements,ConditionStatement statement) {
			bool? isHere=ReadHere(statement.End,out int end);
			if(isHere==null) {
				return;
			}
			ConditionStatement statementHere=statement.Copy();
			statementHere.End=end;
			statementHere.IsDoneHere=isHere.Value;
			statementHere.IsTeethLast=false;
			listStatements.Add(statementHere);
		}

		///<summary>"Upper denture", "lower partial replacing 18 and 19", "night guard", "upper and lower dentures".</summary>
		private void AddArchWork(List<ConditionStatement> listStatements,int start) {
			int index=Skip(start,_hashSetArticles,_hashSetExisting);
			List<(int End,List<string> ListAreas,WorkWord Word)> listFound=new List<(int,List<string>,WorkWord)>();
			//The arch before the name, also inside it: "full upper denture", "partial upper denture".
			bool isFull=W(index)=="full" || W(index)=="complete";
			bool isPartial=W(index)=="partial";
			foreach((int endArea,List<string> listAreas) in GetAreas(isFull || isPartial ? index+1 : index)) {
				foreach(WorkMatch workMatch in MatchWork(endArea).FindAll(x => IsOfArch(x.Word) && listAreas.All(y => y.Length==1))) {
					if((isFull || isPartial) && (workMatch.Word.Key!=WorkWords.DENTURE || workMatch.CountTokens!=1)) {
						continue;
					}
					listFound.Add((endArea+workMatch.CountTokens,listAreas,isPartial ? WorkWords.Find(WorkWords.PARTIAL)! : workMatch.Word));
				}
			}
			foreach(WorkMatch workMatch in MatchWork(index).FindAll(x => IsOfArch(x.Word))) {
				int end=index+workMatch.CountTokens;
				if(workMatch.Word.Area==WorkArea.Mouth) {
					listFound.Add((end,new List<string>(),workMatch.Word));
				}
				int beforeArea=_hashSetPreps.Contains(W(end)) || W(end)=="for" ? end+1 : end;
				foreach((int endArea,List<string> listAreas) in GetAreas(beforeArea)) {
					if(listAreas.All(x => x.Length==1)) {
						listFound.Add((endArea,listAreas,workMatch.Word));
					}
				}
			}
			foreach((int end,List<string> listAreas,WorkWord workWord) in listFound) {
				ConditionStatement statement=new ConditionStatement { Kind=ConditionKind.ExistingWork,ListAreas=listAreas,IsMouth=listAreas.Count==0,End=end,
					ListWorks=new List<WorkSaid> { new WorkSaid { Word=workWord,End=end } } };
				listStatements.Add(statement);
				AddHere(listStatements,statement);
				if(workWord.Key!=WorkWords.PARTIAL || W(end)!="replacing" || listAreas.Count!=1) {
					continue;
				}
				foreach(TeethSaid teethSaid in GetTeeth(end+1)) {
					if(teethSaid.ListTeeth.TrueForAll(x => Tooth.IsMaxillary(x)==(listAreas[0]=="U"))) {
						ConditionStatement statementTeeth=statement.Copy();
						statementTeeth.End=teethSaid.End;
						statementTeeth.ListTeethReplaced=teethSaid.ListTeeth;
						statementTeeth.Doubt=teethSaid.Doubt;
						statementTeeth.IsTeethLast=true;
						listStatements.Add(statementTeeth);
					}
				}
			}
		}

		private static bool IsOfArch(WorkWord workWord) {
			return workWord.Area==WorkArea.Arch || workWord.Area==WorkArea.Mouth;
		}

		///<summary>"Scaling and root planing upper right and lower right".</summary>
		private void AddQuadrantWork(List<ConditionStatement> listStatements,int start) {
			int index=Skip(start,_hashSetExisting);
			foreach(WorkMatch workMatch in MatchWork(index).FindAll(x => x.Word.Area==WorkArea.Quadrant)) {
				int end=index+workMatch.CountTokens;
				int beforeArea=_hashSetPreps.Contains(W(end)) ? end+1 : end;
				AddQuadrants(listStatements,new WorkSaid { Word=workMatch.Word,End=end },beforeArea,new List<string>());
			}
		}

		private void AddQuadrants(List<ConditionStatement> listStatements,WorkSaid workSaid,int index,List<string> listBefore) {
			foreach((int end,List<string> listAreas) in GetAreas(index)) {
				if(listAreas[0].Length!=2 || listBefore.Contains(listAreas[0])) {
					continue;
				}
				List<string> listNew=new List<string>(listBefore) { listAreas[0] };
				ConditionStatement statement=new ConditionStatement { Kind=ConditionKind.ExistingWork,ListAreas=listNew,ListWorks=new List<WorkSaid> { workSaid },End=end };
				listStatements.Add(statement);
				AddHere(listStatements,statement);
				AddQuadrants(listStatements,workSaid,W(end)=="and" ? end+1 : end,listNew);
			}
		}
		#endregion Existing work

		#region Bridges
		///<summary>"Three unit bridge from three to five with pontic on four", "bridge with abutments 3 and 5 and pontic 4", "three to five is a bridge, four is the pontic".
		///Who the pontics are is never worked out from the teeth alone.</summary>
		private void AddBridge(List<ConditionStatement> listStatements,int start) {
			if(ReadBridgeWord(start,out int end,out BridgeSaid bridgeSaid)) {
				AddBridgeParts(listStatements,end,null,bridgeSaid,new List<string>(),new List<string>());
				int beforeTeeth=_hashSetPreps.Contains(W(end)) ? end+1 : end;
				foreach(TeethSaid teethSaid in GetTeeth(beforeTeeth)) {
					AddBridgeParts(listStatements,teethSaid.End,teethSaid,bridgeSaid,new List<string>(),new List<string>());
				}
			}
			foreach(TeethSaid teethSaid in GetTeeth(start)) {
				int countVerb=MatchAny(teethSaid.End,_arrayVerbPhrases);
				if(ReadBridgeWord(teethSaid.End+countVerb,out end,out bridgeSaid)) {
					AddBridgeParts(listStatements,end,teethSaid,bridgeSaid,new List<string>(),new List<string>());
				}
			}
		}

		private struct BridgeSaid {
			///<summary>0 when it was not said.</summary>
			public int CountUnits;
			public BridgeMaterial Material;
		}

		///<summary>"Three unit PFM bridge", "zirconia three unit bridge", "existing bridge". The material is said once, or not at all.</summary>
		private bool ReadBridgeWord(int index,out int end,out BridgeSaid bridgeSaid) {
			bridgeSaid=new BridgeSaid();
			index=Skip(index,_hashSetArticles,_hashSetExisting);
			index=SkipMaterial(index,ref bridgeSaid);
			if(index+1<_count && _listWords[index].Token.Number is int number && (W(index+1)=="unit" || W(index+1)=="units")) {
				bridgeSaid.CountUnits=number;
				index=Skip(index+2,_hashSetExisting);
			}
			if(bridgeSaid.Material==BridgeMaterial.NotSaid) {
				index=SkipMaterial(index,ref bridgeSaid);
			}
			if(W(index)=="fixed") {
				index++;
			}
			if(bridgeSaid.Material==BridgeMaterial.NotSaid) {
				index=SkipMaterial(index,ref bridgeSaid);
			}
			end=index+1;
			return W(index)=="bridge";
		}

		private int SkipMaterial(int index,ref BridgeSaid bridgeSaid) {
			bridgeSaid.Material=WorkWords.MatchMaterial(x => x<_count ? W(x) : null,index,out int countTokens);
			return index+countTokens;
		}

		private void AddBridgeParts(List<ConditionStatement> listStatements,int index,TeethSaid? teethSaid,BridgeSaid bridgeSaid,List<string> listPontics,List<string> listAbutments) {
			AddBridgeStatement(listStatements,index,teethSaid,bridgeSaid,listPontics,listAbutments);
			if((listPontics.Count>0 && listAbutments.Count>0) || IsTooMany(listStatements.Count)) {
				return;
			}
			int next=index;
			while(W(next)=="and" || W(next)=="with") {
				next++;
			}
			next=Skip(next,_hashSetArticles);
			if(IsBridgePartWord(W(next),out bool isPontic)) {//"pontic on four"
				if(isPontic ? listPontics.Count>0 : listAbutments.Count>0) {
					return;
				}
				int beforeTeeth=next+1;
				if(_hashSetPreps.Contains(W(beforeTeeth)) || W(beforeTeeth)=="is" || W(beforeTeeth)=="are") {
					beforeTeeth++;
				}
				foreach(TeethSaid teethPart in GetTeeth(beforeTeeth)) {
					AddBridgeParts(listStatements,teethPart.End,teethSaid,bridgeSaid,isPontic ? teethPart.ListTeeth : listPontics,isPontic ? listAbutments : teethPart.ListTeeth);
				}
				return;
			}
			foreach(TeethSaid teethPart in GetTeeth(next)) {//"four is the pontic"
				int part=teethPart.End;
				if(W(part)=="is" || W(part)=="are" || W(part)=="as") {
					part++;
				}
				part=Skip(part,_hashSetArticles);
				if(!IsBridgePartWord(W(part),out isPontic) || (isPontic ? listPontics.Count>0 : listAbutments.Count>0)) {
					continue;
				}
				AddBridgeParts(listStatements,part+1,teethSaid,bridgeSaid,isPontic ? teethPart.ListTeeth : listPontics,isPontic ? listAbutments : teethPart.ListTeeth);
			}
		}

		///<summary>A bridge has every tooth from its first to its last: "abutments 28 and 30 and pontic 20" was heard wrongly.</summary>
		private static bool IsInARow(List<string> listTeeth) {
			List<int> listPlaces=listTeeth.ConvertAll(x => Tooth.ToInt(x));
			return listPlaces.Max()-listPlaces.Min()==listPlaces.Count-1;
		}

		private static bool IsBridgePartWord(string word,out bool isPontic) {
			isPontic=word=="pontic" || word=="pontics";
			return isPontic || word=="abutment" || word=="abutments" || word=="retainer" || word=="retainers";
		}

		private void AddBridgeStatement(List<ConditionStatement> listStatements,int end,TeethSaid? teethSaid,BridgeSaid bridgeSaid,List<string> listPontics,List<string> listAbutments) {
			List<string> listTeeth=teethSaid==null ? listAbutments.Concat(listPontics).ToList() : teethSaid.ListTeeth;
			List<string> listParts=listPontics.Concat(listAbutments).ToList();
			if(listTeeth.Count<2 || listTeeth.Distinct().Count()!=listTeeth.Count || (bridgeSaid.CountUnits>0 && listTeeth.Count!=bridgeSaid.CountUnits)
				|| (teethSaid==null && (listPontics.Count==0 || listAbutments.Count==0))
				|| listTeeth.Exists(x => Tooth.IsMaxillary(x)!=Tooth.IsMaxillary(listTeeth[0])))
			{
				return;
			}
			if(listParts.Exists(x => !listTeeth.Contains(x)) || listParts.Distinct().Count()!=listParts.Count
				|| (listPontics.Count>0 && listAbutments.Count>0 && listParts.Count!=listTeeth.Count)
				|| (listParts.Count==listTeeth.Count && (listPontics.Count==0 || listAbutments.Count==0)))//a bridge has both
			{
				return;
			}
			Dictionary<string,BridgeRole> dictRoles=new Dictionary<string,BridgeRole>(StringComparer.Ordinal);
			foreach(string toothNum in listTeeth) {
				bool isPontic=listPontics.Count>0 ? listPontics.Contains(toothNum) : !listAbutments.Contains(toothNum);
				dictRoles[toothNum]=listParts.Count==0 ? BridgeRole.NotSaid : (isPontic ? BridgeRole.Pontic : BridgeRole.Abutment);
			}
			TeethSaid teethAll=teethSaid??new TeethSaid { Start=end,End=end,ListRefs=listTeeth.ConvertAll(x => new ToothRef { Start=end,End=end,ListTeeth=new List<string> { x },
				IsRange=true }) };
			ConditionStatement statement=new ConditionStatement { Kind=ConditionKind.ExistingWork,Teeth=teethAll,DictRoles=dictRoles,End=end,
				ListWorks=new List<WorkSaid> { new WorkSaid { Word=WorkWords.GetBridgePart(bridgeSaid.Material,BridgeRole.NotSaid),End=end } },
				Doubt=teethAll.Doubt|(listParts.Count==0 ? ConditionDoubt.PonticsNotSaid : ConditionDoubt.None)|(IsInARow(listTeeth) ? ConditionDoubt.None : ConditionDoubt.ToothMisheard) };
			listStatements.Add(statement);
			AddHere(listStatements,statement);
		}
		#endregion Bridges

		#region Missing teeth
		///<summary>"Missing one, sixteen and thirty-two", "nineteen is missing", "missing all lower teeth".</summary>
		private void AddMissing(List<ConditionStatement> listStatements,int start) {
			int index=W(start)=="congenitally" ? start+1 : start;
			if(_hashSetMissing.Contains(W(index))) {
				index++;
				if((W(index)=="teeth" || W(index)=="tooth") && (W(index+1)=="are" || W(index+1)=="is")) {
					index+=2;
				}
				if(W(index)=="all" && GetArch(W(index+1))!="" && W(index+2)=="teeth") {
					AddMissingArea(listStatements,new List<string> { GetArch(W(index+1)) },index+3);
				}
				foreach(TeethSaid teethSaid in GetTeeth(index)) {
					listStatements.Add(new ConditionStatement { Kind=ConditionKind.MissingTooth,Teeth=teethSaid,End=teethSaid.End,IsTeethLast=true,Doubt=teethSaid.Doubt });
				}
				return;
			}
			if(W(start)=="all" && GetArch(W(start+1))!="" && W(start+2)=="teeth") {
				int end=W(start+3)=="are" ? start+4 : start+3;
				if(_hashSetMissing.Contains(W(end))) {
					AddMissingArea(listStatements,new List<string> { GetArch(W(start+1)) },end+1);
				}
			}
			foreach(TeethSaid teethSaid in GetTeeth(start)) {
				int end=teethSaid.End;
				bool hasVerb=W(end)=="is" || W(end)=="are";
				if(hasVerb) {
					end++;
				}
				if(W(end)=="congenitally") {
					end++;
				}
				if(!_hashSetMissing.Contains(W(end)) || !IsVerbFor(teethSaid)) {
					continue;
				}
				ConditionDoubt doubt=teethSaid.Doubt;
				if(!hasVerb && IsNumberWithoutPrefix(teethSaid) && _listWords[teethSaid.Start].Token.Number<=8 && _numbering==ToothNumberingNomenclature.Universal) {
					if(teethSaid.ListTeeth[0]=="1") {
						continue;//"one missing"
					}
					doubt|=ConditionDoubt.MayBeCount;
				}
				listStatements.Add(new ConditionStatement { Kind=ConditionKind.MissingTooth,Teeth=teethSaid,End=end+1,HasVerb=hasVerb,Doubt=doubt });
			}
		}

		private static void AddMissingArea(List<ConditionStatement> listStatements,List<string> listAreas,int end) {
			listStatements.Add(new ConditionStatement { Kind=ConditionKind.MissingTooth,ListAreas=listAreas,End=end });
		}

		///<summary>"Edentulous upper arch", "lower right quadrant is edentulous", "completely edentulous".</summary>
		private void AddEdentulous(List<ConditionStatement> listStatements,int start) {
			int index=SkipWhole(start);
			if(W(index)=="edentulous") {
				if(index>start) {
					AddMissingArea(listStatements,new List<string> { "U","L" },index+1);
				}
				int beforeArea=_hashSetPreps.Contains(W(index+1)) ? index+2 : index+1;
				foreach((int end,List<string> listAreas) in GetAreas(beforeArea)) {
					AddMissingArea(listStatements,listAreas,end);
				}
				return;
			}
			foreach((int end,List<string> listAreas) in GetAreas(start)) {
				int next=SkipWhole(W(end)=="is" || W(end)=="are" ? end+1 : end);
				if(W(next)=="edentulous") {
					AddMissingArea(listStatements,listAreas,next+1);
				}
			}
		}

		private int SkipWhole(int index) {
			return W(index)=="completely" || W(index)=="fully" || W(index)=="totally" ? index+1 : index;
		}

		///<summary>The teeth of a statement of missing teeth: named, or all of its areas.</summary>
		public static List<string> GetMissingTeeth(ConditionStatement statement) {
			return statement.Teeth!=null ? statement.Teeth.ListTeeth : statement.ListAreas.SelectMany(x => GetTeethOfArea(x)).ToList();
		}
		#endregion Missing teeth

		#region Findings
		private enum FindingPart {
			None,
			Watch,
			Head,
			Defect,
			Modifier,
			Surfaces,
			Place,
			Work,
			Small,
		}

		private struct FindingState {
			public bool HasHead;
			///<summary>"Watch" is all that was said of it so far.</summary>
			public bool IsWatchOnly;
			public TeethSaid? Teeth;
			public List<string>? ListAreas;
			public bool IsMouth;
			public string? Surfaces;
			public FindingPart Last;
			public FindingPart LastButSmall;
			public ConditionDoubt Doubt;
			public bool IsPrepFirst;
			public int CountSmall;

			public bool HasPlace {
				get {
					return Teeth!=null || ListAreas!=null || IsMouth;
				}
			}
		}

		///<summary>What was found, in any order: what it is, one place and its surfaces ("three mesial caries", "watch nineteen, incipient caries on the occlusal", "broken MO
		///amalgam on three"). The words themselves are kept; only the place and the surfaces are read out of them.</summary>
		private void AddFinding(List<ConditionStatement> listStatements,int start,int index,FindingState state) {
			if(IsTooMany(listStatements.Count)) {
				return;
			}
			if(state.HasHead && state.HasPlace && state.Last!=FindingPart.Small) {
				listStatements.Add(new ConditionStatement { Kind=ConditionKind.Finding,Teeth=state.Teeth,ListAreas=state.ListAreas??new List<string>(),
					IsMouth=state.IsMouth && state.Teeth==null && state.ListAreas==null,Surfaces=state.Surfaces??"",End=index,Doubt=state.Doubt,IsPrepFirst=state.IsPrepFirst,
					IsTeethLast=state.Last==FindingPart.Place });
			}
			if(index>=_count) {
				return;
			}
			string word=W(index);
			bool isOfOtherTooth=state.Last==FindingPart.Place && state.Teeth!=null && !IsVerbFor(state.Teeth);
			if(_hashSetFindingSmall.Contains(word) && state.CountSmall<3 && !isOfOtherTooth) {
				FindingState stateNew=state;
				stateNew.Last=FindingPart.Small;
				stateNew.CountSmall++;
				stateNew.IsPrepFirst|=index==start && _hashSetPreps.Contains(word);
				AddFinding(listStatements,start,index+1,stateNew);
			}
			if(word=="and" && state.Last==FindingPart.Head && MatchHead(index+1,out _,out _)>0) {
				FindingState stateNew=state;
				stateNew.Last=FindingPart.Small;
				AddFinding(listStatements,start,index+1,stateNew);
			}
			int countWatch=MatchAny(index,_arrayWatch);
			if(countWatch>0 && !state.HasHead) {
				FindingState stateNew=Next(state,FindingPart.Watch);
				stateNew.HasHead=true;
				stateNew.IsWatchOnly=true;
				AddFinding(listStatements,start,index+countWatch,stateNew);
			}
			int countHead=MatchHead(index,out bool isDefect,out bool isPlural);
			if(countHead>0 && (!state.HasHead || state.IsWatchOnly || W(index-1)=="and") && !IsCount(state,index,isPlural)) {
				FindingState stateNew=Next(state,isDefect ? FindingPart.Defect : FindingPart.Head);
				stateNew.HasHead=true;
				stateNew.IsWatchOnly=false;
				AddFinding(listStatements,start,index+countHead,stateNew);
			}
			if(_hashSetFindingModifiers.Contains(word)) {
				FindingState stateNew=Next(state,state.LastButSmall==FindingPart.Defect ? FindingPart.Defect : FindingPart.Modifier);
				stateNew.IsMouth|=word=="generalized" && !state.HasPlace;
				AddFinding(listStatements,start,index+1,stateNew);
			}
			if(state.Surfaces==null && (state.Teeth==null || state.Teeth.ListTeeth.Count==1) && state.ListAreas==null) {
				foreach((int end,string surfaces,ConditionDoubt _) in GetSurfaces(index)) {
					FindingState stateNew=Next(state,state.LastButSmall==FindingPart.Defect ? FindingPart.Defect : FindingPart.Surfaces);
					stateNew.Surfaces=surfaces;
					AddFinding(listStatements,start,end,stateNew);
				}
			}
			AddFindingWork(listStatements,start,index,state);
			if(state.HasPlace) {
				return;
			}
			foreach(TeethSaid teethSaid in GetTeeth(index)) {
				FindingState stateNew=Next(state,FindingPart.Place);
				stateNew.Teeth=teethSaid;
				stateNew.Doubt|=teethSaid.Doubt;
				AddFinding(listStatements,start,teethSaid.End,stateNew);
			}
			if(state.Surfaces!=null) {
				return;
			}
			foreach((int end,List<string> listAreas) in GetAreas(index)) {
				if(listAreas[0].Length==1 && !W(end-1).StartsWith("arch",StringComparison.Ordinal) && W(end-1)!="jaw") {
					continue;//"watch upper" may go on "left six"
				}
				if(_numbering==ToothNumberingNomenclature.Palmer && listAreas[0].Length==2 && W(end-1)!="quadrant" && W(end-1)!="quad" && W(end-1)!="side") {
					continue;//"watch upper left" may go on "six"
				}
				FindingState stateNew=Next(state,FindingPart.Place);
				stateNew.ListAreas=listAreas;
				AddFinding(listStatements,start,end,stateNew);
			}
		}

		///<summary>The work a finding is about: "broken amalgam", "decay under the crown", "watch the crown". Never work on its own, which would be a second thing said.
		///</summary>
		private void AddFindingWork(List<ConditionStatement> listStatements,int start,int index,FindingState state) {
			bool isAround=state.LastButSmall==FindingPart.Head && state.Last==FindingPart.Small
				&& Enumerable.Range(start,index-start).Any(x => W(x)=="under" || W(x)=="around");
			if(!isAround && state.LastButSmall!=FindingPart.Defect && state.LastButSmall!=FindingPart.Watch) {
				return;
			}
			foreach(WorkMatch workMatch in MatchWork(index)) {
				AddFinding(listStatements,start,index+workMatch.CountTokens,Next(state,FindingPart.Work));
			}
		}

		private static FindingState Next(FindingState state,FindingPart findingPart) {
			state.Last=findingPart;
			state.LastButSmall=findingPart;
			state.CountSmall=0;
			return state;
		}

		private int MatchHead(int index,out bool isDefect,out bool isPlural) {
			int countPlural=MatchAny(index,_arrayHeadsPlural);
			isPlural=countPlural>0;
			isDefect=!isPlural && _hashSetDefects.Contains(W(index));
			return isPlural ? countPlural : MatchAny(index,_arrayHeads);
		}

		///<summary>"Two cavities", "one fracture": how many, not which tooth.</summary>
		private bool IsCount(FindingState state,int index,bool isPlural) {
			return state.Teeth!=null && state.Last==FindingPart.Place && state.Teeth.End==index && IsNumberWithoutPrefix(state.Teeth) && !state.IsPrepFirst
				&& (isPlural || state.Teeth.ListTeeth[0]=="1");
		}
		#endregion Findings
	}
}
