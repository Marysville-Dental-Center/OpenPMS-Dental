// LEGACY-SEND, slice LS-6 (docs/specs/legacy-claims-sending.md, sections 6.5, 8.3 and 9): what staff read on a claim that is being sent or that may have gone, their word on it, and the setting's line in
// Clearinghouses. The OpenPMS API is a stand-in; no window, no database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.Eclaims;
using Shared.Tests;

namespace BCLAIMTests {
	[TestClass]
	public class LegacyOpenSendsTests {
		private const string COMPUTER="WORKSTATION-1";
		private const long USER=7;
		private static readonly DateTime _dateToday=new DateTime(2026,12,22);
		private ClockForTests _clock=null!;
		private FakeLegacySendApi _api=null!;
		private readonly List<string> _listShown=new List<string>();
		private readonly List<string> _listAsked=new List<string>();
		private bool _isYes;
		private bool? _isSame;
		private CultureInfo _cultureInfoBefore=null!;
		private Func<ApiArea,bool>? _funcIsRoutedBefore;

		[TestInitialize]
		public void TestInitialize() {
			_cultureInfoBefore=CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture=new CultureInfo("en-US",false);
			_clock=new ClockForTests();
			_api=new FakeLegacySendApi(_clock) { UserNum=USER };
			_funcIsRoutedBefore=ApiRouting.FuncIsRoutedOverride;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Claims;
			ApiClaims.FuncIsSendingTheApisOverride=() => false;
			_isYes=true;
			_isSame=true;
			LegacySender.FuncReadNamesForTests=x => {
				RecordNameBook recordNameBook=new RecordNameBook();
				foreach(long claimNum in x) {
					recordNameBook.Add(new RecordName(RecordKind.Claim,claimNum,"the claim of Sample, Pat "+claimNum,"",true));
				}
				return recordNameBook;
			};
		}

		[TestCleanup]
		public void TestCleanup() {
			CultureInfo.CurrentCulture=_cultureInfoBefore;
			ApiRouting.FuncIsRoutedOverride=_funcIsRoutedBefore;
			ApiClaims.FuncIsSendingTheApisOverride=null;
			LegacySender.FuncReadNamesForTests=null;
			LegacySender.FuncMakeApiForTests=null;
			ClaimsNextInsurance.FuncAskProgram=null;
			ClaimsNextInsurance.ActionPrintProgram=null;
			ClaimsNextInsurance.ActionSendProgram=null;
		}

		#region The stand-ins
		private LegacyClaimSend Begin(params long[] arrayClaimNums) {
			return _api.Begin(new BeginLegacyClaimSendRequest { ClaimNums=arrayClaimNums.ToList(),ClearinghouseNum=3,Context="SendClaims",ComputerName=COMPUTER },Guid.NewGuid().ToString("N"));
		}

		///<summary>A send of which nobody knows whether it went: its time passed without a result.</summary>
		private LegacyClaimSend BeginUnknown(params long[] arrayClaimNums) {
			LegacyClaimSend legacyClaimSend=Begin(arrayClaimNums);
			_clock.Advance(TimeSpan.FromMinutes(16));
			_api.ListOpen(0);
			Assert.AreEqual("Unknown",legacyClaimSend.State);
			return legacyClaimSend;
		}

		///<summary>What a person says of the claims, as a window hands it over. The messages, the questions and the API's calls of the settling are kept.</summary>
		private bool Settle(bool isSent,long userNum=USER,string computerName=COMPUTER,params long[] arrayClaimNums) {
			Dictionary<long,LegacyOpenClaim> dictOpen=LegacyOpenSends.Make(_api.ListOpen(0));
			_listShown.Clear();
			_listAsked.Clear();
			_api.UserNum=userNum;
			_api.CountCalls=0;
			LegacySettler legacySettler=new LegacySettler(_api,userNum,computerName,_listShown.Add,x => {
				_listAsked.Add(x);
				return _isYes;
			},x => {
				_listAsked.Add(x);
				return _isSame;
			},(text,action) => {
				Assert.AreEqual(false,string.IsNullOrEmpty(text));
				action();
			});
			return legacySettler.Settle(dictOpen,arrayClaimNums.ToList(),isSent,_dateToday);
		}
		#endregion The stand-ins

