// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): Medical Lab Edit from the database and through the stand-in of the API: the same window from one question, whose the laboratory's message is as the service says it, the
// history without a question, and the messages. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using BPROCTests;
using GroupNoteTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.HL7;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using MedLab=OpenPmsDentalBusiness.MedLab;
using MedLabFacility=OpenPmsDentalBusiness.MedLabFacility;
using MedLabResult=OpenPmsDentalBusiness.MedLabResult;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MedLabReportTests {
		private const string PID="PID|1|7|||ALDER^PAT||19800210|F";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patient=null!;
		private static readonly DateTime _dateTime=DateTime.Today.AddDays(-5).AddHours(9);
		private static long _medLabNumFirst;
		private static long _medLabNumLast;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Clinical,isApi) {
			}
		}

		#region The practice
		private static long AddLab(string test,DateTime dateTimeReported,string file,ResultAction resultAction=ResultAction.None) {
			return Crud.MedLabCrud.Insert(new MedLab { PatNum=_patient.PatNum,ProvNum=_patient.PriProv,SpecimenID="S1",SpecimenIDFiller="F1",PatIDLab="L77",PatFasting=YN.Yes,ObsTestID="T"+test,ObsTestDescript="Sample test "+test,
				DateTimeCollected=dateTimeReported.AddDays(-3),DateTimeReported=dateTimeReported,DateTimeEntered=dateTimeReported.AddDays(-2),ResultStatus=ResultStatus.F,ActionCode=resultAction,TotalVolume="10 mL",
				OrderingProvLName="House",OrderingProvFName="Greg",OrderingProvNPI="1111111111",NotePat="Sample note "+test,NoteLab="Laboratory's note",ClinicalInfo="Sample info",OriginalPIDSegment=PID,FileName=file });
		}

		private static void AddResult(long medLabNum,string obsID,string value,ResultStatus resultStatus,int hours,params long[] arrayFacilityNums) {
			long medLabResultNum=Crud.MedLabResultCrud.Insert(new MedLabResult { MedLabNum=medLabNum,ObsID=obsID,ObsText="Sample "+obsID,ObsValue=value,ObsUnits="mg",ReferenceRange="1-9",ResultStatus=resultStatus,
				AbnormalFlag=value=="12" ? AbnormalFlag.H : AbnormalFlag.None,DateTimeObs=_dateTime.AddHours(hours),Note=value=="12" ? "Sample result note" : "",ObsSubType=DataSubtype.Unknown });
			foreach(long medLabFacilityNum in arrayFacilityNums) {
				Crud.MedLabFacAttachCrud.Insert(new MedLabFacAttach { MedLabResultNum=medLabResultNum,MedLabFacilityNum=medLabFacilityNum });
			}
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsMedLabReport").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			_patient=new Patient { LName="Alder",FName="Pat",MiddleI="Q",SSN="000001234",Birthdate=new DateTime(1980,2,10),Gender=PatientGender.Female,PatStatus=PatientStatus.Patient,
				PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			_patient.PatNum=Crud.PatientCrud.Insert(_patient);
			_patient.Guarantor=_patient.PatNum;
			Crud.PatientCrud.Update(_patient);
			long[] arrayFacilityNums=new[] { "First","Second" }.Select(x => Crud.MedLabFacilityCrud.Insert(new MedLabFacility { FacilityName=x+" Laboratory",Address="1 Example St",City="Sampleville",State="WA",Zip="98000",
				Phone="2065550101",DirectorTitle="MD",DirectorLName="Sample",DirectorFName=x })).ToArray();
			_medLabNumFirst=AddLab("A",_dateTime,"MedLabHL7/first.txt");
			_medLabNumLast=AddLab("B",_dateTime.AddDays(1),"MedLabHL7/last.txt");
			AddLab("C",_dateTime.AddDays(1),"MedLabHL7/last.txt",ResultAction.G);//a reflex test, in the same message as B
			AddResult(_medLabNumFirst,"001","5",ResultStatus.P,0,arrayFacilityNums[1]);
			AddResult(_medLabNumFirst,"002","7",ResultStatus.F,0,arrayFacilityNums[1],arrayFacilityNums[0]);
			AddResult(_medLabNumLast,"001","12",ResultStatus.F,20,arrayFacilityNums[0]);
			AddResult(_medLabNumLast,"003","",ResultStatus.F,20,arrayFacilityNums[0]);//without a value or a note: not shown
			Crud.MedLabResultCrud.Insert(new MedLabResult { MedLabNum=_medLabNumLast,DocNum=5,ResultStatus=ResultStatus.F });//only holds a file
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

		///<summary>By the specification: the latest first, then the highest number; the results order by order, by observation and the letter of the status, then the latest first; the laboratories as the results name them.</summary>
		private static JsonObject MakeReport(string? difference=null) {
			List<MedLab> listMedLabs=Crud.MedLabCrud.SelectMany("SELECT * FROM medlab").OrderByDescending(x => x.DateTimeReported).ThenByDescending(x => x.MedLabNum).ToList();
			List<MedLabFacAttach> listAttaches=Crud.MedLabFacAttachCrud.SelectMany("SELECT * FROM medlabfacattach ORDER BY MedLabFacAttachNum");
			List<MedLabResult> listResults=listMedLabs.SelectMany(x => Crud.MedLabResultCrud.SelectMany("SELECT * FROM medlabresult WHERE MedLabNum="+POut.Long(x.MedLabNum)).OrderBy(y => y.ObsID,StringComparer.Ordinal)
				.ThenBy(y => y.ResultStatus.ToString(),StringComparer.Ordinal).ThenByDescending(y => y.DateTimeObs)).ToList();
			List<long> listFacilityNums=listResults.SelectMany(x => listAttaches.FindAll(y => y.MedLabResultNum==x.MedLabResultNum)).Select(x => x.MedLabFacilityNum).Distinct().ToList();
			JsonObject jsonObject=ScreenPractice.ToNode(new MedLabReport {
				Reports=listMedLabs.Select(x => new MedLabReportOrder { MedLabNum=x.MedLabNum,PatNum=x.PatNum,ProvNum=x.ProvNum,ETag="\"1\"",SpecimenID=x.SpecimenID,SpecimenIDFiller=x.SpecimenIDFiller,PatIDLab=x.PatIDLab,
					PatFasting=x.PatFasting.ToString(),ObsTestID=x.ObsTestID,ObsTestDescript=x.ObsTestDescript,DateTimeCollected=PracticeClock.ToApi(x.DateTimeCollected),DateTimeReported=PracticeClock.ToApi(x.DateTimeReported),
					DateTimeEntered=PracticeClock.ToApi(x.DateTimeEntered),ResultStatus=x.ResultStatus.ToString(),ActionCode=x.ActionCode==ResultAction.None ? null : x.ActionCode.ToString(),TotalVolume=x.TotalVolume,
					OrderingProvLName=x.OrderingProvLName,OrderingProvFName=x.OrderingProvFName,OrderingProvNPI=x.OrderingProvNPI,NotePat=x.NotePat,NoteLab=x.NoteLab,ClinicalInfo=x.ClinicalInfo,
					OriginalPIDSegment=x.OriginalPIDSegment,FileName=x.FileName,PatientDifference=difference }).ToList(),
				Results=listResults.Select(x => new MedLabReportResult { MedLabResultNum=x.MedLabResultNum,MedLabNum=x.MedLabNum,ObsID=x.ObsID,ObsText=x.ObsText,ObsValue=x.ObsValue,ObsUnits=x.ObsUnits,ReferenceRange=x.ReferenceRange,
					ResultStatus=x.ResultStatus.ToString(),AbnormalFlag=x.AbnormalFlag==AbnormalFlag.None ? null : x.AbnormalFlag.ToString(),DateTimeObs=PracticeClock.ToApi(x.DateTimeObs),Note=x.Note,DocNum=x.DocNum==0 ? (long?)null : x.DocNum,
					FacilityNums=listAttaches.FindAll(y => y.MedLabResultNum==x.MedLabResultNum).Select(y => y.MedLabFacilityNum).ToList() }).ToList(),
				Patient=new MedLabReportPatient { PatNum=_patient.PatNum,LName="Alder",FName="Pat",MiddleI="Q",SSN="000001234",Birthdate=new DateOnly(1980,2,10),Gender="Female" } });
			jsonObject["Facilities"]=new JsonArray(listFacilityNums.Select(x => Crud.MedLabFacilityCrud.SelectOne(x)).Select(x => (JsonNode)new JsonObject { ["MedLabFacilityNum"]=x.MedLabFacilityNum,["FacilityName"]=x.FacilityName,
				["Address"]=x.Address,["City"]=x.City,["State"]=x.State,["Zip"]=x.Zip,["Phone"]=x.Phone,["DirectorTitle"]=x.DirectorTitle,["DirectorLName"]=x.DirectorLName,["DirectorFName"]=x.DirectorFName }).ToArray());
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(new List<long> { _patient.PatNum }) };
			return jsonObject;
		}
		#endregion The practice

		private static string PathReport => "/api/v1/medlabs/"+_medLabNumFirst+"/Report";

		///<summary>Each text of the window, and the rows of its grids.</summary>
		private static List<string> Describe(Form form) {
			List<string> listLines=new List<string>();
			void Add(Control control) {
				if(control is GridOD grid) {
					listLines.AddRange(GetRows(grid).Select(x => grid.Name+": "+x));
					return;
				}
				if(control is TextBoxBase || control is Label) {
					listLines.Add(control.Name+"="+control.Text+(control.Visible ? "" : " hidden"));
				}
				foreach(Control controlChild in control.Controls.Cast<Control>().OrderBy(x => x.Name,StringComparer.Ordinal)) {
					Add(controlChild);
				}
			}
			Add(form);
			return listLines;
		}

		private static List<string> Show(FormMedLabEdit form,Action<FormMedLabEdit>? action=null) {
			List<string> listLines=new List<string>();
			List<string> listMessages=WindowRig.Run(() => {
				using(form) {
					form.StartPosition=FormStartPosition.Manual;
					form.Location=new System.Drawing.Point(-20000,-20000);
					form.ShowInTaskbar=false;
					form.Show();
					action?.Invoke(form);
					listLines=Describe(form);
				}
			});
			Assert.AreEqual("",string.Join(" | ",listMessages));
			return listLines;
		}

		private static List<string> ShowFromDatabase(Patient patient) {
			return Show(new FormMedLabEdit { PatCur=patient,ListMedLabs=MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","F1") });
		}

		private static FormMedLabEdit OpenFromApi(Rig rig,JsonObject jsonObject) {
			rig.Practice.DictLists[PathReport]=x => jsonObject;
			FormMedLabEdit form=new FormMedLabEdit();
			form.SetReport(MedLabReportData.Read(_medLabNumFirst)!);//any report of the specimen asks for all
			return form;
		}

		[TestMethod]
		public void TheReport_IsTheSame_FromOneQuestion() {
			List<string> listDirect;
			using(Rig rigDirect=new Rig(isApi:false)) {
				listDirect=ShowFromDatabase(Patients.GetPat(_patient.PatNum));
			}
			using Rig rig=new Rig(isApi:true);
			List<string> listApi=Show(OpenFromApi(rig,MakeReport()));
			CollectionAssert.AreEqual(listDirect,listApi,"Database:\n"+string.Join("\n",listDirect)+"\nAPI:\n"+string.Join("\n",listApi));
			Assert.AreEqual("/medlabs/"+_medLabNumFirst+"/Report",rig.TakeAsked());
			Assert.AreEqual(2,listApi.Count(x => x.StartsWith("gridFacilities",StringComparison.Ordinal)),"The results name two laboratories.");
			Assert.IsTrue(listApi.Exists(x => x.StartsWith("gridResults",StringComparison.Ordinal) && x.Contains("Sample 001") && x.Contains("12")),string.Join("\n",listApi));
			Assert.IsFalse(listApi.Exists(x => x.Contains("Sample 003")),"A final result without a value.");
			StringAssert.Contains(listApi.Find(x => x.StartsWith("textPatSSN",StringComparison.Ordinal)),"****-**-1234");
			Assert.AreEqual("labelMessagePatient= hidden",listApi.Find(x => x.StartsWith("labelMessagePatient",StringComparison.Ordinal)));
		}

		///<summary>The foot of the printed report says whether it is final. The results are in the report, so nothing more is asked for, and the report keeps all of them.</summary>
		[TestMethod]
		public void WhetherAReportIsPreliminary_IsKnownFromItsResults() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathReport]=x => MakeReport();
			MedLabReportData medLabReportData=MedLabReportData.Read(_medLabNumFirst)!;
			foreach(MedLab medLab in medLabReportData.MedLabs) {
				medLab.ResultStatus=ResultStatus.F;
				int count=medLab.ListMedLabResults.Count;
				bool isPreliminary;
				using(DataConnectionBase.DatabaseGuard.On()) {
					isPreliminary=medLab.IsPreliminaryResult;
				}
				medLab.ListMedLabResults=null!;//read from the database
				Assert.AreEqual(medLab.IsPreliminaryResult,isPreliminary);
				Assert.AreEqual(medLab.ListMedLabResults.Count,count);
			}
		}

		///<summary>For who has only the patient and the specimen: the patient's list says which report it is.</summary>
		[TestMethod]
		public void OneOrder_AndTheOrdersOfASpecimen_AreTheSame() {
			string ShowOrders(IEnumerable<MedLab> enumerableMedLabs) => string.Join(", ",enumerableMedLabs.Select(x => x.MedLabNum+" "+x.ObsTestDescript+" "+x.ListMedLabResults.Count));
			string direct;
			using(Rig rigDirect=new Rig(isApi:false)) {
				direct=ShowOrders(MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","F1"));
				Assert.IsTrue(MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","F1").Count>1);
			}
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathReport]=x => MakeReport();
			rig.Practice.DictLists["/api/v1/medlabs/Orders"]=x => {
				JsonObject jsonObject=ListsPractice.MakePage(x,new List<JsonObject> { ScreenPractice.ToNode(new MedLabOrder { MedLabNum=_medLabNumFirst,PatNum=_patient.PatNum,SpecimenID="S1",SpecimenIDFiller="F1",
					DateTimeReported=PracticeClock.ToApi(_dateTime),DateTimeEntered=PracticeClock.ToApi(_dateTime) }) });
				jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(_patient.PatNum) };
				return jsonObject;
			};
			Assert.AreEqual(direct,ShowOrders(MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","F1")));
			Assert.AreEqual("/medlabs/Orders?PatNum="+_patient.PatNum+"&Limit=1000&Offset=0\n/medlabs/"+_medLabNumFirst+"/Report",rig.TakeAsked());
			Assert.AreEqual(0,MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","another").Count);
			Assert.AreEqual(_medLabNumFirst,MedLabs.GetOne(_medLabNumFirst).MedLabNum);
		}

		[TestMethod]
		public void ThePrintedGrid_IsTheSame_FromOneQuestion() {
			MedLab medLab=Crud.MedLabCrud.SelectOne(_medLabNumFirst);
			List<string> Print() => OpenPmsDentalBusiness.SheetFramework.SheetDataTableUtil.GetDataTableForGridType(null,null,"MedLabResults",null,medLab).Rows.Cast<System.Data.DataRow>().Select(x => string.Join("|",x.ItemArray)).ToList();
			List<string> listDirect;
			using(Rig rigDirect=new Rig(isApi:false)) {
				listDirect=Print();
			}
			Assert.IsTrue(listDirect.Count>1,string.Join("\n",listDirect));
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathReport]=x => MakeReport();
			List<string> listApi=Print();
			CollectionAssert.AreEqual(listDirect,listApi,"Database:\n"+string.Join("\n",listDirect)+"\nAPI:\n"+string.Join("\n",listApi));
			Assert.AreEqual("/medlabs/"+_medLabNumFirst+"/Report",rig.TakeAsked());
		}

		///<summary>The words are the window's own; whether something differs is the service's word: it knows the merged charts, and compares what this user is not shown.</summary>
		[TestMethod]
		public void WhoseTheMessageIs_IsTheServicesWord() {
			string GetWarning(List<string> listLines) => listLines.Find(x => x.StartsWith("labelMessagePatient",StringComparison.Ordinal))!;
			string warning;
			using(Rig rigDirect=new Rig(isApi:false)) {
				Patient patient=Patients.GetPat(_patient.PatNum);
				patient.Birthdate=new DateTime(1981,1,1);
				warning=GetWarning(ShowFromDatabase(patient));
			}
			StringAssert.Contains(warning,"another birth date");
			using Rig rig=new Rig(isApi:true);
			Assert.AreEqual(warning,GetWarning(Show(OpenFromApi(rig,MakeReport("Birthdate")))));
			StringAssert.Contains(GetWarning(Show(OpenFromApi(rig,MakeReport("NameAndBirthdate")))),"another name and birth date");
			JsonObject jsonObject=MakeReport();
			jsonObject["Patient"]!["LName"]="Birch";//the chart was merged, and the message has the name of the other one: the service says that it is the same patient
			Assert.AreEqual("labelMessagePatient= hidden",GetWarning(Show(OpenFromApi(rig,jsonObject))));
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => new MedLabReportData(MakeReport("Address"))).Code,"A warning that is not understood is not left out.");
			jsonObject=MakeReport();
			((JsonObject)jsonObject["Reports"]![0]!).Remove("PatientDifference");
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => new MedLabReportData(jsonObject)).Code,"Missing is not the same patient.");
		}

		[TestMethod]
		public void TheHistoryOfAResult_NeedsNoQuestion() {
			List<string> Read(FormMedLabResultHist form) {
				List<string> listRows=new List<string>();
				Assert.AreEqual("",string.Join(" | ",WindowRig.Run(() => {
					using(form) {
						Assert.AreNotEqual(IntPtr.Zero,form.Handle);
						WindowRig.Call(form,"FormMedLabResultHist_Load");
						listRows=GetRows(WindowRig.Get<GridOD>(form,"gridResultHist"));
					}
				})));
				return listRows;
			}
			List<string> listDirect;
			using(Rig rigDirect=new Rig(isApi:false)) {
				listDirect=Read(new FormMedLabResultHist { PatientCur=_patient,MedLabResultCur=MedLabs.GetForPatAndSpecimen(_patient.PatNum,"S1","F1").SelectMany(x => x.ListMedLabResults).First(x => x.ObsID=="001") });
			}
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathReport]=x => MakeReport();
			MedLabReportData medLabReportData=MedLabReportData.Read(_medLabNumFirst)!;
			rig.TakeAsked();
			List<string> listApi=Read(new FormMedLabResultHist { PatientCur=_patient,MedLabReportDataCur=medLabReportData,MedLabResultCur=medLabReportData.MedLabs.SelectMany(x => x.ListMedLabResults).First(x => x.ObsID=="001") });
			CollectionAssert.AreEqual(listDirect,listApi,string.Join("\n",listDirect)+"\nAPI:\n"+string.Join("\n",listApi));
			Assert.AreEqual(2,listApi.Count);
			Assert.AreEqual("",rig.TakeAsked());
		}

		///<summary>Each file once; one that is gone, and one that this user may not see, say so in their place.</summary>
		[TestMethod]
		public void TheMessages_AreReadOnceEach() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[PathReport]=x => MakeReport();
			MedLabReportData medLabReportData=MedLabReportData.Read(_medLabNumFirst)!;
			long medLabNumNewest=medLabReportData.MedLabs[0].MedLabNum;
			rig.Practice.DictLists["/api/v1/medlabs/"+medLabNumNewest+"/Message"]=x => new JsonObject { ["Text"]="MSH|sample",["ModifiedAt"]="2026-12-01T09:00:00-08:00" };
			rig.Practice.DictLists["/api/v1/medlabs/"+_medLabNumFirst+"/Message"]=x => new JsonObject { ["Text"]="",["ModifiedAt"]=null,["IsLeftOut"]=true };
			rig.TakeAsked();
			List<MedLabMessageShown> listMessages=MedLabMessageShown.ReadAll(medLabReportData.MedLabs);
			Assert.AreEqual("/medlabs/"+medLabNumNewest+"/Message\n/medlabs/"+_medLabNumFirst+"/Message",rig.TakeAsked());
			Assert.AreEqual("MedLabHL7/last.txt|MSH|sample|",listMessages[0].FileName+"|"+listMessages[0].Text+"|"+listMessages[0].Reason);
			Assert.AreEqual("The message isn't shown: it holds details that you have no permission to see.",listMessages[1].Reason);
			Assert.AreEqual("",listMessages[1].Text);
		}

		///<summary>A birth date that this user is not shown is no difference, and nothing says that it is the same or another.</summary>
		[TestMethod]
		public void AHiddenBirthDate_IsNotCompared() {
			using Rig rig=new Rig(isApi:true);
			JsonObject jsonObject=MakeReport();
			((JsonObject)jsonObject["Patient"]!).Remove("Birthdate");
			Patient patient=new MedLabReportData(jsonObject).Patient!;
			MedLabMessagePatient medLabMessagePatient=MedLabPatientCheck.Read(PID);
			Assert.AreEqual(new DateTime(1980,2,10),medLabMessagePatient.Birthdate);
			Assert.AreEqual("",MedLabPatientCheck.GetDifferenceAmong(medLabMessagePatient,new List<Patient> { patient }));
			patient.LName="Birch";
			Assert.AreEqual("name",MedLabPatientCheck.GetDifferenceAmong(medLabMessagePatient,new List<Patient> { patient }));
			Assert.IsFalse(MedLabPatientCheck.GetBirthdateShown(medLabMessagePatient.Birthdate,patient).Contains("different"));
			jsonObject=MakeReport();
			jsonObject["Patient"]!["Birthdate"]=null;//none is stored: that is known, and another one than the message has
			Assert.AreEqual("birth date",MedLabPatientCheck.GetDifferenceAmong(medLabMessagePatient,new List<Patient> { new MedLabReportData(jsonObject).Patient! }));
		}
	}
}
