// The perio reader's grammar (SCRIBE-5; docs/port-notes/SCRIBE-5.md, "The grammar as built"): every way the words of a phrase can be put together as items.
// Which of them mean anything where the exam stands is PerioWalk's part.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	internal enum PerioItemKind {
		///<summary>A tooth named, with or without its side and mesial or distal.</summary>
		Tooth,
		///<summary>A side alone.</summary>
		Side,
		///<summary>Numbers for the row in force.</summary>
		Readings,
		///<summary>A row alone: go there and stay.</summary>
		Row,
		///<summary>A row with its numbers: enter them there, and the position stays.</summary>
		RowReadings,
		Flag,
		///<summary>Skip the current tooth, or the one named.</summary>
		Skip,
		NextTooth,
		///<summary>One of the commands that move or clear, always a whole phrase: Word says which.</summary>
		Go,
		Repeat,
		Stop,
		StopListening,
	}

	internal enum PerioPlace {
		Mesial,
		Distal,
		Facial,
		Lingual,
	}

	internal sealed class PerioItem {
		public PerioItemKind Kind;
		///<summary>The tokens it was read from.</summary>
		public int First;
		public int End;
		///<summary>1 to 32, or -1 for a tooth a perio chart does not have. Null when none is named.</summary>
		public int? Tooth;
		public List<PerioPlace> ListPlaces=new List<PerioPlace>();
		public PerioSequenceType Row;
		public List<SpokenToken> ListNumbers=new List<SpokenToken>();
		public BleedingFlags Flag;
		public string Word="";
	}

	internal sealed class PerioGrammar {
		private readonly ToothNumberingNomenclature _numbering;
		private readonly List<SpokenToken> _listTokens;
		private readonly bool _isJoined;
		private readonly int _maxParses;
		///<summary>More steps than any phrase that means something takes. Beyond them the words are not understood.</summary>
		private const int MAX_STEPS=20000;
		private int _countSteps;
		private readonly List<List<PerioItem>> _listParses=new List<List<PerioItem>>();
		private static readonly Dictionary<string,PerioCommand> _dictCommands=new Dictionary<string,PerioCommand>(StringComparer.Ordinal) {
			{ "stop",PerioCommand.Stop },
			{ "stop listening",PerioCommand.StopListening },
			{ "start listening",PerioCommand.StartListening },
			{ "give feedback",PerioCommand.GiveFeedback },
			{ "start giving feedback",PerioCommand.GiveFeedback },
			{ "turn feedback on",PerioCommand.GiveFeedback },
			{ "stop giving feedback",PerioCommand.StopGivingFeedback },
			{ "turn feedback off",PerioCommand.StopGivingFeedback },
			{ "add perio exam",PerioCommand.CreateExam },
			{ "new perio exam",PerioCommand.CreateExam },
			{ "copy previous",PerioCommand.CopyPreviousExam },
			{ "copy previous exam",PerioCommand.CopyPreviousExam },
			{ "check triplets",PerioCommand.TripletsOn },
			{ "uncheck triplets",PerioCommand.TripletsOff },
			{ "undo",PerioCommand.Undo },
			{ "repeat",PerioCommand.Repeat },
			{ "skipped teeth are right",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth are correct",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth are okay",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth are ok",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth right",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth correct",PerioCommand.ConfirmSkippedTeeth },
			{ "skipped teeth confirmed",PerioCommand.ConfirmSkippedTeeth },
			{ "the skipped teeth are right",PerioCommand.ConfirmSkippedTeeth },
			{ "the skipped teeth are correct",PerioCommand.ConfirmSkippedTeeth },
			{ "skip teeth are right",PerioCommand.ConfirmSkippedTeeth },
			{ "confirm skipped teeth",PerioCommand.ConfirmSkippedTeeth },
			{ "confirm the skipped teeth",PerioCommand.ConfirmSkippedTeeth },
		};
		///<summary>Whole phrases that move or clear, and the toggle of Triplets, whose meaning the chart decides.</summary>
		private static readonly Dictionary<string,string> _dictGo=new Dictionary<string,string>(StringComparer.Ordinal) {
			{ "back","back" },
			{ "backspace","backspace" },
			{ "back space","backspace" },
			{ "delete","delete" },
			{ "left","left" },
			{ "right","right" },
			{ "resume path","resume path" },
			{ "triplet","triplets" },
			{ "triplets","triplets" },
		};
		private static readonly Tuple<string,PerioSequenceType>[] _arrayRows={
			Tuple.Create("recession",PerioSequenceType.GingMargin),
			Tuple.Create("gingival margin",PerioSequenceType.GingMargin),
			Tuple.Create("mucogingival junction",PerioSequenceType.MGJ),
			Tuple.Create("muco gingival junction",PerioSequenceType.MGJ),
			Tuple.Create("mgj",PerioSequenceType.MGJ),
			Tuple.Create("m g j",PerioSequenceType.MGJ),
			Tuple.Create("furcation",PerioSequenceType.Furcation),
			Tuple.Create("mobility",PerioSequenceType.Mobility),
			Tuple.Create("probing",PerioSequenceType.Probing),
			//calculated from MGJ and probing: known, so that the answer can say why it is not entered
			Tuple.Create("attached gingiva",PerioSequenceType.AttGing),
		};

		///<summary>The words of the grammar that neither skip a tooth nor take that back.</summary>
		private static readonly HashSet<string> _hashSetWordsNoSkip=new HashSet<string>(StringComparer.Ordinal) { "tooth","number","plus","minus","go","to","too","for",
			"select","facial","buccal","buckle","labial","lingual","palatal","mesial","distal","upper","lower","maxillary","mandibular","right","left","ur","ul","lr","ll",
			"bleeding","suppuration","plaque","calculus","and","mark","recession","gingival","margin","mucogingival","muco","junction","mgj","m","g","j","furcation",
			"mobility","probing","attached","gingiva","next","back","backspace","space","delete","repeat","stop","listening","resume","path","triplet","triplets" };

		///<summary>True unless all that was heard is known to be something else than "skip", "missing" or "undo".</summary>
		public static bool IsSkipPossible(List<SpokenToken> listTokens) {
			return !listTokens.All(x => x.IsDigits || x.IsNumberWord || _hashSetWordsNoSkip.Contains(x.Text));
		}

		public PerioGrammar(ToothNumberingNomenclature numbering,List<SpokenToken> listTokens,bool isJoined,int maxParses) {
			_numbering=numbering;
			_listTokens=listTokens;
			_isJoined=isJoined;
			_maxParses=maxParses;
		}

		///<summary>The command a phrase is when it is nothing else, or None.</summary>
		public static PerioCommand GetWholeCommand(List<SpokenToken> listTokens) {
			if(listTokens.Count==0 || listTokens.Count>5) {
				return PerioCommand.None;
			}
			return _dictCommands.TryGetValue(string.Join(" ",listTokens.Select(x => x.Text)),out PerioCommand command) ? command : PerioCommand.None;
		}

		///<summary>Every way to read all the tokens. As many as maxParses means there were more.</summary>
		public List<List<PerioItem>> Parse() {
			if(_dictGo.TryGetValue(string.Join(" ",_listTokens.Select(x => x.Text)),out string? word)) {
				_listParses.Add(new List<PerioItem> { new PerioItem { Kind=PerioItemKind.Go,First=0,End=_listTokens.Count,Word=word } });
				return _listParses;
			}
			ParseFrom(0,new List<PerioItem>());
			if(_countSteps>MAX_STEPS) {
				return new List<List<PerioItem>>();//not every way was tried, so whether one alone is right cannot be known
			}
			if(!_isJoined) {
				//Said in one breath, "bleeding lingual" and "skip tooth four" are the one command they have always been, not "bleeding" and then "lingual".
				List<PerioItem>? listItems=_listParses.Find(x => x.Count==1 && (x[0].Kind==PerioItemKind.Flag || x[0].Kind==PerioItemKind.Skip));
				if(listItems!=null) {
					return new List<List<PerioItem>> { listItems };
				}
			}
			return _listParses;
		}

		///<summary>"To 23" is "tooth 23" miswritten, or the readings 2, 2 and 3; so are "two 23", "to 3", "two twelve" and, in FDI, "to 2 3". Nothing in the words
		///tells which, and the wrong one enters readings on a tooth they are not of.</summary>
		public bool IsToothOrReadings() {
			for(int i=0;i<_listTokens.Count-1;i++) {
				string word=GetWord(i);
				bool isTo=word=="to" || word=="too";
				if(!isTo && word!="2") {
					continue;
				}
				string wordBefore=i==0 ? "" : GetWord(i-1);
				if(wordBefore=="go" || wordBefore=="tooth" || wordBefore=="number" || wordBefore=="select") {
					continue;
				}
				bool isRunStart=i==0 || SpokenDental.GetNumber(_listTokens[i-1])==null;
				if(isTo && isRunStart && SpokenDental.GetNumber(_listTokens[i+1])!=null && !IsTwoDigits(i+1)) {
					return true;//"to 3": a phrase of readings does not begin with "to"
				}
				SpokenTooth? spokenTooth=SpokenDental.ReadToothNumber(_listTokens,i+1,_numbering);
				if(spokenTooth==null) {
					continue;
				}
				if(isRunStart && spokenTooth.CountTokens==1 && IsTwoDigits(i+1)) {
					bool isMiswritten=isTo || (_listTokens[i].IsNumberWord && _listTokens[i+1].IsNumberWord);
					bool hasSide=GetPlaces(i+2,1)?.Any(IsSide)==true || GetPlaces(i+2,2)!=null;
					if(!isMiswritten || !hasSide) {
						return true;//"two twelve": the tooth, or two readings
					}
				}
				if(spokenTooth.CountTokens==1 && _listTokens[i+1].IsDigits && _listTokens[i+1].Number>=20) {
					return true;
				}
				if(spokenTooth.CountTokens==2 && isTo && _numbering==ToothNumberingNomenclature.FDI) {
					return true;
				}
			}
			return false;
		}

		private void ParseFrom(int index,List<PerioItem> listItemsBefore) {
			_countSteps++;
			if(_listParses.Count>=_maxParses || _countSteps>MAX_STEPS) {
				return;
			}
			if(index==_listTokens.Count) {
				if(listItemsBefore.Count>0) {
					_listParses.Add(new List<PerioItem>(listItemsBefore));
				}
				return;
			}
			PerioItem? itemBefore=listItemsBefore.LastOrDefault();
			foreach(PerioItem item in GetItems(index,itemBefore)) {
				listItemsBefore.Add(item);
				ParseFrom(item.End,listItemsBefore);
				listItemsBefore.RemoveAt(listItemsBefore.Count-1);
			}
		}

		private string GetWord(int index) {
			return index<_listTokens.Count ? _listTokens[index].Text : "";
		}

		///<summary>How many tokens from index on are these words, 0 when they are not there.</summary>
		private int CountWords(int index,string words) {
			string[] arrayWords=words.Split(' ');
			for(int i=0;i<arrayWords.Length;i++) {
				if(GetWord(index+i)!=arrayWords[i]) {
					return 0;
				}
			}
			return arrayWords.Length;
		}

		private List<PerioItem> GetItems(int index,PerioItem? itemBefore) {
			List<PerioItem> listItems=new List<PerioItem>();
			AddTeeth(listItems,index,itemBefore);
			AddSide(listItems,index,itemBefore);
			AddReadings(listItems,index,itemBefore);
			AddRows(listItems,index);
			AddFlags(listItems,index,itemBefore);
			AddSkips(listItems,index);
			if(GetWord(index)=="next" && GetWord(index+1)=="tooth") {
				listItems.Add(new PerioItem { Kind=PerioItemKind.NextTooth,First=index,End=index+2 });
			}
			AddLast(listItems,index);
			return listItems;
		}

		///<summary>What may end a phrase after its entries: "stop", "stop listening" and "repeat".</summary>
		private void AddLast(List<PerioItem> listItems,int index) {
			int countLeft=_listTokens.Count-index;
			if(countLeft==1 && GetWord(index)=="stop") {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Stop,First=index,End=index+1 });
			}
			if(countLeft==2 && CountWords(index,"stop listening")>0) {
				listItems.Add(new PerioItem { Kind=PerioItemKind.StopListening,First=index,End=index+2 });
			}
			if(countLeft==1 && GetWord(index)=="repeat") {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Repeat,First=index,End=index+1 });
			}
		}

		private bool IsLastFrom(int index) {
			if(index==_listTokens.Count) {
				return true;
			}
			List<PerioItem> listItems=new List<PerioItem>();
			AddLast(listItems,index);
			return listItems.Count>0;
		}

		#region Teeth and places
		private void AddTeeth(List<PerioItem> listItems,int index,PerioItem? itemBefore) {
			SpokenTooth? spokenTooth=SpokenDental.ReadNamedTooth(_listTokens,index,_numbering);
			if(spokenTooth!=null) {
				//"Two twelve" may be readings with the third not heard, so it is a tooth only with its side.
				bool isMiswritten=SpokenDental.IsToothByMishearing(_listTokens[index]) && _numbering!=ToothNumberingNomenclature.Palmer;
				AddTooth(listItems,index,index+spokenTooth.CountTokens,spokenTooth,isSideNeeded:isMiswritten || IsTwoPhrasesPossible(index+spokenTooth.CountTokens-1));
			}
			int countWords=GetWord(index)=="select" ? 1 : CountWords(index,"go to");
			if(countWords>0) {
				spokenTooth=SpokenDental.ReadNamedTooth(_listTokens,index+countWords,_numbering);
				if(spokenTooth!=null) {
					AddTooth(listItems,index,index+countWords+spokenTooth.CountTokens,spokenTooth,
						isSideNeeded:IsTwoPhrasesPossible(index+countWords+spokenTooth.CountTokens-1));
				}
				spokenTooth=SpokenDental.ReadToothNumber(_listTokens,index+countWords,_numbering);
				if(spokenTooth!=null) {
					AddTooth(listItems,index,index+countWords+spokenTooth.CountTokens,spokenTooth,
						isSideNeeded:IsTwoPhrasesPossible(index+countWords+spokenTooth.CountTokens-1));
				}
				return;
			}
			if(_numbering!=ToothNumberingNomenclature.Universal && _numbering!=ToothNumberingNomenclature.FDI) {
				return;
			}
			//"to 14 facial" for "tooth 14 facial". With "two" or "2" for "to", or without a side, it could be readings (from 20 on it always could: IsToothOrReadings).
			if((GetWord(index)=="to" || GetWord(index)=="too") && IsTwoDigits(index+1)) {
				spokenTooth=SpokenDental.ReadToothNumber(_listTokens,index+1,_numbering);
				if(spokenTooth!=null) {
					AddTooth(listItems,index,index+1+spokenTooth.CountTokens,spokenTooth,isSideNeeded:true);
				}
			}
			//"fourteen facial". After readings the number would be one of them, and below ten it always could be.
			if(IsTwoDigits(index) && itemBefore?.Kind!=PerioItemKind.Readings && itemBefore?.Kind!=PerioItemKind.RowReadings) {
				spokenTooth=SpokenDental.ReadToothNumber(_listTokens,index,_numbering);
				if(spokenTooth!=null) {
					AddTooth(listItems,index,index+spokenTooth.CountTokens,spokenTooth,isSideNeeded:true);
				}
			}
		}

		///<summary>In a joined phrase "tooth twenty" and the reading "one" after it are written as tooth 21, and "tooth one", "four" as tooth 14.</summary>
		private bool IsTwoPhrasesPossible(int indexNumber) {
			return _isJoined && _numbering==ToothNumberingNomenclature.Universal && IsTwoDigits(indexNumber)
				&& (_listTokens[indexNumber].IsDigits || (_listTokens[indexNumber].Number>20 && _listTokens[indexNumber].Number%10!=0));
		}

		private bool IsTwoDigits(int index) {
			return index<_listTokens.Count && _listTokens[index].Number!=null && _listTokens[index].Text.Length==2 && _listTokens[index].Number>=10;
		}

		private void AddTooth(List<PerioItem> listItems,int index,int indexPlace,SpokenTooth spokenTooth,bool isSideNeeded) {
			for(int count=0;count<=2;count++) {
				List<PerioPlace>? listPlaces=GetPlaces(indexPlace,count);
				if(listPlaces==null || (isSideNeeded && !listPlaces.Any(IsSide))) {
					continue;
				}
				listItems.Add(new PerioItem { Kind=PerioItemKind.Tooth,First=index,End=indexPlace+count,Tooth=spokenTooth.ToPermanent(),ListPlaces=listPlaces });
			}
		}

		private static bool IsSide(PerioPlace perioPlace) {
			return perioPlace==PerioPlace.Facial || perioPlace==PerioPlace.Lingual;
		}

		private PerioPlace? GetPlace(int index) {
			string word=GetWord(index);
			if(word=="mesial") {
				return PerioPlace.Mesial;
			}
			if(word=="distal") {
				return PerioPlace.Distal;
			}
			if(SpokenDental.IsFacial(word)) {
				return PerioPlace.Facial;
			}
			if(SpokenDental.IsLingual(word)) {
				return PerioPlace.Lingual;
			}
			return null;
		}

		///<summary>So many places from index on, or null: at most a side, and mesial or distal, in either order.</summary>
		private List<PerioPlace>? GetPlaces(int index,int count) {
			List<PerioPlace> listPlaces=new List<PerioPlace>();
			for(int i=0;i<count;i++) {
				PerioPlace? perioPlace=GetPlace(index+i);
				if(perioPlace==null || listPlaces.Any(x => IsSide(x)==IsSide(perioPlace.Value))) {
					return null;
				}
				listPlaces.Add(perioPlace.Value);
			}
			return listPlaces;
		}

		private void AddSide(List<PerioItem> listItems,int index,PerioItem? itemBefore) {
			PerioPlace? perioPlace=GetPlace(index);
			if(perioPlace==null || !IsSide(perioPlace.Value)) {
				return;
			}
			if(itemBefore!=null) {
				bool isPlaceGiven=itemBefore.ListPlaces.Count>0;
				if(isPlaceGiven && (itemBefore.Kind==PerioItemKind.Tooth || itemBefore.Kind==PerioItemKind.Flag || itemBefore.Kind==PerioItemKind.RowReadings
					|| itemBefore.Kind==PerioItemKind.Side))
				{
					return;//the side would belong to the place before it, or be a second one
				}
			}
			listItems.Add(new PerioItem { Kind=PerioItemKind.Side,First=index,End=index+1,ListPlaces=new List<PerioPlace> { perioPlace.Value } });
		}
		#endregion Teeth and places

		#region Numbers
		private void AddReadings(List<PerioItem> listItems,int index,PerioItem? itemBefore) {
			if(itemBefore?.Kind==PerioItemKind.Readings || itemBefore?.Kind==PerioItemKind.RowReadings) {
				return;//numbers are one run; after a row's numbers it cannot be known whether more are its own
			}
			foreach(int end in GetNumberEnds(index)) {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Readings,First=index,End=end,ListNumbers=_listTokens.GetRange(index,end-index) });
			}
		}

		///<summary>Where a run of numbers from index on can end: at its end, or before a "to" that may stand for "tooth".</summary>
		private List<int> GetNumberEnds(int index) {
			List<int> listEnds=new List<int>();
			bool hasNumber=false;
			int i=index;
			while(i<_listTokens.Count && (SpokenDental.GetNumber(_listTokens[i])!=null || _listTokens[i].IsDigits || _listTokens[i].Text=="plus")) {
				if(hasNumber && SpokenDental.IsToothByMishearing(_listTokens[i])) {
					listEnds.Add(i);
				}
				hasNumber|=_listTokens[i].IsDigits || _listTokens[i].IsNumberWord;
				i++;
			}
			if(hasNumber) {
				listEnds.Add(i);
			}
			return listEnds;
		}
		#endregion Numbers

		#region Rows, flags and skips
		private void AddRows(List<PerioItem> listItems,int index) {
			for(int i=0;i<_arrayRows.Length;i++) {
				int countWords=CountWords(index,_arrayRows[i].Item1);
				if(countWords==0) {
					continue;
				}
				PerioSequenceType row=_arrayRows[i].Item2;
				int next=index+countWords;
				//Alone it changes the row and stays there, so nothing but the end may follow it.
				if(row==PerioSequenceType.Probing || IsLastFrom(next)) {
					listItems.Add(new PerioItem { Kind=PerioItemKind.Row,First=index,End=next,Row=row });
				}
				if(row==PerioSequenceType.Probing || _isJoined) {
					return;//in a joined phrase the numbers after a row may be the next phrase's: one time in that row, or from then on, or not in it at all
				}
				for(int count=0;count<=2;count++) {
					List<PerioPlace>? listPlaces=GetPlaces(next,count);
					if(listPlaces==null) {
						continue;
					}
					foreach(int end in GetNumberEnds(next+count)) {
						List<SpokenToken> listNumbers=_listTokens.GetRange(next+count,end-next-count);
						listItems.Add(new PerioItem { Kind=PerioItemKind.RowReadings,First=index,End=end,Row=row,ListNumbers=listNumbers,ListPlaces=listPlaces });
						if(count>0) {
							continue;
						}
						for(int countAfter=1;countAfter<=2;countAfter++) {
							List<PerioPlace>? listPlacesAfter=GetPlaces(end,countAfter);
							if(listPlacesAfter!=null) {
								listItems.Add(new PerioItem { Kind=PerioItemKind.RowReadings,First=index,End=end+countAfter,Row=row,ListNumbers=listNumbers,
									ListPlaces=listPlacesAfter });
							}
						}
					}
				}
				return;
			}
		}

		private void AddFlags(List<PerioItem> listItems,int index,PerioItem? itemBefore) {
			int next=index;
			if(itemBefore!=null && GetWord(next)=="and") {
				next++;
			}
			if(GetWord(next)=="mark") {
				next++;
			}
			BleedingFlags flag;
			switch(GetWord(next)) {
				case "bleeding":
					flag=BleedingFlags.Blood;
					break;
				case "suppuration":
					flag=BleedingFlags.Suppuration;
					break;
				case "plaque":
					flag=BleedingFlags.Plaque;
					break;
				case "calculus":
					flag=BleedingFlags.Calculus;
					break;
				default:
					return;
			}
			next++;
			for(int count=0;count<=1;count++) {
				List<PerioPlace>? listPlaces=GetPlaces(next,count);
				if(listPlaces!=null) {
					listItems.Add(new PerioItem { Kind=PerioItemKind.Flag,First=index,End=next+count,Flag=flag,ListPlaces=listPlaces });
				}
			}
		}

		private void AddSkips(List<PerioItem> listItems,int index) {
			if(GetWord(index)=="missing") {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Skip,First=index,End=index+1 });
				return;
			}
			if(GetWord(index)!="skip") {
				return;
			}
			int countWords=Math.Max(CountWords(index,"skip this tooth"),CountWords(index,"skip current tooth"));
			if(countWords>0) {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Skip,First=index,End=index+countWords });
				return;
			}
			listItems.Add(new PerioItem { Kind=PerioItemKind.Skip,First=index,End=index+1 });
			if(index+1<_listTokens.Count && SpokenDental.IsToothByMishearing(_listTokens[index+1])) {
				return;
			}
			SpokenTooth? spokenTooth=SpokenDental.ReadNamedTooth(_listTokens,index+1,_numbering);
			if(spokenTooth!=null) {
				listItems.Add(new PerioItem { Kind=PerioItemKind.Skip,First=index,End=index+1+spokenTooth.CountTokens,Tooth=spokenTooth.ToPermanent() });
			}
		}
		#endregion Rows, flags and skips
	}
}
