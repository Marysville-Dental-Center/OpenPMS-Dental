// READS-EHR, part 2 (docs/port-notes/READS-EHR.md): Lab Orders from the database and through the stand-in of the API: the same rows, from one question, and the order that another is a part of, whole. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using EhrLab=OpenPmsDentalBusiness.EhrLab;
using EhrLabResult=OpenPmsDentalBusiness.EhrLabResult;
using Patient=OpenPmsDentalBusiness.Patient;
using ReminderRule=OpenPmsDentalBusiness.ReminderRule;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class EhrLabWindowTests {
		private const string ORDERS="/api/v1/ehrlabs";
		private const string ROOT="2.16.840.1.99.1";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static EhrLab _ehrLabParent=null!;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Clinical,isApi) {
			}
		}

		#region The practice
		private static EhrLab AddLab(string number,string test,string result,int countResults) {
			EhrLab ehrLab=new EhrLab { PatNum=_patient.PatNum,PlacerOrderNum=number,PlacerOrderUniversalID=ROOT,FillerOrderNum="F"+number,FillerOrderUniversalID=ROOT+".2",UsiText=test,ResultDateTime=result };
			ehrLab.EhrLabNum=Crud.EhrLabCrud.Insert(ehrLab);
			for(int i=0;i<countResults;i++) {
				Crud.EhrLabResultCrud.Insert(new EhrLabResult { EhrLabNum=ehrLab.EhrLabNum,SetIdOBX=i+1,ObservationIdentifierText="Sample "+i });
			}
			return ehrLab;
		}

		[ClassInitialize]
		public static void ClassInitialize(TestContext testContext) {
			_skipReason=ScratchDb.GetSkipReason();
			if(_skipReason!=null) {
				return;
			}
			if(!Prefs.DictIsNull()) {
				Prefs.ClearCache();//the tests without a database may have filled it with a few values
			}
			_folderTemp=Directory.CreateTempSubdirectory("OpmsEhrLabs").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Alder",FName="Pat",PatStatus=PatientStatus.Patient,PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_ehrLabParent=AddLab("P-1","Sample panel","20260621093000-0500",2);
			AddLab("P-2","Sample without results","20260622",0);
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Security.CurUser=null;
		}

		[TestInitialize]
		public void TestInitialize() {
			if(_skipReason!=null) {
				Assert.Inconclusive(_skipReason);
			}
		}

		///<summary>By the specification, from the same tables.</summary>
		private static JsonObject MakeOrders(Dictionary<string,string> dictQuery) {
			string? number=dictQuery.GetValueOrDefault("OrderNumber");
			List<EhrLab> listEhrLabs=Crud.EhrLabCrud.SelectMany("SELECT * FROM ehrlab ORDER BY EhrLabNum").FindAll(x => (!dictQuery.ContainsKey("PatNum") || x.PatNum.ToString()==dictQuery["PatNum"])
				&& (number==null || (x.PlacerOrderNum==number && x.PlacerOrderUniversalID==dictQuery["OrderUniversalID"])));
			return ListsPractice.MakePage(dictQuery,listEhrLabs.ConvertAll(x => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<EhrLab>(),x);
				jsonObject["ResultCount"]=Crud.EhrLabResultCrud.SelectMany("SELECT * FROM ehrlabresult WHERE EhrLabNum="+POut.Long(x.EhrLabNum)).Count;
				return jsonObject;
			}));
		}
		#endregion The practice

		[TestMethod]
		public void TheList_IsTheSame_FromOneQuestion() {
			(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormEhrLabOrders { PatCur=_patient },"FormEhrLabOrders_Load","gridMain","FillGrid",_ => { },ORDERS,MakeOrders);
			Assert.AreEqual(2,listRows.Count);
			StringAssert.EndsWith(listRows[0],"|P-1|FP-1|Sample panel|2");
			StringAssert.EndsWith(listRows[1],"|P-2|FP-2|Sample without results|0");
			Assert.AreEqual("/ehrlabs?PatNum="+_patient.PatNum+"&Limit=1000&Offset=0",asked);
		}

		[TestMethod]
		public void AnAnswerWithoutTheNumberOfResults_IsRefused() {
			using Rig rig=new Rig(isApi:true);
			JsonObject jsonObject=MakeOrders(new Dictionary<string,string>());
			Assert.AreEqual(2,EhrLabReads.ReadOrders(jsonObject).Count);
			((JsonObject)jsonObject["Items"]![0]!).Remove("ResultCount");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => EhrLabReads.ReadOrders(jsonObject)).Code);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => EhrLabReads.ReadOrders(new JsonObject { ["Items"]="none" })).Code);
		}

		///<summary>The parent is shown to look at only, so the window doesn't read it again by itself: it has to come with its results.</summary>
		[TestMethod]
		public void TheOrderThatAnotherIsAPartOf_ComesWhole() {
			EhrLab ehrLab=new EhrLab { ParentPlacerOrderNum="P-1",ParentPlacerOrderUniversalID=ROOT };
			using(Rig rigDirect=new Rig(isApi:false)) {
				Assert.AreEqual(2,EhrLabs.GetParent(ehrLab).ListEhrLabResults.Count);
			}
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORDERS]=MakeOrders;
			rig.Practice.DictLists[ORDERS+"/"+_ehrLabParent.EhrLabNum+"/Whole"]=_ => {
				JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<EhrLab>(),_ehrLabParent);
				jsonObject["Results"]=new JsonArray(new JsonObject { ["EhrLabResultNum"]=1,["EhrLabNum"]=_ehrLabParent.EhrLabNum,["ObservationIdentifierText"]="Sample 0" },
					new JsonObject { ["EhrLabResultNum"]=2,["EhrLabNum"]=_ehrLabParent.EhrLabNum,["ObservationIdentifierText"]="Sample 1" });
				return jsonObject;
			};
			EhrLab ehrLabParent=EhrLabs.GetParent(ehrLab);
			Assert.AreEqual("Sample 0,Sample 1",string.Join(",",ehrLabParent.ListEhrLabResults.Select(x => x.ObservationIdentifierText)));
			Assert.AreEqual(0,ehrLabParent.ListEhrLabNotes.Count+ehrLabParent.ListEhrLabSpecimens.Count);
			Assert.AreEqual("/ehrlabs?OrderNumber=P-1&OrderUniversalID="+ROOT+"&Limit=1000\n/ehrlabs/"+_ehrLabParent.EhrLabNum+"/Whole",rig.TakeAsked());
			Assert.IsNull(EhrLabs.GetParent(new EhrLab()));
			Assert.AreEqual("",rig.TakeAsked());
		}

		///<summary>Which rules apply is the service's word.</summary>
		[TestMethod]
		public void TheRemindersOfAPatient_AreOneQuestion() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists["/api/v1/reminderrules/ForPatient"]=x => ListsPractice.MakePage(x,new List<JsonObject> { ApiRowValues.ToJson(ApiRowTables.Get<ReminderRule>(),
				new ReminderRule { ReminderRuleNum=3,ReminderCriterion=EhrCriterion.Age,CriterionValue=">65",Message="Sample reminder" }) });
			ReminderRule reminderRule=ReminderRules.GetRemindersForPatient(_patient).Single();
			Assert.AreEqual("3 Age >65 Sample reminder",reminderRule.ReminderRuleNum+" "+reminderRule.ReminderCriterion+" "+reminderRule.CriterionValue+" "+reminderRule.Message);
			Assert.AreEqual("/reminderrules/ForPatient?PatNum="+_patient.PatNum,rig.TakeAsked());
		}
	}
}
