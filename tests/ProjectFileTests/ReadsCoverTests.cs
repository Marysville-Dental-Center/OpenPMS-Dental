// API-READS (docs/specs/api-reads.md, section 5.3): what lies over a window until its answer is there has to go when the answer comes. ApiScreen draws the answer first and tells "Shown" afterwards, and Leave
// tells nothing. So a condition that the drawing has just changed keeps the cover on, and staff see "Loading..." for good. This test names every window with a condition before it passes the state on, so that
// each new one is looked at. Read from the source. EraWindowCoverTests opens two of the windows.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class ReadsCoverTests {
		private const string BY_FOLLOWER="WhenShown fills the window, after the state";
		private const string BY_ITSELF="the window is filled after the drawing, and takes the cover away itself then";
		///<summary>File, conditions before the state is passed on, and why the cover goes all the same. Before a line is added or changed: open the window through the stand-in of the OpenPMS API, and see that
		///nothing covers it once the answer is there.</summary>
		private static readonly (string file,string conditions,string why)[] _arrayKnown={
			("ApiDialog.cs","IsFilled || _isFilling || _isFillFailed",BY_ITSELF),
			("CoveredWindowReads.cs","IsFilled || _isFillFailed",BY_ITSELF),
			("CtrlCrm.xaml.cs","_crmUi==null || _crmUi.IsPreview || !IsNothingRead; IsVisible","the first list that is read tells the state itself (ListIsRead); it is asked for as soon as the module is on the screen"),
			("FormAdjust.Reads.cs","!_isAskedFor","only the same method sets it back, after it has passed the state on"),
			("FormApptEdit.Reads.cs","_isFilled || _isFilling",BY_ITSELF),
			("FormClaimEdit.Reads.cs","_isFilled",BY_FOLLOWER),
			("FormClaimPayBatch.Reads.cs","_isFilled",BY_FOLLOWER),
			("FormClaimProc.Reads.cs","_isFilled",BY_FOLLOWER),
			("FormDepositEdit.Reads.cs","_isFilled",BY_FOLLOWER),
			("FormEtrans835Edit.Reads.cs","_isReadsShown","only the same method sets it, after it has passed the state on"),
			("FormOrthoChart.Reads.cs","_isFilled",BY_FOLLOWER),
		};
		///<summary>What says nothing about the drawing: the window is closed, there was no answer, or another patient was chosen since.</summary>
		private static readonly Regex _regexHarmless=new Regex(@"^(?:!?(?:\w+\.)?IsDisposed|!_form\.Modal|screenLoadState[!=]=.*|apiException\w*\?.*|isGone|.*\.Question\?\.PatNum[!=]=patNum|!\w+\.Equals\(_apiScreen\w*\.Question\))$");
		private static readonly Regex _regexMethod=new Regex(@"\n(\t+)[^\n]*\([^\n]*ScreenLoadState (\w+)[^\n]*\) \{\n(.*?)\n\1\}",RegexOptions.Singleline);

		private static IEnumerable<(string name,string text)> ReadSources() {
			string root=FixtureFolder.RepoRoot();
			string separator=Path.DirectorySeparatorChar.ToString();
			return new[] { "OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains(separator+"obj"+separator) && !x.Contains(separator+"bin"+separator))
				.Select(x => (Path.GetFileName(x),Regex.Replace(File.ReadAllText(x).Replace("\r",""),@"//[^\n]*","")));
		}

		///<summary>"" when nothing but harmless ones stands there.</summary>
		private static string GetConditions(string textBefore) {
			return string.Join("; ",Regex.Matches(textBefore,@"\bif\((.*)\) \{").Select(x => x.Groups[1].Value)
				.Where(x => !x.StartsWith("screenLoadState==ScreenLoadState.Failed",StringComparison.Ordinal))
				.Select(x => string.Join(" || ",x.Split(new[] { " || " },StringSplitOptions.None).Where(y => !_regexHarmless.IsMatch(y)))).Where(x => x!=""));
		}

		[TestMethod]
		public void EachConditionBeforeTheState_IsKnown() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadSources()) {
				foreach(Match match in _regexMethod.Matches(text)) {
					Match matchTell=Regex.Match(match.Groups[3].Value,@"otice\w*[!?]?\.Tell\("+match.Groups[2].Value+@"\b");
					if(!matchTell.Success) {
						continue;
					}
					count++;
					string conditions=GetConditions(match.Groups[3].Value.Substring(0,matchTell.Index));
					if(conditions!="") {
						listFound.Add(name+": "+conditions);
					}
				}
			}
			Assert.IsTrue(count>=20,"Methods that pass the state on: "+count);
			Assert.AreEqual(string.Join("\n",_arrayKnown.Select(x => x.file+": "+x.conditions).OrderBy(x => x,StringComparer.Ordinal)),string.Join("\n",listFound.OrderBy(x => x,StringComparer.Ordinal)),
				"A condition decides whether what covers a window is told the state. The drawing comes before the state: is the condition still right after it? See the list in this file.");
		}

		///<summary>HALF-FILLED: a window that is filled when its answer has come can need another one for it. Filled half-way, it closes and stores nothing (OpeningWindow.Fill).</summary>
		[TestMethod]
		public void EachWindowThatIsFilledLater_ClosesWhenTheFillingGetsNoAnswer() {
			string[] arrayOwnWay={ "FormEtrans835Edit.Reads.cs","CtrlCrm.xaml.cs" };//covered again, and the next answer begins anew
			Dictionary<string,string> dictTexts=ReadSources().GroupBy(x => x.name).ToDictionary(x => x.Key,x => string.Join("\n",x.Select(y => y.text)));
			string[] arrayFiles=_arrayKnown.Select(x => x.file).Except(arrayOwnWay).Concat(new[] { "ApiWindowRead.cs","FormPatientEdit.Reads.cs","FormTaskEdit.Reads.cs" }).ToArray();
			Assert.AreEqual("",string.Join(", ",arrayFiles.Where(x => !dictTexts[x].Contains("OpeningWindow.Fill(",StringComparison.Ordinal))));
			//These delete what is stored already when a new one is closed with Cancel. Closed by itself, a claim, a payment or a patient would be gone without a word of the user.
			string[] arrayDeleting={ "FormClaimEdit.Reads.cs","FormClaimPayBatch.Reads.cs","FormPatientEdit.Reads.cs" };
			Assert.AreEqual("",string.Join(", ",arrayDeleting.Where(x => !Regex.IsMatch(dictTexts[x],@"if\((IsFromClaim && )?IsNew\) \{\s*fill\(\);\s*\}\s*else \{\s*OpeningWindow\.Fill\("))));
		}

		///<summary>A window that closes itself later can be gone by then, taken away by the log-off: BeginInvoke throws without its handle. OpeningWindow.CloseLater looks first.</summary>
		[TestMethod]
		public void NoWindowClosesItselfLater_WithoutLookingWhetherItIsThere() {
			Assert.AreEqual("OpeningWindow.cs",string.Join(", ",ReadSources().SelectMany(x => Regex.Matches(x.text,@"\bBeginInvoke\((?:new Action\(|\((?:System\.)?Action\))?(?:\w+\.)?Close\b").Select(y => x.name))));
		}

		///<summary>Leave tells no state: who leaves a question while it loads takes the notice away too.</summary>
		[TestMethod]
		public void WhoLeavesAQuestion_TakesTheNoticeAway() {
			List<string> listFound=new List<string>();
			int count=0;
			foreach((string name,string text) in ReadSources()) {
				foreach(Match match in Regex.Matches(text,@"\w*[sS]creen\w*[!?]?\.Leave\(\);")) {
					count++;
					int end=text.IndexOf("\n\t\t}\n",match.Index,StringComparison.Ordinal);//of the method
					if(!text.Substring(match.Index,end-match.Index).Contains(".Tell(ScreenLoadState.Shown")) {
						listFound.Add(name+": "+Regex.Matches(text.Substring(0,match.Index),@"\n\t\t\w[^\n]*?(\w+)\([^\n]*\) \{\n").Last().Groups[1].Value);
					}
				}
			}
			Assert.IsTrue(count>=10,"Places: "+count);
			Assert.AreEqual("ApiListWindow.cs: Forget",string.Join("\n",listFound),"After Forget comes the next question, which tells Loading. The others show nothing afterwards.");
		}
	}
}
