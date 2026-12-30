// API-READS, L1 (docs/port-notes/READS-L1.md, "Who reads a left-out column today"): the preferences that getReferenceData leaves out on purpose have no value while the lists in memory come from the
// API, and reading one stops with its name. So every place in the program that reads one is named here, and the note says where its value then comes from. No server, no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LeftOutPreferenceTests {
		private static readonly string[] _arrayFolders=new[] { "CodeBase","OpenPmsDental","OpenPmsDentalBusiness","OpenPmsDentalGraph","WpfControlsOD" };
		///<summary>Each preference with the files that read it from memory. A new one is not added here: it asks with Prefs.GetIfKnown, which says that a value was not told, or with PreferenceReads.Get, which asks
		///the API for one that is no credential. Those that are here look first (Prefs.IsValueKnown), are only for the database's way, or are said in the note to end with it. The list only gets shorter.</summary>
		private static readonly Dictionary<string,string[]> _dictReaders=new Dictionary<string,string[]>(StringComparer.Ordinal) {
			["ArchiveKey"]=new[] { "OpenPmsDental/Forms/FormBackup.cs" },
			["ArchivePassHash"]=new[] { "OpenPmsDental/Forms/FormBackup.cs","OpenPmsDentalBusiness/Db Multi Table/MiscData.cs" },
			["NewCropPassword"]=new[] { "OpenPmsDentalBusiness/WebBridges/Erx/NewCrop/NewCropConfig.cs" },
			["PracticeBankNumber"]=new[] { "OpenPmsDental/Forms/FormDepositEdit.cs","OpenPmsDental/Forms/FormDeposits.cs","OpenPmsDentalBusiness/Data Interface/Clinics.cs","OpenPmsDentalBusiness/Misc/TypedNotes.cs" },
			["ReadOnlyServerMySqlPassHash"]=new[] { "OpenPmsDental/User Controls/Preferences/UserControlServerConnections.cs","OpenPmsDentalBusiness/Cache/PrefC.cs",
				"OpenPmsDentalBusiness/TableTypes/BugSubmission.cs" },
			["RegistrationKey"]=new[] { "OpenPmsDental/Misc/ClassConvertDatabase.cs","OpenPmsDentalBusiness/TableTypes/BugSubmission.cs","OpenPmsDentalBusiness/WebServices/PayloadHelper.cs" },
			["ReportingServerMySqlPassHash"]=new[] { "OpenPmsDentalBusiness/Cache/PrefC.cs","OpenPmsDentalBusiness/Reports/ReportServerAudit.cs",
				"OpenPmsDentalBusiness/TableTypes/BugSubmission.cs" },
			["TerminalClosePassword"]=new[] { "OpenPmsDental/Forms/FormTerminal.cs","OpenPmsDental/Forms/FormTerminalManager.cs" },
			["UpdateStreamLinePassword"]=new[] { "OpenPmsDental/User Controls/Preferences/UserControlEnterpriseGeneral.cs" },
			["VoiceMailSMB2Password"]=new[] { "OpenPmsDentalBusiness/Cache/PrefC.cs" },
		};

		///<summary>What the list is without, but for what only the jobs write: those come as a list of their own (PrefsOfJobs).</summary>
		private static List<string> GetLeftOut() {
			return ApiReferenceLists.Get("Prefs").RowsLeftOut.Except(ApiReferenceLists.Get(ListsInMemory.PREFS_OF_JOBS).OnlyRows).ToList();
		}

		///<summary>The preferences that a line reads from memory: not one that is only written (Update...), asked of the database itself (...NoCache), only named (nameof),
		///or in a comment, and not one that is asked for with the answer that it was not told (GetIfKnown), or of the API (PreferenceReads).</summary>
		public static List<string> GetRead(string line,IEnumerable<string> enumerablePrefNames) {
			if(line.TrimStart().StartsWith("//",StringComparison.Ordinal)) {
				return new List<string>();
			}
			return Regex.Matches(line,@"(?<!(?:NoCache|Update\w*|Upsert|nameof|GetIfKnown|ClearNotKnown|PreferenceReads\.(?:Get|Save))\()\bPrefName\.("+string.Join("|",enumerablePrefNames)+@")\b").Select(x => x.Groups[1].Value).Distinct().ToList();
		}

		[TestMethod]
		public void EveryReader_IsNamed_AndNoOther() {
			string root=ApiAreaTests.FindRepoRoot();
			List<string> listLeftOut=GetLeftOut();
			CollectionAssert.Contains(listLeftOut,"PracticeBankNumber");
			SortedSet<string> sortedSetFound=new SortedSet<string>(StringComparer.Ordinal);
			foreach(string path in _arrayFolders.SelectMany(x => Directory.GetFiles(Path.Combine(root,x),"*.cs",SearchOption.AllDirectories))) {
				string name=Path.GetRelativePath(root,path).Replace('\\','/');
				if(name.Contains("/obj/",StringComparison.Ordinal) || name.EndsWith(".g.cs",StringComparison.Ordinal)) {
					continue;
				}
				string text=File.ReadAllText(path);
				if(!listLeftOut.Any(x => text.Contains("PrefName."+x,StringComparison.Ordinal))) {
					continue;
				}
				sortedSetFound.UnionWith(text.Split('\n').SelectMany(x => GetRead(x,listLeftOut)).Select(x => x+" in "+name));
			}
			List<string> listNamed=_dictReaders.SelectMany(x => x.Value.Select(y => x.Key+" in "+y)).ToList();
			Assert.AreEqual("",string.Join("\r\n",sortedSetFound.Except(listNamed)),"The API leaves these preferences out of the list in memory, so this code stops there: ask with Prefs.GetIfKnown and "
				+"do without the value, or with PreferenceReads.Get.");
			Assert.AreEqual("",string.Join("\r\n",listNamed.Except(sortedSetFound)),"Nothing reads these any more: take them out.");
		}

		[TestMethod]
		public void TheNote_SaysWhereEachComesFrom() {
			string text=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","port-notes","READS-L1.md"));
			string section=text.Split("\n## ").Single(x => x.StartsWith("Who reads a left-out column today",StringComparison.Ordinal));
			List<string> listMissing=_dictReaders.Keys.Where(x => !section.Contains("`"+x+"`",StringComparison.Ordinal) && !(x.StartsWith("CentralManager",StringComparison.Ordinal)
				&& section.Contains("`CentralManager*`",StringComparison.Ordinal))).ToList();
			Assert.AreEqual("",string.Join(", ",listMissing));
		}

		[TestMethod]
		public void ALine_IsAReader_OnlyWhenItReadsFromMemory() {
			string[] arrayNames=new[] { "TerminalClosePassword" };
			Assert.AreEqual(1,GetRead("\t\t\tif(PrefC.GetString(PrefName.TerminalClosePassword)==\"\") {",arrayNames).Count);
			Assert.AreEqual(1,GetRead("\t\t\t\tPrefName.TerminalClosePassword,",arrayNames).Count);
			Assert.AreEqual(1,GetRead("Prefs.UpdateString(PrefName.TerminalClosePassword,PrefC.GetString(PrefName.TerminalClosePassword));",arrayNames).Count);
			Assert.AreEqual(0,GetRead("\t\t\tPrefs.UpdateString(PrefName.TerminalClosePassword,text);",arrayNames).Count);
			Assert.AreEqual(0,GetRead("\t\t\tPrefC.GetStringNoCache(PrefName.TerminalClosePassword);",arrayNames).Count);
			Assert.AreEqual(0,GetRead("\t\t\tif(name==nameof(PrefName.TerminalClosePassword)) {",arrayNames).Count);
			Assert.AreEqual(0,GetRead("\t\t\tstring password=Prefs.GetIfKnown(PrefName.TerminalClosePassword);",arrayNames).Count);
			Assert.AreEqual(1,GetRead("\t\t\tstring password=Other.Get(PrefName.TerminalClosePassword);",arrayNames).Count);
			Assert.AreEqual(0,GetRead("\t\t\t//PrefC.GetString(PrefName.TerminalClosePassword)",arrayNames).Count);
			Assert.AreEqual(0,GetRead("PrefC.GetString(PrefName.TerminalClosePasswordOld)",arrayNames).Count);
		}
	}
}