		#region What a claim shows
		private static LegacyOpenClaim NewOpen(bool isUnknown,DateTime dateTimeBegun,string userName="Sample",string computerName=COMPUTER) {
			return new LegacyOpenClaim { ClaimNum=501,LegacySendNum=1001,IsUnknown=isUnknown,DateTimeBegun=dateTimeBegun,DateTimeExpected=dateTimeBegun.AddMinutes(15),UserNum=USER,UserName=userName,
				ComputerName=computerName };
		}

		[TestMethod]
		public void TheState_InTheWordsOfTheDesign() {
			DateTime dateTime=new DateTime(2026,12,22,15,5,0);
			string Get(LegacyOpenClaim legacyOpenClaim) => LegacyOpenSends.GetStateText(legacyOpenClaim,_dateToday).Replace('\u202f',' ');//Windows' newer data has a narrow space before PM
			Assert.AreEqual("Being sent since 3:05 PM by Sample on WORKSTATION-1",Get(NewOpen(false,dateTime)));
			Assert.AreEqual("Being sent since 12/21/2026 3:05 PM by Sample on WORKSTATION-1",Get(NewOpen(false,dateTime.AddDays(-1))),"Not today: with its date.");
			Assert.AreEqual("Being sent since 3:05 PM",Get(NewOpen(false,dateTime,"","")));
			Assert.AreEqual("May have been sent (12/22/2026 3:05 PM). Settle it before sending again.",Get(NewOpen(true,dateTime)));
		}

		[TestMethod]
		public void OnlyTheClaimsStillOpen_AreShown() {
			LegacyClaimSend legacyClaimSend=BeginUnknown(501,502,503);
			legacyClaimSend.Claims[1].State="NotSent";
			legacyClaimSend.UserName="Sample";
			Begin(504);
			Dictionary<long,LegacyOpenClaim> dictOpen=LegacyOpenSends.Make(_api.ListOpen(0));
			CollectionAssert.AreEquivalent(new long[] { 501,503,504 },dictOpen.Keys);
			Assert.IsTrue(dictOpen[501].IsUnknown && dictOpen[503].IsUnknown && !dictOpen[504].IsUnknown);
			Assert.AreEqual(("Sample",COMPUTER,USER,legacyClaimSend.LegacySendNum),(dictOpen[501].UserName,dictOpen[501].ComputerName,dictOpen[501].UserNum,dictOpen[501].LegacySendNum));
			Assert.IsTrue(dictOpen[501].IsOwn(USER," workstation-1 ") && !dictOpen[501].IsOwn(USER+1,COMPUTER) && !dictOpen[501].IsOwn(USER,"WORKSTATION-2"));
			Assert.IsTrue(LegacyOpenSends.IsSame(dictOpen,LegacyOpenSends.Make(_api.ListOpen(0))));
			_clock.Advance(TimeSpan.FromMinutes(16));
			Assert.IsFalse(LegacyOpenSends.IsSame(dictOpen,LegacyOpenSends.Make(_api.ListOpen(0))),"The last one is not known by now.");
			Assert.IsFalse(LegacyOpenSends.IsSame(dictOpen,new Dictionary<long,LegacyOpenClaim>()));
		}

		[TestMethod]
		public void AWindowThatAsksByItself_KeepsWhatItShows_WhenTheApiDoesNotAnswer() {
			LegacySender.FuncMakeApiForTests=() => _api;
			BeginUnknown(501);
			Assert.AreEqual(1,LegacyOpenSends.ReadInBackground()!.Count);
			_api.ActionBefore=x => throw FakeLegacySendApi.Away(x);
			Assert.IsNull(LegacyOpenSends.ReadInBackground(501));
		}

