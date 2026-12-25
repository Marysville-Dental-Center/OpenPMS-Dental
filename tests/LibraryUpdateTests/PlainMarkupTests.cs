// EMAIL-PICTURES (docs/port-notes/EMAIL-PICTURES.md): MarkupEdit.ToPlainMarkup, text as e-mail markup that shows exactly the text. The table is also the
// OpenPMS API's test of its own translation. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace LibraryUpdateTests {
	[TestClass]
	public class PlainMarkupTests {
		///<summary>The text, and its markup. _ is the zero-width space.</summary>
		private static readonly (string text,string markup)[] _arrayExamples=new[] {
			("",""),
			("See you at 3, thanks.","See you at 3, thanks."),
			("&","&"),
			("&&","&&"),
			("a & b &amp; c","a & b &amp; c"),
			("<b>bold</b>","&<b&>bold&</b&>"),
			("&<","&&<"),
			("&>","&&>"),
			("&&<b&&>","&&&<b&&&>"),
			("Pat Example <pat@example.com>","Pat Example &<pat@example.com&>"),
			("<img src=\"logo.png\"></img>","&<img src=\"logo.png\"&>&</img&>"),
			("<h1>Heading</h1>","&<h1&>Heading&</h1&>"),
			("[[img:logo.png]]","[_[img:logo.png]_]"),
			("[[keywords: one, two]]","[_[keywords: one, two]_]"),
			("[[a page]]","[_[a page]_]"),
			("[[12]]","[_[12]_]"),
			("[[file:C:\\a.txt]]","[_[file:C:\\a.txt]_]"),
			("[[folder:C:\\a]]","[_[folder:C:\\a]_]"),
			("[[filecloud:AtoZ/a.txt]]","[_[filecloud:AtoZ/a.txt]_]"),
			("[[foldercloud:AtoZ/a]]","[_[foldercloud:AtoZ/a]_]"),
			("[[list:Names]]","[_[list:Names]_]"),
			("[[PatNum:12]]","[_[PatNum:12]_]"),
			("[[color:red|text]]","[_[color:red|text]_]"),
			("[[font:courier|text]]","[_[font:courier|text]_]"),
			("[[color:red|two\r\nlines]]","[_[color:red|two\r\nlines]_]"),
			("[[unfinished","[_[unfinished"),
			("the end]]","the end]_]"),
			("[[[a]]]","[_[_[a]_]_]"),
			("a[0] b[1]","a[0] b[1]"),
			("{|\n!Width=\"100\"|Head\n|-\n|Cell\n|}","{_|\n!Width=\"100\"|Head\n|-\n|Cell\n|_}"),
			("{|}","{_|_}"),
			("{{nbsp}}","{_{nbsp}}"),
			("{{other}}","{{other}}"),
			("*one\r\n*two","{{nbsp}}*one\r\n{{nbsp}}*two"),
			("* one\n** two","{{nbsp}}* one\n{{nbsp}}** two"),
			("#1\n#2","{{nbsp}}#1\n{{nbsp}}#2"),
			("text\n * not at the start","text\n * not at the start"),
			("2*3 #4","2*3 #4"),
			("'''bold''' ''italic''","'''bold''' ''italic''"),
			("== Heading ==","== Heading =="),
			("-----\r\n_____","-----\r\n_____"),
			("two  spaces","two  spaces"),
			("Gr\u00FC\u00DFe, \u00C4rztin M\u00FCller \u5C71 \uD83D\uDE00","Gr\u00FC\u00DFe, \u00C4rztin M\u00FCller \u5C71 \uD83D\uDE00"),
			("form\ffeed, half \uD83D pair","form feed, half   pair"),
			("old\rlines\r*one","old\r\nlines\r\n{{nbsp}}*one"),
			("[cid:image001.png]","[cid:image001.png]"),
			("@@@body@@@","@@@body@@@"),
		};

		private static string Markup(string text) {
			return text.Contains("_____") ? text : text.Replace('_','\u200B');
		}

		///<summary>What a reader sees of an e-mail's xhtml: one paragraph, with line breaks and nothing else.</summary>
		private static string Shown(string xhtml) {
			Match match=Regex.Match(xhtml,@"^<body>\s*(?:<p>(?<text>.*)</p>)?\s*(?:</body>)?$|^<body />$",RegexOptions.Singleline);
			Assert.IsTrue(match.Success,xhtml);
			string text=match.Groups["text"].Value.Replace("\r","").Replace("\n","").Replace("<br />","\n");//a line break of the source itself does not show
			Assert.IsFalse(text.Contains('<'),xhtml);
			return WebUtility.HtmlDecode(text).Replace('\u00A0',' ').Replace("\u200B","");
		}

		private static void CheckShown(string text) {
			string xhtml=MarkupEdit.TranslateToXhtml(MarkupEdit.ToPlainMarkup(text),isPreviewOnly:false,isEmail:true,canAggregate:false);
			//A list's mark has a space before it. A character XML can't hold is a space.
			string expected=Regex.Replace(text.Replace("\r\n","\n").Replace('\r','\n'),"(?<=^|\n)(?=[*#])"," ").Replace('\f',' ').Replace("\u200B","").Replace('\u00A0',' ');
			expected=Regex.Replace(expected,"[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]"," ");
			//A line break at the very end shows with a space behind it.
			Assert.AreEqual(expected.TrimEnd(' ','\n'),Shown(xhtml).TrimEnd(' ','\n'),xhtml);
		}

		[TestMethod]
		public void ToPlainMarkup_IsTheTable() {
			foreach((string text,string markup) in _arrayExamples) {
				Assert.AreEqual(Markup(markup),MarkupEdit.ToPlainMarkup(text),text);
			}
			Assert.AreEqual("",MarkupEdit.ToPlainMarkup(null!));
		}

		[TestMethod]
		public void ToPlainMarkup_ShowsTheText_NoMarkIsRead() {
			foreach((string text,_) in _arrayExamples) {
				CheckShown(text);
				CheckShown("before "+text+" after");
				CheckShown("before\r\n"+text+"\r\nafter");
			}
		}

		///<summary>Marks, parts of marks and characters that comparisons of text may skip, in any order.</summary>
		[TestMethod]
		public void ToPlainMarkup_AnyText_ShowsTheText() {
			string[] arrayParts=new[] { "&","<",">","[","]","{","|","}","*","#","\n","\r\n","\r"," ","a","img:","color:red|","nbsp","{{nbsp}}","{|\n","\n|}","!","|-","\"","'","/","b","\u00AD","\u200B","\u200D",
				"\uFEFF","\u0301","\u0338","\u200D*","\u00A0","\f","\uD83D","</body>","<body>","<li>","&amp;","&lt;","--","!--","\u00FC" };
			Random random=new Random(20261224);
			for(int i=0;i<4000;i++) {
				StringBuilder stringBuilder=new StringBuilder();
				for(int k=random.Next(1,14);k>0;k--) {
					stringBuilder.Append(arrayParts[random.Next(arrayParts.Length)]);
				}
				CheckShown("x"+stringBuilder+"x");
				CheckShown(stringBuilder.ToString().Trim()+"x");
			}
		}

		[TestMethod]
		public void TryGetPlainText_GivesTheTextBack_NullWhenThereIsAMark() {
			foreach((string text,_) in _arrayExamples.Where(x => !x.text.Contains('\f') && !x.text.Contains("old\r"))) {
				Assert.AreEqual(text,MarkupEdit.TryGetPlainText(MarkupEdit.ToPlainMarkup(text)),text);
			}
			foreach(string markup in new[] { "<b>bold</b>","[[img:logo.png]]","*one","&<b&> <i>x</i>","{|\n|}" }) {
				Assert.IsNull(MarkupEdit.TryGetPlainText(MarkupEdit.ToPlainMarkup("a <b> [[c]]\r\n")+markup),markup);
			}
		}
	}
}
