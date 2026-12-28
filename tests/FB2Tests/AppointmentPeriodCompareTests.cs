// READS-S2 (docs/port-notes/READS-S2.md): the tables of the schedule made from the OpenPMS API's answer against those read from the database, column by column, for the same rows. The derived facts of the
// answer (amounts, marks) are worked out by hand, so both ways are held against them. And the "[V]" of the database's way, with its three faults. On the scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;
using UnitTestsCore;

namespace FB2Tests {
	[TestClass]
	public class AppointmentPeriodCompareTests {
		private static readonly JsonSerializerOptions _jsonSerializerOptions=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };
		///<summary>Not of the answer: nothing shows the first, and the second goes nowhere (port note, part C).</summary>
		private static readonly string[] _arrayColumnsLeftOut=new[] { "adjustmentTotal","writeoffPPO" };
		private static readonly string[] _arrayColumnsNumber=new[] { "productionVal","netProductionVal","estPatientPortionRaw" };
		private const string LNAME_REFERRAL="Comparison";
		private DateTime _date;
		private long _provNumDoctor;
		private long _provNumHygienist;
		private long _opNumA;
		private long _opNumB;

		[TestInitialize]
		public void TestInitialize() {
			Fb2Db.Begin();
			_date=new DateTime(2033,5,DateTime.Now.Millisecond%28+1);
			Fb2Db.Execute("DELETE FROM appointment WHERE AptDateTime>='2033-01-01'");
			Fb2Db.Execute("DELETE FROM schedule WHERE SchedDate>='2033-01-01'");
			string suffix=Guid.NewGuid().ToString("N").Substring(0,4);
			_provNumDoctor=ProviderT.CreateProvider("Doc"+suffix);
			_provNumHygienist=ProviderT.CreateProvider("Hyg"+suffix);
			_opNumA=OperatoryT.CreateOperatory("A"+suffix,"Compare A").OperatoryNum;
			_opNumB=OperatoryT.CreateOperatory("B"+suffix,"Compare B").OperatoryNum;
			Cache.Refresh(InvalidType.Providers,InvalidType.Operatories);
		}

		[TestCleanup]
		public void TestCleanup() {
			Fb2Db.Execute("DELETE FROM referral WHERE LName='"+LNAME_REFERRAL+"'");//the other tests of this database look for doctors by name
			Referrals.RefreshCache();
			PracticeClock.FuncGetPracticeTimeOverride=null;
			AppointmentPeriodReads.FuncGetNowOverride=null;
		}

		private static JsonNode ToNode(object value) {
			return JsonSerializer.SerializeToNode(value,value.GetType(),_jsonSerializerOptions)!;
		}

		///<summary>The patient as the answer has them; the facts that are not columns are set by the test.</summary>
		private static AppointmentPeriodPatient ToPatient(Patient patient,Patient guarantor) {
			bool hasBirthdate=patient.Birthdate.Year>1880;
			DateTime dateTo=patient.DateTimeDeceased.Year>1880 ? patient.DateTimeDeceased : DateTime.Today;
			int months=(dateTo.Year-patient.Birthdate.Year)*12+dateTo.Month-patient.Birthdate.Month-(dateTo.Day<patient.Birthdate.Day ? 1 : 0);
			return new AppointmentPeriodPatient {
				PatNum=patient.PatNum,Guarantor=patient.Guarantor,LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,Address=patient.Address,Address2=patient.Address2,
				City=patient.City,State=patient.State,Zip=patient.Zip,AddrNote=patient.AddrNote,HmPhone=patient.HmPhone,WkPhone=patient.WkPhone,WirelessPhone=patient.WirelessPhone,Email=patient.Email,
				Birthdate=hasBirthdate ? DateOnly.FromDateTime(patient.Birthdate) : (DateOnly?)null,AgeYears=hasBirthdate ? months/12 : (int?)null,AgeMonths=hasBirthdate ? months%12 : (int?)null,
				PreferConfirmMethod=patient.PreferConfirmMethod.ToString(),PreferContactMethod=patient.PreferContactMethod.ToString(),PreferRecallMethod=patient.PreferRecallMethod.ToString(),
				AskToArriveEarly=patient.AskToArriveEarly,Language=patient.Language,Ward=patient.Ward,BillingType=patient.BillingType==0 ? (long?)null : patient.BillingType,CreditType=patient.CreditType,
				ImageFolder=patient.ImageFolder,ApptModNote=patient.ApptModNote,MedUrgNote=patient.MedUrgNote,Premed=patient.Premed,HasMedicalAlert=patient.Premed || patient.MedUrgNote!="",
				FamFinUrgNote=guarantor.FamFinUrgNote,HasFamilyBalance=guarantor.BalTotal>0,
			};
		}

