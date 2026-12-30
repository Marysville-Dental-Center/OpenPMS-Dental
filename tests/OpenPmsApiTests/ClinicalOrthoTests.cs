// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, section 11): the tooth chart's marks, the orthodontic chart with its hardware, and Database Maintenance's checks
// through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalOrthoTests {
		private static readonly List<B.DisplayField> _listDisplayFields=new List<B.DisplayField> { new B.DisplayField { Description="Wire",InternalName="" },
			new B.DisplayField { Description="Elastics",InternalName="" },new B.DisplayField { Description="Signature",InternalName="Signature" } };
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Tooth marks
		private void ServeMarks() {
			_kit.Api.Serve(ApiOperations.SetToothMarks,call => new JsonObject { ["Items"]=new JsonArray() });
		}

		private static List<string> ToChanges(JsonObject body) {
			return body["Changes"]!.AsArray().Select(x => x!["Do"]+" "+x["InitialType"]+" "+x["ToothNum"]+" "+x["Movement"]).ToList();
		}

		[TestMethod]
		public void OneClick_IsOneRequest_ClearedFirst() {
			ServeMarks();
			ToothSaves.Run(5,() => {//Mixed
				B.ToothInitials.ClearAllValuesForType(5,B.ToothInitialType.Primary);
				B.ToothInitials.SetValueQuick(5,"1",B.ToothInitialType.Primary,0);
				B.ToothInitials.SetValueQuick(5,"2",B.ToothInitialType.Primary,0);
			});
			ClinicalKit.AssertJson("[\"Primary\"]",_kit.GetBody()["ClearTypes"]);
			CollectionAssert.AreEqual(new[] { "Set Primary 1 ","Set Primary 2 " },ToChanges(_kit.GetBody()));
			CollectionAssert.AreEqual(new[] { "POST /toothinitials/SetMarks" },_kit.TakeRequests());
		}

		///<summary>READS-SETUP: a tooth that was dictated as missing is said to be so with its mark, and the API writes the one line of it. For a server that doesn't take that, the line is the program's.</summary>
		[TestMethod]
		public void AMissingTooth_ThatWasDictated_IsSaidToBe_AndHasOneLine() {
			ServeMarks();
			Assert.IsTrue(ToothSaves.SetMissingDictated(5,"14"));
			Assert.AreEqual(true,(bool)_kit.GetBody()["IsDictated"]!);
			CollectionAssert.AreEqual(new[] { "Set Missing 14 " },ToChanges(_kit.GetBody()));
			CollectionAssert.AreEqual(new[] { "POST /toothinitials/SetMarks" },_kit.TakeRequests());
			OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=() => false;
			try {
				Assert.IsFalse(ToothSaves.SetMissingDictated(5,"14"));
			}
			finally {
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailMembers.FuncAreTakenOverride=null;
			}
			Assert.IsFalse(_kit.GetBody().ContainsKey("IsDictated"));
			CollectionAssert.AreEqual(new[] { "Set Missing 14 " },ToChanges(_kit.GetBody()));
			string source=ApiAreaTests.ReadSource("OpenPmsDentalBusiness","Speech","Charting","ObservationSaver.cs");
			Assert.AreEqual(2,source.Split("isLineTheApis=Api.Clinical.ToothSaves.SetMissingDictated(").Length-1,"The tooth itself, and the one under an implant or a pontic.");
			StringAssert.Contains(source,"if(isLineTheApis || (procNum>0 && ProceduresArea.IsOn())) {");
			Assert.IsFalse(source.Contains("ToothInitials.SetValue("));
		}

		[TestMethod]
		public void Movements_SetAddedAndCleared_WithNoRead() {
			ServeMarks();
			ToothSaves.Run(5,() => {
				B.ToothInitials.SetValue(5,"8",B.ToothInitialType.ShiftM,2.5f);
				B.ToothInitials.AddMovement(new List<B.ToothInitial>(),5,"8",B.ToothInitialType.Rotate,-20);
				B.ToothInitials.ClearValue(5,"9",B.ToothInitialType.TipB);
			});
			CollectionAssert.AreEqual(new[] { "Set ShiftM 8 2.5","Add Rotate 8 -20","Clear TipB 9 " },ToChanges(_kit.GetBody()));
			_kit.TakeRequests();
			B.ToothInitials.SetValue(5,"14",B.ToothInitialType.Missing);//a dictated missing tooth
			CollectionAssert.AreEqual(new[] { "Set Missing 14 " },ToChanges(_kit.GetBody()));
			ToothSaves.Run(5,() => { });
			Assert.AreEqual(1,_kit.TakeRequests().Count,"Nothing marked: nothing is sent.");
		}

		[TestMethod]
		public void AClickThatFailsHalfWay_SendsNothing() {
			ServeMarks();
			Assert.ThrowsExactly<FormatException>(() => ToothSaves.Run(5,() => {
				B.ToothInitials.SetValue(5,"8",B.ToothInitialType.Missing);
				throw new FormatException();
			}));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void DrawingsAndTexts_ArePlainRows() {
			B.ToothInitial toothInitial=new B.ToothInitial { PatNum=5,InitialType=B.ToothInitialType.Drawing,DrawingSegment="45,68;48,70",ColorDraw=Color.Red };
			B.ToothInitials.Insert(toothInitial);
			Assert.AreEqual("Drawing",(string)_kit.GetBody()["InitialType"]!);
			B.ToothInitial toothInitialOld=toothInitial.Copy();
			toothInitial.ColorDraw=Color.Blue;
			B.ToothInitials.Update(toothInitial,toothInitialOld);
			CollectionAssert.AreEqual(new[] { "ColorDraw" },_kit.GetBody().Select(x => x.Key).ToList());
			B.ToothInitials.Delete(toothInitial);
			Assert.IsNull(_kit.Rows.Get(ApiRowTables.Get<B.ToothInitial>(),toothInitial.ToothInitialNum));
		}
		#endregion Tooth marks

		#region Orthodontic chart
		private static B.OrthoChartRow MakeRow(long orthoChartRowNum,DateTime dateTime,params (string name,string value)[] arrayCells) {
			return new B.OrthoChartRow { OrthoChartRowNum=orthoChartRowNum,PatNum=5,DateTimeService=dateTime,ProvNum=3,UserNum=7,Signature="",
				ListOrthoCharts=arrayCells.Select(x => new B.OrthoChart { OrthoChartRowNum=orthoChartRowNum,PatNum=5,FieldName=x.name,FieldValue=x.value }).ToList() };
		}

		private JsonObject SaveChart(List<B.OrthoChartRow> listNow,List<B.OrthoChartRow> listLoaded,bool isTakenOver=false) {
			_kit.Api.Serve(ApiOperations.SaveOrthoChart,call => new JsonObject { ["PatNum"]=5,["Rows"]=new JsonArray() });
			OrthoSaves.SaveChart(new object(),5,listNow,listLoaded,_listDisplayFields,isTakenOver);
			return _kit.GetBody();
		}

		[TestMethod]
		public void OnlyTheCellsThatChanged_OfColumnsThereAreNow() {
			List<B.OrthoChartRow> listLoaded=new List<B.OrthoChartRow> { MakeRow(1,new DateTime(2026,1,5),("Wire","14 NiTi"),("Elastics","Class II"),("Gone","old")),
				MakeRow(2,new DateTime(2026,2,5),("Wire","16 NiTi")),MakeRow(3,new DateTime(2026,3,5),("Wire","18")) };
			List<B.OrthoChartRow> listNow=OrthoSaves.CopyRows(listLoaded);
			listNow[0].ListOrthoCharts[0].FieldValue="16 SS";
			listNow[0].ListOrthoCharts.RemoveAll(x => x.FieldName!="Wire");//Delete, of a tab's columns
			listNow.RemoveAt(2);
			JsonObject body=SaveChart(listNow,listLoaded);
			ClinicalKit.AssertJson("[3]",body["DeletedRows"]);
			Assert.AreEqual(1,body["Rows"]!.AsArray().Count);
			CollectionAssert.AreEqual(new[] { "Wire=16 SS","Elastics=" },body["Rows"]![0]!["Cells"]!.AsArray().Select(x => x!["FieldName"]+"="+x["FieldValue"]).ToList());
			Assert.AreEqual("14 NiTi",listLoaded[0].ListOrthoCharts[0].FieldValue,"The copy has cells of its own.");
		}

		[TestMethod]
		public void ANewRow_WithItsDate_AndNoneWithoutAValue() {
			List<B.OrthoChartRow> listNow=new List<B.OrthoChartRow> { MakeRow(-1,new DateTime(2026,3,6),("Wire","14")),MakeRow(-2,new DateTime(2026,3,7)) };
			JsonObject body=SaveChart(listNow,new List<B.OrthoChartRow>(),isTakenOver:true);
			JsonObject jsonObjectRow=body["Rows"]!.AsArray().Single()!.AsObject();
			Assert.IsFalse(jsonObjectRow.ContainsKey("OrthoChartRowNum"));
			StringAssert.StartsWith((string)jsonObjectRow["DateTimeService"]!,"2026-03-06T00:00:00");
			Assert.AreEqual(3,(long)jsonObjectRow["ProvNum"]!);
			Assert.IsTrue((bool)body["TakenOver"]!);
		}

		[TestMethod]
		public void Signatures_AsTheBoxMadeThem_AndCleared() {
			List<B.OrthoChartRow> listLoaded=new List<B.OrthoChartRow> { MakeRow(1,new DateTime(2026,1,5),("Wire","14")),MakeRow(2,new DateTime(2026,1,6),("Wire","14")),
				MakeRow(3,new DateTime(2026,1,7),("Wire","14")) };
			listLoaded[2].Signature="0:abc";
			List<B.OrthoChartRow> listNow=OrthoSaves.CopyRows(listLoaded);
			listNow[0].Signature="0:xyz";
			listNow[1].Signature="1:5222";
			listNow[2].Signature="";
			JsonArray jsonArray=SaveChart(listNow,listLoaded)["Rows"]!.AsArray();
			Assert.AreEqual("xyz",(string)jsonArray[0]!["Signature"]!["Sealed"]!);
			Assert.IsFalse((bool)jsonArray[0]!["Signature"]!["SigIsTopaz"]!);
			Assert.AreEqual("5222",(string)jsonArray[1]!["Signature"]!["Sealed"]!);
			Assert.IsTrue((bool)jsonArray[1]!["Signature"]!["SigIsTopaz"]!);
			ClinicalKit.AssertJson("{\"Clear\":true}",jsonArray[2]!["Signature"]);
		}

		[TestMethod]
		public void ATopazSignature_IsReadAsOne() {
			OpenPmsDental.FormOrthoChart.OrthoSignature orthoSignature=new OpenPmsDental.FormOrthoChart.OrthoSignature("1:5222");
			Assert.IsTrue(orthoSignature.IsTopaz);
			Assert.AreEqual("5222",orthoSignature.SigString);
			Assert.AreEqual("1:5222",orthoSignature.ToString());
			Assert.IsFalse(new OpenPmsDental.FormOrthoChart.OrthoSignature("0:abc").IsTopaz);
		}

		///<summary>Users 8 and 9 signed in with Change User, one after the other: one save, in which each row has its own person.</summary>
		[TestMethod]
		public void AfterChangeUser_OneSaveNamesEveryone_AndWhoseRowsAreWhose() {
			using ApiSigners apiSigners=new ApiSigners();
			apiSigners.Change(1,8,isDomainAuthenticated:false);
			apiSigners.Change(1,9,isDomainAuthenticated:false);
			CollectionAssert.AreEqual(new[] { 9L,8L },apiSigners.GetAll().Select(x => x.UserNum).ToList(),"First who signs now.");
			List<B.OrthoChartRow> listLoaded=new[] { 1,2,3,4 }.Select(x => MakeRow(x,new DateTime(2026,1,x),("Wire","14"))).ToList();
			listLoaded[3].UserNum=55;
			List<B.OrthoChartRow> listNow=OrthoSaves.CopyRows(listLoaded);
			listNow[0].ListOrthoCharts[0].FieldValue="16";
			listNow[1].Signature="0:xyz";
			listNow[1].UserNum=8;
			listNow[2].Signature="0:abc";
			listNow[2].UserNum=9;
			listNow[3].ProvNum=4;
			_kit.Api.Serve(ApiOperations.SaveOrthoChart,call => new JsonObject { ["PatNum"]=5,["Rows"]=new JsonArray() });
			RecordedRequest Save(ApiSigners? apiSignersOfWindow) {
				_kit.Server.ClearRequests();
				OrthoSaves.SaveChart(new object(),5,listNow,listLoaded,_listDisplayFields,apiSigners:apiSignersOfWindow);
				return _kit.Server.GetRequests().Single();
			}
			string header=Save(apiSigners).GetHeader("Openpms-Signer");
			CollectionAssert.AreEqual(new long[] { 7,8,9,9 },_kit.GetBody()["Rows"]!.AsArray().Select(x => (long)x!["SignerUserNum"]!).ToList(),"One of nobody here goes to who signs now.");
			string[] arraySessions=header.Split(new[] { ", " },StringSplitOptions.None);
			Assert.AreEqual(2,arraySessions.Distinct().Count());
			Assert.IsTrue(arraySessions.All(x => x.StartsWith("Bearer ") && !x.Contains(",")));
			apiSigners.Change(1,7,isDomainAuthenticated:false);
			Assert.IsNull(apiSigners.Get());
			Assert.AreEqual(header,Save(apiSigners).GetHeader("Openpms-Signer"),"The rows of the others are still theirs.");
			Assert.AreEqual(7,(long)_kit.GetBody()["Rows"]![3]!["SignerUserNum"]!);
			apiSigners.Change(1,8,isDomainAuthenticated:false);
			CollectionAssert.AreEqual(new[] { 8L,9L },apiSigners.GetAll().Select(x => x.UserNum).ToList(),"Each person once.");
			Assert.AreEqual("",Save(null).GetHeader("Openpms-Signer"));
			Assert.IsFalse(_kit.GetBody()["Rows"]![0]!.AsObject().ContainsKey("SignerUserNum"));
		}

		[TestMethod]
		public void ChangeUser_AfterADomainSignIn_IsLoggedAtOnce_WithoutAProcedure() {
			using ApiSigners apiSigners=new ApiSigners();
			_kit.Api.Serve(ApiOperations.LogSignerChange,call => null);
			apiSigners.Change(1,8,isDomainAuthenticated:true,ApiSignerPlace.OrthoChart,patNum:5,procNum:0,userNumFrom:7);
			ClinicalKit.AssertJson("{\"Place\":\"OrthoChart\",\"PatNum\":5,\"FromUserNum\":7}",_kit.GetBody());
			_kit.Server.ClearRequests();
			apiSigners.Change(1,9,isDomainAuthenticated:false,ApiSignerPlace.OrthoChart,patNum:5,procNum:0,userNumFrom:8);
			Assert.IsFalse(_kit.Server.GetRequests().Any(x => x.PathAndQuery.Contains("LogSignerChange")),"Only after the domain's sign-in, as the program.");
		}

		[TestMethod]
		public void AfterChangeUser_TheirLock_AndTheEmptyRowsOfTheDay_AreAskedAsThem() {
			using ApiSigners apiSigners=new ApiSigners();
			apiSigners.Change(1,8,isDomainAuthenticated:false);
			_kit.Api.Serve(ApiOperations.SetOrthoChartLock,call => new JsonObject { ["PatNum"]=5,["Holder"]="User",["UserNum"]=8 });
			_kit.Api.Serve(ApiOperations.StartOrthoChartDay,call => new JsonObject { ["PatNum"]=5,["Rows"]=new JsonArray() });
			_kit.Server.ClearRequests();
			Assert.AreEqual(8,OpenPmsDentalBusiness.Api.PatientsArea.PatientSaves.SetOrthoLock(5,8,apiSigners.Get()));
			OrthoSaves.CloseDay(5,apiSigners.Get());
			OpenPmsDentalBusiness.Api.PatientsArea.PatientSaves.SetOrthoLock(5,B.PatientNotes.ORTHO_LOCK_LOCAL_SWITCH,apiSigners.Get());
			CollectionAssert.AreEqual(new[] { true,true,false },_kit.Server.GetRequests().Select(x => x.GetHeader("Openpms-Signer")!="").ToList(),"The switch is the signed-in user's.");
		}

		[TestMethod]
		public void NotTheUsersChart_IsRefused() {
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"not_locked_by_you","Another user has this orthodontic chart");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => SaveChart(new List<B.OrthoChartRow> { MakeRow(-1,new DateTime(2026,3,6),("Wire","14")) },
				new List<B.OrthoChartRow>()));
			Assert.AreEqual("Another user has this orthodontic chart",ex.Message);
		}

		[TestMethod]
		public void TheDay_TabsAndColumns_AreOneSaveEach() {
			_kit.Api.Serve(ApiOperations.StartOrthoChartDay,call => new JsonObject { ["PatNum"]=5,["Rows"]=new JsonArray() });
			OrthoSaves.OpenDay(5,new List<string> { "Wire" });
			Assert.AreEqual("Open",(string)_kit.GetBody()["Do"]!);
			ClinicalKit.AssertJson("[\"Wire\"]",_kit.GetBody()["FieldNames"]);
			OrthoSaves.CloseDay(5);
			Assert.AreEqual("Close",(string)_kit.GetBody()["Do"]!);
			//The chart shows a row without a value only while it is new, and one that was read is not: today's was missing each morning.
			DateTime dateTimeToday=new DateTime(2026,3,6);
			B.OrthoChartRow orthoChartRowBefore=MakeRow(1,new DateTime(2026,3,5));
			B.OrthoChartRow orthoChartRowTyped=MakeRow(2,dateTimeToday,("Hidden column","14"));
			B.OrthoChartRow orthoChartRowToday=MakeRow(3,dateTimeToday,("Wire"," "));
			OrthoSaves.MarkNewDay(new List<B.OrthoChartRow> { orthoChartRowBefore,orthoChartRowTyped,orthoChartRowToday },dateTimeToday);
			Assert.AreEqual("False False True",orthoChartRowBefore.IsNew+" "+orthoChartRowTyped.IsNew+" "+orthoChartRowToday.IsNew);
			OrthoSaves.MarkNewDay(new List<B.OrthoChartRow> { orthoChartRowBefore,orthoChartRowTyped },dateTimeToday);
			Assert.IsFalse(orthoChartRowTyped.IsNew);
			_kit.Api.Serve(ApiOperations.ReplaceOrthoChartTabs,call => new JsonObject { ["Items"]=new JsonArray(new JsonObject { ["OrthoChartTabNum"]=2,["TabName"]="B" },
				new JsonObject { ["OrthoChartTabNum"]=9,["TabName"]="New" }) });
			List<B.OrthoChartTab> listOrthoChartTabs=new List<B.OrthoChartTab> { new B.OrthoChartTab { OrthoChartTabNum=2,TabName="B" },new B.OrthoChartTab { TabName="New",IsHidden=true } };
			B.OrthoChartTabs.Sync(listOrthoChartTabs,new List<B.OrthoChartTab> { new B.OrthoChartTab { OrthoChartTabNum=1 },new B.OrthoChartTab { OrthoChartTabNum=2 } });
			ClinicalKit.AssertJson("[1,2]",_kit.GetBody()["Known"]);
			Assert.AreEqual(9,listOrthoChartTabs[1].OrthoChartTabNum);
			_kit.Api.Serve(ApiOperations.SaveOrthoChartColumns,call => new JsonObject { ["Fields"]=new JsonArray(),["Links"]=new JsonArray() });
			OrthoSaves.SaveColumns(new object(),_listDisplayFields,new List<long> { 77 },new List<(long,List<(string,int)>)> { (2,new List<(string,int)> { ("Wire",0),("Elastics",60) }) });
			JsonNode jsonNodeTab=_kit.GetBody()["Tabs"]![0]!;
			Assert.AreEqual(2,(long)jsonNodeTab["OrthoChartTabNum"]!);
			CollectionAssert.AreEqual(new[] { "Wire 0","Elastics 60" },jsonNodeTab["Columns"]!.AsArray().Select(x => x!["Description"]+" "+x["ColumnWidthOverride"]).ToList());
			ClinicalKit.AssertJson("[77]",_kit.GetBody()["DeletedFields"]);
		}

		[TestMethod]
		public void Hardware_IsChartedHiddenAndDeleted_InOneSaveEach() {
			foreach(ApiOperation apiOperation in new[] { ApiOperations.AddOrthoHardwares,ApiOperations.SetOrthoHardwaresHidden }) {
				_kit.Api.Serve(apiOperation,call => new JsonObject { ["Items"]=new JsonArray() });
			}
			foreach(ApiOperation apiOperation in new[] { ApiOperations.DeleteOrthoHardwares,ApiOperations.ReorderOrthoHardwareSpecs,ApiOperations.ReorderOrthoRxs }) {
				_kit.Api.Serve(apiOperation,call => null);
			}
			OrthoSaves.AddHardware(5,new List<long> { 3,4 },new List<string> { "7","8" });
			ClinicalKit.AssertJson("[3,4]",_kit.GetBody()["OrthoHardwareSpecNums"]);
			ClinicalKit.AssertJson("[\"7\",\"8\"]",_kit.GetBody()["Teeth"]);
			//The API stops at a tooth that is none, as the program does, and says nothing: the program does.
			B.OrthoHardwareSpec orthoHardwareSpec=new B.OrthoHardwareSpec { OrthoHardwareSpecNum=3,OrthoHardwareType=B.EnumOrthoHardwareType.Bracket };
			string textInvalid=OrthoSaves.AddHardwareOfRxs(5,new List<B.OrthoRx> { new B.OrthoRx { OrthoRxNum=6,OrthoHardwareSpecNum=3,Description="Upper",ToothRange="7,99,8" },
				new B.OrthoRx { OrthoRxNum=7,OrthoHardwareSpecNum=3,Description="Lower",ToothRange="25" },new B.OrthoRx { OrthoRxNum=8,OrthoHardwareSpecNum=9,ToothRange="1" } },
				x => x==3 ? orthoHardwareSpec : null);
			ClinicalKit.AssertJson("[6,7,8]",_kit.GetBody()["OrthoRxNums"]);
			StringAssert.Contains(textInvalid,"Upper, tooth \"99\"");
			Assert.IsFalse(textInvalid.Contains("Lower"));
			List<B.OrthoHardware> listOrthoHardwares=new List<B.OrthoHardware> { new B.OrthoHardware { OrthoHardwareNum=11 },new B.OrthoHardware { OrthoHardwareNum=12 } };
			OrthoSaves.CopyHardware(5,listOrthoHardwares);
			ClinicalKit.AssertJson("[11,12]",_kit.GetBody()["CopyFrom"]);
			OrthoSaves.SetHardwareHidden(listOrthoHardwares,isHidden:true);
			Assert.IsTrue((bool)_kit.GetBody()["IsHidden"]!);
			OrthoSaves.DeleteHardware(listOrthoHardwares);
			ClinicalKit.AssertJson("{\"OrthoHardwareNums\":[11,12]}",_kit.GetBody());
			OrthoSaves.SaveOrder(new List<B.OrthoHardwareSpec> { new B.OrthoHardwareSpec { OrthoHardwareSpecNum=2 },new B.OrthoHardwareSpec { OrthoHardwareSpecNum=1 } });
			ClinicalKit.AssertJson("{\"OrthoHardwareSpecNums\":[2,1]}",_kit.GetBody());
			OrthoSaves.SaveOrder(new List<B.OrthoRx> { new B.OrthoRx { OrthoRxNum=4 } });
			ClinicalKit.AssertJson("{\"OrthoRxNums\":[4]}",_kit.GetBody());
			Assert.AreEqual(7,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void KindsAndPrescriptions_ArePlainRows() {
			B.OrthoHardwareSpec orthoHardwareSpec=new B.OrthoHardwareSpec { Description="Bracket",ItemColor=Color.Silver };
			B.OrthoHardwareSpecs.Insert(orthoHardwareSpec);
			B.OrthoRx orthoRx=new B.OrthoRx { Description="Upper",OrthoHardwareSpecNum=orthoHardwareSpec.OrthoHardwareSpecNum,ToothRange="7,8" };
			B.OrthoRxs.Insert(orthoRx);
			B.OrthoRx orthoRxOld=orthoRx.Copy();
			orthoRx.ToothRange="7,8,9";
			HealthSaves.SaveRow(orthoRx,orthoRxOld,isNew:false);
			ClinicalKit.AssertJson("{\"ToothRange\":\"7,8,9\"}",_kit.GetBody());
			_kit.Rows.DictInUse[orthoHardwareSpec.OrthoHardwareSpecNum]=new JsonArray();
			Assert.ThrowsExactly<ApiInUseException>(() => B.OrthoHardwareSpecs.Delete(orthoHardwareSpec.OrthoHardwareSpecNum));
			B.OrthoRxs.Delete(orthoRx.OrthoRxNum);
			Assert.IsNull(_kit.Rows.Get(ApiRowTables.Get<B.OrthoRx>(),orthoRx.OrthoRxNum));
		}
		#endregion Orthodontic chart

		#region Database Maintenance
		[TestMethod]
		public void EveryFix_IsTheApis_AndARefusalIsALine() {
			_kit.Api.Serve(ApiOperations.RunClinicalMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,
				["Log"]="Fixed "+call.Body["Check"]+"\r\n" });
			Func<bool,B.DbmMode,string>[] arrayChecks=new Func<bool,B.DbmMode,string>[] { B.DatabaseMaintenances.AllergyWithInvalidAllergyDef,
				B.DatabaseMaintenances.PerioMeasureDuplicateMissingTeeth,B.DatabaseMaintenances.PerioMeasureWithInvalidIntTooth,B.DatabaseMaintenances.ToothChartInvalidInitialTypes,
				B.DatabaseMaintenances.OrthoChartFieldsWithoutValues,B.DatabaseMaintenances.EduResourceInvalidDiseaseDefNum,B.DatabaseMaintenances.Icd9InvalidCodes };
			foreach(Func<bool,B.DbmMode,string> funcCheck in arrayChecks) {
				Assert.AreEqual("Fixed "+funcCheck.Method.Name+"\r\n",funcCheck(false,B.DbmMode.Fix));
			}
			Assert.AreEqual("Fixed ToothChartInvalidDrawingSegments\r\n",B.DatabaseMaintenances.ToothChartInvalidDrawingSegments(true,B.DbmMode.Fix,5));
			Assert.AreEqual(5,(long)_kit.GetBody()["PatNum"]!);
			Assert.IsTrue((bool)_kit.GetBody()["Verbose"]!);
			Assert.AreEqual("Fixed OrthoChartDeleteDuplicates\r\n",B.DatabaseMaintenances.OrthoChartDeleteDuplicates());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"refused","It cannot be run now");
			StringAssert.StartsWith(B.DatabaseMaintenances.OrthoChartDeleteDuplicates(),"OrthoChartDeleteDuplicates: not fixed:");
		}
		#endregion Database Maintenance
	}
}
