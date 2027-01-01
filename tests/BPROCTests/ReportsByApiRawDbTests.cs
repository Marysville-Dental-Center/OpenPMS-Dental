// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, sections 10 and 11): the raw reports and those of public health show and write the same through the OpenPMS API as from the database: Patients - Raw
// and Referrals - Raw with their conditions, the reports of the recall and the confirmation list, Patient Notes, Raw Population and Raw Screening Data, the Dental Sealant Measure, UDS+, and the two files of
// a state's primary care program. Through the windows, with made-up rows; the API's answers are made by StandIn from the rows of the database for what the question asks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiRawDbTests:ReportsByApiDbTestsBase {
		private readonly string _lName=Unique("Fictional");
		private readonly List<Patient> _listPatients=new List<Patient>();
		private readonly List<long> _listRecallNums=new List<long>();
		private readonly List<long> _listAptNums=new List<long>();
		private long _specialty;
		private long _recallStatus;
		private long _feeSchedNum;

		///<summary>A patient of each clinic and one of none; the first has a plan, a recall, an appointment and a referral.</summary>
		[TestInitialize]
		public void MakeRawRows() {
			DataCore.NonQ("DELETE FROM referral");
			DataCore.NonQ("DELETE FROM recall");
			_specialty=DefT.CreateDefinition(DefCat.ProviderSpecialties,Unique("Special ")).DefNum;
			_recallStatus=DefT.CreateDefinition(DefCat.RecallUnschedStatus,Unique("Called ")).DefNum;
			_feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,Unique("Fees "));
			FeeScheds.RefreshCache();
			InsPlan insPlan=InsPlanT.CreateInsPlan(CarrierT.CreateCarrier(Unique("Placeholder Dental ")).CarrierNum);
			int count=0;
			foreach(long clinicNum in new[] { _clinicMain.ClinicNum,_clinicHidden.ClinicNum,_clinicOther.ClinicNum,0 }) {
				count++;
				DateTime date=DATE.AddDays(count);
				Patient patient=PatientT.CreatePatient(lName:_lName,fName:"Person"+count,middleI:"M",clinicNum:clinicNum,priProvNum:count%2==0 ? _provNumOther : _provNumOwn);
				DataCore.NonQ("UPDATE patient SET Preferred='"+(count==1 ? "Kit" : "")+"',Birthdate="+POut.Date(count==4 ? DateTime.MinValue : new DateTime(1970+count,3,1+count))+",Address='"+count
					+" Example Ave',City='Example City',State='CA',Zip='9000"+count+"',HmPhone='555-010"+count+"',WirelessPhone='555-012"+count+"',Email='person"+count+"@example.com',Gender="+(count%3)
					+",Position="+(count%4)+",GradeLevel="+count+",Urgency="+(count%4)+",EstBalance="+POut.Double(count*10.5)+",BalTotal="+POut.Double(count*20.25)+",InsEst="+count+",SecProv="
					+POut.Long(count==1 ? _provNumOther : 0)+",FeeSched="+POut.Long(count==2 ? _feeSchedNum : 0)+",DateFirstVisit="+POut.Date(count==3 ? DateTime.MinValue : date)+",AddrNote='Beside the "+(count==4 ? "lake"
					: "park")+"',MedUrgNote='"+(count==4 ? "" : "None")+"',CreditType='"+(count==1 ? "A" : "")+"',PatStatus="+(count==2 ? 2 : 0)+",Guarantor="+POut.Long(count==2 ? _listPatients[0].PatNum : patient.PatNum)
					+",StudentStatus='"+(count==1 ? "f" : "N")+"',SSN='00012345"+count+"' WHERE PatNum="+POut.Long(patient.PatNum));
				if(count==2) {//as in old rows
					DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(patient.PatNum));
				}
				_listPatients.Add(Patients.GetPat(patient.PatNum));
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,date,provNum:_provNumOwn);
				ProcedureT.CreateProcedure(patient,"D1110",count==4 ? ProcStat.TP : ProcStat.C,"",80,date.AddDays(20),provNum:_provNumOther);
				long recallNum=RecallT.CreateRecall(patient.PatNum,0,date,new Interval(3,2,6,count%2),count==1 ? _recallStatus : 0,dateDueCalc:date).RecallNum;
				_listRecallNums.Add(recallNum);
				Operatory operatory=OperatoryT.CreateOperatory(Unique("op"),Unique("op"),_provNumOwn,0,clinicNum);
				_listAptNums.Add(AppointmentT.CreateAppointment(patient.PatNum,date.AddHours(8+count),operatory.OperatoryNum,_provNumOwn,clinicNum:clinicNum).AptNum);
				Referral referral=ReferralT.CreateReferralWithoutRefAttach(count==3 ? _listPatients[0].PatNum : 0,lName:Unique("Referrer"+count+" "),fName:"Sam");
				DataCore.NonQ("UPDATE referral SET City='Example City',Telephone='555010000"+count+"',Specialty="+POut.Long(count==1 ? _specialty : 0)+",IsHidden="+(count%2)+",NotPerson="+(count==4 ? 1 : 0)
					+",Note='Of "+count+"' WHERE ReferralNum="+POut.Long(referral.ReferralNum));
				RefAttaches.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=referral.ReferralNum,RefType=count==2 ? ReferralType.RefTo : ReferralType.RefFrom,RefDate=date,Note="" });
				if(count==1) {
					InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
					PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
					DataCore.NonQ("UPDATE patplan SET Relationship=2 WHERE PatNum="+POut.Long(patient.PatNum));
				}
			}
			Referrals.RefreshCache();
			Operatories.RefreshCache();
		}

		#region The stand-in
		///<summary>By the column's key: its kind, and the value of the database in it.</summary>
		private static (string kind,Func<object,object?> funcToValue) GetColumn(string key) {
			object? ToNum(object value) => PIn.Long(value.ToString())==0 ? null : (object)PIn.Long(value.ToString());
			object? ToDate(object value) => value is DateTime date && date.Year>1880 ? (object)date : null;
			Func<object,object?> ToName<T>() where T:struct,Enum => value => value is DBNull ? null : ((T)Enum.ToObject(typeof(T),PIn.Long(value.ToString()))).ToString();
			switch(key) {
				case "PatStatus": return ("Text",ToName<PatientStatus>());
				case "Gender": return ("Text",ToName<PatientGender>());
				case "Position": return ("Text",ToName<PatientPosition>());
				case "GradeLevel": return ("Text",ToName<PatientGrade>());
				case "Urgency": return ("Text",ToName<TreatmentUrgency>());
				case "PriRelationship": case "SecRelationship": return ("Text",ToName<Relat>());
				case "PlaceService": return ("Text",ToName<PlaceOfService>());
				case "RaceOld": return ("Text",ToName<PatientRaceOld>());
				case "HasCaries": case "EarlyChildCaries": case "CariesExperience": case "ExistingSealants": case "NeedsSealants": case "MissingAllTeeth": return ("Text",ToName<YN>());
				case "BillingType": case "RecallStatus": case "ReferralSpecialty": case "Specialty": return ("Definition",ToNum);
				case "PriProv": case "SecProv": return ("Provider",ToNum);
				case "PatNum": case "Guarantor": case "ResponsParty": case "ReferralPatNum": return ("Patient",ToNum);
				case "FeeSched": return ("FeeSchedule",ToNum);
				case "EmployerNum": return ("Employer",ToNum);
				case "ClinicNum": return ("Clinic",ToNum);
				case "SiteNum": return ("Site",ToNum);
				case "ReferralNum": return ("Referral",ToNum);
				case "EstBalance": case "Bal0To30": case "Bal31To60": case "Bal61To90": case "BalOver90": case "InsEst": case "BalTotal": case "PayPlanDue": return ("Money",x => PIn.Decimal(x.ToString()));
				case "PatientBirthdate": case "DateFirstVisit": case "AdmitDate": case "FirstCompleteProc": case "LastCompleteProc": case "DateDue": case "Date": return ("Date",ToDate);
				case "DateTStamp": case "AptDateTime": return ("DateTime",ToDate);
				case "RecallInterval": case "BrokenCount": return ("Count",x => PIn.Long(x.ToString()));
				case "Age": return ("Age",ToNum);
				case "ReferralIsHidden": case "ReferralNotPerson": case "ReferralUsingTIN": case "IsHidden": case "NotPerson": case "UsingTIN": case "PlannedIsDone":
					return ("YesNo",x => PIn.Long(x.ToString())!=0);
				default: return ("Text",x => x.ToString());
			}
		}

		///<summary>As Patients.GetNameLF writes a name.</summary>
		private static string GetSqlName(string table) {
			return "(SELECT CONCAT(p.LName,',',IF(p.Preferred='','',CONCAT(' \\'',p.Preferred,'\\'')),IF(p.FName='','',CONCAT(' ',p.FName)),IF(COALESCE(p.MiddleI,'')='','',CONCAT(' ',p.MiddleI))) FROM patient p WHERE p.PatNum="+table+")";
		}

		private const string SQL_CARRIER="(SELECT CarrierName FROM patplan,inssub,insplan,carrier WHERE patplan.PatNum=patient.PatNum AND patplan.InsSubNum=inssub.InsSubNum AND inssub.PlanNum=insplan.PlanNum"
			+" AND insplan.CarrierNum=carrier.CarrierNum AND patplan.Ordinal=";

		///<summary>What the database has for the key.</summary>
		private static string GetSql(string key) {
			switch(key) {
				case "PatientBirthdate": return "patient.Birthdate";
				case "PatientFullName": return GetSqlName("patient.PatNum");
				case "GuarantorFullName": return GetSqlName("patient.Guarantor");
				case "Bal0To30": return "patient.Bal_0_30";
				case "Bal31To60": return "patient.Bal_31_60";
				case "Bal61To90": return "patient.Bal_61_90";
				case "FirstCompleteProc": return RawReportConditions.GetSqlCompleted(true);
				case "LastCompleteProc": return RawReportConditions.GetSqlCompleted(false);
				case "FirstVisit": return "(SELECT MIN(ProcDate) FROM procedurelog WHERE PatNum=patient.PatNum AND ProcStatus!=6)";
				case "LastVisit": return "(SELECT MAX(ProcDate) FROM procedurelog WHERE PatNum=patient.PatNum AND ProcStatus!=6)";
				case "Birthday": return "IF(patient.Birthdate>'1880-01-01',DATE_FORMAT(patient.Birthdate,'%m-%d'),NULL)";
				case "BirthMonth": return "IF(patient.Birthdate>'1880-01-01',MONTH(patient.Birthdate),NULL)";
				case "Age": return "IF(patient.Birthdate>'1880-01-01',TIMESTAMPDIFF(YEAR,patient.Birthdate,CURDATE()),NULL)";
				case "ReferredByProvider": return "IF(referral.PatNum=0,referral.LName,NULL)";
				case "ReferredByPatient": return "IF(referral.PatNum>0,referral.LName,NULL)";
				case "RecallStatus": case "DateDue": return "recall."+key;
				case "RecallInterval": return "((recall.RecallInterval DIV 16777216)*12+(recall.RecallInterval DIV 65536) MOD 256)";
				case "AptDateTime": return "appointment.AptDateTime";
				case "PriCarrier": return SQL_CARRIER+"1)";
				case "SecCarrier": return SQL_CARRIER+"2)";
				case "PriRelationship": return "(SELECT Relationship FROM patplan WHERE patplan.PatNum=patient.PatNum AND Ordinal=1)";
				case "SecRelationship": return "(SELECT Relationship FROM patplan WHERE patplan.PatNum=patient.PatNum AND Ordinal=2)";
				case "ReferralNum": return "referral.ReferralNum";
			}
			return key.StartsWith("Referral",StringComparison.Ordinal) ? "referral."+key.Substring("Referral".Length) : "patient."+key;
		}

		///<summary>The conditions as the specification reads them: all of them, and of several values any or none.</summary>
		private static string GetWhere(ReportRunRequest reportRunRequest,Func<string,string> funcGetSql) {
			string where="";
			foreach(RawReportCondition rawReportCondition in GetOption(reportRunRequest,"Where",new List<RawReportCondition>())) {
				List<string> listValues=rawReportCondition.Values.Select(x => ((JsonElement)x).ToString()).Select(x => x=="True" ? "1" : x=="False" ? "0" : x).ToList();
				Type? type=rawReportCondition.Field switch { "PatStatus" => typeof(PatientStatus),"Gender" => typeof(PatientGender),"Position" => typeof(PatientPosition),_ => null };
				if(type!=null) {
					listValues=listValues.Select(x => Convert.ToInt32(Enum.Parse(type,x)).ToString()).ToList();
				}
				string sql=funcGetSql(rawReportCondition.Field);
				string value="'"+POut.String(listValues[0])+"'";
				Assert.IsTrue(listValues.Count==1 || rawReportCondition.Compare=="Equals" || rawReportCondition.Compare=="NotEquals",rawReportCondition.Compare);
				string all=string.Join(",",listValues.Select(x => "'"+POut.String(x)+"'"));
				if(rawReportCondition.Field=="PatientBirthdate") {
					where+=" AND patient.Birthdate>'1880-01-01'";//who has none is never in it
				}
				where+=" AND "+sql+(rawReportCondition.Compare switch { "Contains" => " LIKE '%"+POut.String(listValues[0])+"%'","Equals" => " IN("+all+")","NotEquals" => " NOT IN("+all+")","After" => ">"+value,
					"Before" => "<"+value,"From" => ">="+value,"To" => "<="+value,_ => throw new AssertFailedException(rawReportCondition.Compare) });
			}
			return where;
		}

		private static ReportStandInTable MakeTable(string key,DataTable table,IEnumerable<string> keys) {
			List<string> listKeys=keys.ToList();
			ReportStandInTable reportStandInTable=new ReportStandInTable(key,"",listKeys.Select(x => x+":"+GetColumn(x).kind).ToArray());
			foreach(DataRow row in table.Rows) {
				reportStandInTable.Add(listKeys.Select((x,i) => GetColumn(x).funcToValue(row[i])).ToArray());
			}
			return reportStandInTable;
		}

		private static string GetAndInClinics(string column) {
			return Clinics.GetAndInClinics(column,Clinics.GetClinicNumsOfAll(Security.CurUser));
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			List<string> listFields=GetOption(reportRunRequest,"Fields",new List<string>());
			DateTime dateFrom=reportRunRequest.DateFrom?.ToDateTime(default)??DateTime.MinValue;
			DateTime dateTo=reportRunRequest.DateTo?.ToDateTime(default)??DateTime.MinValue;
			ReportStandInTable Read(string key,IEnumerable<string> keys,string from) {
				return MakeTable(key,DataCore.GetTable("SELECT "+string.Join(",",keys.Select((x,i) => GetSql(x)+" c"+i))+" "+from),keys);
			}
			DataTable table;
			switch(report) {
				case "RecallsRaw":
					Assert.IsFalse(listFields.Contains("PatNum"),"PatNum is in every answer.");
					return ReportStandIn.MakeRun(report,new[] { Read("Recalls",listFields.Prepend("PatNum"),"FROM patient,recall WHERE patient.PatNum=recall.PatNum AND recall.RecallNum IN("
						+string.Join(",",GetOption(reportRunRequest,"RecallNums",new List<long>()))+") ORDER BY patient.LName,patient.FName") });
				case "ConfirmationsRaw":
					Assert.IsFalse(listFields.Contains("PatNum"),"PatNum is in every answer.");
					return ReportStandIn.MakeRun(report,new[] { Read("Appointments",listFields.Prepend("PatNum"),"FROM patient,appointment WHERE patient.PatNum=appointment.PatNum AND appointment.AptNum IN("
						+string.Join(",",GetOption(reportRunRequest,"AptNums",new List<long>()))+") ORDER BY patient.LName,patient.FName") });
				case "PatientsRaw":
					List<string> listKeys=listFields.Prepend("PatNum").Concat(GetOption(reportRunRequest,"ReferralFields",new List<string>())).ToList();
					string where=GetWhere(reportRunRequest,GetSql);
					string from="FROM patient ";
					if(listKeys.Any(x => GetSql(x).Contains("referral.")) || where.Contains("referral.")) {
						from+="INNER JOIN refattach ON refattach.PatNum=patient.PatNum INNER JOIN referral ON referral.ReferralNum=refattach.ReferralNum ";
						List<string> listTypes=GetOption(reportRunRequest,"ReferralTypes",new List<string>());
						if(listTypes.Count>0) {
							where+=" AND refattach.RefType IN("+string.Join(",",listTypes.Select(x => (int)Enum.Parse<ReferralType>(x)))+")";
						}
					}
					if(listKeys.Contains("RecallStatus") || where.Contains("recall.")) {
						from+="INNER JOIN recall ON recall.PatNum=patient.PatNum ";
					}
					return ReportStandIn.MakeRun(report,new[] { Read("Patients",listKeys,from+"WHERE TRUE"+where+GetAndInClinics("patient.ClinicNum")) });
				case "ReferralsRaw":
					return ReportStandIn.MakeRun(report,new[] { MakeTable("Referrals",DataCore.GetTable("SELECT ReferralNum,"+string.Join(",",listFields)+" FROM referral WHERE TRUE"+GetWhere(reportRunRequest,x => x)),
						listFields.Prepend("ReferralNum")) });
				case "PatientNotes":
					string[] arrayKeys=new[] { "PatNum","GuarantorFullName","LName","FName","Preferred","PatStatus","Gender","PatientBirthdate","Address","Address2","City","State","Zip","HmPhone","WkPhone","WirelessPhone","Guarantor","PriProv","AddrNote",
						"FamFinUrgNote","MedUrgNote","ApptModNote","DateFirstVisit" };
					table=DataCore.GetTable("SELECT "+string.Join(",",arrayKeys.Select((x,i) => GetSql(x)+" c"+i))+" FROM patient WHERE CONCAT_WS('\n',AddrNote,FamFinUrgNote,MedUrgNote,ApptModNote,"
						+"EmploymentNote) LIKE '%"+POut.String(reportRunRequest.Text??"")+"%'"+GetAndInClinics("patient.ClinicNum")+" ORDER BY LName,FName");
					return ReportStandIn.MakeRun(report,new[] { MakeTable("Patients",table,arrayKeys) });
				case "RawPopulationData":
					table=DataCore.GetTable(RpPublicHealthRaw.GetPopulationQuery(GetOption(reportRunRequest,"BrokenAdjTypes",new List<long>()),dateFrom,dateTo));
					ReportStandInTable tablePatients=new ReportStandInTable("Patients","","PatNum:Patient","PatientFullName:Text","Date:Date","ProvNum:Provider","County:Text","CountyCode:Text","School:Text","SchoolCode:Text","GradeLevel:Text",
						"PatientBirthdate:Date","Races:Text:List","RaceCodes:Text:List","Gender:Text","Urgency:Text","BillingType:Definition","PlannedIsDone:YesNo","BrokenCount:Count");
					foreach(DataRow row in table.Rows) {
						object? Value(string key,string column) => GetColumn(key).funcToValue(row[column]);
						bool isDeclined=row["Race"].ToString()=="DECLINED TO SPECIFY";
						string[] arrayRaces=row["Race"].ToString()=="" ? new string[0] : new[] { isDeclined ? "Decline to specify" : row["Race"].ToString()! };
						tablePatients.Add(Value("PatNum","PatNum"),Patients.GetNameLF(PIn.Long(row["PatNum"].ToString())),Value("Date","ProcDate"),Providers.GetFirstOrDefault(x => x.LName+", "+x.FName==row["ProvName"].ToString())?.ProvNum,Value("County","County"),
							Value("County","CountyCode"),Value("County","gradeschool"),Value("County","schoolCode"),Value("GradeLevel","GradeLevel"),Value("PatientBirthdate","Birthdate"),arrayRaces,
							arrayRaces.Select(x => isDeclined ? PatientRace.DECLINE_SPECIFY_RACE_CODE : "0000-0").ToArray(),Value("Gender","Gender"),Value("Urgency","Urgency"),Value("BillingType","BillingType"),
							Value("PlannedIsDone","PlannedIsDone"),Value("BrokenCount","NumberBroken"));
					}
					return ReportStandIn.MakeRun(report,new[] { tablePatients });
				case "RawScreeningData":
					return ReportStandIn.MakeRun(report,new[] { MakeTable("Screenings",DataCore.GetTable(RpPublicHealthRaw.GetScreeningQuery(dateFrom,dateTo,false)),new[] { "Date","ProvName","County","CountyCode","School",
						"SchoolCode","PlaceService","GradeLevel","Age","PatientBirthdate","RaceOld","Gender","Urgency","HasCaries","EarlyChildCaries","CariesExperience","ExistingSealants","NeedsSealants",
						"MissingAllTeeth","Comments" }) });
				case "DentalSealantMeasure":
					ReportStandInTable tableProviders=new ReportStandInTable("Providers","","ProvNum:Provider","Numerator:Count:Sum","Denominator:Count:Sum","PercentMet:Percent");
					foreach(DataRow row in RpDentalSealantMeasure.GetDentalSealantMeasureTable(GetOption(reportRunRequest,"Year",0).ToString()).Rows) {
						Provider provider=Providers.GetFirstOrDefault(x => x.LName==row["Provider"].ToString() || x.LName+", "+x.FName==row["Provider"].ToString())!;
						tableProviders.Add(provider.ProvNum,PIn.Long(row["Numerator"].ToString()),PIn.Long(row["Denominator"].ToString()),PIn.Decimal(row["Percentage Met"].ToString()));
					}
					return ReportStandIn.MakeRun(report,new[] { tableProviders });
				case "UdsPlus":
					return StandInUdsPlus(reportRunRequest,dateFrom,dateTo);
				case "EligibilityFile":
					return StandInEligibility();
				case "EncounterFile":
					return StandInEncounters();
				default:
					throw new AssertFailedException(report);
			}
		}

		private static JsonObject StandInUdsPlus(ReportRunRequest reportRunRequest,DateTime dateFrom,DateTime dateTo) {
			Assert.IsTrue(UdsPlusLineMap.TryParse(PrefC.GetString(PrefName.UdsPlusDentalLineCodes),out UdsPlusLineMap udsPlusLineMap,out string error),error);
			UdsPlusResult udsPlusResult=RpUdsPlus.Run(udsPlusLineMap,dateFrom,dateTo,reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser),reportRunRequest.ProvNums??new List<long>());
			ReportStandInTable tableLines=new ReportStandInTable("Lines","","LineOrder:Number","Line:Text","Service:Text","Visits:Count","Patients:Count");
			for(int i=0;i<udsPlusResult.ListLineCounts.Count;i++) {
				UdsPlusLineCount udsPlusLineCount=udsPlusResult.ListLineCounts[i];
				tableLines.Add(i+1,udsPlusLineCount.Line,udsPlusLineCount.Description,udsPlusLineCount.Visits,udsPlusLineCount.Patients);
			}
			List<ReportStandInTable> listTables=new List<ReportStandInTable> { tableLines,
				new ReportStandInTable("Total","","Visits:Count","Patients:Count").Add(udsPlusResult.TotalVisits,udsPlusResult.TotalPatients) };
			if(GetOption(reportRunRequest,"IncludeVisits",false)) {
				ReportStandInTable tableVisits=new ReportStandInTable("Visits","","PatNum:Patient","PatientBirthdate:Date","Gender:Text","Zip:Text","Races:Text:List","RaceCodes:Text:List","Ethnicities:Text:List",
					"EthnicityCodes:Text:List","Language:Text","InsuranceType:Text","InsuranceFilingCode:Text","Date:Date","ProcCodes:Text:List","LineOrder:Number","Line:Text","Service:Text");
				string[] Split(string text,string separator) => text.Split(separator,StringSplitOptions.RemoveEmptyEntries);
				foreach(UdsPlusVisitRow udsPlusVisitRow in udsPlusResult.ListVisitRows) {
					string insuranceType=udsPlusVisitRow.InsuranceType==RpUdsPlus.INS_NONE ? "None" : udsPlusVisitRow.InsuranceType==RpUdsPlus.INS_PRIVATE ? "Private" : throw new AssertFailedException(udsPlusVisitRow.InsuranceType);
					tableVisits.Add(udsPlusVisitRow.PatNum,udsPlusVisitRow.DateOfBirth.Year<1880 ? null : (object)udsPlusVisitRow.DateOfBirth,udsPlusVisitRow.Sex,udsPlusVisitRow.Zip,Split(udsPlusVisitRow.Race,"; "),
						Split(udsPlusVisitRow.RaceCodes,"; "),Split(udsPlusVisitRow.Ethnicity,"; "),Split(udsPlusVisitRow.EthnicityCodes,"; "),udsPlusVisitRow.PreferredLanguage,insuranceType,
						udsPlusVisitRow.InsuranceFilingCode,udsPlusVisitRow.VisitDate,Split(udsPlusVisitRow.ProcCodes,";"),1,udsPlusVisitRow.UdsLine,udsPlusVisitRow.UdsService);
				}
				listTables.Add(tableVisits);
			}
			return ReportStandIn.MakeRun("UdsPlus",listTables);
		}

		private Patient _patientOfProgram=new Patient();
		private long _clinicNumOfProgram;
		private string _address2OfProgram="";

		private JsonObject StandInEligibility() {
			return ReportStandIn.MakeRun("EligibilityFile",new[] { new ReportStandInTable("Patients","","PatNum:Patient","ProgramId:Text","ClinicNum:Clinic","SiteId:Text","PatientBirthdate:Date","Position:Text",
				"Race:Text","Address:Text","Address2:Text","City:Text","State:Text","Zip:Text","HouseholdIncome:Text","PercentOfPoverty:Text","Copay:Money","DateEffective:Date","EligibilityStatus:Text")
				.Add(_patientOfProgram.PatNum,"123456789",_clinicNumOfProgram,"12345",new DateTime(1980,2,3),"Married","HawaiiOrPacIsland","12 O'Hara St",_address2OfProgram,"Testville","AZ","85001","$12,345.60","90%",20.4m,
					new DateTime(2003,7,15),"A") });
		}

		private JsonObject StandInEncounters() {
			return ReportStandIn.MakeRun("EncounterFile",new[] { new ReportStandInTable("Visits","","AptNum:Appointment","Date:Date","PatNum:Patient","ProgramId:Text","PatientBirthdate:Date","Gender:Text","Address:Text",
				"Address2:Text","City:Text","State:Text","Zip:Text","IsSubscriber:YesNo","Position:Text","Employment:Text","StudentStatus:Text","ProcCode:Text","Fee:Money","TotalFee:Money","AmountPaid:Money",
				"ClinicNum:Clinic","SiteId:Text","ProvNum:Provider","StateLicense:Text","ProvFName:Text","ProvMI:Text","ProvLName:Text")
				.Add(1L,DATE,_patientOfProgram.PatNum,"123456789",new DateTime(1980,2,3),"Male","12 O'Hara St",_address2OfProgram,"Testville","AZ","85001",true,"Married","NotEmployed","f","D0120",50m,130m,50.4m,
					_clinicNumOfProgram,"12345",_provNumOwn,"LIC7","Pat","",Providers.GetFirstOrDefault(x => x.ProvNum==_provNumOwn)!.LName) });
		}
		#endregion The stand-in

		#region Both ways
		///<summary>What the query window shows, readable and raw: the headings, and the rows in one order, for the program's query has none.</summary>
		private static string GetShown(Form formOpen) {
			string shown="";
			bool isUserQuery=formOpen is FormUserQuery;
			foreach(string radio in new[] { "radioHuman","radioRaw" }) {
				WindowRig.Get<RadioButton>(formOpen,radio).Checked=true;
				WindowRig.Call(formOpen,radio+"_Click");
				List<string> listRows;
				string headings;
				if(isUserQuery) {
					GridOD gridOD=WindowRig.Get<GridOD>(formOpen,"_gridResults");
					headings=string.Join("|",gridOD.Columns.Select(x => x.Heading));
					listRows=gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))).ToList();
				}
				else {
					DataGridView dataGridView=WindowRig.Get<DataGridView>(formOpen,"grid2");
					headings=string.Join("|",dataGridView.Columns.Cast<DataGridViewColumn>().Select(x => x.HeaderText));
					listRows=((DataTable)dataGridView.DataSource).Select().Select(x => string.Join("|",x.ItemArray.Select(y => ODNumberText.ToStringNetFxIfNumber(y)))).ToList();
				}
				shown+=radio+" "+headings+"\r\n"+string.Join("\r\n",listRows.OrderBy(x => x,StringComparer.Ordinal))+"\r\n";
			}
			return shown;
		}

		///<summary>The query window that opens, from the database and through the API. Gives what it shows; the message instead, when none opens.</summary>
		private string CompareQuery(Action<bool> actionOpen) {
			string Show(bool isByApi) {
				string shown="";
				List<string> listTexts=WindowRig.Run(() => actionOpen(isByApi),formOpen => {
					if(formOpen is FormQuery || formOpen is FormUserQuery) {
						if(!isByApi && formOpen is FormUserQuery) {//its query runs in the background
							DateTime dateTimeEnd=DateTime.Now.AddSeconds(30);
							while(WindowRig.Get<object?>(formOpen,"_odThreadQuery")!=null && DateTime.Now<dateTimeEnd) {
								Application.DoEvents();
							}
						}
						shown=GetShown(formOpen);
						Assert.AreEqual(!isByApi,WindowRig.Get<Control>(formOpen,"textQuery").Visible,"There is no query through the API.");
					}
					return false;
				});
				return shown=="" ? string.Join(" | ",listTexts) : shown;
			}
			ApiRouting.FuncIsReadRoutedOverride=null;
			string shownDb=Show(false);
			StringAssert.Contains(shownDb,"radioRaw");
			RouteByApi();
			string shownApi=Show(true);
			ApiRouting.FuncIsReadRoutedOverride=null;
			Assert.AreEqual(shownDb,shownApi);
			return shownApi;
		}
		#endregion Both ways

		///<summary>Without a query, the format box stands at the left edge of both query windows, at every scale and also after the window grew. The LayoutManager takes the anchors in the constructor:
		///a box moved after that came to stand outside the window.</summary>
		[DataTestMethod]
		[DataRow(false,1f)]
		[DataRow(false,1.5f)]
		[DataRow(true,1f)]
		[DataRow(true,1.5f)]
		public void QueryWindowOfATable_HasTheFormatBoxAtTheLeftEdge(bool isUserQuery,float scale) {
			WindowRig.Run(() => {
				using DataTable table=new DataTable();
				table.Columns.Add("PatNum");
				Dictionary<long,string> dictNames=new Dictionary<long,string>();
				using FormODBase form=isUserQuery ? new FormUserQuery(table,dictNames) : (FormODBase)new FormQuery(table,dictNames);
				LayoutManagerForms layoutManager=form.GetLayoutManager();
				layoutManager.SetScaleMS(scale);
				foreach(int width in new[] { 1300,1900 }) {
					form.Size=new System.Drawing.Size(layoutManager.Scale(width),layoutManager.Scale(900));
					layoutManager.LayoutFormBoundsAndFonts(form);
					Control groupBox=WindowRig.Get<Control>(form,"groupBox1");
					Control panel=groupBox.Parent!;
					Assert.AreEqual(0,groupBox.Left);
					Assert.IsTrue(panel.Left>=0 && panel.Left<=layoutManager.Scale(1),"The left edge at "+width+": "+panel.Left);
					Assert.IsTrue(panel.Width>=groupBox.Width && panel.Right<=panel.Parent!.Width,"The box is whole at "+width+".");
				}
			});
		}

		[TestMethod]
		public void RecallsRaw_EveryField_IsTheSame() {
			string shown=CompareQuery(isByApi => {
				using FormRpRecall formRpRecall=new FormRpRecall(_listRecallNums);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpRecall,"listPatientSelect2").SetAll(true);
				WindowRig.Call(formRpRecall,"listPatientSelect2_SelectedIndexChanged");
				WindowRig.Call(formRpRecall,"butOK_Click");
			});
			StringAssert.Contains(shown,"MonthInterval");
			StringAssert.Contains(shown,_lName+", 'Kit' Person1 M");
			Assert.AreEqual(1,_listAsked.Count);
		}

		[TestMethod]
		public void ConfirmationsRaw_EveryField_IsTheSame_AndNoPlanIsNoRelationship() {
			string shown=CompareQuery(isByApi => {
				using FormRpConfirm formRpConfirm=new FormRpConfirm(_listAptNums.ToArray());
				WindowRig.Call(formRpConfirm,"FormRpConfirm_Load");
				WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpConfirm,"listSelect2").SetAll(true);
				WindowRig.Call(formRpConfirm,"butOK_Click");
			});
			StringAssert.Contains(shown,"|"+Relat.Child+"|");
			Assert.IsFalse(shown.Contains("|"+Relat.Self+"|"),shown);
		}

		[TestMethod]
		public void ManyRowsOfAList_AreAskedInRunsOfAThousand() {
			RouteByApi();
			List<long> listNums=Enumerable.Range(1,2300).Select(x => 9000000L+x).Concat(_listAptNums).ToList();
			string shown="";
			WindowRig.Run(() => {
				using FormRpConfirm formRpConfirm=new FormRpConfirm(listNums.ToArray());
				WindowRig.Call(formRpConfirm,"FormRpConfirm_Load");
				WindowRig.Call(formRpConfirm,"butOK_Click");
			},formOpen => {
				if(formOpen is FormQuery) {
					shown=GetShown(formOpen);
				}
				return false;
			});
			CollectionAssert.AreEqual(new[] { 1000,1000,304 },_listAsked.Select(x => GetOption(x.reportRunRequest,"AptNums",new List<long>()).Count).ToArray());
			StringAssert.Contains(shown,"Person4");
		}

		#region Patients - Raw
		private static void SelectFields(Form form,string list,Func<string,bool> funcIsChosen) {
			OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,list);
			listBox.ClearSelected();
			for(int i=0;i<listBox.Items.Count;i++) {
				if(funcIsChosen((string)listBox.Items.GetObjectAt(i))) {
					listBox.SetSelected(i);
				}
			}
			WindowRig.Call(form,list+"_SelectedIndexChanged");
		}

		private static void AddCondition(Form form,string field,string comparison,string value,string[] arrayChoices) {
			object dropListFilter=WindowRig.Get<object>(form,"DropListFilter");
			dropListFilter.GetType().GetProperty("SelectedItem")!.SetValue(dropListFilter,field);
			WindowRig.Call(form,"DropListFilter_SelectedIndexChanged");
			OpenPmsDental.UI.ListBox listConditions=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listConditions");
			listConditions.SelectedIndex=Enumerable.Range(0,listConditions.Items.Count).First(x => listConditions.Items.GetTextShowingAt(x)==comparison);
			if(arrayChoices.Length>0) {
				OpenPmsDental.UI.ListBox listBox=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,form is FormRpPatients ? "listBoxColumns" : "listOptions");
				for(int i=0;i<listBox.Items.Count;i++) {
					if(arrayChoices.Contains(listBox.Items.GetTextShowingAt(i))) {
						listBox.SetSelected(i);
					}
				}
				Assert.AreEqual(arrayChoices.Length,listBox.SelectedIndices.Count,field);
			}
			else {
				string box=form is FormRpReferrals ? "textBox" : field=="Age" ? "TextValidAge" : field.StartsWith("Birth",StringComparison.Ordinal) || field.Contains("Visit") || field.Contains("Complete") ? "TextDate" : "TextBox";
				WindowRig.Get<Control>(form,box).Text=value;
			}
			WindowRig.Call(form,"butAddFilter_Click");
		}

		[TestMethod]
		public void PatientsRaw_EveryField_IsTheSame() {
			string shown=CompareQuery(isByApi => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				SelectFields(formRpPatients,"listPatientSelect",x => x!="TrophyFolder");
				SelectFields(formRpPatients,"listReferredToSelect",x => true);
				WindowRig.Call(formRpPatients,"butOK_Click");
			});
			StringAssert.Contains(shown,"First Complete Proc Date");
			StringAssert.Contains(shown,"LName_1");
			Assert.AreEqual(1,_listAsked.Count);
		}

		[TestMethod]
		public void PatientsRaw_EveryKindOfCondition_IsTheSame() {
			string date3=new DateTime(1973,3,4).ToShortDateString();
			List<string> listWrong=new List<string>();//all of them at once
			foreach((string field,string comparison,string value,string[] arrayChoices,string persons) in new (string,string,string,string[],string)[] {
				("LName","LIKE",_lName.Substring(2),new string[0],"1234"),
				("FName","=","Person2",new string[0],"2"),
				("FName","<>","Person2",new string[0],"134"),
				("AddrNote","LIKE","lake",new string[0],"4"),
				("Zip",">=","90003",new string[0],"34"),
				("EstBalance",">","10.5",new string[0],"234"),
				("Birthdate","=",date3,new string[0],"3"),
				("Birthdate","LIKE",date3,new string[0],"3"),
				("Birthdate","<",date3,new string[0],"12"),
				("Birthday",">=",date3,new string[0],"3"),
				("Birthday","LIKE",date3,new string[0],"123"),
				("Age",">",Patients.DateToAge(new DateTime(1973,3,4)).ToString(),new string[0],"12"),
				("First Complete Proc","<=",DATE.AddDays(2).ToShortDateString(),new string[0],"12"),
				("Last Complete Proc","=",DATE.AddDays(4).ToShortDateString(),new string[0],"4"),
				("Last Visit Date",">",DATE.AddDays(22).ToShortDateString(),new string[0],"34"),
				("First Visit Date","=",DATE.AddDays(1).ToShortDateString(),new string[0],"1"),
				("Referred From Provider","LIKE","Referrer",new string[0],"124"),
				("Referred From Patient","LIKE","Referrer",new string[0],"3"),
				("PatStatus","=","",new[] { "Inactive" },"2"),
				("Gender","<>","",new[] { "Male","Unknown" },"14"),
				("Position","=","",new[] { "Married","Child" },"12"),
				("PriProv","=","",new[] { "own" },"13"),
				("FeeSched","LIKE","",new[] { "fees" },"2"),
				("RecallStatus","=","",new[] { "called" },"1"),
			}) {
				string[] arrayTexts=arrayChoices.Select(x => x=="own" ? GetProviderText() : x=="fees" ? FeeScheds.GetDescription(_feeSchedNum) : x=="called" ? Defs.GetName(DefCat.RecallUnschedStatus,_recallStatus) : x).ToArray();
				string shown;
				try {
					shown=CompareQuery(isByApi => {
						using FormRpPatients formRpPatients=new FormRpPatients();
						SelectFields(formRpPatients,"listPatientSelect",x => x=="LName" || x=="FName");
						AddCondition(formRpPatients,"LName","=",_lName,new string[0]);
						AddCondition(formRpPatients,field,comparison,value,arrayTexts);
						WindowRig.Call(formRpPatients,"butOK_Click");
					});
				}
				catch(AssertFailedException ex) {
					listWrong.Add(field+" "+comparison+" "+value+": "+ex.Message);
					continue;
				}
				string personsShown=string.Concat(Enumerable.Range(1,4).Where(x => shown.Contains("Person"+x)));
				if(personsShown!=persons) {
					listWrong.Add(field+" "+comparison+" "+value+": "+personsShown+" and not "+persons);
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listWrong));
		}

		private string GetProviderText() {
			Provider provider=Providers.GetFirstOrDefault(x => x.ProvNum==_provNumOwn)!;
			return provider.LName+", "+provider.MI+" "+provider.FName;
		}

		[TestMethod]
		public void PatientsRaw_ARemovedValue_IsNotAsked_AndAComparisonThatIsNotThere_IsSaid() {
			string shown=CompareQuery(isByApi => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				SelectFields(formRpPatients,"listPatientSelect",x => x=="FName");
				AddCondition(formRpPatients,"LName","=",_lName,new string[0]);
				AddCondition(formRpPatients,"Gender","=","",new[] { "Male","Female","Unknown" });
				OpenPmsDental.UI.ListBox listPrerequisites=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpPatients,"listPrerequisites");
				Assert.AreEqual(4,listPrerequisites.Items.Count);
				listPrerequisites.SetSelected(2);
				WindowRig.Call(formRpPatients,"butDeleteFilter_Click");
				WindowRig.Call(formRpPatients,"butOK_Click");
			});
			Assert.IsFalse(shown.Contains("Person1"),"Female was removed: "+shown);
			StringAssert.Contains(shown,"Person2");
			RouteByApi();
			List<string> listTexts=WindowRig.Run(() => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				AddCondition(formRpPatients,"Gender",">","",new[] { "Male" });
				AddCondition(formRpPatients,"Age","LIKE","5",new string[0]);
				Assert.AreEqual(0,WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpPatients,"listPrerequisites").Items.Count);
			});
			Assert.AreEqual(2,listTexts.Count(x => x.Contains("another comparison")),string.Join(" | ",listTexts));
		}

		[TestMethod]
		public void PatientsRaw_TheTypeOfTheReferral_AndPatNumAlone() {
			string shown=CompareQuery(isByApi => {
				using FormRpPatients formRpPatients=new FormRpPatients();
				SelectFields(formRpPatients,"listPatientSelect",x => x=="PatNum");
				SelectFields(formRpPatients,"listReferredToSelect",x => x=="LName");
				OpenPmsDental.UI.ListBox listBoxRefType=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpPatients,"listBoxRefType");
				for(int i=0;i<listBoxRefType.Items.Count;i++) {
					if(listBoxRefType.Items.GetObjectAt(i) is ReferralType referralType && referralType==ReferralType.RefTo) {
						listBoxRefType.SetSelected(i);
					}
				}
				WindowRig.Call(formRpPatients,"listBoxRefType_SelectionChangeCommitted");
				WindowRig.Call(formRpPatients,"butOK_Click");
			});
			StringAssert.Contains(shown,"Person2");
			Assert.IsFalse(shown.Contains("Person1"),shown);
		}
		#endregion Patients - Raw

		[TestMethod]
		public void ReferralsRaw_EveryField_AndConditions_AreTheSame() {
			string specialty=Defs.GetName(DefCat.ProviderSpecialties,_specialty);
			foreach((string field,string comparison,string value,string[] arrayChoices,int count) in new (string,string,string,string[],int)[] {
				("LName","LIKE","Referrer",new string[0],4),
				("Note","=","Of 2",new string[0],1),
				("IsHidden","=","",new[] { "True" },2),
				("NotPerson","<>","",new[] { "True" },3),
				("Specialty","=","",new[] { specialty },1),
				("ReferralNum",">","0",new string[0],4),
			}) {
				string shown=CompareQuery(isByApi => {
					using FormRpReferrals formRpReferrals=new FormRpReferrals();
					WindowRig.Call(formRpReferrals,"butAll_Click");
					AddCondition(formRpReferrals,field,comparison,value,arrayChoices);
					WindowRig.Call(formRpReferrals,"butOK_Click");
				});
				Assert.AreEqual(count*2+4,shown.Split("\r\n").Length-1+2,field+" "+shown);//the headings, and each row readable and raw
			}
		}

		[TestMethod]
		public void PatientNotes_WithATextAndItsWildcards_AreTheSame() {
			foreach(string text in new[] { "Beside","la_e","%park" }) {
				string shown=CompareQuery(isByApi => {
					using FormSearchPatNotes formSearchPatNotes=new FormSearchPatNotes();
					WindowRig.Get<Control>(formSearchPatNotes,"textPharse").Text=text;
					WindowRig.Call(formSearchPatNotes,"butOK_Click");
				});
				Assert.AreEqual(text!="%park",shown.Contains("Person4"),shown);
			}
		}

		[TestMethod]
		public void RawPopulationAndScreening_AreTheSame() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,"Broken "+Unique("")).DefNum;
			Adjustments.Insert(new Adjustment { PatNum=_listPatients[0].PatNum,AdjType=adjType,AdjAmt=25,AdjDate=DATE.AddDays(6),ProcDate=DATE.AddDays(6),ProvNum=_provNumOther });
			DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(_listPatients[1].PatNum)+",-1,'"+PatientRace.DECLINE_SPECIFY_RACE_CODE+"')");
			string shown=CompareQuery(isByApi => {
				using FormRpPHRawPop formRpPHRawPop=new FormRpPHRawPop();
				WindowRig.Call(formRpPHRawPop,"FormRpPHRawPop_Load");
				SetDay(formRpPHRawPop,"date1",DATE);
				SetDay(formRpPHRawPop,"date2",DATE.AddDays(30));
				OpenPmsDental.UI.ListBox listAdjType=WindowRig.Get<OpenPmsDental.UI.ListBox>(formRpPHRawPop,"listAdjType");
				listAdjType.SetSelected(WindowRig.Get<List<Def>>(formRpPHRawPop,"_listAdjTypeDefs").FindIndex(x => x.DefNum==adjType));
				WindowRig.Call(formRpPHRawPop,"butOK_Click");
			});
			StringAssert.Contains(shown,"DECLINED TO SPECIFY");
			ScreenGroup screenGroup=new ScreenGroup { Description=_lName,SGDate=DATE,ProvName="Sample",County="",GradeSchool="" };
			ScreenGroups.Insert(screenGroup);
			Screens.Insert(new OpenPmsDentalBusiness.Screen { ScreenGroupNum=screenGroup.ScreenGroupNum,Comments=_lName,Age=7,HasCaries=YN.Yes,NeedsSealants=YN.No,GradeLevel=PatientGrade.Second });
			shown=CompareQuery(isByApi => {
				using FormRpPHRawScreen formRpPHRawScreen=new FormRpPHRawScreen();
				WindowRig.Call(formRpPHRawScreen,"FormRpPHRawScreen_Load");
				SetDay(formRpPHRawScreen,"date1",DATE);
				SetDay(formRpPHRawScreen,"date2",DATE.AddDays(1));
				WindowRig.Call(formRpPHRawScreen,"butOK_Click");
			});
			StringAssert.Contains(shown,_lName);
		}

		[TestMethod]
		public void DentalSealantMeasure_ThePageAndTheFile_AreTheSame() {
			foreach(string toothNum in new[] { "3","14" }) {
				Patient patient=PatientT.CreatePatient("Sealant",birthDate:new DateTime(1997,6,1));
				ProcedureT.CreateProcedure(patient,"D0120",ProcStat.C,"",50,DATE,provNum:_provNumOwn);
				ProcedureT.CreateProcedure(patient,"D0602",ProcStat.C,"",0,DATE,provNum:_provNumOwn);
				if(toothNum=="3") {
					ProcedureT.CreateProcedure(patient,"D1351",ProcStat.C,toothNum,40,DATE,provNum:_provNumOwn);
				}
			}
			(ReportRunRequest reportRunRequest,string file)=Compare("DentalSealantMeasure",() => {
				using FormRpDentalSealantMeasure formRpDentalSealantMeasure=new FormRpDentalSealantMeasure();
				WindowRig.Get<Control>(formRpDentalSealantMeasure,"textYear").Text="2004";
				WindowRig.Call(formRpDentalSealantMeasure,"butOK_Click");
			});
			Assert.AreEqual("{\"Year\":2004}",GetOptions(reportRunRequest));
			StringAssert.Contains(file,"\t1\t2\t50.00");
		}

		[TestMethod]
		public void UdsPlus_ThePageAndTheFile_AreTheSame() {
			string linesWas=PrefC.GetString(PrefName.UdsPlusDentalLineCodes);
			try {
				UdsPlusLineMap udsPlusLineMap=new UdsPlusLineMap();
				udsPlusLineMap.ListLines.Add(new UdsPlusLine { Line="28",Description="Oral exams",Codes="D0120" });
				udsPlusLineMap.ListLines.Add(new UdsPlusLine { Line="29",Description="Prophylaxis",Codes="D1110" });
				Prefs.UpdateString(PrefName.UdsPlusDentalLineCodes,udsPlusLineMap.ToJson());
				DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(_listPatients[1].PatNum)+",-1,'"+PatientRace.DECLINE_SPECIFY_RACE_CODE+"'),("
					+POut.Long(_listPatients[1].PatNum)+",-1,'2135-2')");
				foreach(Userod userod in new[] { _userodWas!,_userodLimited }) {
					Security.CurUser=userod;
					(ReportRunRequest reportRunRequest,string file)=Compare("UdsPlus",() => {
						using FormRpUdsPlus formRpUdsPlus=new FormRpUdsPlus();
						WindowRig.Call(formRpUdsPlus,"FormRpUdsPlus_Load");
						ChooseDays(formRpUdsPlus);
						WindowRig.Call(formRpUdsPlus,"butReport_Click");
					});
					StringAssert.Contains(file,"Oral exams");
					Assert.IsNull(reportRunRequest.ProvNums);
					Assert.IsNull(reportRunRequest.ClinicNums);
				}
				Security.CurUser=_userodWas;
				RouteByApi();
				ReportRunRequest reportRunRequestFile=new ReportRunRequest { DateFrom=DateOnly.FromDateTime(DATE),DateTo=DateOnly.FromDateTime(DATE.AddDays(40)),Options=JsonSerializer.SerializeToElement(new { IncludeVisits=true }) };
				UdsPlusResult udsPlusResult=RpUdsPlus.FromAnswer(new ReportAnswer(ReportStandIn.ToRun(StandIn("UdsPlus",reportRunRequestFile))));
				string csv=RpUdsPlus.ToCsv(RpUdsPlus.Run(udsPlusLineMap,DATE,DATE.AddDays(40),new List<long>(),new List<long>()).ListVisitRows);
				Assert.AreEqual(csv,RpUdsPlus.ToCsv(udsPlusResult.ListVisitRows));
				StringAssert.Contains(csv,RpUdsPlus.DECLINED);
			}
			finally {
				Prefs.UpdateString(PrefName.UdsPlusDentalLineCodes,linesWas);
			}
		}

		private static void ChooseDays(Form form) {
			object dateRangePicker=WindowRig.Get<object>(form,"dateRangePicker");
			dateRangePicker.GetType().GetMethod("SetDateTimeFrom")!.Invoke(dateRangePicker,new object[] { DATE });
			dateRangePicker.GetType().GetMethod("SetDateTimeTo")!.Invoke(dateRangePicker,new object[] { DATE.AddDays(40) });
			Check(form,"checkAllProv");
			WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
		}

		[DataTestMethod]
		[DataRow("'Unit 5'","Unit 5")]
		[DataRow("NULL","")]//as in old rows: the first line of the address is in the files all the same
		public void TheTwoFilesOfAProgram_AreTheSame(string address2,string address2InFile) {
			_address2OfProgram=address2InFile;
			Def defNoah=DefT.CreateDefinition(DefCat.PaymentTypes,"NOAH");
			string folder=Path.Combine(Path.GetTempPath(),Unique("ReportsByApi"));
			Directory.CreateDirectory(folder);
			try {
				_clinicNumOfProgram=ClinicT.CreateClinic("Synthetic_12345").ClinicNum;
				DataCore.NonQ("DELETE FROM providerclinic WHERE ProvNum="+POut.Long(_provNumOwn));
				DataCore.NonQ("UPDATE provider SET StateLicense='LIC7' WHERE ProvNum="+POut.Long(_provNumOwn));
				Providers.RefreshCache();
				_patientOfProgram=PatientT.CreatePatient("ReportFile",birthDate:new DateTime(1980,2,3),address:"12 O'Hara St",city:"Testville",zip:"85001",state:"AZ");
				DataCore.NonQ("UPDATE patient SET Address2="+address2+",Position=1,StudentStatus='f' WHERE PatNum="+POut.Long(_patientOfProgram.PatNum));
				foreach((string name,string value) in new[] { ("SPID#","123456789"),("Eligibility Status","A"),("Household Gross Income","$12,345.60"),("Household % of Poverty","90%") }) {
					PatFields.Insert(new PatField { PatNum=_patientOfProgram.PatNum,FieldName=name,FieldValue=value });
				}
				if(DataCore.GetScalar("SELECT COUNT(*) FROM cdcrec WHERE CdcrecCode='2076-8'")=="0") {
					DataCore.NonQ("INSERT INTO cdcrec (CdcrecCode,HeirarchicalCode,Description) VALUES('2076-8','R4','Native Hawaiian or Other Pacific Islander')");
				}
				DataCore.NonQ("INSERT INTO patientrace (PatNum,Race,CdcrecCode) VALUES("+POut.Long(_patientOfProgram.PatNum)+",-1,'2076-8')");
				InsSub insSub=InsSubT.CreateInsSub(_patientOfProgram.PatNum,InsPlanT.CreateInsPlan(CarrierT.CreateCarrier("NOAH").CarrierNum).PlanNum);
				DataCore.NonQ("UPDATE inssub SET DateEffective='2003-07-15' WHERE InsSubNum="+POut.Long(insSub.InsSubNum));
				PatPlanT.CreatePatPlan(1,_patientOfProgram.PatNum,insSub.InsSubNum);
				Appointment appointment=AppointmentT.CreateAppointment(_patientOfProgram.PatNum,DATE.AddHours(9),0,_provNumOwn,clinicNum:_clinicNumOfProgram,aptStatus:ApptStatus.Complete);
				ProcedureT.CreateProcedure(_patientOfProgram,"D0120",ProcStat.C,"",50,DATE,provNum:_provNumOwn,aptNum:appointment.AptNum,clinicNum:_clinicNumOfProgram);
				ProcedureT.CreateProcedure(_patientOfProgram,"D1110",ProcStat.C,"",80,DATE,provNum:_provNumOwn,aptNum:appointment.AptNum,clinicNum:_clinicNumOfProgram);
				foreach((DateTime date,double amount) in new[] { (DATE.AddDays(-30),30.0),(DATE.AddDays(-2),20.4) }) {
					long payNum=PaymentT.MakePaymentNoSplits(_patientOfProgram.PatNum,amount,date,payType:defNoah.DefNum).PayNum;
					PaySplits.Insert(new PaySplit { PayNum=payNum,PatNum=_patientOfProgram.PatNum,SplitAmt=amount,DatePay=date,ProvNum=_provNumOwn });
				}
				foreach((Func<Form> funcNew,string name) in new (Func<Form>,string)[] { (() => new FormRpArizonaPrimaryCareEligibility(),"Eligibility"),(() => new FormRpArizonaPrimaryCareEncounter(),"Encounter") }) {
					string Run() {
						string file=Path.Combine(folder,name+".txt");
						File.Delete(file);
						string log="";
						List<string> listTexts=WindowRig.Run(() => {
							using Form form=funcNew();
							WindowRig.Get<DateTimePicker>(form,"dateTimeFrom").Value=DATE.AddDays(-1);
							WindowRig.Get<DateTimePicker>(form,"dateTimeTo").Value=DATE;
							WindowRig.Get<Control>(form,"text"+name+"Folder").Text=folder;
							WindowRig.Get<Control>(form,"text"+name+"File").Text=name+".txt";
							WindowRig.Call(form,"butRun_Click");
							log=WindowRig.Get<Control>(form,"textLog").Text;
						});
						return (File.Exists(file) ? File.ReadAllText(file) : "")+"\r\n"+log+"\r\n"+string.Join(" | ",listTexts.Where(x => !x.Contains("Running")));
					}
					ApiRouting.FuncIsReadRoutedOverride=null;
					string written=Run();
					Assert.IsTrue(written.Contains("Testville"),written);
					Assert.IsTrue(written.Contains("Hara St "+address2InFile),written);
					RouteByApi();
					Assert.AreEqual(written,Run());
					Assert.AreEqual(1,_listAsked.Count,"Not one question for each patient.");
					ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
					ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
						JsonObject jsonObject=ReportStandIn.MakeRun(report,new ReportStandInTable[0]);
						jsonObject["Notes"]=new JsonArray("SetupMissing");
						return ReportStandIn.ToRun(jsonObject);
					};
					StringAssert.Contains(Run(),"You must define exactly one payment type with the name 'NOAH'");
				}
			}
			finally {
				Directory.Delete(folder,recursive:true);
				DataCore.NonQ("DELETE FROM definition WHERE DefNum="+POut.Long(defNoah.DefNum));
				Defs.RefreshCache();
			}
		}
	}
}
