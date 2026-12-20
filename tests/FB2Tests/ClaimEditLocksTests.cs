// FB-2d-1 part C (docs/specs/fb2d-windows-beside-the-program.md, section 3.2): Edit Claim's lock on the scratch database (Fb2Db), with two
// simulated computers: taking, refusing with the holder, the same user at the same computer again, giving back (only by the holder), the
// minute's mark, a lock not marked for the setting's minutes counting as free, the release by hand. The setting's parsing, without a database.
// Synthetic claim numbers only; nothing else is read or written.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using DataConnectionBase;

namespace FB2Tests {
	[TestClass]
	public class ClaimEditLocksTests {
		private const string FRONT="FRONT-1";
		private const string BACK="BACK-2";
		private static long _claimNumNext=900000+new Random().Next(0,50000)*10;

		private static long NewClaimNum() {
			return ++_claimNumNext;
		}

		#region Database
		[TestMethod]
		public void TryTake_FirstTakes_SecondGetsTheHolder() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5),"The first person takes the claim.");
			RecordLock? recordLock=RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,12,BACK,5);
			Assert.IsNotNull(recordLock,"The second gets it read-only.");
			Assert.AreEqual(11,recordLock!.UserNum);
			Assert.AreEqual(FRONT,recordLock.ComputerName);
			Assert.IsTrue(recordLock.DateTimeTaken.Year>2000,"Since when, the server's time.");
			Assert.AreEqual(11,RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,5)!.UserNum);
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT);
		}

		[TestMethod]
		public void TryTake_SameUserAtAnotherComputer_IsRefused() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5));
			Assert.IsNotNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,BACK,5),"One user at two computers is two people.");
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT);
		}

		[TestMethod]
		public void TryTake_SameUserSameComputer_KeepsIt() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5));
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5),"After the program stopped here, the same user opens it again.");
			Assert.AreEqual("1",Fb2Db.Scalar("SELECT COUNT(*) FROM forkrecordlock WHERE RecordType='Claim' AND RecordNum="+claimNum));
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT);
		}

		[TestMethod]
		public void Release_OnlyByTheHolder_ThenFree() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5));
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,12,BACK);
			Assert.IsNotNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,5),"Someone else's close never gives it back.");
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT);
			Assert.IsNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,5));
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,12,BACK,5),"Edit now takes it.");
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,12,BACK);
		}

		[TestMethod]
		public void KeepAlive_TrueForTheHolder_FalseAfterARelease() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5));
			Assert.IsTrue(RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT),"Marked within the same second still counts.");
			Assert.IsFalse(RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,claimNum,12,BACK));
			RecordLock? recordLock=RecordLocks.ReleaseAny(RecordLocks.TYPE_CLAIM,claimNum);
			Assert.AreEqual(11,recordLock!.UserNum,"Release by hand names whose lock it freed, for the security log.");
			Assert.IsFalse(RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT),"The holder's window learns it at its next minute.");
			Assert.IsNull(RecordLocks.ReleaseAny(RecordLocks.TYPE_CLAIM,claimNum));
		}

		[TestMethod]
		public void StaleLock_CountsAsFree_AfterTheSettingsMinutes() {
			Fb2Db.Begin();
			long claimNum=NewClaimNum();
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT,5));
			//The computer stopped 6 minutes ago: its last mark is older than the setting's 5 minutes.
			DataCore.NonQ("UPDATE forkrecordlock SET DateTimeSeen=NOW()-INTERVAL 6 MINUTE WHERE RecordType='Claim' AND RecordNum="+claimNum);
			Assert.IsNotNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,10),"Under a 10 minute setting it is still held.");
			Assert.IsNull(RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,5),"Under 5 minutes it is free.");
			Assert.IsNull(RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,claimNum,12,BACK,5),"The next person takes it.");
			Assert.AreEqual(12,RecordLocks.GetHolder(RecordLocks.TYPE_CLAIM,claimNum,5)!.UserNum);
			Assert.IsFalse(RecordLocks.KeepAlive(RecordLocks.TYPE_CLAIM,claimNum,11,FRONT),"The stopped computer, back, has lost it.");
			RecordLocks.Release(RecordLocks.TYPE_CLAIM,claimNum,12,BACK);
		}

		[TestMethod]
		public void Setting_SavedAndRead_DefaultFive() {
			Fb2Db.Begin();
			Fb2Db.LogInWith(EnumPermType.Setup);
			DataCore.NonQ("DELETE FROM forksetting WHERE SettingKey='"+ClaimEditLocks.KEY_FREE_MINUTES+"'");
			ForkSettings.ClearCache();
			Assert.AreEqual(5,ClaimEditLocks.GetFreeMinutes(),"A database without the row reads the default.");
			Assert.IsFalse(ClaimEditLocks.SaveFreeMinutes(5),"Saving the default over a missing row writes nothing.");
			Assert.IsTrue(ClaimEditLocks.SaveFreeMinutes(12));
			ForkSettings.ClearCache();
			Assert.AreEqual(12,ClaimEditLocks.GetFreeMinutes());
			Assert.IsTrue(ClaimEditLocks.SaveFreeMinutes(5));
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ClaimEditLocks.SaveFreeMinutes(0));
			Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => ClaimEditLocks.SaveFreeMinutes(61));
		}
		#endregion Database

		#region No database
		[TestMethod]
		public void ParseMinutes_OutOfRangeOrNotANumber_Default() {
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes(null));
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes(""));
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes("abc"));
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes("0"));
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes("61"));
			Assert.AreEqual(5,ClaimEditLocks.ParseMinutes("2.5"));
			Assert.AreEqual(1,ClaimEditLocks.ParseMinutes("1"));
			Assert.AreEqual(60,ClaimEditLocks.ParseMinutes(" 60 "));
		}

		[TestMethod]
		public void BandTexts_NameWhoAndWhere() {
			string held=ClaimEditLocks.GetTextHeld("Dana Devlin","FRONT-2",new DateTime(2026,12,3,10,42,0));
			StringAssert.StartsWith(held,"Being edited by Dana Devlin on FRONT-2 since ");
			StringAssert.EndsWith(held,". You can look; editing waits until it is closed.");
			Assert.AreEqual("Dana Devlin closed the claim.",ClaimEditLocks.GetTextFreed("Dana Devlin"));
			StringAssert.Contains(ClaimEditLocks.GetLogTextReleased(42,"Dana Devlin","FRONT-2"),"claim #42, held by Dana Devlin on FRONT-2");
		}

		[TestMethod]
		public void TryTake_BadRecord_Refused() {
			Assert.ThrowsExactly<ArgumentException>(() => RecordLocks.TryTake("",1,1,FRONT,5));
			Assert.ThrowsExactly<ArgumentException>(() => RecordLocks.TryTake(RecordLocks.TYPE_CLAIM,0,1,FRONT,5));
			Assert.ThrowsExactly<ArgumentException>(() => RecordLocks.TryTake(new string('x',33),1,1,FRONT,5));
		}
		#endregion No database
	}
}
