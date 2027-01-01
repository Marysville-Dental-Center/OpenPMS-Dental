// READS-RECALLS, part 7 (docs/port-notes/READS-RECALLS.md): Patient Status Setter, the receivers of postcards and the patients to export, each window's rows read once from a scratch database and once from the
// stand-in of the API, there in pages of two; the A/R Manager's accounts in all their pages; and no list in part when a page does not come. Synthetic data only.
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
using OpenPmsDentalBusiness.Api.PatientLists;
using static OpenPmsApi.Tests.ListWindowRig;
using Crud=OpenPmsDentalBusiness.Crud;
using Patient=OpenPmsDentalBusiness.Patient;
using PatientStatus=OpenPmsDentalBusiness.PatientStatus;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class PatientListWindowTests {
		private const string STATUS="/api/v1/patients/ForStatus";
		private const string MAILING="/api/v1/patients/ForMailing";
		private const string ACCOUNTS="/api/v1/accountmodules/Receivables";
		private static readonly string _dbName=ScratchDb.NewName();
		private static string? _skipReason;
		private static string _folderTemp="";
		private static long _provNum;
		///<summary>By name, as the lists are.</summary>
		private static readonly List<Patient> _listPatients=new List<Patient>();

		private sealed class Rig:ListWindowRig {
			public Rig(bool isApi):base(_dbName,ApiArea.Patients,isApi) {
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
			_folderTemp=Directory.CreateTempSubdirectory("OpmsPatLists").FullName;
			LocalWindowSizes.PathOverride=Path.Combine(_folderTemp,"WindowSizes.txt");//not this computer's own
			ScratchDb.Create(_dbName);
			foreach(PrefName prefName in new[] { PrefName.EasyNoClinics,PrefName.EasyHidePublicHealth }) {
				Prefs.UpdateBoolNoCache(prefName,true);
			}
			Cache.Refresh(InvalidType.AllLocal);
			_provNum=Crud.ProviderCrud.Insert(new Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			Cache.Refresh(InvalidType.AllLocal);
			foreach(string lName in new[] { "Alder","Birch","Cedar" }) {
				Patient patient=new Patient { LName=lName,FName="Pat",MiddleI="Q",PatStatus=PatientStatus.Patient,Birthdate=new DateTime(1980,3,4),PriProv=lName=="Cedar" ? 0 : _provNum,Email=lName.ToLowerInvariant()+"@example.com",
					Address="1 "+lName+" St",City="Sampleville",State="CA",Zip="90001",BillingType=Defs.GetDefsForCategory(DefCat.BillingTypes,true)[0].DefNum };
				patient.PatNum=Crud.PatientCrud.Insert(patient);
				patient.Guarantor=patient.PatNum;
				Crud.PatientCrud.Update(patient);
				_listPatients.Add(patient);
			}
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

		private static JsonObject MakeMailing(Dictionary<string,string> dictQuery) {
			return ListsPractice.MakePage(dictQuery,_listPatients.Select(x => new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["Preferred"]="",["Birthdate"]="1980-03-04",["AgeYears"]=46,
				["Email"]=x.Email,["Address"]=x.Address,["Address2"]="",["City"]=x.City,["State"]=x.State,["Zip"]=x.Zip,["Country"]="",["PatStatus"]="Patient",["PreferContactMethod"]="None",["ClinicNum"]=null,
				["DateLastVisit"]=null,["DateNextAppointment"]=null,["NextAptNum"]=null,
				["Guarantor"]=x.PatNum,["GuarantorLName"]=x.LName,["GuarantorFName"]=x.FName,["GuarantorPreferred"]="" }).ToList(),2);
		}

		[TestMethod]
		public void PatientStatusSetter_IsTheSame_InAllItsPages() {
			DateTime dateSince=DateTime.Today.AddYears(-2);
			(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormPatientStatusTool(),"FormPatientStatusTool_Load","gridMain","FillGrid",x => { },STATUS,
				x => ListsPractice.MakePage(x,_listPatients.Select(y => new JsonObject { ["PatNum"]=y.PatNum,["LName"]=y.LName,["FName"]=y.FName,["MiddleI"]=y.MiddleI,["PatStatus"]="Patient",["Birthdate"]="1980-03-04",
					["ClinicNum"]=null }).ToList(),2));
			Assert.AreEqual(3,listRows.Count);
			string question="/patients/ForStatus?PatStatus=Patient&Since="+dateSince.ToString("yyyy-MM-dd")+"&Without=TreatmentPlanned,Completed,Appointments";
			Assert.AreEqual(question+"\n"+question+"&Offset=2",asked);
		}

		///<summary>Cedar has no primary provider.</summary>
		[TestMethod]
		public void PatientsToExport_AreTheSame_InAllTheirPages() {
			List<string>[] arrayRows=new List<string>[2];
			for(int i=0;i<2;i++) {
				using Rig rig=new Rig(isApi:i==1);
				List<int?> listOffsets=new List<int?>();
				rig.Kit?.Api.Serve(ApiOperations.ListPatientsForExport,call => {
					int offset=(int?)call.Body["Offset"]??0;
					listOffsets.Add((int?)call.Body["Offset"]);
					return new JsonObject { ["Items"]=ScreenPractice.ToArray(_listPatients.Skip(offset).Take(2).Select(x => new JsonObject { ["PatNum"]=x.PatNum,["LName"]=x.LName,["FName"]=x.FName,["PriProv"]=x.PriProv,
						["ClinicNum"]=null,["SiteNum"]=null })),["HasMore"]=offset==0,["ServerDateTime"]="2026-12-28T09:00:00Z" };
				});
				InWindow(() => new FormEhrPatientExport(),"FormEhrPatientExport_Load",form => {
					WindowRig.Call(form,"FillGridMain");
					arrayRows[i]=GetRows(WindowRig.Get<GridOD>(form,"gridMain"));
				});
				if(i==1) {
					CollectionAssert.AreEqual(new int?[] { null,2 },listOffsets);
				}
			}
			CollectionAssert.AreEqual(arrayRows[0],arrayRows[1],string.Join("\n",arrayRows[0])+"\n"+string.Join("\n",arrayRows[1]));
			Assert.AreEqual(3,arrayRows[1].Count);
			StringAssert.StartsWith(arrayRows[1][0].Substring(arrayRows[1][0].IndexOf('|')),"|Alder, Pat|DocS");
		}

		[TestMethod]
		public void ReceiversOfPostcards_AreTheSame_InAllTheirPages() {
			(List<string> listRows,string asked)=CompareBoth(x => new Rig(x),() => new FormAdvertisingPatientList(AdvertisingType.Postcards),"FillFilters","gridMain","butRefreshPatientFilters_Click",
				x => WindowRig.Get<OpenPmsDental.UI.CheckBox>(x,"checkHidePatientsNotSeenSince").Checked=false,MAILING,MakeMailing);
			Assert.AreEqual(3,listRows.Count);
			Assert.AreEqual("/patients/ForMailing?PatStatuses=Patient&AgeFrom=1&AgeTo=110\n/patients/ForMailing?PatStatuses=Patient&AgeFrom=1&AgeTo=110&Offset=2",asked);
		}

		///<summary>A mistyped age counted as 0: with it as the youngest, children too got the postcards.</summary>
		[TestMethod]
		public void ReceiversOfPostcards_WithAMistypedAge_AreNotListed() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[MAILING]=MakeMailing;
			List<string> listMessages=InWindow(() => new FormAdvertisingPatientList(AdvertisingType.Postcards),"FillFilters",form => {
				rig.TakeAsked();
				foreach(string name in new[] { "textPatientAgeFrom","textPatientAgeTo" }) {
					WindowRig.Get<System.Windows.Forms.Control>(form,"textPatientAgeFrom").Text="18";
					WindowRig.Get<System.Windows.Forms.Control>(form,"textPatientAgeTo").Text="65";
					WindowRig.Get<System.Windows.Forms.Control>(form,name).Text="6o";
					WindowRig.Call(form,"butRefreshPatientFilters_Click");
					Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count,name);
				}
				Assert.AreEqual("",rig.TakeAsked());
			});
			Assert.AreEqual(2,listMessages.Count,string.Join("\n",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains("Please fix data entry errors first.")),string.Join("\n",listMessages));
		}

		///<summary>Half a list would leave patients out without a word.</summary>
		[TestMethod]
		public void WhenAPageDoesNotCome_ThereIsNoList_AndTheReasonIsSaid() {
			using Rig rig=new Rig(isApi:true);
			rig.Practice.DictLists[MAILING]=x => {
				rig.Practice.CodeRefusal="forbidden";//from the second page on
				return MakeMailing(x);
			};
			List<string> listMessages=InWindow(() => new FormAdvertisingPatientList(AdvertisingType.Postcards),"FillFilters",form => {
				WindowRig.Call(form,"butRefreshPatientFilters_Click");
				Assert.AreEqual(0,WindowRig.Get<GridOD>(form,"gridMain").ListGridRows.Count);
			});
			Assert.AreEqual(1,listMessages.Count,string.Join("\n",listMessages));
		}

		[TestMethod]
		public void Accounts_ComeInAllTheirPages_EachOnce() {
			using Rig rig=new Rig(isApi:true);
			JsonObject MakeAccount(long patNum) => new JsonObject { ["PatNum"]=patNum,["LName"]="Sample",["FName"]="Bo",["MiddleI"]="",["Preferred"]="",["ClinicNum"]=null,["PriProv"]=3,["BillingType"]=21,["Bal_0_30"]=10m,
				["Bal_31_60"]=20m,["Bal_61_90"]=30m,["BalOver90"]=40m,["BalTotal"]=100m,["InsEst"]=25.5m,["PayPlanDue"]=5m,["DateLastPay"]=null,["DateLastProc"]=null,["DateBalBegan"]=null,["HasInsPending"]=true,
				["HasUnreceivedClaim"]=false,["HasUnsentProcs"]=false,["HasAddress"]=true,["IsAdult"]=true,["LastTransType"]=null,["LastTransDateTime"]=null,["LastStatusType"]=null,["LastStatusDateTime"]=null,["DateTimeSuspended"]=null,["ServiceType"]=null };
			rig.Practice.DictLists[ACCOUNTS]=x => ListsPractice.MakePage(x,new long[] { 5,6,6,7 }.Select(MakeAccount).ToList(),2);//6 moved while the pages were read
			CollectionAssert.AreEqual(new long[] { 5,6,7 },PatientListCalls.GetReceivableAccounts(0).Select(x => x.PatNum).ToList());
			Assert.AreEqual("/accountmodules/Receivables\n/accountmodules/Receivables?Offset=2",rig.TakeAsked());//without clinics no clinic is named
		}

		///<summary>The whole list as the window works with it: the API tells neither birth dates nor addresses, but whether they are good. The window looked for the date and the address, so that every account was
		///marked as invalid and none could be sent.</summary>
		[TestMethod]
		public void Accounts_AreMarkedAndLeftOut_ByWhatTheApiSaysOfThem() {
			using Rig rig=new Rig(isApi:true);
			JsonObject MakeAccount(long patNum,bool isAdult,bool hasAddress) => new JsonObject { ["PatNum"]=patNum,["LName"]="Sample"+patNum,["FName"]="Bo",["MiddleI"]="",["Preferred"]="",["ClinicNum"]=null,["PriProv"]=_provNum,
				["BillingType"]=_listPatients[0].BillingType,["Bal_0_30"]=10m,["Bal_31_60"]=20m,["Bal_61_90"]=30m,["BalOver90"]=40m,["BalTotal"]=100m,["InsEst"]=25.5m,["PayPlanDue"]=5m,["DateLastPay"]=null,["DateLastProc"]=null,
				["DateBalBegan"]=null,["HasInsPending"]=false,["HasUnreceivedClaim"]=false,["HasUnsentProcs"]=false,["HasAddress"]=hasAddress,["IsAdult"]=isAdult,["LastTransType"]=null,["LastTransDateTime"]=null,
				["LastStatusType"]=null,["LastStatusDateTime"]=null,["DateTimeSuspended"]=null,["ServiceType"]=null };
			rig.Practice.DictLists[ACCOUNTS]=x => ListsPractice.MakePage(x,new List<JsonObject> { MakeAccount(5,true,true),MakeAccount(6,false,true),MakeAccount(7,true,false),MakeAccount(8,false,false),MakeAccount(9,true,true) },2);
			InWindow(() => new FormArManager(),"SetFormText",form => {
				WindowRig.Set(form,"_listClinics",new List<OpenPmsDentalBusiness.Clinic> { Clinics.GetPracticeAsClinicZero("Unassigned") });
				WindowRig.Set(form,"_listProviders",Providers.GetDeepCopy(true));
				foreach(string name in new[] { "comboProvsUnsent","comboBillTypes" }) {
					OpenPmsDental.UI.ComboBox combo=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,name);
					combo.IncludeAll=true;
					combo.IsAllSelected=true;
				}
				WindowRig.Call(form,"RefreshAll");
				OpenPmsDental.UI.ComboBox comboAge=WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboUnsentAccountAge");
				comboAge.Items.Add("Any Balance");
				comboAge.SelectedIndex=0;
				WindowRig.CallThis(form,"FillGridUnsent",false);
				List<PatAging> listPatAgings=WindowRig.Get<List<PatAging>>(form,"_listPatAgingUnsentAll");
				List<GridRow> listGridRows=WindowRig.Get<GridOD>(form,"gridUnsent").ListGridRows.ToList();
				Assert.AreEqual(5,listGridRows.Count);
				System.Drawing.Color colorInvalid=System.Drawing.Color.FromArgb(255,255,230,234);
				CollectionAssert.AreEqual(new long[] { 6,7,8 },listGridRows.Where(x => x.Cells.Any(y => y.ColorBackG==colorInvalid)).Select(x => listPatAgings[(int)x.Tag!].PatNum).ToList(),"Only these are marked.");
				List<long> listPatNumsLeftOut=new List<long>();
				CollectionAssert.AreEqual(new[] { "Invalid birthdate or under the age of 18","Bad address" },FormArManager.LeaveOutNotSendable(listPatAgings,listPatNumsLeftOut));
				CollectionAssert.AreEqual(new long[] { 5,9 },listPatAgings.Select(x => x.PatNum).Except(listPatNumsLeftOut).ToList(),"These are sent.");
				WindowRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkExcludeBadAddress").Checked=true;
				WindowRig.CallThis(form,"FillGridUnsent",false);
				CollectionAssert.AreEqual(new long[] { 5,6,9 },WindowRig.Get<GridOD>(form,"gridUnsent").ListGridRows.Select(x => listPatAgings[(int)x.Tag!].PatNum).ToList(),"The box leaves out the bad addresses alone.");
			});
			string source=File.ReadAllText(Path.Combine(ApiAreaTests.FindRepoRoot(),"OpenPmsDental","Forms","FormArManager.cs"));
			Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(source,@"\.(Birthdate|Address|Zip)\b"),"The account says it itself (IsAdult, HasAddress).");
		}
	}
}