		///<summary>To Canada's networks the program sends also with the setting off, as a new practice has it. A claim of which nobody knows whether it went is then shown and settled as any other's: without that it could
		///never be sent, changed or deleted again.</summary>
		[TestMethod]
		public void AtAPracticeInCanada_WhateverTheSettingSays() {
			BClaimDb.Begin();
			string region=PrefC.GetString(PrefName.LanguageAndRegion);
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			LegacySender.FuncMakeApiForTests=() => _api;
			BeginUnknown(501);
			try {
				CanadaKit.SetRegion("en-US");
				Assert.IsFalse(LegacyOpenSends.IsUsed());
				Assert.AreEqual(0,LegacySender.GetClaimNumsOpen(new List<long> { 501 }).Count);
				CanadaKit.SetRegion("fr-CA");
				Assert.IsTrue(LegacyOpenSends.IsUsed());
				CollectionAssert.AreEqual(new[] { 501L },LegacySender.GetClaimNumsOpen(new List<long> { 501,502 }).ToArray());
				ApiRouting.FuncIsRoutedOverride=x => false;
				Assert.IsFalse(LegacyOpenSends.IsUsed(),"The program keeps the claims.");
			}
			finally {
				CanadaKit.SetRegion(region);
			}
		}

		///<summary>With the setting off, or on without the second row, nothing is asked and nothing shown.</summary>
		[TestMethod]
		public void OnlyWhileTheProgramSendsForTheApi() {
			Assert.IsTrue(LegacyOpenSends.IsUsed());
			ApiClaims.FuncIsSendingTheApisOverride=() => true;
			Assert.IsFalse(LegacyOpenSends.IsUsed(),"The API sends.");
			ApiRouting.FuncIsRoutedOverride=x => false;
			Assert.IsFalse(LegacyOpenSends.IsUsed(),"The program keeps the claims and sends them.");
		}

		[TestMethod]
		public void WhyAClaimIsNotSentOrPrinted_AndWhatToDo() {
			DateTime dateTime=new DateTime(2026,12,22,15,5,0);
			string text=LegacyOpenSends.GetStoppedText(new List<LegacyOpenClaim> { NewOpen(true,dateTime) },_dateToday,isOthersStay:true).Replace('\u202f',' ');
			Assert.AreEqual("These claims are not sent or printed now:\r\n\r\nMay have been sent (12/22/2026 3:05 PM). Settle it before sending again.\r\n- The claim of Sample, Pat 501\r\n\r\n"
				+"Find out from the payer or the clearinghouse whether they went out. Then right-click them in Insurance Claims and click It Went Out or It Did Not Go Out.\r\n\r\n"
				+"The other claims stay selected: click again for them.",text);
			text=LegacyOpenSends.GetStoppedText(new List<LegacyOpenClaim> { NewOpen(false,dateTime) },_dateToday).Replace('\u202f',' ');
			Assert.AreEqual("These claims are not sent or printed now:\r\n\r\nBeing sent since 3:05 PM by Sample on WORKSTATION-1\r\n- The claim of Sample, Pat 501",text);
		}

		///<summary>The OpenPMS API's note on the transaction gives the older warning too: the row says it once.</summary>
		[TestMethod]
		public void TheOlderWarning_IsNotSaidTwice() {
			string warning=UnconfirmedSends.GetWarning(new DateTime(2026,12,22,15,5,0));
			Assert.AreEqual("",UnconfirmedSends.RemoveWarning(warning));
			Assert.AreEqual("Synthetic warning",UnconfirmedSends.RemoveWarning(warning+", Synthetic warning"));
			Assert.AreEqual("Synthetic warning, ",UnconfirmedSends.RemoveWarning("Synthetic warning, "+warning));
			Assert.AreEqual("Synthetic warning",UnconfirmedSends.RemoveWarning("Synthetic warning"));
			Assert.AreEqual("",UnconfirmedSends.RemoveWarning(null));
		}
		#endregion What a claim shows

