// READS-EHR, part 6 (docs/port-notes/READS-EHR.md): Medical Labs from the database and through the stand-in of the API: the same rows for each filter, with one question for the list. Synthetic data only.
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
using static OpenPmsApi.Tests.ListWindowRig;
using Clinic=OpenPmsDentalBusiness.Clinic;
using Crud=OpenPmsDentalBusiness.Crud;
using MedLab=OpenPmsDentalBusiness.MedLab;
using MedLabResult=OpenPmsDentalBusiness.MedLabResult;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MedLabWindowTests {
		private const string ORDERS="/api/v1/medlabs/Orders";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static Patient _patientAlder=null!;
		private static Patient _patientBirch=null!;
		private static Clinic _clinicNorth=null!;
		private static Clinic _clinicSouth=null!;

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Clinical,isApi) {
			}
		}

		#region The practice
		private static Clinic AddClinic(string abbr,string account) {
			Clinic clinic=new Clinic { Abbr=abbr,Description="Sample "+abbr,MedLabAccountNum=account };
			clinic.ClinicNum=Crud.ClinicCrud.Insert(clinic);
			return clinic;
		}

		private static Patient AddPatient(string lName) {
			Patient patient=new Patient { LName=lName,FName="Pat",MiddleI="Q",Preferred="Patty",PatStatus=PatientStatus.Patient,PriProv=Providers.GetFirstOrDefault(x => !x.IsHidden).ProvNum,
				BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
			patient.PatNum=Crud.PatientCrud.Insert(patient);
			patient.Guarantor=patient.PatNum;
			Crud.PatientCrud.Update(patient);
			return patient;
		}

		///<param name="resultStatus">Of the one result.</param>
		private static void AddLab(Patient? patient,string specimen,string account,string test,DateTime dateTimeReported,ResultStatus labStatus=ResultStatus.F,ResultStatus resultStatus=ResultStatus.F,bool isStatusMissing=false) {
			long medLabNum=Crud.MedLabCrud.Insert(new MedLab { PatNum=patient?.PatNum??0,ProvNum=patient?.PriProv??0,SpecimenID=specimen,SpecimenIDFiller="F"+specimen,PatAccountNum=account,ObsTestID=test,ObsTestDescript=test,
				DateTimeReported=dateTimeReported,DateTimeEntered=dateTimeReported.AddDays(-2),ResultStatus=labStatus,OriginalPIDSegment="PID|1",FileName="sample.txt" });
			if(isStatusMissing) {
				DataCore.NonQ("UPDATE medlab SET ResultStatus='' WHERE MedLabNum="+POut.Long(medLabNum));
			}
			Crud.MedLabResultCrud.Insert(new MedLabResult { MedLabNum=medLabNum,ObsID="001",ObsText="Sample",ObsValue="1",ResultStatus=resultStatus });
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsMedLabs").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			Cache.Refresh(InvalidType.AllLocal);
			Prefs.UpdateBoolNoCache(PrefName.EasyNoClinics,false);
			Prefs.UpdateBoolNoCache(PrefName.MedLabReconcileDone,true);
			_clinicNorth=AddClinic("North","AB1");
			_clinicSouth=AddClinic("South","0123");
			Cache.Refresh(InvalidType.AllLocal);
			_patientAlder=AddPatient("Alder");
			_patientBirch=AddPatient("Birch");
			DateTime dateTime=DateTime.Today.AddDays(-5).AddHours(9);
			AddLab(_patientAlder,"S1","AB1","Sample test A",dateTime);//two tests on one specimen are one row
			AddLab(_patientAlder,"S1","AB1","Sample test B",dateTime);
			AddLab(_patientAlder,"S2","0123","Sample test C",dateTime.AddDays(1),resultStatus:ResultStatus.P);//preliminary by its result alone
			AddLab(_patientBirch,"S3","123","Sample test D",dateTime.AddDays(2),isStatusMissing:true);//of no clinic: another number than South's
			AddLab(null,"S4,5","AB1","Sample test E",dateTime.AddDays(3));
			AddLab(_patientBirch,"S6","AB1","Sample test F",dateTime.AddMonths(-6));//before the three months
		}

		[ClassCleanup]
		public static void ClassCleanup() {
			if(_skipReason==null) {
				ScratchDb.Drop(_dbName);
				LocalWindowSizes.PathOverride=null;
				Directory.Delete(_folderTemp,recursive:true);
			}
			Prefs.ClearCache();//the other tests of this assembly have no database
			Clinics.ClearCache();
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
			string? Get(string name) => dictQuery.GetValueOrDefault(name);
			List<MedLab> listMedLabs=Crud.MedLabCrud.SelectMany("SELECT * FROM medlab");
			HashSet<long> hashSetMissing=Crud.MedLabCrud.SelectMany("SELECT * FROM medlab WHERE ResultStatus=''").Select(x => x.MedLabNum).ToHashSet();
			List<MedLabResult> listResults=Crud.MedLabResultCrud.SelectMany("SELECT * FROM medlabresult");
			List<JsonObject> listRows=new List<JsonObject>();
			foreach(List<MedLab> listOfRow in listMedLabs.GroupBy(x => (x.PatNum,x.ProvNum,x.SpecimenID)).Select(x => x.OrderBy(y => y.DateTimeReported).ThenBy(y => y.MedLabNum).ToList())
				.OrderByDescending(x => x.Last().DateTimeReported).ThenBy(x => x[0].SpecimenID,StringComparer.Ordinal))
			{
				MedLab medLab=listOfRow.Last();
				long clinicNum=new[] { _clinicNorth,_clinicSouth }.FirstOrDefault(x => x.MedLabAccountNum==medLab.PatAccountNum)?.ClinicNum??0;
				if((medLab.PatNum==0 ? Get("Unmatched")==null : Get("Unmatched")=="Only" || (Get("PatNum")??medLab.PatNum.ToString())!=medLab.PatNum.ToString())
					|| (Get("ClinicNums")??clinicNum.ToString())!=clinicNum.ToString() || (Get("DateFrom")!=null && medLab.DateTimeReported.Date<DateTime.Parse(Get("DateFrom")!))
					|| (Get("DateTo")!=null && medLab.DateTimeReported.Date>DateTime.Parse(Get("DateTo")!)))
				{
					continue;
				}
				Patient? patient=new[] { _patientAlder,_patientBirch }.FirstOrDefault(x => x.PatNum==medLab.PatNum);
				listRows.Add(ScreenPractice.ToNode(new MedLabOrder { MedLabNum=medLab.MedLabNum,PatNum=medLab.PatNum==0 ? (long?)null : medLab.PatNum,LName=patient?.LName??"",FName=patient?.FName??"",MiddleI=patient?.MiddleI??"",
					ProvNum=medLab.ProvNum==0 ? (long?)null : medLab.ProvNum,ClinicNum=clinicNum==0 ? (long?)null : clinicNum,SpecimenID=medLab.SpecimenID,SpecimenIDFiller=medLab.SpecimenIDFiller,
					DateTimeReported=PracticeClock.ToApi(medLab.DateTimeReported),DateTimeEntered=PracticeClock.ToApi(listOfRow.Min(x => x.DateTimeEntered)),
					ResultStatus=hashSetMissing.Contains(medLab.MedLabNum) ? null : medLab.ResultStatus.ToString(),
					IsPreliminary=medLab.ResultStatus==ResultStatus.P || listResults.Any(x => x.MedLabNum==medLab.MedLabNum && x.ResultStatus==ResultStatus.P),
					ObsTestDescripts=listOfRow.Select(x => x.ObsTestDescript).Distinct().OrderBy(x => x,StringComparer.Ordinal).ToList() }));
			}
			JsonObject jsonObject=ListsPractice.MakePage(dictQuery,listRows);
			if(Get("Limit")=="0") {
				jsonObject["Items"]=new JsonArray();
			}
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=AppointmentCalls.ToArray(new[] { _patientAlder.PatNum,_patientBirch.PatNum }.ToList()) };
			return jsonObject;
		}
		#endregion The practice

		private static string From => "DateFrom="+DateTime.Today.AddMonths(-3).ToString("yyyy-MM-dd");

		///<summary>The clinic chosen, the boxes, and whose labs.</summary>
		private static void Choose(Form form,string clinic,bool isIncluded=false,bool isOnly=false,Patient? patient=null) {
			WindowRig.Set(form,"_patientSelected",patient!);
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkIncludeNoPat").Checked=isIncluded;
			WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkOnlyNoPat").Checked=isOnly;
			OpenPmsDental.UI.ComboBox comboBox=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboClinic");
			comboBox.SelectedIndex=Enumerable.Range(0,comboBox.Items.Count).Single(x => comboBox.Items.GetTextShowingAt(x)==clinic);
		}

		[TestMethod]
		public void TheList_IsTheSame_ForEachFilter() {
			foreach((string specimens,string query,Action<Form> actionChoose) in new (string,string,Action<Form>)[] {
				("S3,S2,S1",From,x => Choose(x,"All")),
				("S4,5,S3,S2,S1","Unmatched=Also&"+From,x => Choose(x,"All",isIncluded:true)),
				("S4,5","Unmatched=Only&"+From,x => Choose(x,"All",isIncluded:true,isOnly:true)),
				("S2,S1","PatNum="+_patientAlder.PatNum+"&"+From,x => Choose(x,"All",patient:_patientAlder)),
				("S1",From+"&ClinicNums="+_clinicNorth.ClinicNum,x => Choose(x,"Sample North")),
				("S2",From+"&ClinicNums="+_clinicSouth.ClinicNum,x => Choose(x,"Sample South")),
				("S3",From+"&ClinicNums=0",x => Choose(x,"Unassigned")) })
			{
				(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormMedLabs(),"FormMedLabs_Load","gridMain","FillGrid",actionChoose,ORDERS,MakeOrders);
				Assert.AreEqual(specimens,string.Join(",",listRows.Select(x => x.Split('|')[5])),query);
				if(asked!="") {//the last is what was chosen; the window asked when it was opened
					Assert.AreEqual("/medlabs/Orders?"+query,asked.Split('\n').Last());
				}
				foreach(string row in listRows) {
					string[] arrayCells=row.Split('|');
					Assert.AreEqual(arrayCells[5]=="S3" ? "" : MedLabs.GetStatusDescript(arrayCells[5]=="S2" ? ResultStatus.P : ResultStatus.F),arrayCells[2],row);
					Assert.AreEqual(arrayCells[5]=="S4,5" ? "" : "Pat Q "+(arrayCells[5]=="S3" ? "Birch" : "Alder"),arrayCells[3],row);
				}
			}
		}

		///<summary>The clinics in the list from the API are without their account numbers at the laboratory: the window opens all the same, and names the clinic of each order from the answer.</summary>
		[TestMethod]
		public void WithClinicsWithoutTheirAccountNumbers_EachOrderHasItsClinic() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORDERS]=MakeOrders;
			Clinics.GetDeepCopy();//they are here
			IRowsCache rowsCache=BankNumbersLeftOut.GetCache(typeof(Clinics),typeof(Clinic));
			List<TableBase> listRowsWas=rowsCache.GetRowsKept();
			try {
				List<TableBase> listRows=rowsCache.GetRowsKept();
				foreach(Clinic clinic in listRows.Cast<Clinic>()) {
					clinic.MedLabAccountNum="";
					BankNumbersLeftOut.LeaveOut(clinic,nameof(Clinic.MedLabAccountNum));
				}
				rowsCache.FillFromRows(listRows);
				Assert.ThrowsExactly<ColumnNotKnownException>(() => Clinics.GetDeepCopy()[0].MedLabAccountNum.ToString());
				InWindow(() => new FormMedLabs(),"FormMedLabs_Load",form => {
					GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
					Choose(form,"All");
					WaitUntil(() => grid.ListGridRows.Count==3,"the list");
					Assert.AreEqual("S3: S2:Sample South S1:Sample North",string.Join(" ",grid.ListGridRows.Select(x => ((MedLabOrderShown)x.Tag).SpecimenID+":"+x.Cells[7].Text)));
					rig.TakeAsked();
					Choose(form,"Sample North");
					WaitUntil(() => grid.ListGridRows.Count==1,"one clinic's");
					Assert.AreEqual("/medlabs/Orders?"+From+"&ClinicNums="+_clinicNorth.ClinicNum,rig.TakeAsked().Split('\n').Last());
				});
			}
			finally {
				rowsCache.FillFromRows(listRowsWas);
			}
		}

		///<summary>Also one whose specimen number has a comma: it opened nothing.</summary>
		[TestMethod]
		public void ARow_OpensTheReportsOfItsSpecimen() {
			using Rig rig=new Rig(isApi:false);
			InWindow(() => new FormMedLabs(),"FormMedLabs_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				Choose(form,"All",isIncluded:true);
				Assert.AreEqual("S4,5:1 S3:1 S2:1 S1:2",string.Join(" ",grid.ListGridRows.Select(x => {
					MedLabOrderShown medLabOrderShown=(MedLabOrderShown)x.Tag;
					return medLabOrderShown.SpecimenID+":"+MedLabs.GetForPatAndSpecimen(medLabOrderShown.PatNum,medLabOrderShown.SpecimenID,medLabOrderShown.SpecimenIDFiller).Count;
				})));
			});
		}

		///<summary>What changed elsewhere is only said; Refresh asks in any case.</summary>
		[TestMethod]
		public void Refresh_ReadsAgain_AndRowsStayWhereTheyAre() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORDERS]=MakeOrders;
			InWindow(() => new FormMedLabs(),"FormMedLabs_Load",form => {
				GridOD grid=WindowRig.Get<GridOD>(form,"gridMain");
				Choose(form,"All");
				WaitUntil(() => grid.ListGridRows.Count==3,"the list");
				Pump();
				grid.SetSelected(1,true);
				rig.TakeAsked();
				rig.Happens("medlab.created",_patientAlder.PatNum);
				Pump(300);
				Assert.AreEqual("",rig.TakeAsked());
				WindowRig.Call(form,"butRefresh_Click");
				WaitUntil(() => rig.Kit!.Server.GetRequests().Count>0,"the question");
				Pump(300);
				Assert.AreEqual("/medlabs/Orders?"+From,rig.TakeAsked());
				CollectionAssert.AreEqual(new[] { 1 },grid.SelectedIndices);
			});
		}

		[TestMethod]
		public void HowManyHaveNoPatient_IsTheCountAlone_AndAnAnswerThatCannotBeUsedIsRefused() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[ORDERS]=MakeOrders;
			Assert.AreEqual(1,MedLabReads.CountWithoutPatient());
			Assert.AreEqual("/medlabs/Orders?Unmatched=Only&Limit=0",rig.TakeAsked());
			JsonObject jsonObject=MakeOrders(new Dictionary<string,string>());
			jsonObject["Items"]![0]!["ResultStatus"]="Unknown";
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => MedLabReads.ReadOrders(jsonObject)).Code);
			Assert.AreEqual("invalid_answer",Assert.ThrowsExactly<ApiException>(() => MedLabReads.ReadOrders(new JsonObject { ["Items"]="none" })).Code);
		}
	}
}
