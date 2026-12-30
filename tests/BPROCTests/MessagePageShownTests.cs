// PII-MASK (docs/specs/private-fields-on-screens.md, section 2a): the benefits page of a clearinghouse as its window shows it, and a message that is not whole. Synthetic: made-up persons, 555-01xx phones, example.com.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace BPROCTests {
	[TestClass]
	public class MessagePageShownTests {
		private const string SSN="000451234";
		private static readonly List<Patient> _listPatients=new List<Patient> { new Patient { SSN=SSN,Birthdate=new DateTime(1984,3,17) },new Patient { SSN="000459876",Birthdate=new DateTime(1950,11,2) } };

		private static void AssertPage(string expected,string page,List<Patient>? listPatients=null) {
			Assert.AreEqual(expected,MessageTextShown.GetPageShown(page,isBirthdateHidden:true,isSsnHidden:true,listPatients),page);
			Assert.AreEqual(page,MessageTextShown.GetPageShown(page,isBirthdateHidden:false,isSsnHidden:false,listPatients));
		}

		[TestMethod]
		public void AValue_WithTagsAndEntitiesWithinIt_IsFound_AndTheTagsStay() {
			AssertPage("<p>xxx-xx-<b>1234</b></p>","<p>000-45-<b>1234</b></p>");
			AssertPage("<p>SSN: <span class=\"n\">xxx</span>&nbsp;<i>xx</i>&#160;1234</p>","<p>SSN: <span class=\"n\">000</span>&nbsp;<i>45</i>&#160;1234</p>");
			AssertPage("<p>SSN xxx&#45;xx&ndash;1234, xxxxxx234</p>".Replace("xxxxxx234","xxxxx1234"),"<p>SSN 000&#45;45&ndash;1234, 000451234</p>");
			AssertPage("<p>Member ID: xxxxx1<!-- 99 -->234</p>","<p>Member ID: 0&#48;045&shy;1<!-- 99 -->234</p>".Replace("&shy;",""));
			AssertPage("<p>Born x/x<wbr>x/xxxx</p>","<p>Born 3/1<wbr>7/1984</p>",_listPatients);
			AssertPage("<p>xxx.xx.1234 <u>xxxxx</u> xx, xxxx, xx xxx xxxx and xxxxxx</p>","<p>000.45.1234 <u>March</u> 17, 1984, 17 Mar 1984 and 031784</p>",_listPatients);
		}

		[TestMethod]
		public void Markup_IsNeverChanged() {
			string markup="<!DOCTYPE html><html><head><title>Benefits</title><style>.c000451234 { width:000451234px }</style><script>var ssn=\"000-45-1234\";</script></head><!-- SSN 000-45-1234 DOB 03/17/1984 -->"
				+"<body class='SSN 000-45-1234'><a href=\"https://example.com/?dob=03/17/1984&amp;ssn=000451234\" data-text=\"a > b DOB 03/17/1984\">Details</a><img src=\"data:image/png;base64,000451234\"><div style=\"width:000451234px\" id=000451234>";
			AssertPage(markup+"SSN xxxxx1234</div></body></html>",markup+"SSN 000451234</div></body></html>",_listPatients);
		}

		///<summary>What a browser shows is text here too, also where the markup is wrong: nothing of it is taken for a tag and left as it is.</summary>
		[TestMethod]
		public void WrongMarkup_HidesNothing() {
			AssertPage("<!-->SSN xxxxx1234<!-- -->","<!-->SSN 000451234<!-- -->");
			AssertPage("<!--->SSN xxxxx1234<!-- -->","<!--->SSN 000451234<!-- -->");
			AssertPage("<p title=it's>SSN xxxxx1234</p><p title=it's>","<p title=it's>SSN 000451234</p><p title=it's>");
			AssertPage("<p title=\"open>SSN xxxxx1234</p>","<p title=\"open>SSN 000451234</p>");
			AssertPage("<script>a</script x>SSN xxxxx1234<script></script>","<script>a</script x>SSN 000451234<script></script>");
			AssertPage("<noscript>SSN xxxxx1234</noscript>","<noscript>SSN 000451234</noscript>");
			AssertPage("a < b SSN xxxxx1234","a < b SSN 000451234");
			AssertPage("SSN xxxxx1234 <b","SSN 000451234 <b");
		}

		///<summary>What a browser shows out of an attribute; never an address, a style, an id, a name or a script.</summary>
		[TestMethod]
		public void AnAttributeThatIsShown_IsMasked_AndNoOther() {
			AssertPage("<p>Member ID <input name=\"000451234\" value=\"xxxxx1234\"> DOB: <input type=text value='xx/xx/xxxx'></p>","<p>Member ID <input name=\"000451234\" value=\"000451234\"> DOB: <input type=text value='03/17/1984'></p>");
			AssertPage("<p>SSN <input value=xxx>-<input value=xx>-<input value=1234></p>","<p>SSN <input value=000>-<input value=45>-<input value=1234></p>");
			AssertPage("<table><tr><th>DOB</th></tr><tr><td>1 <input value='xx/xx/xxxx'></td></tr></table>","<table><tr><th>DOB</th></tr><tr><td>1 <input value='03/17/1984'></td></tr></table>");
			AssertPage("<input type=\"hidden\" value=\"SSN 000451234\"><p data-ssn=\"SSN 000451234\" onclick=\"a('SSN 000451234')\" style=\"width:000451234px\">a</p>",
				"<input type=\"hidden\" value=\"SSN 000451234\"><p data-ssn=\"SSN 000451234\" onclick=\"a('SSN 000451234')\" style=\"width:000451234px\">a</p>",_listPatients);
			AssertPage("<p>xxx-xx-<b title=\"SSN xxx&#45;xx-1234\">9999</b> <img alt='born x/xx/xxxx' src='SSN-000451234.png'><button value=\"SSN xxxxx1234\">Go</button><textarea placeholder=\"DOB xx/xx/xxxx\"></textarea><option label=\"Birth date x-xx-xx\"></p>",
				"<p>000-45-<b title=\"SSN 000&#45;45-1234\">9999</b> <img alt='born 3/17/1984' src='SSN-000451234.png'><button value=\"SSN 000451234\">Go</button><textarea placeholder=\"DOB 03/17/1984\"></textarea><option label=\"Birth date 3-17-84\"></p>");
		}

		///<summary>Side by side numbers of two cells are never one number.</summary>
		[TestMethod]
		public void ATable_IsReadByItsCells() {
			AssertPage("<table><tr><td>Name</td><td>Jane Sample</td></tr><tr><td>Date of Birth:</td>\r\n <td>xx/xx/xxxx</td><td>Effective</td><td>01/01/2026</td></tr><tr><th>Member ID</th><td>xxxxx1234</td></tr><tr><td>Claim</td><td>123456789</td></tr></table>",
				"<table><tr><td>Name</td><td>Jane Sample</td></tr><tr><td>Date of Birth:</td>\r\n <td>03/17/1984</td><td>Effective</td><td>01/01/2026</td></tr><tr><th>Member ID</th><td>000451234</td></tr><tr><td>Claim</td><td>123456789</td></tr></table>");
			AssertPage("<table><tr><th colspan=2>Person</th><th>DOB</th><th>Member ID</th><th>Effective</th></tr><tr><td>Jane</td><td>Sample</td><td>xx/xx/xxxx</td><td>xxxxx1234</td><td>01/01/2026</td></tr>"
				+"<tr><td>Lee</td><td>Sample</td><td>xx/xx/xxxx</td><td>xxxxx9876</td><td>01/01/2026</td></tr></table><p>01/01/2026 123456789, again xxxxx9876</p>",
				"<table><tr><th colspan=2>Person</th><th>DOB</th><th>Member ID</th><th>Effective</th></tr><tr><td>Jane</td><td>Sample</td><td>03/17/1984</td><td>000451234</td><td>01/01/2026</td></tr>"
				+"<tr><td>Lee</td><td>Sample</td><td>11/02/1950</td><td>000459876</td><td>01/01/2026</td></tr></table><p>01/01/2026 123456789, again 000459876</p>");
			AssertPage("<table><tr><td>00045</td><td>1234</td></tr></table>","<table><tr><td>00045</td><td>1234</td></tr></table>",_listPatients);
			AssertPage("<table><tr><td><table><tr><td>DOB</td></tr><tr><td>xx/xx/xxxx</td></tr></table></td><td>12/01/2026</td></tr></table>","<table><tr><td><table><tr><td>DOB</td></tr><tr><td>03/17/1984</td></tr></table></td><td>12/01/2026</td></tr></table>");
		}

		[TestMethod]
		public void OutsideATable_AWordCountsForItsLineAndTheNext() {
			AssertPage("<div>Birth date</div><div>xx/xx/xxxx</div><div>Service date</div><div>12/01/2026</div>","<div>Birth date</div><div>03/17/1984</div><div>Service date</div><div>12/01/2026</div>");
			AssertPage("<pre>CLAIM NO   SUBSCRIBER ID  BIRTHDATE   SERVICE\n123456789  xxxxx1234      xx/xx/xxxx  12/01/2026</pre>","<pre>CLAIM NO   SUBSCRIBER ID  BIRTHDATE   SERVICE\n123456789  000451234      03/17/1984  12/01/2026</pre>");
		}

		[TestMethod]
		public void OneRightAlone_MasksTheOther() {
			string page="<p>SSN 000-45-1234 DOB 03/17/1984</p>";
			Assert.AreEqual("<p>SSN xxx-xx-1234 DOB 03/17/1984</p>",MessageTextShown.GetPageShown(page,isBirthdateHidden:false,isSsnHidden:true));
			Assert.AreEqual("<p>SSN 000-45-1234 DOB xx/xx/xxxx</p>",MessageTextShown.GetPageShown(page,isBirthdateHidden:true,isSsnHidden:false));
			Assert.AreEqual("",MessageTextShown.GetPageShown(null,true,true));
		}

		///<summary>A page of a megabyte with nothing but the starts of tags is masked at once.</summary>
		[TestMethod,Timeout(30000)]
		public void ALargePage_TakesNoTime() {
			string page=string.Concat(Enumerable.Repeat("<p a=\"'<td = ",80000))+"SSN 000451234";
			Assert.IsFalse(MessageTextShown.GetPageShown(page,true,true,_listPatients).Contains(SSN));
		}

		///<summary>The window: masked on the screen, the page itself for the printer.</summary>
		[TestMethod]
		public void TheWindow_ShowsItMasked_AndPrintsItWhole() {
			string source=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormEtrans270Edit.cs")));
			StringAssert.Contains(source,"_pageShown??=new MessageShown(_htmlResponse,_benefitRequestData.ETag==null ? EtransCur : null,isPage:true,isAsItCame:isPageOfApi);");
			StringAssert.Contains(source,"formWebView.FuncGetHtmlPrint=() => _htmlResponse;");
			StringAssert.Contains(source,"formWebView.HtmlContent=page;");
			Assert.AreEqual(1,Regex.Matches(source,"HtmlContent=").Count);
		}

		///<summary>The practice's own sign-in for a clearinghouse, in an interchange's ISA04 and in REF 4A: for everybody, also with both rights, on the screen and on paper; whatever the separators, wrapped or cut.</summary>
		[TestMethod]
		public void TheSignInOfTheClearinghouse_IsShownToNobody() {
			const string TEXT="ISA*00*          *00*SAMPLEPW  *ZZ*SAMPLELOGIN    *ZZ*RECEIVER       *261227*0930*U*00401*000000001*0*T*:~GS*HS*SENDER*RECEIVER*20261227*0930*1*X*004010X092~ST*270*0001~REF*4A*SAMPLE4A~REF*TJ*990000004~SE*2*0001~GE*1*1~IEA*1*000000001~";
			string shown=TEXT.Replace("SAMPLEPW","xxxxxxxx").Replace("SAMPLE4A","xxxxxxxx");
			foreach(bool isHidden in new[] { true,false }) {
				Assert.AreEqual(shown,MessageTextShown.GetShown(TEXT,isHidden,isHidden));
			}
			Assert.AreEqual(shown,MessageTextShown.HideSignIn(TEXT));
			string Other(string text) => text.Replace('*','|').Replace('~','\'');
			Assert.AreEqual(Other(shown),MessageTextShown.HideSignIn(Other(TEXT)));
			string lines=TEXT.Replace("~","~\r\n");
			Assert.AreEqual(shown.Replace("~","~\r\n"),MessageTextShown.HideSignIn(lines));
			string cut=TEXT.Substring(0,TEXT.IndexOf("SAMPLE4A",StringComparison.Ordinal)+5);
			StringAssert.EndsWith(MessageTextShown.HideSignIn(cut),"REF*4A*xxxxx");
			Assert.AreEqual(shown.Replace("ISA*00*          *","ISA*00*xxxx      *"),MessageTextShown.HideSignIn(TEXT.Replace("ISA*00*          *","ISA*00*AUTH      *")),"ISA02 too, when it is filled in.");
			string blank=TEXT.Replace("SAMPLEPW","        ").Replace("REF*4A*SAMPLE4A~","");
			Assert.AreEqual(blank,MessageTextShown.HideSignIn(blank),"Without one nothing changes.");
			Assert.AreEqual("VISA 4111, REF*4A*1",MessageTextShown.HideSignIn("VISA 4111, REF*4A*1"));
			Assert.AreEqual("",MessageTextShown.HideSignIn(null));
			string window=File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Logic","MessageShown.cs")));
			StringAssert.Contains(window,"TextPrint=MessageTextShown.HideSignIn(_text)");
			StringAssert.Contains(File.ReadAllText(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormEtransEdit.cs"))),"_textPrint??MessageTextShown.HideSignIn(_msgText);");
		}

		///<summary>Cut off within a number or a birth date: what is there of it is masked whole, as nobody knows where it ends.</summary>
		[TestMethod]
		public void AMessageCutOffWithinAValue_ShowsNothingOfIt() {
			string start="ISA*00*          *00*          *ZZ*SENDER         *ZZ*RECEIVER       *261227*0930*^*00501*000000001*0*T*:~GS*HC*SENDER*RECEIVER*20261227*0930*1*X*005010X224A2~ST*837*0001~NM1*QC*1*SAMPLE*JANE";
			Assert.AreEqual(start+"****34*xxxxxxx",MessageTextShown.GetShown(start+"****34*0004512",true,true));
			Assert.AreEqual(start+"~DMG*D8*xxxxxx",MessageTextShown.GetShown(start+"~DMG*D8*198403",true,true));
			string text=start+"****34*000451234~DMG*D8*19840317*F~CLM*1*120";
			string wrapped=string.Join("\r\n",Enumerable.Range(0,(text.Length+79)/80).Select(x => text.Substring(x*80,Math.Min(80,text.Length-x*80))));
			Assert.AreEqual(MessageTextShown.GetShown(text,true,true),MessageTextShown.GetShown(wrapped,true,true),"Also wrapped at 80 characters, in one line.");
			string lines=text.Replace("~","~\r\n");
			Assert.AreEqual(lines.Replace(SSN,"xxxxx1234").Replace("19840317","xxxxxxxx"),MessageTextShown.GetShown(lines,true,true),"One segment a line: as it is.");
		}
	}
}
