// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 11): perio exams through the OpenPMS API: the readings charted since the last save in one request, and what
// becomes of them when another user changed the exam.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalPerioTests {
		private static readonly DateTime _dateTimeEdit=new DateTime(2026,3,4,9,30,15);
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		private static B.PerioExam MakeExam() {
			return new B.PerioExam { PerioExamNum=31,PatNum=5,ProvNum=3,ExamDate=new DateTime(2026,3,4),Note="",DateTMeasureEdit=_dateTimeEdit };
		}

		private static JsonObject MakeWhole(B.PerioExam perioExam,params B.PerioMeasure[] arrayPerioMeasures) {
			JsonObject jsonObject=ClinicalKit.ToJson(perioExam);
			jsonObject["Measures"]=new JsonArray(arrayPerioMeasures.Select(x => (JsonNode)new JsonObject { ["SequenceType"]=x.SequenceType.ToString(),["IntTooth"]=x.IntTooth,
				["ToothValue"]=x.ToothValue,["MBvalue"]=x.MBvalue,["Bvalue"]=x.Bvalue,["DBvalue"]=x.DBvalue,["MLvalue"]=x.MLvalue,["Lvalue"]=x.Lvalue,["DLvalue"]=x.DLvalue }).ToArray());
			jsonObject["SkippedTeeth"]=new JsonArray(1);
			return jsonObject;
		}

		private static B.PerioMeasure MakeMeasure(B.PerioSequenceType perioSequenceType,int intTooth,int value) {
			return new B.PerioMeasure { SequenceType=perioSequenceType,IntTooth=intTooth,ToothValue=perioSequenceType==B.PerioSequenceType.Mobility ? value : -1,
				MBvalue=perioSequenceType==B.PerioSequenceType.Mobility ? -1 : value,Bvalue=-1,DBvalue=-1,MLvalue=-1,Lvalue=-1,DLvalue=-1 };
		}

		private static List<B.PerioMeasure> MakeOne() {
			return new List<B.PerioMeasure> { MakeMeasure(B.PerioSequenceType.Probing,3,4) };
		}

		private void ServeSave() {
			_kit.Api.Serve(ApiOperations.SavePerioExam,call => {
				B.PerioExam perioExam=MakeExam();
				perioExam.DateTMeasureEdit=_dateTimeEdit.AddMinutes(1);
				_kit.Store(perioExam);
				return MakeWhole(perioExam);
			},call => "/perioexams/31");
		}

		[TestMethod]
		public void ReadingsSinceTheLastSave_AreOneRequest_AndMoveTheExamsTime() {
			_kit.Store(MakeExam());
			ServeSave();
			B.PerioExam perioExam=MakeExam();
			Assert.IsTrue(PerioSaves.TrySaveReadings(perioExam,new List<B.PerioMeasure> { MakeMeasure(B.PerioSequenceType.Probing,3,4),MakeMeasure(B.PerioSequenceType.GingMargin,3,104),
				MakeMeasure(B.PerioSequenceType.Mobility,8,-1) }));
			JsonArray jsonArray=_kit.GetBody()["Measures"]!.AsArray();
			CollectionAssert.AreEqual(new[] { "Probing 3 4","GingMargin 3 104","Mobility 8 -1" },jsonArray.Select(x => x!["SequenceType"]+" "+x["IntTooth"]+" "+x["MBvalue"]).ToList());
			CollectionAssert.AreEqual(new[] { "GET /perioexams/31","PUT /perioexams/31/Measures" },_kit.TakeRequests());
			Assert.AreEqual(_dateTimeEdit.AddMinutes(1),perioExam.DateTMeasureEdit);
			Assert.IsTrue(PerioSaves.TrySaveReadings(perioExam,MakeOne()),"The next save goes on from it.");
		}

		[TestMethod]
		public void AnotherUserChangedOrDeletedTheExam_NothingIsStored_AndTheCallerIsTold() {
			B.PerioExam perioExamTheirs=MakeExam();
			perioExamTheirs.DateTMeasureEdit=_dateTimeEdit.AddSeconds(5);
			_kit.Store(perioExamTheirs);
			ServeSave();
			Assert.IsFalse(PerioSaves.TrySaveReadings(MakeExam(),MakeOne()),"changed before");
			CollectionAssert.AreEqual(new[] { "GET /perioexams/31" },_kit.TakeRequests());
			_kit.Store(MakeExam());
			_kit.Api.ActionBeforeWrite=() => _kit.Store(perioExamTheirs);
			Assert.IsFalse(PerioSaves.TrySaveReadings(MakeExam(),MakeOne()),"changed between the read and the save");
			_kit.Api.Documents.Remove("/perioexams/31");
			Assert.IsFalse(PerioSaves.TrySaveReadings(MakeExam(),MakeOne()),"deleted");
		}

		[TestMethod]
		public void ALostAnswer_IsNotAnotherUsersChange() {
			_kit.Store(MakeExam());
			ServeSave();
			B.PerioExam perioExam=MakeExam();
			_kit.Api.CountAnswersToLose=1;
			try {
				Assert.IsTrue(PerioSaves.TrySaveReadings(perioExam,MakeOne()));
			}
			catch(ApiException) {//the transport may have sent it again by itself
				List<B.PerioMeasure> listPerioMeasures=MakeOne();
				listPerioMeasures.Add(MakeMeasure(B.PerioSequenceType.Probing,5,6));//charted since
				Assert.IsTrue(PerioSaves.TrySaveReadings(perioExam,listPerioMeasures));
				Assert.AreEqual(2,_kit.GetBody()["Measures"]!.AsArray().Count);
			}
			Assert.AreEqual(_dateTimeEdit.AddMinutes(1),perioExam.DateTMeasureEdit);
		}

		[TestMethod]
		public void AnotherUserChangedTheNote_IsNoReasonForANewExam() {
			B.PerioExam perioExamTheirs=MakeExam();
			perioExamTheirs.Note="Bleeding";
			_kit.Store(perioExamTheirs);
			ServeSave();
			Assert.IsTrue(PerioSaves.TrySaveReadings(MakeExam(),MakeOne()));
		}

		[TestMethod]
		public void RefusedByTheDateLimit_IsNotANewExam() {
			_kit.Store(MakeExam());
			ServeSave();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized for Perio Edit");
			B.PerioExam perioExam=MakeExam();
			Assert.ThrowsExactly<ApiForbiddenException>(() => PerioSaves.TrySaveReadings(perioExam,MakeOne()));
			Assert.AreEqual(_dateTimeEdit,perioExam.DateTMeasureEdit);
		}

		[TestMethod]
		public void SavedAsANewExam_WithEverythingShown_AndOnlyOnceAfterALostAnswer() {
			int countMade=0;
			_kit.Api.Serve(ApiOperations.CreatePerioExam,call => {
				countMade++;
				B.PerioExam perioExamMade=MakeExam();
				perioExamMade.PerioExamNum=32;
				return MakeWhole(perioExamMade,MakeMeasure(B.PerioSequenceType.Probing,3,4));
			});
			B.PerioExam perioExamShown=MakeExam();
			B.PerioExam perioExamNew=perioExamShown.Copy();
			List<B.PerioMeasure> listStored;
			_kit.Api.CountAnswersToLose=1;
			try {
				listStored=PerioSaves.Create(perioExamShown,perioExamNew,PerioSaves.KindNew,new List<int> { 16,1,1 },MakeOne());
			}
			catch(ApiException) {//the transport may have sent it again by itself
				listStored=PerioSaves.Create(perioExamShown,perioExamNew,PerioSaves.KindNew,new List<int> { 16,1,1 },MakeOne());
			}
			Assert.AreEqual(1,countMade);
			Assert.AreEqual(32,perioExamNew.PerioExamNum);
			Assert.AreEqual("4 on 3 of 32",listStored[0].MBvalue+" on "+listStored[0].IntTooth+" of "+listStored[0].PerioExamNum);
			JsonObject body=_kit.GetBody();
			ClinicalKit.AssertJson("[1,16]",body["SkippedTeeth"]);
			Assert.AreEqual("2026-03-04",(string)body["ExamDate"]!);
			Assert.AreEqual("New",(string)body["Kind"]!);
		}

		[TestMethod]
		public void CopyPrevious_NamesTheExam_AndSkippedTeethAreOneSave() {
			_kit.Api.Serve(ApiOperations.CreatePerioExam,call => MakeWhole(MakeExam()));
			B.PerioExam perioExamNew=new B.PerioExam { PatNum=5,ExamDate=new DateTime(2026,3,4) };
			PerioSaves.Create(new object(),perioExamNew,PerioSaves.KindCopy,new List<int>(),perioExamNumCopied:30);
			Assert.AreEqual(30,(long)_kit.GetBody()["CopyFrom"]!);
			Assert.AreEqual(MakeExam().Note??"",perioExamNew.Note,"The window lists it at once: without a text Add ended with an error.");
			Assert.IsFalse(_kit.GetBody().ContainsKey("Measures"));
			_kit.Store(MakeExam());
			_kit.Api.Serve(ApiOperations.SetPerioExamSkippedTeeth,call => MakeWhole(MakeExam()),call => "/perioexams/31");
			_kit.TakeRequests();
			B.PerioMeasures.SetSkipped(31,new List<int> { 5,2 });
			ClinicalKit.AssertJson("{\"ToothNums\":[2,5]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "GET /perioexams/31","PUT /perioexams/31/SkippedTeeth" },_kit.TakeRequests());
		}

		///<summary>The exam with these skipped teeth, in the patient's chart; another note for each, so that it has another ETag.</summary>
		private void StoreSkipped(params int[] arrayTeeth) {
			B.PerioExam perioExam=MakeExam();
			perioExam.Note=string.Join(" ",arrayTeeth);
			_kit.Store(perioExam);
			JsonObject jsonObjectExam=MakeWhole(perioExam);
			jsonObjectExam["SkippedTeeth"]=new JsonArray(arrayTeeth.Select(x => (JsonNode)x).ToArray());
			jsonObjectExam["ETag"]=FakeSetupListsApi.ETagOf(_kit.Api.Documents["/perioexams/31"]);
			_kit.Api.Documents["/patients/5/PerioChart"]=new JsonObject { ["PatNum"]=5,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(5) },["CrownTeeth"]=new JsonArray(),["ImplantTeeth"]=new JsonArray(),["MissingTeeth"]=new JsonArray(),["Exams"]=new JsonArray(jsonObjectExam) };
		}

		///<summary>All skipped teeth of the exam were sent as the window had them: one that somebody else had marked meanwhile was no longer skipped, and one that they had unmarked was again.</summary>
		[TestMethod]
		public void SkippedTeeth_OnlyWhatWasChangedHere_IsChanged() {
			_kit.Api.Serve(ApiOperations.SetPerioExamSkippedTeeth,call => {
				StoreSkipped(call.Body["ToothNums"]!.AsArray().Select(x => (int)x!).ToArray());
				return _kit.Api.Documents["/patients/5/PerioChart"]["Exams"]![0]!.DeepClone();
			},call => "/perioexams/31");
			StoreSkipped(1,9);//the window has 1 and 16: 9 was marked and 16 unmarked since
			CollectionAssert.AreEqual(new[] { 5,9 },B.PerioMeasures.ChangeSkipped(31,5,new List<int> { 16,5 },new List<int> { 1,16 }));
			ClinicalKit.AssertJson("{\"ToothNums\":[5,9]}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "GET /patients/5/PerioChart","PUT /perioexams/31/SkippedTeeth" },_kit.TakeRequests());
			//Somebody else did the same already
			CollectionAssert.AreEqual(new[] { 5,9 },B.PerioMeasures.ChangeSkipped(31,5,new List<int> { 5 },new List<int> { 1 }));
			CollectionAssert.AreEqual(new[] { "GET /patients/5/PerioChart" },_kit.TakeRequests());
			//Changed between the read and the save
			_kit.Api.ActionBeforeWrite=() => StoreSkipped(5,9,30);
			CollectionAssert.AreEqual(new[] { 5,9,12,30 },B.PerioMeasures.ChangeSkipped(31,5,new List<int> { 5,9,12 },new List<int> { 5,9 }));
			Assert.AreEqual(4,_kit.TakeRequests().Count);
			//Deleted
			_kit.Api.Documents["/patients/5/PerioChart"]["Exams"]=new JsonArray();
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.PerioMeasures.ChangeSkipped(31,5,new List<int> { 5 },new List<int>()));
		}

		[TestMethod]
		public void TheNote_IsSavedBesideWhatAnotherUserChanged() {
			B.PerioExam perioExamTheirs=MakeExam();
			perioExamTheirs.ProvNum=4;
			_kit.Store(perioExamTheirs);
			_kit.ServeRow<B.PerioExam>(ApiRowTables.Get<B.PerioExam>().Update!);
			B.PerioExam perioExam=MakeExam();
			Assert.IsFalse(B.PerioExams.Update(perioExam,MakeExam()));
			perioExam.Note="Bleeding";
			Assert.IsTrue(B.PerioExams.Update(perioExam,MakeExam()));
			ClinicalKit.AssertJson("{\"Note\":\"Bleeding\"}",_kit.GetBody());
			Assert.AreEqual(4,(long)_kit.Api.Documents["/perioexams/31"]["ProvNum"]!);
			perioExam.Note="Pus";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => B.PerioExams.Update(perioExam,MakeExam()),"the same note was changed");
		}

		[TestMethod]
		public void DeletingAnExam_IsOneCall() {
			_kit.Store(MakeExam());
			_kit.Api.Serve(ApiRowTables.Get<B.PerioExam>().Delete!,call => null,call => "/perioexams/31");
			B.PerioExams.Delete(MakeExam());
			CollectionAssert.AreEqual(new[] { "GET /perioexams/31","DELETE /perioexams/31" },_kit.TakeRequests());
		}
	}
}
