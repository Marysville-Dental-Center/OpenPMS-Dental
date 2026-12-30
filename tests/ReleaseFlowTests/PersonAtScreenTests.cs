// After an update that another person's administrator password allowed, the copier starts nothing: the program would be open under the administrator's Windows account (docs/port-notes/UPDATE-SVC.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Security.Principal;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using ProjectFileTests;
using UpdateFileCopier;

namespace ReleaseFlowTests {
	[TestClass]
	public class PersonAtScreenTests {
		[TestMethod]
		public void OnlyTheSameWholeAccount_IsThePersonAtTheScreen() {
			Assert.IsTrue(PersonAtScreen.IsSame(@"SAMPLE\ann",@"Sample\Ann"));
			Assert.IsFalse(PersonAtScreen.IsSame(@"SAMPLE\ann",@"SAMPLE\ben"),"An administrator typed their password at Windows' question.");
			Assert.IsFalse(PersonAtScreen.IsSame(@"SAMPLE\ann",@"PC-1\ann"),"The computer's own account of the same name.");
			foreach(string account in new[] { "",null,"ann",@"\ann",@"SAMPLE\" }) {
				Assert.IsFalse(PersonAtScreen.IsSame(account,account),"Not known for certain: "+account);
				Assert.IsFalse(PersonAtScreen.IsSame(account,@"SAMPLE\ann"));
				Assert.IsFalse(PersonAtScreen.IsSame(@"SAMPLE\ann",account));
			}
		}

		///<summary>What Windows says here: the account of the session, whole or none at all (a session that nobody signed in to).</summary>
		[TestMethod]
		public void TheAccountOfTheSession_IsAskedOfWindows() {
			string account=PersonAtScreen.GetAccountOfSession();
			if(account=="") {
				Assert.IsFalse(PersonAtScreen.IsThisProcess());
				return;
			}
			Assert.AreEqual(2,account.Split('\\').Length,account);
			using(WindowsIdentity windowsIdentity=WindowsIdentity.GetCurrent()) {
				Assert.AreEqual(string.Equals(account,windowsIdentity.Name,StringComparison.OrdinalIgnoreCase),PersonAtScreen.IsThisProcess());
			}
		}

		///<summary>The copier can't be run as another person in a test: its only start of the program stands behind the question.</summary>
		[TestMethod]
		public void TheCopier_AsksBeforeItsOnlyStartOfTheProgram() {
			string copier=FileCopierStartTests.StripComments(TestPaths.ReadSource("UpdateFileCopier","FormMain.cs"));
			int indexQuestion=copier.IndexOf("else if(_doLaunchOpenDental && !PersonAtScreen.IsThisProcess()) {",StringComparison.Ordinal);
			int indexStart=copier.IndexOf("proc.Start()",StringComparison.Ordinal);
			Assert.IsTrue(indexQuestion>0 && indexQuestion<indexStart,"The question comes first.");
			Assert.AreEqual(indexStart,copier.LastIndexOf("proc.Start()",StringComparison.Ordinal),"One start only.");
			string branch=copier.Substring(indexQuestion,copier.IndexOf("else {",indexQuestion,StringComparison.Ordinal)-indexQuestion);
			Assert.IsFalse(branch.Contains("Start()"),branch);
			StringAssert.Contains(branch,"start Open PMS - Dental from the desktop");
		}
	}
}
