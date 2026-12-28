// SIGNIN-1 (docs/specs/windows-accounts-window.md): what the list of Windows accounts says of each user, without a window, a database or a directory. Made-up users only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace SignatureTests {
	[TestClass]
	public class WindowsAccountListTests {
		private const string GUID="5f0c2a7e-1111-4c3b-9d2e-000000000001";
		private static readonly DateTime _dateTimeUsed=new DateTime(2026,12,24,8,1,0);

		private static Userod User(long userNum,string userName,string domainUser="",bool isHidden=false) {
			return new Userod { UserNum=userNum,UserName=userName,DomainUser=domainUser,IsHidden=isHidden };
		}

		private static DirectoryAccount Account(string accountName,string displayName="",DirectoryAccountState directoryAccountState=DirectoryAccountState.Active) {
			return new DirectoryAccount(accountName,displayName,directoryAccountState);
		}

		private static List<WindowsAccountRow> Build(List<Userod> listUserods,List<DirectoryAccount>? listDirectoryAccounts,Dictionary<long,string>? dictNames=null) {
			WindowsAccountFacts windowsAccountFacts=new WindowsAccountFacts { ListAccounts=listDirectoryAccounts,Problem=listDirectoryAccounts==null ? "The server is not operational." : "" };
			windowsAccountFacts.DictLastUsed[1]=_dateTimeUsed;
			return WindowsAccountList.Build(listUserods,windowsAccountFacts,GUID,x => dictNames?.GetValueOrDefault(x.UserNum)??"",x => x.UserNum==1);
		}

		[TestMethod]
		public void ALinkedUser_ShowsTheAccount_ItsState_AndWhenItWasUsed() {
			List<WindowsAccountRow> listRows=Build(new List<Userod> { User(2,"Front2",GUID+"\\PEXAMPLE"),User(1,"Admin",GUID+"\\jsmith"),User(3,"Old",isHidden:true) },
				new List<DirectoryAccount> { Account("jsmith"),Account("pexample") });
			Assert.AreEqual("Admin,Front2",string.Join(",",listRows.Select(x => x.Userod.UserName)),"By name; a hidden user without a link is left out.");
			Assert.AreEqual("jsmith",listRows[0].AccountName);
			Assert.AreEqual("Active",listRows[0].GetStateText());
			Assert.AreEqual(_dateTimeUsed.ToShortDateString()+" "+_dateTimeUsed.ToShortTimeString(),listRows[0].GetLastUsedText());
			Assert.AreEqual("Active",listRows[1].GetStateText(),"Windows does not look at small and capital letters.");
			Assert.AreEqual("Never yet",listRows[1].GetLastUsedText());
			Assert.IsTrue(listRows.All(x => x.GetLookText()=="" && !x.IsMarked));
		}

		///<summary>The OpenPMS API knows the sign-ins from a day on, so nobody can say "never".</summary>
		[TestMethod]
		public void WhoeverHasSeenSignInsOnlySinceADay_SaysSo() {
			WindowsAccountFacts windowsAccountFacts=new WindowsAccountFacts { ListAccounts=new List<DirectoryAccount> { Account("jsmith"),Account("pexample") },DateTimeSeenSince=new DateTime(2026,12,1) };
			windowsAccountFacts.DictLastUsed[1]=_dateTimeUsed;
			List<WindowsAccountRow> listRows=WindowsAccountList.Build(new List<Userod> { User(1,"A",GUID+"\\jsmith"),User(2,"B",GUID+"\\pexample"),User(3,"C") },windowsAccountFacts,GUID,x => "",x => false);
			CollectionAssert.AreEqual(new[] { _dateTimeUsed.ToShortDateString()+" "+_dateTimeUsed.ToShortTimeString(),"None since "+new DateTime(2026,12,1).ToShortDateString(),"" },
				listRows.ConvertAll(x => x.GetLastUsedText()));
		}

		[TestMethod]
		public void WhatSomebodyHasToLookAt_IsMarked() {
			List<WindowsAccountRow> listRows=Build(new List<Userod> { User(1,"A",GUID+"\\off"),User(2,"B",GUID+"\\locked"),User(3,"C",GUID+"\\gone"),User(4,"D",GUID+"\\two"),User(5,"E",GUID+"\\Two"),
				User(6,"F",GUID+"\\hidden",isHidden:true),User(7,"G","another-domain\\jsmith"),User(8,"H",GUID+"\\") },
				new List<DirectoryAccount> { Account("off","",DirectoryAccountState.Off),Account("locked","",DirectoryAccountState.LockedOut),Account("two"),Account("hidden"),Account("jsmith") });
			CollectionAssert.AreEqual(new[] { "Switched off in Windows","Locked in Windows","The domain has no such account","Also linked to E","Also linked to D","This user is hidden, but still linked",
				"Linked to an account of another domain","" },listRows.ConvertAll(x => x.GetLookText()));
			CollectionAssert.AreEqual(new[] { true,true,true,true,true,true,true,false },listRows.ConvertAll(x => x.IsMarked));
			Assert.AreEqual("",listRows[6].GetStateText(),"The account with this name in the practice's domain is somebody else's.");
			Assert.IsFalse(listRows[7].IsLinked,"The domain's identifier without a name.");
			Assert.AreEqual("No account",listRows[7].GetAccountText());
		}

		[TestMethod]
		public void TheSameName_IsProposed_WhenOneAccountAndOneUserFitEachOther() {
			Dictionary<long,string> dictNames=new Dictionary<long,string> { [2]="Pat Example",[3]="Alex Rivera",[4]="Jordan Sample",[5]="Jordan Sample",[7]="Casey Doe" };
			List<WindowsAccountRow> listRows=Build(new List<Userod> { User(1,"JSmith"),User(2,"Front2"),User(3,"Front3"),User(4,"Front4"),User(5,"Front5"),User(6,"Front6",GUID+"\\taken"),User(7,"Front7"),
				User(8,"Taken"),User(9,"Billing") },
				new List<DirectoryAccount> { Account("jsmith","Jo Smith"),Account("pexample","pat example"),Account("arivera","Alex Rivera"),Account("arivera2","Alex Rivera"),Account("jsample","Jordan Sample"),
					Account("taken"),Account("cdoe","Casey Doe",DirectoryAccountState.Off) },dictNames);
			Dictionary<string,string> dictProposed=listRows.Where(x => x.Proposal!=null).ToDictionary(x => x.Userod.UserName,x => x.Proposal!.AccountName);
			Assert.AreEqual("Front2=pexample;JSmith=jsmith",string.Join(";",dictProposed.OrderBy(x => x.Key,StringComparer.Ordinal).Select(x => x.Key+"="+x.Value)),
				"Not: two accounts for Front3, two users for one account, one that is switched off, one that somebody has, one whose name is nobody's.");
			Assert.AreEqual("Same name in Windows: jsmith (Jo Smith)",listRows.Find(x => x.Userod.UserNum==1)!.GetLookText());
			Assert.IsFalse(listRows.Exists(x => x.IsLinked && x.Userod.UserNum!=6),"Nothing is linked by it.");
		}

		[TestMethod]
		public void AnAccountOfTheUsersOwnName_ComesBeforeADisplayName() {
			List<WindowsAccountRow> listRows=Build(new List<Userod> { User(1,"admin"),User(2,"Front2") },new List<DirectoryAccount> { Account("admin","Pat Example"),Account("pexample","admin") },
				new Dictionary<long,string> { [2]="Pat Example" });
			Assert.AreEqual("admin",listRows[0].Proposal!.AccountName);
			Assert.IsNull(listRows[1].Proposal,"The account that fits by its display name is the other user's.");
		}

		[TestMethod]
		public void WithoutAnAnswerOfTheDomain_NothingIsProposed_AndNothingIsSaidOfAnAccount() {
			List<Userod> listUserods=new List<Userod> { User(1,"Admin",GUID+"\\jsmith"),User(2,"pexample") };
			List<WindowsAccountRow> listRows=Build(listUserods,null);
			Assert.AreEqual("Not known",listRows[0].GetStateText());
			Assert.IsFalse(listRows[0].IsMarked);
			Assert.IsNull(listRows[1].Proposal);
			StringAssert.EndsWith(WindowsAccountList.GetSummary(listRows,new WindowsAccountFacts { Problem="The server is not operational." }),"The domain could not be asked: The server is not operational.");
			listRows=WindowsAccountList.Build(listUserods,null,GUID,x => "",x => true);
			Assert.AreEqual("",listRows[0].GetStateText(),"Still being asked.");
			Assert.AreEqual("1 of 2 users are linked to a Windows account. Asking the domain...",WindowsAccountList.GetSummary(listRows,null));
		}

		[TestMethod]
		public void TheLineAtTheTop_CountsTheAdministratorsWhoHaveShownThatItWorks() {
			List<Userod> listUserods=new List<Userod> { User(1,"A",GUID+"\\a1"),User(2,"B",GUID+"\\a2"),User(3,"C",GUID+"\\a3"),User(4,"D",GUID+"\\a4",isHidden:true),User(5,"E",GUID+"\\a5"),User(6,"F") };
			WindowsAccountFacts windowsAccountFacts=new WindowsAccountFacts { ListAccounts=new List<DirectoryAccount> { Account("a1"),Account("a2"),Account("a3","",DirectoryAccountState.Off),Account("a4"),Account("a5") } };
			foreach(long userNum in new long[] { 1,3,4,5 }) {//a2 was never used, a3 is switched off, D is hidden, E is no administrator
				windowsAccountFacts.DictLastUsed[userNum]=_dateTimeUsed;
			}
			List<WindowsAccountRow> listRows=WindowsAccountList.Build(listUserods,windowsAccountFacts,GUID,x => "",x => x.UserNum<=4);
			Assert.AreEqual("4 of 5 users are linked to a Windows account. Administrators with an active account who have signed in with it: 1. Two are recommended: with one alone, nobody else can let people in.",WindowsAccountList.GetSummary(listRows,windowsAccountFacts));
			windowsAccountFacts.DictLastUsed[2]=_dateTimeUsed;
			listRows=WindowsAccountList.Build(listUserods,windowsAccountFacts,GUID,x => "",x => x.UserNum<=4);
			StringAssert.EndsWith(WindowsAccountList.GetSummary(listRows,windowsAccountFacts),"who have signed in with it: 2.");
		}
	}
}
