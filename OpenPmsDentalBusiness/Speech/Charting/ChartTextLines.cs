// SCRIBE-4b and SCRIBE-6 (docs/port-notes/SCRIBE-4b.md and SCRIBE-6.md): lines of the Chart's Dictation tab that are only text: nothing of them is drawn on the tooth chart, and
// little or nothing can be corrected. A draft's own question is one.
// What was said is patient data: never in a log or an exception.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness.Speech.Charting {
	///<summary>Nothing of a line that is only text can be corrected.</summary>
	internal abstract class ChartTextLine:IChartLine {
		public abstract string Key { get; }
		public abstract string KindText { get; }
		public abstract void Remove();
		public abstract ChartLineRole Role { get; }
		public virtual string ToothNum {
			get {
				return "";
			}
		}
		public virtual string PlaceText {
			get {
				return "";
			}
		}
		public string SurfacesText {
			get {
				return "";
			}
		}
		public string CodeText {
			get {
				return "";
			}
		}
		public virtual string DescriptionText {
			get {
				return "";
			}
		}
		public virtual string WordsText {
			get {
				return "";
			}
		}
		public virtual IReadOnlyList<string> ListMarks {
			get {
				return Array.Empty<string>();
			}
		}
		public virtual string EffectText {
			get {
				return "";
			}
		}
		public virtual bool IsTicked {
			get {
				return false;
			}
		}
		public virtual bool CanTick {
			get {
				return false;
			}
		}
		public bool IsEntry {
			get {
				return Role==ChartLineRole.Entry;
			}
		}
		public virtual ChartLineEdits Edits {
			get {
				return ChartLineEdits.None;
			}
		}
		public bool IsDoneHere {
			get {
				return false;
			}
		}
		public virtual IReadOnlyList<ChartLineChoice> ListChanges {
			get {
				return Array.Empty<ChartLineChoice>();
			}
		}
		public virtual IReadOnlyList<ChartLineChoice> ListChoices {
			get {
				return Array.Empty<ChartLineChoice>();
			}
		}

		public virtual void SetTicked(bool isTicked) {
		}

		public virtual void SetTooth(string toothNum) {
			throw new InvalidOperationException("Not a line with a tooth.");
		}

		public void SetSurfaces(string surfaces) {
			throw new InvalidOperationException("Not a line with surfaces.");
		}

		public void SetCode(long codeNum) {
			throw new InvalidOperationException("Not a line with a code.");
		}

		public void SetDoneHere(bool isDoneHere) {
			throw new InvalidOperationException("Not existing work.");
		}

		public void AddTo(PendingChart pendingChart) {
		}
	}

	///<summary>What a draft asks of the whole dictation.</summary>
	internal sealed class QuestionLine:ChartTextLine {
		private readonly string _text;
		private readonly Action _actionRemove;

		public QuestionLine(string text,string key,Action actionRemove) {
			_text=text;
			Key=key;
			_actionRemove=actionRemove;
		}

		public override string Key { get; }
		public override string KindText {
			get {
				return Lans.g("Dictation","Question");
			}
		}
		public override ChartLineRole Role {
			get {
				return ChartLineRole.Question;
			}
		}
		public override string DescriptionText {
			get {
				return _text;
			}
		}

		public override void Remove() {
			_actionRemove();
		}
	}

	///<summary>Words of a dictation that no line rests on, listed as said: they are entered by hand, and the line only passed over.</summary>
	internal sealed class WordsLine:ChartTextLine {
		private readonly string _words;
		private readonly Action _actionRemove;

		public WordsLine(string words,string key,Action actionRemove) {
			_words=words;
			Key=key;
			_actionRemove=actionRemove;
		}

		public override string Key { get; }
		public override string KindText {
			get {
				return Lans.g("Dictation","Not read");
			}
		}
		public override ChartLineRole Role {
			get {
				return ChartLineRole.Words;
			}
		}
		public override string WordsText {
			get {
				return _words;
			}
		}
		public override IReadOnlyList<string> ListMarks {
			get {
				return new[] { Lans.g("Dictation","In no other line: enter it by hand if it belongs anywhere") };
			}
		}

		public override void Remove() {
			_actionRemove();
		}
	}
}
