// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.11, 4.12, 4.13 and section 11): the dental school through the OpenPMS API: what is sent, what the rows hold afterwards, a
// refusal, and the writers no routed save may call. Synthetic data only.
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
	public class ClinicalSchoolTests {
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Plain rows
		[TestMethod]
		public void ClassesAndCourses_Routed_AndInUse_InTheApisWords() {
			B.SchoolClass schoolClass=new B.SchoolClass { GradYear=2030,Descript="A" };
			B.SchoolClasses.InsertOrUpdate(schoolClass,isNew:true);
			B.SchoolClass schoolClassOld=schoolClass.Copy();
			schoolClass.Descript="B";
			Assert.IsTrue(HealthSaves.SaveRow(schoolClass,schoolClassOld,isNew:false));
			ClinicalKit.AssertJson("{\"Descript\":\"B\"}",_kit.GetBody());
			B.SchoolClasses.Delete(schoolClass.SchoolClassNum);
			B.SchoolCourse schoolCourse=new B.SchoolCourse { CourseID="101",Descript="A" };
			B.SchoolCourses.InsertOrUpdate(schoolCourse,isNew:true);
			schoolCourse.Descript="B";
			B.SchoolCourses.InsertOrUpdate(schoolCourse,isNew:false);
			ClinicalKit.AssertJson("{\"Descript\":\"B\"}",_kit.GetBody());
			_kit.Api.Documents["/schoolcourses/3"]=ClinicalKit.ToJson(new B.SchoolCourse { SchoolCourseNum=3 });
			_kit.Api.Serve(ApiRowTables.Get<B.SchoolCourse>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","Course already in use by 'requirements needed' table."),
				call => "/schoolcourses/3");
			StringAssert.Contains(Assert.Throws<ApiException>(() => B.SchoolCourses.Delete(3)).Message,"Course already in use by 'requirements needed' table.");
			//Its kinds are said in the program's words, the first of them as without the API; one it does not know leaves the API's sentence.
			foreach((string[] arrayKinds,string text) in new[] { (new[] { "Evaluation","EvaluationDef" },"Course is in use by evaluation forms."),(new[] { "Evaluation" },"Course is in use by evaluations."),
				(new[] { "Other" },"In use.") })
			{
				_kit.Api.Serve(ApiRowTables.Get<B.SchoolCourse>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use.",
					x => x["UsedBy"]=new JsonArray(arrayKinds.Select(y => (JsonNode?)new JsonObject { ["Kind"]=y,["Count"]=1 }).ToArray())),call => "/schoolcourses/3");
				StringAssert.Contains(Assert.Throws<Exception>(() => B.SchoolCourses.Delete(3)).Message,text);
			}
		}

		[TestMethod]
		public void RequirementsNeeded_AreOneList() {
			ApiRowTable apiRowTable=ApiRowTables.Get<B.ReqNeeded>();
			B.ReqNeeded Add(string descript) {
				B.ReqNeeded reqNeeded=new B.ReqNeeded { Descript=descript,SchoolClassNum=1,SchoolCourseNum=2 };
				reqNeeded.ReqNeededNum=_kit.Rows.Add(apiRowTable,ClinicalKit.ToJson(reqNeeded));
				return reqNeeded;
			}
			List<B.ReqNeeded> listOld=new List<B.ReqNeeded> { Add("Crown"),Add("Filling") };
			B.ReqNeeded reqNeededChanged=listOld[1].Copy();
			reqNeededChanged.Descript="Fillings";
			B.ReqNeededs.Sync(new List<B.ReqNeeded> { reqNeededChanged,new B.ReqNeeded { Descript="Cleaning",SchoolClassNum=1,SchoolCourseNum=2 } },listOld);
			CollectionAssert.AreEqual(new[] { "GET /reqneededs/All","PUT /reqneededs" },_kit.TakeRequests());
			CollectionAssert.AreEquivalent(new[] { "Fillings","Cleaning" },_kit.Rows.GetAll(apiRowTable).Select(x => (string)x["Descript"]!).ToList());
		}

		[TestMethod]
		public void AStudentsRequirement_ItsPatientDetached_AndDeleted() {
			B.ReqStudent reqStudent=new B.ReqStudent { ReqNeededNum=1,ProvNum=2,AptNum=3,PatNum=5,Descript="Crown" };
			reqStudent.ReqStudentNum=_kit.Rows.Add(ApiRowTables.Get<B.ReqStudent>(),ClinicalKit.ToJson(reqStudent));
			B.ReqStudent reqStudentOld=reqStudent.Copy();
			reqStudent.PatNum=0;
			reqStudent.InstructorNum=4;
			HealthSaves.SaveRow(reqStudent,reqStudentOld,isNew:false);
			ClinicalKit.AssertJson("{\"PatNum\":null,\"InstructorNum\":4}",_kit.GetBody());
			_kit.TakeRequests();
			B.ReqStudents.Delete(reqStudent.ReqStudentNum);
			CollectionAssert.AreEqual(new[] { "GET /reqstudents/"+reqStudent.ReqStudentNum,"DELETE /reqstudents/"+reqStudent.ReqStudentNum },_kit.TakeRequests());
		}

		[TestMethod]
		public void AnAppointmentsRequirements_AreOneSave() {
			_kit.Api.Serve(ApiOperations.SaveAppointmentRequirements,call => new JsonObject { ["Items"]=new JsonArray() });
			B.ReqStudents.SynchApt(new List<B.ReqStudent> { new B.ReqStudent { ReqStudentNum=11,ReqNeededNum=1,ProvNum=2,InstructorNum=0,AptNum=3 },
				new B.ReqStudent { ReqNeededNum=6,ProvNum=2,InstructorNum=4,AptNum=3 } },
				new List<B.ReqStudent> { new B.ReqStudent { ReqStudentNum=12 },new B.ReqStudent() },3);
			ClinicalKit.AssertJson("{\"AptNum\":3,\"Items\":[{\"InstructorNum\":0,\"ReqStudentNum\":11},{\"InstructorNum\":4,\"ProvNum\":2,\"ReqNeededNum\":6}],\"Removed\":[12]}",
				_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /reqstudents/SaveForAppointment" },_kit.TakeRequests());
		}

		[TestMethod]
		public void WhatNoRoutedSaveMayCall_StopsAndNamesItself() {
			foreach((Action action,string name) in new (Action,string)[] {
				(() => B.ReqNeededs.Insert(new B.ReqNeeded()),"ReqNeededs.Insert"),(() => B.ReqNeededs.Update(new B.ReqNeeded()),"ReqNeededs.Update"),
				(() => B.ReqNeededs.Delete(3),"ReqNeededs.Delete"),
				(() => B.GradingScales.Insert(new B.GradingScale()),"GradingScales.Insert"),(() => B.GradingScales.Update(new B.GradingScale()),"GradingScales.Update"),
				(() => B.GradingScaleItems.Insert(new B.GradingScaleItem()),"GradingScaleItems.Insert"),(() => B.GradingScaleItems.Update(new B.GradingScaleItem()),"GradingScaleItems.Update"),
				(() => B.GradingScaleItems.Delete(3),"GradingScaleItems.Delete"),(() => B.GradingScaleItems.DeleteAllByGradingScale(3),"GradingScaleItems.DeleteAllByGradingScale"),
				(() => B.EvaluationDefs.Insert(new B.EvaluationDef()),"EvaluationDefs.Insert"),(() => B.EvaluationDefs.Update(new B.EvaluationDef()),"EvaluationDefs.Update"),
				(() => B.EvaluationCriterionDefs.Insert(new B.EvaluationCriterionDef()),"EvaluationCriterionDefs.Insert"),
				(() => B.EvaluationCriterionDefs.Update(new B.EvaluationCriterionDef()),"EvaluationCriterionDefs.Update"),(() => B.EvaluationCriterionDefs.Delete(3),"EvaluationCriterionDefs.Delete"),
				(() => B.Evaluations.Insert(new B.Evaluation()),"Evaluations.Insert"),(() => B.Evaluations.Update(new B.Evaluation()),"Evaluations.Update"),
				(() => B.EvaluationCriterions.Insert(new B.EvaluationCriterion()),"EvaluationCriterions.Insert"),
				(() => B.EvaluationCriterions.Update(new B.EvaluationCriterion()),"EvaluationCriterions.Update"),(() => B.EvaluationCriterions.Delete(3),"EvaluationCriterions.Delete") })
			{
				StringAssert.StartsWith(Assert.ThrowsExactly<InvalidOperationException>(action,name).Message,name+" ");
			}
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}
		#endregion Plain rows

		#region A record with its rows
		///<summary>Stores what is sent under key 41 as the API answers it, its rows numbered from 51, as T and TRow have them.</summary>
		private void ServeWhole<T,TRow>(ApiOperation apiOperation,string field) where T:B.TableBase,new() where TRow:B.TableBase,new() {
			ApiRowTable apiRowTable=ApiRowTables.Get<T>();
			ApiRowTable apiRowTableRow=ApiRowTables.Get<TRow>();
			void Take(JsonObject jsonObject,JsonObject sent) {
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in sent.Where(x => jsonObject.ContainsKey(x.Key))) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
			}
			string path=apiRowTable.Collection+"/41/Whole";
			_kit.Api.Serve(apiOperation,call => {
				JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,new T());
				Take(jsonObject,call.Body);
				jsonObject[apiRowTable.Key]=41;
				jsonObject[field]=new JsonArray(call.Body[field]!.AsArray().Select((x,i) => {
					JsonObject jsonObjectRow=ApiRowValues.ToJson(apiRowTableRow,new TRow());
					Take(jsonObjectRow,x!.AsObject());
					jsonObjectRow[apiRowTableRow.Key]=(long?)x![apiRowTableRow.Key]??51+i;
					return (JsonNode?)jsonObjectRow;
				}).ToArray());
				_kit.Api.Documents[path]=jsonObject;
				return jsonObject.DeepClone();
			},call => (long?)call.Body[apiRowTable.Key]>0 ? path : "");
		}

		[TestMethod]
		public void AGradingScale_IsOneSave_WithItsGrades_AndHasNoneUnlessItIsAPickList() {
			ServeWhole<B.GradingScale,B.GradingScaleItem>(ApiOperations.SaveGradingScale,"Items");
			B.GradingScale gradingScale=new B.GradingScale { Description="Example",ScaleType=B.EnumScaleType.PickList };
			List<B.GradingScaleItem> listItems=new List<B.GradingScaleItem> { new B.GradingScaleItem { GradeShowing="A",GradeNumber=3.7f,Description="Good" } };
			SchoolSaves.SaveGradingScale(gradingScale,listItems,"");
			Assert.AreEqual(41,gradingScale.GradingScaleNum);
			ClinicalKit.AssertJson("{\"GradingScaleNum\":null,\"ScaleType\":\"PickList\",\"Description\":\"Example\",\"Items\":[{\"GradingScaleItemNum\":null,\"GradeShowing\":\"A\","
				+"\"GradeNumber\":3.7,\"Description\":\"Good\"}]}",_kit.GetBody());
			gradingScale=SchoolSaves.GetGradingScale(41,out listItems,out string eTag);
			Assert.AreEqual((51L,3.7f),(listItems.Single().GradingScaleItemNum,listItems.Single().GradeNumber));
			gradingScale.ScaleType=B.EnumScaleType.Percentage;
			SchoolSaves.SaveGradingScale(gradingScale,listItems,eTag);
			Assert.AreEqual(0,_kit.GetBody()["Items"]!.AsArray().Count);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => SchoolSaves.SaveGradingScale(gradingScale,listItems,eTag),"Somebody else saved it since it was opened.");
		}

		///<summary>The program's words: every kind that uses it.</summary>
		[TestMethod]
		public void AGradingScaleInUse_NamesEveryKind() {
			_kit.Api.Documents["/gradingscales/3"]=ClinicalKit.ToJson(new B.GradingScale { GradingScaleNum=3 });
			_kit.Api.Serve(ApiRowTables.Get<B.GradingScale>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use.",x => {
				x["UsedBy"]=new JsonArray(new[] { "EvaluationDef","Evaluation" }.Select(y => (JsonNode?)new JsonObject { ["Kind"]=y,["Count"]=2 }).ToArray());
				x["count"]=4;
			}),call => "/gradingscales/3");
			Assert.AreEqual("Grading scale is in use by: EvaluationDef, Evaluation",Assert.ThrowsExactly<ApplicationException>(() => B.GradingScales.Delete(3)).Message);
		}

		[TestMethod]
		public void AnEvaluationForm_IsOneSave_InTheOrderOfItsRows_AndCopied() {
			ServeWhole<B.EvaluationDef,B.EvaluationCriterionDef>(ApiOperations.SaveEvaluationDef,"Criterions");
			B.EvaluationDef evaluationDef=new B.EvaluationDef { EvalTitle="Example",SchoolCourseNum=2,GradingScaleNum=3 };
			SchoolSaves.SaveEvaluationDef(evaluationDef,new List<B.EvaluationCriterionDef> { new B.EvaluationCriterionDef { CriterionDescript="Second",GradingScaleNum=3,ItemOrder=1,MaxPointsPoss=2.5f },
				new B.EvaluationCriterionDef { CriterionDescript="First",GradingScaleNum=3 } },"");
			JsonArray jsonArray=_kit.GetBody()["Criterions"]!.AsArray();
			CollectionAssert.AreEqual(new[] { "Second","First" },jsonArray.Select(x => (string)x!["CriterionDescript"]!).ToArray());
			Assert.IsFalse(jsonArray[0]!.AsObject().ContainsKey("ItemOrder"),"The order sent is the order.");
			evaluationDef=SchoolSaves.GetEvaluationDef(41,out List<B.EvaluationCriterionDef> listRows,out _);
			Assert.AreEqual(("Example",2.5f),(evaluationDef.EvalTitle,listRows[0].MaxPointsPoss));
			_kit.TakeRequests();
			_kit.Api.Serve(ApiOperations.CopyEvaluationDef,call => new JsonObject { ["EvaluationDefNum"]=42,["Criterions"]=new JsonArray() });
			SchoolSaves.CopyEvaluationDef(41);
			CollectionAssert.AreEqual(new[] { "POST /evaluationdefs/41/Copy" },_kit.TakeRequests());
		}

		[TestMethod]
		public void AnEvaluation_IsOneSave_WithItsRows_AndTheInstructorIsTheApis() {
			ServeWhole<B.Evaluation,B.EvaluationCriterion>(ApiOperations.SaveEvaluation,"Criterions");
			B.Evaluation evaluation=new B.Evaluation { EvalTitle="Example",SchoolCourseNum=2,GradingScaleNum=3,InstructNum=4,StudentNum=5,DateEval=new DateTime(2026,3,4),
				OverallGradeNumber=3.3f,OverallGradeShowing="B" };
			SchoolSaves.SaveEvaluation(evaluation,new List<B.EvaluationCriterion> { new B.EvaluationCriterion { CriterionDescript="First",GradingScaleNum=3,GradeNumber=3.3f,GradeShowing="B",Notes="n" } },"");
			JsonObject body=_kit.GetBody();
			Assert.IsFalse(body.ContainsKey("InstructNum"));
			Assert.AreEqual(3.3,(double)body["OverallGradeNumber"]!);
			Assert.AreEqual("n",(string)body["Criterions"]![0]!["Notes"]!);
			evaluation=SchoolSaves.GetEvaluation(41,out List<B.EvaluationCriterion> listRows,out string eTag);
			listRows[0].Notes="m";
			SchoolSaves.SaveEvaluation(evaluation,listRows,eTag);
			Assert.AreEqual(51,(long)_kit.GetBody()["Criterions"]![0]!["EvaluationCriterionNum"]!);
			_kit.TakeRequests();
			_kit.Rows.Add(ApiRowTables.Get<B.Evaluation>(),ClinicalKit.ToJson(evaluation));
			long key=(long)_kit.Rows.GetAll(ApiRowTables.Get<B.Evaluation>()).Single()["EvaluationNum"]!;
			B.Evaluations.Delete(key);
			CollectionAssert.AreEqual(new[] { "GET /evaluations/"+key,"DELETE /evaluations/"+key },_kit.TakeRequests());
		}
		#endregion A record with its rows
	}
}
