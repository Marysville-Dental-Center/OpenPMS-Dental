// READS-DEPOSITS, part 2 (docs/port-notes/READS-DEPOSITS.md, sections 5 and 9): what the list of ERAs and the report of those posted automatically ask of the OpenPMS API, and how the answers become
// the rows of the windows. No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EraListReadTests {
		private static readonly DateTime _dateFrom=new DateTime(2026,11,20);

		[TestCleanup]
		public void TestCleanup() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
		}

		private static string Ask(EraListFilter eraListFilter,bool isReport=false) {
			eraListFilter.DateTo=_dateFrom.AddDays(7);
			return string.Join("&",EraListQuestion.Of(eraListFilter,isReport).MakeCall().Query!.Select(x => x.Key+"="+x.Value));
		}

		[TestMethod]
		public void TheFilters_AsTheOperationsHaveThem() {
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27",Ask(new EraListFilter { DateFrom=_dateFrom }));
			Assert.AreEqual("DateFrom=1880-01-01&DateTo=2026-11-27",Ask(new EraListFilter()),"No first day is every day.");
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27&Status=Unprocessed,Partial&CarrierName=Sample Dental&TransRefNum=T1&AmountFrom=0&AmountTo=12.5&ClinicNums=0,3,5&AutomatableOnly=true"
				+"&ControlId=77",Ask(new EraListFilter { DateFrom=_dateFrom,ListStatuses={ X835Status.Partial,X835Status.Unprocessed },CarrierName=" Sample Dental ",TransRefNum="T1",AmountFrom=0,AmountTo=12.50m,
				ListClinicNums=new List<long> { 5,0,3 },IsAutomatableOnly=true,ControlId="77" }));
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27&CarrierName=Sample&EnteredShortOnly=true",Ask(new EraListFilter { DateFrom=_dateFrom,ListStatuses={ X835Status.Partial },CarrierName="Sample",
				IsEnteredShortOnly=true }),"The API takes no status with it.");
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27&TransRefNum="+new string('7',60),Ask(new EraListFilter { DateFrom=_dateFrom,TransRefNum=new string('7',70) }));
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27&AutoProcessed=SemiAutoComplete,FullAutoComplete&Acknowledged=true&Preauths=false&ZeroPayments=false",Ask(new EraListFilter {
				DateFrom=_dateFrom,ListAutoProcessed={ X835AutoProcessed.FullAutoComplete,X835AutoProcessed.SemiAutoComplete },HasAcknowledged=true,HasPreauths=false,HasZeroPayments=false,
				ControlId="77" },isReport:true));
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-27",Ask(new EraListFilter { DateFrom=_dateFrom },isReport:true));
			Assert.AreEqual(EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },false),EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },false));
			Assert.AreNotEqual(EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },false),EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },true));
		}

		///<summary>The API enters the opening of the window in the Audit Trail, once, and the program writes no line.</summary>
		[TestMethod]
		public void TheOpening_IsToldWithTheFirstQuestion_AndNotAskedForByASave() {
			EraListQuestion MakeQuestion(bool isReport=false) => EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },isReport);
			string GetQuery(EraListQuestion question) => string.Join("&",question.MakeCall().Query!.Select(x => x.Key+"="+x.Value));
			EraListQuestion question=MakeQuestion();
			question.IsOpening=true;
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-20&Opened=true",GetQuery(question));
			Assert.AreEqual(MakeQuestion(),question,"the same list");
			Assert.IsFalse(GetQuery(question.MakeForOlder(_dateFrom)).Contains("Opened"));
			question.IsOpening=false;
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-20",GetQuery(question));
			EraListQuestion questionReport=MakeQuestion(isReport:true);
			questionReport.IsOpening=true;
			Assert.AreEqual("DateFrom=2026-11-20&DateTo=2026-11-20&Opened=true",GetQuery(questionReport));
		}

		private static JsonObject MakeItem(long etransNum,string day,decimal? insPaid=12.5m,params long[] arrayClinicNums) {
			return new JsonObject { ["EtransNum"]=etransNum,["Etrans835Num"]=etransNum+100,["DateTimeTrans"]=day+"T18:00:00Z",["Note"]="Note "+etransNum,["PatientName"]="Example, Sam",["PayerName"]="Sample Dental",
				["Status"]="FinalizedSomeDetached",["InsPaid"]=insPaid??0,["PaymentMethodCode"]="CHK",["ControlId"]="0001",["TransRefNum"]="T"+etransNum,["AutoProcessed"]="FullAutoComplete",["IsApproved"]=true,
				["ClinicNums"]=new JsonArray(arrayClinicNums.Select(x => (JsonNode)x).ToArray()),["UnknownAmounts"]=insPaid==null ? new JsonArray("InsPaid") : new JsonArray(),["Unreadable"]=null };
		}

		private static JsonObject Answer(string? next,params JsonObject[] arrayItems) {
			return new JsonObject { ["Items"]=new JsonArray(arrayItems),["ItemsNext"]=next };
		}

		[TestMethod]
		public void TheRows_WithTheOlderOnesBefore() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom.AddDays(7) },false);
			EraListRows eraListRows=new EraListRows(question,Answer("2026-11-23",MakeItem(3,"2026-11-23",12.5m,3,0),MakeItem(4,"2026-11-24",null)));
			Assert.IsTrue(eraListRows.IsOlderLeft);
			EraListQuestion questionOlder=eraListRows.MakeQuestionForOlder();
			StringAssert.EndsWith(string.Join("&",questionOlder.MakeCall().Query!.Select(x => x.Key+"="+x.Value)),"&ItemsBefore=2026-11-23");
			eraListRows.AddOlder(questionOlder,Answer(null,MakeItem(1,"2026-11-20"),MakeItem(2,"2026-11-21")));
			Assert.IsFalse(eraListRows.IsOlderLeft);
			EraData eraData=eraListRows.Data;
			CollectionAssert.AreEqual(new long[] { 1,2,3,4 },eraData.ListEtrans.Select(x => x.EtransNum).ToList());
			CollectionAssert.AreEqual(new long[] { 1,2,3,4 },eraData.ListEtrans835s.Select(x => x.EtransNum).ToList());
			Assert.AreEqual(new DateTime(2026,11,23,18,0,0),eraData.ListEtrans[2].DateTimeTrans);
			Assert.AreEqual("Note 3",eraData.ListEtrans[2].Note);
			OpenPmsDentalBusiness.Etrans835 etrans835=eraData.ListEtrans835s[2];
			Assert.AreEqual(("Example, Sam","Sample Dental",X835Status.FinalizedSomeDetached,12.5,"CHK","0001","T3",X835AutoProcessed.FullAutoComplete,true,103L),(etrans835.PatientName,etrans835.PayerName,
				etrans835.Status,etrans835.InsPaid,etrans835.PaymentMethodCode,etrans835.ControlId,etrans835.TransRefNum,etrans835.AutoProcessed,etrans835.IsApproved,etrans835.Etrans835Num));
			CollectionAssert.AreEquivalent(new long[] { 3,0 },eraData.ListAttached.Where(x => x.EtransNum==3).Select(x => x.ClinicNum).ToList());
			Assert.IsFalse(eraData.ListAttached.Any(x => x.EtransNum!=3));
			Assert.AreEqual(4L,eraData.HashSetInsPaidNotRead.Single(),"Shown empty, not as 0.00.");
		}

		///<summary>The API lists one whose amount can't be read whatever amount is asked for. The program takes none out of the answer, although 0 stands in it.</summary>
		[TestMethod]
		public void AnAmountThatCannotBeRead_StaysInTheListWithAFilterByAmount() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom.AddDays(7),AmountFrom=100,AmountTo=500 },false);
			StringAssert.Contains(string.Join("&",question.MakeCall().Query!.Select(x => x.Key+"="+x.Value)),"AmountFrom=100&AmountTo=500");
			EraData eraData=new EraListRows(question,Answer(null,MakeItem(3,"2026-11-23",120m),MakeItem(4,"2026-11-24",null))).Data;
			CollectionAssert.AreEqual(new long[] { 3,4 },eraData.ListEtrans.Select(x => x.EtransNum).ToList());
			Assert.AreEqual(4L,eraData.HashSetInsPaidNotRead.Single());
		}

		#region Finalized, with money on no claim
		private static JsonObject MakeShort(long claimNum,decimal missing,string kind="NotLinked",bool isSettled=false) {
			return new JsonObject { ["ClaimNum"]=claimNum,["ClaimNums"]=new JsonArray(claimNum),["PatNum"]=7,["PatName"]="Example, Sam",["DateService"]="2026-11-02",["ErasPay"]=100+missing,["Entered"]=100,["Missing"]=missing,
				["Kind"]=kind,["EtransNums"]=new JsonArray(3,4),["Settled"]=isSettled ? new JsonObject { ["UserNum"]=1,["DateTime"]="2026-12-30T18:00:00Z",["Missing"]=missing } : null };
		}

		private static JsonObject AnswerShort(string? next,int claims,decimal missing,int settled,int takenBack,int unreadable,params (JsonObject item,JsonObject[] arrayShort)[] arrayItems) {
			foreach((JsonObject item,JsonObject[] arrayShort) in arrayItems) {
				item["EnteredShort"]=new JsonArray(arrayShort);
			}
			JsonObject jsonObject=Answer(next,arrayItems.Select(x => x.item).ToArray());
			jsonObject["EnteredShort"]=new JsonObject { ["Claims"]=claims,["Missing"]=missing,["SettledClaims"]=settled,["TakenBackClaims"]=takenBack,["UnreadableClaims"]=unreadable };
			return jsonObject;
		}

		///<summary>The API gives these with the newest first; the window has the newest at its end, as the other ERAs. Each claim is in one answer, so the sums are added up.</summary>
		[TestMethod]
		public void WithMoneyOnNoClaim_ARowForEachClaim_AndTheSumsOfAllAnswers() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom.AddDays(7),IsEnteredShortOnly=true },false);
			EraListRows eraListRows=new EraListRows(question,AnswerShort("2026-11-23",2,40,1,0,1,(MakeItem(4,"2026-11-24"),new[] { MakeShort(81,30),MakeShort(82,10,"SeveralEras") }),
				(MakeItem(3,"2026-11-23"),new[] { MakeShort(83,5,isSettled:true) })));
			CollectionAssert.AreEqual(new long[] { 83,81,82 },eraListRows.ListShort.Select(x => x.Claim.ClaimNum).ToList());
			StringAssert.StartsWith(eraListRows.SumsShort!.GetText(),"2 claims have 40.00 less together than their ERAs pay. Not counted: 1 that somebody called right as it is. Of 1 more it isn't known");
			StringAssert.Contains(eraListRows.SumsShort.GetText(),"stands in no ERA");
			EraListQuestion questionOlder=eraListRows.MakeQuestionForOlder();
			StringAssert.EndsWith(string.Join("&",questionOlder.MakeCall().Query!.Select(x => x.Key+"="+x.Value)),"&EnteredShortOnly=true&ItemsBefore=2026-11-23");
			eraListRows.AddOlder(questionOlder,AnswerShort(null,1,2.5m,0,3,1,(MakeItem(2,"2026-11-21"),new[] { MakeShort(80,2.5m,"Linked") })));
			CollectionAssert.AreEqual(new long[] { 80,83,81,82 },eraListRows.ListShort.Select(x => x.Claim.ClaimNum).ToList());
			CollectionAssert.AreEqual(new long[] { 2,3,4,4 },eraListRows.ListShort.Select(x => x.Etrans.EtransNum).ToList());
			StringAssert.StartsWith(eraListRows.SumsShort.GetText(),"3 claims have 42.50 less together than their ERAs pay. Not counted: 1 that somebody called right as it is. Not listed: 3 with less only because staff typed a "
				+"payment below 0. Of up to 2 more it isn't known");
			Assert.IsNull(eraListRows.Data.DictionaryOnNoClaim,"No column of open ERAs.");
			Assert.AreEqual("2 ERAs pay this claim; of which the money is missing isn't known",EnteredShort.GetTextKind(eraListRows.ListShort[3].Claim));
			CollectionAssert.AreEqual(new[] { false,true,false,false },eraListRows.ListShort.Select(x => x.Claim.Settled!=null).ToList());
		}

		[TestMethod]
		public void WithMoneyOnNoClaim_AnAnswerWithoutTheSumsOrTheClaims_IsRefused() {
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom,IsEnteredShortOnly=true },false);
			Assert.ThrowsExactly<ApiException>(() => new EraListRows(question,Answer(null)));
			JsonObject jsonObject=AnswerShort(null,1,30,0,0,0,(MakeItem(4,"2026-11-24"),new[] { MakeShort(81,30) }));
			jsonObject["Items"]![0]!.AsObject().Remove("EnteredShort");
			Assert.ThrowsExactly<ApiException>(() => new EraListRows(question,jsonObject));
			Assert.AreEqual("No claim in this list has less than its ERAs pay.",new EraListRows(question,AnswerShort(null,0,0,0,0,0)).SumsShort!.GetText());
			Assert.IsNull(new EraListRows(EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom },false),Answer(null)).SumsShort);
		}
		#endregion Finalized, with money on no claim

		[TestMethod]
		public void TheReport_HasItsSums() {
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom.AddDays(7) },true);
			JsonObject item=MakeItem(3,"2026-11-23",12.5m,3);
			item["Sums"]=new JsonObject { ["InsPayEst"]=50.25,["InsPayAmt"]=40,["WriteOffEst"]=10,["WriteOff"]=8.5 };
			EraData eraData=new EraListRows(question,Answer(null,item)).Data;
			Assert.AreEqual((50.25,40.0,10.0,8.5),(eraData.ListSums.Single().InsPayEst,eraData.ListSums[0].InsPayAmt,eraData.ListSums[0].WriteOffEst,eraData.ListSums[0].WriteOff));
		}

		[TestMethod]
		public void WhatIsMissing_RefusesTheAnswer() {
			EraListQuestion question=EraListQuestion.Of(new EraListFilter { DateFrom=_dateFrom,DateTo=_dateFrom.AddDays(7) },false);
			foreach(string member in new[] { "Items","ItemsNext" }) {
				JsonObject jsonObject=Answer(null,MakeItem(3,"2026-11-23"));
				jsonObject.Remove(member);
				Assert.AreEqual(ApiOperations.GetEraList.OperationId,Assert.ThrowsExactly<ApiException>(() => new EraListRows(question,jsonObject)).OperationId,member);
			}
			foreach(string member in new[] { "ClinicNums","DateTimeTrans","UnknownAmounts" }) {
				JsonObject item=MakeItem(3,"2026-11-23");
				item.Remove(member);
				Assert.ThrowsExactly<ApiException>(() => new EraListRows(question,Answer(null,item)),member);
			}
			JsonObject itemWithoutNumber=MakeItem(3,"2026-11-23");
			itemWithoutNumber["EtransNum"]=null;
			Assert.ThrowsExactly<ApiException>(() => new EraListRows(question,Answer(null,itemWithoutNumber)));
			//A status that this build does not know doesn't take the list away.
			JsonObject itemNew=MakeItem(3,"2026-11-23");
			itemNew["Status"]="Sample";
			Assert.AreEqual(X835Status.None,new EraListRows(question,Answer(null,itemNew)).Data.ListEtrans835s.Single().Status);
		}
	}
}
