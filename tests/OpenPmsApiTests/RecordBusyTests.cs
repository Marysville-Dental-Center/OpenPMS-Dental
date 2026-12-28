// A record that another save holds (409 record_busy; docs/specs/openpms-api-mode.md, 3.3): nothing was written, and the same request is sent again with its key.
// Synthetic data only. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class RecordBusyTests {
		private const string TEXT="Someone else is saving this right now. Nothing was saved. Please try again.";

		private static B.RxPat MakeRx() {
			return new B.RxPat { PatNum=5,RxDate=new DateTime(2026,3,4),Drug="Example 500 mg",Sig="1 daily",Disp="10",Refills="0",ProvNum=3,PharmacyNum=2 };
		}

		private static List<string> GetKeys(FakeApiServer fakeApiServer) {
			return fakeApiServer.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).ToList();
		}

		private static void ServeCreate(ClinicalKit clinicalKit,List<string> listDrugs) {
			clinicalKit.Api.Serve(ApiRowTables.Get<B.RxPat>().Create!,call => {
				listDrugs.Add((string)call.Body["Drug"]!);
				B.RxPat rxPat=MakeRx();
				rxPat.RxNum=50+listDrugs.Count;
				return ClinicalKit.ToJson(rxPat);
			});
		}

		private static void Refuse(ClinicalKit clinicalKit) {
			clinicalKit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"record_busy","The record is being written");
		}

		[TestMethod]
		public void OneSave_SaysThatNothingWasSaved_AndGoesAgainWithTheSameKey() {
			using ClinicalKit clinicalKit=new ClinicalKit();
			List<string> listDrugs=new List<string>();
			ServeCreate(clinicalKit,listDrugs);
			B.RxPat rxPat=MakeRx();
			Refuse(clinicalKit);
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => PrescriptionSaves.Insert(rxPat,0));
			Assert.AreEqual((TEXT,"",true),(apiException.Message,apiException.UserDetail,apiException.IsRecordBusy));
			Assert.IsFalse(apiException.IsMaybeSaved || apiException.IsMaybeDone);
			Assert.AreEqual(1,GetKeys(clinicalKit.Server).Count,"Not sent again by itself: staff would wait once more.");
			Assert.AreEqual(("Example 500 mg",0L),(rxPat.Drug,rxPat.RxNum));
			PrescriptionSaves.Insert(rxPat,0);
			Assert.AreEqual(1,GetKeys(clinicalKit.Server).Distinct().Count());
			CollectionAssert.AreEqual(new[] { "Example 500 mg" },listDrugs);
		}

		///<summary>The API takes one key for one request, and refuses another request with it.</summary>
		[TestMethod]
		public void OneSave_ChangedAfterwards_GetsANewKey() {
			using ClinicalKit clinicalKit=new ClinicalKit();
			List<string> listDrugs=new List<string>();
			ServeCreate(clinicalKit,listDrugs);
			B.RxPat rxPat=MakeRx();
			Refuse(clinicalKit);
			Assert.ThrowsExactly<ApiException>(() => PrescriptionSaves.Insert(rxPat,0));
			rxPat.Drug="Example 250 mg";
			PrescriptionSaves.Insert(rxPat,0);
			Assert.AreEqual(2,GetKeys(clinicalKit.Server).Distinct().Count());
			CollectionAssert.AreEqual(new[] { "Example 250 mg" },listDrugs);
		}

		///<summary>An earlier try got no answer, so it may have been done: its key stays with the save whatever is answered after it.</summary>
		[TestMethod]
		public void OneSave_AfterATryWithoutAnAnswer_KeepsItsKey_AlsoWhenItWasChanged() {
			using ClinicalKit clinicalKit=new ClinicalKit();
			List<string> listDrugs=new List<string>();
			ServeCreate(clinicalKit,listDrugs);
			B.RxPat rxPat=MakeRx();
			clinicalKit.Api.CountAnswersToLose=2;//with the transport's own second try
			Assert.Throws<ApiException>(() => PrescriptionSaves.Insert(rxPat,0));
			rxPat.Drug="Example 250 mg";
			Assert.Throws<ApiException>(() => PrescriptionSaves.Insert(rxPat,0));
			Assert.AreEqual(1,GetKeys(clinicalKit.Server).Distinct().Count());
			CollectionAssert.AreEqual(new[] { "Example 500 mg" },listDrugs,"Once.");
		}

		[TestMethod]
		public void AKeptSave_IsMaybeDone_OnlyWhenATryGotNoAnswer() {
			using ClinicalKit clinicalKit=new ClinicalKit();
			ApiSession apiSession=ClinicalCalls.GetSession();
			ApiKeptSaves apiKeptSaves=apiSession.KeptSaves;
			ApiOperation apiOperation=ApiRowTables.Get<B.RxPat>().Create!;
			ServeCreate(clinicalKit,new List<string>());
			object saved=new List<int>();
			ApiKeptSave apiKeptSave=new ApiKeptSave("x","",new JsonObject { ["PatNum"]=5,["Drug"]="Example" });
			void Send() {
				ApiKeptSaves.Send<JsonObject>(apiSession,saved,apiKeptSave,new ApiCall(apiOperation) { Body=apiKeptSave.Body });
			}
			for(int i=0;i<2;i++) {
				Refuse(clinicalKit);
				Assert.ThrowsExactly<ApiException>(Send);
				Assert.IsFalse(apiKeptSaves.IsMaybeDone(saved));
			}
			clinicalKit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"unavailable","The server is starting.");
			Assert.ThrowsExactly<ApiException>(Send);
			Assert.IsTrue(apiKeptSaves.IsMaybeDone(saved));
			Refuse(clinicalKit);
			Assert.ThrowsExactly<ApiException>(Send);
			Assert.IsTrue(apiKeptSaves.IsMaybeDone(saved),"The try before may have been done.");
			Assert.AreEqual(1,GetKeys(clinicalKit.Server).Distinct().Count());
		}

		///<summary>A click on several procedures of one patient: the others would have to wait for the same save, each as long.</summary>
		[TestMethod]
		public void SeveralAtOnce_AreNotSentOneByOne_AndNothingIsEntered() {
			using ProceduresApiKit proceduresApiKit=new ProceduresApiKit();
			proceduresApiKit.ServeCreate(call => throw ProceduresApiKit.Refused(409,"record_busy","The patient is being saved."));
			List<B.Procedure> listProcedures=new[] { "3","14" }.Select(x => ProceduresApiKit.MakeProcedure(ProcedureSaves.PROCNUM_UNSAVED,y => { y.ToothNum=x; y.ProcStatus=B.ProcStat.TP; })).ToList();
			ApiException apiException=Assert.ThrowsExactly<ApiException>(() => ProcedureSaves.EnterClick(5,listProcedures,null,x => null,(x,procedure) => null));
			Assert.AreEqual(TEXT,ProcedureCalls.GetUserText(apiException));
			Assert.AreEqual(1,proceduresApiKit.Server.GetRequests().Count);
		}

		///<summary>What is sent again by itself after a 503 is after this too; a claim batch, of which an earlier try may have been taken, keeps the API's own words.</summary>
		[TestMethod]
		public void WhatWaitsForAServer_WaitsForARecord() {
			ApiException apiException=new ApiException("fileCapture",409,ApiException.CodeRecordBusy,"",TEXT);
			Assert.IsTrue(OpenPmsDentalBusiness.Api.ImagesArea.CaptureSaves.IsToWait(apiException));
			Assert.IsTrue(B.ClaimsOutsideRouted.IsRetryable(apiException));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.SecurityArea.SecurityCalls.IsRefusedForGood(apiException));
			Assert.IsFalse(OpenPmsDentalBusiness.Api.ImagesArea.CaptureSaves.IsToWait(new ApiException("fileCapture",409,"capture_deleted","","Deleted.")));
		}

		[TestMethod]
		public void ChangedMeanwhile_StaysThat() {
			using ClinicalKit clinicalKit=new ClinicalKit();
			ServeCreate(clinicalKit,new List<string>());
			clinicalKit.Api.RefusalNext=new FakeSetupListsApi.Refusal(412,"precondition_failed","It changed.");
			ApiException apiException=Assert.Throws<ApiException>(() => PrescriptionSaves.Insert(MakeRx(),0));
			Assert.IsInstanceOfType(apiException,typeof(ApiPreconditionFailedException));
			Assert.IsFalse(apiException.IsRecordBusy);
		}
	}
}
