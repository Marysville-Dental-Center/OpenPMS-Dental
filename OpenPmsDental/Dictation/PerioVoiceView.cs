// SCRIBE-5b (docs/specs/scribe-structured-entry.md, section 3; docs/port-notes/SCRIBE-5b.md): what the Perio Chart's voice panel says, from the session's
// state, with no window: listening or not, where the readings go in large (or, when nothing is entered, what must be said, in large too), what was heard last,
// and what waits for an answer. PerioVoicePanel draws it.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.Speech;
using OpenPmsDentalBusiness.Speech.Readers;

namespace OpenPmsDental {
	///<summary>What a button under a line of the panel does.</summary>
	public enum PerioVoiceAnswer {
		None,
		///<summary>The marked places are right.</summary>
		MarksChecked,
		SkippedTeethRight,
		AddTodaysExam,
		ChartThisExam,
		UseThisComputer,
		ClosePanel,
	}

	///<summary>A line of the panel that waits for the operator, with its buttons.</summary>
	public sealed class PerioVoiceLine {
		public string Text { get; }
		public PerioVoiceAnswer AnswerFirst { get; }
		public PerioVoiceAnswer AnswerSecond { get; }

		public PerioVoiceLine(string text,PerioVoiceAnswer answerFirst=PerioVoiceAnswer.None,PerioVoiceAnswer answerSecond=PerioVoiceAnswer.None) {
			Text=text;
			AnswerFirst=answerFirst;
			AnswerSecond=answerSecond;
		}

		public static string GetButtonText(PerioVoiceAnswer perioVoiceAnswer) {
			switch(perioVoiceAnswer) {
				case PerioVoiceAnswer.MarksChecked:
					return "Checked";
				case PerioVoiceAnswer.SkippedTeethRight:
					return "They Are Right";
				case PerioVoiceAnswer.AddTodaysExam:
					return "Add Today's Exam";
				case PerioVoiceAnswer.ChartThisExam:
					return "Chart in This Exam";
				case PerioVoiceAnswer.UseThisComputer:
					return PerioVoiceTexts.UseThisComputer;
				case PerioVoiceAnswer.ClosePanel:
					return "Close";
				default:
					return "";
			}
		}
	}

	public sealed class PerioVoiceView {
		///<summary>"Listening", beside the dot.</summary>
		public string State { get; private set; }="";
		public bool IsListening { get; private set; }
		///<summary>"Slow: 4 s behind", "" while the text keeps up.</summary>
		public string Slow { get; private set; }="";
		///<summary>In large: "14 Facial", or what must be said.</summary>
		public string Large { get; private set; }="";
		public string LargeMore { get; private set; }="";
		///<summary>Nothing that is said is entered now.</summary>
		public bool IsAlarm { get; private set; }
		///<summary>The words heard last.</summary>
		public string Heard { get; private set; }="";
		public bool IsHeardEntered { get; private set; }
		///<summary>Why the last phrase or button was not done, or another thing worth knowing.</summary>
		public string Notice { get; private set; }="";
		///<summary>What was done about today's exam when the worn Perio button was pressed, until something is heard or a Notice needs the place.</summary>
		public string ExamText { get; private set; }="";
		public PerioVoiceLine? Line { get; private set; }

		///<summary>Whether there is anything to show: while it is on, and after it until the last reason, question or mark is dealt with.</summary>
		public bool IsShown {
			get {
				return State!="" || Line!=null;
			}
		}

		///<summary>gingMarginTerm: the chart's own name for its gingival margin rows. isFinding: the microphone is being looked for. question: why it does not
		///start by itself, with the exam's date. notice: why it did not start, or why a worn button did nothing; "" for neither. examText:
		///PerioVoiceTexts.ExamAdded and its like.</summary>
		public static PerioVoiceView Create(PerioVoiceSession session,string gingMarginTerm,bool isFinding,string question,string notice,string examText="") {
			PerioVoiceView view=new PerioVoiceView();
			view.Line=GetLine(session);
			if(!session.IsOn && !isFinding) {
				view.SetOff(session,question,notice);
				view.ExamText=session.HeardLast=="" ? examText : "";
				return view;
			}
			view.State=GetState(session.State);
			view.IsListening=session.State==PerioVoiceState.Listening;
			if(session.Slow>TimeSpan.Zero) {
				view.Slow="Slow: "+((int)Math.Ceiling(session.Slow.TotalSeconds)).ToString(CultureInfo.InvariantCulture)+" s behind";
			}
			view.Heard=PerioVoiceTexts.GetHeard(session.HeardLast);
			view.IsHeardEntered=session.IsLastEntered;
			view.Notice=notice!="" ? notice : session.NoticeText!="" ? session.NoticeText : session.IsButtonWaiting ? "Waiting for the last words."
				: session.HasNoSound ? PerioVoiceTexts.NoSound : "";
			view.ExamText=view.Notice=="" && session.HeardLast=="" ? examText : "";
			PerioSite? position=session.Position;
			switch(session.State) {
				case PerioVoiceState.Off:
				case PerioVoiceState.Starting:
					view.Large="Wait";
					view.LargeMore=PerioVoiceTexts.Starting;
					return view;
				case PerioVoiceState.Speaking:
					view.Large="Not listening";
					view.LargeMore="Saying the last readings";
					return view;
				case PerioVoiceState.Paused:
					view.Large="Paused";
					view.LargeMore=session.IsPausedByVoice ? PerioVoiceTexts.PausedByVoice : "Nothing is heard until you press Resume.";
					return view;
			}
			string wanted=position==null ? PerioVoiceTexts.SayToothAndSide : PerioVoiceTexts.GetWanted(session.Trust);
			if(wanted!="") {
				view.Large=wanted;
				view.LargeMore=PerioVoiceTexts.OrClick;
				view.IsAlarm=true;
				return view;
			}
			PerioSite perioSite=position!.Value;
			string side=PerioVoiceTexts.GetSide(perioSite);
			view.Large=PerioVoiceTexts.GetTooth(perioSite.Tooth,session.Numbering)+" "+(perioSite.IsFacial ? "Facial" : "Lingual");
			string place=PerioVoiceTexts.GetPlace(perioSite);
			view.LargeMore=session.IsAtEnd ? "The end of the chart" : PerioVoiceTexts.GetRow(perioSite.Row,gingMarginTerm)+(place=="" ? "" : ", "+place);
			return view;
		}

