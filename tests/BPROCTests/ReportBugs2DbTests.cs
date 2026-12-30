// Bugs of the reports of Lists and Public Health: rights, dates, providers, races, payments. The queries run on this run's scratch database, the windows
// are built in memory and never shown. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BPROCTests {
	[TestClass]
	public class ReportBugs2DbTests {
		private const string SPID="123456789";
		private static readonly DateTime _dateFrom=new DateTime(2019,3,1);
		private static readonly DateTime _dateTo=new DateTime(2019,3,31);
		private Userod? _userodBefore;
		private string _folder="";
		private readonly List<long> _listDefNums=new List<long>();

		[TestInitialize]
		public void TestInitialize() {
			ProcDb.Begin();
			_userodBefore=Security.CurUser;
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;
			_folder=Path.Combine(Path.GetTempPath(),"ReportBugs2_"+Guid.NewGuid().ToString("N"));
			Directory.CreateDirectory(_folder);
		}

		[TestCleanup]
		public void TestCleanup() {
			if(_userodBefore!=null) {
				Security.CurUser=_userodBefore;
			}
			OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
			if(_listDefNums.Count>0) {
				DataCore.NonQ("DELETE FROM definition WHERE DefNum IN("+string.Join(",",_listDefNums)+")");
				Defs.RefreshCache();
			}
			if(Directory.Exists(_folder)) {
				Directory.Delete(_folder,true);
			}
		}

		private static string NewName(string start) {
			return start+Guid.NewGuid().ToString("N").Substring(0,8);
		}

		///<summary>A user of a new group with these permissions, and with the right to these reports.</summary>
		private static void LogIn(List<EnumPermType> listPermTypes,params long[] arrayDisplayReportNums) {
			long userGroupNum=UserGroupT.CreateUserGroup(NewName("Group "));
			foreach(EnumPermType permType in listPermTypes) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=permType });
			}
			foreach(long displayReportNum in arrayDisplayReportNums) {
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userGroupNum,PermType=EnumPermType.Reports,FKey=displayReportNum });
			}
			GroupPermissions.RefreshCache();
			Security.CurUser=UserodT.CreateUser(NewName("user"),userGroupNumbers:new List<long> { userGroupNum });
		}

		private long NewDef(DefCat defCat,string name) {
			long defNum=DefT.CreateDefinition(defCat,name).DefNum;
			_listDefNums.Add(defNum);
			return defNum;
		}

		#region Rights
		[DataTestMethod]
		[DataRow("ODEligibilityFile",false)]
		[DataRow("ODEligibilityFile",true)]
		[DataRow("ODEncounterFile",false)]
		[DataRow("ODEncounterFile",true)]
		public void TheTwoFilesAskForTheReportsPermission(string internalName,bool hasPermission) {
			DisplayReport displayReport=new DisplayReport { DisplayReportNum=990001,InternalName=internalName,Description="File" };
			LogIn(new List<EnumPermType>(),hasPermission ? displayReport.DisplayReportNum : displayReport.DisplayReportNum+1);
			List<string> listMessages=WindowRig.Run(() => {
				using FormReportsMore formReportsMore=new FormReportsMore();
				WindowRig.Set(formReportsMore,"_listDisplayReportsArizonaPrimary",new List<DisplayReport> { displayReport });
				WindowRig.Set(formReportsMore,"_listGroupPermissions",GroupPermissions.GetPermsForReports(Security.CurUser));
				WindowRig.Get<OpenPmsDental.UI.ListBox>(formReportsMore,"listArizonaPrimaryCare").Items.Add(displayReport.Description);
				WindowRig.CallWith(formReportsMore,"listArizonaPrimaryCare_MouseDown",new MouseEventArgs(MouseButtons.Left,1,5,5,0));
			});
			Assert.AreEqual(1,listMessages.Count,string.Join(" | ",listMessages));
			Assert.AreEqual(!hasPermission,listMessages[0].Contains("You do not have permission to run this report."),listMessages[0]);
		}

		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AllForDayInTheSchedulesPrintWindowAsksForThePermissionOfRoutingSlips(bool hasPermission) {
			DisplayReport? displayReport=DisplayReports.GetByInternalName("ODRoutingSlips");
			Assert.IsNotNull(displayReport,"The report's row.");
			LogIn(new List<EnumPermType>(),hasPermission ? displayReport!.DisplayReportNum : displayReport!.DisplayReportNum+100000);
			List<string> listMessages=WindowRig.Run(() => {
				using FormApptPrintSetup formApptPrintSetup=new FormApptPrintSetup(new List<long>(),new DateTime(1990,1,1),false);
				WindowRig.Call(formApptPrintSetup,"butAllForDay_Click");
			});
			Assert.AreEqual(!hasPermission,listMessages.Any(x => x.Contains("You do not have permission to run this report.")),string.Join(" | ",listMessages));
			Assert.AreEqual(hasPermission,listMessages.Any(x => x.Contains("There are no routing slips to print.")),string.Join(" | ",listMessages));
		}

		[TestMethod]
		public void AFileWithBirthDatesIsOnlyWrittenByAUserWhoMaySeeThem() {
			NewDef(DefCat.PaymentTypes,"NOAH");
			LogIn(new List<EnumPermType>());
			List<string> listMessages=WindowRig.Run(() => {
				using FormRpUdsPlus formRpUdsPlus=new FormRpUdsPlus();
				WindowRig.Call(formRpUdsPlus,"butExport_Click");
			});
			listMessages.AddRange(RunFile(new FormRpArizonaPrimaryCareEligibility(),"Eligibility",out _));
			listMessages.AddRange(RunFile(new FormRpArizonaPrimaryCareEncounter(),"Encounter",out _));
			Assert.AreEqual(3,listMessages.Count,string.Join(" | ",listMessages));
			Assert.IsTrue(listMessages.All(x => x.Contains("birth dates")),string.Join(" | ",listMessages));
			Assert.AreEqual(0,Directory.GetFiles(_folder).Length,"Nothing is written.");
			LogIn(new List<EnumPermType> { EnumPermType.PatientDOBView });
			listMessages=RunFile(new FormRpArizonaPrimaryCareEligibility(),"Eligibility",out _);
			Assert.AreEqual("Eligibility.txt",string.Join(",",Directory.GetFiles(_folder).Select(x => Path.GetFileName(x))),string.Join(" | ",listMessages));
		}
		#endregion Rights

		#region The two files
		///<summary>Runs a file window for March 2019 and closes its messages. Returns the messages and the lines of the file.</summary>
		private List<string> RunFile(FormODBase form,string name,out string[] arrayLines) {
			string file=Path.Combine(_folder,name+".txt");
			string log="";
			List<string> listMessages=WindowRig.Run(() => {
				using(form) {
					WindowRig.Get<DateTimePicker>(form,"dateTimeFrom").Value=_dateFrom;
					WindowRig.Get<DateTimePicker>(form,"dateTimeTo").Value=_dateTo;
					WindowRig.Get<Control>(form,"text"+name+"Folder").Text=_folder;
					WindowRig.Get<Control>(form,"text"+name+"File").Text=Path.GetFileName(file);
					WindowRig.Call(form,"butRun_Click");
					log=WindowRig.Get<Control>(form,"textLog").Text;
				}
			});
			arrayLines=File.Exists(file) ? File.ReadAllLines(file) : new string[0];
			if(log!="") {
				Console.WriteLine(log);
			}
			return listMessages;
		}

		private static void AddRaceCodeOfHawaii() {
			if(DataCore.GetScalar("SELECT COUNT(*) FROM cdcrec WHERE CdcrecCode='2076-8'")=="0") {
				DataCore.NonQ("INSERT INTO cdcrec (CdcrecCode,HeirarchicalCode,Description) VALUES('2076-8','R4','Native Hawaiian or Other Pacific Islander')");
			}
		}

		///<summary>A patient of the program with one visit at this time, a payment of 20.40 in two parts and a newer one of another type.</summary>
		private static Patient NewPatientOfTheProgram(string spid,DateTime dateTimeVisit,long planNum,long payTypeNum,long provNum,long clinicNum) {
			Patient patient=PatientT.CreatePatient("ReportFile",birthDate:new DateTime(1980,2,3),address:"12 O'Hara St",city:"Testville",zip:"85001",state:"AZ");
			PatFields.Insert(new PatField { PatNum=patient.PatNum,FieldName="SPID#",FieldValue=spid });
			PatFields.Insert(new PatField { PatNum=patient.PatNum,FieldName="Eligibility Status",FieldValue="A" });
			DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(patient.PatNum)+",-1,'2076-8')");
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,planNum);
			DataCore.NonQ("UPDATE inssub SET DateEffective='2018-07-15' WHERE InsSubNum="+POut.Long(insSub.InsSubNum));
			PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,dateTimeVisit,0,provNum,clinicNum:clinicNum,aptStatus:ApptStatus.Complete);
			ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,dateTimeVisit.Date,provNum:provNum,aptNum:appointment.AptNum,clinicNum:clinicNum);
			void Pay(long payType,DateTime date,params double[] arrayAmounts) {
				long payNum=PaymentT.MakePaymentNoSplits(patient.PatNum,arrayAmounts.Sum(),date,payType:payType).PayNum;
				foreach(double amount in arrayAmounts) {
					PaySplits.Insert(new PaySplit { PayNum=payNum,PatNum=patient.PatNum,SplitAmt=amount,DatePay=date,ProvNum=provNum });
				}
			}
			Pay(payTypeNum,new DateTime(2019,1,5),30);
			Pay(payTypeNum,new DateTime(2019,3,30),15.40,5);
			Pay(0,new DateTime(2019,3,31),70);
			return patient;
		}

		[TestMethod]
		public void TheTwoFiles_LastDay_Payments_EffectiveDate_Race_Licence_Address() {
			DataCore.NonQ("DELETE FROM patplan");//those of the tests before are in the program no longer
			AddRaceCodeOfHawaii();
			long payTypeNum=NewDef(DefCat.PaymentTypes,"NOAH");
			long provNum=ProviderT.CreateProvider(NewName("p"),"Pat",NewName("Sample"));
			DataCore.NonQ("UPDATE provider SET StateLicense='OLD1' WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			long clinicNum=ClinicT.CreateClinic("Synthetic_12345").ClinicNum;
			DataCore.NonQ("DELETE FROM providerclinic WHERE ProvNum="+POut.Long(provNum));
			ProviderClinics.Sync(new List<ProviderClinic> {
				new ProviderClinic { ProvNum=provNum,ClinicNum=0,StateLicense="DEF2" },
				new ProviderClinic { ProvNum=provNum,ClinicNum=clinicNum,StateLicense="CLIN3" },
			},new List<ProviderClinic>());
			long planNum=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("NOAH").CarrierNum).PlanNum;
			NewPatientOfTheProgram(SPID,_dateTo.AddHours(15),planNum,payTypeNum,provNum,clinicNum);
			NewPatientOfTheProgram("987654321",_dateTo.AddDays(1),planNum,payTypeNum,provNum,clinicNum);
			LogIn(new List<EnumPermType> { EnumPermType.PatientDOBView });
			List<string> listMessages=RunFile(new FormRpArizonaPrimaryCareEligibility(),"Eligibility",out string[] arrayLines);
			Assert.AreEqual(1,arrayLines.Length,"The visit of the last afternoon, not the one of the day after: "+string.Join(" | ",listMessages));
			string line=arrayLines[0];
			Assert.AreEqual(103,line.Length,line);
			Assert.AreEqual(SPID.PadLeft(15,'0'),line.Substring(0,15));
			Assert.AreEqual("P",line.Substring(29,1),"Native Hawaiian or Other Pacific Islander");
			Assert.AreEqual("12 O'Hara St",line.Substring(30,29).Trim());
			Assert.AreEqual("020",line.Substring(91,3),"The patient's part of the latest NOAH payment, in whole dollars.");
			Assert.AreEqual("07152018",line.Substring(94,8),"From when the subscriber is covered.");
			listMessages=RunFile(new FormRpArizonaPrimaryCareEncounter(),"Encounter",out arrayLines);
			Assert.AreEqual(1,arrayLines.Length,"The visit of the last afternoon, not the one of the day after: "+string.Join(" | ",listMessages));
			line=arrayLines[0];
			Assert.AreEqual(352,line.Length,line);
			Assert.AreEqual("12 O'Hara St",line.Substring(24,29).Trim());
			Assert.AreEqual("0000050",line.Substring(289,7),"Every NOAH payment of the patient.");
			Assert.AreEqual("CLIN3".PadLeft(12,'0'),line.Substring(308,12),"The provider's licence for the clinic of the visit.");
		}

		///<summary>A completed appointment can still have a procedure that was not done.</summary>
		[TestMethod]
		public void EncounterFile_HasOnlyFinishedProcedures() {
			DataCore.NonQ("DELETE FROM patplan");//those of the tests before are in the program no longer
			long payTypeNum=NewDef(DefCat.PaymentTypes,"NOAH");
			long provNum=ProviderT.CreateProvider(NewName("p"),"Pat",NewName("Sample"));
			long clinicNum=ClinicT.CreateClinic("Synthetic_12345").ClinicNum;
			long planNum=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("NOAH").CarrierNum).PlanNum;
			Patient patient=NewPatientOfTheProgram(SPID,_dateTo.AddHours(9),planNum,payTypeNum,provNum,clinicNum);
			Patient patientNothingDone=NewPatientOfTheProgram("987654321",_dateTo.AddHours(10),planNum,payTypeNum,provNum,clinicNum);
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Int((int)ProcStat.TP)+" WHERE PatNum IN ("+POut.Long(patient.PatNum)+","+POut.Long(patientNothingDone.PatNum)+")");
			long aptNum=PIn.Long(DataCore.GetScalar("SELECT AptNum FROM appointment WHERE PatNum="+POut.Long(patient.PatNum)));
			ProcedureT.CreateProcedure(patient,"D1110",ProcStat.C,"",60,_dateTo,provNum:provNum,aptNum:aptNum,clinicNum:clinicNum);
			LogIn(new List<EnumPermType> { EnumPermType.PatientDOBView });
			List<string> listMessages=RunFile(new FormRpArizonaPrimaryCareEncounter(),"Encounter",out string[] arrayLines);
			Assert.AreEqual(1,arrayLines.Length,"One visit with a finished procedure: "+string.Join(" | ",listMessages));
			Assert.AreEqual("D1110",arrayLines[0].Substring(168,5));
			Assert.AreEqual("0000060",arrayLines[0].Substring(282,7),"The fee of the planned procedure is not in the total.");
		}

		[TestMethod]
		public void NativeHawaiianOrOtherPacificIslander_IsNotOther_InHl7AndOnExamSheets() {
			PatientRace NewRace(string code) {
				return new PatientRace { HeirarchicalCode=code };
			}
			foreach(string code in new[] { "R4","R4.02.001" }) {
				Assert.AreEqual(PatientRaceOld.HawaiiOrPacIsland,PatientRaces.GetPatientRaceOldFromPatientRaces(0,new List<PatientRace> { NewRace(code) }),code);
			}
			Assert.AreEqual(PatientRaceOld.White,PatientRaces.GetPatientRaceOldFromPatientRaces(0,new List<PatientRace> { NewRace("R4"),NewRace("R5") }));
			AddRaceCodeOfHawaii();
			Patient patient=PatientT.CreatePatient("RaceOut");
			DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(patient.PatNum)+",-1,'2076-8')");
			const System.Reflection.BindingFlags FLAGS=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
			PatientRaceOld patientRaceOld=PatientRaces.GetPatientRaceOldFromPatientRaces(patient.PatNum);
			string Convert(Type type,string method,object arg) {
				object? instance=method=="gRaceOld" ? null : System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
				return (string)type.GetMethod(method,FLAGS)!.Invoke(instance,new[] { arg })!;
			}
			Assert.AreEqual("Native Hawaiian or Other Pacific",Convert(typeof(OpenPmsDentalBusiness.HL7.FieldConstructor),"gRaceOld",patient));
			Assert.AreEqual("Native Hawaiian or Other Pacific",Convert(typeof(OpenPmsDentalBusiness.HL7.EcwDFT),"ConvertRace",patientRaceOld));
			Assert.AreEqual("2076-8^Native Hawaiian or Other Pacific Islander^HL70005",Convert(typeof(OpenPmsDentalBusiness.HL7.EhrORU),"ConvertRace",patientRaceOld));
			Sheet sheet=new Sheet { SheetType=SheetTypeEnum.ExamSheet,PatNum=patient.PatNum,SheetFields=new List<SheetField>() };
			foreach(PatientRaceOld raceOption in Enum.GetValues(typeof(PatientRaceOld))) {
				sheet.SheetFields.Add(new SheetField { FieldType=SheetFieldType.CheckBox,FieldName="Race",RadioButtonValue=raceOption.ToString(),FieldValue="" });
			}
			typeof(SheetFiller).GetMethod("FillFieldsForExamSheet",FLAGS)!.Invoke(null,new object[] { sheet,patient });
			Assert.AreEqual("HawaiiOrPacIsland",string.Join(",",sheet.SheetFields.Where(x => x.FieldValue=="X").Select(x => x.RadioButtonValue)));
		}
		#endregion The two files

		#region Lists
		[TestMethod]
		public void AppointmentsByDateOfVisit_EndsWithTheLastDay() {
			long provNum=ProviderT.CreateProvider(NewName("p"));
			Patient patient=PatientT.CreatePatient("ReportAppt");
			long aptNumLast=AppointmentT.CreateAppointment(patient.PatNum,_dateTo.AddHours(23.5),0,provNum).AptNum;
			AppointmentT.CreateAppointment(patient.PatNum,_dateTo.AddDays(1),0,provNum);
			DataTable table=RpAppointments.GetAppointmentTable(_dateFrom,_dateTo,new List<long> { provNum },new List<long>(),false,false,false,false,false,
				RpAppointments.SortAndFilterBy.AptDateTime,new List<ApptStatus>(),new List<long>(),"Test");
			Assert.AreEqual(aptNumLast.ToString(),string.Join(",",table.Select().Select(x => x["AptNum"].ToString())));
		}

		///<summary>By the date alone without clinics, although the first has a clinic from before; by clinic with them, as the report is cut into groups then.</summary>
		[TestMethod]
		public void Appointments_WithoutClinics_AreInTheOrderOfTheDate() {
			long provNum=ProviderT.CreateProvider(NewName("p"));
			Patient patient=PatientT.CreatePatient("ReportOrder");
			long aptNumFirst=AppointmentT.CreateAppointment(patient.PatNum,_dateFrom.AddHours(9),0,provNum,clinicNum:77).AptNum;
			long aptNumSecond=AppointmentT.CreateAppointment(patient.PatNum,_dateFrom.AddHours(10),0,provNum).AptNum;
			foreach((long aptNum,int minute) in new[] { (aptNumFirst,0),(aptNumSecond,1) }) {
				DataCore.NonQ("UPDATE appointment SET SecDateTEntry="+POut.DateT(_dateFrom.AddMinutes(minute))+" WHERE AptNum="+POut.Long(aptNum));
			}
			foreach(RpAppointments.SortAndFilterBy sortAndFilterBy in new[] { RpAppointments.SortAndFilterBy.AptDateTime,RpAppointments.SortAndFilterBy.SecDateTEntry }) {
				string Get(bool hasClinics) {
					return string.Join(",",RpAppointments.GetAppointmentTable(_dateFrom,_dateFrom,new List<long> { provNum },new List<long>(),hasClinics,false,false,false,false,
						sortAndFilterBy,new List<ApptStatus>(),new List<long>(),"Test").Select().Select(x => x["AptNum"].ToString()));
				}
				Assert.AreEqual(aptNumFirst+","+aptNumSecond,Get(hasClinics:false),sortAndFilterBy.ToString());
				Assert.AreEqual(aptNumSecond+","+aptNumFirst,Get(hasClinics:true),sortAndFilterBy.ToString());
			}
		}
		#endregion Lists

		#region Public Health
		[TestMethod]
		public void RawPopulation_DateAndProviderOfTheVisitOrOfTheBrokenAppointment_AndTheRaces() {
			long NewProv(string lName) {
				return ProviderT.CreateProvider(NewName("p"),"Pat",lName);
			}
			long provNumOld=NewProv("Old");
			long provNumVisit=NewProv("Visit");
			long provNumLater=NewProv("Later");
			long provNumBroken=NewProv("Broken");
			long adjTypeNum=NewDef(DefCat.AdjTypes,NewName("Broken "));
			Patient patientVisit=PatientT.CreatePatient("RawVisit");
			ProcedureT.CreateProcedure(patientVisit,"D0120",ProcStat.C,"",50,_dateFrom.AddYears(-1),provNum:provNumOld);
			ProcedureT.CreateProcedure(patientVisit,"D2140",ProcStat.TP,"3",50,_dateFrom.AddDays(1),provNum:provNumOld);
			ProcedureT.CreateProcedure(patientVisit,"D1110",ProcStat.C,"",50,_dateFrom.AddDays(9),provNum:provNumLater);
			ProcedureT.CreateProcedure(patientVisit,"D0120",ProcStat.C,"",50,_dateFrom.AddDays(5),provNum:provNumVisit);
			Patient patientBroken=PatientT.CreatePatient("RawBroken");
			ProcedureT.CreateProcedure(patientBroken,"D0120",ProcStat.C,"",50,_dateFrom.AddYears(-2),provNum:provNumOld);
			AdjustmentT.MakeAdjustment(patientBroken.PatNum,25,_dateTo,_dateTo,provNum:provNumBroken,adjType:adjTypeNum);
			Patient patientNone=PatientT.CreatePatient("RawNone");
			ProcedureT.CreateProcedure(patientNone,"D0120",ProcStat.C,"",50,_dateTo.AddDays(1),provNum:provNumOld);
			string codeRace=NewName("R");
			DataCore.NonQ("INSERT INTO cdcrec (CdcrecCode,HeirarchicalCode,Description) VALUES('"+codeRace+"','R5','Synthetic race')");
			DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(patientVisit.PatNum)+",-1,'"+codeRace+"')");
			DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(patientVisit.PatNum)+",-1,'ASKU-ETHNICITY')");
			DataTable table=DataCore.GetTable(RpPublicHealthRaw.GetPopulationQuery(new List<long> { adjTypeNum },_dateFrom,_dateTo));
			DataCore.NonQ("DELETE FROM cdcrec WHERE CdcrecCode='"+codeRace+"'");
			string GetRow(Patient patient) {
				return string.Join(" / ",table.Select("PatNum="+patient.PatNum).Select(x => PIn.Date(x["ProcDate"].ToString()).ToString("yyyy-MM-dd")
					+" "+x["ProvName"]+" "+x["Race"]+" "+x["NumberBroken"]));
			}
			Assert.AreEqual("2019-03-06 Visit, Pat Synthetic race, DECLINED TO SPECIFY ",GetRow(patientVisit));
			Assert.AreEqual("2019-03-31 Broken, Pat  1",GetRow(patientBroken));
			Assert.AreEqual("",GetRow(patientNone));
		}

		[TestMethod]
		public void RawScreening_TwoSitesOfTheSameName_OneRow() {
			string name=NewName("School ");
			DataCore.NonQ("INSERT INTO site (Description,Note,Address,Address2,City,State,Zip,ProvNum,PlaceService) VALUES('"+name+"','first','','','','','',0,0),"
				+"('"+name+"','second','','','','','',0,0)");
			string county=NewName("County ");
			DataCore.NonQ("INSERT INTO county (CountyName,CountyCode) VALUES('"+county+"','C1'),('"+county+"','C2')");
			ScreenGroup screenGroup=new ScreenGroup { Description=name,SGDate=_dateTo,ProvName="Sample",County=county,GradeSchool=name };
			ScreenGroups.Insert(screenGroup);
			Screens.Insert(new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,Comments=name });
			foreach(bool isMedical in new[] { false,true }) {
				DataTable table=DataCore.GetTable(RpPublicHealthRaw.GetScreeningQuery(_dateFrom,_dateTo,isMedical));
				Assert.AreEqual("first C1",string.Join(" / ",table.Select("schoolName='"+name+"'").Select(x => x["schoolCode"]+" "+x["CountyCode"])));
				Assert.AreEqual(!isMedical,table.Columns.Contains("HasCaries"));
			}
			DataCore.NonQ("DELETE FROM site WHERE Description='"+name+"'");
			DataCore.NonQ("DELETE FROM county WHERE CountyName='"+county+"'");
		}

		[TestMethod]
		public void Sealants_ProvidersOfTheSameNameApart_AndASealantOfJanuary1CountsForTheYear() {
			string lName=NewName("Same");
			string lNameOther=NewName("Other");
			long provNumA=ProviderT.CreateProvider(NewName("p"),"Ann",lName);
			long provNumB=ProviderT.CreateProvider(NewName("p"),"Bob",lName);
			long provNumC=ProviderT.CreateProvider(NewName("p"),"Cal",lNameOther);
			void NewChild(long provNum,DateTime dateSealants) {
				Patient patient=PatientT.CreatePatient("Sealant",birthDate:new DateTime(2011,6,1));
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,new DateTime(2019,4,1),provNum:provNum);
				ProcedureT.CreateProcedure(patient,"D0602",ProcStat.C,"",0,new DateTime(2019,4,1),provNum:provNum);
				foreach(string toothNum in new[] { "3","14","19","30" }) {
					ProcedureT.CreateProcedure(patient,"D1351",ProcStat.C,toothNum,40,dateSealants,provNum:provNum);
				}
			}
			NewChild(provNumA,new DateTime(2019,1,1));
			NewChild(provNumB,new DateTime(2019,5,1));
			NewChild(provNumB,new DateTime(2018,12,31));//all four molars sealed before the year: not counted
			NewChild(provNumC,new DateTime(2019,5,1));
			DataTable table=RpDentalSealantMeasure.GetDentalSealantMeasureTable("2019");
			string rows=string.Join(" / ",table.Select().Where(x => x["Provider"].ToString()!.StartsWith(lName))
				.Select(x => x["Provider"].ToString()!.Substring(lName.Length)+" "+x["Numerator"]+" of "+x["Denominator"]));
			Assert.AreEqual(", Ann 1 of 1 / , Bob 1 of 1",rows);
			Assert.AreEqual(1,table.Select().Count(x => x["Provider"].ToString()==lNameOther),"A name of its own is shown as before.");
			DataCore.NonQ("UPDATE provider SET FName=NULL WHERE ProvNum="+POut.Long(provNumB));//as in old rows
			Assert.AreEqual(1,RpDentalSealantMeasure.GetDentalSealantMeasureTable("2019").Select().Count(x => x["Provider"].ToString()==lName+", "),"A provider whose first name was never filled in has their name.");
		}
		#endregion Public Health

		#region Custom Aging
		private static AgingPat? GetCustomAging(long patNum,AgingOptions.AgingInclude include,PPOWriteoffDateCalc writeoffOption=PPOWriteoffDateCalc.InsPayDate,
			AgingOptions.FamilyGrouping grouping=AgingOptions.FamilyGrouping.Family,AgingOptions.NegativeBalAgingOptions credits=AgingOptions.NegativeBalAgingOptions.Include,
			AgeOfAccount ageOfAccount=AgeOfAccount.Any,bool doAgeCredits=false)
		{
			AgingOptions agingOptions=new AgingOptions { DateAsOf=DateTime.Today.AddDays(-10),AgingInc=include,WriteoffOptions=writeoffOption,FamGroup=grouping,AgeAccount=ageOfAccount,
				NegativeBalOptions=credits,AgeCredits=doAgeCredits,ListProvs=new List<Provider>(),ListClins=new List<Clinic>(),ListBillTypes=new List<Def>() };
			return RpCustomAging.GetAgingList(agingOptions).SingleOrDefault(x => x.Pat.PatNum==patNum);
		}

		///<summary>A plan of 100.00 (not dynamic) for a child whose plan's guarantor is in another family; 30.00 is due. The credit is the child's, the charge the guarantor's; both were the guarantor's.</summary>
		[DataTestMethod]
		[DataRow(AgingOptions.FamilyGrouping.Family)]
		[DataRow(AgingOptions.FamilyGrouping.Individual)]
		public void CustomAging_APlansCreditIsThePatients(AgingOptions.FamilyGrouping grouping) {
			Patient patient=PatientT.CreatePatient("ReportAging");
			Patient patientGuarantor=PatientT.CreatePatient("ReportAgingPayer");
			PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,PayPlanDate=DateTime.Today.AddDays(-20),CompletedAmt=100 };
			PayPlans.Insert(payPlan);
			void NewCharge(PayPlanChargeType chargeType,double principal) {
				PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlan.PayPlanNum,PatNum=patient.PatNum,Guarantor=patientGuarantor.PatNum,ChargeType=chargeType,Principal=principal,
					ChargeDate=DateTime.Today.AddDays(-20) });
			}
			NewCharge(PayPlanChargeType.Credit,100);
			NewCharge(PayPlanChargeType.Debit,30);
			AgingOptions.AgingInclude include=AgingOptions.AgingInclude.PayPlanCharges|AgingOptions.AgingInclude.PayPlanCredits;
			Assert.AreEqual(-100,GetCustomAging(patient.PatNum,include,grouping:grouping)?.BalTotal??0,0.001);
			Assert.AreEqual(30,GetCustomAging(patientGuarantor.PatNum,include,grouping:grouping)?.BalTotal??0,0.001);
		}

		private static ClaimProc NewClaimProc(ClaimProcStatus status,double writeOff,DateTime dateCP) {
			Patient patient=PatientT.CreatePatient("ReportAgingWo");
			ClaimProc claimProc=new ClaimProc { PatNum=patient.PatNum,Status=status,WriteOff=writeOff,ProcDate=DateTime.Today.AddDays(-20),DateCP=dateCP,WriteOffEst=-1,WriteOffEstOverride=-1,InsEstTotalOverride=-1 };
			ClaimProcs.Insert(claimProc);
			return claimProc;
		}

		///<summary>A write-off of 15.00 of a claim that was received after the day of the report counts once with both boxes ticked, and with either of them alone.</summary>
		[DataTestMethod]
		[DataRow(PPOWriteoffDateCalc.ProcDate)]
		[DataRow(PPOWriteoffDateCalc.ClaimPayDate)]
		public void CustomAging_AWriteOffReceivedLaterCountsOnce(PPOWriteoffDateCalc writeoffOption) {
			const AgingOptions.AgingInclude WRITEOFFS=AgingOptions.AgingInclude.Writeoffs;
			const AgingOptions.AgingInclude ESTIMATES=AgingOptions.AgingInclude.WriteoffEsts;
			ClaimProc claimProc=NewClaimProc(ClaimProcStatus.Received,15,DateTime.Today.AddDays(-5));
			Assert.AreEqual(-15,GetCustomAging(claimProc.PatNum,WRITEOFFS|ESTIMATES,writeoffOption)?.BalTotal??0,0.001);
			Assert.AreEqual(-15,GetCustomAging(claimProc.PatNum,WRITEOFFS,writeoffOption)?.BalTotal??0,0.001);
			Assert.AreEqual(-15,GetCustomAging(claimProc.PatNum,ESTIMATES,writeoffOption)?.BalTotal??0,0.001);
			//One that is not received yet is an estimate in both.
			claimProc=NewClaimProc(ClaimProcStatus.NotReceived,15,DateTime.Today.AddDays(-15));
			Assert.AreEqual(-15,GetCustomAging(claimProc.PatNum,WRITEOFFS|ESTIMATES,writeoffOption)?.BalTotal??0,0.001);
		}

		///<summary>Two snapshots: 20.00 at first, then 12.00, which has the lower number.</summary>
		private static void AddSnapshots(ClaimProc claimProc) {
			foreach((double writeOff,int days) in new[] { (12d,-12),(20d,-18) }) {
				DataCore.NonQ("INSERT INTO claimsnapshot (ProcNum,ClaimType,Writeoff,InsPayEst,Fee,DateTEntry,ClaimProcNum,SnapshotTrigger) VALUES(0,'P',"+POut.Double(writeOff)+",0,0,"
					+POut.DateT(DateTime.Today.AddDays(days))+","+POut.Long(claimProc.ClaimProcNum)+",0)");
			}
		}

		///<summary>Of two snapshots of a claim line the first counts: 20.00, though the one of 12.00 has the lower number.</summary>
		[TestMethod]
		public void CustomAging_TheFirstSnapshotCounts() {
			//Received after the day of the report: only the estimate of the snapshot, by the day of the procedure.
			ClaimProc claimProc=NewClaimProc(ClaimProcStatus.Received,15,DateTime.Today.AddDays(-5));
			AddSnapshots(claimProc);
			Assert.AreEqual(-20,GetCustomAging(claimProc.PatNum,AgingOptions.AgingInclude.Writeoffs,PPOWriteoffDateCalc.ClaimPayDate)?.BalTotal??0,0.001);
			//Received before it: the estimate and the difference to it, together what was written off.
			claimProc=NewClaimProc(ClaimProcStatus.Received,15,DateTime.Today.AddDays(-15));
			AddSnapshots(claimProc);
			Assert.AreEqual(-15,GetCustomAging(claimProc.PatNum,AgingOptions.AgingInclude.Writeoffs,PPOWriteoffDateCalc.ClaimPayDate)?.BalTotal??0,0.001);
			claimProc=NewClaimProc(ClaimProcStatus.NotReceived,15,DateTime.Today.AddDays(-15));
			AddSnapshots(claimProc);
			Assert.AreEqual(-20,GetCustomAging(claimProc.PatNum,AgingOptions.AgingInclude.WriteoffEsts,PPOWriteoffDateCalc.InsPayDate)?.BalTotal??0,0.001);
		}

		///<summary>An account of -50.00 is found with Include and with Only, whether credits are aged or not. Over 30 days it has nothing to show unless credits are aged.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void CustomAging_AnAccountInCreditIsFound(bool doAgeCredits) {
			Patient patient=PatientT.CreatePatient("ReportAgingCredit");
			AdjustmentT.MakeAdjustment(patient.PatNum,-50,DateTime.Today.AddDays(-60));
			AgingPat? Get(AgingOptions.NegativeBalAgingOptions credits,AgeOfAccount ageOfAccount=AgeOfAccount.Any) {
				return GetCustomAging(patient.PatNum,AgingOptions.AgingInclude.Adjustments,credits:credits,ageOfAccount:ageOfAccount,doAgeCredits:doAgeCredits);
			}
			Assert.AreEqual(-50,Get(AgingOptions.NegativeBalAgingOptions.Include)?.BalTotal??0,0.001);
			Assert.AreEqual(-50,Get(AgingOptions.NegativeBalAgingOptions.ShowOnly)?.BalTotal??0,0.001);
			Assert.IsNull(Get(AgingOptions.NegativeBalAgingOptions.Exclude));
			Assert.AreEqual(doAgeCredits,Get(AgingOptions.NegativeBalAgingOptions.ShowOnly,AgeOfAccount.Over30)!=null);//must stay so
		}
		#endregion Custom Aging

		///<summary>Work of 100.00 with a write-off of 15.00 whose claim line has two snapshots, 20.00 and then 12.00: 85.00. Each snapshot was added up, so the reports that age write-offs by the claim's day
		///said 70.00. The stored balance never reads the snapshots.</summary>
		[DataTestMethod]
		[DataRow(false)]
		[DataRow(true)]
		public void AgedWriteOffs_TwoSnapshotsCountOnce_InAgingOfARAndInsuranceAging_TheStoredBalanceStays(bool isForInsAging) {
			string lName=NewName("Reportaging");
			Patient patient=PatientT.CreatePatient(lName:lName,fName:"Ann");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"D0220",ProcStat.C,"",100,DateTime.Today.AddDays(-20));
			ClaimProc claimProc=new ClaimProc { PatNum=patient.PatNum,ProcNum=procedure.ProcNum,Status=ClaimProcStatus.Received,WriteOff=15,ProcDate=DateTime.Today.AddDays(-20),
				DateCP=DateTime.Today.AddDays(-15),WriteOffEst=-1,WriteOffEstOverride=-1,InsEstTotalOverride=-1 };
			ClaimProcs.Insert(claimProc);
			double GetReport() {
				RpAgingParamObject param=new RpAgingParamObject { IsWoAged=true,IsForInsAging=isForInsAging,IsInsPayWoCombined=false,ListClinicNums=new List<long> { patient.ClinicNum } };
				return Convert.ToDouble(RpAging.GetAgingTable(param).Select().Single(x => x["patName"].ToString()!.Contains(lName))["BalTotal"]);
			}
			Assert.AreEqual(85,GetReport(),0.001);
			AddSnapshots(claimProc);
			Assert.AreEqual(85,GetReport(),0.001);
			Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
			Assert.AreEqual(85,Patients.GetPat(patient.PatNum).BalTotal,0.001);//must stay so
		}
	}
}
