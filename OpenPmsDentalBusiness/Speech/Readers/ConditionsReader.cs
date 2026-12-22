// Turns an exam a dentist calls out, already transcribed to text, into items for the tooth chart: missing teeth, existing work and findings (SCRIBE-2;
// docs/specs/scribe-structured-entry.md, section 4; the grammar as built is in docs/port-notes/SCRIBE-2.md). Live phrases one by one, or a whole transcript.
//
// The rule everything here follows: a wrong item on a patient's chart is far worse than one not read. So
// - a sentence is read whole or not at all, and only when there is exactly one way to read it;
// - what is only the beginning of a statement waits for what follows, and is given back when nothing completes it;
// - an item whose words may mean something else because of what was said beside it is given with its doubt, and is not ticked;
// - nothing is guessed: not a tooth, a surface, a kind of work, nor which teeth of a bridge are the pontics.
// What is said is patient data: it is in the answers and in Text and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>Reads one exam of one patient. Not thread safe: use it from the window's thread.</summary>
	public sealed class ConditionsReader {
		private const int MAX_HELD=4;
		private const int MAX_WORDS_HELD=40;
		///<summary>Longer than any sentence said in one breath: not read.</summary>
		private const int MAX_WORDS=60;
		private const int MAX_HISTORY=200;
		private static readonly string[][] _arrayUndo=Split("undo","undo that","scratch that","strike that","delete that","cancel that","take that back","never mind","nevermind");
		private static readonly string[][] _arrayStop=Split("stop","stop listening");
		private static readonly HashSet<string> _hashSetTreatment=new HashSet<string>(StringComparer.Ordinal) { "plan","plans","planned","planning","need","needs","needed","needing",
			"recommend","recommends","recommended","recommending","replace","replaces","replaced","replacement","redo","schedule","scheduled","propose","proposed","prep","prepped",
			"extract","extracted","extraction","extractions","completed","finished","today","tomorrow","will","should","would","could","going","gonna","want","wants","wanted","treat",
			"treated","treatment","tx","place","placed","places","start","started","seat","seated","deliver","delivered","cement","cemented","restore","restored","consider","considering",
			"did","done","let's","lets","we'll","i'll","visit","priority" };
		///<summary>After "done" and "placed": where, which makes it existing work.</summary>
		private static readonly HashSet<string> _hashSetWhere=new HashSet<string>(StringComparer.Ordinal) { "here","elsewhere","somewhere","by","in","at" };
		///<summary>Words that go on with the sentence before.</summary>
		private static readonly HashSet<string> _hashSetGoesOn=new HashSet<string>(StringComparer.Ordinal) { "is","are","was","were","has","have","had","not","or","but","with","without",
			"that","which","except","isn't","doesn't","for","of" };

		private readonly ToothNumberingNomenclature _numbering;
		private readonly StringBuilder _stringBuilderText=new StringBuilder();
		private readonly Dictionary<int,SpokenCondition> _dictItems=new Dictionary<int,SpokenCondition>();
		private readonly List<Change> _listHistory=new List<Change>();
		private List<ConditionUnit> _listHeld=new List<ConditionUnit>();
		private LastRead? _last;
		private int _idLast;
		private int _statementNumLast;
		private int _phraseNum;
		private int _unitNum;
		///<summary>For the first statement of what is read next.</summary>
		private ConditionDoubt _doubtNextFirst;
		///<summary>For everything of what is read next.</summary>
		private ConditionDoubt _doubtNextAll;
		///<summary>"We'll plan a": what comes next is treatment too.</summary>
		private bool _isTreatmentOpen;
		///<summary>"No." was all that was said.</summary>
		private bool _isCorrectionOpen;

		///<summary>What one sentence changed, to take it back.</summary>
		private sealed class Change {
			public int PhraseNum;
			public int UnitNum;
			public List<int> ListIdsAdded=new List<int>();
			///<summary>As they were, both the changed and the removed.</summary>
			public List<SpokenCondition> ListBefore=new List<SpokenCondition>();
		}

		///<summary>The sentence read last, for what goes on with it and what corrects it.</summary>
		private sealed class LastRead {
			public List<ConditionWord> ListWords=new List<ConditionWord>();
			public List<ConditionStatement> ListStatements=new List<ConditionStatement>();
			///<summary>The Ids of each statement's items.</summary>
			public List<List<int>> ListIds=new List<List<int>>();
			///<summary>False after a correction: its words no longer say what its items do.</summary>
			public bool CanGoOn=true;
			///<summary>Its phrase ended in a comma: the list goes on.</summary>
			public bool IsCommaLast;

			public ConditionStatement Statement {
				get {
					return ListStatements[ListStatements.Count-1];
				}
			}

			public List<int> Ids {
				get {
					return ListIds[ListIds.Count-1];
				}
			}
		}

		private static string[][] Split(params string[] arrayPhrases) {
			return arrayPhrases.Select(x => x.Split(' ')).OrderByDescending(x => x.Length).ToArray();
		}

		///<summary>The numbering is the practice's (PrefName.UseInternationalToothNumbers), passed in so that nothing here reads a preference.</summary>
		public ConditionsReader(ToothNumberingNomenclature numbering) {
			_numbering=numbering;
		}

		///<summary>Everything given to read so far: Start and Length of an item or of words not read are places in it.</summary>
		public string Text {
			get {
				return _stringBuilderText.ToString();
			}
		}

		#region Public methods
		///<summary>An answer of the PhraseQueue. That it was joined from phrases said one after another (IsJoined) makes no difference: the grammar never takes two words for
		///one thing because no pause was between them.</summary>
		public ConditionReading Read(PhraseHeard phraseHeard) {
			if(phraseHeard==null) {
				throw new ArgumentNullException(nameof(phraseHeard));
			}
			return phraseHeard.IsLost ? Lost() : Read(phraseHeard.Text);
		}

		///<summary>Reads one live phrase. Text without a word is a phrase lost.</summary>
		public ConditionReading Read(string? text) {
			string words=(text??"").Trim();
			if(SpokenDental.IsSilence(words)) {
				return Lost();
			}
			ConditionReading reading=new ConditionReading();
			_phraseNum++;
			ReadUnits(words,reading,isPhrase:true);
			return Close(reading);
		}

		///<summary>Reads a whole recording, to its end.</summary>
		public ConditionReading ReadTranscript(string? text) {
			ConditionReading reading=new ConditionReading();
			ReadUnits(text??"",reading,isPhrase:false);
			Finish(reading);
			return Close(reading);
		}

		///<summary>A phrase was lost: no text will come for it. What waited for it is given back, and what comes next is doubted: the lost words may have been "plan".
		///</summary>
		public ConditionReading Lost() {
			ConditionReading reading=new ConditionReading();
			_phraseNum++;
			DoubtOpenEnd(reading);
			DropHeld(reading,_listHeld.Count);
			reading.ListNotRead.Add(new WordsNotRead(ConditionNotReadReason.Lost,"",_stringBuilderText.Length));
			_doubtNextAll|=ConditionDoubt.AfterLostPhrase;
			Forget();
			return Close(reading);
		}

		///<summary>Nothing more will be said, or it has been quiet for a while: what waits is read as it stands, or given back. Call it when the mode ends, and after some
		///seconds of quiet (the last tooth of a list waits for what may follow).</summary>
		public ConditionReading Finish() {
			ConditionReading reading=new ConditionReading();
			Finish(reading);
			return Close(reading);
		}

		///<summary>What is said next does not go on with what was said before: the microphone is opened again, or a recording is read. What waits is read as it stands, or given
		///back. The items stay, and "undo" still takes them back.</summary>
		public ConditionReading StartAnew() {
			ConditionReading reading=new ConditionReading();
			Finish(reading);
			Forget();
			_doubtNextFirst=ConditionDoubt.None;
			_doubtNextAll=ConditionDoubt.None;
			return Close(reading);
		}

		///<summary>Another patient: nothing before counts.</summary>
		public void Reset() {
			_stringBuilderText.Clear();
			_dictItems.Clear();
			_listHistory.Clear();
			_listHeld.Clear();
			Forget();
			_doubtNextFirst=ConditionDoubt.None;
			_doubtNextAll=ConditionDoubt.None;
			_idLast=0;
			_statementNumLast=0;
		}
		#endregion Public methods

		#region Sentences
		private void ReadUnits(string text,ConditionReading reading,bool isPhrase) {
			if(_stringBuilderText.Length>0) {
				_stringBuilderText.Append('\n');
			}
			int offset=_stringBuilderText.Length;
			_stringBuilderText.Append(text);
			bool isFirst=true;
			foreach(ConditionUnit unit in ConditionWords.Split(text,offset)) {
				if(!isPhrase) {
					_phraseNum++;//"Undo" in a recording takes back a sentence.
				}
				_unitNum++;
				unit.PhraseNum=_phraseNum;
				ReadUnit(unit,reading,isFirst || !isPhrase);
				isFirst=false;
			}
		}

		private ConditionReading Close(ConditionReading reading) {
			reading.WordsHeld=string.Join(" ",_listHeld.Select(x => x.Raw));
			return reading;
		}

		private void Forget() {
			_last=null;
			_isTreatmentOpen=false;
			_isCorrectionOpen=false;
		}

		private void ReadUnit(ConditionUnit unit,ConditionReading reading,bool isFirstOfPhrase) {
			int countUndo=StartsWith(unit.ListWords,_arrayUndo);
			if(countUndo>0) {
				Undo(reading,isFirstOfPhrase);
				if(countUndo==unit.ListWords.Count) {
					return;
				}
				unit=Cut(unit,countUndo);//"scratch that, crown on fifteen"
			}
			int countWords=unit.ListWords.Count;
			if(StartsWith(unit.ListWords,_arrayStop)==countWords) {
				reading.IsStop=true;
				Finish(reading);
				return;
			}
			if(Array.Exists(_arrayUndo,x => countWords>x.Length && x.SequenceEqual(unit.ListWords.Skip(countWords-x.Length).Select(y => y.Text)))) {
				//"Crown on fourteen, scratch that": said and taken back in one breath. What waited before it was not taken back.
				DropHeld(reading,_listHeld.Count);
				reading.IsUndone=true;
				Forget();
				return;
			}
			if(unit.IsQuestion || countWords>MAX_WORDS) {
				DropHeld(reading,_listHeld.Count);
				GiveBack(reading,unit,unit.IsQuestion ? ConditionNotReadReason.Question : ConditionNotReadReason.NotUnderstood);
				return;
			}
			if(IsTreatment(unit)) {
				ReadTreatment(reading,unit);
				return;
			}
			if(_isTreatmentOpen) {
				_isTreatmentOpen=false;
				string word=unit.ListWords[0].Text;
				if(word!="existing" && word!="missing") {
					DropHeld(reading,_listHeld.Count);
					GiveBack(reading,unit,ConditionNotReadReason.Treatment);
					return;
				}
				_doubtNextFirst|=ConditionDoubt.MayBePlanned;
			}
			if(ReadCorrection(reading,unit)) {
				return;
			}
			ReadStatements(reading,unit);
		}

		private static int StartsWith(List<ConditionWord> listWords,string[][] arrayPhrases) {
			string[]? arrayFound=Array.Find(arrayPhrases,x => x.Length<=listWords.Count && x.SequenceEqual(listWords.Take(x.Length).Select(y => y.Text)));
			return arrayFound==null ? 0 : arrayFound.Length;
		}

		///<summary>The unit from this word on.</summary>
		private ConditionUnit Cut(ConditionUnit unit,int countWords) {
			ConditionUnit unitNew=new ConditionUnit { ListWords=unit.ListWords.GetRange(countWords,unit.ListWords.Count-countWords),IsQuestion=unit.IsQuestion,IsPhraseEnd=unit.IsPhraseEnd,
				PhraseNum=unit.PhraseNum };
			if(unitNew.ListWords.Count>0) {
				unitNew.Start=unitNew.ListWords[0].Start;
				unitNew.Raw=unit.Raw.Substring(unitNew.Start-unit.Start);
			}
			return unitNew;
		}

		///<summary>Words not read. In what follows a pause they may still belong to the next phrase ("she has always had a", "crown on fourteen"), so that is doubted.</summary>
		private void GiveBack(ConditionReading reading,ConditionUnit unit,ConditionNotReadReason reason) {
			reading.ListNotRead.Add(new WordsNotRead(reason,unit.Raw,unit.Start));
			DoubtOpenEnd(reading);
			_listHistory.Add(new Change { PhraseNum=_phraseNum,UnitNum=_unitNum });
			Forget();
			if(unit.IsPhraseEnd) {
				_doubtNextFirst|=ConditionDoubt.AfterWordsNotRead;
			}
		}

		///<summary>Gives back the first of what waits.</summary>
		private void DropHeld(ConditionReading reading,int count) {
			foreach(ConditionUnit unit in _listHeld.Take(count)) {
				reading.ListNotRead.Add(new WordsNotRead(ConditionNotReadReason.Incomplete,unit.Raw,unit.Start));
			}
			_listHeld=_listHeld.Skip(count).ToList();
			if(count>0) {
				_doubtNextFirst|=ConditionDoubt.AfterWordsNotRead;
			}
		}
		#endregion Sentences

		#region Treatment
		private static bool IsTreatment(ConditionUnit unit) {
			List<ConditionWord> listWords=unit.ListWords;
			for(int i=0;i<listWords.Count;i++) {
				string word=listWords[i].Text;
				string wordNext=i+1<listWords.Count ? listWords[i+1].Text : "";
				if(word=="do" && !listWords[i].IsUpper && (wordNext=="a" || wordNext=="an" || wordNext=="the")) {
					return true;
				}
				if(!_hashSetTreatment.Contains(word)
					|| ((word=="done" || word=="placed") && _hashSetWhere.Contains(wordNext))
					|| (word=="treatment" && i>0 && listWords[i-1].Text=="canal"))
				{
					continue;
				}
				return true;
			}
			return false;
		}

		///<summary>What is planned, needed or was done today is not an observation. A finding right before it was its reason, so that is doubted.</summary>
		private void ReadTreatment(ConditionReading reading,ConditionUnit unit) {
			DropHeld(reading,_listHeld.Count);
			bool hasNumber=unit.ListWords.Exists(x => x.IsNumber);
			if(_last!=null) {
				DoubtItems(reading,_last.Ids.FindAll(x => !hasNumber || unit.ListWords.Exists(y => y.Text.ToUpperInvariant()==Tooth.Display(_dictItems[x].ToothNum,_numbering))),
					ConditionDoubt.MayBePlanned);
			}
			GiveBack(reading,unit,ConditionNotReadReason.Treatment);
			_doubtNextFirst&=~ConditionDoubt.AfterWordsNotRead;
			if(hasNumber) {
				_doubtNextFirst|=ConditionDoubt.MayBePlanned;
			}
			else {
				_isTreatmentOpen=true;
			}
		}
		#endregion Treatment

		#region Statements
		private void ReadStatements(ConditionReading reading,ConditionUnit unit) {
			if(_listHeld.Count==0) {
				DoubtCutNumber(reading,unit);
				if(_last!=null && _last.Statement.IsBridge && IsBridgePart(unit) && !unit.ListWords.Exists(x => x.Text=="bridge")//another bridge
					&& TryGoOn(reading,new List<ConditionUnit> { unit }))
				{
					return;
				}
			}
			List<ConditionUnit> listUnits=new List<ConditionUnit>(_listHeld) { unit };
			bool isTooLong=listUnits.Count>MAX_HELD || listUnits.Sum(x => x.ListWords.Count)>MAX_WORDS_HELD;
			int indexRead=-1;
			int indexOpen=-1;
			int indexAmbiguous=-1;
			List<ConditionStatement> listStatements=new List<ConditionStatement>();
			List<ConditionWord> listWords=new List<ConditionWord>();
			for(int i=0;i<listUnits.Count && indexRead<0 && indexAmbiguous<0;i++) {
				listWords=listUnits.Skip(i).SelectMany(x => x.ListWords).ToList();
				switch(new ConditionGrammar(_numbering,listWords).Read(isTooLong,out listStatements)) {
					case ConditionGrammarResult.Read:
						indexRead=i;
						break;
					case ConditionGrammarResult.Open:
						indexOpen=indexOpen<0 ? i : indexOpen;
						break;
					case ConditionGrammarResult.Ambiguous:
						indexAmbiguous=i;
						break;
				}
			}
			if(indexOpen>=0) {
				if(indexOpen==0 && _listHeld.Count==0) {
					DoubtLoosePlace(reading,unit);
				}
				ResolveHeld(reading,indexOpen);
				_listHeld.Add(unit);
				_listHistory.Add(new Change { PhraseNum=_phraseNum,UnitNum=_unitNum });
				return;
			}
			if(indexRead>=0) {
				ResolveHeld(reading,indexRead);
				_listHeld.Clear();
				Accept(reading,listWords,listStatements);
				_last!.IsCommaLast=unit.IsCommaLast;
				return;
			}
			if(indexAmbiguous<0 && TryGoOn(reading,listUnits)) {
				_listHeld.Clear();
				return;
			}
			if(_last!=null && _listHeld.Count==0 && _hashSetGoesOn.Contains(unit.ListWords[0].Text)) {
				DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
			}
			DropHeld(reading,_listHeld.Count);
			GiveBack(reading,unit,indexAmbiguous>=0 ? ConditionNotReadReason.Ambiguous : ConditionNotReadReason.NotUnderstood);
		}

		private void Finish(ConditionReading reading) {
			if(_listHeld.Count==0) {
				_isCorrectionOpen=false;
				return;
			}
			for(int i=0;i<_listHeld.Count;i++) {
				List<ConditionWord> listWords=_listHeld.Skip(i).SelectMany(x => x.ListWords).ToList();
				if(new ConditionGrammar(_numbering,listWords).Read(isFinal:true,out List<ConditionStatement> listStatements)==ConditionGrammarResult.Read) {
					ResolveHeld(reading,i);
					_listHeld.Clear();
					Accept(reading,listWords,listStatements);
					return;
				}
			}
			ResolveHeld(reading,_listHeld.Count);
			Forget();
		}

		///<summary>The first of what waits goes on with the sentence before it ("missing one and sixteen", "and seventeen"), or is given back.</summary>
		private void ResolveHeld(ConditionReading reading,int count) {
			if(count==0) {
				return;
			}
			if(TryGoOn(reading,_listHeld.GetRange(0,count))) {
				_listHeld=_listHeld.Skip(count).ToList();
				return;
			}
			DoubtOpenEnd(reading);
			DropHeld(reading,count);
			_last=null;
		}

		///<summary>Reads the last sentence again with what followed it. Items that say the same keep their Id; the others are changed, added or removed.</summary>
		private bool TryGoOn(ConditionReading reading,List<ConditionUnit> listUnits) {
			if(_last==null || !_last.CanGoOn) {
				return false;
			}
			List<ConditionWord> listWordsNew=listUnits.SelectMany(x => x.ListWords).ToList();
			List<ConditionWord> listWords=_last.ListWords.Concat(listWordsNew).ToList();
			if(listWords.Count>MAX_WORDS
				|| new ConditionGrammar(_numbering,listWords).Read(isFinal:true,out List<ConditionStatement> listStatements)!=ConditionGrammarResult.Read)
			{
				return false;
			}
			ConditionDoubt doubtPlaces=new ConditionGrammar(_numbering,listWords).Read(isFinal:false,out _)==ConditionGrammarResult.Open ? ConditionDoubt.MayBelongToNext
				: ConditionDoubt.None;
			if(listWordsNew[0].Text!="and" && new ConditionGrammar(_numbering,listWordsNew).ReadTeethOnly()!=null) {
				//A tooth alone after a pause: one more of a list, but not of a single crown.
				if(_last.Statement.Teeth==null || (_last.Statement.Teeth.ListRefs.Count<2 && _last.Statement.Kind!=ConditionKind.MissingTooth)) {
					return false;
				}
				if(_last.Statement.Teeth.ListRefs.Count<2) {
					doubtPlaces|=ConditionDoubt.TakenForList;
				}
			}
			LastRead lastBefore=_last;
			Change change=new Change { PhraseNum=_phraseNum,UnitNum=_unitNum };
			List<List<SpokenCondition>> listLists=CreateItems(listWords,listStatements,lastBefore.ListStatements.Count);
			List<SpokenCondition> listBefore=lastBefore.ListIds.SelectMany(x => x).Select(x => _dictItems[x]).ToList();
			foreach(SpokenCondition item in listLists.SelectMany(x => x)) {
				SpokenCondition? itemBefore=listBefore.Find(x => x.IsSameAs(item));
				if(itemBefore!=null) {
					item.Id=itemBefore.Id;
					item.Doubts|=itemBefore.Doubts;
					listBefore.Remove(itemBefore);
				}
			}
			foreach(SpokenCondition item in listLists.SelectMany(x => x).Where(x => x.Id==0)) {
				SpokenCondition? itemBefore=listBefore.Find(x => x.Kind==item.Kind && x.ToothNum==item.ToothNum && x.Area==item.Area
					&& (x.WorkKey==item.WorkKey || x.BridgeRole==BridgeRole.NotSaid));
				if(itemBefore==null) {
					item.Id=++_idLast;
					item.Doubts|=doubtPlaces;
				}
				else {
					item.Id=itemBefore.Id;
					item.Doubts|=itemBefore.Doubts&~ConditionDoubt.PonticsNotSaid;
					listBefore.Remove(itemBefore);
				}
			}
			if(listBefore.Count>0 && !_hashSetGoesOn.Contains(listWordsNew[0].Text)) {
				return false;//"Crowns on fourteen and nineteen", "missing": only "is missing" says that it is of nineteen.
			}
			foreach(SpokenCondition itemGone in listBefore) {
				RemoveItem(reading,change,itemGone.Id);
			}
			foreach(SpokenCondition item in listLists.SelectMany(x => x)) {
				if(!_dictItems.TryGetValue(item.Id,out SpokenCondition? itemBefore)) {
					AddItem(reading,change,item);
				}
				else if(!itemBefore.IsSameAs(item) || itemBefore.Doubts!=item.Doubts || (item.Kind==ConditionKind.Finding && itemBefore.Words!=item.Words)) {
					ChangeItem(reading,change,item);
				}
			}
			_listHistory.Add(change);
			_last=new LastRead { ListWords=listWords,ListStatements=listStatements,ListIds=listLists.ConvertAll(x => x.ConvertAll(y => y.Id)),
				IsCommaLast=listUnits[listUnits.Count-1].IsCommaLast };
			return true;
		}

		private void Accept(ConditionReading reading,List<ConditionWord> listWords,List<ConditionStatement> listStatements) {
			DoubtSeam(reading,listWords,listStatements[0]);
			List<List<SpokenCondition>> listLists=CreateItems(listWords,listStatements,0);
			Change change=new Change { PhraseNum=_phraseNum,UnitNum=_unitNum };
			for(int i=0;i<listLists.Count;i++) {
				if(i>0 && listWords[listStatements[i].Start].IsBoundaryBefore) {
					_doubtNextFirst=ConditionDoubt.None;//With no comma between them, a doubt of the first may move where the next begins.
				}
				foreach(SpokenCondition item in listLists[i]) {
					item.Id=++_idLast;
					item.Doubts|=_doubtNextAll|_doubtNextFirst;
					AddItem(reading,change,item);
				}
			}
			_doubtNextAll=ConditionDoubt.None;
			_doubtNextFirst=ConditionDoubt.None;
			_listHistory.Add(change);
			if(_listHistory.Count>MAX_HISTORY) {
				_listHistory.RemoveAt(0);
			}
			_last=new LastRead { ListWords=listWords,ListStatements=listStatements,ListIds=listLists.ConvertAll(x => x.ConvertAll(y => y.Id)) };
		}

		///<summary>The items of each statement, without their Ids. The first statements, as many as countKept, keep the numbers they have.</summary>
		private List<List<SpokenCondition>> CreateItems(List<ConditionWord> listWords,List<ConditionStatement> listStatements,int countKept) {
			List<List<SpokenCondition>> listLists=new List<List<SpokenCondition>>();
			for(int i=0;i<listStatements.Count;i++) {
				ConditionStatement statement=listStatements[i];
				int statementNum=i<countKept && _last!=null ? _dictItems[_last.ListIds[i][0]].StatementNum : ++_statementNumLast;
				int start=listWords[statement.StartWords].Start;
				int length=listWords[statement.End-1].End-start;
				List<SpokenCondition> listItems=CreateItems(statement);
				foreach(SpokenCondition item in listItems) {
					item.StatementNum=statementNum;
					item.Start=start;
					item.Length=length;
					item.Words=_stringBuilderText.ToString(start,length).Replace('\n',' ');
					item.Doubts=statement.Doubt;
					if(item.Kind==ConditionKind.ExistingWork && listLists.Exists(x => x.Exists(y => y.Kind==ConditionKind.Finding && y.ToothNum!="" && y.ToothNum==item.ToothNum))) {
						item.Doubts|=ConditionDoubt.MayBePlanned;//"three MO caries, MO composite on three"
					}
				}
				listLists.Add(listItems);
			}
			return listLists;
		}

		private static List<SpokenCondition> CreateItems(ConditionStatement statement) {
			List<SpokenCondition> listItems=new List<SpokenCondition>();
			if(statement.Kind==ConditionKind.MissingTooth) {
				return ConditionGrammar.GetMissingTeeth(statement).ConvertAll(x => new SpokenCondition { Kind=ConditionKind.MissingTooth,ToothNum=x });
			}
			SpokenCondition itemFirst=new SpokenCondition { Kind=statement.Kind,Surfaces=statement.Surfaces,IsDoneHere=statement.IsDoneHere,IsMouth=statement.IsMouth,
				ListTeethReplaced=statement.ListTeethReplaced };
			if(statement.IsBridge) {
				foreach(string toothNum in statement.Teeth!.ListTeeth) {
					BridgeRole bridgeRole=statement.DictRoles![toothNum];
					SpokenCondition item=itemFirst.Copy();
					item.ToothNum=toothNum;
					item.BridgeRole=bridgeRole;
					item.WorkKey=WorkWords.GetBridgePart(statement.ListWorks[0].Word.Material,bridgeRole).Key;
					listItems.Add(item);
				}
				return listItems;
			}
			List<(string ToothNum,string Area)> listPlaces=statement.Teeth!=null ? statement.Teeth.ListTeeth.ConvertAll(x => (x,"")) : statement.ListAreas.ConvertAll(x => ("",x));
			if(listPlaces.Count==0) {
				listPlaces.Add(("",""));
			}
			foreach((string toothNum,string area) in listPlaces) {
				SpokenCondition item=itemFirst.Copy();
				item.ToothNum=toothNum;
				item.Area=area;
				if(statement.Kind==ConditionKind.Finding) {
					listItems.Add(item);
					continue;
				}
				foreach(WorkSaid workSaid in statement.ListWorks) {
					SpokenCondition itemWork=item.Copy();
					itemWork.WorkKey=workSaid.Word.Key;
					itemWork.Surfaces=workSaid.Surfaces;
					itemWork.BridgeRole=workSaid.Word.BridgeRole;
					listItems.Add(itemWork);
				}
			}
			return listItems;
		}

		private static bool IsBridgePart(ConditionUnit unit) {
			return unit.ListWords.Exists(x => x.Text=="pontic" || x.Text=="pontics" || x.Text=="abutment" || x.Text=="abutments" || x.Text=="retainer" || x.Text=="retainers");
		}
		#endregion Statements

		#region Doubts
		///<summary>"Crown on twenty", "three MO amalgam": 23, or 20 and 3?</summary>
		private void DoubtCutNumber(ConditionReading reading,ConditionUnit unit) {
			if(_last!=null && _last.Statement.IsBridge && _numbering==ToothNumberingNomenclature.Universal
				&& ConditionGrammar.IsTensAndUnit(_last.ListWords[_last.ListWords.Count-1],unit.ListWords[0]))
			{
				DoubtItems(reading,_last.Ids,ConditionDoubt.NumberCut);//"pontic twenty", "nine"
				_doubtNextFirst|=ConditionDoubt.NumberCut;
				return;
			}
			if(_last==null || !_last.Statement.IsTeethLast || _last.Statement.Teeth==null) {
				return;
			}
			if(unit.ListWords[0].Text=="unit" || unit.ListWords[0].Text=="units") {
				DoubtItems(reading,GetIdsOfLastTooth(),ConditionDoubt.MayBeCount);//"PFM three", "unit bridge from 19 to 21"
				return;
			}
			if(_numbering==ToothNumberingNomenclature.Universal && ConditionGrammar.IsTensAndUnit(_last.ListWords[_last.ListWords.Count-1],unit.ListWords[0])) {
				DoubtItems(reading,GetIdsOfLastTooth(),ConditionDoubt.NumberCut);
				_doubtNextFirst|=ConditionDoubt.NumberCut;
			}
		}

		///<summary>"PFM three": the crown of tooth 3, or the beginning of "PFM three unit bridge"?</summary>
		private bool IsMaybeUnits() {
			if(_last!.Statement.Teeth==null || _last.Statement.Teeth.ListRefs.Count!=1 || _last.Statement.Teeth.HasPrefix) {
				return false;
			}
			int start=_last.Statement.Teeth.Start;
			for(int i=1;i<=4 && i<=start;i++) {
				if(WorkWords.MatchMaterial(x => x<start ? _last.ListWords[x].Text : null,start-i,out int countTokens)!=BridgeMaterial.NotSaid && countTokens==i) {
					return true;
				}
			}
			return false;
		}

		private List<int> GetIdsOfLastTooth() {
			ToothRef toothRef=_last!.Statement.Teeth!.ListRefs.Last();
			return _last.Ids.FindAll(x => toothRef.ListTeeth.Contains(_dictItems[x].ToothNum));
		}

		///<summary>What follows the sentence read last was lost or not understood, so the end of that sentence may have gone on in it: "crown on twenty" (three), "crown on
		///fourteen, nineteen" (missing), "fracture on eight MO" (amalgam on nine).</summary>
		private void DoubtOpenEnd(ConditionReading reading) {
			if(_last==null || !_last.CanGoOn) {
				return;
			}
			if(_listHeld.Count>0) {
				DoubtLoosePlace(reading,_listHeld[0],isGivenBack:true);
			}
			ConditionStatement statement=_last.Statement;
			ConditionWord wordLast=_last.ListWords[_last.ListWords.Count-1];
			if(statement.IsBridge && _numbering==ToothNumberingNomenclature.Universal && (wordLast.Token.Number==20 || wordLast.Token.Number==30)) {
				DoubtItems(reading,_last.Ids,ConditionDoubt.NumberCut);
			}
			if(statement.IsTeethLast && statement.Teeth!=null) {
				if(IsMaybeUnits()) {
					DoubtItems(reading,GetIdsOfLastTooth(),ConditionDoubt.MayBeCount);
				}
				if(_numbering==ToothNumberingNomenclature.Universal && (wordLast.Token.Number==20 || wordLast.Token.Number==30)) {
					DoubtItems(reading,GetIdsOfLastTooth(),ConditionDoubt.NumberCut);
				}
				if(statement.Teeth.ListRefs.Count>1 && !statement.Teeth.ListRefs.Last().IsJoinedByWord) {
					DoubtItems(reading,GetIdsOfLastTooth(),ConditionDoubt.MayBelongToNext);
				}
			}
			else if(EndsWithSurfaceLetters(_last)) {
				DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
			}
		}

		private static bool EndsWithSurfaceLetters(LastRead last) {
			SpokenToken token=last.ListWords[last.ListWords.Count-1].Token;
			return !last.Statement.IsTeethLast && token.Text.Length<=4 && SpokenDental.ReadSurfaces(new[] { token },0,out _)!="";
		}

		///<summary>The last teeth of a list may belong to what is said next: "crown on fourteen and nineteen", "missing". That is known once what is said next finds no tooth
		///of its own.</summary>
		private void DoubtLoosePlace(ConditionReading reading,ConditionUnit unitNext,bool isGivenBack=false) {
			if(_last==null) {
				return;
			}
			ConditionStatement statement=_last.Statement;
			if(!statement.IsTeethLast) {
				if(unitNext.ListWords[0].Text=="on" || unitNext.ListWords[0].Text=="at") {//"fourteen crown", "on nineteen"
					DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
				}
				return;
			}
			if(!isGivenBack || !_last.CanGoOn || statement.Teeth==null || statement.Teeth.ListRefs.Count<2) {
				return;
			}
			List<ConditionWord> listWords=_last.ListWords.Skip(statement.Teeth.ListRefs[statement.Teeth.ListRefs.Count-1].Start).Concat(unitNext.ListWords).ToList();
			if(new ConditionGrammar(_numbering,listWords).Read(isFinal:true,out _)==ConditionGrammarResult.Read) {
				List<string> listTeeth=statement.Teeth.ListRefs.Skip(1).SelectMany(x => x.ListTeeth).ToList();
				DoubtItems(reading,_last.Ids.FindAll(x => listTeeth.Contains(_dictItems[x].ToothNum)),ConditionDoubt.MayBelongToNext);
			}
		}

		///<summary>Where the sentence read last and this one meet, a pause between them, a tooth or a name may belong to the other side.</summary>
		private void DoubtSeam(ConditionReading reading,List<ConditionWord> listWords,ConditionStatement statement) {
			if(_last==null) {
				return;
			}
			if(_last.Statement.IsTeethLast) {
				//"Missing 14,", "19 crown"; "sealants on 3", "and 14 crown": is it one more of the list?
				bool isTeethFirst=statement.Teeth!=null && statement.Teeth.Start==statement.StartWords && (!statement.HasVerb || statement.Teeth.ListRefs.Count>1);
				if(isTeethFirst && (_last.IsCommaLast || listWords[0].Text=="and")) {
					_doubtNextFirst|=ConditionDoubt.MayBelongToNext;
				}
				bool canTakeSurfaces=_last.Statement.Kind==ConditionKind.Finding ? _last.Statement.Surfaces=="" || _last.Ids.Exists(x => _dictItems[x].Doubts!=ConditionDoubt.None)
					: _last.Statement.ListWorks.Exists(x => x.Word.Area==WorkArea.Surfaces && x.Surfaces=="");
				if(canTakeSurfaces && listWords[statement.StartWords].Text.Length>4 && SpokenDental.ReadSurfaces(listWords.ConvertAll(x => x.Token),statement.StartWords,out _)!="") {
					_doubtNextFirst|=ConditionDoubt.MayBelongToNext;//"watch 11", "distal fracture on 4"; "MO amalgam on 4" is one thing
				}
				return;
			}
			if(statement.Teeth!=null && statement.Teeth.Start==statement.StartWords && statement.Teeth.ListRefs.Count>1
				&& _last.Ids.Exists(x => _dictItems[x].Doubts!=ConditionDoubt.None))
			{
				_doubtNextFirst|=ConditionDoubt.MayBelongToNext;//after a phrase lost, "19 missing", "3, 14 and 15 crown on 8": where does each begin?
			}
			if(statement.IsPrepFirst) {//"3 MO amalgam", "on 14 root canal"
				_doubtNextFirst|=ConditionDoubt.MayBelongToNext;
				DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
				return;
			}
			if(EndsWithSurfaceLetters(_last) && statement.ListWorks.Count>0 && statement.ListWorks[0].Word.Area==WorkArea.Surfaces && statement.Teeth!.Start>statement.StartWords
				&& SpokenDental.ReadSurfaces(listWords.ConvertAll(x => x.Token),statement.StartWords,out _)=="")
			{
				_doubtNextFirst|=ConditionDoubt.MayBelongToNext;//"fracture on 11 MO", "amalgam on 13"
				DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
				return;
			}
			//"26 porcelain fused to metal", "crown on 14": the name goes on.
			List<string> listBefore=_last.ListWords.ConvertAll(x => x.Text);
			List<string> listBoth=listBefore.Concat(listWords.Select(x => x.Text)).ToList();
			for(int i=Math.Max(0,listBefore.Count-6);i<listBefore.Count;i++) {
				if(WorkWords.Match(x => x<listBoth.Count ? listBoth[x] : null,i).Exists(x => i+x.CountTokens>listBefore.Count)) {
					_doubtNextFirst|=ConditionDoubt.MayBelongToNext;
					DoubtItems(reading,_last.Ids,ConditionDoubt.MayBelongToNext);
					return;
				}
			}
		}

		private void DoubtItems(ConditionReading reading,List<int> listIds,ConditionDoubt doubt) {
			Change change=new Change { PhraseNum=_phraseNum,UnitNum=_unitNum };
			foreach(int id in listIds) {
				if((_dictItems[id].Doubts&doubt)==doubt) {
					continue;
				}
				SpokenCondition item=_dictItems[id].Copy();
				item.Doubts|=doubt;
				ChangeItem(reading,change,item);
			}
			if(change.ListBefore.Count>0) {
				_listHistory.Add(change);
			}
		}
		#endregion Doubts

		#region Corrections
		///<summary>"No, seventeen", "sorry, DO", "correction, crown on fifteen". True when the unit was one, understood or not.</summary>
		private bool ReadCorrection(ConditionReading reading,ConditionUnit unit) {
			List<ConditionWord> listWords=unit.ListWords;
			bool isAfterNo=_isCorrectionOpen;
			_isCorrectionOpen=false;
			int count=0;
			bool isExplicit=false;
			while(count<listWords.Count) {
				int countExplicit=StartsWith(listWords.Skip(count).ToList(),ConditionWords.ArrayCorrections);
				if(countExplicit>0) {
					count+=countExplicit;
					isExplicit=true;
					continue;
				}
				if(listWords[count].Text!="no") {
					break;
				}
				if(listWords[count].IsDotted && _last==null) {
					return false;
				}
				if(!listWords[count].IsDotted && count+1<listWords.Count && !listWords[count+1].IsCommaBefore
					&& StartsWith(listWords.Skip(count+1).ToList(),ConditionWords.ArrayCorrections)==0)
				{
					return false;//"no caries on three"
				}
				if(listWords[count].IsDotted) {//"No. 17": a correction, or tooth number 17?
					DropHeld(reading,_listHeld.Count);
					DoubtItems(reading,_last!.Ids,ConditionDoubt.CorrectionNotRead);
					GiveBack(reading,unit,ConditionNotReadReason.Ambiguous);
					return true;
				}
				count++;
			}
			if(count==0 && !isAfterNo) {
				return false;
			}
			if(_last==null || _listHeld.Count>0) {
				DropHeld(reading,_listHeld.Count);
				GiveBack(reading,unit,ConditionNotReadReason.NothingToCorrect);
				return true;
			}
			if(count==listWords.Count) {
				_isCorrectionOpen=true;
				return true;
			}
			ConditionUnit unitRest=Cut(unit,count);
			if(Correct(reading,unitRest,isExplicit)) {
				return true;
			}
			if(count==0) {
				//"No." and then something of its own: an answer to someone, or a correction not completed.
				DoubtItems(reading,_last.Ids,ConditionDoubt.CorrectionNotRead);
				return false;
			}
			DoubtItems(reading,_last.Ids,ConditionDoubt.CorrectionNotRead);
			GiveBack(reading,unit,ConditionNotReadReason.NotUnderstood);
			return true;
		}

		private bool Correct(ConditionReading reading,ConditionUnit unit,bool isExplicit) {
			ConditionStatement statement=_last!.Statement.Copy();
			List<SpokenCondition> listItems=_last.Ids.ConvertAll(x => _dictItems[x].Copy());
			ConditionGrammar grammar=new ConditionGrammar(_numbering,unit.ListWords);
			TeethSaid? teethSaid=grammar.ReadTeethOnly();
			if(teethSaid!=null) {
				if(statement.Teeth==null || statement.IsBridge || teethSaid.ListTeeth.Count!=1) {
					return false;
				}
				ToothRef refLast=statement.Teeth.ListRefs[statement.Teeth.ListRefs.Count-1];
				string toothNum=teethSaid.ListTeeth[0];
				if(refLast.IsRange || statement.Teeth.ListTeeth.Contains(toothNum)) {
					return false;
				}
				string toothNumBefore=refLast.ListTeeth[0];
				string wordsBefore=GetWords(refLast);
				foreach(SpokenCondition item in listItems) {
					int index=wordsBefore=="" ? -1 : item.Words.LastIndexOf(wordsBefore,StringComparison.Ordinal);
					if(index>=0) {
						item.Words=item.Words.Substring(0,index)+unit.Raw+item.Words.Substring(index+wordsBefore.Length);
					}
					if(item.ToothNum==toothNumBefore) {
						item.ToothNum=toothNum;
						item.Doubts=teethSaid.Doubt|item.Doubts&~(ConditionDoubt.ToothMisheard|ConditionDoubt.MayBeCount|ConditionDoubt.NumberCut|ConditionDoubt.TakenForList);
					}
				}
				_wordsRefCorrected=unit.Raw;
				statement.Teeth=new TeethSaid { Start=statement.Teeth.Start,End=statement.Teeth.End,
					ListRefs=statement.Teeth.ListRefs.Take(statement.Teeth.ListRefs.Count-1).Append(new ToothRef { ListTeeth=new List<string> { toothNum },End=-1 }).ToList() };
				SaveCorrection(reading,statement,listItems);
				return true;
			}
			string surfaces=grammar.ReadSurfacesOnly();
			if(surfaces!="") {
				bool isOfSurfaces=statement.Kind==ConditionKind.Finding ? statement.Teeth!=null && statement.Teeth.ListTeeth.Count==1
					: statement.ListWorks.Count==1 && statement.ListWorks[0].Word.Area==WorkArea.Surfaces;
				if(!isOfSurfaces) {
					return false;
				}
				foreach(SpokenCondition item in listItems) {
					item.Surfaces=surfaces;
					item.Words+=", "+unit.Raw;
				}
				SaveCorrection(reading,statement,listItems);
				return true;
			}
			WorkSaid? workSaid=grammar.ReadWorkOnly();
			if(workSaid!=null) {
				if(statement.Kind!=ConditionKind.ExistingWork || statement.IsBridge || statement.Teeth==null || statement.ListWorks.Count!=1) {
					return false;
				}
				foreach(SpokenCondition item in listItems) {
					item.WorkKey=workSaid.Word.Key;
					if(workSaid.Surfaces!="" || workSaid.Word.Area!=WorkArea.Surfaces) {
						item.Surfaces=workSaid.Surfaces;
					}
					item.BridgeRole=workSaid.Word.BridgeRole;
					item.Words+=", "+unit.Raw;
				}
				statement.ListWorks=new List<WorkSaid> { workSaid };
				SaveCorrection(reading,statement,listItems);
				return true;
			}
			return CorrectWhole(reading,unit,grammar,isExplicit);
		}

		///<summary>"Correction, crown on fifteen". After a mere "no," it must begin with the tooth and be of the same kind: "no, caries on three" may be "no caries on three".
		///</summary>
		private bool CorrectWhole(ConditionReading reading,ConditionUnit unit,ConditionGrammar grammar,bool isExplicit) {
			if(grammar.Read(isFinal:true,out List<ConditionStatement> listStatements)!=ConditionGrammarResult.Read || listStatements.Count!=1) {
				return false;
			}
			ConditionStatement statementBefore=_last!.Statement;
			ConditionStatement statement=listStatements[0];
			bool isSameKind=statement.Kind==statementBefore.Kind
				&& statement.ListWorks.Select(x => x.Word.Key).SequenceEqual(statementBefore.ListWorks.Select(x => x.Word.Key));
			if(!isExplicit && (!isSameKind || statement.IsTeethLast || statement.Kind==ConditionKind.Finding)) {
				return false;
			}
			List<SpokenCondition> listItems=CreateItems(unit.ListWords,listStatements,0)[0];
			Change change=new Change { PhraseNum=_phraseNum,UnitNum=_unitNum };
			List<int> listIds=_last.Ids;
			for(int i=0;i<listItems.Count;i++) {
				if(i<listIds.Count) {
					listItems[i].Id=listIds[i];
					ChangeItem(reading,change,listItems[i]);
				}
				else {
					listItems[i].Id=++_idLast;
					AddItem(reading,change,listItems[i]);
				}
			}
			foreach(int id in listIds.Skip(listItems.Count).ToList()) {
				RemoveItem(reading,change,id);
			}
			_listHistory.Add(change);
			_last=new LastRead { ListWords=unit.ListWords,ListStatements=listStatements,ListIds=new List<List<int>> { listItems.ConvertAll(x => x.Id) } };
			return true;
		}

		///<summary>What the last correction of a tooth said, for the next one.</summary>
		private string _wordsRefCorrected="";

		private string GetWords(ToothRef toothRef) {
			if(toothRef.End<0) {
				return _wordsRefCorrected;
			}
			int start=_last!.ListWords[toothRef.Start].Start;
			return _stringBuilderText.ToString(start,_last.ListWords[toothRef.End-1].End-start);
		}

		private void SaveCorrection(ConditionReading reading,ConditionStatement statement,List<SpokenCondition> listItems) {
			Change change=new Change { PhraseNum=_phraseNum,UnitNum=_unitNum };
			foreach(SpokenCondition item in listItems) {
				ChangeItem(reading,change,item);
			}
			_listHistory.Add(change);
			_last!.ListStatements[_last.ListStatements.Count-1]=statement;
			_last.CanGoOn=false;
		}
		#endregion Corrections

		#region Items and undo
		private void AddItem(ConditionReading reading,Change change,SpokenCondition item) {
			_dictItems[item.Id]=item;
			change.ListIdsAdded.Add(item.Id);
			reading.ListAdded.Add(item);
		}

		private void ChangeItem(ConditionReading reading,Change change,SpokenCondition item) {
			if(!change.ListIdsAdded.Contains(item.Id)) {
				change.ListBefore.Add(_dictItems[item.Id]);
			}
			_dictItems[item.Id]=item;
			ReplaceIn(reading,item);
		}

		private void RemoveItem(ConditionReading reading,Change change,int id) {
			change.ListBefore.Add(_dictItems[id]);
			_dictItems.Remove(id);
			RemoveFrom(reading,id);
		}

		///<summary>The answer says once what became of an item, however often one phrase changed it.</summary>
		private static void ReplaceIn(ConditionReading reading,SpokenCondition item) {
			int index=reading.ListAdded.FindIndex(x => x.Id==item.Id);
			if(index>=0) {
				reading.ListAdded[index]=item;
				return;
			}
			reading.ListChanged.RemoveAll(x => x.Id==item.Id);
			reading.ListChanged.Add(item);
		}

		private static void RemoveFrom(ConditionReading reading,int id) {
			reading.ListChanged.RemoveAll(x => x.Id==id);
			if(reading.ListAdded.RemoveAll(x => x.Id==id)==0) {
				reading.ListRemoved.Add(id);
			}
		}

		///<summary>Takes back the last phrase as a whole; in the middle of a phrase, the sentence before. A phrase that was not read is taken back too: nothing changes then.
		///</summary>
		private void Undo(ConditionReading reading,bool isFirstOfPhrase) {
			reading.IsUndone=true;
			_listHeld.RemoveAll(x => _listHistory.Count>0 && x.PhraseNum==_listHistory[_listHistory.Count-1].PhraseNum);
			DropHeld(reading,_listHeld.Count);
			Forget();
			_doubtNextFirst=ConditionDoubt.None;
			if((_doubtNextAll&ConditionDoubt.AfterLostPhrase)!=0 || _listHistory.Count==0) {
				return;//The lost phrase is what was meant, and there is nothing of it.
			}
			Change changeLast=_listHistory[_listHistory.Count-1];
			do {
				Change change=_listHistory[_listHistory.Count-1];
				_listHistory.RemoveAt(_listHistory.Count-1);
				foreach(SpokenCondition itemBefore in Enumerable.Reverse(change.ListBefore)) {
					if(_dictItems.ContainsKey(itemBefore.Id)) {
						_dictItems[itemBefore.Id]=itemBefore;
						ReplaceIn(reading,itemBefore);
					}
					else {
						_dictItems[itemBefore.Id]=itemBefore;
						if(reading.ListRemoved.Remove(itemBefore.Id)) {
							ReplaceIn(reading,itemBefore);
						}
						else {
							reading.ListAdded.Add(itemBefore);
						}
					}
				}
				foreach(int id in change.ListIdsAdded) {
					if(_dictItems.Remove(id)) {
						RemoveFrom(reading,id);
					}
				}
			}
			while(_listHistory.Count>0 && (isFirstOfPhrase ? _listHistory[_listHistory.Count-1].PhraseNum==changeLast.PhraseNum
				: _listHistory[_listHistory.Count-1].UnitNum==changeLast.UnitNum));
		}
		#endregion Items and undo
	}
}
