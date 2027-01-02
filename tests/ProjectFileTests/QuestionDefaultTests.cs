// A question whose Yes does something a second time (a payment, a charge, something that was sent) has No as its default button, so that Enter pressed in passing does no harm.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class QuestionDefaultTests {
		private static readonly Regex _regexCall=new Regex(@"\b(?:\w*(?:MsgBox|MessageBox)\.Show\w*|Show)\(");
		///<summary>What such a question says, or the method that words it.</summary>
		private static readonly Regex _regexTwice=new Regex(@"\btwice\b|\balready (?:been )?(?:entered|paid|posted|charged|sent|submitted)\b|already has a sales tax|more than once per month|Charge (?:again|anyway)|before mailing it again\. Go on|GetAskAgainText\(|\baskAgain\b"
			+@"|GetPageMayBePaidText\(|CardSameAmountL\.GetText\(|CardSameAmountL"",""Could not check",RegexOptions.IgnoreCase);
		private static readonly Regex _regexRight=new Regex(@"ShowDefaultNo\(|MessageBoxDefaultButton\.Button[23]|messageBoxDefaultButton\b");
		///<summary>Right as they are: file, a part of the call, why.</summary>
		private static readonly string[][] _arrayRight={
			new[] { "OpenPmsDental/Forms/FormOIDRegistryInternal.cs","Identifiers already sent to HL7","Nothing is done twice: what was sent before is only named." },
		};

		///<summary>The calls with Yes and No, or OK and Cancel, whole.</summary>
		private static IEnumerable<string> GetQuestions(string text) {
			foreach(Match match in _regexCall.Matches(text)) {
				int depth=1;
				bool isInString=false;
				int i=match.Index+match.Length;
				for(;i<text.Length && depth>0;i++) {
					char c=text[i];
					if(isInString) {
						if(c=='\\') {
							i++;
						}
						else if(c=='"') {
							isInString=false;
						}
					}
					else if(c=='"') {
						isInString=true;
					}
					else if(c=='(') {
						depth++;
					}
					else if(c==')') {
						depth--;
					}
				}
				string call=text.Substring(match.Index,Math.Min(i,text.Length)-match.Index);
				if(Regex.IsMatch(call,@"\b(?:YesNo|YesNoCancel|OKCancel)\b")) {
					yield return Regex.Replace(Regex.Replace(call,@"""\s*\+\s*""",""),@"\s+"," ");
				}
			}
		}

		private static bool IsWrong(string question) {
			return _regexTwice.IsMatch(question) && !_regexRight.IsMatch(question);
		}

		[TestMethod]
		public void AQuestionAboutDoingItTwice_HasNoAsItsDefault() {
			string root=FixtureFolder.RepoRoot();
			List<string> listProblems=new List<string>();
			HashSet<string[]> hashSetUsed=new HashSet<string[]>();
			foreach(string path in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))) {
				string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
				if(Regex.IsMatch(pathRelative,@"/(bin|obj)/",RegexOptions.IgnoreCase)) {
					continue;
				}
				foreach(string question in GetQuestions(File.ReadAllText(path)).Where(IsWrong)) {
					string[] arrayRight=_arrayRight.FirstOrDefault(x => x[0]==pathRelative && question.Contains(x[1],StringComparison.Ordinal));
					if(arrayRight==null) {
						listProblems.Add(pathRelative+": "+question);
					}
					else {
						hashSetUsed.Add(arrayRight);
					}
				}
			}
			listProblems.AddRange(_arrayRight.Where(x => !hashSetUsed.Contains(x)).Select(x => x[0]+": nothing any more with "+x[1]+"; take its row out of the list."));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"Ask it with MsgBox.ShowDefaultNo, or with MessageBoxDefaultButton.Button2. Nothing is done twice by it: a row in the list of this test, with the reason.");
		}

		[TestMethod]
		public void TheScan_FindsTheFault_AndNotTheRightWay() {
			Assert.IsTrue(GetQuestions("if(MsgBox.Show(this,MsgBoxButtons.YesNo,\"Entering it again would post the payment \"\r\n\t+\"twice.\\r\\nContinue?\")) {").Any(IsWrong));
			Assert.IsTrue(GetQuestions("MessageBox.Show(this,_doubt.GetAskAgainText(),\"\",MessageBoxButtons.YesNo)").Any(IsWrong));
			Assert.IsFalse(GetQuestions("MsgBox.ShowDefaultNo(this,MsgBoxButtons.YesNo,\"... twice. Continue?\")").Any(IsWrong));
			Assert.IsFalse(GetQuestions("MessageBox.Show(\"... twice?\",\"\",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)").Any(IsWrong));
			Assert.IsFalse(GetQuestions("MsgBox.Show(this,\"It was sent twice.\")").Any(IsWrong),"no question");
		}
	}
}
