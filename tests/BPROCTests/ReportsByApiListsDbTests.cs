// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): the lists of the Reports menu show, print and export the same through the OpenPMS API as from the database: Active Patients, Appointments, Birthdays,
// Broken Appointments, Insurance Plans, New Patients, Prescriptions, Discount Plans, Procedure Codes, Referral Analysis, Treatment Finder, Referred Procedure Tracking, Supply Usage, Laser Labels and the patients
// who share an e-mail address. Through the windows, with made-up rows; the API's answers are made by StandIn from the program's own queries for what the question asks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiCall=OpenPmsDentalBusiness.Api.ApiCall;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using PatientsForLabels=OpenPmsDentalBusiness.Api.PatientsForLabels;
using PatientsForLabelsItemsItem=OpenPmsDentalBusiness.Api.PatientsForLabelsItemsItem;
using PatientsForLabelsQuery=OpenPmsDentalBusiness.Api.PatientsForLabelsQuery;
using ProcedureReferred=OpenPmsDentalBusiness.Api.ProcedureReferred;
using ProceduresReferred=OpenPmsDentalBusiness.Api.ProceduresReferred;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;
using SupplyUsageReport=OpenPmsDentalBusiness.Api.SupplyUsageReport;
using SupplyUsageReportRow=OpenPmsDentalBusiness.Api.SupplyUsageReportRow;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiListsDbTests:ReportsByApiDbTestsBase {
		private readonly string _lName=Unique("Fictional");
		private readonly List<Patient> _listPatients=new List<Patient>();
		private string _carrierName="";
		private string _discountPlanName="";
		private Def _defBroken=new Def();
		private long _feeSchedNum;
		private Referral _referral=new Referral();
		private readonly List<ApiCall> _listCalls=new List<ApiCall>();

		///<summary>A patient of each clinic and one of none, with what only the lists show.</summary>
		[TestInitialize]
		public void MakeListRows() {
			_carrierName=Unique("Placeholder Dental ");
			Carrier carrier=CarrierT.CreateCarrier(_carrierName);
			DataCore.NonQ("UPDATE carrier SET Phone='555-0110',Address='1 Sample St',City='Example City',State='CA',Zip='90000' WHERE CarrierNum="+POut.Long(carrier.CarrierNum));
			Carriers.RefreshCache();
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			DataCore.NonQ("UPDATE insplan SET GroupName='Example Group' WHERE PlanNum="+POut.Long(insPlan.PlanNum));
			_discountPlanName=Unique("Savings ");
			DiscountPlan discountPlan=DiscountPlanT.CreateDiscountPlan(_discountPlanName);
			_defBroken=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Missed "),"+");
			_referral=ReferralT.CreateReferralWithoutRefAttach(0,lName:Unique("Specialist "),fName:"Sam");
			Referrals.RefreshCache();
			_feeSchedNum=FeeSchedT.CreateFeeSched(FeeScheduleType.Normal,Unique("Fees "));
			FeeScheds.RefreshCache();
			int count=0;
			foreach(long clinicNum in new[] { _clinicMain.ClinicNum,_clinicHidden.ClinicNum,_clinicOther.ClinicNum,0 }) {
				DateTime date=DATE.AddDays(count);
				count++;
				Patient patient=PatientT.CreatePatient(lName:_lName,fName:"Person"+count,middleI:"M",clinicNum:clinicNum,priProvNum:count%2==0 ? _provNumOther : _provNumOwn);
				DataCore.NonQ("UPDATE patient SET Preferred='"+(count==1 ? "Kit" : "")+"',Birthdate="+POut.Date(count==4 ? DateTime.MinValue : new DateTime(1970+count,3,1+count))+",Address='"+count
					+" Example Ave',Address2='"+(count==2 ? "Unit 5" : "")+"',City='Example City',State='CA',Zip='90000',HmPhone='555-010"+count+"',WkPhone='555-011"+count+"',WirelessPhone='555-012"+count
					+"',Email='person"+count+_lName+"@example.com',PreferRecallMethod="+(count==1 ? 0 : count)+" WHERE PatNum="+POut.Long(patient.PatNum));
				if(count==2) {//as in old rows
					DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(patient.PatNum));
				}
				_listPatients.Add(Patients.GetPat(patient.PatNum));
				InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
				PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
				BenefitT.CreateAnnualMax(insPlan.PlanNum,count==1 ? 1500 : 0);
				DiscountPlanSubT.CreateDiscountPlanSub(patient.PatNum,discountPlan.DiscountPlanNum);
				RxPats.Insert(new RxPat { PatNum=patient.PatNum,RxDate=date,Drug="Drug "+(5-count),Sig="One a day",Disp="10",Refills="0",Notes="",ProvNum=count==3 ? 0 : _provNumOwn });
				long provNum=count%2==0 ? _provNumOther : _provNumOwn;
				Procedure procedure=ProcedureT.CreateProcedure(patient,"D0150",ProcStat.C,"",75.5*count,date,provNum:provNum);
				Procedure procedurePlanned=ProcedureT.CreateProcedure(patient,"D2750",ProcStat.TP,"",900+count,date,provNum:provNum);
				DataCore.NonQ("UPDATE procedurelog SET DateTP="+POut.Date(date)+" WHERE ProcNum="+POut.Long(procedurePlanned.ProcNum));
				RefAttaches.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=_referral.ReferralNum,RefType=ReferralType.RefFrom,RefDate=date,Note="" });
				RefAttaches.Insert(new RefAttach { PatNum=patient.PatNum,ReferralNum=_referral.ReferralNum,RefType=ReferralType.RefTo,RefDate=date,ProcNum=procedure.ProcNum,Note="Please see",
					RefToStatus=count==1 ? ReferralToStatus.Scheduled : ReferralToStatus.None,DateProcComplete=count==2 ? date.AddDays(5) : DateTime.MinValue });
				foreach(string procCode in new[] { "D9986","D9987" }) {
					Procedure procedureBroken=ProcedureT.CreateProcedure(patient,procCode,ProcStat.C,"",25+count,date,provNum:provNum);
					DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+" WHERE ProcNum="+POut.Long(procedureBroken.ProcNum));
				}
				Adjustments.Insert(new Adjustment { PatNum=patient.PatNum,AdjType=_defBroken.DefNum,AdjAmt=30+count,AdjDate=date,ProcDate=date,ProvNum=count==3 ? 0 : provNum,ClinicNum=clinicNum,AdjNote="Missed the visit" });
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+" WHERE ProcNum IN ("+POut.Long(procedure.ProcNum)+","+POut.Long(procedurePlanned.ProcNum)+")");
				Operatory operatory=OperatoryT.CreateOperatory(Unique("op"),Unique("op"),provNum,0,clinicNum);
				Appointment appointment=AppointmentT.CreateAppointment(patient.PatNum,date.AddHours(8+count),operatory.OperatoryNum,provNum,provHyg:count==2 ? _provNumOwn : 0,clinicNum:clinicNum);
				DataCore.NonQ("UPDATE appointment SET AptStatus="+POut.Int((int)ApptStatus.Broken)+",ProcDescript='Exam, Cleaning',IsHygiene="+(count%2)+",SecDateTEntry="+POut.DateT(date.AddDays(-3).AddHours(7))
					+" WHERE AptNum="+POut.Long(appointment.AptNum));
			}
		}

		#region The stand-in
		private static object? ClinicNumOfName(string description) {
			return Clinics.GetDeepCopy().Find(x => description!="" && x.Description==description)?.ClinicNum;
		}

		private static object? ProvNumOf(string abbr) {
			return Providers.GetFirstOrDefault(x => abbr!="" && x.Abbr==abbr)?.ProvNum;
		}

		private static object? NumOf(DefCat defCat,string name) {
			long defNum=name=="" ? 0 : Defs.GetByExactName(defCat,name);//"" would give the first
			return defNum==0 ? null : (object)defNum;
		}

		private static DateTime? Date(DataRow row,string column) {
			DateTime date=PIn.Date(row[column].ToString());
			return date.Year<1880 ? (DateTime?)null : date;
		}

		private static string Text(DataRow row,string column) {
			return row[column].ToString()!;
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			DateTime dateFrom=reportRunRequest.DateFrom?.ToDateTime(default)??DateTime.MinValue;
			DateTime dateTo=reportRunRequest.DateTo?.ToDateTime(default)??DateTime.MinValue;
			List<long> listClinicNums=reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser);
			List<long> listProvNums=reportRunRequest.ProvNums??new List<long>();
			string text=reportRunRequest.Text??"";
			ReportStandInTable table;
			switch(report) {
				case "ActivePatients":
					List<string> listStatuses=GetOption(reportRunRequest,"PatStatuses",new List<string> { "Patient","NonPatient","Inactive","Archived","Deceased","Prospective" });
					List<long> listBillingTypes=GetOption(reportRunRequest,"BillingTypes",new List<long>());
					table=new ReportStandInTable("Patients","ClinicNum","ClinicNum:Clinic","Patient:Text","PriProv:Provider","Address:Text","Address2:Text","City:Text","State:Text","Zip:Text","Carrier:Text");
					foreach(DataRow row in RpActivePatients.GetActivePatientTable(dateFrom,dateTo,listProvNums,listClinicNums,listBillingTypes,listStatuses.ConvertAll(x => (long)Enum.Parse<PatientStatus>(x)),
						reportRunRequest.ProvNums==null,false,listBillingTypes.Count==0).Rows)
					{
						table.Add(ClinicNumOfName(Text(row,"clinic")),Text(row,"name"),ProvNumOf(Text(row,"priProv")),Text(row,"Address"),Text(row,"Address2"),Text(row,"City"),Text(row,"State"),Text(row,"Zip"),
							Text(row,"carrier"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "Appointments":
					bool isByEntry=GetOption(reportRunRequest,"DateBy","")=="SecDateTEntry";
					List<ApptStatus> listLeftOut=new List<ApptStatus> { ApptStatus.Planned,ApptStatus.UnschedList };
					if(!GetOption(reportRunRequest,"IncludeNotes",false)) {
						listLeftOut.AddRange(new[] { ApptStatus.PtNote,ApptStatus.PtNoteCompleted });
					}
					table=new ReportStandInTable(isByEntry ? "AppointmentsByEntry" : "Appointments","ClinicNum",new[] { "ClinicNum:Clinic" }.Concat(isByEntry ? new[] { "SecDateTEntry:DateTime" } : new string[0])
						.Concat(new[] { "AptDateTime:DateTime","PatNum:Patient","Patient:Text","Age:Age","Minutes:Count","ProcDescript:Text","HmPhone:Text","WkPhone:Text","WirelessPhone:Text" }).ToArray());
					foreach(DataRow row in RpAppointments.GetAppointmentTable(dateFrom,dateTo,listProvNums,listClinicNums,true,GetOption(reportRunRequest,"OnlineRecall",false),GetOption(reportRunRequest,"OnlineNewPatient",false),
						GetOption(reportRunRequest,"OnlineAsap",false),GetOption(reportRunRequest,"OnlineExistingPatient",false),
						isByEntry ? RpAppointments.SortAndFilterBy.SecDateTEntry : RpAppointments.SortAndFilterBy.AptDateTime,listLeftOut,new List<long>(),"").Rows)
					{
						DateTime? birthdate=Date(row,"Birthdate");
						table.Add(new object?[] { ClinicNumOfName(Text(row,"ClinicDesc")) }.Concat(isByEntry ? new object?[] { PIn.DateT(Text(row,"SecDateTEntry")) } : new object?[0])
							.Concat(new object?[] { PIn.DateT(Text(row,"AptDateTime")),PIn.Long(Text(row,"PatNum")),Text(row,"PatName"),birthdate==null ? null : (object)Patients.DateToAge(birthdate.Value),
								PIn.Long(Text(row,"AptLength")),Text(row,"ProcDescript"),Text(row,"HmPhone"),Text(row,"WkPhone"),Text(row,"WirelessPhone") }).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "Birthdays":
					table=new ReportStandInTable("Patients","","LName:Text","FName:Text","Preferred:Text","Address:Text","Address2:Text","City:Text","State:Text","Zip:Text","PatientBirthdate:Date","Age:Age");
					foreach(DataRow row in RpBirthday.GetBirthdayTable(dateFrom,dateTo,listClinicNums).Rows) {
						table.Add(Text(row,"LName"),Text(row,"FName"),Text(row,"Preferred"),Text(row,"Address"),Text(row,"Address2"),Text(row,"City"),Text(row,"State"),Text(row,"Zip"),Date(row,"Birthdate"),
							PIn.Long(Text(row,"Age")));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "BrokenAppointments":
					string countedBy=GetOption(reportRunRequest,"CountedBy","");
					BrokenApptProcedure brokenApptProcedure=Enum.Parse<BrokenApptProcedure>(GetOption(reportRunRequest,"Codes","None"));
					table=countedBy=="Procedures" ? new ReportStandInTable("Procedures","ClinicNum","ClinicNum:Clinic","Date:Date","ProvNum:Provider","ProcCode:Text","Patient:Text","Fee:Money:Sum")
						: countedBy=="Adjustments" ? new ReportStandInTable("Adjustments","ClinicNum","ClinicNum:Clinic","Date:Date","ProvNum:Provider","Patient:Text","Amount:Money:Sum","Note:Text")
						: new ReportStandInTable("Appointments","ClinicNum","ClinicNum:Clinic","AptDateTime:DateTime","Patient:Text","ProvNum:Provider","ProvHyg:Provider","IsHygiene:YesNo");
					foreach(DataRow row in RpBrokenAppointments.GetBrokenApptTable(dateFrom,dateTo,listProvNums,listClinicNums,GetOption(reportRunRequest,"AdjTypes",new List<long>()),brokenApptProcedure,false,
						countedBy=="Procedures",countedBy=="AptStatus",countedBy=="Adjustments",true).Rows)
					{
						object? clinicNum=ClinicNumOfName(Text(row,"ClinicDesc"));
						if(countedBy=="Procedures") {
							table.Add(clinicNum,Date(row,"ProcDate"),ProvNumOf(Text(row,"Provider")),row.Table.Columns.Contains("ProcCode") ? Text(row,"ProcCode") : "D9986",Text(row,"Patient"),Money(row,"ProcFee"));
						}
						else if(countedBy=="Adjustments") {
							table.Add(clinicNum,Date(row,"AdjDate"),ProvNumOf(Text(row,"Provider")),Text(row,"Patient"),Money(row,"AdjAmt"),Text(row,"AdjNote"));
						}
						else {
							table.Add(clinicNum,DateTime.ParseExact(Text(row,"AptDateTime"),"MM/dd/yyyy HH:mm:ss",CultureInfo.InvariantCulture),Text(row,"Patient"),ProvNumOf(Text(row,"Doctor")),
								ProvNumOf(Text(row,"Hygienist")),PIn.Bool(Text(row,"IsHygieneApt")));
						}
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "InsurancePlans":
					table=new ReportStandInTable("Subscribers","","Carrier:Text","Patient:Text","CarrierPhone:Text","GroupName:Text");
					foreach(DataRow row in RpInsCo.GetInsCoTable(text,listClinicNums).Rows) {
						table.Add(row[0].ToString(),row[1].ToString(),row[2].ToString(),row[3].ToString());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "NewPatients":
					table=new ReportStandInTable("Patients","","Date:Date","LName:Text","FName:Text","Referral:Text","Production:Money:Sum","Preferred:Text","Address:Text","Address2:Text","City:Text","State:Text","Zip:Text");
					foreach(DataRow row in RpNewPatients.GetNewPatients(dateFrom,dateTo,listProvNums,true,GetOption(reportRunRequest,"OnlyWithProduction",false),reportRunRequest.ProvNums==null,listClinicNums).Rows) {
						table.Add(Date(row,"dateFirstProc"),Text(row,"LName"),Text(row,"FName"),Text(row,"refname")=="" ? null : Text(row,"refname"),Money(row,"$HowMuch"),Text(row,"Preferred"),Text(row,"Address"),
							Text(row,"Address2"),Text(row,"City"),Text(row,"State"),Text(row,"Zip"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "Prescriptions":
					bool isByPatient=GetOption(reportRunRequest,"By","")=="Patient";
					table=new ReportStandInTable(isByPatient ? "ByPatient" : "ByDrug","","Patient:Text","Date:Date","Drug:Text","Sig:Text","Disp:Text","ProvNum:Provider");
					foreach(DataRow row in RpPrescriptions.GetPrescriptionTable(isByPatient,text,listClinicNums).Rows) {
						table.Add(row[0].ToString(),PIn.Date(row[1].ToString()),row[2].ToString(),row[3].ToString(),row[4].ToString(),ProvNumOf(row[5].ToString()!));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "DiscountPlan":
					table=new ReportStandInTable("Subscriptions","","Description:Text","FeeSchedNum:FeeSchedule","AdjType:Definition","DateEffective:Date","DateTerm:Date","Patient:Text");
					foreach(DataRow row in RpDiscountPlan.GetTable(text,listClinicNums).Rows) {
						table.Add(Text(row,"Description"),FeeScheds.GetFirstOrDefault(x => x.Description==Text(row,"FeeSched"))?.FeeSchedNum??0,NumOf(DefCat.AdjTypes,Text(row,"AdjType")),Date(row,"DateEffective"),
							Date(row,"DateTerm"),Text(row,"PatientName"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "ProcedureCodes":
					bool isByCategory=GetOption(reportRunRequest,"ByCategory",false);
					table=new ReportStandInTable(isByCategory ? "CodesByCategory" : "Codes",isByCategory ? "CategoryDefNum" : "","CategoryDefNum:Definition","ProcCode:Text","Descript:Text","AbbrDesc:Text","Fee:Money");
					foreach(DataRow row in RpProcCodes.GetData(GetOption(reportRunRequest,"FeeSchedNum",0L),GetOption(reportRunRequest,"FeeClinicNum",0L),GetOption(reportRunRequest,"FeeProvNum",0L),isByCategory,
						GetOption(reportRunRequest,"IncludeWithoutFee",false)).Rows)
					{
						table.Add(isByCategory ? NumOf(DefCat.ProcCodeCats,Text(row,"Category")) : null,Text(row,"Code"),Text(row,"Desc"),Text(row,"Abbr"),Text(row,"Fee")=="" ? null : (object)Money(row,"Fee"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "ReferralAnalysis":
					table=new ReportStandInTable("Referrals","","LName:Text","FName:Text","PatientCount:Count","Production:Money:Sum","Title:Text","Address:Text","Address2:Text","City:Text","State:Text","Zip:Text",
						"Specialty:Definition");
					foreach(DataRow row in RpReferralAnalysis.GetReferralTable(dateFrom,dateTo,listProvNums,true,GetOption(reportRunRequest,"OnlyNewPatients",false),listClinicNums).Rows) {
						table.Add(Text(row,"LName"),Text(row,"FName"),PIn.Long(Text(row,"HowMany")),Money(row,"$HowMuch"),Text(row,"Title"),Text(row,"Address"),Text(row,"Address2"),Text(row,"City"),Text(row,"ST"),
							Text(row,"Zip"),NumOf(DefCat.ProviderSpecialties,Text(row,"Specialty")));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "TreatmentFinder":
					table=new ReportStandInTable("Patients","","PatNum:Patient","LName:Text","FName:Text","PreferRecallMethod:Text","HmPhone:Text","WkPhone:Text","WirelessPhone:Text","Email:Text","Address:Text",
						"Address2:Text","City:Text","State:Text","Zip:Text","AnnualMax:Money","AnnualMaxFamily:Money","AmountUsed:Money","AmountUsedFamily:Money","AmountPending:Money","AmountPendingFamily:Money",
						"AmountRemaining:Money","AmountRemainingFamily:Money","TreatmentPlanned:Money","Carrier:Text","ClinicNum:Clinic");
					foreach(DataRow row in RpTreatmentFinder.GetTreatmentFinderList(GetOption(reportRunRequest,"IncludeAllCoverages",false),GetOption(reportRunRequest,"IncludeWithAppointment",false),
						(int)GetOption(reportRunRequest,"BenefitMonth",0L),dateFrom,dateTo,(double)GetOption(reportRunRequest,"RemainingOver",0m),listProvNums,GetOption(reportRunRequest,"BillingTypes",new List<long>()),
						GetOption(reportRunRequest,"ProcCodeFrom",""),GetOption(reportRunRequest,"ProcCodeTo",""),listClinicNums,GetOption(reportRunRequest,"AllProceduresGeneral",false),
						GetOption(reportRunRequest,"ByTreatingProvider",false)).Rows)
					{
						Patient patient=Patients.GetPat(PIn.Long(Text(row,"PatNum")));
						object? OfMax(string column,string columnMax) {
							return Text(row,columnMax)=="" ? null : (object)Math.Max(0,Money(row,column));
						}
						table.Add(patient.PatNum,patient.LName,patient.FName,patient.PreferRecallMethod.ToString(),patient.HmPhone,patient.WkPhone,patient.WirelessPhone,patient.Email,patient.Address,patient.Address2,
							patient.City,patient.State,patient.Zip,OfMax("annualMaxInd","annualMaxInd"),OfMax("annualMaxFam","annualMaxFam"),Money(row,"amountUsedInd"),Money(row,"amountUsedFam"),
							Money(row,"amountPendingInd"),Money(row,"amountPendingFam"),OfMax("amountRemainingInd","annualMaxInd"),OfMax("amountRemainingFam","annualMaxFam"),Money(row,"treatmentPlan"),
							Text(row,"carrierName"),Clinics.GetFirstOrDefault(x => x.Abbr==Text(row,"clinicAbbr"))?.ClinicNum);
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "PatientsSharingEmail":
					table=new ReportStandInTable("Patients","SharedEmail","SharedEmail:Text","PatNum:Patient","LName:Text","FName:Text","PatStatus:Text","PatientBirthdate:Date:Masked","Email:Text");
					foreach(PatientEmailShared patientEmailShared in PatientEmailRule.GetShared(listClinicNums)) {
						table.Add(patientEmailShared.GroupEmail,patientEmailShared.PatNum,patientEmailShared.LName,patientEmailShared.FName,patientEmailShared.PatStatus.ToString(),
							patientEmailShared.Birthdate.Year<1880 ? null : (object)patientEmailShared.Birthdate,patientEmailShared.Email);
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				default:
					throw new AssertFailedException(report);
			}
		}

		///<summary>The operations that are no report, in pages of two rows.</summary>
		protected override object StandInCall(ApiCall apiCall) {
			_listCalls.Add(apiCall);
			Dictionary<string,string> dictQuery=(apiCall.Query??new KeyValuePair<string,string>[0]).ToDictionary(x => x.Key,x => x.Value);
			DateTime DateOf(string name) {
				return DateTime.ParseExact(dictQuery[name],"yyyy-MM-dd",CultureInfo.InvariantCulture);
			}
			List<T> PageOf<T>(IEnumerable<T> items,int offset) {
				return items.Skip(offset).Take(2).ToList();
			}
			List<long> listClinicNums=Clinics.GetClinicNumsOfAll(Security.CurUser);
			switch(apiCall.Operation.OperationId) {
				case "listProceduresReferred":
					List<RefAttach> listRefAttaches=RefAttaches.RefreshForReferralProcTrack(DateOf("DateFrom"),DateOf("DateTo"),dictQuery["WithCompleted"]=="true",listClinicNums);
					DataTable table=Procedures.GetReferred(DateOf("DateFrom"),DateOf("DateTo"),dictQuery["WithCompleted"]=="true",listClinicNums);
					return new ProceduresReferred { Count=listRefAttaches.Count,Items=PageOf(listRefAttaches.Select((x,i) => {
						Patient patient=Patients.GetPat(x.PatNum);
						return new ProcedureReferred { RefAttachNum=x.RefAttachNum,ReferralNum=x.ReferralNum,PatNum=x.PatNum,ItemOrder=x.ItemOrder,RefDate=DateOnly.FromDateTime(x.RefDate),RefType=x.RefType.ToString(),
							RefToStatus=x.RefToStatus.ToString(),Note=x.Note,IsTransitionOfCare=x.IsTransitionOfCare,ProcNum=x.ProcNum,
							DateProcComplete=x.DateProcComplete.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(x.DateProcComplete),ProvNum=x.ProvNum,DateTStamp=new DateTimeOffset(x.DateTStamp),
							LName=patient.LName,FName=patient.FName,MiddleI=patient.MiddleI,Preferred=patient.Preferred,CodeNum=PIn.Long(Text(table.Rows[i],"CodeNum")),
							ReferralLName=Text(table.Rows[i],"LName"),ReferralFName=Text(table.Rows[i],"FName"),ReferralMName=Text(table.Rows[i],"MName") };
					}),int.Parse(dictQuery["Offset"])) };
				case "getSupplyUsageReport":
					bool isByProcCode=dictQuery["GroupBy"]=="ProcCode";
					List<DataRow> listRows=(isByProcCode ? SupplyLedgers.GetUsageByProcCode(DateOf("DateFrom"),DateOf("DateTo")) : SupplyLedgers.GetUsageByItem(DateOf("DateFrom"),DateOf("DateTo"))).Select().ToList();
					return new SupplyUsageReport { Count=listRows.Count,Items=PageOf(listRows.Select(x => new SupplyUsageReportRow { SupplyNum=PIn.Long(Text(x,"SupplyNum")),Descript=Text(x,"Descript"),
						QtyUsed=Money(x,"QtyUsed"),Cost=Money(x,"Cost"),CatalogNumber=isByProcCode ? "" : Text(x,"CatalogNumber"),ProcCode=isByProcCode ? Text(x,"ProcCode") : null,
						CodeDescript=isByProcCode ? Text(x,"CodeDescript") : null,CountProcs=isByProcCode ? PIn.Int(Text(x,"CountProcs")) : (int?)null }),int.Parse(dictQuery["Offset"])) };
				case "listPatientsForLabels":
					PatientsForLabelsQuery patientsForLabelsQuery=(PatientsForLabelsQuery)apiCall.Body!;
					List<Patient> listPatients=_listPatients.FindAll(x => listClinicNums.Count==0 || listClinicNums.Contains(x.ClinicNum));
					if(patientsForLabelsQuery.PriProvNums!=null) {
						listPatients=listPatients.FindAll(x => patientsForLabelsQuery.PriProvNums.Contains(x.PriProv));
					}
					if(patientsForLabelsQuery.BirthdayFrom!=null) {
						listPatients=listPatients.FindAll(x => x.Birthdate.Year>1880 && string.CompareOrdinal(x.Birthdate.ToString("MM-dd"),patientsForLabelsQuery.BirthdayFrom)>=0
							&& string.CompareOrdinal(x.Birthdate.ToString("MM-dd"),patientsForLabelsQuery.BirthdayTo)<=0);
					}
					int offset=patientsForLabelsQuery.Offset??0;
					return new PatientsForLabels { HasMore=listPatients.Count>offset+2,Items=PageOf(listPatients,offset).ConvertAll(x => new PatientsForLabelsItemsItem { PatNum=x.PatNum,LName=x.LName,FName=x.FName,
						MiddleI=x.MiddleI,Address=x.Address,Address2=x.Address2,City=x.City,State=x.State,Zip=x.Zip }) };
				default:
					throw new AssertFailedException(apiCall.Operation.OperationId);
			}
		}
		#endregion The stand-in

		[TestMethod]
		public void ActivePatients_IsTheSame() {
			AssertLimited(CompareForEach("ActivePatients",() => new FormRpActivePatients(),"FormRpActivePatients_Load",form => {
				SetDay(form,"dateStart",DATE);
				SetDay(form,"dateEnd",DATE.AddDays(9));
				Check(form,"checkAllProv");
				Check(form,"checkAllBilling");
				Check(form,"checkAllClin");
			}));
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("ActivePatients",() => new FormRpActivePatients(),"FormRpActivePatients_Load",form => {
				SetDay(form,"dateStart",DATE);
				SetDay(form,"dateEnd",DATE.AddDays(9));
				Check(form,"checkAllProv",false);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv").SetAll(true);
				Check(form,"checkAllBilling",false);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBillingTypes").SetAll(true);
				Check(form,"checkAllClin",false);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listClin").ClearSelected();
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listClin").SetSelected(0);
				Check(form,"checkAllPatStatus",false);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listPatientStatuses").SetSelected(0);
			});
			CollectionAssert.AreEqual(new long[] { 0 },listAnswers[0].reportRunRequest.ClinicNums,"Unassigned");
			StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),"\"PatStatuses\":[\"Patient\"]");
			Assert.IsNotNull(listAnswers[0].reportRunRequest.ProvNums);
		}

		[TestMethod]
		public void Appointments_ByTheDayOfTheVisitAndOfTheEntry_IsTheSame() {
			foreach(bool isByEntry in new[] { false,true }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("Appointments",() => new FormRpAppointments(),"FormRpApptWithPhones_Load",form => {
					SetText(form,"textDateFrom",DATE.AddDays(-9).ToShortDateString());
					SetText(form,"textDateTo",DATE.AddDays(9).ToShortDateString());
					Check(form,"checkAllProvs");
					Check(form,"checkAllClinics");
					SetRadio(form,isByEntry ? "radioDateAptCreated" : "radioAptDate");
				});
				AssertLimited(listAnswers);
				StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),isByEntry ? "SecDateTEntry" : "\"DateBy\":\"AptDateTime\"");
			}
		}

		[TestMethod]
		public void Birthdays_IsTheSame() {
			AssertLimited(CompareForEach("Birthdays",() => new FormRpBirthday(),"FormRpBirthday_Load",form => {
				SetText(form,"validDateFrom",new DateTime(2026,3,1).ToShortDateString());
				SetText(form,"validDateTo",new DateTime(2026,3,31).ToShortDateString());
			},"butReport_Click"));
		}

		[TestMethod]
		public void BrokenAppointments_CountedInEachWay_IsTheSame() {
			int brokenApptProcedureWas=PrefC.GetInt(PrefName.BrokenApptProcedure);
			try {
				Prefs.UpdateInt(PrefName.BrokenApptProcedure,(int)BrokenApptProcedure.Both);
				foreach(string radio in new[] { "radioProcs","radioAdj","radioAptStatus" }) {
					foreach(int option in radio=="radioProcs" ? new[] { 0,2 } : new[] { 0 }) {
						AssertLimited(CompareForEach("BrokenAppointments",() => new FormRpBrokenAppointments(),"FormRpBrokenAppointments_Load",form => {
							SetDay(form,"dateStart",DATE);
							SetDay(form,"dateEnd",DATE.AddDays(9));
							Check(form,"checkAllProvs");
							Check(form,"checkAllClinics");
							SetRadio(form,radio);
							OpenPmsDental.UI.ListBox listOptions=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listOptions");
							if(radio=="radioProcs") {
								listOptions.SetSelected(option);
							}
							else if(radio=="radioAdj") {
								listOptions.SetAll(true);
							}
						}));
					}
				}
			}
			finally {
				Prefs.UpdateInt(PrefName.BrokenApptProcedure,brokenApptProcedureWas);
			}
		}

		[TestMethod]
		public void InsurancePlans_NewPatients_Prescriptions_DiscountPlans_AreTheSame() {
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("InsurancePlans",() => new FormRpInsCo(),"",form => SetText(form,"textBoxCarrier",_carrierName));
			AssertLimited(listAnswers);
			Assert.AreEqual(_carrierName,listAnswers[0].reportRunRequest.Text);
			foreach(bool isWithAddress in new[] { false,true }) {
				AssertLimited(CompareForEach("NewPatients",() => new FormRpNewPatients(),"FormNewPatients_Load",form => {
					SetText(form,"textDateFrom",DATE.ToShortDateString());
					SetText(form,"textDateTo",DATE.AddDays(9).ToShortDateString());
					Check(form,"checkAddress",isWithAddress);
					Check(form,"checkProd",isWithAddress);
				}));
			}
			foreach(bool isByPatient in new[] { true,false }) {
				AssertLimited(CompareForEach("Prescriptions",() => new FormRpPrescriptions(),"",form => {
					SetRadio(form,isByPatient ? "radioPatient" : "radioDrug");
					SetText(form,"textBoxInput",isByPatient ? _lName : "Drug ");
				}));
			}
			AssertLimited(CompareForEach("DiscountPlan",() => new FormRpDiscountPlan(),"",form => SetText(form,"textDescription",_discountPlanName)));
		}

		[TestMethod]
		public void ProcedureCodes_ByCodeAndByCategory_WithAndWithoutAFee_AreTheSame() {
			FeeT.CreateFee(_feeSchedNum,ProcedureCodes.GetCodeNum("D0150"),1234.5);
			FeeT.CreateFee(_feeSchedNum,ProcedureCodes.GetCodeNum("D2750"),0);
			foreach((bool isByCategory,bool isWithBlank) in new[] { (false,false),(true,false),(true,true) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("ProcedureCodes",() => new FormRpProcCodes(),"FormRpProcCodes_Load",form => {
					OpenPmsDental.UI.ListBox listBoxFeeSched=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxFeeSched");
					for(int i=0;i<listBoxFeeSched.Items.Count;i++) {
						if(((FeeSched)listBoxFeeSched.Items.GetObjectAt(i)).FeeSchedNum==_feeSchedNum) {
							listBoxFeeSched.SelectedIndex=i;
						}
					}
					SetRadio(form,isByCategory ? "radioCategories" : "radioCode");
					Check(form,"checkShowBlankFees",isWithBlank);
				});
				StringAssert.Contains(listAnswers[0].file,"1,234.50");
				StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),"\"FeeSchedNum\":"+_feeSchedNum);
			}
		}

		[TestMethod]
		public void ReferralAnalysis_WithAndWithoutTheAddress_IsTheSame() {
			foreach((bool isWithAddress,bool isNewOnly) in new[] { (false,false),(true,true) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("ReferralAnalysis",() => new FormRpReferralAnalysis(),"FormReferralAnalysis_Load",form => {
					SetText(form,"textDateFrom",DATE.ToShortDateString());
					SetText(form,"textDateTo",DATE.AddDays(9).ToShortDateString());
					Check(form,"checkAddress",isWithAddress);
					Check(form,"checkLandscape",isWithAddress);
					Check(form,"checkNewPat",isNewOnly);
				});
				StringAssert.Contains(listAnswers[0].file,_referral.LName);
				Assert.IsNull(listAnswers[0].reportRunRequest.ProvNums,"All");
			}
		}

		[TestMethod]
		public void TreatmentFinder_ShowsAndExportsTheSame_WithOneQuestion() {
			foreach(bool isWithAllCoverages in new[] { false,true }) {
				List<string> listShown=CompareGrids(() => new FormRpTreatmentFinder(),"FormRpTreatmentFinder_Load",form => {
					OpenPmsDental.UI.ODDatePicker Picker(string name) {
						return WindowRig.Get<OpenPmsDental.UI.ODDatePicker>(form,name);
					}
					Picker("datePickerStart").SetDateTime(DATE);
					Picker("datePickerEnd").SetDateTime(DATE.AddDays(9));
					Check(form,"checkIncludeNoIns",isWithAllCoverages);
					Check(form,"checkIncludePatsWithApts");
					WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
					_listAsked.Clear();
					WindowRig.Call(form,"butRefresh_Click");
				},form => string.Join("\t",WindowRig.Get<List<string>>(form,"_listHeaders"))+"\r\n"+string.Join("\r\n",WindowRig.Get<GridOD>(form,"gridMain").ListGridRows
					.Select(x => string.Join("\t",((DataRow)x.Tag).ItemArray))));
				StringAssert.Contains(listShown[0],"Person3");
				Assert.IsFalse(listShown[2].Contains("Person3"));
				Assert.AreEqual("TreatmentFinder",_listAsked.Single().report,"One question for the list.");
			}
		}

		[TestMethod]
		public void ReferredProcedures_ShowTheSame_AndARowKeepsItsReferral() {
			foreach(bool isWithCompleted in new[] { false,true }) {
				List<string> listShown=CompareGrids(() => new FormReferralProcTrack(),"FormReferralProcTrack_Load",form => {
					SetText(form,"textDateFrom",DATE.ToShortDateString());
					SetText(form,"textDateTo",DATE.AddDays(9).ToShortDateString());
					Check(form,"checkComplete",isWithCompleted);
					_listCalls.Clear();
					WindowRig.Call(form,"butRefresh_Click");
				},form => JsonSerializer.Serialize(WindowRig.Get<List<RefAttach>>(form,"_listRefAttaches"),new JsonSerializerOptions { IncludeFields=true }));
				StringAssert.Contains(listShown[0],"Person1");
				Assert.AreEqual(isWithCompleted,listShown[0].Contains("Person2"));
				Assert.IsFalse(listShown[2].Contains("Person3"));
			}
			Assert.AreEqual(2,_listCalls.Count,"One question for each page, and none for a row.");
		}

		///<summary>Told with the first question only, and only an API that has the feature. The program writes its line otherwise, and without a database none, and no error.</summary>
		[TestMethod]
		public void ReferredProcedures_TheOpening_IsToldOnce_OrWrittenHere_OrLeftOut() {
			string text=Unique("Referred ");
			long CountLines() => PIn.Long(DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE LogText='"+POut.String(text)+"'"));
			RouteByApi();
			try {
				foreach((bool isServed,bool hasDatabase,int countLines) in new[] { (true,true,0),(false,true,1),(false,false,1) }) {
					ReportOpenings.FuncIsServedOverride=() => isServed;
					ReportOpenings.FuncHasDatabaseOverride=() => hasDatabase;
					_listCalls.Clear();
					WindowRig.Run(() => {
						using FormReferralProcTrack form=new FormReferralProcTrack();
						WindowRig.Call(form,"FormReferralProcTrack_Load");
						SetText(form,"textDateFrom",DATE.ToShortDateString());
						SetText(form,"textDateTo",DATE.AddDays(9).ToShortDateString());
						WindowRig.Call(form,"butRefresh_Click");
						Assert.AreEqual(isServed,form.IsOpeningTold);
						if(!form.IsOpeningTold) {//as FormReportsMore
							ReportRunL.LogOpened(DisplayReports.ReportNames.ReferredProcTracking,text);
						}
					});
					Assert.IsTrue(_listCalls.Count>1);
					Assert.AreEqual(isServed ? 1 : 0,_listCalls.Count(x => x.Query!.Any(y => y.Key=="Opened")));
					Assert.AreEqual(isServed,_listCalls[0].Query!.Any(x => x.Key=="Opened" && x.Value=="true"));
					Assert.AreEqual((long)countLines,CountLines());
				}
			}
			finally {
				ReportOpenings.FuncIsServedOverride=null;
				ReportOpenings.FuncHasDatabaseOverride=null;
			}
		}

		[TestMethod]
		public void SupplyUsage_ByItemAndByCode_ShowsTheSame() {
			long category=DefT.CreateDefinition(DefCat.SupplyCats,Unique("Supplies ")).DefNum;
			foreach((string descript,double quantity) in new[] { ("Gloves",-3d),("Masks",-2.5),("Tips",-7d) }) {
				Supply supply=new Supply { Descript=Unique(descript),CatalogNumber="CAT-1",Category=category };
				Supplies.Insert(supply);
				Procedure procedure=ProcedureT.CreateProcedure(_listPatients[0],"D0150",ProcStat.C,"",10,DATE);
				SupplyLedgers.InsertMany(new List<SupplyLedger> { new SupplyLedger { SupplyNum=supply.SupplyNum,ProcNum=procedure.ProcNum,Quantity=quantity,UnitCost=1.25,LedgerType=SupplyLedgerType.Use,
					DateTimeEntry=DATE.AddHours(9) } });
				DataCore.NonQ("UPDATE supplyledger SET DateTimeEntry="+POut.DateT(DATE.AddHours(9))+" WHERE SupplyNum="+POut.Long(supply.SupplyNum));//Now, when it was inserted
			}
			foreach(string radio in new[] { "radioByItem","radioByCode" }) {
				List<string> listShown=CompareGrids(() => new FormSupplyUsageReport(),"FormSupplyUsageReport_Load",form => {
					SetText(form,"textDateFrom",DATE.ToShortDateString());
					SetText(form,"textDateTo",DATE.AddDays(1).ToShortDateString());
					SetRadio(form,radio);
					WindowRig.Call(form,"butRefresh_Click");
				},form => WindowRig.Get<Control>(form,"labelTotal").Text);
				StringAssert.Contains(listShown[0],"Masks");
				StringAssert.Contains(listShown[0],"$15.63");
			}
		}

		[TestMethod]
		public void LaserLabels_OfPatients_Birthdays_AndCarriers_AreTheSame() {
			foreach((string kind,int tab) in new[] { ("patients",0),("provider",0),("birthdays",3),("carriers",1) }) {
				foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
					Security.CurUser=userod;
					string GetLabels() {
						string labels="";
						WindowRig.Run(() => {
							using FormRpLaserLabels form=new FormRpLaserLabels();
							WindowRig.Call(form,"FormLaserLabels_Load");
							SetText(form,"textStartName",_lName);
							SetText(form,"textEndName",_lName+"z");
							Check(form,"checkActiveOnly");
							Check(form,"checkBirthdayActive");
							Check(form,"checkGroupByFamily",false);
							if(kind=="provider") {
								Check(form,"checkAllProviders",false);
								OpenPmsDental.UI.ListBox listProviders=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProviders");
								listProviders.ClearSelected();
								listProviders.SetSelected(WindowRig.Get<List<Provider>>(form,"_listProviders").FindIndex(x => x.ProvNum==_provNumOwn));
							}
							SetText(form,"textBirthdayFrom","03/01");
							SetText(form,"textBirthdayTo","03/03");
							SetText(form,"textInsCoStart",_carrierName);
							SetText(form,"textInsCoEnd",_carrierName+"z");
							SetRadio(form,"radioButRange");
							object tabLabelSetup=WindowRig.Get<object>(form,"tabLabelSetup");
							tabLabelSetup.GetType().GetProperty("SelectedIndex")!.SetValue(tabLabelSetup,tab);
							WindowRig.Call(form,"butOK_Click");
							labels=string.Join("\r\n",WindowRig.Get<DataTable>(form,"AddrTable").Rows.Cast<DataRow>().Select(x => string.Join("|",new[] { "CarrierName","LName","FName","MiddleI","Address","Address2","City","State","Zip" }
								.Where(y => x.Table.Columns.Contains(y)).Select(y => x[y].ToString()))).Where(x => x.Contains(_lName) || x.Contains(_carrierName)));
						});
						return labels;
					}
					ApiRouting.FuncIsReadRoutedOverride=null;
					string labelsDb=GetLabels();
					RouteByApi();
					Assert.AreEqual(labelsDb,GetLabels(),kind);
					StringAssert.Contains(labelsDb,kind=="carriers" ? "1 Sample St" : "Person1",kind);
					Assert.AreEqual(userod==_userodLimited || kind=="birthdays" || kind=="carriers",!labelsDb.Contains("Person3"),kind);
					ApiRouting.FuncIsReadRoutedOverride=null;
				}
			}
		}

		[TestMethod]
		public void PatientsSharingAnEmail_AreTheSame() {
			Security.CurUser=_userodOwn;
			RouteByApi();
			_listAsked.Clear();
			List<string> listTexts=WindowRig.Run(() => Assert.IsNull(FormPatientEmailShared.ReadShared()));
			StringAssert.Contains(string.Join(" | ",listTexts),"You do not have permission to run this report.");
			Assert.AreEqual(0,_listAsked.Count);
			foreach(Userod userod in new[] { _userodOwn,_userodLimited }) {//any one report
				GroupPermissions.Insert(new GroupPermission { UserGroupNum=userod.GetGroups().First().UserGroupNum,PermType=EnumPermType.Reports,FKey=DisplayReports.GetByInternalName("ODPayments").DisplayReportNum });
			}
			GroupPermissions.RefreshCache();
			const string KEY="portal_active_email_uniq";//it refuses what this window is for: addresses from before the rule
			DataCore.NonQ("ALTER TABLE patient DROP KEY "+KEY);
			try {
				for(int i=0;i<_listPatients.Count;i++) {
					DataCore.NonQ("UPDATE patient SET Email='shared"+(i%2)+_lName+"@example.com' WHERE PatNum="+POut.Long(_listPatients[i].PatNum));
				}
				CompareShared();
			}
			finally {
				DataCore.NonQ("UPDATE patient SET Email='' WHERE LName='"+POut.String(_lName)+"'");
				DataCore.NonQ("ALTER TABLE patient ADD UNIQUE KEY "+KEY+" (_portal_active_email)");
			}
		}

		private void CompareShared() {
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				string GetShared() {
					string shared="";
					WindowRig.Run(() => {
						shared=string.Join("\r\n",FormPatientEmailShared.ReadShared()!.Select(x => string.Join("|",x.GroupEmail,x.PatNum,x.LName,x.FName,x.PatStatus,x.Birthdate.ToShortDateString(),x.Email)));
					});
					return shared;
				}
				ApiRouting.FuncIsReadRoutedOverride=null;
				string sharedDb=GetShared();
				RouteByApi();
				Assert.AreEqual(sharedDb,GetShared());
				StringAssert.Contains(sharedDb,"Person1");
				Assert.AreEqual(userod!=_userodLimited,sharedDb.Contains("Person3"));
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
	}
}
