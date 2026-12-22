// What the conditions reader gives (SCRIBE-2; docs/specs/scribe-structured-entry.md, section 4): the items said, what changed in earlier ones, what is doubted, and
// what was not read, as it was said, for a person to enter. What is said is patient data: it is in the Words here and nowhere else, never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Speech.Readers {
	public enum ConditionKind {
		///<summary>The tooth is missing.</summary>
		MissingTooth,
		///<summary>Work found in the mouth: Existing Other, or Existing Current Provider when "done here" was said.</summary>
		ExistingWork,
		///<summary>What the provider found, with no treatment planned for it.</summary>
		Finding,
		///<summary>Treatment planned. Only of a drafted treatment (SCRIBE-4): the readers never give it.</summary>
		PlannedTreatment,
		///<summary>Treatment said to be done. Only of a drafted treatment (SCRIBE-4): the readers never give it.</summary>
		CompletedTreatment,
	}

	///<summary>A tooth's part in a bridge.</summary>
	public enum BridgeRole {
		///<summary>Not of a bridge.</summary>
		None,
		Abutment,
		Pontic,
		///<summary>Of a bridge whose pontics were not said. It is never worked out.</summary>
		NotSaid,
	}

	///<summary>Why an item that was read is to be looked at before it is saved. Each is a mark, and a marked item is not ticked.</summary>
	[Flags]
	public enum ConditionDoubt {
		None=0,
		///<summary>"To fourteen" was heard for "tooth fourteen".</summary>
		ToothMisheard=1,
		///<summary>"Three missing": the third tooth, or a count?</summary>
		MayBeCount=2,
		///<summary>Words said right before it were not understood; they may change its meaning ("she needs a", "crown on fourteen").</summary>
		AfterWordsNotRead=4,
		///<summary>A phrase before it was lost.</summary>
		AfterLostPhrase=8,
		///<summary>What was said next may belong to its tooth ("crown on fourteen and nineteen", "missing").</summary>
		MayBelongToNext=16,
		///<summary>Words about treatment were said with it or right before or after it.</summary>
		MayBePlanned=32,
		///<summary>The number may have been cut in two ("twenty", "three").</summary>
		NumberCut=64,
		///<summary>A bridge, and which teeth are its pontics was not said.</summary>
		PonticsNotSaid=128,
		///<summary>A tooth said alone after a pause, taken for one more of the list before it.</summary>
		TakenForList=256,
		///<summary>A correction was begun and not understood.</summary>
		CorrectionNotRead=512,
	}

	///<summary>Why words were not read.</summary>
	public enum ConditionNotReadReason {
		NotUnderstood,
		///<summary>They can be read in more than one way.</summary>
		Ambiguous,
		///<summary>A tooth without what it has, or work without its tooth, and nothing followed that completes it.</summary>
		Incomplete,
		///<summary>They are about treatment: planned, needed, or done today. For Dictate Treatment (SCRIBE-4), never an observation.</summary>
		Treatment,
		///<summary>A question.</summary>
		Question,
		///<summary>A correction with nothing before it that it can be about.</summary>
		NothingToCorrect,
		///<summary>A phrase was lost: there are no words.</summary>
		Lost,
	}

	///<summary>One thing said of one tooth, area or arch. Immutable; a correction makes a new one with the same Id.</summary>
	public sealed class SpokenCondition {
		///<summary>From 1, in the order read. It stays when the item is corrected.</summary>
		public int Id { get; internal set; }
		///<summary>Items of one statement ("missing one, sixteen and seventeen") have the same number.</summary>
		public int StatementNum { get; internal set; }
		public ConditionKind Kind { get; internal set; }
		///<summary>As the database has it (Universal: "14", "A"), or "" for an area.</summary>
		public string ToothNum { get; internal set; }="";
		///<summary>UR, UL, LL or LR; U or L for an arch; "" for none.</summary>
		public string Area { get; internal set; }="";
		///<summary>The whole mouth: a night guard, a generalized finding.</summary>
		public bool IsMouth { get; internal set; }
		///<summary>The teeth a partial denture replaces, when they were said.</summary>
		public IReadOnlyList<string> ListTeethReplaced { get; internal set; }=Array.Empty<string>();
		///<summary>The letters said, in the order M O I D B F L, or "". Not yet fitted to the tooth (ObservationItems).</summary>
		public string Surfaces { get; internal set; }="";
		///<summary>For existing work, a key of WorkWords; otherwise "".</summary>
		public string WorkKey { get; internal set; }="";
		public BridgeRole BridgeRole { get; internal set; }
		///<summary>"Done here" was said.</summary>
		public bool IsDoneHere { get; internal set; }
		public ConditionDoubt Doubts { get; internal set; }
		///<summary>The words of the statement, as they were transcribed; after a correction, with the corrected words in their place.</summary>
		public string Words { get; internal set; }="";
		///<summary>Where those words begin in ConditionsReader.Text.</summary>
		public int Start { get; internal set; }
		public int Length { get; internal set; }

		internal SpokenCondition Copy() {
			return (SpokenCondition)MemberwiseClone();
		}

		///<summary>True when both say the same of the same place (doubts and words aside).</summary>
		public bool IsSameAs(SpokenCondition other) {
			return Kind==other.Kind && ToothNum==other.ToothNum && Area==other.Area && IsMouth==other.IsMouth && Surfaces==other.Surfaces && WorkKey==other.WorkKey
				&& BridgeRole==other.BridgeRole && IsDoneHere==other.IsDoneHere && string.Join(",",ListTeethReplaced)==string.Join(",",other.ListTeethReplaced);
		}

		///<summary>Words said are never written out by accident.</summary>
		public override string ToString() {
			return nameof(SpokenCondition);
		}
	}

	///<summary>Words given back as they were said.</summary>
	public sealed class WordsNotRead {
		public ConditionNotReadReason Reason { get; }
		public string Words { get; }
		///<summary>Where they begin in ConditionsReader.Text.</summary>
		public int Start { get; }
		public int Length { get; }

		internal WordsNotRead(ConditionNotReadReason reason,string words,int start) {
			Reason=reason;
			Words=words;
			Start=start;
			Length=words.Length;
		}

		public override string ToString() {
			return nameof(WordsNotRead);
		}
	}

	///<summary>The answer to a phrase, a transcript or Finish. Apply it whole, with ObservationItems.Apply.</summary>
	public sealed class ConditionReading {
		internal readonly List<SpokenCondition> ListAdded=new List<SpokenCondition>();
		internal readonly List<SpokenCondition> ListChanged=new List<SpokenCondition>();
		internal readonly List<int> ListRemoved=new List<int>();
		internal readonly List<WordsNotRead> ListNotRead=new List<WordsNotRead>();

		public IReadOnlyList<SpokenCondition> Added {
			get {
				return ListAdded;
			}
		}

		///<summary>Earlier items as they are now: corrected, continued, or newly doubted. By Id.</summary>
		public IReadOnlyList<SpokenCondition> Changed {
			get {
				return ListChanged;
			}
		}

		///<summary>The Ids of earlier items taken back.</summary>
		public IReadOnlyList<int> Removed {
			get {
				return ListRemoved;
			}
		}

		public IReadOnlyList<WordsNotRead> NotRead {
			get {
				return ListNotRead;
			}
		}

		///<summary>"Undo" was said and done.</summary>
		public bool IsUndone { get; internal set; }
		///<summary>"Stop" was said: end the mode.</summary>
		public bool IsStop { get; internal set; }
		///<summary>Words that wait for what follows ("existing crown on"), or "". Show them, so nothing said seems to be gone.</summary>
		public string WordsHeld { get; internal set; }="";
	}
}
