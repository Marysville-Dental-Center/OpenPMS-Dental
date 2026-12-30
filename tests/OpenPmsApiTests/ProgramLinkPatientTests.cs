// READS-LINKS (docs/port-notes/READS-LINKS.md): what a program link asks the OpenPMS API for at each start, that the Social Security number and the birth date are asked for only when the link sends one, and
// that nothing is started after a refusal. No database exists in this suite, so a read that still goes there fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.Bridges;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ProgramLinks;
using B=OpenPmsDentalBusiness;
using ProgramL=WpfControls.ProgramL;
using Rows=OpenPmsDentalBusiness.Api.Rows.ApiRowTables;
using Values=OpenPmsDentalBusiness.Api.Rows.ApiRowValues;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ProgramLinkPatientTests {
		private const string SSN="000112222";
		private const string SSN_MASKED="xxxxx2222";
		private const string ASKED="POST /patients/5/ForProgramLink";
		private AreaKit _kit=null!;
		private readonly List<string> _listTold=new List<string>();
		private readonly string _fileOut=Path.Combine(Path.GetTempPath(),"opms-link-"+Guid.NewGuid().ToString("N")+".txt");
		private long _patNumAnswered=5;
		private string _codeRefused="";
		private JsonArray _cards=new JsonArray();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new AreaKit(ApiArea.Patients);
			ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;//the lists in memory are filled here
			SetupListsL.ActionShowOverride=_listTold.Add;
			_kit.Server.FuncRaw=x => {
				if(x.PathAndQuery.EndsWith("/ForProgramLink",StringComparison.Ordinal)) {
					return _codeRefused=="" ? Answer(200,new JsonObject { ["PatNum"]=_patNumAnswered,["SSN"]=SSN,["Birthdate"]="1980-02-10",["LeftOut"]=new JsonArray(),["Properties"]=new JsonArray() })
						: Answer(409,new JsonObject { ["type"]="about:blank",["title"]="The link is switched off.",["status"]=409,["code"]=_codeRefused });
				}
				return x.PathAndQuery.Contains("/creditcards",StringComparison.Ordinal) ? Answer(200,new JsonObject { ["Items"]=_cards.DeepClone() }) : null;
			};
			AddRow(MakePatient(5,"Sampleton","Alex",guarantor:6));
			AddRow(MakePatient(6,"Sampleton","Kim",guarantor:6));
			FillPrograms();
			//What the tags look up in lists in memory.
			B.Providers.FillCacheFromTable(B.Crud.ProviderCrud.ListToTable(new List<B.Provider>(),"Provider"));
			B.Clinics.FillCacheFromTable(B.Crud.ClinicCrud.ListToTable(new List<B.Clinic>()));
		}

		[TestCleanup]
		public void TestCleanup() {
			SetupListsL.ActionShowOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			FillPrograms();
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			File.Delete(_fileOut);
			Assert.IsFalse(listLog.Concat(_listTold).Any(x => x.Contains(SSN) || x.Contains("Sampleton")),"Something of the patient in the log or in a message.");
		}

		private void AddRow<T>(T row) where T:B.TableBase {
			_kit.Rows.AddStored(Rows.Get<T>(),Values.ToJson(Rows.Get<T>(),row));
		}

		private static FakeRawAnswer Answer(int status,JsonObject jsonObject) {
			return new FakeRawAnswer { Status=status,ContentType=status==200 ? "application/json" : "application/problem+json",Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
		}

		private static B.Patient MakePatient(long patNum,string lName,string fName,long guarantor) {
			return new B.Patient { PatNum=patNum,LName=lName,FName=fName,MiddleI="",Preferred="",SSN=SSN_MASKED,Guarantor=guarantor,HmPhone="(555)555-0101" };
		}

		private static void FillPrograms(params B.Program[] arrayPrograms) {
			B.Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(arrayPrograms.ToList(),"Program"));
			B.ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(new List<B.ProgramProperty>(),"ProgramProperty"));
		}

		///<summary>A link of the practice's own that writes a file and then starts a program that does nothing.</summary>
		private B.Program AddLink(string template,string progName="Example") {
			B.Program program=new B.Program { ProgramNum=31,ProgName=progName,ProgDesc="Example viewer",Enabled=true,CommandLine="",FilePath=_fileOut,FileTemplate=template,PluginDllName="",
				Path=Path.Combine(Environment.SystemDirectory,"rundll32.exe") };
			FillPrograms(program);
			return program;
		}

		private string Start(string template) {
			AddLink(template);
			ProgramL.Execute(31,5,() => throw new InvalidOperationException("The database was asked."));
			return File.Exists(_fileOut) ? File.ReadAllText(_fileOut) : "(none) "+string.Join(" ",_listTold);
		}

		[TestMethod]
		public void TheLinksThatSendOneOfTheTwo_AreThoseOfTheTable() {
			string path=Path.Combine(ApiAreaTests.FindRepoRoot(),"docs","specs","api-program-links.tsv");
			List<string[]> listRows=File.ReadAllLines(path).Where(x => x!="" && x[0]!='#').Skip(1).Select(x => x.Split('\t')).Where(x => x[1].StartsWith("ProgramL.cs",StringComparison.Ordinal)).ToList();
			string[] arraySending=listRows.Where(x => new[] { x[3],x[4] }.Any(y => new[] { "yes","always","only" }.Any(z => y.StartsWith(z,StringComparison.Ordinal)))).Select(x => x[0]).ToArray();
			CollectionAssert.AreEquivalent(arraySending.Where(x => x!=B.ProgramName.DemandForce.ToString()).ToArray(),BridgeReads.ProgNamesPrivate.ToArray());
		}

		[TestMethod]
		public void ALink_AsksForTheTwo_OnlyWhenItsTextsHaveATagOfOne_AndEachTimeAnew() {
			Assert.AreEqual("Sampleton (555)555-0101",Start("[LName] [HmPhone]"));
			CollectionAssert.AreEqual(new[] { "GET /patients/5" },_kit.TakeRequests());
			Assert.AreEqual("000112222 19800210",Start("[SSN] [Birthdate_yyyyMMdd]"));
			CollectionAssert.AreEqual(new[] { ASKED,"GET /patients/5" },_kit.TakeRequests());
			Start("[SSN]");
			CollectionAssert.AreEqual(new[] { ASKED,"GET /patients/5" },_kit.TakeRequests());
			Assert.AreEqual(0,_listTold.Count);
		}

		[TestMethod]
		public void ARefusal_IsTold_AndNothingIsWrittenOrStarted() {
			_codeRefused="link_off";
			StringAssert.StartsWith(Start("[SSN]"),"(none)");
			StringAssert.StartsWith(_listTold.Single(),"Example viewer was not started: ");
		}

		///<summary>Where the practice uses clones the server names the original, also for a link that sends neither.</summary>
		[TestMethod]
		public void InPlaceOfAClone_TheOriginalIsSent() {
			_patNumAnswered=6;
			PrefsWith(B.PrefName.ShowFeaturePatientClone,"1",() => {
				Assert.AreEqual("Kim",Start("[NameF]"));
				CollectionAssert.AreEqual(new[] { ASKED,"GET /patients/6" },_kit.TakeRequests());
			});
		}

		private static void PrefsWith(B.PrefName prefName,string value,Action action) {
			B.Pref pref=B.Prefs.GetPref(prefName.ToString());
			string valueWas=pref.ValueString;
			B.Prefs.UpdateValueForKey(new B.Pref { PrefNum=pref.PrefNum,PrefName=pref.PrefName,ValueString=value });
			try {
				action();
			}
			finally {
				B.Prefs.UpdateValueForKey(new B.Pref { PrefNum=pref.PrefNum,PrefName=pref.PrefName,ValueString=valueWas });
			}
		}

		[TestMethod]
		public void WithoutAPatient_NothingIsAsked() {
			AddLink("");
			ProgramL.Execute(31,0,() => throw new InvalidOperationException("The database was asked."));
			Assert.AreEqual(0,_kit.TakeRequests().Count);
		}

		///<summary>The guarantor, the referrals and the cards are asked for only when a tag needs them.</summary>
		[TestMethod]
		public void Tags_OfOthers_AskForThem() {
			Assert.AreEqual("Kim",Start("[GuarantorNameF]"));
			CollectionAssert.AreEqual(new[] { "GET /patients/5","GET /patients/6" },_kit.TakeRequests());
			_cards=new JsonArray(MakeCard(3,"xxxxxxxxxxxx1111",25,"PayConnect"),MakeCard(2,"xxxxxxxxxxxx2222",0,"PayConnect"),MakeCard(4,"xxxxxxxxxxxx3333",10,"XWeb"),
				MakeCard(1,"xxxxxxxxxxxx4444",10,"PayConnect","2020-01-01"),MakeCard(5,"xxxxxxxxxxxx5555",10,"PayConnect","2099-01-01"));
			Assert.AreEqual("xxxxxxxxxxxx1111 exp:05/29, xxxxxxxxxxxx5555 exp:05/29",Start("[MonthlyCardsOnFile]").Replace('X','x').Replace('*','x'));
			CollectionAssert.AreEqual(new[] { "GET /patients/5","GET /creditcards?PatNum=5" },_kit.TakeRequests());
		}

		private static JsonObject MakeCard(long creditCardNum,string number,decimal chargeAmt,string source,string? dateStop=null) {
			return new JsonObject { ["CreditCardNum"]=creditCardNum,["PatNum"]=5,["ItemOrder"]=0,["HasToken"]=true,["CCSource"]=source,["CCNumberMasked"]=number,["CCExpiration"]="2029-05-31",["ChargeAmt"]=chargeAmt,
				["DateStop"]=dateStop };
		}

		[TestMethod]
		public void HouseCalls_HasTheScheduledAppointmentsOfTheDays() {
			void Add(long aptNum,DateTime aptDateTime,B.ApptStatus apptStatus=B.ApptStatus.Scheduled) {
				B.Appointment appointment=new B.Appointment { AptNum=aptNum,PatNum=7,AptDateTime=aptDateTime,AptStatus=apptStatus,ProcDescript="Exam",IsNewPatient=aptNum==1 };
				AddRow(appointment);
			}
			AddRow(MakePatient(7,"Sampleton","Lee",guarantor:7));
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(ApiPracticeTime.FromName("America/Los_Angeles").TimeZone,true);
			try {
				Add(1,new DateTime(2026,9,2,14,0,0));
				Add(2,new DateTime(2026,9,1,9,0,0));
				Add(3,new DateTime(2026,9,3,9,0,0));
				Add(4,new DateTime(2026,9,1,8,0,0),B.ApptStatus.Complete);
				System.Data.DataTable table=B.HouseCallsQueries.GetHouseCalls(new DateTime(2026,9,1),new DateTime(2026,9,2));
				Assert.AreEqual("Lee 9:00 Exam 0|Lee 14:00 Exam 1",string.Join("|",table.Select().Select(x => x[1]+" "+((DateTime)x[13]).ToString("H:mm")+" "+x[14]+" "+x[16])));
			}
			finally {
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		[TestMethod]
		public void AFileOfAnotherProgram_IsAboutAPatientOfTheApi() {
			B.Patient patient=MakePatient(7,"Sampleton","Lee",guarantor:7);
			patient.ChartNumber="SAMPLE7";
			AddRow(patient);
			Assert.AreEqual(7,BridgeReads.GetPatientByChartNumber("SAMPLE7")!.PatNum);
			Assert.IsNull(BridgeReads.GetPatientByChartNumber("SAMPLE8"));
			Assert.IsNull(BridgeReads.GetPatientByChartNumber(""));
			Assert.IsNull(BridgeReads.GetPatient(99));
			Assert.IsNull(BridgeReads.GetProblem(7,3));
			Assert.IsNull(BridgeReads.GetPrimaryInsurance(7).insPlan);
		}
	}
}
