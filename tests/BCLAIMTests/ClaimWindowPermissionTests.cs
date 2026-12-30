// Every way into Edit Claim asks for the permission to view claims: reads the program's source files; no database, no window.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using ForkMigrationTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace BCLAIMTests {
	[TestClass]
	public class ClaimWindowPermissionTests {
		private const string NewClaim="the claim was just made, and making it asks for the permission";
		///<summary>The methods that open Edit Claim without asking, by file and method, each with its reason.</summary>
		private static readonly Dictionary<string,string> _dictionaryReasons=new Dictionary<string,string> {
			{ "BesideProgramWindows.cs ShowClaimEdit","shows the window; its callers ask, and are looked at here" },
			{ "ClaimEditL.cs TryMake","makes the window; its callers ask, and are looked at here" },
			{ "ClaimL.cs ShowNewClaim",NewClaim },
			{ "ControlTreat.cs ToolBarMainPreAuthRouted",NewClaim+" (ToolBarMainPreAuth_Click)" },
			{ "FormClaimEdit.BesideProgram.cs butLockEditNow_Click","Edit Claim itself, on the claim it shows" },
		};

		[TestMethod]
		public void EveryWayIntoEditClaim_AsksForThePermissionToViewClaims() {
			List<string> listMissing=new List<string>();
			HashSet<string> hashSetUsed=new HashSet<string>();
			int countWays=0;
			string folder=Path.GetDirectoryName(Path.GetDirectoryName(TestDb.FindRepoFile(Path.Combine("OpenPmsDental","Forms","FormClaimEdit.cs"))))!;
			foreach(string file in Directory.EnumerateFiles(folder,"*.cs",SearchOption.AllDirectories)) {
				string[] arrayLines=File.ReadAllText(file).Replace("\r\n","\n").Split('\n');
				for(int i=0;i<arrayLines.Length;i++) {
					string code=GetCode(arrayLines[i]);
					if(!Regex.IsMatch(code,@"\bnew FormClaimEdit\b|\bShowClaimEdit\(|\bClaimEditL\.TryMake\(") || code.Contains("static void ShowClaimEdit(")) {
						continue;
					}
					countWays++;
					int start=i;
					while(start>0 && !Regex.IsMatch(arrayLines[start],@"^\t\t(private|public|internal|protected)\b.*\(")) {
						start--;
					}
					if(arrayLines.Skip(start).Take(i-start).Any(x => GetCode(x).Contains("Security.IsAuthorized(EnumPermType.ClaimView"))) {
						continue;
					}
					string way=Path.GetFileName(file)+" "+Regex.Match(arrayLines[start],@"(\w+)\(").Groups[1].Value;
					hashSetUsed.Add(way);
					if(!_dictionaryReasons.ContainsKey(way)) {
						listMissing.Add(way+" (line "+(i+1)+")");
					}
				}
			}
			Assert.IsTrue(countWays>=30,"Only "+countWays+" ways into Edit Claim were found: the test no longer looks where they are.");
			Assert.AreEqual("",string.Join("\n",listMissing),"Edit Claim opens without Security.IsAuthorized(EnumPermType.ClaimView). Ask before the claim is read.");
			Assert.AreEqual("",string.Join("\n",_dictionaryReasons.Keys.Except(hashSetUsed)),"An exception that nothing needs any more: remove it.");
		}

		///<summary>The line without its comment.</summary>
		private static string GetCode(string line) {
			int index=line.IndexOf("//",StringComparison.Ordinal);
			return index<0 ? line : line.Substring(0,index);
		}
	}
}
