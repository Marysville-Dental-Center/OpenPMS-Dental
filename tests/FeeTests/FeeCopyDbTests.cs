// BUGS-INSURANCE-2 (docs/specs/api-insurance-setup.md, bug 43): copying a fee schedule writes the copied fees before it deletes any, so a copy that stops half way leaves the
// target with a fee for every code it had. A fee that is there already keeps its number and gets no log entry. Against this run's scratch database (TestDb). Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace FeeTests {
	[TestClass]
	public class FeeCopyDbTests {
		private static readonly DateTime _date2027=new DateTime(2027,1,1);
		private static string? _skipReason;
		private FeeSched _feeSchedFrom=null!;
		private FeeSched _feeSchedTo=null!;
		private readonly List<long> _listCodeNums=new List<long>();

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=TestDb.EnsureDatabase();
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
			TestDb.EnsureDatabase();
			_feeSchedFrom=FeeDbTests.NewFeeSched();
			_feeSchedTo=FeeDbTests.NewFeeSched();
			for(int i=0;i<4;i++) {
				_listCodeNums.Add(FeeDbTests.NewCode().CodeNum);
			}
			//Three codes in both, a fourth in the target alone.
			for(int i=0;i<3;i++) {
				FeeDbTests.InsertFee(_feeSchedFrom.FeeSchedNum,_listCodeNums[i],10*(i+1),DateTime.MinValue);
			}
			for(int i=0;i<4;i++) {
				FeeDbTests.InsertFee(_feeSchedTo.FeeSchedNum,_listCodeNums[i],i==2 ? 30 : 100+i,DateTime.MinValue);
			}
		}

		private List<Fee> GetTarget(long clinicNum=0) {
			return Fees.GetListExactAllDates(_feeSchedTo.FeeSchedNum,clinicNum,0);
		}

		private string GetAmounts(long clinicNum=0) {
			List<Fee> listFees=GetTarget(clinicNum);
			return string.Join(",",_listCodeNums.Select(x => string.Join("+",listFees.Where(y => y.CodeNum==x).Select(y => y.Amount.ToString("0")))));
		}

		private List<string> GetLogs() {
			return DataCore.GetTable("SELECT LogText FROM securitylog WHERE LogText LIKE '%copied to Fee Schedule \""+POut.String(_feeSchedTo.Description)+"\"%' ORDER BY SecurityLogNum")
				.Select().Select(x => x["LogText"].ToString()!).ToList();
		}

		///<summary>Copies until the first fee was written, then the user cancels, as the progress window does.</summary>
		private void CopyAndCancel(DateTime dateEffective,List<long>? listClinicNums=null) {
			using CancellationTokenSource cancellationTokenSource=new CancellationTokenSource();
			void Cancel(ODEventArgs e) {
				if(e.Tag is ProgressBarHelper) {
					cancellationTokenSource.Cancel();
				}
			}
			ODEvent.Fired+=Cancel;
			try {
				using(ODCancellation.Use(cancellationTokenSource.Token)) {
					Assert.Throws<OperationCanceledException>(() => FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,listClinicNums,0,dateEffective));
				}
			}
			finally {
				ODEvent.Fired-=Cancel;
			}
		}

		[TestMethod]
		public void Copy_StoppedAfterTheFirstFee_LeavesEveryFeeThereWas() {
			CopyAndCancel(default(DateTime));
			Assert.AreEqual("10,101,30,103",GetAmounts(),"The first is the copied one, the others are as they were.");
			Assert.AreEqual(1,GetLogs().Count,"The fee written has its entry.");
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0);//the user copies again
			Assert.AreEqual("10,20,30,",GetAmounts());
		}

		[TestMethod]
		public void Copy_WithADate_StoppedAfterTheFirstFee_LeavesTheFutureFees() {
			FeeDbTests.InsertFee(_feeSchedTo.FeeSchedNum,_listCodeNums[1],201,new DateTime(2028,1,1));
			CopyAndCancel(_date2027);
			Assert.AreEqual("100+10,101+201,30,103",GetAmounts());
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0,_date2027);
			Assert.AreEqual("100+10,101+20,30+30,103",GetAmounts(),"The fee of 2028 went; those before 2027 stay.");
		}

		[TestMethod]
		public void Copy_AFeeThatIsThereAlready_KeepsItsNumber_AndHasNoEntry() {
			List<Fee> listFeesBefore=GetTarget();
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0);
			Assert.AreEqual("10,20,30,",GetAmounts());
			List<Fee> listFees=GetTarget();
			for(int i=0;i<3;i++) {
				Assert.AreEqual(listFeesBefore.Single(x => x.CodeNum==_listCodeNums[i]).FeeNum,listFees.Single(x => x.CodeNum==_listCodeNums[i]).FeeNum,"Changed in its place.");
			}
			List<string> listLogs=GetLogs();
			Assert.AreEqual(2,listLogs.Count,"Not for the third fee, which was 30 already.");
			StringAssert.EndsWith(listLogs[0],"Fee \"10\", Replacing Previous Fee \"100\"");
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0);
			Assert.AreEqual(2,GetLogs().Count,"The same copy again changes nothing.");
		}

		///<summary>A dated fee that has begun hid the one without a date: the copy wanted to add that one again, "already exists" stopped it, and the codes after it had their old fees.</summary>
		[TestMethod]
		public void Copy_WithoutADate_OverAFeeWithADateThatHasBegun_ReplacesBoth() {
			FeeDbTests.InsertFee(_feeSchedTo.FeeSchedNum,_listCodeNums[1],201,new DateTime(2020,1,1));
			FeeDbTests.InsertFee(_feeSchedTo.FeeSchedNum,_listCodeNums[2],30,new DateTime(2021,1,1));
			List<Fee> listFeesBefore=GetTarget();
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0);
			Assert.AreEqual("10,20,30,",GetAmounts());
			List<Fee> listFees=GetTarget();
			Assert.IsTrue(listFees.All(x => x.DateEffective.Year<1880),"Each is always in effect.");
			for(int i=0;i<3;i++) {
				Assert.AreEqual(listFeesBefore.Single(x => x.CodeNum==_listCodeNums[i] && x.DateEffective.Year<1880).FeeNum,listFees.Single(x => x.CodeNum==_listCodeNums[i]).FeeNum,"Changed in its place.");
			}
		}

		[TestMethod]
		public void Copy_AFeeThatIsThereTwice_LeavesTheCopiedOne() {
			OpenPmsDentalBusiness.Crud.FeeCrud.Insert(new Fee { FeeSched=_feeSchedTo.FeeSchedNum,CodeNum=_listCodeNums[0],Amount=110 });//as an old database can have it
			FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,null,0);
			Assert.AreEqual("10,20,30,",GetAmounts());
		}

		[TestMethod]
		public void Copy_ToAGroup_EveryClinicsChangeIsLogged_AndAStopLeavesEveryFee() {
			bool isShowGroupsOld=PrefC.GetBool(PrefName.ShowFeeSchedGroups);
			try {
				Prefs.UpdateBool(PrefName.ShowFeeSchedGroups,true);
				List<long> listClinicNums=new List<long> { FeeDbTests.NewClinic().ClinicNum,FeeDbTests.NewClinic().ClinicNum };
				for(int i=0;i<listClinicNums.Count;i++) {
					for(int j=0;j<4;j++) {
						Fees.Insert(new Fee { FeeSched=_feeSchedTo.FeeSchedNum,CodeNum=_listCodeNums[j],ClinicNum=listClinicNums[i],Amount=100+j },doCheckFeeSchedGroups:false);
					}
				}
				FeeSchedGroups.Insert(new FeeSchedGroup { Description="Synthetic group",FeeSchedNum=_feeSchedTo.FeeSchedNum,ClinicNums=string.Join(",",listClinicNums) });
				CopyAndCancel(default(DateTime),listClinicNums.ToList());
				Assert.AreEqual("10,101,102,103 10,101,102,103",GetAmounts(listClinicNums[0])+" "+GetAmounts(listClinicNums[1]));
				FeeScheds.CopyFeeSchedule(_feeSchedFrom,0,0,_feeSchedTo,listClinicNums.ToList(),0);
				Assert.AreEqual("10,20,30, 10,20,30,",GetAmounts(listClinicNums[0])+" "+GetAmounts(listClinicNums[1]));
				Assert.AreEqual(5,GetLogs().Count,"One before the stop, then two of each clinic: what each had before is what its entries name.");
			}
			finally {
				Prefs.UpdateBool(PrefName.ShowFeeSchedGroups,isShowGroupsOld);
			}
		}
	}
}