		private void SetOff(PerioVoiceSession session,string question,string notice) {
			if(question!="") {
				State=PerioVoiceTexts.OffState;
				Large="Which exam?";
				Line=new PerioVoiceLine(question,PerioVoiceAnswer.AddTodaysExam,PerioVoiceAnswer.ChartThisExam);
				return;
			}
			string reason=notice!="" ? notice : session.EndText;
			if(reason!="") {
				State=PerioVoiceTexts.OffState;
				Large="Not listening";
				LargeMore="Nothing you say is entered.";
				IsAlarm=true;
				Line=PerioVoiceTexts.IsTranscriberProblem(reason) ? new PerioVoiceLine(reason,PerioVoiceAnswer.UseThisComputer,PerioVoiceAnswer.ClosePanel)
					: new PerioVoiceLine(reason,PerioVoiceAnswer.ClosePanel);
				return;
			}
			if(Line!=null) {
				State=PerioVoiceTexts.OffState;
				Large="Not listening";
				LargeMore="Look at this before you go on.";
			}
		}

		private static string GetState(PerioVoiceState state) {
			switch(state) {
				case PerioVoiceState.Listening:
					return PerioVoiceTexts.Listening;
				case PerioVoiceState.Paused:
					return PerioVoiceTexts.Paused;
				case PerioVoiceState.Speaking:
					return PerioVoiceTexts.Speaking;
				case PerioVoiceState.Finishing:
					return PerioVoiceTexts.Finishing;
				default:
					return PerioVoiceTexts.Starting;
			}
		}

		///<summary>What waits for the operator: the skipped teeth first, since readings can go to the wrong tooth until then; then the marked places.</summary>
		private static PerioVoiceLine? GetLine(PerioVoiceSession session) {
			if(session.IsOn && session.IsSkipQuestion) {
				return new PerioVoiceLine(PerioVoiceTexts.GetSkippedQuestion(session.SkippedTeeth,session.Numbering),PerioVoiceAnswer.SkippedTeethRight);
			}
			IReadOnlyList<PerioVoiceMark> listMarks=session.Marks;
			if(listMarks.Count==0) {
				return null;
			}
			List<string> listTexts=new List<string>();
			foreach(PerioVoiceMark perioVoiceMark in listMarks.Where(x => x.Kind==PerioVoiceMarkKind.MaybeTooth)) {
				listTexts.Add("Tooth "+PerioVoiceTexts.GetTooth(perioVoiceMark.Tooth,session.Numbering)+"? Heard as "+GetValues(perioVoiceMark)+" at "
					+PerioVoiceTexts.GetSides(perioVoiceMark.Readings.Select(x => x.Site),session.Numbering)+".");
			}
			foreach(PerioVoiceMark perioVoiceMark in listMarks.Where(x => x.Kind==PerioVoiceMarkKind.High)) {
				listTexts.Add(GetValues(perioVoiceMark)+" at "+PerioVoiceTexts.GetSides(perioVoiceMark.Readings.Select(x => x.Site),session.Numbering)+": is that right?");
			}
			List<PerioReadingAt> listChecks=listMarks.Where(x => x.Kind==PerioVoiceMarkKind.Check).SelectMany(x => x.Readings).ToList();
			if(listChecks.Count>0) {
				listTexts.Add("Check "+PerioVoiceTexts.GetSides(listChecks.Select(x => x.Site),session.Numbering)+": a number may have been missed.");
			}
			const int countShown=2;
			string more=listTexts.Count<=countShown ? "" : " And "+(listTexts.Count-countShown).ToString(CultureInfo.InvariantCulture)+" more, marked in the chart.";
			return new PerioVoiceLine(string.Join(" ",listTexts.Take(countShown))+more,PerioVoiceAnswer.MarksChecked);
		}

		private static string GetValues(PerioVoiceMark perioVoiceMark) {
			return string.Join(" ",perioVoiceMark.Readings.Select(x => PerioVoiceTexts.GetNumber(x.Value)));
		}
	}
}
