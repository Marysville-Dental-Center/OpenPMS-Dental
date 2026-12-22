// SCRIBE-6 (docs/specs/scribe-orders-documents-visits.md, section 1; docs/port-notes/SCRIBE-6.md): the draft of next steps, a lab case or medical history as it was read
// (DictationDraftReader.ReadOrders): what a language model wrote, each field within its bounds and checked against the lists sent; what did not pass is left out of the item
// and named in its Faults. It is a proposal: each item fills a window the program already has, and only that window's own Save saves it.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Api.Speech {
	public enum OrderKind {
		///<summary>The draft's kind is none of these: nothing opens.</summary>
		Unknown,
		Appointment,
		Task,
		Referral,
		LabCase,
		Allergy,
		Medication,
		Problem,
		///<summary>A prescription that was said: listed as said, and never opened ("No voice prescriptions").</summary>
		Prescription,
	}

	///<summary>What of an item was not valid. The field is then empty, and a person settles it in the window.</summary>
	[Flags]
	public enum OrderDraftFault {
		None=0,
		Kind=1,
		///<summary>A procedure code that was not sent.</summary>
		Code=2,
		///<summary>A provider who was not sent.</summary>
		Provider=4,
		///<summary>Not teeth of the practice's numbering.</summary>
		Tooth=8,
		///<summary>Only its beginning is kept.</summary>
		TextTooLong=16,
		///<summary>A field of another type than it has.</summary>
		Shape=32,
		///<summary>It holds the placeholder of something of the patient's that was taken out before sending.</summary>
		TakenOut=64,
	}

	///<summary>One item as drafted. Immutable.</summary>
	public sealed class OrderDraftItem {
		public OrderKind Kind { get; internal set; }
		///<summary>What to do, or the flag's words. Of a lab case its instructions, put together: restoration, teeth, material, shade, and what else was said.</summary>
		public string Text { get; internal set; }="";
		///<summary>Of an appointment: codes that were sent, each once.</summary>
		public IReadOnlyList<long> ListCodeNums { get; internal set; }=Array.Empty<long>();
		///<summary>"In two weeks"; of a lab case, when it is due, as said or as a date. "" for none.</summary>
		public string When { get; internal set; }="";
		///<summary>One of the providers sent, 0 for none.</summary>
		public long ProvNum { get; internal set; }
		///<summary>Of a lab case, as the database has them.</summary>
		public IReadOnlyList<string> ListTeeth { get; internal set; }=Array.Empty<string>();
		public string Question { get; internal set; }="";
		///<summary>The API found all it rests on in the dictation, and so did the program.</summary>
		public bool IsVerified { get; internal set; }
		///<summary>The dictation's own words it rests on, not the draft's.</summary>
		public string WordsQuoted { get; internal set; }="";
		///<summary>Their places in the dictation as it is shown.</summary>
		public IReadOnlyList<DictationQuote> Quotes { get; internal set; }=Array.Empty<DictationQuote>();
		public OrderDraftFault Faults { get; internal set; }

		///<summary>What was said is never written out by accident.</summary>
		public override string ToString() {
			return nameof(OrderDraftItem);
		}
	}

	public sealed class OrderDraft {
		public IReadOnlyList<OrderDraftItem> Items { get; }
		///<summary>What the draft asks of the whole. Listed for staff; nothing waits for them.</summary>
		public IReadOnlyList<string> Questions { get; }

		public OrderDraft(IReadOnlyList<OrderDraftItem> listItems,IReadOnlyList<string> listQuestions) {
			Items=listItems;
			Questions=listQuestions;
		}

		public override string ToString() {
			return nameof(OrderDraft);
		}
	}
}
