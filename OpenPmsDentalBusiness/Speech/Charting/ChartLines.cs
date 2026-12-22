// The lines of the Chart's Dictation tab, whatever they came from (SCRIBE-2b; docs/specs/scribe-structured-entry.md, section 4; docs/port-notes/SCRIBE-2b.md): the tab
// draws, ticks, corrects and adds lines through these two interfaces and knows nothing of an exam. An exam's lines are DictatedExam; dictated treatment (SCRIBE-4) gives
// its own source with its own lines to the same tab. A source is of one patient and in memory only.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>What of a line a person can correct with the program's pickers.</summary>
	[Flags]
	public enum ChartLineEdits {
		None=0,
		Tooth=1,
		Surfaces=2,
		Code=4,
		///<summary>Done in this practice instead of elsewhere.</summary>
		DoneHere=8,
		///<summary>Several teeth at once.</summary>
		Teeth=16,
	}

	///<summary>What a line is to the person at the list.</summary>
	public enum ChartLineRole {
		///<summary>Add to Chart saves it, once it is ticked.</summary>
		Entry,
		///<summary>Words that were not read: they are entered by hand, and the line only passed over.</summary>
		Words,
		///<summary>SCRIBE-6: it fills a window of the program, whose own Save saves it.</summary>
		Order,
		///<summary>What a draft asks of the whole dictation.</summary>
		Question,
	}

	///<summary>What a line asks, answered with one press: "Also mark #19 missing", "Pontic"; or a list to choose from.</summary>
	public sealed class ChartLineChoice {
		public string Text { get; }
		///<summary>What to choose from when it is pressed; empty for one that acts at once.</summary>
		public IReadOnlyList<ChartLineChoice> ListOptions { get; }=Array.Empty<ChartLineChoice>();
		///<summary>A box that is ticked and unticked; a button otherwise. Among options, one that can be the choice there is now (IsChecked).</summary>
		public bool IsCheck { get; }
		public bool IsChecked { get; }
		///<summary>Throws an ApplicationException to show when it cannot be done.</summary>
		public Action Action { get; }

		public ChartLineChoice(string text,Action action,bool isCheck=false,bool isChecked=false) {
			Text=text;
			Action=action;
			IsCheck=isCheck;
			IsChecked=isChecked;
		}

		///<summary>What a double-click on the line does.</summary>
		public bool IsMain { get; internal set; }

		public ChartLineChoice(string text,IReadOnlyList<ChartLineChoice> listOptions) {
			Text=text;
			ListOptions=listOptions;
			Action=() => { };
		}
	}

	///<summary>What the tooth chart draws of the lines that wait, apart from what is saved. Never written to the database.</summary>
	public sealed class PendingChart {
		///<summary>A code, its place and its status, as the Chart would draw it.</summary>
		public List<Procedure> ListProcedures { get; }=new List<Procedure>();
		public List<string> ListTeethMissing { get; }=new List<string>();
		///<summary>Teeth with a line that has no picture of its own: a finding without a code, work whose code is not known yet.</summary>
		public HashSet<string> HashSetTeethMarked { get; }=new HashSet<string>(StringComparer.Ordinal);

		public bool IsEmpty {
			get {
				return ListProcedures.Count==0 && ListTeethMissing.Count==0 && HashSetTeethMarked.Count==0;
			}
		}
	}

	///<summary>One line of the list. The texts are for staff; what cannot be corrected or answered of a line is not offered.</summary>
	public interface IChartLine {
		///<summary>The same for the same line for as long as it is there, and no other line's.</summary>
		string Key { get; }
		///<summary>"Existing", "Missing", "Finding", "Planned".</summary>
		string KindText { get; }
		///<summary>As the database has it, "" for a line that is not of one tooth.</summary>
		string ToothNum { get; }
		///<summary>The tooth in the practice's numbering, or the area ("UR", "Upper", "Mouth").</summary>
		string PlaceText { get; }
		string SurfacesText { get; }
		///<summary>The procedure code, "" for none.</summary>
		string CodeText { get; }
		///<summary>What it is: the practice's description of the code, else the kind of work said.</summary>
		string DescriptionText { get; }
		///<summary>The words it was read from.</summary>
		string WordsText { get; }
		///<summary>What a person should look at, each a reason; empty when nothing is in doubt.</summary>
		IReadOnlyList<string> ListMarks { get; }
		bool IsTicked { get; }
		///<summary>False for one that cannot be added as it is.</summary>
		bool CanTick { get; }
		///<summary>False for one that Add to Chart never saves (Role).</summary>
		bool IsEntry { get; }
		ChartLineRole Role {
			get {
				return IsEntry ? ChartLineRole.Entry : ChartLineRole.Words;
			}
		}
		///<summary>What will happen to it, plainly, with its fee when it is a charge: "Planned 12/1/2026, fee $240.00"; "" when its kind says it.</summary>
		string EffectText {
			get {
				return "";
			}
		}
		///<summary>Add to Chart sets a planned procedure complete: a charge.</summary>
		bool IsSetComplete {
			get {
				return false;
			}
		}
		///<summary>What is charged for it, 0 for all that is not set complete.</summary>
		double Fee {
			get {
				return 0;
			}
		}
		///<summary>The day it is entered with when that is not today: the day it was dictated, or that of its appointment; null for today.</summary>
		DateTime? DateEntered {
			get {
				return null;
			}
		}
		///<summary>Add to Chart plans it.</summary>
		bool IsPlan {
			get {
				return false;
			}
		}
		ChartLineEdits Edits { get; }
		bool IsDoneHere { get; }
		IReadOnlyList<ChartLineChoice> ListChoices { get; }
		///<summary>What else can be changed of it, each with its options: the menu More.</summary>
		IReadOnlyList<ChartLineChoice> ListChanges {
			get {
				return Array.Empty<ChartLineChoice>();
			}
		}
		///<summary>With ChartLineEdits.Teeth, as the database has them.</summary>
		IReadOnlyList<string> ListTeeth {
			get {
				return Array.Empty<string>();
			}
		}
		void SetTeeth(IReadOnlyList<string> listTeeth) {
			throw new InvalidOperationException("Not a line of several teeth.");
		}
		void SetTicked(bool isTicked);
		///<summary>As the database has it.</summary>
		void SetTooth(string toothNum);
		void SetSurfaces(string surfaces);
		void SetCode(long codeNum);
		void SetDoneHere(bool isDoneHere);
		void Remove();
		///<summary>Adds how it is drawn while it waits; nothing for one without a tooth or picture.</summary>
		void AddTo(PendingChart pendingChart);
	}

	///<summary>What adding the ticked lines did.</summary>
	public sealed class ChartLinesSaved {
		///<summary>Why nothing was tried, to be shown; "" otherwise.</summary>
		public string Error { get; set; }="";
		public int CountSaved { get; set; }
		///<summary>They are still in the list, each with its reason among its marks.</summary>
		public int CountFailed { get; set; }
		///<summary>For the visit's group note.</summary>
		public List<string> ListNoteLines { get; }=new List<string>();
		public List<string> ListWarnings { get; }=new List<string>();
		///<summary>ListNoteLines, each with its visit: a planned procedure on an appointment of another day is completed with that day's date.</summary>
		public List<ObservationNoteLine> ListVisitLines { get; }=new List<ObservationNoteLine>();
		///<summary>New planned treatment: the Chart reminds of what needs a preauthorization.</summary>
		public List<long> ListProcNumsPlanned { get; }=new List<long>();
		public List<long> ListProcNumsCompleted { get; }=new List<long>();
	}

	///<summary>Lines of one patient that wait to be added to the chart.</summary>
	public interface IChartLineSource {
		long PatNum { get; }
		IReadOnlyList<IChartLine> ListLines { get; }
		///<summary>Leaving the patient asks while this is true.</summary>
		bool HasPending { get; }
		///<summary>The recordings its lines came from: they stay in Dictations while a line waits.</summary>
		IReadOnlyList<long> ListJobNums { get; }
		///<summary>Those a ticked line came from: something of them is on the chart after Add to Chart.</summary>
		IReadOnlyList<long> ListJobNumsTicked {
			get {
				return Array.Empty<long>();
			}
		}
		///<summary>The recordings whose every line is dealt with, once: their jobs can be closed.</summary>
		List<long> TakeJobsDone();
		///<summary>The provider who spoke gets every entry; date is the day they are added, and a line dictated on another day is entered with that one. Each line is one action of the
		///Chart's own; one that fails stays.</summary>
		ChartLinesSaved Save(long provNum,DateTime date);
		///<summary>Throw Away.</summary>
		void Clear();
		///<summary>The chart was read again, or the practice's codes changed: the marks are worked out anew. patientData is this patient's.</summary>
		void Refresh(PatientData patientData);
	}
}