		#region A person's word
		[TestMethod]
		public void ItWentOut_IsNotAskedAgain() {
			LegacyClaimSend legacyClaimSend=BeginUnknown(501);
			Assert.IsTrue(Settle(true,arrayClaimNums:501));
			Assert.AreEqual(legacyClaimSend.LegacySendNum+" Sent 501",_api.ListSettled.Single());
			Assert.AreEqual(0,_listAsked.Count+_listShown.Count);
			Assert.IsFalse(_api.IsOpen(501));
		}

		///<summary>That a claim is not listed proves nothing (owner, 2026-12-24): the question asks what the payer or the clearinghouse said.</summary>
		[TestMethod]
		public void ItDidNotGoOut_AsksWhoSaidSo() {
			BeginUnknown(501);
			_isYes=false;
			Assert.IsFalse(Settle(false,arrayClaimNums:501));
			Assert.AreEqual(0,_api.CountCalls);
			Assert.IsTrue(_api.IsOpen(501));
			Assert.AreEqual("- The claim of Sample, Pat 501\r\n\r\nCheck with the payer or the clearinghouse first. A claim that is not listed there may still have arrived. If a claim did go out, it will reach the "
				+"payer twice when it is sent again.\r\n\r\nDid the payer or the clearinghouse say that they do not have it?",_listAsked.Single());
			_isYes=true;
			Assert.IsTrue(Settle(false,arrayClaimNums:501));
			StringAssert.EndsWith(_api.ListSettled.Single()," NotSent 501");
			Assert.IsFalse(_api.IsOpen(501) || _api.HashSetSent.Contains(501));
		}

		///<summary>A batch is one file: one answer is enough for all of it, when the person says so.</summary>
		[TestMethod]
		public void TheOthersOfTheSameFile_AreAskedAbout() {
			BeginUnknown(501,502,503);
			BeginUnknown(601);
			_isSame=null;
			Assert.IsFalse(Settle(true,arrayClaimNums:501));
			Assert.AreEqual(0,_api.CountCalls,"Cancel changes nothing.");
			Assert.AreEqual("Other claims went in the same file:\r\n- The claim of Sample, Pat 502\r\n- The claim of Sample, Pat 503\r\n\r\nIs the answer the same for them?",_listAsked.Single());
			_isSame=false;
			Assert.IsTrue(Settle(true,arrayClaimNums:501));
			StringAssert.EndsWith(_api.ListSettled.Last()," Sent 501");
			_isSame=true;
			Assert.IsTrue(Settle(false,arrayClaimNums:502));
			StringAssert.EndsWith(_api.ListSettled.Last()," NotSent 502,503");
			StringAssert.Contains(_listAsked.Last(),"say that they do not have any of them?");
			Assert.IsTrue(Settle(true,arrayClaimNums:601));
			Assert.AreEqual(0,_listAsked.Count,"Alone in its file.");
		}

		[TestMethod]
		public void ClaimsOfTwoSends_AreToldSendBySend() {
			LegacyClaimSend legacyClaimSendFirst=BeginUnknown(501,502);
			LegacyClaimSend legacyClaimSendSecond=BeginUnknown(601);
			Assert.IsTrue(Settle(true,arrayClaimNums:new long[] { 501,502,601 }));
			CollectionAssert.AreEquivalent(new[] { legacyClaimSendFirst.LegacySendNum+" Sent 501,502",legacyClaimSendSecond.LegacySendNum+" Sent 601" },_api.ListSettled);
		}

		///<summary>While it is being sent only the one who sends it, on that computer, may say what became of it: the program there may have stopped.</summary>
		[TestMethod]
		public void AClaimBeingSent_IsSettledOnlyByItsOwnUserAndComputer() {
			Begin(501);
			Assert.IsFalse(Settle(false,userNum:8,arrayClaimNums:501));
			Assert.IsFalse(Settle(true,computerName:"WORKSTATION-2",arrayClaimNums:501));
			Assert.AreEqual(0,_api.CountCalls+_listAsked.Count);
			StringAssert.StartsWith(_listShown.Single(),"These claims are being sent right now, so what became of them is not known yet:\r\nBeing sent since ");
			StringAssert.EndsWith(_listShown.Single(),"- The claim of Sample, Pat 501\r\n\r\nWait for the result. If none comes, they are shown as claims that may have been sent.");
			Assert.IsTrue(Settle(false,arrayClaimNums:501));
			Assert.AreEqual(1,_api.ListSettled.Count);
		}

