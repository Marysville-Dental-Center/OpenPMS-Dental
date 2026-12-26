// TEXT-LENGTHS (docs/specs/text-lengths.md, section 3): reads the source of every window for boxes whose text is stored in a varchar column, and wants a limit from the
// column's width (TextLimits.Set) for each. The boxes still without one are in Data/text-limits-left.tsv, which only gets shorter. No database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UiRefreshTests.Scan;

namespace UiRefreshTests {
	[TestClass]
	public class TextLimitSourceTests {
		///<summary>_rxPat.Sig=textSig.Text; also with Trim. The object's name tells its class: _rxPat, RxPatCur, rxPatNew.</summary>
		private static readonly Regex _regexStored=new Regex(@"\b_?(\w+)\.(\w+)\s*=\s*(\w+)\.Text(?:\.Trim\(\))?\s*;");
		private static readonly Regex _regexObjectEnd=new Regex("(Cur|New|Old|ToSave|Edit)$");
		private static readonly Regex _regexSet=new Regex(@"_textLimits\.Set<(\w+)>\((\w+),nameof\((\w+)\.(\w+)\)");
		///<summary>Boxes that take only a number or a date, or text of a list.</summary>
		private static readonly Regex _regexOther=new Regex(@"\b(?:ValidDate|ValidNum|ValidNumber|ValidDouble|ValidTime|ComboBox)\s+(\w+)\s*;");

		///<summary>The files of each window, its designer among them, by the part of the name before the first dot.</summary>
		private static IEnumerable<IGrouping<string,string>> GetWindows(string root) {
			return new[] { "OpenPmsDental","WpfControlsOD" }.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))
				.Where(x => !x.Contains("\\obj\\") && !x.Contains("\\bin\\")).GroupBy(x => Path.Combine(Path.GetDirectoryName(x)!,Path.GetFileName(x).Split('.')[0].Trim()));
		}

		///<summary>"Window box table.Column width" of each box of the window that is stored in a varchar column and has no limit from it.</summary>
		private static IEnumerable<string> GetWithoutLimit(string window,string source,Dictionary<string,Type> dictTypes) {
			HashSet<string> hashSetOther=_regexOther.Matches(source).Select(x => x.Groups[1].Value).ToHashSet();
			HashSet<string> hashSetLimited=_regexSet.Matches(source).Select(x => x.Groups[2].Value).ToHashSet();
			foreach(Match match in _regexStored.Matches(source)) {
				string box=match.Groups[3].Value;
				if(!dictTypes.TryGetValue(_regexObjectEnd.Replace(match.Groups[1].Value,""),out Type? type) || hashSetOther.Contains(box) || hashSetLimited.Contains(box)) {
					continue;
				}
				ColumnWidth? columnWidth=ColumnWidths.Find(CrudTableAttribute.GetTableName(type),match.Groups[2].Value);
				if(columnWidth!=null && !columnWidth.IsBytes) {
					yield return window+" "+box+" "+columnWidth+" "+columnWidth.Max;
				}
			}
		}

		[TestMethod]
		public void EveryBoxOfAVarcharColumn_HasTheColumnsLimit() {
			string root=RepoPaths.Root();
			Dictionary<string,Type> dictTypes=typeof(TableBase).Assembly.GetTypes().Where(x => x.IsSubclassOf(typeof(TableBase)) && !x.IsAbstract).GroupBy(x => x.Name)
				.ToDictionary(x => x.Key,x => x.First(),StringComparer.OrdinalIgnoreCase);
			List<string> listFound=GetWindows(root).SelectMany(x => GetWithoutLimit(Path.GetFileName(x.Key),string.Join("\n",x.Select(File.ReadAllText)),dictTypes))
				.Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList();
			List<string> listLeft=File.ReadAllLines(RepoPaths.DataFile("text-limits-left.tsv")).Where(x => x!="" && !x.StartsWith('#')).ToList();
			Assert.AreEqual("",string.Join("\r\n",listFound.Except(listLeft)),"These boxes take more than their column holds: give each _textLimits.Set in its window, and the Save IsTooLong.");
			Assert.AreEqual("",string.Join("\r\n",listLeft.Except(listFound)),"These have their limit now, or are gone: take them out of Data/text-limits-left.tsv.");
		}

		///<summary>A limit nobody asks about at Save would let a long auto note through; one from another column would be wrong.</summary>
		[TestMethod]
		public void EveryLimit_IsAskedAboutAtSave_AndIsOfTheRightColumn() {
			string problems=string.Join("\r\n",GetWindows(RepoPaths.Root()).SelectMany(x => {
				string source=string.Join("\n",x.Select(File.ReadAllText));
				List<string> listProblems=_regexSet.Matches(source).Where(y => y.Groups[1].Value!=y.Groups[3].Value).Select(y => y.Value).ToList();
				if(_regexSet.IsMatch(source) && !source.Contains("_textLimits.IsTooLong()")) {
					listProblems.Add("Save does not ask _textLimits.IsTooLong()");
				}
				return listProblems.Select(y => Path.GetFileName(x.Key)+": "+y);
			}));
			Assert.AreEqual("",problems);
		}
	}
}