		private static JsonObject ToAppointment(Appointment appointment,Action<AppointmentInPeriod>? action=null) {
			AppointmentInPeriod appointmentInPeriod=new AppointmentInPeriod { ETag="\"e"+appointment.AptNum+"\"" };
			action?.Invoke(appointmentInPeriod);
			JsonObject jsonObject=ApiRowValues.ToJson(ApiRowTables.Get<Appointment>(),appointment);
			foreach(KeyValuePair<string,JsonNode?> member in ToNode(appointmentInPeriod).AsObject().Where(x => !jsonObject.ContainsKey(x.Key)).ToList()) {
				jsonObject[member.Key]=member.Value?.DeepClone();
			}
			return jsonObject;
		}

		private static JsonObject ToAnswer(DateTime date,IEnumerable<JsonObject> appointments,IEnumerable<AppointmentPeriodPatient> patients) {
			return new JsonObject {
				["DateFrom"]=AppointmentCalls.ToDate(date),["DateTo"]=AppointmentCalls.ToDate(date),["Covers"]=new JsonObject { ["PatNums"]=new JsonArray() },
				["Appointments"]=new JsonArray(appointments.Select(x => (JsonNode)x).ToArray()),["Patients"]=new JsonArray(patients.Select(ToNode).ToArray()),
			};
		}

		private static string ToText(DataRow dataRow,DataColumn dataColumn) {
			object value=dataRow[dataColumn.ColumnName];
			return _arrayColumnsNumber.Contains(dataColumn.ColumnName) ? PIn.Decimal(value.ToString()).ToString("0.00",CultureInfo.InvariantCulture)
				: value is DBNull ? "(null)" : value is DateTime dateTime ? dateTime.ToString("s",CultureInfo.InvariantCulture) : value.ToString()!;
		}

		private static void AssertSame(DataTable tableDatabase,DataTable tableApi,params string[] arrayLeftOut) {
			CollectionAssert.AreEquivalent(tableDatabase.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToList(),tableApi.Columns.Cast<DataColumn>().Select(x => x.ColumnName).ToList());
			Assert.AreEqual(tableDatabase.Rows.Count,tableApi.Rows.Count,"rows");
			List<string> listProblems=new List<string>();
			for(int i=0;i<tableDatabase.Rows.Count;i++) {
				foreach(DataColumn dataColumn in tableDatabase.Columns.Cast<DataColumn>().Where(x => !arrayLeftOut.Contains(x.ColumnName))) {
					string textDatabase=ToText(tableDatabase.Rows[i],dataColumn);
					string textApi=ToText(tableApi.Rows[i],dataColumn);
					if(textDatabase!=textApi) {
						listProblems.Add("row "+i+", "+dataColumn.ColumnName+": the database <"+textDatabase+">, the API <"+textApi+">");
					}
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listProblems));
		}

		private static DataTable SortByAptNum(DataTable table) {
			return table.Select().OrderBy(x => PIn.Long(x["AptNum"].ToString())).CopyToDataTable();//as the module does
		}

		private Patient AddPatient(Action<Patient> action,long guarantor=0) {
			Patient patient=PatientT.CreatePatient(lName:"Sampleton",fName:"Compare",priProvNum:_provNumDoctor);
			Patient patientOld=patient.Copy();
			if(guarantor!=0) {
				patient.Guarantor=guarantor;
			}
			action(patient);
			Patients.Update(patient,patientOld);
			return Patients.GetPat(patient.PatNum);
		}

		private Appointment AddAppointment(Patient patient,double hour,Action<Appointment>? action=null) {
			Appointment appointment=new Appointment { PatNum=patient.PatNum,AptStatus=ApptStatus.Scheduled,AptDateTime=_date.AddHours(hour),Op=_opNumA,ProvNum=_provNumDoctor,Pattern="//XXXX//",PatternSecondary="",
				ProcDescript="",Note="",ProvBarText="",ProcsColored="",ColorOverride=Color.Empty,Confirmed=Defs.GetDefsForCategory(DefCat.ApptConfirmed,true)[0].DefNum };
			action?.Invoke(appointment);
			Appointments.Insert(appointment);
			return Appointments.GetOneApt(appointment.AptNum);
		}

