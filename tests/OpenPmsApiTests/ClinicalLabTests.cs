// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.10, 4.11 and section 9, 63 to 67): lab orders, medical labs and the Code System Importer's two imports through the
// OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;
using P=EhrLaboratories;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalLabTests {
		private const string PATH_WHOLE="/ehrlabs/5/Whole";
		private const BindingFlags MEMBER=BindingFlags.Instance|BindingFlags.NonPublic;
		private ClinicalKit _kit=null!;
		private int _numberLast;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Lab orders
		///<summary>A row with a value of its own in every column.</summary>
		private T MakeRow<T>() where T:new() {
			T row=new T();
			foreach(FieldInfo fieldInfo in typeof(T).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly)) {
				_numberLast++;
				Type type=fieldInfo.FieldType;
				fieldInfo.SetValue(row,type==typeof(string) ? fieldInfo.Name+" "+_numberLast : type==typeof(long) ? (long)_numberLast : type==typeof(double) ? _numberLast+0.25
					: type==typeof(bool) ? true : type==typeof(TimeSpan) ? new TimeSpan(9,30,_numberLast%60) : type.IsEnum ? Enum.GetValues(type).GetValue(_numberLast%Enum.GetValues(type).Length)
					: throw new NotSupportedException(fieldInfo.Name));
			}
			return row;
		}

		private B.EhrLab MakeLab() {
			B.EhrLab ehrLab=MakeRow<B.EhrLab>();
			ehrLab.EhrLabNum=5;
			ehrLab.PatNum=3;
			ehrLab.ListEhrLabNotes=new List<B.EhrLabNote> { MakeRow<B.EhrLabNote>() };
			B.EhrLabResult ehrLabResult=MakeRow<B.EhrLabResult>();
			ehrLabResult.ListEhrLabResultNotes=new List<B.EhrLabNote> { MakeRow<B.EhrLabNote>(),MakeRow<B.EhrLabNote>() };
			ehrLab.ListEhrLabResults=new List<B.EhrLabResult> { ehrLabResult };
			ehrLab.ListEhrLabResultsCopyTo=new List<B.EhrLabResultsCopyTo> { MakeRow<B.EhrLabResultsCopyTo>() };
			ehrLab.ListRelevantClinicalInformations=new List<B.EhrLabClinicalInfo> { MakeRow<B.EhrLabClinicalInfo>() };
			B.EhrLabSpecimen ehrLabSpecimen=MakeRow<B.EhrLabSpecimen>();
			ehrLabSpecimen.ListEhrLabSpecimenCondition=new List<B.EhrLabSpecimenCondition> { MakeRow<B.EhrLabSpecimenCondition>() };
			ehrLabSpecimen.ListEhrLabSpecimenRejectReason=new List<B.EhrLabSpecimenRejectReason> { MakeRow<B.EhrLabSpecimenRejectReason>() };
			ehrLab.ListEhrLabSpecimens=new List<B.EhrLabSpecimen> { ehrLabSpecimen };
			return ehrLab;
		}

		///<summary>Every column of every row; not the numbers of the rows above, which the API's save does not take.</summary>
		private static List<string> ToText(B.EhrLab ehrLab) {
			List<string> listText=new List<string>();
			void Add(object row,params string[] arrayNamesLeftOut) {
				listText.AddRange(row.GetType().GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.DeclaredOnly).Where(x => !arrayNamesLeftOut.Contains(x.Name))
					.Select(x => row.GetType().Name+"."+x.Name+"="+x.GetValue(row)));
			}
			Add(ehrLab,"IsCpoe");
			ehrLab.ListEhrLabNotes.ForEach(x => Add(x,"EhrLabNum","EhrLabResultNum"));
			ehrLab.ListEhrLabResults.ForEach(x => {
				Add(x,"EhrLabNum");
				x.ListEhrLabResultNotes.ForEach(y => Add(y,"EhrLabNum","EhrLabResultNum"));
			});
			ehrLab.ListEhrLabResultsCopyTo.ForEach(x => Add(x,"EhrLabNum"));
			ehrLab.ListRelevantClinicalInformations.ForEach(x => Add(x,"EhrLabNum"));
			ehrLab.ListEhrLabSpecimens.ForEach(x => {
				Add(x,"EhrLabNum");
				x.ListEhrLabSpecimenCondition.ForEach(y => Add(y,"EhrLabSpecimenNum"));
				x.ListEhrLabSpecimenRejectReason.ForEach(y => Add(y,"EhrLabSpecimenNum"));
			});
			return listText;
		}

		///<summary>Stores what it is sent, as the order has it afterwards, and answers it.</summary>
		private void ServeSave(Action<JsonObject>? action=null) {
			_kit.Api.Serve(ApiOperations.SaveEhrLab,call => {
				JsonObject jsonObject=call.Body.DeepClone().AsObject();
				foreach(string name in new[] { "Source","AutoOrderNumber","IsNewOrder","EvenIfOlder" }) {
					jsonObject.Remove(name);
				}
				jsonObject["EhrLabNum"]=5;
				jsonObject["IsCpoe"]=true;
				action?.Invoke(jsonObject);
				_kit.Api.Documents[PATH_WHOLE]=jsonObject;
				return jsonObject.DeepClone();
			},call => call.Body["EhrLabNum"]==null ? "" : PATH_WHOLE);//If-Match is asked for an order named by its key, and only then
		}

		[TestMethod]
		public void AnOrder_EveryColumnOfEveryRow_GoesThere_AndComesBack() {
			_kit.Api.Documents[PATH_WHOLE]=new JsonObject { ["EhrLabNum"]=5 };
			ServeSave();
			LabSaves.GetWhole(5,out string eTag);
			B.EhrLab ehrLab=MakeLab();
			List<string> listTextBefore=ToText(ehrLab);
			LabSaves.SaveWindow(ehrLab,isNew:false,isAutoOrderNumber:false,eTag);
			CollectionAssert.AreEqual(listTextBefore,ToText(ehrLab));
			CollectionAssert.AreEqual(listTextBefore,ToText(LabSaves.GetWhole(5,out string _)));
			Assert.IsTrue(ehrLab.IsCpoe,"What the API sets by itself is taken over.");
			Assert.AreEqual("Window",(string)_kit.GetBody()["Source"]!);
		}

		[TestMethod]
		public void ANewOrder_IsCountedAndNumberedByTheApi_ACodeNotChosenIsNull() {
			ServeSave(jsonObject => jsonObject["PlacerOrderNum"]="61");
			B.EhrLab ehrLab=new B.EhrLab { PatNum=3,PlacerOrderNum="",ResultStatus=(P.HL70123)(-1),SpecimenActionCode=P.HL70065.G };
			LabSaves.SaveWindow(ehrLab,isNew:true,isAutoOrderNumber:true,"");
			JsonObject body=_kit.GetBody();
			Assert.IsTrue((bool)body["AutoOrderNumber"]! && (bool)body["IsNewOrder"]!);
			Assert.IsTrue(body.ContainsKey("EhrLabNum") && body["EhrLabNum"]==null);
			Assert.IsTrue(body.ContainsKey("ResultStatus") && body["ResultStatus"]==null);
			Assert.AreEqual("G",(string)body["SpecimenActionCode"]!);
			Assert.AreEqual("",_kit.Server.GetRequests().Last().GetHeader("If-Match"));
			Assert.AreEqual("5 61 -1",ehrLab.EhrLabNum+" "+ehrLab.PlacerOrderNum+" "+(int)ehrLab.ResultStatus);
		}

		[TestMethod]
		public void AnOrderChangedElsewhere_IsNotReplaced_NorDeleted() {
			_kit.Api.Documents[PATH_WHOLE]=new JsonObject { ["EhrLabNum"]=5,["UsiText"]="Glucose" };
			ServeSave();
			_kit.Api.Serve(ApiOperations.DeleteEhrLab,call => null,call => PATH_WHOLE);
			B.EhrLab ehrLab=LabSaves.GetWhole(5,out string eTag);
			Assert.AreEqual("Glucose",ehrLab.UsiText);
			_kit.Api.Documents[PATH_WHOLE]["UsiText"]="Glucose, fasting";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => LabSaves.SaveWindow(ehrLab,isNew:false,isAutoOrderNumber:false,eTag));
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => LabSaves.Delete(5,eTag));
			LabSaves.GetWhole(5,out eTag);
			_kit.TakeRequests();
			LabSaves.Delete(5,eTag);
			CollectionAssert.AreEqual(new[] { "DELETE /ehrlabs/5" },_kit.TakeRequests());
		}

		[TestMethod]
		public void AMessage_DoesNotReplaceNewerResults_UnlessItIsToldTo() {
			ServeSave();
			B.EhrLab ehrLab=new B.EhrLab { PatNum=3,PlacerOrderNum="7",PlacerOrderUniversalID="1.2.3" };
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"newer_result","The stored results are newer");
			Assert.AreEqual(LabSaves.CodeNewerResult,Assert.ThrowsExactly<ApiException>(() => LabSaves.SaveMessage(ehrLab,isEvenIfOlder:false,out long _,out int _)).Code);
			Assert.AreEqual(0,ehrLab.EhrLabNum);
			LabSaves.SaveMessage(ehrLab,isEvenIfOlder:true,out _,out _);
			JsonObject body=_kit.GetBody();
			Assert.AreEqual("Message true",body["Source"]+" "+body["EvenIfOlder"]);
			Assert.IsFalse(body.ContainsKey("IsNewOrder"));
			Assert.AreEqual(5,ehrLab.EhrLabNum);
			LabSaves.SaveMessage(ehrLab,isEvenIfOlder:false,out _,out _);//Import again, after a later order of the message was refused
			Assert.IsNull(_kit.GetBody()["EhrLabNum"],"With its key it would need what the window never read.");
		}

		[TestMethod]
		public void AMessage_ThatTookTheOrderFromAnotherChart_SaysFromWhose_AndHowManyImagesStayed() {
			ServeSave(jsonObject => {
				jsonObject["MovedFromPatNum"]=8;
				jsonObject["ImagesLeftCount"]=2;
			});
			B.EhrLab ehrLab=new B.EhrLab { PatNum=3,PlacerOrderNum="7",PlacerOrderUniversalID="1.2.3" };
			LabSaves.SaveMessage(ehrLab,isEvenIfOlder:false,out long patNumFrom,out int countImagesLeft);
			Assert.AreEqual("8 2 3",patNumFrom+" "+countImagesLeft+" "+ehrLab.PatNum);
			ServeSave(jsonObject => jsonObject["MovedFromPatNum"]=null);
			LabSaves.SaveMessage(ehrLab,isEvenIfOlder:false,out patNumFrom,out _);
			Assert.AreEqual(0L,patNumFrom);
		}

		///<summary>Bug 91: a result without a number has no notes in the database (there is none here), neither one of a message nor one typed in its window: nothing is asked, and none
		///of another order goes along.</summary>
		[TestMethod]
		public void ANewResult_GoesWithItsOwnNotesOnly() {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			try {
				ServeSave();
				B.EhrLab MakeOrder(params B.EhrLabResult[] arrayEhrLabResults) {
					return new B.EhrLab { PatNum=3,PlacerOrderNum="7",PlacerOrderUniversalID="1.2.3",ListEhrLabResults=arrayEhrLabResults.ToList() };
				}
				string GetNotes() {
					return string.Join(",",_kit.GetBody()["Results"]!.AsArray().Select(x => string.Join("/",x!["Notes"]!.AsArray().Select(y => (string)y!["Comments"]!))));
				}
				B.EhrLabResult ehrLabResultWithNote=new B.EhrLabResult();
				ehrLabResultWithNote.ListEhrLabResultNotes.Add(new B.EhrLabNote { Comments="Seen twice" });
				LabSaves.SaveMessage(MakeOrder(new B.EhrLabResult(),ehrLabResultWithNote),isEvenIfOlder:false,out _,out _);
				Assert.AreEqual(",Seen twice",GetNotes());
				using OpenPmsDental.FormEhrLabResultEdit2014 formEhrLabResultEdit=new OpenPmsDental.FormEhrLabResultEdit2014 { EhrLabResultCur=new B.EhrLabResult { IsNew=true } };
				typeof(OpenPmsDental.FormEhrLabResultEdit2014).GetMethod("FillGridNotes",MEMBER)!.Invoke(formEhrLabResultEdit,null);
				LabSaves.SaveWindow(MakeOrder(formEhrLabResultEdit.EhrLabResultCur),isNew:true,isAutoOrderNumber:false,"");
				Assert.AreEqual("",GetNotes());
			}
			finally {
				SynchronizationContext.SetSynchronizationContext(synchronizationContext);
			}
		}

		///<summary>The windows ask the database nothing before an order is saved (there is none here): the API says from whose chart it was taken, and refuses a number another order
		///has.</summary>
		[TestMethod]
		public void TheWindows_AskNothingBeforeTheSave() {
			SynchronizationContext? synchronizationContext=SynchronizationContext.Current;
			OpenPmsDental.SetupListsL.ActionShowOverride=x => Assert.Fail(x);
			try {
				ServeSave(jsonObject => jsonObject["MovedFromPatNum"]=null);
				List<B.EhrLab> listEhrLabs=new List<B.EhrLab> { new B.EhrLab { PatNum=3,PlacerOrderNum="7",PlacerOrderUniversalID="1.2.3" } };
				using OpenPmsDental.FormEhrLabOrderImport formEhrLabOrderImport=new OpenPmsDental.FormEhrLabOrderImport { PatCur=new B.Patient { PatNum=3 } };
				typeof(OpenPmsDental.FormEhrLabOrderImport).GetField("ListEhrLabs",MEMBER)!.SetValue(formEhrLabOrderImport,listEhrLabs);
				Assert.IsTrue((bool)typeof(OpenPmsDental.FormEhrLabOrderImport).GetMethod("SaveRouted",MEMBER)!.Invoke(formEhrLabOrderImport,null)!);
				Assert.IsFalse((bool)_kit.GetBody()["EvenIfOlder"]!);
				using OpenPmsDental.FormEhrLabOrders formEhrLabOrders=new OpenPmsDental.FormEhrLabOrders();
				//After the save the grid is filled again, which stops here: the window has no patient.
				Assert.ThrowsExactly<TargetInvocationException>(() => typeof(OpenPmsDental.FormEhrLabOrders).GetMethod("ImportLabs",MEMBER)!.Invoke(formEhrLabOrders,new object[] { listEhrLabs }));
				Assert.IsTrue((bool)_kit.GetBody()["EvenIfOlder"]!);
				Assert.AreEqual(2,_kit.TakeRequests().Count);
			}
			finally {
				OpenPmsDental.SetupListsL.ActionShowOverride=null;
				SynchronizationContext.SetSynchronizationContext(synchronizationContext);
			}
			//Edit Lab Order reads the practice's registered identifiers before it saves, so its Save is not driven here.
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormEhrLabOrderEdit2014.cs");
			int start=source.IndexOf("if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART",source.IndexOf("void butSave_Click(",StringComparison.Ordinal),StringComparison.Ordinal);
			string routed=source.Substring(start,source.IndexOf("else {",start,StringComparison.Ordinal)-start);
			StringAssert.Contains(routed,"TrySaveRouted()");
			Assert.IsFalse(routed.Contains("ShowNumberTaken"),routed);
		}

		///<summary>Its answer lost, Save again must not order it a second time.</summary>
		[TestMethod]
		public void ANewOrder_ItsNumberTaken_IsRefused_AndGoesWithItsKey() {
			ServeSave();
			B.EhrLab ehrLab=new B.EhrLab { PatNum=3,PlacerOrderNum="7",PlacerOrderUniversalID="1.2.3" };
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"order_number_taken","Lab order 41 has this number");
			Assert.AreEqual(LabSaves.CodeNumberTaken,Assert.ThrowsExactly<ApiException>(() => LabSaves.SaveWindow(ehrLab,isNew:true,isAutoOrderNumber:false,"")).Code);
			Assert.AreEqual(0,ehrLab.EhrLabNum);
			Assert.AreNotEqual("",_kit.Server.GetRequests().Last().GetHeader("Idempotency-Key"));
		}

		[TestMethod]
		public void ImagesOfAnOrder_AreSetTogether() {
			_kit.Api.Serve(ApiOperations.SetEhrLabImages,call => new JsonObject { ["EhrLabNum"]=5,["IsWaiting"]=false,["DocNums"]=new JsonArray(8L,9L) });
			LabSaves.SetImages(5,false,new List<long> { 8,9 },false,new List<long> { 7 },() => (false,new long[] { 7 }));
			ClinicalKit.AssertJson("{\"DocNums\":[8,9],\"IsWaiting\":false}",_kit.GetBody());
			CollectionAssert.AreEqual(new[] { "POST /ehrlabs/5/Images" },_kit.TakeRequests());
			//somebody else attached one meanwhile: it stays, and the order waits for none
			LabSaves.SetImages(5,true,new List<long>(),false,new List<long>(),() => (false,new long[] { 12 }));
			ClinicalKit.AssertJson("{\"DocNums\":[12],\"IsWaiting\":false}",_kit.GetBody());
		}

		[TestMethod]
		public void DirectWriters_Stop() {
			Assert.ThrowsExactly<InvalidOperationException>(() => B.EhrLabs.SaveToDB(new B.EhrLab()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.EhrLabs.Delete(5));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.MedLabs.UpdateAllPatNums(new List<long> { 5 },3));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.MedLabs.DeleteLabsAndResults(new B.MedLab()));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.MedLabs.ReconcileOld());
			Assert.ThrowsExactly<InvalidOperationException>(() => B.EhrLabs.SaveWindow(new B.EhrLab(),isNew:true,isAutoOrderNumber:true));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.LabResults.DeleteForPanel(5));
			Assert.ThrowsExactly<InvalidOperationException>(() => B.LabPanels.ResetTimeStamps(5));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>In the program's words; the API counts the panels, so nothing of the database is asked.</summary>
		[TestMethod]
		public void AMedicalOrderWithPanels_IsNotDeleted() {
			B.MedicalOrder medicalOrder=new B.MedicalOrder { MedicalOrderNum=9,PatNum=5,ProvNum=2,Description="Lipids" };
			_kit.Store(medicalOrder);
			_kit.Api.Serve(ApiRowTables.Get<B.MedicalOrder>().Delete!,call => throw new FakeSetupListsApi.Refusal(409,"in_use","In use by lab panels"),
				call => ClinicalKit.PathOf(medicalOrder));
			StringAssert.Contains(Assert.ThrowsExactly<ApplicationException>(() => B.MedicalOrders.Delete(9)).Message,"attached lab panels");
			CollectionAssert.AreEqual(new[] { "GET /medicalorders/9","DELETE /medicalorders/9" },_kit.TakeRequests());
		}
		#endregion Lab orders

		#region Medical labs
		[TestMethod]
		public void AMedicalLab_ItsProvider_ItsPatient_ItsDelete_AreOneCallEach() {
			_kit.Api.Serve(ApiOperations.SetMedLabProvider,call => new JsonObject { ["Items"]=new JsonArray() });
			_kit.Api.Serve(ApiOperations.MoveMedLabsToPatient,call => new JsonObject { ["Items"]=new JsonArray(),["FilesNotMoved"]=1 });
			_kit.Api.Serve(ApiOperations.DeleteMedLabReport,call => new JsonObject { ["Deleted"]=3,["DocumentsLeft"]=2 });
			LabSaves.SetMedLabProvider(41,7);
			ClinicalKit.AssertJson("{\"ProvNum\":7}",_kit.GetBody());
			Assert.AreEqual(1,LabSaves.MoveMedLabs(41,3));
			ClinicalKit.AssertJson("{\"PatNum\":3}",_kit.GetBody());
			Assert.AreEqual(2,LabSaves.DeleteMedLabReport(41));
			CollectionAssert.AreEqual(new[] { "POST /medlabs/41/Provider","POST /medlabs/41/Patient","POST /medlabs/41/DeleteReport" },_kit.TakeRequests());
		}

		///<summary>Medical Labs' one-time reading: the window shows one sum of what failed, as before, and how many charts have another name. A refusal leaves it to be done.</summary>
		[TestMethod]
		public void TheOldMessages_AreReadAgainByOneCall() {
			_kit.Api.Serve(ApiOperations.ReconcileMedLabs,call => new JsonObject { ["OrdersRead"]=9,["OrdersMade"]=8,["MessagesFailed"]=1,["FilesNotDeleted"]=2,["FilesNotStored"]=4,
				["MessagesDiffering"]=3 });
			CollectionAssert.AreEqual(new[] { 7,3 },LabSaves.ReconcileMedLabs());
			CollectionAssert.AreEqual(new[] { "POST /medlabs/Reconcile" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.ReconcileMedLabs,call => throw new FakeSetupListsApi.Refusal(409,"no_lab_interface","No medical lab interface is enabled"));
			Assert.AreEqual("no_lab_interface",Assert.Throws<ApiException>(() => LabSaves.ReconcileMedLabs()).Code);
			string source=ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormMedLabs.cs");
			StringAssert.Contains(source,"isRouted ? LabSaves.ReconcileMedLabs() : MedLabs.ReconcileOld()");
			StringAssert.Contains(source,"if(isRouted) {//the API sets the preference");
		}
		#endregion Medical labs

		#region The Code System Importer
		private static void ImportCpt(string[] arrayLines,bool isStopped,out int countAdded,out int countUpdated) {
			string path=Path.Combine(Path.GetTempPath(),"cpt_"+Guid.NewGuid().ToString("N")+".txt");
			File.WriteAllLines(path,arrayLines);
			countAdded=0;
			countUpdated=0;
			try {
				B.CodeSystems.ImportCpt(path,(numDone,numTotal) => { },ref isStopped,ref countAdded,ref countUpdated,"2026");
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>Invented codes and texts.</summary>
		[TestMethod]
		public void CptCodes_EveryLineInOneCall_AndTheVersionIsTheApis() {
			_kit.Api.Serve(ApiOperations.ImportCpts,call => new JsonObject { ["Added"]=2,["Updated"]=1,["Skipped"]=2,["VersionCur"]="2026" });
			ImportCpt(new[] { "Copyright of the file","0001A\tExample one","00002 Example two","" },false,out int countAdded,out int countUpdated);
			Assert.AreEqual("2 1",countAdded+" "+countUpdated);
			ClinicalKit.AssertJson("{\"Version\":\"2026\",\"Rows\":[{\"CptCode\":\"\",\"Description\":\"\"},{\"CptCode\":\"0001A\",\"Description\":\"Example one\"},"
				+"{\"CptCode\":\"00002\",\"Description\":\"Example two\"},{\"CptCode\":\"\",\"Description\":\"\"}]}",_kit.GetBody());
			B.CodeSystem codeSystem=new B.CodeSystem { CodeSystemName="CPT",VersionCur="2025" };
			B.CodeSystems.UpdateCurrentVersion(codeSystem,"2026");
			Assert.AreEqual("2026",codeSystem.VersionCur);
			CollectionAssert.AreEqual(new[] { "POST /cpts/Import" },_kit.TakeRequests());
		}

		[TestMethod]
		public void CptCodes_Stopped_OrRefused_NothingIsStored() {
			Assert.Throws<Exception>(() => ImportCpt(new[] { "0001A\tExample one" },true,out int _,out int _));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
			_kit.Api.Serve(ApiOperations.ImportCpts,call => throw new FakeSetupListsApi.Refusal(409,"no_code_system","The practice does not have the code system CPT"));
			Assert.ThrowsExactly<ApiException>(() => ImportCpt(new[] { "0001A\tExample one" },false,out int _,out int _));
		}

		private static (List<B.EhrCode> listEhrCodes,B.EhrValueSetRelease release) MakeValueSets() {
			B.EhrValueSetRelease release=new B.EhrValueSetRelease { Label="Example release",CountManifest=9,CountManifestFound=8,MeasureCheck="9 of 9",MeasureCheckDirectCodes="1 of 1" };
			release.ListFiles.Add(new B.EhrValueSetReleaseFile { Kind=B.EhrValueSetFileKind.ValueSets,FileName="sets.xlsx",Sha256=new string('a',64),CountBytes=12 });
			release.ListCodeSystemVersions.Add(new B.EhrCodeSystemVersion { CodeSystem="LOINC",CodeSystemOID="1.2",Version="2.80" });
			release.ListCodeSystemVersionsUsed.Add(new B.EhrCodeSystemVersion { CodeSystem="LOINC",CodeSystemOID="1.2",Version="2.80",CountCodes=4 });
			release.ListRoles.Add(new B.EhrDirectCodeRoleResult { Role="Example",CmsId="CMS1",CountExpected=2,CountMatched=2,IsResolved=true });
			return (new List<B.EhrCode> { new B.EhrCode { ValueSetOID="1.2.3",ValueSetName="Set",QDMCategory="Encounter",MeasureIds="1",CodeValue="A1",Description="One",CodeSystem="LOINC",
				CodeSystemOID="1.2" },new B.EhrCode { ValueSetOID="drc:LOINC:B2",CodeValue="B2",CodeSystem="LOINC" } },release);
		}

		private void ServeValueSets() {
			_kit.Api.Serve(ApiOperations.ImportEhrValueSets,call => new JsonObject { ["Codes"]=2,["DirectCodes"]=1,["ValueSets"]=1,["DateImportedUtc"]="2026-12-23T10:00:00Z" });
		}

		[TestMethod]
		public void ValueSets_EveryCodeToKeep_WithTheRelease_AndNoSettingOfItsOwn() {
			ServeValueSets();
			(List<B.EhrCode> listEhrCodes,B.EhrValueSetRelease release)=MakeValueSets();
			CodeImports.ImportValueSets(listEhrCodes,release);
			JsonObject body=_kit.GetBody();
			CollectionAssert.AreEqual(new[] { "1.2.3 A1","drc:LOINC:B2 B2" },body["Rows"]!.AsArray().Select(x => x!["ValueSetOID"]+" "+x["CodeValue"]).ToList());
			JsonNode jsonNodeRelease=body["Release"]!;
			Assert.AreEqual("Example release 8 9",jsonNodeRelease["Label"]+" "+jsonNodeRelease["ManifestFound"]+" "+jsonNodeRelease["Manifest"]);
			Assert.AreEqual("ValueSets sets.xlsx 12",jsonNodeRelease["Files"]![0]!["Kind"]+" "+jsonNodeRelease["Files"]![0]!["FileName"]+" "+jsonNodeRelease["Files"]![0]!["Bytes"]);
			Assert.AreEqual(4,(int)jsonNodeRelease["CodeSystemVersionsUsed"]![0]!["Codes"]!);
			Assert.AreEqual("2 2",jsonNodeRelease["Roles"]![0]!["Matched"]+" "+jsonNodeRelease["Roles"]![0]!["Expected"]);
			CollectionAssert.AreEqual(new[] { "POST /ehrcodes/Import" },_kit.TakeRequests());
		}

		[TestMethod]
		public void ValueSets_WhatTheSameCallFinishes_IsSentOnceMore() {
			(List<B.EhrCode> listEhrCodes,B.EhrValueSetRelease release)=MakeValueSets();
			foreach((int status,string code) in new[] { (409,CodeImports.CodeChangedElsewhere),(500,CodeImports.CodeReleaseNotRecorded) }) {
				ServeValueSets();
				_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(status,code,"Not finished");
				CodeImports.ImportValueSets(listEhrCodes,release);
				_kit.Api.Serve(ApiOperations.ImportEhrValueSets,call => throw new FakeSetupListsApi.Refusal(status,code,"Not finished"));
				Assert.AreEqual(code,Assert.Throws<ApiException>(() => CodeImports.ImportValueSets(listEhrCodes,release)).Code);
			}
			ServeValueSets();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(422,"too_long","Too many codes");
			_kit.TakeRequests();
			Assert.ThrowsExactly<ApiException>(() => CodeImports.ImportValueSets(listEhrCodes,release));
			Assert.AreEqual(1,_kit.TakeRequests().Count,"A refusal is not asked again.");
		}
		#endregion The Code System Importer
	}
}
