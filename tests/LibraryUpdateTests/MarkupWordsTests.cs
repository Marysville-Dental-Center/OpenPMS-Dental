// MARKUP-WORDS: what MarkupEdit.TranslateToXhtml makes of the words of an HTML e-mail: none run together, none torn apart, and a table, a width or a nested mark that somebody can write makes no error. One method draws the
// editor's preview, the message, the statement's e-mail and the autograph.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace LibraryUpdateTests {
	[TestClass]
	public class MarkupWordsTests {
		private static string Translate(string markup) {
			return MarkupEdit.TranslateToXhtml(markup,canAggregate:false);
		}

		///<summary>The words as a browser shows them: a row of spaces and line breaks of the html is one space, none at the start and the end of a paragraph; &lt;br /&gt; is a line break.</summary>
		private static string GetShown(string xhtml) {
			string text=Regex.Replace(xhtml,@"[ \t\r\n]+"," ");
			text=Regex.Replace(text,@" ?</?(?:body|p|h\d|table|tr|td|th|ul|ol|li)\b[^>]*> ?","|");
			text=Regex.Replace(text,@" ?<br /> ?","/");
			text=Regex.Replace(text,@"<[^>]*>","");
			text=Regex.Replace(Regex.Replace(text,@" ?\| ?","|"),@" {2,}"," ");
			return WebUtility.HtmlDecode(Regex.Replace(text,@"\|+","|")).Replace('\u00A0','_').Trim('|');
		}

		///<summary>"Zero &lt;b&gt;one&lt;/b&gt; &lt;i&gt;two&lt;/i&gt;" reached the patient as "Zero onetwo", and "&lt;b&gt;Out&lt;/b&gt;&lt;i&gt;side&lt;/i&gt;" as "Out side".</summary>
		[TestMethod]
		public void Words_BetweenMarks_KeepTheSpacesThatWereWritten_AndGetNone() {
			foreach((string markup,string shown) in new[] {
				("Zero <b>one</b> <i>two</i>","Zero one two"),
				("<b>One</b> <i>two</i>","One two"),
				("<b>Out</b><i>side</i>","Outside"),
				("All <b>out</b><i>side</i>","All outside"),
				("[[color:red|Your]] [[color:blue|visit]] is <b>on</b> <b>Monday</b> <i>at</i> <u>nine</u>.","Your visit is on Monday at nine."),
				("[[color:red|9]]:[[color:red|30]]","9:30"),
				("See <a href=\"https://www.example.com\">our page</a> <b>today</b>","See our page today"),
				("<b><i>a</i><u>b</u> <i>c</i></b>","ab c"),
				("x <b><i>a</i> <u>b</u></b>","x a b"),
				("Zero <b>one</b>  <i>two</i>","Zero one__two"),
				("Zero <b>one</b>\n<i>two</i>","Zero one/two"),
				("<h1><b>Good</b> <i>morning</i></h1>","Good morning"),
				("*<b>One</b> <i>two</i>\n*<b>Out</b><i>side</i>","One two|Outside"),
				("{|\n!Width=\"100\"|<b>Day</b> <i>one</i>\n|-\n|<b>Mon</b><i>day</i> <b>nine</b>\n|}","Day one|Monday nine"),
			}) {
				Assert.AreEqual(shown,GetShown(Translate(markup)),markup);
			}
		}

		///<summary>Each part of the e-mail on a line of its own, as before.</summary>
		[TestMethod]
		public void Parts_StandOnLinesOfTheirOwn() {
			Assert.AreEqual("<body>\n\t<p>One</p>\n\t<h1>Two</h1>\n\t<p>Three<br />four</p>\n</body>",Translate("One\n<h1>Two</h1>\nThree\nfour"));
			Assert.AreEqual("<body></body>",Translate(""));
		}

		///<summary>A table that somebody typed as HTML, with its lines moved in: those spaces are no text, and as non-breaking ones they would stand above the table.</summary>
		[TestMethod]
		public void AnHtmlTable_ItsLayoutIsNoText() {
			string xhtml=Translate("<table>\n  <tr>\n    <td>One</td>  <td><b>two</b> <i>three</i></td>\n  </tr>\n</table>");
			Assert.IsFalse(xhtml.Contains("&nbsp;"),xhtml);
			Assert.AreEqual("One|two three",GetShown(xhtml));
		}

		///<summary>A text box, such as the one of a dunning message, ends its lines with two characters. Its table came as it was typed, with all its marks.</summary>
		[TestMethod]
		public void ATable_FromATextBox_IsATable() {
			const string markup="Our hours:\n{|\n!Width=\"100\"|Day!!Width=\"50\"|Hours\n|-\n|Monday||*8 to 5\n|}\nThank you";
			Assert.IsTrue(Translate(markup).Contains("<td Width=\"100\">"));
			Assert.AreEqual(Translate(markup),Translate(markup.Replace("\n","\r\n")));
			Assert.IsTrue(MarkupEdit.ContainsOdMarkupForEmail("{|\r\n!Width=\"100\"|Day\r\n|-\r\n|Monday\r\n|}"));
			Assert.AreEqual("One/two//three",GetShown(Translate("One\r\ntwo\r\n\r\nthree")));
		}

		///<summary>The widths can be left out, and a row can have a cell too many: an "Index was out of range" before, and a dunning message that was sent without its marks.</summary>
		[TestMethod]
		public void ATable_WithoutWidths_OrWithACellTooMany_IsATable() {
			foreach((string markup,string shown) in new[] {
				("{|\n!Day!!Hours\n|-\n|Monday||8 to 5\n|}","Day|Hours|Monday|8 to 5"),
				("{|\n!Width=\"\"|Day!!Width=\"50\"|Hours\n|-\n|Monday||8 to 5\n|}","Day|Hours|Monday|8 to 5"),
				("{|\n!Width=\"100\"|Day\n|-\n|Monday||8 to 5\n|}","Day|Monday|8 to 5"),
				("{|\n|Monday||8 to 5\n|}","Monday|8 to 5"),
				("{|\n!Day\n|-\n|*One\n*Two\n|}","Day|One|Two"),
			}) {
				Assert.AreEqual(shown,GetShown(Translate(markup)),markup);
			}
			StringAssert.Contains(Translate("{|\n!Day!!Width=\"50\"|Hours\n|-\n|Monday||8 to 5\n|}"),"<td Width=\"50\"><p>8 to 5</p></td>","Each column has its own width.");
		}

		///<summary>A color within a font, as the two buttons of the editor make it, was refused with "No ending tag".</summary>
		[TestMethod]
		public void AMark_WithinAnotherOfItsKind() {
			foreach((string markup,string shown) in new[] {
				("[[font:courier|[[color:red|One]]]] two","One two"),
				("[[font:courier|[[color:red|One]] two]]\nthree","One two/three"),
				("<b>One <b>two</b> three</b> four","One two three four"),
				("<div>One<div>two</div></div><h1>three</h1>","Onetwo|three"),
			}) {
				Assert.AreEqual(shown,GetShown(Translate(markup)),markup);
			}
		}

		///<summary>"3 &lt; 4" was refused: a "&lt;" began a mark whatever followed. Before anything but a letter or "/" it is text, as an "&amp;" always was; "&amp;&lt;" is as it was.</summary>
		[TestMethod]
		public void ALessThan_ThatBeginsNoMark_IsText() {
			foreach((string markup,string shown) in new[] {
				("3 < 4","3 < 4"),
				("We <3 you","We <3 you"),
				("a <- b <= c << d","a <- b <= c << d"),
				("3 < 4 and <b>5</b> > 2","3 < 4 and 5 > 2"),
				("The end <","The end <"),
				("<<b>one</b>>","<one>"),
				("3 &< 4 &<b&> &amp; Smith & Sons &","3 < 4 <b> &amp; Smith & Sons &"),
				("<a href=\"https://www.example.com\" title=\"3 < 4\">One</a>","One"),
				("{|\n!Width=\"100\"|< 5\n|-\n|*< 6\n|}","< 5|< 6"),
				("One]]> two","One]]> two"),
				("One\u000Btwo\u0001three","One/two three"),
			}) {
				Assert.AreEqual(shown,GetShown(Translate(markup)),markup);
				Assert.AreEqual("",MarkupEdit.GetProblem(markup),markup);
			}
			Assert.AreEqual("3 < 4 and 5 > 2",MarkupEdit.ConvertMarkupToPlainText("3 < 4 and <b>5</b> > 2"),"A note's text without its marks");
			Assert.AreEqual("\"Ann\"",MarkupEdit.ToPlainMarkupValue("\"Ann\"","3 < 4, "),"A value behind it stands in no mark, and keeps its quotation marks.");
		}

		///<summary>Each "&amp;&lt;" of an unfinished mark doubled the time that the words took: with forty of them nobody would have waited for them.</summary>
		[TestMethod]
		[Timeout(20000)]
		public void AnUnfinishedMark_WithManyOfThem_IsSaidAtOnce() {
			StringAssert.StartsWith(MarkupEdit.GetProblem("<b "+string.Concat(Enumerable.Repeat("&< ",40))),"Line 1: this mark isn't finished");
		}

		///<summary>What is still refused says where and why, in words for whoever wrote the text, and never what a library says.</summary>
		[TestMethod]
		public void WhatIsRefused_SaysWhereAndWhy() {
			foreach((string markup,string words) in new[] {
				("One\n\ntwo\n<b>three","Line 4: this mark has no end: <b>"),
				("<b>One <i>two</b> three","Line 1: this mark must end before </b>: <i>"),
				("<b>One <i>two</b> three</i>","Line 1: this mark must end before </b>: <i>"),
				("One</b>","Line 1: this mark ends nothing: </b>"),
				("<B>One</b>","Line 1: this mark and its end must be written alike, with </b>: <B>"),
				("One<br>two","Line 1: for a new line, press Enter instead of this mark: <br>"),
				("One\ntwo<br/>three","Line 2: for a new line, press Enter instead of this mark: <br/>"),
				("<b>One<br>two</b>","Line 1: for a new line, press Enter instead of this mark: <br>"),
				("<img src=\"logo.png\"/>","Line 1: this mark needs an end of its own, </img>: <img src=\"logo.png\"/>"),
				("<a\nhref=\"https://www.example.com\">One</a>","Line 1: a mark must stand on one line: <a href=\"https://www.example.com\">"),
				("<a href=https://www.example.com>One</a>","Line 1: what stands in this mark must be written as name=\"value\": <a href=https://www.example.com>"),
				("if a<b then","Line 1: this mark isn't finished (to show a < as text, write &<): <b then"),
				("One<!-- two -->three","Line 1: this can't be part of an e-mail: <!-- two -->"),
				("One\r\n[[color:red|two","Line 2: these brackets have no end: [[color:red|two"),
				("<b>One [[color:red|two</b> three]]","Line 1: this mark must end before </b>: [[color:red|two</b> three]]"),
				("[[color:red|One <b>two]] three</b>","Line 1: this mark must end before ]]: <b>"),
				("*<b>One\n*two</b>","Line 1: this mark must end in the line of the list, or in the cell of the table, where it begins: <b>"),
				("<o:p></o:p>","Line 1: this can't be read as a mark of an e-mail: <o:p></o:p>"),
			}) {
				Assert.AreEqual(words,Assert.ThrowsExactly<System.ApplicationException>(() => Translate(markup),markup).Message);
				Assert.AreEqual(words,MarkupEdit.GetProblem(markup));
			}
			Assert.AreEqual("",MarkupEdit.GetProblemOfCell("One<br/>two"),"A cell takes it.");
			Assert.AreEqual("this mark has no end: <b>",MarkupEdit.GetProblemOfCell("<b>One"));
		}

		///<summary>The others that draw with it: the autograph, and the check of a statement's text before it is saved.</summary>
		[TestMethod]
		public void TheAutograph_AndTheCheckOfAStatementsText() {
			Assert.AreEqual("<p>Regards, <b>Pat</b> <i>Example</i></p>",BillingEmailHtml.GetAutographHtml("Regards, <b>Pat</b> <i>Example</i>",isAutographHtml:true));
			Assert.AreEqual("",BillingEmailHtml.GetBodyError("{|\r\n!Day!!Hours\r\n|-\r\n|Monday||8 to 5\r\n|}",EmailType.Html));
			Assert.AreEqual("Line 2: this mark has no end: <b>",BillingEmailHtml.GetBodyError("One\r\n<b>two",EmailType.Html));
			Assert.AreEqual("",BillingEmailHtml.GetBodyError("Balance < 5",EmailType.Html));
		}
	}
}