		private static Carrier AddCarrier(string name,Color color,string preAuthCodes="") {
			Carrier carrier=new Carrier { CarrierName=name,Address="",Address2="",City="",State="",Zip="",Phone="",ElectID="",CDAnetVersion="",TIN="",PreAuthCodes=preAuthCodes,ApptTextBackColor=color };
			Carriers.Insert(carrier);
			Carriers.RefreshCache();
			return carrier;
		}

		[TestMethod]
		public void Appointments_FromTheAnswer_EveryColumnAsFromTheDatabase() {
			Color colorCarrier=Color.FromArgb(255,250,220,120);
			Carrier carrier1=AddCarrier("Fictional Dental",colorCarrier,"D2740");
			Carrier carrier2=AddCarrier("Sample Mutual",Color.Black);
			Patient patientParent=AddPatient(x => { x.FamFinUrgNote="Sample payment plan";x.AddrNote="Side door";x.Address="1 Example St";x.Address2="Apt 2";x.City="Sampleville";x.State="WA";x.Zip="98000";
				x.Birthdate=DateTime.Today.AddYears(-41).AddDays(-3);x.Preferred="Sam";x.MiddleI="Q";x.PreferConfirmMethod=ContactMethod.TextMessage;x.PreferContactMethod=ContactMethod.HmPhone;
				x.HmPhone="(555)555-0101";x.WkPhone="(555)555-0102";x.WirelessPhone="(555)555-0103";x.Email="sam@example.com";x.Premed=true;x.ApptModNote="Prefers mornings";x.AskToArriveEarly=10;
				x.CreditType="A";x.Language="spa"; });
			Fb2Db.Execute("UPDATE patient SET BalTotal=25 WHERE PatNum="+patientParent.PatNum);
			patientParent=Patients.GetPat(patientParent.PatNum);
			Patient patientChild=AddPatient(x => { x.Birthdate=DateTime.Today.AddYears(-7).AddMonths(-4).AddDays(-2);x.MedUrgNote="Latex";x.Ward="3";x.Language="Klingon"; },patientParent.PatNum);
			Patient patientNoBirthdate=AddPatient(x => { x.Birthdate=DateTime.MinValue;x.PreferRecallMethod=ContactMethod.Email; });
			Patient patientPinned=AddPatient(x => x.Birthdate=DateTime.Today.AddYears(-18));
			//Insurance: two plans, estimates; the carrier wants a preauthorization of the crown.
			InsPlan insPlan1=InsPlanT.CreateInsPlan(carrier1.CarrierNum);
			InsPlan insPlan2=InsPlanT.CreateInsPlan(carrier2.CarrierNum);
			InsSub insSub1=InsSubT.CreateInsSub(patientParent.PatNum,insPlan1.PlanNum);
			InsSub insSub2=InsSubT.CreateInsSub(patientParent.PatNum,insPlan2.PlanNum);
			PatPlanT.CreatePatPlan(1,patientParent.PatNum,insSub1.InsSubNum);
			PatPlanT.CreatePatPlan(2,patientParent.PatNum,insSub2.InsSubNum);
			PatPlanT.CreatePatPlan(1,patientChild.PatNum,insSub1.InsSubNum);
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan("Sample discount");
			DiscountPlanSubT.CreateDiscountPlanSub(patientNoBirthdate.PatNum,discountPlan.DiscountPlanNum);
			Guardians.Insert(new Guardian { PatNumChild=patientChild.PatNum,PatNumGuardian=patientParent.PatNum,Relationship=GuardianRelationship.Father,IsGuardian=true });
			Referral referral=new Referral { LName=LNAME_REFERRAL,FName="Rae",Telephone="5555550104",Title="",MName="",Address="",Address2="",City="",ST="",Zip="",Note="",Phone2="",EMail="",SSN="",NationalProvID="",DisplayNote="" };
			Referrals.Insert(referral);
			Referrals.RefreshCache();
			RefAttaches.Insert(new RefAttach { PatNum=patientParent.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefFrom,Note="",ItemOrder=0 });
			RefAttaches.Insert(new RefAttach { PatNum=patientParent.PatNum,ReferralNum=referral.ReferralNum,RefType=ReferralType.RefTo,Note="",ItemOrder=1 });
			Appointment appointment1=AddAppointment(patientParent,9,x => { x.InsPlan1=insPlan1.PlanNum;x.InsPlan2=insPlan2.PlanNum;x.ProvHyg=_provNumHygienist;x.Note="Sample note\r\nin two lines";x.ProcDescript="Crn";
				x.ProcsColored="<span color=\"-16777216\">Crn</span>";x.ColorOverride=Color.FromArgb(255,1,2,3);x.DateTimeAskedToArrive=_date.AddHours(8.75);x.ProvBarText="PB";x.PatternSecondary="//"; });
			Appointment appointment2=AddAppointment(patientChild,10,x => { x.InsPlan1=insPlan1.PlanNum;x.ProvHyg=_provNumHygienist;x.IsHygiene=true;x.IsNewPatient=true;x.Op=_opNumB;x.Priority=ApptPriority.ASAP;
				x.AptStatus=ApptStatus.Complete;x.DateTimeArrived=_date.AddHours(9.9);x.Pattern=new string('X',12); });
			Appointment appointment3=AddAppointment(patientNoBirthdate,11,x => { x.AptStatus=ApptStatus.PtNote;x.Note="Call back";x.Pattern=new string('X',27); });
			Appointment appointmentPinned=AddAppointment(patientPinned,9,x => x.AptDateTime=_date.AddDays(20).AddHours(9));
			AddAppointment(patientPinned,14,x => x.AptStatus=ApptStatus.UnschedList);//not on the schedule
			ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("D2740");
			ProcedureCodes.RefreshCache();
			Procedure procedure=ProcedureT.CreateProcedure(patientParent,"D2740",ProcStat.TP,"",100.5,aptNum:appointment1.AptNum);
			Fb2Db.Execute("DELETE FROM claimproc WHERE ProcNum="+procedure.ProcNum);
			Fb2Db.Execute(string.Format(CultureInfo.InvariantCulture,"INSERT INTO claimproc (ProcNum,PatNum,PlanNum,InsSubNum,Status,InsPayEst,WriteOffEst,WriteOffEstOverride) VALUES({0},{1},{2},{3},{4},40,10,-1)",
				procedure.ProcNum,patientParent.PatNum,insPlan1.PlanNum,insSub1.InsSubNum,(int)ClaimProcStatus.Estimate));
			Laboratory laboratory=new Laboratory { Description="Example Lab",Phone="",Notes="",Address="",City="",State="",Zip="",Email="",WirelessPhone="" };
			Laboratories.Insert(laboratory);
			LabCase AddLabCase(Appointment appointment,Action<LabCase> action) {
				LabCase labCase=new LabCase { PatNum=appointment.PatNum,AptNum=appointment.AptNum,LaboratoryNum=laboratory.LaboratoryNum,ProvNum=_provNumDoctor,Instructions="",InvoiceNum="" };
				action(labCase);
				LabCases.Insert(labCase);
				return labCase;
			}
			LabCase labCase1=AddLabCase(appointment1,x => { x.DateTimeSent=_date.AddDays(-5);x.DateTimeDue=_date.AddDays(-1); });
			LabCase labCase2=AddLabCase(appointment1,x => x.DateTimeRecd=_date.AddDays(-2));
			LabCase labCase3=AddLabCase(appointment2,x => x.DateTimeDue=_date);
			AppointmentInPeriodLabCasesItem ToLabCase(LabCase labCase) {
				return new AppointmentInPeriodLabCasesItem { LabCaseNum=labCase.LabCaseNum,LaboratoryNum=labCase.LaboratoryNum,Laboratory=laboratory.Description,DateTimeChecked=PracticeClock.ToApi(labCase.DateTimeChecked),
					DateTimeRecd=PracticeClock.ToApi(labCase.DateTimeRecd),DateTimeSent=PracticeClock.ToApi(labCase.DateTimeSent),DateTimeDue=PracticeClock.ToApi(labCase.DateTimeDue) };
			}
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			List<long> listOpNums=new List<long> { _opNumA,_opNumB };
			DataTable tableDatabase=SortByAptNum(Appointments.GetPeriodApptsTable(_date,_date,0,false,new List<long> { appointmentPinned.AptNum },listOpNums,new List<long> { _provNumDoctor },allowRunQueryOnNoOps:false));
			Assert.AreEqual(4,tableDatabase.Rows.Count);
			AppointmentPeriodPatient patientAnswerParent=ToPatient(patientParent,patientParent);
			patientAnswerParent.HasInsurance=true;
			patientAnswerParent.Referrals.Add(new AppointmentPeriodPatientReferralsItem { ReferralNum=referral.ReferralNum,RefType="RefFrom" });
			patientAnswerParent.Referrals.Add(new AppointmentPeriodPatientReferralsItem { ReferralNum=referral.ReferralNum,RefType="RefTo" });
			AppointmentPeriodPatient patientAnswerChild=ToPatient(patientChild,patientParent);
			patientAnswerChild.HasInsurance=true;
			patientAnswerChild.Guardians.Add(new AppointmentPeriodPatientGuardiansItem { PatNumGuardian=patientParent.PatNum,FName=patientParent.FName,Preferred=patientParent.Preferred,Relationship="Father" });
			AppointmentPeriodPatient patientAnswerNoBirthdate=ToPatient(patientNoBirthdate,patientNoBirthdate);
			patientAnswerNoBirthdate.DiscountPlanNum=discountPlan.DiscountPlanNum;
			patientAnswerNoBirthdate.DiscountPlan=discountPlan.Description;
			JsonObject jsonObject=ToAnswer(_date,new[] {
				ToAppointment(appointment1,x => { x.CarrierNum1=carrier1.CarrierNum;x.CarrierNum2=carrier2.CarrierNum;x.Production=100.5m;x.NetProduction=90.5m;x.PatientPortion=50.5m;x.CodeNums.Add(procedure.CodeNum);
					x.LabCases.Add(ToLabCase(labCase1));x.LabCases.Add(ToLabCase(labCase2));
					x.PreAuths.Add(new AppointmentInPeriodPreAuthsItem { ProcNum=procedure.ProcNum,ProcCode="D2740",PlanNum=insPlan1.PlanNum,CarrierNum=carrier1.CarrierNum,Ordinal=1 }); }),
				ToAppointment(appointment2,x => { x.CarrierNum1=carrier1.CarrierNum;x.LabCases.Add(ToLabCase(labCase3)); }),
				ToAppointment(appointment3),
				ToAppointment(appointmentPinned),
			},new[] { patientAnswerParent,patientAnswerChild,patientAnswerNoBirthdate,ToPatient(patientPinned,patientPinned) });
			AppointmentPeriodData appointmentPeriodData=new AppointmentPeriodData(new AppointmentPeriodQuestion(_date,_date) { OperatoryNums=listOpNums,PinnedAptNums=new[] { appointmentPinned.AptNum },
				Parts=AppointmentPeriodParts.Appointments },jsonObject);
			AssertSame(tableDatabase,appointmentPeriodData.TableAppointments,_arrayColumnsLeftOut);
			//That the rows had something to compare
			DataRow dataRow=appointmentPeriodData.TableAppointments.Rows[0];
			Assert.AreEqual("PreAuth",dataRow[Appointments.PreAuthFlagColumn]);
			StringAssert.Contains(dataRow["lab"].ToString(),"Example Lab: Lab Sent, Due: ");
			Assert.AreEqual("Ins1: Fictional Dental\r\nIns2: Sample Mutual",dataRow["insurance"]);
			AppointmentPeriodRow appointmentPeriodRow=appointmentPeriodData.DictRows[appointment1.AptNum];
			Assert.AreEqual("\"e"+appointment1.AptNum+"\"",appointmentPeriodRow.ETag);
			Assert.AreEqual(10,appointmentPeriodRow.AskToArriveEarly);
			CollectionAssert.AreEqual(new[] { procedure.CodeNum },appointmentPeriodRow.CodeNums.ToArray());
			foreach(System.Reflection.FieldInfo fieldInfo in typeof(Appointment).GetFields().Where(x => x.Name!=nameof(Appointment.SecurityHash) && !x.IsStatic && !x.IsLiteral)) {
				Assert.AreEqual(fieldInfo.GetValue(appointment1) is Color color ? color.ToArgb() : fieldInfo.GetValue(appointment1),fieldInfo.GetValue(appointmentPeriodRow.Appointment) is Color colorApi ? colorApi.ToArgb()
					: fieldInfo.GetValue(appointmentPeriodRow.Appointment),fieldInfo.Name);
			}
		}

