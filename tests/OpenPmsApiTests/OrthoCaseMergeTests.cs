// READS-ORTHO, part 2 (docs/port-notes/READS-ORTHO.md, "Two people in one ortho case"): what a save of Edit Ortho Case sends when somebody else changed the case since it was opened. No window and no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Procs;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class OrthoCaseMergeTests {
		private static readonly DateOnly _dateBanding=new DateOnly(2027,2,1);
		private PrefsFilled? _prefsFilled;

		///<summary>A new procedure asks a preference: without this they were green only after a test that had filled the cache.</summary>
		[TestInitialize]
		public void TestInitialize() {
			_prefsFilled=new PrefsFilled();
		}

		[TestCleanup]
		public void TestCleanup() {
			_prefsFilled?.Dispose();
		}

		///<summary>A case of 5000 whose treatment has not started.</summary>
		private static OrthoCaseEditData MakeCase(Action<ApiOrthoCase,ApiOrthoSchedule>? action=null,long procNumBanding=41,long? payPlanNum=null) {
			ApiOrthoCase apiOrthoCase=new ApiOrthoCase { OrthoCaseNum=7,PatNum=5,Fee=5000,FeeInsPrimary=1500,FeeInsSecondary=500,FeePat=3000,BandingDate=_dateBanding,DebondDateExpected=new DateOnly(2029,2,1),
				IsTransfer=false,IsActive=true };
			ApiOrthoSchedule apiOrthoSchedule=new ApiOrthoSchedule { OrthoScheduleNum=8,BandingAmount=1250,DebondAmount=1250,VisitAmount=400,IsActive=true };
			action?.Invoke(apiOrthoCase,apiOrthoSchedule);
			return OrthoCaseReads.Read(ScreenPractice.ToNode(new OrthoCaseEditWindow { PatNum=5,RowETag="\"r1\"",PayPlanNum=payPlanNum,Covers=new Covers { PatNums=new List<long> { 5 } },OrthoCase=apiOrthoCase,
				Schedule=apiOrthoSchedule,Procedures=new List<OrthoCaseEditWindowProceduresItem> { new OrthoCaseEditWindowProceduresItem { OrthoProcLinkNum=9,ProcLinkType="Banding",ProcNum=procNumBanding,CodeNum=3,
					ProcDate=_dateBanding,ProcStatus="TP",Fee=1250 } } }));
		}

		///<summary>What the window has when it was opened and nothing was typed.</summary>
		private static (OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) MakeSave(OrthoCaseEditData orthoCaseEditData) {
			OrthoSchedule orthoSchedule=orthoCaseEditData.OrthoSchedule;
			return (orthoCaseEditData.OrthoCase.Copy(),new OrthoCaseSave { BandingAmount=orthoSchedule.BandingAmount,DebondAmount=orthoSchedule.DebondAmount,VisitAmount=orthoSchedule.VisitAmount,
				AllVisitsAmount=orthoCaseEditData.OrthoCase.Fee-orthoSchedule.BandingAmount-orthoSchedule.DebondAmount,BandingProcNum=orthoCaseEditData.Procedures.Single().Procedure.ProcNum });
		}

		///<param name="actionTypeBefore">What was typed at an earlier save that got no answer.</param>
		private static (OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) Merge(OrthoCaseEditData stored,Action<OrthoCase,OrthoCaseSave>? actionType=null,Action<OrthoCase,OrthoCaseSave>? actionTypeBefore=null) {
			OrthoCaseEditData opened=MakeCase();
			(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave)=MakeSave(opened);
			OrthoCaseTerms shown=OrthoCaseTerms.Of(orthoCase,orthoCaseSave);
			actionType?.Invoke(orthoCase,orthoCaseSave);
			(OrthoCaseTerms typed,OrthoCaseTerms sent)? unanswered=null;
			if(actionTypeBefore!=null) {
				(OrthoCase orthoCaseBefore,OrthoCaseSave orthoCaseSaveBefore)=MakeSave(opened);
				actionTypeBefore(orthoCaseBefore,orthoCaseSaveBefore);
				OrthoCaseTerms terms=OrthoCaseTerms.Of(orthoCaseBefore,orthoCaseSaveBefore);
				unanswered=(terms,terms);
			}
			OrthoCaseTerms.Merge(orthoCase,orthoCaseSave,shown,OrthoCaseState.Of(opened),OrthoCaseState.Of(stored),unanswered);
			return (orthoCase,orthoCaseSave);
		}

		private static void AssertRefused(string words,OrthoCaseEditData stored,Action<OrthoCase,OrthoCaseSave>? actionType=null) {
			StringAssert.Contains(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Merge(stored,actionType)).Message,"("+words+")");
		}

		private static string Tell(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) {
			return FormattableString.Invariant($"{orthoCase.Fee}={orthoCase.FeeInsPrimary}+{orthoCase.FeeInsSecondary}+{orthoCase.FeePat}={orthoCaseSave.BandingAmount}+{orthoCaseSave.AllVisitsAmount}+{orthoCaseSave.DebondAmount}, {orthoCaseSave.VisitAmount}");
		}

		[TestMethod]
		public void WhatNobodyTouchedHere_GoesAsItIsStoredNow() {
			(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave)=Merge(MakeCase((x,y) => (y.VisitAmount,y.BandingAmount,y.DebondAmount)=(250,1500,1000),procNumBanding:42),(x,y) => x.DebondDateExpected=new DateTime(2029,5,1));
			Assert.AreEqual("5000=1500+500+3000=1500+2500+1000, 250",Tell(orthoCase,orthoCaseSave));
			Assert.AreEqual(42,orthoCaseSave.BandingProcNum);
			Assert.AreEqual(new DateTime(2029,5,1),orthoCase.DebondDateExpected,"what was typed here");
		}

		[TestMethod]
		public void WhatIsTypedHere_Goes_AlsoWhenTheOtherTypedTheSame() {
			void Type(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) => orthoCaseSave.VisitAmount=500;
			foreach(decimal visitAmountStored in new decimal[] { 400,500 }) {
				(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave)=Merge(MakeCase((x,y) => y.VisitAmount=visitAmountStored),Type);
				Assert.AreEqual("5000=1500+500+3000=1250+2500+1250, 500",Tell(orthoCase,orthoCaseSave));
			}
			//Two that fit together: the portions here, the schedule there.
			(OrthoCase orthoCaseTwo,OrthoCaseSave orthoCaseSaveTwo)=Merge(MakeCase((x,y) => y.VisitAmount=250),(x,y) => (x.FeeInsPrimary,x.FeePat)=(1000,3500));
			Assert.AreEqual("5000=1000+500+3500=1250+2500+1250, 250",Tell(orthoCaseTwo,orthoCaseSaveTwo));
		}

		[TestMethod]
		public void TheSameChangedByBoth_IsRefused_WithItsName() {
			AssertRefused("amount per visit",MakeCase((x,y) => y.VisitAmount=250),(x,y) => y.VisitAmount=500);
			AssertRefused("expected debond date",MakeCase((x,y) => x.DebondDateExpected=new DateOnly(2029,3,1)),(x,y) => x.DebondDateExpected=new DateTime(2029,4,1));
			AssertRefused("banding",MakeCase(procNumBanding:42),(x,y) => y.BandingProcNum=43);
			AssertRefused("banding",MakeCase(procNumBanding:42),(x,y) => (x.IsTransfer,y.BandingProcNum)=(true,0));
			AssertRefused("payment plan",MakeCase(payPlanNum:61),(x,y) => y.PayPlanNum=62);
			AssertRefused("closed",MakeCase((x,y) => x.IsActive=false));
		}

		///<summary>An earlier save here of 500 for each visit got no answer, and somebody else changed the case after it: whether it was done is seen by each field. What it left is this window's own, and can be changed
		///again, also back to what it was.</summary>
		[TestMethod]
		public void AfterASaveWithoutAnAnswer_WhatItLeftIsOnesOwn() {
			void TypeBefore(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave) => orthoCaseSave.VisitAmount=500;
			OrthoCaseEditData storedDone=MakeCase((x,y) => (x.DebondDateExpected,y.VisitAmount)=(new DateOnly(2029,3,1),500));
			foreach(double visitAmount in new double[] { 500,300,400 }) {
				(OrthoCase orthoCase,OrthoCaseSave orthoCaseSave)=Merge(storedDone,(x,y) => y.VisitAmount=visitAmount,TypeBefore);
				Assert.AreEqual(visitAmount,orthoCaseSave.VisitAmount);
				Assert.AreEqual(new DateTime(2029,3,1),orthoCase.DebondDateExpected,"the other's");
			}
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Merge(MakeCase((x,y) => y.VisitAmount=250),(x,y) => y.VisitAmount=500,TypeBefore),"It was not done, or somebody changed it after it.");
		}

		///<summary>Each alone is right: 1000 for the banding here, 1000 for the debond there, and 2750 for the visits both times.</summary>
		[TestMethod]
		public void AmountsOfBothThatDoNotAddUp_AreRefused() {
			AssertRefused("amounts, which do not add up with yours",MakeCase((x,y) => y.DebondAmount=1000),(x,y) => (y.BandingAmount,y.AllVisitsAmount)=(1000,2750));
		}
	}
}