		[TestMethod]
		public void KnownMeanwhile_IsSaid_AndShownAnew() {
			BeginUnknown(501);
			_api.Settle(501,isSent:true);
			Assert.IsTrue(Settle(false,arrayClaimNums:501));
			Assert.AreEqual("What became of the claims is known by now. Look at them again.",_listShown.Single());
			Assert.AreEqual(0,_api.ListSettled.Count+_listAsked.Count);
		}

		///<summary>The API looks once more before it takes the word, and finds the batch at the clearinghouse.</summary>
		[TestMethod]
		public void TheClearinghouseHasIt_SoItCountsAsSent() {
			LegacyClaimSend legacyClaimSend=BeginUnknown(501);
			_api.ActionBefore=x => {
				if(x=="settleLegacyClaimSend") {
					legacyClaimSend.Claims[0].State=legacyClaimSend.State="Sent";
				}
			};
			Assert.IsTrue(Settle(false,arrayClaimNums:501));
			StringAssert.StartsWith(_listShown.Single(),"Synthetic refusal: send_settled.");
			StringAssert.EndsWith(_listShown.Single(),"So it counts as sent, and there is nothing more to do.");
			Assert.AreEqual(0,_api.ListSettled.Count);
		}

		[TestMethod]
		public void SaidOtherwiseMeanwhile_TheApisWordsAlone() {
			LegacyClaimSend legacyClaimSend=BeginUnknown(501);
			_api.ActionBefore=x => {
				if(x=="settleLegacyClaimSend") {
					legacyClaimSend.Claims[0].State=legacyClaimSend.State="NotSent";
				}
			};
			Assert.IsTrue(Settle(true,arrayClaimNums:501));
			StringAssert.StartsWith(_listShown.Single(),"Synthetic refusal: send_settled.");
			Assert.IsFalse(_listShown.Single().Contains("counts as sent"));
		}

		[TestMethod]
		public void TheApiAway_ChangesNothing_AndTheOtherSendsAreNotAskedFor() {
			BeginUnknown(501);
			BeginUnknown(601);
			_api.ActionBefore=x => {
				if(x=="settleLegacyClaimSend") {
					throw FakeLegacySendApi.Away(x);
				}
			};
			Assert.IsTrue(Settle(true,arrayClaimNums:new long[] { 501,601 }));
			Assert.AreEqual("The OpenPMS API does not answer, so nothing was changed. Try again in a minute.",_listShown.Single());
			Assert.AreEqual(1,_api.CountCalls);
			Assert.IsTrue(_api.IsOpen(501) && _api.IsOpen(601));
		}

		///<summary>A claim now sent is received as no payment at some practices, and the next insurance's claims are asked about, as after any send; the program sends or prints them then.</summary>
		[TestMethod]
		public void TheNextInsurancesClaims_AreAskedAbout_AndSentOrPrinted() {
			foreach((string? answer,string expected) in new[] { ("Send","sent 71"),("Print","printed 71"),("DoNothing",""),((string?)null,"") }) {
				string done="";
				int countAsked=0;
				LegacyClaimSend legacyClaimSend=BeginUnknown(501);
				_api.QuestionSettle=new ApiQuestion("next_insurance_claims","Synthetic question?",new List<(string,string)> { ("Send","Send"),("Print","Print"),("Nothing","DoNothing") },new long[] { 71 });
				ClaimsNextInsurance.FuncAskProgram=x => {
					countAsked++;
					return answer;
				};
				ClaimsNextInsurance.ActionSendProgram=x => done="sent "+string.Join(",",x);
				ClaimsNextInsurance.ActionPrintProgram=x => done="printed "+string.Join(",",x);
				Assert.IsTrue(Settle(true,arrayClaimNums:501));
				Assert.AreEqual(expected,done,answer??"cancelled");
				Assert.AreEqual(1,countAsked,"Asked once, though the API is asked twice.");
				Assert.AreEqual(answer==null ? "Unknown" : "Sent",legacyClaimSend.State,"Cancelled: nothing is settled.");
				Assert.AreEqual(0,_listShown.Count);
				_api.QuestionSettle=null;
				_api.ListSends.Clear();
				_api.HashSetSent.Clear();
			}
		}
		#endregion A person's word

