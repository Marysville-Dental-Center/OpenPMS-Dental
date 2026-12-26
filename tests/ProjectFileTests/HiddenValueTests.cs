// HIDDEN-VALUES (docs/port-notes/HIDDEN-VALUES.md): a window that fills a list without the hidden entries, and saves the choice by its place in that list or by the chosen object, loses a
// stored value that was hidden since. This finds the next one. HiddenValueWindows.tsv holds the places that were judged right, each with its reason. Source scan only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ProjectFileTests {
	[TestClass]
	public class HiddenValueTests {
		private const string KINDS="(?:Def|Provider|Clinic|Employee|FeeSched|Site|Userod|ClaimForm|Carrier|Operatory|AppointmentType|Laboratory|CovCat|CodeGroup|AutoCode)";
		///<summary>A list without the hidden entries.</summary>
		private static readonly Regex _regexFill=new Regex(@"GetDefsForCategory\([^;]*,\s*(?:isShort:\s*)?true\s*\)|GetDeepCopy\((?:isShort:\s*)?true\)|GetListDeep\(true\)|GetWhere\(.*,\s*(?:isShort:\s*)?true\)"
			+@"|!\w+\.IsHidden|IsHidden\s*==\s*false|GetProvsForClinic|GetForUserod\(|Get(?:Positive|Negative|DiscountPlan)AdjTypes|GetUnearnedDefs|GetHiddenUnearnedDefs|GetEmpsForClinic",RegexOptions.Compiled);
		///<summary>The choice by its place in a list of the window's own, or by the chosen object, which is null for one that isn't in the list.</summary>
		private const string CHOICE=@"(?:\[\s*(?:combo|list|_list)\w*\.SelectedInd(?:ex|ices\[\w+\])\s*(?:-\s*\d)?\s*\]\)?\.\w+Num\b|\.GetSelected<\w+>\(\)\??\.\w+Num\b|SelectedIndex\s*(?:==|>|<=|>=)\s*0\s*\?)";
		///<summary>Something that is kept: a field, a preference, a list, a text.</summary>
		private static readonly Regex _regexSave=new Regex(@"(?:^[\w.]+\.\w+\s*=[^=].*|\.Update\w+\(.*|^\w+\.Add\(.*|^str\w+=.*)"+CHOICE
			+@"|^(?:"+KINDS+@"\s+)?\w+\s*=\s*\w+\.GetSelected<"+KINDS+@">\(\);|\[id\w*\s*-\s*1\]\.\w+Num\b|\[index\s*-\s*1\]\.\w+Num\b",RegexOptions.Compiled);

		private static int CountSaves(string text) {
			List<string> listLines=text.Split('\n').Select(x => x.Trim()).Where(x => !x.StartsWith("//",StringComparison.Ordinal)).ToList();
			return listLines.Any(x => _regexFill.IsMatch(x)) ? listLines.Count(x => _regexSave.IsMatch(x)) : 0;
		}

		[TestMethod]
		public void NoWindow_SavesAChoiceThatLosesAHiddenValue() {
			string root=FixtureFolder.RepoRoot();
			Dictionary<string,int> dictFound=new Dictionary<string,int>(StringComparer.Ordinal);
			foreach(string path in new[] { "OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))) {
				string pathRelative=path.Substring(root.Length+1).Replace('\\','/');
				if(Regex.IsMatch(pathRelative,@"/(bin|obj|Forms Reports)/|\.designer\.cs$",RegexOptions.IgnoreCase)) {
					continue;
				}
				int count=CountSaves(File.ReadAllText(path));
				if(count>0) {
					dictFound[pathRelative]=count;
				}
			}
			Dictionary<string,string[]> dictRight=File.ReadAllLines(Path.Combine(root,"tests","ProjectFileTests","HiddenValueWindows.tsv")).Where(x => x!="" && x[0]!='#').Select(x => x.Split('\t'))
				.ToDictionary(x => x[0],x => x,StringComparer.Ordinal);
			List<string> listProblems=dictFound.Where(x => !dictRight.ContainsKey(x.Key)).Select(x => x.Key+": "+x.Value+" place(s) that may lose a hidden value.").ToList();
			listProblems.AddRange(dictFound.Where(x => dictRight.ContainsKey(x.Key) && dictRight[x.Key][1]!=x.Value.ToString()).Select(x => x.Key+": "+x.Value+" place(s), the list has "+dictRight[x.Key][1]+"."));
			listProblems.AddRange(dictRight.Keys.Where(x => !dictFound.ContainsKey(x)).Select(x => x+": nothing any more; take its row out of the list."));
			listProblems.AddRange(dictRight.Values.Where(x => x.Length!=3 || x[2].Trim()=="").Select(x => x[0]+": without a reason."));
			Assert.AreEqual("",string.Join(Environment.NewLine,listProblems),"A stored value that was hidden since is not in the list: set it with SetSelectedDefNum, SetSelectedProvNum or SetSelectedKey (a "
				+"list box: SetSelectedKeyWithHidden) and read it with GetSelectedDefNum, GetSelectedProvNum or GetSelectedKey (docs/port-notes/HIDDEN-VALUES.md). Right as it is: a row in HiddenValueWindows.tsv.");
		}

		///<summary>What was wrong in the windows of HIDDEN-VALUES is found, and the right way is not.</summary>
		[TestMethod]
		public void TheScan_FindsTheFault_AndNotTheRightWay() {
			const string fill="_listDefs=Defs.GetDefsForCategory(DefCat.TxPriorities,true);\n";
			foreach(string line in new[] {
				"_procedure.Priority=comboPriority.SelectedIndex==0 ? 0 : _listDefsTxPriority[comboPriority.SelectedIndex-1].DefNum;",
				"_appointment.Assistant=comboAssistant.GetSelected<Employee>().EmployeeNum;",
				"_dunning.BillingType=_listDefsBillingTypes[listBillType.SelectedIndex-1].DefNum;",
				"ProviderCur.FeeSched=listFeeSched.GetSelected<FeeSched>().FeeSchedNum;",
				"Def defSelectedStatus=comboStatus.GetSelected<Def>();//Null when 'None' is selected.",
				"row.PayTrackingDefNum=idx==0 ? 0 : _listDefs[idx-1].DefNum;",
				"listAutoCodeNums.Add(_listAutoCodesShortDeep[listAutoCodes.SelectedIndices[i]].AutoCodeNum);",
				"changed|=Prefs.UpdateLong(PrefName.TaskAttachmentCategory,comboImageCategoryFolders.GetSelected<Def>()?.DefNum??0);",
			}) {
				Assert.AreEqual(1,CountSaves(fill+"\t\t\t"+line),line);
				Assert.AreEqual(0,CountSaves("\t\t\t"+line),"Without a list that leaves out the hidden ones: "+line);
				Assert.AreEqual(0,CountSaves(fill+"\t\t\t//"+line),"A comment: "+line);
			}
			Assert.AreEqual(0,CountSaves(fill+"_procedure.Priority=comboPriority.GetSelectedDefNum();\nif(comboPriority.SelectedIndex==0) {"));
		}
	}
}
