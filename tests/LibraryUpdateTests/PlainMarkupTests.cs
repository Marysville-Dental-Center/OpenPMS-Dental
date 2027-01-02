// EMAIL-PICTURES (docs/port-notes/EMAIL-PICTURES.md): MarkupEdit.ToPlainMarkup, text as e-mail markup that shows exactly the text. The table is also the
// OpenPMS API's test of its own translation. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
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
			string xhtml=MarkupEdit.TranslateToXhtml(MarkupEdit.ToPlainMarkup(text),canAggregate:false);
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

		///<summary>The value, the template before it, and what is filled in. _ is the zero-width space.</summary>
		private static readonly (string value,string before,string filled)[] _arrayValues=new[] {
			("Ann","Dear ","Ann"),
			("Ann & Bob","Dear ","Ann & Bob"),
			("<b>x</b>","Dear ","&<b&>x&</b&>"),
			("[[img:logo.png]]","Dear ","_[_[_img:logo.png_]_]_"),
			("[SSN]","Dear ","_[_SSN_]_"),
			("a||b!!c","|","a_|_|_b_!_!c"),
			("{|x|}","","_{_|_x_|_}_"),
			("Tom &","Dear ","Tom _&_"),
			("#5","Suite ","#5"),
			("#5","","{{nbsp}}#5"),
			("#5","Line\r\n","{{nbsp}}#5"),
			("#5","a|","#5"),
			("#5","[[color:red|","#5"),
			("#5","{|\n!Width=\"100\"|Head\n|-\n|","{{nbsp}}#5"),
			("*5","{|\n!Width=\"100\"|Head!!Width=\"100\"|Head\n|-\n|a||[Title]","{{nbsp}}*5"),
			("#5","{|\n!Width=\"100\"|","#5"),
			("#5","{|\n!Width=\"100\"|Head\n|-\n|[[color:red|","#5"),
			("#5","{|\n!Width=\"100\"|Head\n|-\n|a\n|}\na||","#5"),
			("#5","Line\n[Title][NameF]","{{nbsp}}#5"),
			("one\n*two","List: ","one\n{{nbsp}}*two"),
			("a\"b'c","<a href=\"","a%22b%27c"),
			("a\"b'c","<a href=\"x\">","a\"b'c"),
			("a\"b'c","5 &< ","a\"b'c"),
			("a\"b'c","<img src='","a%22b%27c"),
			("a\"b'c","<a title=\"","a\u201Db'c"),
			("a\"b'c","<a href=\"x\" title='","a\"b\u2019c"),
			("a\"b'c","<a title=\"&<x&>\" name=","a\u201Db\u2019c"),
			//a "<" that begins no mark, and a ">" between quotation marks, end no mark
			("a\"b'c <d>","<a title=\"3 < ","a\u201Db'c &<d&>"),
			("a\"b'c","<a title=\"3 > ","a\u201Db'c"),
			("a\"b'c","<a title='< 3 > ","a\"b\u2019c"),
			("a\"b'c","<a href=\"https://www.example.com/?a=<3>&b=","a%22b%27c"),
			("a\"b'c","<a title=\"x='\" name=\"","a\u201Db'c"),
			("a\"b'c","<a title=\"3 > 2\">","a\"b'c"),
			("a\"b'c","<b>\"3 < ","a\"b'c"),
			("1 Main St\r\nSuite 2\n#3","<a href=\"","1 Main St Suite 2 #3"),
			("a\"b'c\nd","[[img:","a\u201Db'c d"),
			("a\"b'c\nd","[[color:","a\u201Db'c d"),
			("a\"b'c\nd","[[font:courier|","a\"b'c\nd"),
		};

		[TestMethod]
		public void ToPlainMarkupValue_IsTheTable() {
			foreach((string value,string before,string filled) in _arrayValues) {
				Assert.AreEqual(filled.Replace('_','\u200B'),MarkupEdit.ToPlainMarkupValue(value,before),before+value);
			}
		}

		///<summary>A name with a quotation mark ended the attribute after "3 &lt; " or "3 &gt; ", and could add one of its own.</summary>
		[TestMethod]
		public void AValueInAnAttribute_StaysInIt() {
			foreach(string before in new[] { "","3 < ","3 > ","< 3 > " }) {
				foreach((char quote,string title) in new[] { ('"',"Ann \u201DO'Neil\u201D name=\u201Dx\u201D <b>"),('\'',"Ann \"O\u2019Neil\" name=\"x\" <b>") }) {
					StringBuilder stringBuilder=new StringBuilder("<a title="+quote+before+"[NameF]"+quote+">One</a>");
					ReplaceTags.ReplaceOneTag(stringBuilder,"[NameF]","Ann \"O'Neil\" name=\"x\" <b>",EmailType.Html);
					System.Xml.Linq.XElement element=System.Xml.Linq.XElement.Parse(MarkupEdit.TranslateToXhtml(ReplaceTags.Finish(stringBuilder.ToString()),canAggregate:false)).Descendants("a").Single();
					Assert.AreEqual("title="+before+title,string.Join("|",element.Attributes().Select(x => x.Name+"="+x.Value)),before);
					Assert.AreEqual("One",element.Value);
				}
			}
		}

		///<summary>Whatever stands around the tag, the template keeps its own marks and the value adds none.</summary>
		[TestMethod]
		public void Values_InAMarkupTemplate_AddNoMark() {
			string[] arrayTemplates=new[] { "[X]","Dear [X],\nbye","<b>[X]</b> and [X]","[[color:red|[X]]]","*[X]\n*two","{|\n!Width=\"100\"|[X]!!Width=\"100\"|B\n|-\n|[X]||[X]\n|}",
				"<a href=\"mailto:[X]\">[X]</a>","[Y][X] <i>z</i>","&[X]<i>z</i>","[[X]]" };
			string[] arrayParts=new[] { "&","<",">","[","]","{","|","}","*","#","!","\"","'"," ","a","[[img:a.png]]","<b>","</b>","[[color:red|","]]","{{nbsp}}","[Y]","$0","$1","\u00FC" };
			Random random=new Random(20261225);
			foreach(string template in arrayTemplates) {
				string Fill(string value) {
					StringBuilder stringBuilder=new StringBuilder(template);
					ReplaceTags.ReplaceOneTag(stringBuilder,"[X]",value,EmailType.Html);
					ReplaceTags.ReplaceOneTag(stringBuilder,"[Y]","",EmailType.Html);
					return MarkupEdit.TranslateToXhtml(ReplaceTags.Finish(stringBuilder.ToString()),canAggregate:false);
				}
				string GetTags(string xhtml) {
					return string.Join("",Regex.Matches(xhtml,"<[^>]*>").Select(x => Regex.Replace(x.Value,"\"mailto:[^\"]*\"","")));
				}
				string tags=GetTags(Fill("v"));
				for(int i=0;i<400;i++) {
					string value=string.Concat(Enumerable.Range(0,random.Next(1,7)).Select(x => arrayParts[random.Next(arrayParts.Length)]));
					string xhtml=Fill(value);
					Assert.AreEqual(tags,GetTags(xhtml),template+": "+value+"\r\n"+xhtml);
					if(!template.Contains("mailto") && value.Trim()==value) {
						StringAssert.Contains(WebUtility.HtmlDecode(xhtml).Replace("\u200B","").Replace('\u00A0',' '),value,template+"\r\n"+xhtml);
					}
				}
			}
		}

		///<summary>In an attribute and in the name of a colour or a font: the markup is still translated, whatever the value holds, and nothing is added to it.</summary>
		[TestMethod]
		public void Values_InsideATag_NeverEndIt() {
			string[] arrayParts=new[] { "\"","'","\n","\r\n","\r","&","<",">","a","1 Main St","[","]","|",">x","=","{{nbsp}}","\" b=\"" };
			Random random=new Random(20261226);
			foreach((string template,string shown) in new[] { ("<a href=\"[X]\">link</a>","link"),("<a href='[X]' title='[X]'>link</a>","link"),("<b title=\"[X]\">bold</b> [Y]","bold "),("[[color:[X]|text]]",null!),
				("[[font:[X]|text]]",null!) })
			{
				for(int i=0;i<600;i++) {
					string value=string.Concat(Enumerable.Range(0,random.Next(1,7)).Select(x => arrayParts[random.Next(arrayParts.Length)]));
					StringBuilder stringBuilder=new StringBuilder(template);
					ReplaceTags.ReplaceOneTag(stringBuilder,"[X]",value,EmailType.Html);
					ReplaceTags.ReplaceOneTag(stringBuilder,"[Y]","",EmailType.Html);
					string xhtml=MarkupEdit.TranslateToXhtml(ReplaceTags.Finish(stringBuilder.ToString()),canAggregate:false);
					System.Xml.Linq.XElement[] arrayElements=System.Xml.Linq.XElement.Parse(xhtml.Replace("&nbsp;","&#160;")).Descendants().Where(x => x.Name!="p").ToArray();
					Assert.AreEqual(1,arrayElements.Length,template+": "+value+"\r\n"+xhtml);
					int countAttributes=Regex.Matches(template,"=[\"']").Count;
					Assert.AreEqual(countAttributes==0 ? 1 : countAttributes,arrayElements[0].Attributes().Count(),template+": "+value+"\r\n"+xhtml);
					if(shown!=null) {
						Assert.AreEqual(shown.Trim(),arrayElements[0].Value,xhtml);
					}
				}
			}
		}

		///<summary>Finished HTML gets the value encoded, plain text the value itself.</summary>
		[TestMethod]
		public void Values_InFinishedHtmlAndInPlainText() {
			foreach(string value in new[] { "<b>x</b> & \"y\" 'z'","[[img:logo.png]]","$0 $& $1","[Y]","&amp;" }) {
				string html="<p title=\"[x]\">[X]</p>";
				StringBuilder stringBuilder=new StringBuilder(html);
				ReplaceTags.ReplaceOneTag(stringBuilder,"[X]",value,EmailType.RawHtml);
				Match match=Regex.Match(ReplaceTags.Finish(stringBuilder.ToString()),"^<p title=\"([^\"<>\\[]*)\">([^\"<>\\[]*)</p>$");
				Assert.IsTrue(match.Success,stringBuilder.ToString());
				Assert.AreEqual(value,WebUtility.HtmlDecode(match.Groups[1].Value));
				Assert.AreEqual(value,WebUtility.HtmlDecode(match.Groups[2].Value));
				Assert.AreEqual("a "+value+" [x]",ReplaceTags.Finish(ReplaceTags.ReplaceExactTag("a [X] [x]","[X]",value)));
			}
			Assert.AreEqual("a ",ReplaceTags.ReplaceExactTag("a [X]","[X]",null,EmailType.Html));
		}

		///<summary>A value is never filled in itself, whatever it says and whatever stands beside its tag; a tag of the template that comes later is.</summary>
		[TestMethod]
		public void Values_ThatAreTheNameOfATag_StayAsTheyAre() {
			foreach(EmailType emailType in new[] { EmailType.Regular,EmailType.Html,EmailType.RawHtml }) {
				StringBuilder stringBuilder=new StringBuilder("[A] [[B]] [C][B] [A[C]");
				ReplaceTags.ReplaceOneTag(stringBuilder,"[A]","[C]",emailType);
				ReplaceTags.ReplaceOneTag(stringBuilder,"[B]","C",emailType);
				ReplaceTags.ReplaceOneTag(stringBuilder,"[C]","last",emailType);
				string text=ReplaceTags.Finish(stringBuilder.ToString());
				if(emailType==EmailType.Html) {
					text=text.Replace("\u200B","");
				}
				Assert.AreEqual("[C] [C] lastC [Alast",WebUtility.HtmlDecode(text),emailType.ToString());
			}
			Assert.AreEqual("[b]",ReplaceTags.Finish(ReplaceTags.ReplaceExactTag(ReplaceTags.ReplaceExactTag("[a]","[a]","[b]"),"[b]","x")));
			Assert.IsNull(ReplaceTags.Finish(null!));
		}

		///<summary>The labels of an eForm.</summary>
		[TestMethod]
		public void EFormLabels_AValueThatIsTheNameOfAField_StaysAsItIs() {
			EForm eForm=new EForm { ListEFormFields=new List<EFormField> { new EFormField { FieldType=EnumEFormFieldType.Label,ValueLabel="[nameF] [nameL] [Birthdate]" } } };
			List<StaticTextReplacement> listStaticTextReplacements=new List<StaticTextReplacement> {
				new StaticTextReplacement { StaticTextField=EnumStaticTextField.nameF,NewValue="[Birthdate]" },
				new StaticTextReplacement { StaticTextField=EnumStaticTextField.Birthdate,NewValue="4/12/1980" },
				new StaticTextReplacement { StaticTextField=EnumStaticTextField.nameL,NewValue="[nameF]" },
			};
			EFormFiller.ReplaceStaticTextFields(listStaticTextReplacements,eForm,null,null);
			Assert.AreEqual("[Birthdate] [nameF] 4/12/1980",eForm.ListEFormFields[0].ValueLabel);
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
