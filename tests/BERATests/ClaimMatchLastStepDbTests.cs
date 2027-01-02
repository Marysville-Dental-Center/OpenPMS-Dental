// The claim that an ERA finds by its last step: the patient's name, the subscriber, the day and the total (Claims.GetClaimFromX12). Not a claim that the message doesn't mean: it names another one by its identifier, or procedures
// that stand on others. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BERATests {
	[TestClass]
	public class ClaimMatchLastStepDbTests {
		private static readonly DateTime _dateService=new DateTime(2026,9,1);
		private static int _countCases;
		private Patient _patient=new Patient();
		private List<Procedure> _listProcs=new List<Procedure>();
		private Claim _claim=new Claim();
		///<summary>Of the same day, codes and total.</summary>
		private Claim _claimSecond=new Claim();

		[TestInitialize]
		public void Init() {
			EraDb.Begin();
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.SemiAutomatic);
			Prefs.UpdateString(PrefName.EraNoAutoProcessCarcCodes,"");
			EraAutoSplit.SetEnabled(false);
		}

		private void Create() {
			_countCases++;
			string suffix="LS"+_countCases.ToString(CultureInfo.InvariantCulture);
			_patient=PatientT.CreatePatient(suffix,lName:"Sample"+suffix,fName:"Jane");
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Synthetic Payer "+suffix);
			DataCore.NonQ("UPDATE inssub SET SubscriberID='SYNSUB1' WHERE InsSubNum="+POut.Long(insuranceInfo.ListInsSubs[0].InsSubNum));//as Era835Builder has it
			Claim AddClaim(string identifier,out List<Procedure> listProcs) {
				listProcs=new[] { ("Z0120",50d),("Z0220",100d) }.Select(x => ProcedureT.CreateProcedure(_patient,x.Item1,ProcStat.C,"",x.Item2,_dateService)).ToList();
				Claim claim=ClaimT.CreateClaim(listProcs,insuranceInfo,"P",identifier);
				foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claim.ClaimNum)) {
					claimProc.FeeBilled=listProcs.First(x => x.ProcNum==claimProc.ProcNum).ProcFee;
					claimProc.Status=ClaimProcStatus.NotReceived;
					ClaimProcs.Update(claimProc);
				}
				claim.ClaimFee=150;
				claim.ClaimStatus="S";
				claim.DateService=_dateService;
				Claims.Update(claim);
				return Claims.GetClaim(claim.ClaimNum);
			}
			_claim=AddClaim("FIRST"+suffix,out _listProcs);
			_claimSecond=AddClaim("SECOND"+suffix,out _);
		}

		///<summary>As Split in Edit Claim: 50.00 stays, 100.00 goes to a new claim, and nothing of it is matched with an ERA.</summary>
		private void Split() {
			Claims.InsertSplitClaim(_claim,ClaimProcs.RefreshForClaim(_claim.ClaimNum).FindAll(x => x.ProcNum==_listProcs[1].ProcNum));
			Assert.AreEqual(50d,Claims.GetClaim(_claim.ClaimNum).ClaimFee);
		}

		///<param name="lineOnly">-1 for both lines.</param>
		///<param name="clp02">1: processed as primary. 2, as secondary, where there is none: the step by CLP02 finds no claim.</param>
		private X835 MakeEra(string identifier,bool hasProcNums,int lineOnly=-1,string clp02="1") {
			Era835Line MakeLine(int i) => new Era835Line(i==0 ? "Z0120" : "Z0220",(decimal)_listProcs[i].ProcFee,(decimal)_listProcs[i].ProcFee,hasProcNums ? _listProcs[i].ProcNum : 0);
			string text=Era835Builder.Build(identifier,_patient.LName,_patient.FName,_dateService,(lineOnly<0 ? new[] { 0,1 } : new[] { lineOnly }).Select(MakeLine).ToList());
			string clp="CLP*"+identifier+"*1*";
			Assert.IsTrue(text.Contains(clp));
			text=text.Replace(clp,"CLP*"+identifier+"*"+clp02+"*");
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Today);
			return new X835(Etranss.GetEtrans(etrans.EtransNum),text,etrans.TranSetId835,new List<Etrans835Attach>());
		}

		///<summary>The ERA's payment was booked on the second claim, and finalized there.</summary>
		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void AClaimThatWasSplit_IsNotTakenForAnotherOfTheSameTotal(bool hasProcNums) {
			Create();
			Split();
			X835 x835=MakeEra(_claim.ClaimIdentifier,hasProcNums);
			Assert.AreEqual(0L,x835.ListClaimsPaid[0].ClaimNum);
			EraAutomationResult eraAutomationResult=Etranss.TryAutoProcessEraEob(x835,new List<Etrans835Attach>(),isFullyAutomatic:false);
			const string why="This ERA names a claim that has another total now, for example because it was split. Please match it yourself.";
			StringAssert.EndsWith(eraAutomationResult.ListPatNamesWithoutClaimMatch.Single(),why);
			Assert.AreEqual(why,X835.GetTextNotMatched(x835.ListClaimsPaid[0]));
			Assert.AreEqual(0d,ClaimProcs.Refresh(new List<long> { _patient.PatNum }).Sum(x => x.InsPayAmt));
			//By its procedures alone, where the identifier says nothing.
			Assert.AreEqual(hasProcNums ? 0L : _claimSecond.ClaimNum,MakeEra("UNKNOWN",hasProcNums).ListClaimsPaid[0].ClaimNum);
		}

		[TestMethod]
		[DataRow(true)]
		[DataRow(false)]
		public void WithoutASplit_TheClaimIsFound(bool hasProcNums) {
			Create();
			Assert.AreEqual(_claim.ClaimNum,MakeEra(_claim.ClaimIdentifier,hasProcNums).ListClaimsPaid[0].ClaimNum);
			Assert.AreEqual(_claimSecond.ClaimNum,MakeEra(_claimSecond.ClaimIdentifier,false).ListClaimsPaid[0].ClaimNum);
		}

		///<summary>A claim of another day has the identifier. Staff matched it by hand with an ERA of a payer that repeats a number of its own, and it took that number: later claims are found as before.</summary>
		[TestMethod]
		public void AClaimOfAnotherDayWithTheIdentifier_HindersNothing() {
			Create();
			DataCore.NonQ("UPDATE claim SET ClaimIdentifier='PAYERSOWN',DateService="+POut.Date(_dateService.AddDays(-90))+" WHERE ClaimNum="+POut.Long(_claimSecond.ClaimNum));
			Assert.AreEqual(_claim.ClaimNum,MakeEra("PAYERSOWN",false).ListClaimsPaid[0].ClaimNum);
			DataCore.NonQ("UPDATE claim SET ClaimFee=151,DateService="+POut.Date(_dateService)+" WHERE ClaimNum="+POut.Long(_claimSecond.ClaimNum));
			Assert.AreEqual(0L,MakeEra("PAYERSOWN",false).ListClaimsPaid[0].ClaimNum,"Of the same day it may be the one that is meant.");
		}

		///<summary>The part that the split moved to a new claim: its ERA has the identifier of the first claim, and the number of the procedure that is on the new one.</summary>
		[TestMethod]
		public void TheRestOfASplitClaim_IsFoundByItsProcedure() {
			Create();
			Split();
			long claimNumRest=ClaimProcs.Refresh(new List<long> { _patient.PatNum }).Single(x => x.ProcNum==_listProcs[1].ProcNum).ClaimNum;
			Assert.AreNotEqual(_claim.ClaimNum,claimNumRest);
			DataCore.NonQ("UPDATE claim SET ClaimIdentifier='REST"+claimNumRest+"' WHERE ClaimNum="+POut.Long(claimNumRest));
			Assert.AreEqual(claimNumRest,MakeEra(_claim.ClaimIdentifier,true,lineOnly:1,clp02:"2").ListClaimsPaid[0].ClaimNum);
			Assert.AreEqual(0L,MakeEra(_claim.ClaimIdentifier,false,lineOnly:1,clp02:"2").ListClaimsPaid[0].ClaimNum,"Without the procedure's number nothing says that it is the rest.");
		}

		///<summary>Another patient's claim has the identifier, as one of another practice can: it says nothing of this patient's.</summary>
		[TestMethod]
		public void AnotherPatientsClaimWithTheIdentifier_HindersNothing() {
			Create();
			Claim claimOfAnother=_claim;
			Create();
			DataCore.NonQ("UPDATE claim SET ClaimFee=50 WHERE ClaimNum="+POut.Long(claimOfAnother.ClaimNum));
			DataCore.NonQ("UPDATE claim SET ClaimFee=151 WHERE ClaimNum="+POut.Long(_claimSecond.ClaimNum));
			X835 x835=MakeEra(claimOfAnother.ClaimIdentifier,false);
			Assert.AreEqual(_claim.ClaimNum,x835.ListClaimsPaid[0].ClaimNum);
			Assert.AreEqual("",X835.GetTextNotMatched(x835.ListClaimsPaid[0]));
		}

		///<summary>The primary's claim was split, and the ERA, which says "processed as primary", has an identifier that is not ours. The secondary's claim has the same procedures, day and total. With the secondary's subscriber number it is the
		///secondary's claim: payers call their own first processing "primary" on it too. A limit that is known: with one subscriber number on both nothing tells them apart, and the secondary's is taken as well.</summary>
		[TestMethod]
		[DataRow("SYNSUB1")]
		[DataRow("SYNSUB101")]
		[DataRow("PRIMARY77")]
		public void ASplitClaimOfThePrimary_BesideTheSecondarys(string subscriberIdPrimary) {
			Create();
			DataCore.NonQ("UPDATE inssub SET SubscriberID='"+POut.String(subscriberIdPrimary)+"' WHERE InsSubNum="+POut.Long(_claim.InsSubNum));
			DataCore.NonQ("UPDATE claim SET ClaimFee=151 WHERE ClaimNum="+POut.Long(_claimSecond.ClaimNum));
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(_patient,"Synthetic Second Payer",ordinal:2);
			InsSub insSub=insuranceInfo.ListInsSubs.Last();
			DataCore.NonQ("UPDATE inssub SET SubscriberID='SYNSUB1' WHERE InsSubNum="+POut.Long(insSub.InsSubNum));
			Claim claimSecondary=_claim.Copy();
			(claimSecondary.ClaimNum,claimSecondary.ClaimType,claimSecondary.ClaimIdentifier,claimSecondary.InsSubNum,claimSecondary.PlanNum)=(0,"S","SECONDARY"+_patient.PatNum,insSub.InsSubNum,insSub.PlanNum);
			Claims.Insert(claimSecondary);
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(_claim.ClaimNum)) {
				(claimProc.ClaimProcNum,claimProc.ClaimNum,claimProc.InsSubNum,claimProc.PlanNum)=(0,claimSecondary.ClaimNum,insSub.InsSubNum,insSub.PlanNum);
				ClaimProcs.Insert(claimProc);
			}
			Assert.AreEqual(_claim.ClaimNum,MakeEra("UNKNOWN",true).ListClaimsPaid[0].ClaimNum,"Before the split: by its procedures, as the primary's.");
			Split();
			Assert.AreEqual(claimSecondary.ClaimNum,MakeEra("UNKNOWN",true).ListClaimsPaid[0].ClaimNum);
			Assert.AreEqual(claimSecondary.ClaimNum,MakeEra("UNKNOWN",false).ListClaimsPaid[0].ClaimNum);
			Assert.AreEqual(0L,MakeEra(_claim.ClaimIdentifier,true).ListClaimsPaid[0].ClaimNum,"The ERA names the primary's.");
		}

		///<summary>An identifier that is not ours, or none, and no number of a procedure: the last step decides, as before.</summary>
		[TestMethod]
		[DataRow("NOTOURS")]
		[DataRow("0")]
		public void AnUnknownIdentifier_StillFindsTheOnlyClaim(string identifier) {
			Create();
			DataCore.NonQ("UPDATE claim SET ClaimFee=151 WHERE ClaimNum="+POut.Long(_claimSecond.ClaimNum));
			Assert.AreEqual(_claim.ClaimNum,MakeEra(identifier,false).ListClaimsPaid[0].ClaimNum);
		}
	}
}
