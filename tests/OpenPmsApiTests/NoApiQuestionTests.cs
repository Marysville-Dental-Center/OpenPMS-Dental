// NO-API-QUESTION (docs/specs/no-api-question.md; owner, 2026-12-31: "anything that had the API check should be gone now b/c everything is going via the API now"): the program does not get past its start without the address
// of the OpenPMS API, so nothing after it asks whether there is one. Over the source: the places that still compare the address with null are those of the design's section 5 and of the plan's (docs/specs/one-path-plan.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class NoApiQuestionTests {
		///<summary>The file, and why it still asks.</summary>
		private static readonly Dictionary<string,string> _dictStays=new Dictionary<string,string> {
			{ "OpenPmsDentalBusiness/Api/ApiConnection.cs","where the address is read" },
			{ "OpenPmsDentalBusiness/Api/ApiClaims.cs","Legacy Open Dental claims, and the areas' switches (the plan)" },
			{ "OpenPmsDentalBusiness/Api/ApiRecalls.cs","the areas' switches (the plan)" },
			{ "OpenPmsDentalBusiness/Api/ApiRouting.cs","the areas' switches (the plan)" },
			{ "OpenPmsDentalBusiness/Api/ListsInMemory.cs","the programs with a database and no API (the plan)" },
			{ "OpenPmsDentalBusiness/Api/Hl7InterfaceGuard.cs","asked before a release is published, also by a program that has a database" },
			{ "OpenPmsDentalBusiness/Api/StartCheck.cs","the start's question (/check-start): no address is one of its answers" },
			{ "OpenPmsDentalBusiness/Data Interface/Computers.cs","the programs with a database and no API (the plan)" },
			{ "OpenPmsDentalBusiness/Eclaims/LegacySendRecovery.cs","Legacy Open Dental claims" },
			{ "OpenPmsDentalBusiness/Logic/ClaimsLegacySetting.cs","Legacy Open Dental claims" },
			{ "OpenPmsDental/Main Modules/FormOpenDentalEvents.cs","the heartbeat, with the reading's switch (the plan)" },
		};

		[TestMethod]
		public void NothingAsksWhetherThereIsAnApi_ButWhatTheDesignNames() {
			string root=FindRoot();
			Regex regex=new Regex(@"ApiConnection\.GetAddress\(\)\s*(==|!=|\?)|[hH]asApiAddress");
			List<string> listFound=new List<string>();
			foreach(string project in new[] { "OpenPmsDental","OpenPmsDentalBusiness","WpfControlsOD" }) {
				foreach(string path in Directory.EnumerateFiles(Path.Combine(root,project),"*.cs",SearchOption.AllDirectories)) {
					string pathRelative=Path.GetRelativePath(root,path).Replace('\\','/');
					if(pathRelative.Contains("/obj/") || pathRelative.Contains("/bin/") || _dictStays.ContainsKey(pathRelative)) {
						continue;
					}
					if(regex.IsMatch(File.ReadAllText(path))) {
						listFound.Add(pathRelative);
					}
				}
			}
			Assert.AreEqual("",string.Join(", ",listFound),"The part is always there; what can happen is that the server does not answer.");
			foreach(string pathRelative in _dictStays.Keys) {
				Assert.IsTrue(File.ReadAllText(Path.Combine(root,pathRelative)).Contains("GetAddress()"),pathRelative+" asks no more: take it off the list.");
			}
		}

		private static string FindRoot() {
			for(DirectoryInfo? directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				if(Directory.Exists(Path.Combine(directoryInfo.FullName,"tools","api-client"))) {
					return directoryInfo.FullName;
				}
			}
			throw new AssertInconclusiveException("The repository is not above the test's folder.");
		}
	}
}