		[TestMethod]
		public void HoursAndBlocks_FromTheAnswer_AsFromTheDatabase() {
			long employeeNumBea=Employees.Insert(new Employee { FName="Bea",LName="Example",MiddleI="",ClockStatus="",PhoneExt=0 });
			long employeeNumAda=Employees.Insert(new Employee { FName="Ada",LName="Example",MiddleI="",ClockStatus="",PhoneExt=0 });
			Employees.RefreshCache();
			Schedule Add(ScheduleType scheduleType,double hourStart,double hourStop,string note,long provNum=0,long employeeNum=0,long blockoutType=0,params long[] opNums) {
				Schedule schedule=new Schedule { SchedDate=_date,StartTime=TimeSpan.FromHours(hourStart),StopTime=TimeSpan.FromHours(hourStop),SchedType=scheduleType,Note=note,ProvNum=provNum,EmployeeNum=employeeNum,
					BlockoutType=blockoutType,Ops=opNums.ToList() };
				Schedules.Insert(schedule,false,false);
				return OpenPmsDentalBusiness.Crud.ScheduleCrud.SelectOne(schedule.ScheduleNum);
			}
			Defs.Insert(new Def { Category=DefCat.BlockoutTypes,ItemName="Lunch",ItemValue="",ItemColor=Color.LightGray });
			Cache.Refresh(InvalidType.Defs);
			long blockoutType=Defs.GetDefsForCategory(DefCat.BlockoutTypes,true)[0].DefNum;
			List<(Schedule schedule,long[] opNums)> listSchedules=new List<(Schedule schedule,long[] opNums)> {
				(Add(ScheduleType.Employee,8,12,"Front desk",employeeNum:employeeNumBea),Array.Empty<long>()),
				(Add(ScheduleType.Employee,8,17,"",employeeNum:employeeNumAda),Array.Empty<long>()),
				(Add(ScheduleType.Employee,13,17.5,"",employeeNum:employeeNumBea),Array.Empty<long>()),
				(Add(ScheduleType.Provider,8,12,"Morning",provNum:_provNumHygienist,opNums:_opNumB),new[] { _opNumB }),
				(Add(ScheduleType.Provider,9,12,"",provNum:_provNumDoctor),Array.Empty<long>()),
				(Add(ScheduleType.Blockout,12,13,"Lunch",blockoutType:blockoutType,opNums:new[] { _opNumA,_opNumB }),new[] { _opNumA,_opNumB }),
				(Add(ScheduleType.Practice,0,0,"Sample note of the day"),Array.Empty<long>()),
			};
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			JsonObject ToHours(Schedule schedule) {
				return new JsonObject { ["ScheduleNum"]=schedule.ScheduleNum,["ProvNum"]=AppointmentCalls.ToKey(schedule.ProvNum),["EmployeeNum"]=AppointmentCalls.ToKey(schedule.EmployeeNum),
					["SchedDate"]=AppointmentCalls.ToDate(schedule.SchedDate),["StartTime"]=AppointmentCalls.ToTime(schedule.StartTime),["StopTime"]=AppointmentCalls.ToTime(schedule.StopTime),["Note"]=schedule.Note };
			}
			JsonArray ToArray(IEnumerable<JsonObject> rows) => new JsonArray(rows.Select(x => (JsonNode)x).ToArray());
			JsonObject jsonObject=ToAnswer(_date,Array.Empty<JsonObject>(),Array.Empty<AppointmentPeriodPatient>());
			//The API's order: by start time, then number
			List<(Schedule schedule,long[] opNums)> listSorted=listSchedules.OrderBy(x => x.schedule.StartTime).ThenBy(x => x.schedule.ScheduleNum).ToList();
			jsonObject["Employees"]=ToArray(listSorted.Where(x => x.schedule.SchedType==ScheduleType.Employee).Select(x => ToHours(x.schedule)));
			jsonObject["Providers"]=ToArray(listSorted.Where(x => x.schedule.SchedType==ScheduleType.Provider).Select(x => ToHours(x.schedule)));
			jsonObject["Schedules"]=ToArray(listSorted.Select(x => {
				JsonObject jsonObjectSchedule=ApiRowValues.ToJson(ApiRowTables.Get<Schedule>(),x.schedule);
				jsonObjectSchedule["ETag"]="\"s\"";
				jsonObjectSchedule["OperatoryNums"]=AppointmentCalls.ToArray(x.opNums);
				return jsonObjectSchedule;
			}));
			AppointmentPeriodData appointmentPeriodData=new AppointmentPeriodData(new AppointmentPeriodQuestion(_date,_date) { OperatoryNums=new[] { _opNumA,_opNumB },
				Parts=AppointmentPeriodParts.Schedules|AppointmentPeriodParts.Employees|AppointmentPeriodParts.Providers },jsonObject);
			DataTable tableEmployees=Schedules.GetPeriodEmployeeSchedTable(_date,_date,0);
			Assert.AreEqual(3,tableEmployees.Rows.Count);
			AssertSame(tableEmployees,appointmentPeriodData.TableEmpSched);
			DataTable tableProviders=Schedules.GetPeriodProviderSchedTable(_date,_date,0);
			Assert.AreEqual(2,tableProviders.Rows.Count);
			AssertSame(tableProviders,appointmentPeriodData.TableProvSched);
			DataTable tableSchedule=Schedules.GetPeriodSchedule(_date,_date,new List<long> { _opNumA,_opNumB },false);
			Assert.AreEqual(7,tableSchedule.Rows.Count);
			AssertSame(tableSchedule,appointmentPeriodData.TableSchedule);
			//The program's rows can be made of it, as the panel does
			List<Schedule> listRows=Schedules.ConvertTableToList(appointmentPeriodData.TableSchedule);
			CollectionAssert.AreEqual(new[] { _opNumA,_opNumB },listRows.Single(x => x.SchedType==ScheduleType.Blockout).Ops);
		}