		#region The alert and the setting
		///<summary>The API's alert opens Edit Claim on the claim (or on a batch's first one), whose row has the two buttons.</summary>
		[TestMethod]
		public void TheAlert_OpensTheClaim() {
			WorkflowAlert workflowAlert=new WorkflowAlert { AlertNum=5,Kind="NeedsPerson",Severity="Warning",Title="A claim may have been sent: settle it",Source="workflow",Code="claim_legacy_send_unknown.31",
				Resource="/claims/501",Action="OpenClaim",ActionKeys=new WorkflowAlertActionKeys { ClaimNum=501 } };
			AlertOpenTarget alertOpenTarget=AlertList.GetOpenTarget(workflowAlert);
			Assert.AreEqual((AlertOpenKind.Claim,501L),(alertOpenTarget.Kind,alertOpenTarget.Num));
		}

		[TestMethod]
		public void TheSettingsLine_SaysOnlyWhoSends_OnceTheSecondRowIsThere() {
			Assert.AreEqual(ClaimsLegacySetting.TextLegacyHelp,ClaimsLegacySetting.GetTextLegacyHelp(isSendingOnlyRow:false));
			Assert.AreEqual("On: Open PMS sends claims and gets reports through the clearinghouses above. Off: the OpenPMS API does. Claims are made and kept by the OpenPMS API either way.",
				ClaimsLegacySetting.GetTextLegacyHelp(isSendingOnlyRow:true));
		}

		[TestMethod]
		public void SwitchedOff_WhileReportsMayStillCome_SaysGetReportsFirst() {
			DateTimeOffset dateTimeNow=new DateTimeOffset(2026,12,22,15,0,0,TimeSpan.Zero);
			DateTimeOffset dateTimeAsked=default;
			bool isSent=true;
			bool Has(DateTimeOffset dateTimeSince) {
				dateTimeAsked=dateTimeSince;
				return isSent;
			}
			Assert.IsTrue(ClaimsLegacySetting.IsReportsFirst(false,ClaimsAreaOwner.ApiProgramSends,dateTimeNow,Has));
			Assert.AreEqual(dateTimeNow.AddDays(-14),dateTimeAsked);
			isSent=false;
			Assert.IsFalse(ClaimsLegacySetting.IsReportsFirst(false,ClaimsAreaOwner.ApiProgramSends,dateTimeNow,Has));
			bool Never(DateTimeOffset dateTimeSince) => throw new AssertFailedException("The API was asked.");
			Assert.IsFalse(ClaimsLegacySetting.IsReportsFirst(true,ClaimsAreaOwner.ApiProgramSends,dateTimeNow,Never));
			Assert.IsFalse(ClaimsLegacySetting.IsReportsFirst(false,ClaimsAreaOwner.Program,dateTimeNow,Never),"Without the second row as before.");
			Assert.IsFalse(ClaimsLegacySetting.IsReportsFirst(false,null,dateTimeNow,Never));
			Assert.IsFalse(ClaimsLegacySetting.IsReportsFirst(false,ClaimsAreaOwner.ApiProgramSends,dateTimeNow,x => throw FakeLegacySendApi.Away("listLegacyClaimSends")),"The change itself says that the API is away.");
		}
		#endregion The alert and the setting
	}
}
