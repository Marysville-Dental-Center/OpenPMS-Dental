// Turns spoken perio readings, already transcribed to text, into entries on the chart (SCRIBE-5; docs/specs/scribe-structured-entry.md, section 3; the
// grammar as built is in docs/port-notes/SCRIBE-5.md). A grammar and a state, with no window, database or microphone.
//
// The rule everything here follows: a wrong reading on a patient's chart is far worse than one not read. So
// - a phrase is entered whole or not at all;
// - every way of reading a phrase is worked out to the end, and it is entered only when exactly one is left;
// - after a phrase that was lost or not understood nothing is entered until a tooth is named or the operator sets the position;
// - nothing is guessed, and no gap is filled.
// What is said is patient data: it is in the answer's Words and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>Reads one exam. Not thread safe: use it from the window's thread. It starts not knowing the position: call PositionSet when the mode starts with a
	///cell selected, and each time the operator moves the selection; ValueTyped when what they typed moved it; OptionChanged when they did something else.</summary>
	public sealed class PerioReader {
		private const int MAX_PARSES=200;
		private const int MAX_HISTORY=500;
		private readonly ToothNumberingNomenclature _numbering;
		private readonly PerioReaderOptions _options;
		private State _state=new State();
		private readonly List<Entry> _listEntries=new List<Entry>();
		///<summary>Where the chart must be when the next phrase comes, unless _isExpectedKnown is false.</summary>
		private PerioSite? _siteExpected;
		private bool _isExpectedKnown;
		private long _sampleMoved;

		///<summary>The numbering is the practice's (PrefName.UseInternationalToothNumbers), passed in so that nothing here reads a preference.</summary>
		public PerioReader(ToothNumberingNomenclature numbering,PerioReaderOptions? options=null) {
			_numbering=numbering;
			_options=options??new PerioReaderOptions();
		}

		public PerioTrust Trust {
			get {
				return _state.Trust==PerioTrust.Known && _state.IsToothDoubted ? PerioTrust.ToothDoubted : _state.Trust;
			}
		}

		///<summary>True after "stop listening": only "start listening" is read.</summary>
		public bool IsPaused { get; private set; }

		#region Public methods
		///<summary>A new recording: its samples count from 0 again. What is known of the position stays, so a mode that ended on a loss does not start trusted.
		///</summary>
		public void RecordingStarted() {
			_sampleMoved=0;
		}

		///<summary>The operator clicked a cell, moved with the keys, typed a value, or started the mode with a cell selected: the chart's position is theirs, and
		///readings go there. atSample is PhraseCutter.SamplesTaken at that moment (add a block, for what the microphone has not given yet; 0 before anything was
		///recorded): a phrase begun before it belongs to the place before, and is not entered.</summary>
		///<returns>What PerioReading.SitesToCheck gives, of the place that was left: empty unless its last side was left with a place empty.</returns>
		public IReadOnlyList<PerioSite> PositionSet(long atSample) {
			IReadOnlyList<PerioSite> listPerioSitesToCheck=GetSitesOfOpenSide();
			_state=_state.CreateNew(PerioTrust.Known);
			_state.ListParts.Clear();
			_state.IsSideOpen=false;
			_isExpectedKnown=false;
			_sampleMoved=atSample;
			return listPerioSitesToCheck;
		}

		///<summary>The operator typed a value, and the chart went on by itself. As PositionSet: readings go on there. But "undo" may mean what was typed, which it cannot take back.
		///And when the chart is on another side now (isOnAnotherSide), a row, a flag, a side or "next tooth" may be about the tooth just typed or the one the chart is
		///at, so none is read until one is named.</summary>
		public IReadOnlyList<PerioSite> ValueTyped(long atSample,bool isOnAnotherSide) {
			IReadOnlyList<PerioSite> listPerioSitesToCheck=PositionSet(atSample);
			_listEntries.Clear();
			_state.IsSubjectUnclear=isOnAnotherSide;
			_state.IsToothDoubted=isOnAnotherSide && IsSkipConfirmationWanted;//the chart went there, and not the operator, who may believe that tooth is skipped
			return listPerioSitesToCheck;
		}

		///<summary>The operator changed how the chart takes what is said (an option, the advance order, the direction), marked teeth, or the exam was loaded again. A moment,
		///and not a position: a phrase begun before it is not entered, as with PositionSet, and what comes after it must name its tooth and side, because
		///nothing says that they looked at the cell selected. The tooth just read is not it.</summary>
		public IReadOnlyList<PerioSite> OptionChanged(long atSample) {
			IReadOnlyList<PerioSite> listPerioSitesToCheck=PositionSet(atSample);
			DropTrust(isSkipPossible:false);
			return listPerioSitesToCheck;
		}

		///<summary>True while the operator is to be asked whether the teeth marked skipped are right (PerioReading.IsSkipConfirmationWanted).</summary>
		public bool IsSkipConfirmationWanted {
			get {
				return _state.IsSkipDoubted || _state.HashSetSkipsDoubted.Count>0;
			}
		}

		///<summary>The teeth (1 to 32) the chart skips, for that question.</summary>
		public static List<int> GetSkippedTeeth(IPerioPath perioPath) {
			return Enumerable.Range(1,32).Where(x => perioPath.IsSkipped(x)).ToList();
		}

		///<summary>The operator has seen which teeth are skipped, after a phrase was lost, and it is right: the chart goes on by itself again
		///(PerioReaderOptions.IsSkipDoubtedAfterLoss).</summary>
		public void SkippedTeethConfirmed() {
			_state=_state.Copy();
			_state.IsSkipDoubted=false;
			_state.IsToothDoubted=false;
			_state.HashSetSkipsDoubted.Clear();
		}

		///<summary>The position is not known any more, for a reason of the window's (SCRIBE-5b): it could not do what the last answer said, a phrase begun before the
		///operator moved went on after it, or words were spoken that will never be transcribed. isSkipPossible: "skip" may have been among them.</summary>
		public void DropPosition(bool isSkipPossible) {
			DropTrust(isSkipPossible);
		}

		///<summary>Another exam: nothing before counts, and the position is not known until PositionSet.</summary>
		public void Reset() {
			_state=new State();
			_listEntries.Clear();
			_isExpectedKnown=false;
			IsPaused=false;
		}

		///<summary>An answer of the PhraseQueue.</summary>
		public PerioReading Read(PhraseHeard phraseHeard,IPerioPath perioPath) {
			if(phraseHeard==null) {
				throw new ArgumentNullException(nameof(phraseHeard));
			}
			if(!IsPaused && phraseHeard.Phrase.SpeechStart<_sampleMoved) {
				string words=(phraseHeard.Text??"").Trim();
				PerioCommand command=PerioGrammar.GetWholeCommand(SpokenDental.Tokenize(words));
				if(command!=PerioCommand.Stop && command!=PerioCommand.StopListening && command!=PerioCommand.ConfirmSkippedTeeth) {
					//The position stands, but what was said is not on the chart: "undo" may mean it, and it may have been "skip".
					_state=_state.Copy();
					_listEntries.Clear();
					if(phraseHeard.IsLost || PerioGrammar.IsSkipPossible(SpokenDental.Tokenize(words))) {
						DoubtSkips();
					}
					return CreateNotRead(PerioNotReadReason.SpokenBeforeMove,words);
				}
			}
			if(phraseHeard.IsLost) {
				return Lost();
			}
			return Read(phraseHeard.Text,perioPath,phraseHeard.IsJoined);
		}

		///<summary>A phrase was lost: no text will come for it.</summary>
		public PerioReading Lost() {
			if(IsPaused) {
				return CreateNotRead(PerioNotReadReason.Paused,"");
			}
			DropTrust(isSkipPossible:true);
			return CreateNotRead(PerioNotReadReason.Lost,"");
		}

		///<summary>Reads one phrase. isJoined: it was put together from phrases said one after another, so words side by side may not belong together. Text without
		///a word is a lost phrase.</summary>
		public PerioReading Read(string? text,IPerioPath perioPath,bool isJoined=false) {
			if(perioPath==null) {
				throw new ArgumentNullException(nameof(perioPath));
			}
			string words=(text??"").Trim();
			if(IsPaused) {
				if(PerioGrammar.GetWholeCommand(SpokenDental.Tokenize(words))!=PerioCommand.StartListening) {
					return CreateNotRead(PerioNotReadReason.Paused,"");
				}
			}
			else if(SpokenDental.IsSilence(words)) {
				return Lost();
			}
			bool isMovedUnannounced=_isExpectedKnown && _siteExpected!=perioPath.Current;
			if(isMovedUnannounced) {
				DropTrust(isSkipPossible:false);
			}
			_siteExpected=perioPath.Current;
			_isExpectedKnown=true;
			if(words.Length>SpokenDental.MAX_CHARS) {
				return Refuse(PerioNotReadReason.NotUnderstood,words,null);
			}
			List<SpokenToken> listTokens=SpokenDental.Tokenize(words);
			PerioCommand command=PerioGrammar.GetWholeCommand(listTokens);
			if(command==PerioCommand.Undo) {
				return Undo(perioPath,words);
			}
			if(command!=PerioCommand.None && command!=PerioCommand.Repeat) {
				return DoCommand(command,words);
			}
			PerioGrammar perioGrammar=new PerioGrammar(_numbering,listTokens,isJoined,MAX_PARSES);
			if(perioGrammar.IsToothOrReadings()) {
				return Refuse(PerioNotReadReason.Ambiguous,words,null);
			}
			List<List<PerioItem>> listParses=perioGrammar.Parse();
			PerioWalk? walkRead=Walk(listParses,perioPath,perioPath.Current,_state,words,listTokens,isJoined,out PerioWalk? walkFailed,out bool isAmbiguous);
			isAmbiguous|=listParses.Count>=MAX_PARSES;
			if(walkRead!=null && Trust!=PerioTrust.Known && perioPath.Current!=null) {
				//What cannot be entered now for want of a position may still be what was said: a phrase with two meanings has them also after a loss.
				PerioSite site=perioPath.Current.Value;
				State stateIfKnown=_state.Copy();
				stateIfKnown.Trust=PerioTrust.Known;
				stateIfKnown.IsToothDoubted=false;
				stateIfKnown.IsSkipDoubted=false;
				Walk(listParses,perioPath,perioPath.GetFirst(site.Tooth,site.IsFacial,site.Row),stateIfKnown,words,listTokens,isJoined,out _,out bool isAmbiguousIfKnown);
				isAmbiguous|=isAmbiguousIfKnown;
			}
			if(isAmbiguous) {
				return Refuse(PerioNotReadReason.Ambiguous,words,null);
			}
			if(walkRead==null) {
				if(walkFailed==null) {
					return Refuse(PerioNotReadReason.NotUnderstood,words,null);
				}
				PerioNotReadReason reason=walkFailed.Reason;
				if(isMovedUnannounced && reason==PerioNotReadReason.ToothNotKnown) {
					reason=PerioNotReadReason.PositionChanged;
				}
				if(reason==PerioNotReadReason.ToothSkipped && listParses.Exists(x => IsSkipOf(x,perioPath))) {
					//"Tooth one missing", and it is skipped already: the operator and the chart agree on that. Where to go on from there is still to be said.
					DropTrust(isSkipPossible:false);
					return CreateNotRead(reason,words);
				}
				PerioReading perioReading=Refuse(reason,words,walkFailed.ListNumbersHeard);
				if(reason==PerioNotReadReason.PastEndOfSide) {
					perioReading.SitesLeft=walkFailed.CountSitesLeft;
					perioReading.SitesToCheck=_state.ListParts.ToArray();
					_state.ListParts.Clear();//told
					_state.IsSideOpen=false;
				}
				return perioReading;
			}
			return Accept(walkRead,isJoined);
		}
		#endregion Public methods

		#region Private methods
		///<summary>What to look at when the operator leaves a side with a place empty (PerioReading.SitesToCheck).</summary>
		private IReadOnlyList<PerioSite> GetSitesOfOpenSide() {
			return _state.IsSideOpen ? _state.ListParts.ToArray() : Array.Empty<PerioSite>();
		}

		///<summary>Tries every way of reading a phrase. Gives one that can be entered, or null and the one that got furthest; ambiguous when there are several that do
		///not come to the same.</summary>
		private PerioWalk? Walk(List<List<PerioItem>> listParses,IPerioPath perioPath,PerioSite? position,State state,string words,List<SpokenToken> listTokens,
			bool isJoined,out PerioWalk? walkFailed,out bool isAmbiguous)
		{
			PerioWalk? walkRead=null;
			walkFailed=null;
			isAmbiguous=false;
			bool isToothUnclear=false;
			for(int i=0;i<listParses.Count;i++) {
				PerioWalk walk=new PerioWalk(perioPath,position,_numbering,_options,state,words,listTokens,isJoined);
				walk.Do(listParses[i]);
				if(walk.Reason!=PerioNotReadReason.None) {
					isToothUnclear|=walk.Reason==PerioNotReadReason.WhichTooth;
					if(walkFailed==null || walk.CountTokensRead>walkFailed.CountTokensRead) {
						walkFailed=walk;
					}
					continue;
				}
				if(walkRead!=null && walkRead.GetSignature()!=walk.GetSignature()) {
					isAmbiguous=true;
				}
				walkRead=walk;
			}
			//Another way makes sense too, and only of which tooth is not clear.
			isAmbiguous|=walkRead!=null && isToothUnclear;
			return walkRead;
		}

		///<summary>True for a phrase that is only "tooth one missing", of a tooth that is skipped.</summary>
		private static bool IsSkipOf(List<PerioItem> listItems,IPerioPath perioPath) {
			return listItems.Count==2 && listItems[0].Kind==PerioItemKind.Tooth && listItems[1].Kind==PerioItemKind.Skip && listItems[1].Tooth==null
				&& perioPath.IsSkipped(listItems[0].Tooth??-1);
		}

		private PerioReading Accept(PerioWalk walk,bool isJoined) {
			if(walk.IsChanged) {
				_listEntries.Add(new Entry(walk,_state,isJoined));
				if(_listEntries.Count>MAX_HISTORY) {
					_listEntries.RemoveAt(0);
				}
			}
			_state=walk.StateAfter;
			if(walk.ListActions.Exists(x => x.Command==PerioCommand.TripletsOn || x.Command==PerioCommand.TripletsOff)) {
				_listEntries.Clear();//"undo" would take back the phrase before it
			}
			_siteExpected=walk.Position;
			if(walk.IsPauseSaid) {
				IsPaused=true;
			}
			return new PerioReading(walk.ListActions,PerioNotReadReason.None,walk.Position,Trust,_state.IsAtEnd,listRepeated:walk.ListRepeated) {
				SitesToCheck=walk.ListSitesToCheck.ToArray(),MaybeTooth=walk.MaybeTooth,IsSkipConfirmationWanted=IsSkipConfirmationWanted
			};
		}

		///<summary>The position is not known any more, and what was lost cannot be taken back. isSkipPossible: it may have been "skip", or the "undo" of one.</summary>
		private void DropTrust(bool isSkipPossible) {
			_state=_state.CreateNew(PerioTrust.None);
			_state.IsSideOpen=_state.ListParts.Count>0;//how the side came out cannot be seen any more, so what was entered in parts is to be looked at
			_listEntries.Clear();
			if(isSkipPossible) {
				DoubtSkips();
			}
		}

		///<summary>Whether what was said, null for a lost phrase, may have been "skip" or the "undo" of one.</summary>
		internal static bool IsSkipPossible(string? words) {
			return words==null || SpokenDental.IsSilence(words) || PerioGrammar.IsSkipPossible(SpokenDental.Tokenize(words));
		}

		private void DoubtSkips() {
			if(!_options.IsSkipDoubtedAfterLoss) {
				return;
			}
			_state.IsSkipDoubted=true;
			_state.HashSetNamed.Clear();
			_state.HashSetSkipsDoubted.UnionWith(_state.HashSetSkippedByVoice);
		}

		///<summary>Not read, and so the position is not trusted any more.</summary>
		private PerioReading Refuse(PerioNotReadReason reason,string words,IReadOnlyList<int>? listNumbersHeard) {
			DropTrust(PerioGrammar.IsSkipPossible(SpokenDental.Tokenize(words)));
			return CreateNotRead(reason,words,listNumbersHeard);
		}

		private PerioReading CreateNotRead(PerioNotReadReason reason,string words,IReadOnlyList<int>? listNumbersHeard=null) {
			return new PerioReading(new[] { PerioAction.CreateNotRead(words) },reason,null,Trust,_state.IsAtEnd,listNumbersHeard) {
				IsSkipConfirmationWanted=IsSkipConfirmationWanted
			};
		}

		///<summary>The commands that are a whole phrase and touch neither the readings nor the position. They need no trusted position and give none.</summary>
		private PerioReading DoCommand(PerioCommand command,string words) {
			switch(command) {
				case PerioCommand.StopListening:
					IsPaused=true;
					break;
				case PerioCommand.StartListening:
					IsPaused=false;
					break;
				case PerioCommand.TripletsOn:
				case PerioCommand.TripletsOff:
					_listEntries.Clear();//"undo" would take back the phrase before it
					break;
				case PerioCommand.ConfirmSkippedTeeth:
					SkippedTeethConfirmed();
					break;
				case PerioCommand.CreateExam:
				case PerioCommand.CopyPreviousExam:
					Reset();
					break;
			}
			bool isEnd=command==PerioCommand.Stop || command==PerioCommand.StopListening;
			return new PerioReading(new[] { PerioAction.CreateCommand(command,words) },PerioNotReadReason.None,null,Trust,_state.IsAtEnd) {
				SitesToCheck=isEnd ? GetSitesOfOpenSide() : Array.Empty<PerioSite>(),
				IsSkipConfirmationWanted=IsSkipConfirmationWanted
			};
		}

		///<summary>Takes back everything the last phrase did, and goes back to where it was said.</summary>
		private PerioReading Undo(IPerioPath perioPath,string words) {
			if(_state.Trust!=PerioTrust.Known) {
				//The operator may mean the phrase that was lost or not read. Taking back the one before it would take out what is right, or bring back what it corrected.
				return Refuse(PerioNotReadReason.ToothNotKnown,words,null);
			}
			if(_listEntries.Count==0) {
				return Refuse(PerioNotReadReason.NothingToUndo,words,null);
			}
			Entry entry=_listEntries[_listEntries.Count-1];
			if(entry.IsJoined) {
				//Two phrases to the operator, who means the second; what is of which cannot be told, and going back too far would put the next readings there.
				return Refuse(PerioNotReadReason.Ambiguous,words,null);
			}
			if(!entry.IsAsLeft(perioPath)) {
				return Refuse(PerioNotReadReason.ChangedSince,words,null);
			}
			_listEntries.RemoveAt(_listEntries.Count-1);
			List<PerioAction> listActions=new List<PerioAction> { PerioAction.CreateCommand(PerioCommand.Undo,words) };
			listActions.AddRange(entry.GetActionsBack(words));
			_state=entry.StateBefore;
			_siteExpected=entry.PositionBefore;
			return new PerioReading(listActions,PerioNotReadReason.None,entry.PositionBefore,Trust,_state.IsAtEnd) {
				IsSkipConfirmationWanted=IsSkipConfirmationWanted
			};
		}
		#endregion Private methods

		#region Nested classes
		///<summary>What is known between phrases. Never changed once a phrase is done with it: a walk makes its own.</summary>
		internal sealed class State {
			public PerioTrust Trust=PerioTrust.None;
			public bool IsAtEnd;
			///<summary>The readings entered on the way since the position was last set, named or moved: what a flag or a row said next is about. Their tooth is not the
			///chart's current one, which has already gone on.</summary>
			public List<PerioReadingAt> ListLast=new List<PerioReadingAt>();
			///<summary>What rows other than the one of the position (recession, furcation) got since ListLast changed. A second time there may mean the next tooth.
			///</summary>
			public HashSet<PerioSite> HashSetRowSites=new HashSet<PerioSite>();
			///<summary>A tooth was skipped right after readings, or a value was typed and the chart went on to another side: what is said next may be about either.</summary>
			public bool IsSubjectUnclear;
			///<summary>The row in force has only facial sites, and was asked for from a lingual.</summary>
			public bool IsSideChangedByRow;
			public List<PerioReadingAt> ListRepeat=new List<PerioReadingAt>();
			///<summary>The chart has gone on to a tooth the operator may believe is skipped, or past one they may believe is not.</summary>
			public bool IsToothDoubted;
			///<summary>A phrase was lost that may have been "skip", so an unread tooth may be one the operator believes is skipped.</summary>
			public bool IsSkipDoubted;
			///<summary>Teeth named since the last such loss, and teeth with readings said in this exam: the operator does not believe those skipped.</summary>
			public HashSet<int> HashSetNamed=new HashSet<int>();
			public HashSet<int> HashSetRead=new HashSet<int>();
			public HashSet<int> HashSetSkippedByVoice=new HashSet<int>();
			///<summary>Of those, the ones whose "undo" may have been lost.</summary>
			public HashSet<int> HashSetSkipsDoubted=new HashSet<int>();

			///<summary>The sites of phrases of fewer than three readings, since the last that came out even: if one of them had a number missed, all after it are one
			///place off.</summary>
			public List<PerioSite> ListParts=new List<PerioSite>();
			///<summary>The side of the last of them has a place left, unless the operator named the site: then one reading is what they wanted.</summary>
			public bool IsSideOpen;
			public bool IsSiteNamed;

			///<summary>A new position: only what holds for the whole exam is kept, and what is still to be told of the place before.</summary>
			public State CreateNew(PerioTrust perioTrust) {
				State state=Copy();
				state.Trust=perioTrust;
				state.IsAtEnd=false;
				state.ListLast.Clear();
				state.HashSetRowSites.Clear();
				state.IsSubjectUnclear=false;
				state.IsSideChangedByRow=false;
				state.IsToothDoubted=false;
				state.IsSiteNamed=false;
				return state;
			}

			public State Copy() {
				State state=(State)MemberwiseClone();
				state.ListLast=new List<PerioReadingAt>(ListLast);
				state.HashSetRowSites=new HashSet<PerioSite>(HashSetRowSites);
				state.ListRepeat=new List<PerioReadingAt>(ListRepeat);
				state.ListParts=new List<PerioSite>(ListParts);
				state.HashSetNamed=new HashSet<int>(HashSetNamed);
				state.HashSetRead=new HashSet<int>(HashSetRead);
				state.HashSetSkippedByVoice=new HashSet<int>(HashSetSkippedByVoice);
				state.HashSetSkipsDoubted=new HashSet<int>(HashSetSkipsDoubted);
				return state;
			}
		}

		///<summary>What one phrase changed, for undo.</summary>
		private sealed class Entry {
			public State StateBefore { get; }
			public PerioSite? PositionBefore { get; }
			private readonly List<Tuple<PerioSite,int?,int?>> _listValues=new List<Tuple<PerioSite,int?,int?>>();
			private readonly List<Tuple<PerioSite,BleedingFlags,BleedingFlags>> _listFlags=new List<Tuple<PerioSite,BleedingFlags,BleedingFlags>>();
			private readonly List<int> _listSkips;

			public bool IsJoined { get; }

			public Entry(PerioWalk walk,State stateBefore,bool isJoined) {
				StateBefore=stateBefore;
				IsJoined=isJoined;
				PositionBefore=walk.PositionBefore;
				foreach(KeyValuePair<PerioSite,int?> pair in walk.DictValues) {
					_listValues.Add(Tuple.Create(pair.Key,walk.Path.GetReading(pair.Key),pair.Value));
				}
				foreach(KeyValuePair<PerioSite,BleedingFlags> pair in walk.DictFlags) {
					_listFlags.Add(Tuple.Create(pair.Key,walk.Path.GetFlags(pair.Key),pair.Value));
				}
				_listSkips=walk.HashSetSkipped.ToList();
			}

			///<summary>True when the chart still holds what the phrase left there.</summary>
			public bool IsAsLeft(IPerioPath perioPath) {
				return _listValues.All(x => perioPath.GetReading(x.Item1)==x.Item3)
					&& _listFlags.All(x => perioPath.GetFlags(x.Item1)==x.Item3)
					&& _listSkips.All(x => perioPath.IsSkipped(x));
			}

			public List<PerioAction> GetActionsBack(string words) {
				List<PerioAction> listActions=new List<PerioAction>();
				for(int i=0;i<_listSkips.Count;i++) {
					listActions.Add(PerioAction.CreateSkip(_listSkips[i],isOn:false,words));
				}
				for(int i=0;i<_listValues.Count;i++) {
					int? value=_listValues[i].Item2;
					listActions.Add(value==null ? PerioAction.CreateClear(_listValues[i].Item1,words)
						: PerioAction.CreateReading(_listValues[i].Item1,value.Value,words));
				}
				for(int i=0;i<_listFlags.Count;i++) {
					BleedingFlags flagsChanged=_listFlags[i].Item2^_listFlags[i].Item3;
					foreach(BleedingFlags flag in new[] { BleedingFlags.Blood,BleedingFlags.Suppuration,BleedingFlags.Plaque,BleedingFlags.Calculus }) {
						if((flagsChanged & flag)!=0) {
							listActions.Add(PerioAction.CreateFlag(_listFlags[i].Item1,flag,(_listFlags[i].Item2 & flag)!=0,words));
						}
					}
				}
				return listActions;
			}
		}
		#endregion Nested classes
	}
}
