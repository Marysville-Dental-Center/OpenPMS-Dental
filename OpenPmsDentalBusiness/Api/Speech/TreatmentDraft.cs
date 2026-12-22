// SCRIBE-4 (docs/specs/scribing.md, 7.1): the draft of a dictated treatment as it was read (DictationDraftReader.ReadTreatment): what a language model wrote, each field within its
// bounds and checked against the lists sent; what did not pass is left out of the item and named in its Faults. It is a proposal, for ObservationItems.AddDraft.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDentalBusiness.Api.Speech {
	///<summary>What of an item was not valid. The field is then empty, and a person settles it.</summary>
	[Flags]
	public enum TreatmentDraftFault {
		None=0,
		///<summary>Not one of the four kinds.</summary>
		Kind=1,
		///<summary>Not teeth of the practice's numbering.</summary>
		Tooth=2,
		Surfaces=4,
		Area=8,
		///<summary>A code that was not sent.</summary>
		Code=16,
		Units=32,
		Priority=64,
		Prognosis=128,
		///<summary>A text over its bounds: only its beginning is kept.</summary>
		TextTooLong=256,
		///<summary>A field of another type than it has.</summary>
		Shape=512,
		///<summary>It holds the placeholder of something of the patient's that was taken out before sending.</summary>
		TakenOut=1024,
		///<summary>"Done here", and its words are not in the dictation: not taken over.</summary>
		DoneHere=2048,
		///<summary>The words it rests on name teeth, and not each of its own is among them (SCRIBE-4b): the quote is in the dictation, and the item may be of another tooth all the
		///same.</summary>
		OtherTooth=4096,
		///<summary>Haderup numbering, treatment planned or done: the sign gives the jaw, and the API finds the quoted words without signs ("6-" where "6+" was said,
		///docs/port-notes/SCRIBE-API.md). A person checks it.</summary>
		Jaw=8192,
		///<summary>The words name a quadrant, arch or sextant, and not its own.</summary>
		OtherArea=16384,
		///<summary>The words name surfaces, and not each of its own is among them.</summary>
		OtherSurfaces=32768,
	}

	///<summary>One item as drafted. Immutable.</summary>
	public sealed class TreatmentDraftItem {
		///<summary>PlannedTreatment, CompletedTreatment, ExistingWork or Finding; with Faults.Kind, Finding, and not to be used.</summary>
		public ConditionKind Kind { get; internal set; }
		///<summary>As the database has them (Universal), in the order of the mouth when they were said as a range.</summary>
		public IReadOnlyList<string> ListTeeth { get; internal set; }=Array.Empty<string>();
		///<summary>"3-5": the teeth between were not named.</summary>
		public bool IsRange { get; internal set; }
		///<summary>M O I D B F L V, each once.</summary>
		public string Surfaces { get; internal set; }="";
		///<summary>UR UL LL LR, 1 to 6 for a sextant, U L, or "".</summary>
		public string Area { get; internal set; }="";
		///<summary>One of the codes sent, or 0.</summary>
		public long CodeNum { get; internal set; }
		public int Units { get; internal set; }=1;
		///<summary>One of those sent, or 0.</summary>
		public long PriorityDefNum { get; internal set; }
		public long PrognosisDefNum { get; internal set; }
		///<summary>The finding in the provider's words, "" for none.</summary>
		public string Words { get; internal set; }="";
		///<summary>What else was said of it.</summary>
		public string Note { get; internal set; }="";
		///<summary>"Porcelain or zirconia?"</summary>
		public string Question { get; internal set; }="";
		public bool IsDoneHere { get; internal set; }
		///<summary>The API found all it rests on in the dictation, and so did the program.</summary>
		public bool IsVerified { get; internal set; }
		///<summary>Those found, as places in the dictation as it is shown.</summary>
		public IReadOnlyList<DictationQuote> Quotes { get; internal set; }=Array.Empty<DictationQuote>();
		///<summary>The dictation's own words at those places, not the draft's.</summary>
		public string WordsQuoted { get; internal set; }="";
		///<summary>Those words say plainly that it was done (TreatmentSaid.IsSaidDone). A completed line does not tick itself without it.</summary>
		public bool IsSaidDone { get; internal set; }
		public TreatmentDraftFault Faults { get; internal set; }

		///<summary>What was said is never written out by accident.</summary>
		public override string ToString() {
			return nameof(TreatmentDraftItem);
		}
	}

	public sealed class TreatmentDraft {
		public IReadOnlyList<TreatmentDraftItem> Items { get; }
		///<summary>The note on the plan, or of the procedure done, for the visit's note; null when there is none.</summary>
		public DictationDraftText? Note { get; }
		///<summary>What the draft asks of the whole. Listed for staff; nothing waits for them.</summary>
		public IReadOnlyList<string> Questions { get; }
		public ToothNumberingNomenclature Numbering { get; }

		public TreatmentDraft(IReadOnlyList<TreatmentDraftItem> listItems,DictationDraftText? note,IReadOnlyList<string> listQuestions,ToothNumberingNomenclature numbering) {
			Items=listItems;
			Note=note;
			Questions=listQuestions;
			Numbering=numbering;
		}

		public override string ToString() {
			return nameof(TreatmentDraft);
		}
	}
}
