// One way of reading a phrase (the items of PerioGrammar), walked through the exam without touching it: what it would enter, where it would end, or why it
// cannot be meant (SCRIBE-5; docs/port-notes/SCRIBE-5.md, "The grammar as built"). PerioReader enters a phrase only when one walk alone succeeds.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	internal sealed class PerioWalk {
		///<summary>More numbers than anyone says in the four seconds of a phrase: the recogniser is repeating itself.</summary>
		private const int MAX_READINGS=15;
		private const int MAX_VALUE=19;
		private static readonly PerioSurf[] _arraySurfs={ PerioSurf.MB,PerioSurf.B,PerioSurf.DB,PerioSurf.ML,PerioSurf.L,PerioSurf.DL };
		private readonly ToothNumberingNomenclature _numbering;
		private readonly PerioReaderOptions _options;
		private readonly PerioReader.State _state;
		private readonly string _text;
		private readonly List<SpokenToken> _listTokens;
		private readonly bool _isJoined;
		private readonly PerioSequenceType _rowAtStart;
		private readonly HashSet<Tuple<PerioSite,BleedingFlags>> _hashSetFlagsSaid=new HashSet<Tuple<PerioSite,BleedingFlags>>();
		private bool _isToothNamed;
		private bool _isRowNamed;
		///<summary>True when the readings of ListLast are of this phrase.</summary>
		private bool _isLastOfPhrase;
		private string _words="";
		private PerioItem? _itemBefore;

		public IPerioPath Path { get; }
		public PerioSite? PositionBefore { get; }
		public PerioSite? Position { get; private set; }
		public List<PerioAction> ListActions { get; }=new List<PerioAction>();
		public PerioNotReadReason Reason { get; private set; }
		public List<int> ListNumbersHeard { get; private set; }=new List<int>();
		public IReadOnlyList<PerioReadingAt>? ListRepeated { get; private set; }
		public bool IsPauseSaid { get; private set; }
		///<summary>For PastEndOfSide.</summary>
		public int CountSitesLeft { get; private set; }
		public List<PerioSite> ListSitesToCheck { get; }=new List<PerioSite>();
		public int? MaybeTooth { get; private set; }
		///<summary>How far the words made sense, to choose the reason that is told when no way of reading the phrase holds.</summary>
		public int CountTokensRead { get; private set; }
		///<summary>What the cells would hold after the phrase, for those it changes.</summary>
		public Dictionary<PerioSite,int?> DictValues { get; }=new Dictionary<PerioSite,int?>();
		public Dictionary<PerioSite,BleedingFlags> DictFlags { get; }=new Dictionary<PerioSite,BleedingFlags>();
		public HashSet<int> HashSetSkipped { get; }=new HashSet<int>();

		public PerioReader.State StateAfter {
			get {
				return _state;
			}
		}

		///<summary>True when "undo" takes this phrase back: any but the commands, also one that found everything as it asked for.</summary>
		public bool IsChanged { get; private set; }

		public PerioWalk(IPerioPath perioPath,PerioSite? position,ToothNumberingNomenclature numbering,PerioReaderOptions options,PerioReader.State state,string text,List<SpokenToken> listTokens,
			bool isJoined)
		{
			Path=perioPath;
			_numbering=numbering;
			_options=options;
			_state=state.Copy();
			_text=text;
			_listTokens=listTokens;
			_isJoined=isJoined;
			PositionBefore=position;
			Position=PositionBefore;
			_rowAtStart=Position?.Row??PerioSequenceType.Probing;
		}

		public void Do(List<PerioItem> listItems) {
			for(int i=0;i<listItems.Count;i++) {
				SpokenToken tokenFirst=_listTokens[listItems[i].First];
				SpokenToken tokenLast=_listTokens[listItems[i].End-1];
				_words=_text.Substring(tokenFirst.Start,tokenLast.Start+tokenLast.Length-tokenFirst.Start);
				Reason=DoItem(listItems[i]);
				if(Reason!=PerioNotReadReason.None) {
					return;
				}
				CountTokensRead=listItems[i].End;
				_itemBefore=listItems[i];
				IsChanged|=listItems[i].Kind!=PerioItemKind.Repeat && listItems[i].Kind!=PerioItemKind.Stop && listItems[i].Kind!=PerioItemKind.StopListening
					&& !(listItems[i].Kind==PerioItemKind.Go && listItems[i].Word=="triplets");
			}
		}

		///<summary>Two ways of reading a phrase that enter the same and end in the same place are one.</summary>
		public string GetSignature() {
			IEnumerable<string> listEntries=ListActions.Where(x => x.Kind!=PerioActionKind.Move).Select(x => x.ToString()).OrderBy(x => x,StringComparer.Ordinal);
			return string.Join("|",listEntries)+"|"+Position+"|"+_state.Trust+"|"+_state.IsAtEnd;
		}

		private PerioNotReadReason DoItem(PerioItem item) {
			switch(item.Kind) {
				case PerioItemKind.Tooth:
					return DoTooth(item);
				case PerioItemKind.Side:
					return DoSide(item.ListPlaces[0]==PerioPlace.Facial);
				case PerioItemKind.Readings:
					return DoReadings(item);
				case PerioItemKind.Row:
					return DoRow(item.Row);
				case PerioItemKind.RowReadings:
					return DoRowReadings(item);
				case PerioItemKind.Flag:
					return DoFlag(item);
				case PerioItemKind.Skip:
					return DoSkip(item.Tooth);
				case PerioItemKind.NextTooth:
					return DoNextTooth();
				case PerioItemKind.Go:
					return DoGo(item.Word);
				case PerioItemKind.Repeat:
					ListRepeated=_state.ListRepeat.ToList();
					ListActions.Add(PerioAction.CreateCommand(PerioCommand.Repeat,_words));
					return PerioNotReadReason.None;
				case PerioItemKind.Stop:
					TellOpenSide(null);
					ListActions.Add(PerioAction.CreateCommand(PerioCommand.Stop,_words));
					return PerioNotReadReason.None;
				case PerioItemKind.StopListening:
					IsPauseSaid=true;
					ListActions.Add(PerioAction.CreateCommand(PerioCommand.StopListening,_words));
					return PerioNotReadReason.None;
				default:
					return PerioNotReadReason.NotUnderstood;
			}
		}

		#region The chart, with this phrase on it
		private int? GetReading(PerioSite perioSite) {
			return DictValues.TryGetValue(perioSite,out int? value) ? value : Path.GetReading(perioSite);
		}

		private BleedingFlags GetFlags(PerioSite perioSite) {
			return DictFlags.TryGetValue(perioSite,out BleedingFlags flags) ? flags : Path.GetFlags(perioSite);
		}

		private bool IsSkipped(int tooth) {
			return HashSetSkipped.Contains(tooth) || Path.IsSkipped(tooth);
		}

		///<summary>The next site, past teeth this phrase skipped; null at the end.</summary>
		private PerioSite? GetNext(PerioSite perioSite) {
			PerioSite perioSiteFrom=perioSite;
			for(int i=0;i<200;i++) {//more than the 192 sites there are
				PerioSite? perioSiteNext=Path.GetNext(perioSiteFrom);
				if(perioSiteNext==null || perioSiteNext.Value==perioSiteFrom) {
					return null;
				}
				if(!HashSetSkipped.Contains(perioSiteNext.Value.Tooth)) {
					return perioSiteNext;
				}
				perioSiteFrom=perioSiteNext.Value;
			}
			return null;
		}

		///<summary>The first site of the next side on the path, or null.</summary>
		private PerioSite? GetNextSide(PerioSite perioSite) {
			PerioSite? perioSiteNext=GetNext(perioSite);
			for(int i=0;i<3 && perioSiteNext!=null && perioSiteNext.Value.IsSameSide(perioSite);i++) {
				perioSiteNext=GetNext(perioSiteNext.Value);
			}
			return perioSiteNext;
		}

		///<summary>The sites of this side from here on, in the order they are entered: three from the first.</summary>
		private List<PerioSite> GetSitesLeft(PerioSite perioSite) {
			List<PerioSite> listPerioSites=new List<PerioSite> { perioSite };
			while(listPerioSites.Count<3) {
				PerioSite? perioSiteNext=GetNext(listPerioSites[listPerioSites.Count-1]);
				if(perioSiteNext==null || !perioSiteNext.Value.IsSameSide(perioSite)) {
					break;
				}
				listPerioSites.Add(perioSiteNext.Value);
			}
			return listPerioSites;
		}

		///<summary>The first site of a side without a reading, or its first when all have one.</summary>
		private PerioSite GetFirstEmptyOfSide(PerioSite perioSiteFirst) {
			foreach(PerioSite perioSite in GetSitesLeft(perioSiteFirst)) {
				if(GetReading(perioSite)==null) {
					return perioSite;
				}
			}
			return perioSiteFirst;
		}

		private static PerioSurf GetSurf(bool isFacial,PerioPlace? perioPlace) {
			if(perioPlace==PerioPlace.Mesial) {
				return isFacial ? PerioSurf.MB : PerioSurf.ML;
			}
			if(perioPlace==PerioPlace.Distal) {
				return isFacial ? PerioSurf.DB : PerioSurf.DL;
			}
			return isFacial ? PerioSurf.B : PerioSurf.L;
		}
		#endregion The chart, with this phrase on it

		#region Position
		///<summary>Goes to a site. What was read before is not what is said next.</summary>
		private void Go(PerioSite perioSite) {
			Position=perioSite;
			_state.IsAtEnd=false;
			_state.ListLast.Clear();
			_state.HashSetRowSites.Clear();
			_state.IsSubjectUnclear=false;
			_state.IsToothDoubted=false;
			_state.ListParts.Clear();
			_state.IsSideOpen=false;
			_state.IsSiteNamed=false;
			_isLastOfPhrase=false;
		}

		///<summary>The operator goes elsewhere, or stops, with a place left on a side they began: a number may have been missed there. Not told of the side they go to,
		///which they say again.</summary>
		private void TellOpenSide(PerioSite? perioSiteTo) {
			if(_state.IsSideOpen) {
				ListSitesToCheck.AddRange(_state.ListParts.Where(x => perioSiteTo==null || !x.IsSameSide(perioSiteTo.Value)));
			}
		}

		///<summary>Goes by the chart's own path to a site of another tooth, or in it.</summary>
		private void GoOn(PerioSite perioSite) {
			PerioSite? perioSiteFrom=Position;
			Go(perioSite);
			_state.IsToothDoubted=IsDoubted(perioSiteFrom,perioSite);
		}

		///<summary>True when the operator may not believe the chart goes from the one tooth to the other: a lost phrase may have skipped the tooth it goes to, or taken
		///back the skipping of one beside its way (PerioReaderOptions.IsSkipDoubtedAfterLoss).</summary>
		private bool IsDoubted(PerioSite? perioSiteFrom,PerioSite perioSiteTo) {
			if(perioSiteFrom!=null && perioSiteFrom.Value.Tooth==perioSiteTo.Tooth && perioSiteFrom.Value.IsFacial==perioSiteTo.IsFacial) {
				return _state.IsToothDoubted;
			}
			if(_state.IsSkipDoubted && !_state.HashSetNamed.Contains(perioSiteTo.Tooth) && !_state.HashSetRead.Contains(perioSiteTo.Tooth)) {
				return true;
			}
			int toothFrom=perioSiteFrom?.Tooth??perioSiteTo.Tooth;
			int toothLow=Math.Min(toothFrom,perioSiteTo.Tooth)-1;
			int toothHigh=Math.Max(toothFrom,perioSiteTo.Tooth)+1;
			return _state.HashSetSkipsDoubted.Any(x => x>=toothLow && x<=toothHigh);
		}

		private PerioNotReadReason CheckPosition() {
			if(_state.Trust==PerioTrust.None) {
				return PerioNotReadReason.ToothNotKnown;
			}
			if(_state.Trust==PerioTrust.SideUnknown) {
				return PerioNotReadReason.SideNotKnown;
			}
			if(_state.IsToothDoubted) {
				return PerioNotReadReason.ToothNotKnown;
			}
			return Position==null ? PerioNotReadReason.NoPosition : PerioNotReadReason.None;
		}

		private PerioNotReadReason DoTooth(PerioItem item) {
			int tooth=item.Tooth??-1;
			if(tooth==-1) {
				return PerioNotReadReason.NotUnderstood;
			}
			if(IsSkipped(tooth)) {
				return PerioNotReadReason.ToothSkipped;
			}
			bool isSideKnown=true;
			bool isFacial=Position?.IsFacial??true;
			if(item.ListPlaces.Contains(PerioPlace.Facial)) {
				isFacial=true;
			}
			else if(item.ListPlaces.Contains(PerioPlace.Lingual)) {
				isFacial=false;
			}
			else {
				//The side in force, unless a lost phrase may have changed it, the path has just turned to the other side, or the row has no lingual.
				isSideKnown=_state.Trust==PerioTrust.Known && Position!=null && !_state.IsSideChangedByRow
					&& (_state.ListLast.Count==0 || _state.ListLast[_state.ListLast.Count-1].Site.IsFacial==isFacial);
			}
			PerioSite? perioSite=Path.GetFirst(tooth,isFacial,PerioSequenceType.Probing);
			if(perioSite==null) {
				return PerioNotReadReason.NoPosition;
			}
			if(item.ListPlaces.Contains(PerioPlace.Mesial) || item.ListPlaces.Contains(PerioPlace.Distal)) {
				if(!isSideKnown) {
					return PerioNotReadReason.SideNotKnown;
				}
				perioSite=new PerioSite(tooth,GetSurf(isFacial,item.ListPlaces.Contains(PerioPlace.Mesial) ? PerioPlace.Mesial : PerioPlace.Distal));
			}
			TellOpenSide(perioSite);
			Go(perioSite.Value);
			_state.IsSiteNamed=item.ListPlaces.Contains(PerioPlace.Mesial) || item.ListPlaces.Contains(PerioPlace.Distal);
			_state.HashSetNamed.Add(tooth);
			_state.Trust=isSideKnown ? PerioTrust.Known : PerioTrust.SideUnknown;
			_state.IsSideChangedByRow=false;
			_isToothNamed=true;
			_isRowNamed=false;
			ListActions.Add(PerioAction.CreateMove(perioSite.Value,_words));
			return PerioNotReadReason.None;
		}

		private PerioNotReadReason DoSide(bool isFacial) {
			if(_state.Trust==PerioTrust.None) {
				return PerioNotReadReason.ToothNotKnown;
			}
			if(Position==null) {
				return PerioNotReadReason.NoPosition;
			}
			if(_state.IsSubjectUnclear) {
				return PerioNotReadReason.WhichTooth;
			}
			int tooth=Position.Value.Tooth;
			if(_state.ListLast.Count>0) {
				//The tooth just read, or the one the chart has gone on to? Said in one breath with the readings it is the former.
				if(!_isLastOfPhrase || _isJoined) {
					return PerioNotReadReason.WhichTooth;
				}
				if(_state.IsSideOpen || GetSitesLeft(_state.ListLast[_state.ListLast.Count-1].Site).Count>1) {
					return PerioNotReadReason.CountOfReadings;//"three two lingual": a number was missed, or "3 facial" is no reading
				}
				tooth=_state.ListLast[_state.ListLast.Count-1].Site.Tooth;
			}
			else if(_state.IsToothDoubted) {
				return PerioNotReadReason.ToothNotKnown;
			}
			PerioSite? perioSite=Path.GetFirst(tooth,isFacial,Position.Value.Row);
			if(perioSite==null) {
				return PerioNotReadReason.NoSuchRow;
			}
			Go(perioSite.Value);
			_state.Trust=PerioTrust.Known;
			_state.IsSideChangedByRow=false;
			ListActions.Add(PerioAction.CreateMove(perioSite.Value,_words));
			return PerioNotReadReason.None;
		}

		private PerioNotReadReason DoNextTooth() {
			PerioNotReadReason reason=CheckPosition();
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			if(_state.ListLast.Count>0 || _state.IsSubjectUnclear) {
				return PerioNotReadReason.WhichTooth;//the chart is already there: one tooth on, or two?
			}
			PerioSite? perioSite=_state.IsAtEnd ? null : GetNextSide(Position!.Value);
			if(perioSite==null) {
				return PerioNotReadReason.EndOfPath;
			}
			GoOn(perioSite.Value);
			ListActions.Add(PerioAction.CreateMove(perioSite.Value,_words));
			return PerioNotReadReason.None;
		}

		private PerioNotReadReason DoSkip(int? toothNamed) {
			if(toothNamed==-1) {
				return PerioNotReadReason.NotUnderstood;
			}
			if(toothNamed==null) {
				if(_state.Trust==PerioTrust.None) {
					return PerioNotReadReason.ToothNotKnown;
				}
				if(_state.IsAtEnd) {
					return PerioNotReadReason.EndOfPath;
				}
				if(_state.IsToothDoubted) {
					return PerioNotReadReason.ToothNotKnown;
				}
				if(Position==null) {
					return PerioNotReadReason.NoPosition;
				}
			}
			int tooth=toothNamed??Position!.Value.Tooth;
			if(IsSkipped(tooth)) {
				//Nothing to do for "skip tooth one", which does not move; a current tooth is only skipped when the operator clicked there.
				return toothNamed==null ? PerioNotReadReason.ToothSkipped : PerioNotReadReason.None;
			}
			if(_arraySurfs.Any(x => GetReading(new PerioSite(tooth,x))!=null)) {
				return PerioNotReadReason.ToothHasReadings;
			}
			HashSetSkipped.Add(tooth);
			_state.HashSetSkippedByVoice.Add(tooth);
			ListActions.Add(PerioAction.CreateSkip(tooth,isOn:true,_words));
			if(_state.Trust==PerioTrust.None || Position==null || Position.Value.Tooth!=tooth) {
				return PerioNotReadReason.None;
			}
			bool isAfterReadings=_state.ListLast.Count>0;
			PerioSite? perioSiteNext=GetNext(Position.Value);
			if(perioSiteNext==null) {
				_state.IsAtEnd=true;
				return PerioNotReadReason.None;
			}
			GoOn(perioSiteNext.Value);
			_state.IsSubjectUnclear=isAfterReadings;
			return PerioNotReadReason.None;
		}

		///<summary>The commands that move by cells or clear them.</summary>
		private PerioNotReadReason DoGo(string word) {
			if(word=="triplets") {
				ListActions.Add(PerioAction.CreateCommand(Path.IsThreeAtATime ? PerioCommand.TripletsOff : PerioCommand.TripletsOn,_words));
				return PerioNotReadReason.None;
			}
			if(_state.ListLast.Count>0 && (word=="back" || word=="backspace")) {
				_state.IsToothDoubted=false;//back to the tooth just read, which is known
			}
			PerioNotReadReason reason=CheckPosition();
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			if(word=="backspace") {
				return DoBackspace();
			}
			PerioSite perioSite=Position!.Value;
			if(word=="delete") {
				Clear(perioSite);
				Go(perioSite);
				return PerioNotReadReason.None;
			}
			if(word=="resume path") {
				PerioSite? perioSiteEmpty=Path.GetFirstEmpty();
				if(perioSiteEmpty==null) {
					return PerioNotReadReason.EndOfPath;
				}
				perioSite=perioSiteEmpty.Value;
				_state.IsSideChangedByRow=false;
				TellOpenSide(perioSite);
			}
			else if(word=="left" || word=="right") {
				int countCells=Path.IsThreeAtATime ? 3 : 1;//the keys go three cells at a time with Triplets
				for(int i=0;i<countCells;i++) {
					PerioSite? perioSiteBeside=Path.GetBeside(perioSite,isRight:word=="right");
					if(perioSiteBeside==null || perioSiteBeside.Value==perioSite) {
						return PerioNotReadReason.EndOfPath;
					}
					perioSite=perioSiteBeside.Value;
				}
			}
			else {//back: to the first site of this side, or from there to the side before it
				PerioSite? perioSiteFirst=Path.GetFirst(perioSite.Tooth,perioSite.IsFacial,perioSite.Row);
				if(perioSiteFirst!=null && perioSiteFirst.Value==perioSite && !_state.IsAtEnd) {
					PerioSite? perioSiteBefore=Path.GetPrevious(perioSite);
					if(perioSiteBefore==null || perioSiteBefore.Value==perioSite) {
						return PerioNotReadReason.EndOfPath;
					}
					perioSiteFirst=Path.GetFirst(perioSiteBefore.Value.Tooth,perioSiteBefore.Value.IsFacial,perioSite.Row);
				}
				if(perioSiteFirst==null) {
					return PerioNotReadReason.NoSuchRow;
				}
				perioSite=perioSiteFirst.Value;
			}
			GoOn(perioSite);
			ListActions.Add(PerioAction.CreateMove(perioSite,_words));
			return PerioNotReadReason.None;
		}

		private PerioNotReadReason DoBackspace() {
			int countCells=Path.IsThreeAtATime ? 3 : 1;
			List<PerioSite> listParts=_state.ListParts.ToList();
			for(int i=0;i<countCells;i++) {
				PerioSite perioSite=Position!.Value;
				if(!_state.IsAtEnd) {//at the end the chart stays on the last reading, which is then the one to take out
					PerioSite? perioSitePrevious=Path.GetPrevious(perioSite);
					if(perioSitePrevious==null || perioSitePrevious.Value==perioSite) {
						return PerioNotReadReason.EndOfPath;
					}
					perioSite=perioSitePrevious.Value;
				}
				Clear(perioSite);
				GoOn(perioSite);
				listParts.Remove(perioSite);
			}
			_state.ListParts=listParts;
			_state.IsSideOpen=listParts.Count>0;
			return PerioNotReadReason.None;
		}

		private void Clear(PerioSite perioSite) {
			DictValues[perioSite]=null;
			ListActions.Add(PerioAction.CreateClear(perioSite,_words));
		}
		#endregion Position

		#region Numbers
		///<summary>The numbers of a run, for a row. ListNumbersHeard gets what was heard also when they cannot be entered.</summary>
		private PerioNotReadReason GetValues(List<SpokenToken> listNumbers,PerioSequenceType row,List<int> listValues) {
			ListNumbersHeard=new List<int>();
			List<bool> listPluses=new List<bool>();
			int countTeens=0;
			bool isPlus=false;
			PerioNotReadReason reason=PerioNotReadReason.None;
			for(int i=0;i<listNumbers.Count;i++) {
				SpokenToken token=listNumbers[i];
				if(token.Text=="plus") {
					if(isPlus || row!=PerioSequenceType.GingMargin || i==listNumbers.Count-1) {
						return PerioNotReadReason.NotUnderstood;
					}
					isPlus=true;
					continue;
				}
				int countBefore=ListNumbersHeard.Count;
				if(!token.IsDigits) {
					ListNumbersHeard.Add(SpokenDental.GetNumber(token)??0);
				}
				else if(token.Text.Length==1 || (token.Text.Length==2 && token.Text[0]=='1')) {
					ListNumbersHeard.Add(token.Number??0);//"12" is twelve: whether 1 and 2 were said cannot be known, and then the count is one short
				}
				else {
					for(int k=0;k<token.Text.Length;k++) {
						if(token.Text[k]=='1' && k+1<token.Text.Length) {
							countTeens++;
							ListNumbersHeard.Add(1);
							k++;
						}
						ListNumbersHeard.Add(token.Text[k]-'0');
					}
				}
				for(int k=countBefore;k<ListNumbersHeard.Count;k++) {
					listPluses.Add(isPlus);
				}
				if(isPlus && (ListNumbersHeard.Count!=countBefore+1 || ListNumbersHeard[countBefore]>9)) {
					reason=PerioNotReadReason.ValueOutOfRange;
				}
				isPlus=false;
			}
			if(ListNumbersHeard.Count>MAX_READINGS) {
				return PerioNotReadReason.CountOfReadings;
			}
			if(countTeens>=3) {
				return PerioNotReadReason.Ambiguous;//"101112": six readings, or ten, eleven and twelve
			}
			int max=MAX_VALUE;
			if(row==PerioSequenceType.Mobility) {
				max=Math.Min(max,_options.MaxMobility);
			}
			else if(row==PerioSequenceType.Furcation) {
				max=Math.Min(max,_options.MaxFurcation);
			}
			if(ListNumbersHeard.Any(x => x>max)) {
				reason=PerioNotReadReason.ValueOutOfRange;
			}
			if(listPluses.Count>1 && listPluses[0] && listPluses.Contains(false)) {
				return PerioNotReadReason.Ambiguous;//"plus two two one": of the first, or of all three?
			}
			for(int i=0;i<ListNumbersHeard.Count;i++) {
				listValues.Add(ListNumbersHeard[i]+(listPluses[i] && ListNumbersHeard[i]>0 ? 100 : 0));
			}
			return reason;
		}

		private PerioNotReadReason DoReadings(PerioItem item) {
			PerioNotReadReason reason=CheckPosition();
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			if(_state.IsAtEnd) {
				return PerioNotReadReason.EndOfPath;
			}
			if(_isToothNamed && !_isRowNamed && _rowAtStart!=PerioSequenceType.Probing) {
				return PerioNotReadReason.WhichRow;
			}
			PerioSite perioSite=Position!.Value;
			List<int> listValues=new List<int>();
			reason=GetValues(item.ListNumbers,perioSite.Row,listValues);
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			int countLeft=GetSitesLeft(perioSite).Count;
			bool isMobility=perioSite.Row==PerioSequenceType.Mobility;
			if(Path.IsThreeAtATime && !isMobility) {
				if(listValues.Count!=1 || countLeft!=3) {
					return PerioNotReadReason.CountOfReadings;
				}
				listValues=new List<int> { listValues[0],listValues[0],listValues[0] };
			}
			else if(isMobility) {
				if(listValues.Count!=1) {
					return PerioNotReadReason.CountOfReadings;
				}
			}
			else if(!IsCountRight(listValues.Count,countLeft)) {
				if(countLeft<3 && listValues.Count>countLeft && !_options.IsWholeSideRequired) {
					CountSitesLeft=countLeft;
					return PerioNotReadReason.PastEndOfSide;
				}
				return PerioNotReadReason.CountOfReadings;
			}
			if(!isMobility && IsAnotherMeaning(item,listValues.Count,countLeft)) {
				return PerioNotReadReason.Ambiguous;
			}
			SetMaybeTooth(item,perioSite,countLeft);
			bool isPart=!isMobility && !(countLeft==3 && listValues.Count%3==0);
			if(!isPart) {
				_state.ListParts.Clear();
			}
			else if(!_state.IsSiteNamed) {
				_state.ListParts.AddRange(GetSitesLeft(perioSite).Take(listValues.Count));
			}
			_state.IsSideOpen=isPart && listValues.Count<countLeft && _state.ListParts.Count>0;
			_state.IsSiteNamed=_state.IsSiteNamed && listValues.Count<countLeft;
			_state.ListLast.Clear();
			_state.HashSetRowSites.Clear();
			_state.IsSubjectUnclear=false;
			for(int i=0;i<listValues.Count;i++) {
				if(_state.IsToothDoubted) {
					return PerioNotReadReason.ToothNotKnown;
				}
				if(!Enter(perioSite,listValues[i])) {
					return PerioNotReadReason.SaidTwice;
				}
				_state.HashSetRead.Add(perioSite.Tooth);
				_state.ListLast.Add(new PerioReadingAt(perioSite,listValues[i]));
				PerioSite? perioSiteNext=GetNext(perioSite);
				if(perioSiteNext==null) {
					if(i<listValues.Count-1) {
						return PerioNotReadReason.EndOfPath;
					}
					_state.IsAtEnd=true;
					break;
				}
				_state.IsToothDoubted=IsDoubted(perioSite,perioSiteNext.Value);
				perioSite=perioSiteNext.Value;
			}
			Position=perioSite;
			_isLastOfPhrase=true;
			_state.ListRepeat=_state.ListLast.ToList();
			return PerioNotReadReason.None;
		}

		///<summary>As many as the side has sites left, or fewer unless whole sides are required; from its first site also whole sides. Never past the end of a side
		///begun with fewer: then a number was missed.</summary>
		private bool IsCountRight(int count,int countLeft) {
			return count==countLeft || (count<countLeft && !_options.IsWholeSideRequired) || (countLeft==3 && count%3==0);
		}

		///<summary>Fewer readings than three say little by themselves, so everything else they may be is looked for.</summary>
		private bool IsAnotherMeaning(PerioItem item,int count,int countLeft) {
			PerioItemKind? kindBefore=_itemBefore?.Kind;
			if(item.ListNumbers.Count(x => x.Text!="plus")==1 && (kindBefore==PerioItemKind.Skip || kindBefore==PerioItemKind.NextTooth)) {
				if(ListNumbersHeard.Count<3) {
					return true;//"skip four", "next tooth 14"
				}
			}
			if(Path.IsThreeAtATime) {
				return false;
			}
			if(count<3) {
				bool isPlaceBefore=kindBefore==null || kindBefore==PerioItemKind.Side || kindBefore==PerioItemKind.Row
					|| (kindBefore==PerioItemKind.Tooth && _itemBefore!.ListPlaces.Count>0) || (kindBefore==PerioItemKind.Flag && _isLastOfPhrase);
				if(!isPlaceBefore) {
					return true;//"tooth twenty one two three": 21 and 2 3, or 20 and 1 2 3. "Tooth 21 facial 2 3" is clear
				}
			}
			SpokenToken tokenFirst=item.ListNumbers[0];
			if(item.ListNumbers.Count==1 && tokenFirst.Text.Length==2 && countLeft==3 && SpokenDental.IsToothOfTwoDigits(tokenFirst.Text,_numbering)) {
				return true;//"fourteen", "32": more likely the tooth than how a side begins
			}
			//"12 3" is twelve and three, or one, two and three. "10" is ten: nobody reads a zero after a one.
			int countTeens=item.ListNumbers.Count(x => x.IsDigits && x.Text.Length==2 && x.Text[0]=='1' && x.Text!="10");
			for(int i=1;i<=countTeens;i++) {
				if(IsCountRight(count+i,countLeft)) {
					return true;
				}
			}
			return false;
		}

		///<summary>"Tooth fourteen" is written "214" at times, and "tooth three" as "2 3". Refusing them would refuse ordinary readings, so the window only highlights
		///them, and only those that are seldom readings: a last digit that is 0 or at least three away from the one before it, or two numbers alone.</summary>
		private void SetMaybeTooth(PerioItem item,PerioSite perioSite,int countLeft) {
			if(item.First!=0 || countLeft!=3 || Path.IsThreeAtATime || perioSite.Row!=PerioSequenceType.Probing || ListNumbersHeard[0]!=2 || ListNumbersHeard.Any(x => x>9)) {
				return;
			}
			string label="";
			if(ListNumbersHeard.Count==2 && _numbering==ToothNumberingNomenclature.Universal) {
				label=ListNumbersHeard[1].ToString(CultureInfo.InvariantCulture);
			}
			else if(ListNumbersHeard.Count%3==0 && (ListNumbersHeard[2]==0 || Math.Abs(ListNumbersHeard[2]-ListNumbersHeard[1])>=3)) {
				label=(ListNumbersHeard[1]*10+ListNumbersHeard[2]).ToString(CultureInfo.InvariantCulture);
				if(!SpokenDental.IsToothOfTwoDigits(label,_numbering)) {
					return;
				}
			}
			if(label=="" || label=="0") {
				return;
			}
			int tooth=Tooth.ToInt(Tooth.Parse(label,_numbering));
			if(tooth!=perioSite.Tooth && !IsSkipped(tooth)) {
				MaybeTooth=tooth;
			}
		}

		///<summary>False when this phrase has already entered a value there.</summary>
		private bool Enter(PerioSite perioSite,int value) {
			if(DictValues.ContainsKey(perioSite)) {
				return false;
			}
			DictValues[perioSite]=value;
			ListActions.Add(PerioAction.CreateReading(perioSite,value,_words));
			return true;
		}
		#endregion Numbers

		#region Rows and flags
		///<summary>The site a row or a flag said now is about: the tooth just read, else the current one. Null, with the reason, when that is not known.</summary>
		private PerioSite? GetSubject(out PerioNotReadReason reason) {
			reason=PerioNotReadReason.None;
			if(_state.Trust==PerioTrust.None) {
				reason=PerioNotReadReason.ToothNotKnown;
			}
			else if(_state.IsSubjectUnclear) {
				reason=PerioNotReadReason.WhichTooth;
			}
			else if(Position==null) {
				reason=PerioNotReadReason.NoPosition;
			}
			else if(_state.IsToothDoubted && _state.ListLast.Count==0) {
				reason=PerioNotReadReason.ToothNotKnown;
			}
			if(reason!=PerioNotReadReason.None) {
				return null;
			}
			return _state.ListLast.Count>0 ? _state.ListLast[_state.ListLast.Count-1].Site : Position;
		}

		///<summary>A row alone: goes to its first empty site for the tooth just read, and stays in the row. Probing is where the position already is, or back to it.
		///</summary>
		private PerioNotReadReason DoRow(PerioSequenceType row) {
			PerioNotReadReason reason=CheckPosition();
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			_isRowNamed=true;
			if(row==PerioSequenceType.Probing && Position!.Value.Row==PerioSequenceType.Probing) {
				ListActions.Add(PerioAction.CreateMove(Position.Value,_words));
				return PerioNotReadReason.None;
			}
			if(PerioMeasures.IsCalculatedSequence(row)) {
				return PerioNotReadReason.NoSuchRow;
			}
			//Back to probing goes by the cell the row has gone on to, which is the tooth whose turn it is; the other rows by the tooth just read.
			PerioSite? perioSiteSubject=row==PerioSequenceType.Probing ? Position : GetSubject(out reason);
			if(perioSiteSubject==null) {
				return reason;
			}
			PerioSite? perioSite=GetFirstOfRow(perioSiteSubject.Value.Tooth,perioSiteSubject.Value.IsFacial,row);
			if(perioSite==null) {
				return PerioNotReadReason.NoSuchRow;
			}
			bool isSideChangedByRow=_state.IsSideChangedByRow || perioSite.Value.IsFacial!=perioSiteSubject.Value.IsFacial;
			Go(GetFirstEmptyOfSide(perioSite.Value));
			_state.IsSideChangedByRow=isSideChangedByRow;
			if(row==PerioSequenceType.Probing && isSideChangedByRow) {
				_state.Trust=PerioTrust.SideUnknown;
				_state.IsSideChangedByRow=false;
			}
			ListActions.Add(PerioAction.CreateMove(Position!.Value,_words));
			return PerioNotReadReason.None;
		}

		///<summary>Mobility has one cell for a tooth, among the facial rows, and an upper tooth's only MGJ row is facial.</summary>
		private PerioSite? GetFirstOfRow(int tooth,bool isFacial,PerioSequenceType row) {
			PerioSite? perioSite=Path.GetFirst(tooth,isFacial,row);
			if(perioSite==null && !isFacial && (row==PerioSequenceType.Mobility || row==PerioSequenceType.MGJ)) {
				perioSite=Path.GetFirst(tooth,isFacial:true,row);
			}
			return perioSite;
		}

		///<summary>A row with its numbers: they go to the tooth just read, and the position stays where it was.</summary>
		private PerioNotReadReason DoRowReadings(PerioItem item) {
			if(PerioMeasures.IsCalculatedSequence(item.Row)) {
				return PerioNotReadReason.NoSuchRow;
			}
			PerioSite? perioSiteSubject=GetSubject(out PerioNotReadReason reason);
			if(perioSiteSubject==null) {
				return reason;
			}
			if(Position!.Value.Row!=PerioSequenceType.Probing) {
				return PerioNotReadReason.WhichTooth;//working along a row, and a row named with numbers: the tooth just entered, or the next?
			}
			List<int> listValues=new List<int>();
			reason=GetValues(item.ListNumbers,item.Row,listValues);
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			reason=GetSitesOfRow(item,perioSiteSubject.Value,listValues.Count,out List<PerioSite> listPerioSites);
			if(reason!=PerioNotReadReason.None) {
				return reason;
			}
			if(Path.IsThreeAtATime && listValues.Count==1 && listPerioSites.Count==3) {
				listValues=new List<int> { listValues[0],listValues[0],listValues[0] };
			}
			if(listValues.Count!=listPerioSites.Count) {
				return PerioNotReadReason.CountOfReadings;
			}
			if(listPerioSites.Any(x => _state.HashSetRowSites.Contains(x))) {
				return PerioNotReadReason.WhichTooth;//entered there since the last probing readings: a correction, or the next tooth?
			}
			_state.ListRepeat=new List<PerioReadingAt>();
			for(int i=0;i<listPerioSites.Count;i++) {
				if(!Enter(listPerioSites[i],listValues[i])) {
					return PerioNotReadReason.SaidTwice;
				}
				_state.HashSetRowSites.Add(listPerioSites[i]);
				_state.ListRepeat.Add(new PerioReadingAt(listPerioSites[i],listValues[i]));
			}
			return PerioNotReadReason.None;
		}

		///<summary>The sites a row's numbers are for: the one named, or the three of the side.</summary>
		private PerioNotReadReason GetSitesOfRow(PerioItem item,PerioSite perioSiteSubject,int countValues,out List<PerioSite> listPerioSites) {
			listPerioSites=new List<PerioSite>();
			int tooth=perioSiteSubject.Tooth;
			bool isMobility=item.Row==PerioSequenceType.Mobility;
			if(isMobility && item.ListPlaces.Count>0) {
				return PerioNotReadReason.NotUnderstood;
			}
			bool isFacialSaid=item.ListPlaces.Contains(PerioPlace.Facial);
			bool isLingualSaid=item.ListPlaces.Contains(PerioPlace.Lingual);
			if(!isMobility && !isFacialSaid && !isLingualSaid && _state.Trust!=PerioTrust.Known) {
				return PerioNotReadReason.SideNotKnown;
			}
			bool isFacial=isFacialSaid || (!isLingualSaid && perioSiteSubject.IsFacial);
			PerioSite? perioSiteFirst=isLingualSaid ? Path.GetFirst(tooth,isFacial:false,item.Row) : GetFirstOfRow(tooth,isFacial,item.Row);
			if(perioSiteFirst==null) {
				return PerioNotReadReason.NoSuchRow;
			}
			if(isMobility) {
				listPerioSites.Add(perioSiteFirst.Value);
				return PerioNotReadReason.None;
			}
			isFacial=perioSiteFirst.Value.IsFacial;
			bool isMesial=item.ListPlaces.Contains(PerioPlace.Mesial);
			if(isMesial || item.ListPlaces.Contains(PerioPlace.Distal)) {
				listPerioSites.Add(new PerioSite(tooth,GetSurf(isFacial,isMesial ? PerioPlace.Mesial : PerioPlace.Distal),item.Row));
				return PerioNotReadReason.None;
			}
			if(countValues==1 && item.ListPlaces.Count>0) {//a side with one number: its middle site
				if(Path.IsThreeAtATime) {
					return PerioNotReadReason.Ambiguous;//or the number for all three
				}
				listPerioSites.Add(new PerioSite(tooth,GetSurf(isFacial,null),item.Row));
				return PerioNotReadReason.None;
			}
			if(countValues==1 && !Path.IsThreeAtATime) {
				return PerioNotReadReason.WhichSite;
			}
			if(countValues!=1 && Path.IsThreeAtATime) {
				return PerioNotReadReason.CountOfReadings;
			}
			listPerioSites=GetSitesLeft(perioSiteFirst.Value);
			return PerioNotReadReason.None;
		}

		private PerioNotReadReason DoFlag(PerioItem item) {
			PerioSite? perioSiteSubject=GetSubject(out PerioNotReadReason reason);
			if(perioSiteSubject==null) {
				return reason;
			}
			List<PerioSite> listPerioSites=new List<PerioSite>();
			if(item.ListPlaces.Count>0) {
				PerioPlace perioPlace=item.ListPlaces[0];
				bool isSideSaid=perioPlace==PerioPlace.Facial || perioPlace==PerioPlace.Lingual;
				if(!isSideSaid && (_state.Trust!=PerioTrust.Known || _state.IsSideChangedByRow)) {
					return PerioNotReadReason.SideNotKnown;
				}
				bool isFacial=isSideSaid ? perioPlace==PerioPlace.Facial : perioSiteSubject.Value.IsFacial;
				listPerioSites.Add(new PerioSite(perioSiteSubject.Value.Tooth,GetSurf(isFacial,isSideSaid ? (PerioPlace?)null : perioPlace)));
			}
			else if(_state.ListLast.Count>0 && _state.ListLast[0].Site.Row==PerioSequenceType.Probing) {
				PerioSite perioSiteLast=perioSiteSubject.Value;
				if(_options.IsFlagOnLastThree || Path.IsThreeAtATime) {
					listPerioSites.AddRange(_state.ListLast.Select(x => x.Site).Where(x => x.IsSameSide(perioSiteLast)));
				}
				else {
					listPerioSites.Add(perioSiteLast);
				}
			}
			else if(_state.ListLast.Count==0 && _state.Trust==PerioTrust.Known && Position!.Value.Row==PerioSequenceType.Probing
				&& GetReading(Position.Value)!=null)
			{
				listPerioSites.Add(Position.Value);
			}
			else {
				return PerioNotReadReason.WhichSite;
			}
			bool isOn=listPerioSites.Any(x => (GetFlags(x) & item.Flag)==0);//said again it is taken off, as the chart's buttons and the voice commands do
			for(int i=0;i<listPerioSites.Count;i++) {
				if(!_hashSetFlagsSaid.Add(Tuple.Create(listPerioSites[i],item.Flag))) {
					return PerioNotReadReason.SaidTwice;
				}
				BleedingFlags flags=GetFlags(listPerioSites[i]);
				DictFlags[listPerioSites[i]]=isOn ? flags|item.Flag : flags&~item.Flag;
				ListActions.Add(PerioAction.CreateFlag(listPerioSites[i],item.Flag,isOn,_words));
			}
			return PerioNotReadReason.None;
		}
		#endregion Rows and flags
	}
}