		[TestMethod]
		public void WaitingRoom_FromTheAnswer_AsFromTheDatabase_AndByTheApisClock() {
			DateTime dateTimeNow=DateTime.Now;
			dateTimeNow=dateTimeNow.AddTicks(-(dateTimeNow.Ticks%TimeSpan.TicksPerSecond));
			if(dateTimeNow.Hour==0 && dateTimeNow.Minute<30) {
				Assert.Inconclusive("Nobody can have waited yet today.");
			}
			Fb2Db.Execute("DELETE FROM appointment WHERE AptDateTime>="+POut.Date(DateTime.Today)+" AND AptDateTime<"+POut.Date(DateTime.Today.AddDays(1)));
			Patient patient=AddPatient(x => x.Preferred="Sam");
			Appointment Add(double hour,DateTime dateTimeArrived) => AddAppointment(patient,0,x => { x.AptDateTime=DateTime.Today.AddHours(hour);x.DateTimeArrived=dateTimeArrived; });
			Appointment appointmentWaiting=Add(8,dateTimeNow.AddMinutes(-25));
			Appointment appointmentLater=Add(9,dateTimeNow.AddMinutes(20) is DateTime dateTimeLater && dateTimeLater.Date==DateTime.Today ? dateTimeLater : DateTime.Today.AddDays(1).AddSeconds(-1));
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Local,true);
			WaitingPatient ToWaiting(Appointment appointment) => new WaitingPatient { AptNum=appointment.AptNum,PatNum=patient.PatNum,LName=patient.LName,FName=patient.FName,Preferred=patient.Preferred,Op=appointment.Op,
				AptDateTime=PracticeClock.ToApi(appointment.AptDateTime)!.Value,DateTimeArrived=PracticeClock.ToApi(appointment.DateTimeArrived)!.Value };
			JsonObject jsonObject=ToAnswer(_date,Array.Empty<JsonObject>(),Array.Empty<AppointmentPeriodPatient>());
			jsonObject["WaitingRoom"]=new JsonArray(ToNode(ToWaiting(appointmentWaiting)),ToNode(ToWaiting(appointmentLater)));
			AppointmentPeriodData appointmentPeriodData=new AppointmentPeriodData(new AppointmentPeriodQuestion(_date,_date) { Parts=AppointmentPeriodParts.WaitingRoom },jsonObject);
			DataTable tableDatabase=Appointments.GetPeriodWaitingRoomTable(dateTimeNow);
			Assert.AreEqual(1,tableDatabase.Rows.Count);
			AssertSame(tableDatabase,appointmentPeriodData.GetWaitingRoom(dateTimeNow));
			Assert.AreEqual("0:25:00",appointmentPeriodData.GetWaitingRoom(dateTimeNow).Rows[0]["waitTime"]);
			//An arrival entered for later is shown from its time on
			Assert.AreEqual(1,appointmentPeriodData.GetWaitingRoom(appointmentLater.DateTimeArrived.AddSeconds(-1)).Rows.Count);
			Assert.AreEqual(2,appointmentPeriodData.GetWaitingRoom(appointmentLater.DateTimeArrived.AddMilliseconds(1)).Rows.Count);
		}

		///<summary>The three faults of the "[V]" (port note, part D, 2), each on the database's way.</summary>
		[TestMethod]
		public void InsuranceToVerify_EnrollmentWithoutAPlan_WithTheNumberOfAPlan_AndMedicaidsDays() {
			Dictionary<PrefName,string> dictWas=new[] { PrefName.InsVerifyBenefitEligibilityDays,PrefName.InsVerifyPatientEnrollmentDays,PrefName.InsVerifyBenefitEligibilityDaysMedicaid,
				PrefName.InsVerifyPatientEnrollmentDaysMedicaid,PrefName.InsVerifyMedicaidFilingCodes,PrefName.InsVerifyExcludePatVerify }.ToDictionary(x => x,x => PrefC.GetString(x));
			void Set(PrefName prefName,string value) {
				Prefs.UpdateString(prefName,value);
			}
			Carrier carrier=AddCarrier("Fictional Verify",Color.Black);
			Patient patient=AddPatient(x => x.Birthdate=new DateTime(1990,1,2));
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
			PatPlan patPlan=PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
			void Verified(VerifyTypes verifyTypes,long key,int daysAgo) {
				Fb2Db.Execute("DELETE FROM insverify WHERE VerifyType="+(int)verifyTypes+" AND FKey="+key);
				OpenPmsDentalBusiness.Crud.InsVerifyCrud.Insert(new InsVerify { VerifyType=verifyTypes,FKey=key,DateLastVerified=DateTime.Today.AddDays(-daysAgo),Note="" });
			}
			string GetMark(Appointment appointment) {
				return Appointments.GetPeriodApptsTable(_date,_date,appointment.AptNum,false,includeVerifyIns:true).Rows[0]["verifyIns[V]"].ToString()!;
			}
			try {
				Set(PrefName.InsVerifyBenefitEligibilityDays,"90");
				Set(PrefName.InsVerifyPatientEnrollmentDays,"30");
				Set(PrefName.InsVerifyBenefitEligibilityDaysMedicaid,"90");
				Set(PrefName.InsVerifyPatientEnrollmentDaysMedicaid,"10");
				Set(PrefName.InsVerifyMedicaidFilingCodes,"");
				Set(PrefName.InsVerifyExcludePatVerify,"0");
				Verified(VerifyTypes.InsuranceBenefit,insPlan.PlanNum,5);
				Verified(VerifyTypes.PatientEnrollment,patPlan.PatPlanNum,40);
				//No appointment of the period has a plan
				Appointment appointmentNoPlan=AddAppointment(patient,9);
				Assert.AreEqual("V",GetMark(appointmentNoPlan),"the enrollment is 40 days old, 30 are allowed");
				Verified(VerifyTypes.PatientEnrollment,patPlan.PatPlanNum,20);
				Assert.AreEqual("",GetMark(appointmentNoPlan));
				//Medicaid's days, for a plan that no appointment of the period has
				Fb2Db.Execute("UPDATE insplan SET FilingCode=777 WHERE PlanNum="+insPlan.PlanNum);
				Set(PrefName.InsVerifyMedicaidFilingCodes,"777");
				Assert.AreEqual("V",GetMark(appointmentNoPlan),"20 days old, Medicaid's are 10");
				Set(PrefName.InsVerifyMedicaidFilingCodes,"");
				//The number of the coverage is also that of the appointment's plan
				InsPlan insPlanSameNumber=InsPlans.GetPlan(insPlan.PlanNum,null).Copy();
				insPlanSameNumber.PlanNum=patPlan.PatPlanNum;
				Fb2Db.Execute("DELETE FROM insplan WHERE PlanNum="+patPlan.PatPlanNum);
				OpenPmsDentalBusiness.Crud.InsPlanCrud.Insert(insPlanSameNumber,true);
				Appointment appointmentSameNumber=AddAppointment(patient,10,x => x.InsPlan1=patPlan.PatPlanNum);
				Verified(VerifyTypes.InsuranceBenefit,patPlan.PatPlanNum,5);
				Verified(VerifyTypes.PatientEnrollment,patPlan.PatPlanNum,40);
				Assert.AreEqual("V",GetMark(appointmentSameNumber));
				//"Don't Verify" on the plan: the benefits never, the enrollment only with the preference
				Fb2Db.Execute("UPDATE insplan SET HideFromVerifyList=1 WHERE PlanNum="+insPlan.PlanNum);
				Assert.AreEqual("V",GetMark(appointmentNoPlan));
				Set(PrefName.InsVerifyExcludePatVerify,"1");
				Assert.AreEqual("",GetMark(appointmentNoPlan));
			}
			finally {
				foreach(KeyValuePair<PrefName,string> keyValuePair in dictWas) {
					Set(keyValuePair.Key,keyValuePair.Value);
				}
			}
		}
	}
}
