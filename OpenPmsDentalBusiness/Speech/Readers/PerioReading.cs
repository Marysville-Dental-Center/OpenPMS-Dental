// What the perio reader (PerioReader.cs) is given and what it answers: a site of the chart, the chart as the reader sees it (IPerioPath, which the Perio
// Chart's grid and the tests' model of a mouth both answer), the ordered actions of a phrase, and why a phrase was not read. SCRIBE-5;
// docs/specs/scribe-structured-entry.md, section 3, and docs/port-notes/SCRIBE-5.md.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Speech.Readers {
	///<summary>One cell a reading goes into: a tooth (1 to 32, always Universal), one of its six sites, and the row. Mobility, which has one cell for each tooth, is
	///at the facial site B.</summary>
	public readonly struct PerioSite:IEquatable<PerioSite> {
		public int Tooth { get; }
		public PerioSurf Surf { get; }
		public PerioSequenceType Row { get; }

		public PerioSite(int tooth,PerioSurf surf,PerioSequenceType row=PerioSequenceType.Probing) {
			Tooth=tooth;
			Surf=surf;
			Row=row;
		}

		public bool IsFacial {
			get {
				return Surf==PerioSurf.MB || Surf==PerioSurf.B || Surf==PerioSurf.DB;
			}
		}

		///<summary>True when both are on the same side of the same tooth, in the same row.</summary>
		public bool IsSameSide(PerioSite perioSite) {
			return Tooth==perioSite.Tooth && IsFacial==perioSite.IsFacial && Row==perioSite.Row;
		}

		public bool Equals(PerioSite other) {
			return Tooth==other.Tooth && Surf==other.Surf && Row==other.Row;
		}

		public override bool Equals(object? obj) {
			return obj is PerioSite && Equals((PerioSite)obj);
		}

		public override int GetHashCode() {
			return HashCode.Combine(Tooth,Surf,Row);
		}

		public static bool operator ==(PerioSite perioSite1,PerioSite perioSite2) {
			return perioSite1.Equals(perioSite2);
		}

		public static bool operator !=(PerioSite perioSite1,PerioSite perioSite2) {
			return !perioSite1.Equals(perioSite2);
		}

		public override string ToString() {
			return Tooth+" "+Surf+" "+Row;
		}
	}

	///<summary>The selected exam as the reader sees it. The reader only asks; it never writes. Every answer is for the exam and the advance sequence in force, with
	///the teeth the chart skips (missing teeth without an implant, and those skipped by hand) already taken out of the path.</summary>
	public interface IPerioPath {
		///<summary>The one selected cell, or null when none or several are selected, or no exam is.</summary>
		PerioSite? Current { get; }
		///<summary>The chart's Triplets box: one number fills the three sites of a side.</summary>
		bool IsThreeAtATime { get; }
		///<summary>The first site, in the order readings are entered, of a side of a tooth in a row. Null when there is no such row there (MGJ on an upper lingual,
		///Mobility on a lingual) or no exam is selected.</summary>
		PerioSite? GetFirst(int tooth,bool isFacial,PerioSequenceType row);
		///<summary>The site the chart advances to after a reading at this one, in the same row. Null (or the same site) at the end of the path.</summary>
		PerioSite? GetNext(PerioSite perioSite);
		///<summary>The site before this one, as Backspace goes. Null (or the same site) at the start of the path.</summary>
		PerioSite? GetPrevious(PerioSite perioSite);
		///<summary>The site the left or right arrow key goes to, or null.</summary>
		PerioSite? GetBeside(PerioSite perioSite,bool isRight);
		///<summary>The first empty probing site of the path ("resume path"), or null when none is empty.</summary>
		PerioSite? GetFirstEmpty();
		///<summary>True for a tooth the path leaves out.</summary>
		bool IsSkipped(int tooth);
		///<summary>The value in the cell for this exam: 0 to 19, or 101 to 109 for a gingival margin above the CEJ (hyperplasia). Null when empty.</summary>
		int? GetReading(PerioSite perioSite);
		///<summary>The flags of a probing site.</summary>
		BleedingFlags GetFlags(PerioSite perioSite);
	}

	///<summary>What the reader knows of where the operator is.</summary>
	public enum PerioTrust {
		///<summary>Not known: a phrase was lost or not understood, or the mode has just started. No reading is entered until a tooth is named or the operator sets
		///the position.</summary>
		None,
		///<summary>The tooth was named after that, but not its side, which the lost phrase may have changed. No reading is entered until the side is said.</summary>
		SideUnknown,
		///<summary>Readings were entered, and the chart has gone on to a tooth that a lost phrase may have skipped. What is said of the tooth just read is entered; for
		///readings, say the tooth.</summary>
		ToothDoubted,
		///<summary>Known.</summary>
		Known,
	}

	public enum PerioActionKind {
		///<summary>Enter Value at Site. IsHigh: over 9, to be said back and highlighted.</summary>
		Reading,
		///<summary>Empty the cell at Site.</summary>
		Clear,
		///<summary>Set or take off (IsOn) Flag at Site.</summary>
		Flag,
		///<summary>Mark the tooth as skipped in this exam, or not (IsOn).</summary>
		Skip,
		///<summary>The operator asked to go to Site. The cell to select after a phrase is PerioReading.Position, whatever moves there were.</summary>
		Move,
		///<summary>Do Command.</summary>
		Command,
		///<summary>Nothing of the phrase was entered, for the reason in PerioReading.Reason.</summary>
		NotRead,
	}

	///<summary>What is not an entry on the chart, for the window to do.</summary>
	public enum PerioCommand {
		None,
		///<summary>End voice charting.</summary>
		Stop,
		///<summary>Said to a reader that goes on listening only for "start listening" (PerioReader.IsPaused).</summary>
		StopListening,
		StartListening,
		///<summary>Say PerioReading.Repeated aloud.</summary>
		Repeat,
		///<summary>The phrase's other actions take back the last phrase.</summary>
		Undo,
		///<summary>Say what is entered aloud.</summary>
		GiveFeedback,
		StopGivingFeedback,
		TripletsOn,
		TripletsOff,
		///<summary>The window makes the exam, then calls PerioReader.PositionSet.</summary>
		CreateExam,
		///<summary>As CreateExam.</summary>
		CopyPreviousExam,
		///<summary>"Skipped teeth are right": the reader has done what PerioReader.SkippedTeethConfirmed does. The window takes its question away.</summary>
		ConfirmSkippedTeeth,
	}

	///<summary>Why nothing of a phrase was entered.</summary>
	public enum PerioNotReadReason {
		None,
		///<summary>"Did not catch that": the phrase was lost, or came back without a word.</summary>
		Lost,
		///<summary>A word or an order of words the reader does not know.</summary>
		NotUnderstood,
		///<summary>It can be read in more than one way.</summary>
		Ambiguous,
		///<summary>"Heard 3 2 3 4: say one side at a time": NumbersHeard are more than a side and not whole sides, or a row's numbers are not three, or a side was
		///said after readings that did not fill the one before it.</summary>
		CountOfReadings,
		///<summary>"Heard 3 2 3: only one place is left on this side": NumbersHeard are more than the PerioReading.SitesLeft of a side that was begun with fewer than
		///three. A number was missed, there or before: PerioReading.SitesToCheck.</summary>
		PastEndOfSide,
		///<summary>A number no reading of that row can have.</summary>
		ValueOutOfRange,
		///<summary>A phrase before this one was lost or not understood: say the tooth.</summary>
		ToothNotKnown,
		///<summary>As ToothNotKnown, the tooth has been named since: say facial or lingual.</summary>
		SideNotKnown,
		///<summary>A side, or "next tooth", said after readings: of the tooth just read, or of the one the chart has gone on to? Say the tooth.</summary>
		WhichTooth,
		///<summary>A place is needed: "furcation two" has three sites.</summary>
		WhichSite,
		///<summary>The tooth named is skipped in this exam.</summary>
		ToothSkipped,
		///<summary>"Skip" on a tooth that has readings.</summary>
		ToothHasReadings,
		///<summary>There are not that many sites left on the path, or no next tooth.</summary>
		EndOfPath,
		///<summary>That side of the tooth has no such row, or the row is calculated (attached gingiva: say MGJ).</summary>
		NoSuchRow,
		///<summary>One phrase would enter twice at one site.</summary>
		SaidTwice,
		///<summary>A tooth was named with readings while another row than probing is in force: say the row with them.</summary>
		WhichRow,
		///<summary>No exam, or no cell, is selected.</summary>
		NoPosition,
		///<summary>The chart is not where the reader left it, and PositionSet was not called.</summary>
		PositionChanged,
		///<summary>Said, or begun, before the operator set the position: it belongs to the place before. The position the operator set stands.</summary>
		SpokenBeforeMove,
		NothingToUndo,
		///<summary>What the last phrase entered has been changed since, by hand.</summary>
		ChangedSince,
		///<summary>Said while the reader listens only for "start listening". Nothing to show.</summary>
		Paused,
	}

	///<summary>One thing to do on the chart. Words are the words it came from, as they were transcribed.</summary>
	public sealed class PerioAction {
		public PerioActionKind Kind { get; }
		public string Words { get; }
		///<summary>For Reading, Clear, Flag and Move.</summary>
		public PerioSite Site { get; private set; }
		///<summary>For Reading: 0 to 19, or 101 to 109 (a gingival margin above the CEJ), as ContrPerio enters them.</summary>
		public int Value { get; private set; }
		///<summary>For Flag: one flag.</summary>
		public BleedingFlags Flag { get; private set; }
		///<summary>For Flag and Skip.</summary>
		public bool IsOn { get; private set; }
		///<summary>For Skip.</summary>
		public int Tooth { get; private set; }
		///<summary>For Command.</summary>
		public PerioCommand Command { get; private set; }

		///<summary>For Reading: over 9, which is said back and highlighted.</summary>
		public bool IsHigh {
			get {
				return Kind==PerioActionKind.Reading && Value>9 && Value<100;
			}
		}

		private PerioAction(PerioActionKind kind,string words) {
			Kind=kind;
			Words=words;
		}

		internal static PerioAction CreateReading(PerioSite perioSite,int value,string words) {
			return new PerioAction(PerioActionKind.Reading,words) { Site=perioSite,Value=value };
		}

		internal static PerioAction CreateClear(PerioSite perioSite,string words) {
			return new PerioAction(PerioActionKind.Clear,words) { Site=perioSite };
		}

		internal static PerioAction CreateFlag(PerioSite perioSite,BleedingFlags flag,bool isOn,string words) {
			return new PerioAction(PerioActionKind.Flag,words) { Site=perioSite,Flag=flag,IsOn=isOn };
		}

		internal static PerioAction CreateSkip(int tooth,bool isOn,string words) {
			return new PerioAction(PerioActionKind.Skip,words) { Tooth=tooth,IsOn=isOn };
		}

		internal static PerioAction CreateMove(PerioSite perioSite,string words) {
			return new PerioAction(PerioActionKind.Move,words) { Site=perioSite };
		}

		internal static PerioAction CreateCommand(PerioCommand command,string words) {
			return new PerioAction(PerioActionKind.Command,words) { Command=command };
		}

		internal static PerioAction CreateNotRead(string words) {
			return new PerioAction(PerioActionKind.NotRead,words);
		}

		///<summary>Without the words, which are never written out by accident.</summary>
		public override string ToString() {
			switch(Kind) {
				case PerioActionKind.Reading:
					return Kind+" "+Site+" "+Value;
				case PerioActionKind.Flag:
					return Kind+" "+Site+" "+Flag+" "+IsOn;
				case PerioActionKind.Skip:
					return Kind+" "+Tooth+" "+IsOn;
				case PerioActionKind.Command:
					return Kind+" "+Command;
				case PerioActionKind.NotRead:
					return Kind.ToString();
				default:
					return Kind+" "+Site;
			}
		}
	}

	///<summary>A reading as it stands on the chart, for "repeat".</summary>
	public readonly struct PerioReadingAt {
		public PerioSite Site { get; }
		public int Value { get; }

		public PerioReadingAt(PerioSite perioSite,int value) {
			Site=perioSite;
			Value=value;
		}
	}

	///<summary>The answer to one phrase: all of it, or nothing of it. The window does the Actions in order, each at the site it names, then selects Position.</summary>
	public sealed class PerioReading {
		///<summary>In order. A phrase that was not read has one action, NotRead, with its words.</summary>
		public IReadOnlyList<PerioAction> Actions { get; }
		public PerioNotReadReason Reason { get; }
		///<summary>The cell to select, or null to leave the selection as it is.</summary>
		public PerioSite? Position { get; }
		///<summary>What the reader knows of the position after this phrase. The window shows it: "Say the tooth", "Say the tooth's side".</summary>
		public PerioTrust Trust { get; }
		///<summary>True when the path has no site after the last reading; Position is then the last site.</summary>
		public bool IsAtEnd { get; }
		///<summary>For CountOfReadings, PastEndOfSide and ValueOutOfRange: "Heard 3 2 3".</summary>
		public IReadOnlyList<int> NumbersHeard { get; }
		///<summary>For PastEndOfSide: how many places the side has left, 1 or 2.</summary>
		public int SitesLeft { get; internal set; }
		///<summary>Sites entered with fewer than three readings at a time that did not come out even: the side was left with a place empty, or the next phrase was too
		///long for it. A number may have been missed, and they may be one place off, the first of a tooth on the one before. The window marks them to be looked at.
		///Empty as a rule.</summary>
		public IReadOnlyList<PerioSite> SitesToCheck { get; internal set; }=Array.Empty<PerioSite>();
		///<summary>What was entered may be the name of this tooth: "tooth fourteen" is written "214" at times. The window highlights the readings, "Tooth 14?". Null as a
		///rule.</summary>
		public int? MaybeTooth { get; internal set; }
		///<summary>A phrase was lost that may have been "skip": the window shows the teeth marked skipped (PerioReader.GetSkippedTeeth) and asks whether they are right.
		///A click (PerioReader.SkippedTeethConfirmed) or "skipped teeth are right" answers it.</summary>
		public bool IsSkipConfirmationWanted { get; internal set; }
		///<summary>For the command Repeat: the last readings.</summary>
		public IReadOnlyList<PerioReadingAt> Repeated { get; }

		public bool IsRead {
			get {
				return Reason==PerioNotReadReason.None;
			}
		}

		internal PerioReading(IReadOnlyList<PerioAction> listActions,PerioNotReadReason reason,PerioSite? position,PerioTrust trust,bool isAtEnd=false,
			IReadOnlyList<int>? listNumbersHeard=null,IReadOnlyList<PerioReadingAt>? listRepeated=null)
		{
			Actions=listActions;
			Reason=reason;
			Position=position;
			Trust=trust;
			IsAtEnd=isAtEnd;
			NumbersHeard=listNumbersHeard??Array.Empty<int>();
			Repeated=listRepeated??Array.Empty<PerioReadingAt>();
		}
	}

	///<summary>The reader's choices that are the practice's to make. The defaults are the design's and today's.</summary>
	public sealed class PerioReaderOptions {
		///<summary>False (owner, 2026-12-21): one or two readings alone are entered too, but no phrase runs past the end of a side that was begun with fewer than three.
		///True: only as many as the side has sites left, or whole sides, so one number not heard is always noticed at once.</summary>
		public bool IsWholeSideRequired { get; set; }
		///<summary>"Bleeding" without a place: false, on the last reading (owner, 2026-12-21), as the voice commands and the chart's buttons do; true, on the last
		///three.</summary>
		public bool IsFlagOnLastThree { get; set; }
		///<summary>True: after a phrase of unknown content was lost, which may have been "skip", the chart does not go on by itself to a tooth that has not been read
		///or named: the operator may believe it is skipped, and the readings of the next would go there. PerioReader.SkippedTeethConfirmed ends that. False: naming a
		///tooth after a loss is enough, and a lost "skip" can put readings on the tooth it was for.</summary>
		public bool IsSkipDoubtedAfterLoss { get; set; }=true;
		public int MaxMobility { get; set; }=3;
		public int MaxFurcation { get; set; }=4;
	}
}
