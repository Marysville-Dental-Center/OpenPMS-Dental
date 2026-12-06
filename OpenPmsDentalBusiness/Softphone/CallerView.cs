// Who is calling, as the incoming-call notice and the softphone window show it (docs/specs/crm.md, sections 13.3, 13.4 and 13.10): a state,
// at most three lines of text or a list of matches three rows high, and what the band's buttons open. Immutable; made by CallerViewBuilder
// (Api/Comm) from the API's match, or by the states below. No type of the OpenPMS API here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness.Softphone {
	public enum CallerViewState {
		///<summary>Nothing is looked up (no permission, the CRM not there, nobody signed in): the band stays empty, as CRM-3a.</summary>
		None,
		LookingUp,
		///<summary>A patient, a contact or a business has the number.</summary>
		Matched,
		///<summary>Nothing has the number: a new number.</summary>
		NoMatch,
		///<summary>The phone system sent no number: no request is sent.</summary>
		NoCallerId,
		PracticeLine,
		///<summary>The API could not read the number as a phone number.</summary>
		NotANumber,
		///<summary>No answer within the lookup's 3 seconds.</summary>
		TimedOut,
		///<summary>The OpenPMS API is not answering.</summary>
		Unavailable,
		///<summary>The API refused the lookup (403).</summary>
		NotAllowed,
	}

	public enum CallerLineStyle {
		///<summary>The caller's name: the body font, bold.</summary>
		Name,
		///<summary>A detail: the body font in the theme's secondary text colour.</summary>
		Detail,
		///<summary>A warning such as "Marked spam": the theme's Danger colour.</summary>
		Danger,
		///<summary>A state of the lookup ("Looking up who is calling..."): the body font in the text colour.</summary>
		Message,
	}

	public sealed class CallerLine {
		public CallerLine(string text,CallerLineStyle style) {
			Text=text??"";
			Style=style;
		}

		public string Text { get; }
		public CallerLineStyle Style { get; }
	}

	///<summary>One row of the list of several matches: a patient (PatNum), a business (PatNum 0), or the last row "<N> more..." (MoreCount).</summary>
	public sealed class CallerListRow {
		public CallerListRow(string text,long patNum,int moreCount=0) {
			Text=text??"";
			PatNum=patNum;
			MoreCount=moreCount;
		}

		public string Text { get; }
		public long PatNum { get; }
		///<summary>More than 0: the "<N> more..." row, which opens Select Patient with the number.</summary>
		public int MoreCount { get; }
		public bool IsMore => MoreCount>0;
	}

	public sealed class CallerView {
		public const string TextLookingUp="Looking up who is calling...";
		public const string TextTimedOut="Open PMS could not look up who is calling in time.";
		public const string TextUnavailable="Who is calling can't be looked up: the OpenPMS API is not answering.";
		public const string TextNotAllowed="Not authorized to look up callers.";
		public const string TextNoCallerId="The caller's number is hidden.";
		public const string TextNumberNoCallerId="No caller ID";
		public const string TextPracticeLine="One of the practice's own lines.";
		public const string TextNotANumber="Not a number Open PMS can look up.";
		public const string TextNewNumber="New number";
		public const string TextNewNumberDetail="Not in Open PMS or the CRM yet.";
		///<summary>The most lines the band shows above its buttons, and the list's rows.</summary>
		public const int MaxLines=3;

		public static CallerView None { get; }=new CallerView(CallerViewState.None);
		public static CallerView LookingUp { get; }=Message(CallerViewState.LookingUp,TextLookingUp);
		public static CallerView TimedOut { get; }=Message(CallerViewState.TimedOut,TextTimedOut);
		public static CallerView Unavailable { get; }=Message(CallerViewState.Unavailable,TextUnavailable);
		public static CallerView NotAllowed { get; }=Message(CallerViewState.NotAllowed,TextNotAllowed);
		public static CallerView NoCallerId { get; }=Message(CallerViewState.NoCallerId,TextNoCallerId);

		public CallerView(CallerViewState state,IEnumerable<CallerLine>? lines=null,IEnumerable<CallerListRow>? listRows=null,long patNum=0,long contactNum=0,
			bool isAddAndOpen=false,string phone="",string name="")
		{
			State=state;
			Lines=(lines??Enumerable.Empty<CallerLine>()).Take(MaxLines).ToList().AsReadOnly();
			ListRows=(listRows??Enumerable.Empty<CallerListRow>()).Take(MaxLines).ToList().AsReadOnly();
			PatNum=patNum;
			ContactNum=contactNum;
			IsAddAndOpen=isAddAndOpen;
			Phone=phone??"";
			Name=name??"";
		}

		public static CallerView Message(CallerViewState state,string text) {
			return new CallerView(state,new[] { new CallerLine(text,CallerLineStyle.Message) });
		}

		public CallerViewState State { get; }
		///<summary>At most three lines (empty when ListRows is used).</summary>
		public IReadOnlyList<CallerLine> Lines { get; }
		///<summary>Several matches: three rows at most, the last one "<N> more..." when there are more.</summary>
		public IReadOnlyList<CallerListRow> ListRows { get; }
		///<summary>The one patient Open chart opens (0: none, or the list's selected row decides).</summary>
		public long PatNum { get; }
		///<summary>The contact Open contact opens (0: none).</summary>
		public long ContactNum { get; }
		///<summary>Add and open: a new number, createCommContact served and allowed.</summary>
		public bool IsAddAndOpen { get; }
		///<summary>The number as the API normalised it (E.164), "" when unknown. Never logged.</summary>
		public string Phone { get; }
		///<summary>The name of the one patient or the contact ("" for none): the softphone window's call line.</summary>
		public string Name { get; }
		public bool IsList => ListRows.Count>0;
		///<summary>True for the states that are only a message (no buttons, no name).</summary>
		public bool IsMessage => State!=CallerViewState.Matched && State!=CallerViewState.NoMatch;

		///<summary>This view with one more line under its own (the softphone window's "Got their number?"); itself when it has no room or is a list.
		///</summary>
		public CallerView WithLine(CallerLine callerLine) {
			if(IsList || Lines.Count>=MaxLines) {
				return this;
			}
			return new CallerView(State,Lines.Concat(new[] { callerLine }),null,PatNum,ContactNum,IsAddAndOpen,Phone,Name);
		}

		///<summary>The patient Open chart opens for the list's row at index (or the one patient): 0 when none.</summary>
		public long GetPatNumToOpen(int indexSelected) {
			if(!IsList) {
				return PatNum;
			}
			if(indexSelected<0 || indexSelected>=ListRows.Count) {
				return 0;
			}
			return ListRows[indexSelected].PatNum;
		}

		///<summary>A line of untrusted text as the band shows it: control characters as spaces, runs of spaces as one, at most maxLength characters
		///(an ellipsis at the end when cut). The window cuts what does not fit with an ellipsis and its full text in a tool tip.</summary>
		public static string Clean(string? text,int maxLength=100) {
			if(string.IsNullOrEmpty(text)) {
				return "";
			}
			char[] arrayChars=text!.Take(maxLength*4).Select(x => IsPrintable(x) ? x : ' ').ToArray();
			string cleaned=string.Join(" ",new string(arrayChars).Split(new[] { ' ' },StringSplitOptions.RemoveEmptyEntries));
			if(cleaned.Length>maxLength) {
				cleaned=cleaned.Substring(0,maxLength-3).TrimEnd()+"...";
			}
			return cleaned;
		}

		///<summary>False for control and format characters (a right-to-left override among them) and line or paragraph separators.</summary>
		public static bool IsPrintable(char c) {
			System.Globalization.UnicodeCategory unicodeCategory=char.GetUnicodeCategory(c);
			return !char.IsControl(c) && unicodeCategory!=System.Globalization.UnicodeCategory.Format
				&& unicodeCategory!=System.Globalization.UnicodeCategory.LineSeparator && unicodeCategory!=System.Globalization.UnicodeCategory.ParagraphSeparator;
		}
	}
}
