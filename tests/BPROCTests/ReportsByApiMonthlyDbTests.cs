// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): the monthly reports show, print and export the same through the OpenPMS API as from the database: Capitation, Finance Charges, PPO Write-offs,
// Insurance Overpaid, Payment Plans, Receivables Breakdown, Unearned Income, Claims Not Sent, Procedures Not Billed, Payment Plans Overcharged, Insurance Pending Supplementals, Insurance Aging, Custom Aging,
// Insurance Payment Plans Past Due, Presented Treatment Production, Treatment Presentation Statistics, and in accounting General Ledger, Balance Sheet and Profit and Loss.
// Through the windows, with made-up rows; the API's answers are made by StandIn from the program's own queries for what the question asks, or from the table that the window itself made from the database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsTestsShared;
using UnitTestsCore;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiMonthlyDbTests:ReportsByApiDbTestsBase {
		private readonly string _lName=Unique("Fictional");
		private readonly string _carrierName=Unique("Placeholder Dental ");
		private readonly List<Patient> _listPatients=new List<Patient>();
		private Carrier _carrier=new Carrier();

		///<summary>A patient of each clinic and one of none: Person1 to Person4, the third of the clinic West.</summary>
		[TestInitialize]
		public void MakePatients() {
			_carrier=CarrierT.CreateCarrier(_carrierName);
			DataCore.NonQ("UPDATE carrier SET Phone='555-0110' WHERE CarrierNum="+POut.Long(_carrier.CarrierNum));
			Carriers.RefreshCache();
			int count=0;
			foreach(long clinicNum in new[] { _clinicMain.ClinicNum,_clinicHidden.ClinicNum,_clinicOther.ClinicNum,0 }) {
				count++;
				_listPatients.Add(PatientT.CreatePatient(lName:_lName,fName:"Person"+count,middleI:"M",preferredName:count==1 ? "Kit" : "",birthDate:new DateTime(1970+count,3,1),clinicNum:clinicNum,
					priProvNum:count%2==0 ? _provNumOther : _provNumOwn,ssn:count==1 ? "000-12-3456" : "0001234"+count));
				if(count==2) {//as in old rows
					DataCore.NonQ("UPDATE patient SET MiddleI=NULL WHERE PatNum="+POut.Long(_listPatients[1].PatNum));
				}
			}
		}

		#region Rows
		private InsPlan MakePlan(string planType) {
			return InsPlanT.CreateInsPlan(_carrier.CarrierNum,groupName:"Example Group",planType:planType);
		}

		private long ProvNumOf(Patient patient) {
			return patient.PriProv;
		}

		///<summary>A procedure of a patient, in the patient's clinic and with their provider.</summary>
		private Procedure MakeProcedure(Patient patient,string procCode,ProcStat procStat,double fee,DateTime date) {
			Procedure procedure=ProcedureT.CreateProcedure(patient,procCode,procStat,"",fee,date,provNum:ProvNumOf(patient));
			DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(patient.ClinicNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			return Procedures.GetOneProc(procedure.ProcNum,false);
		}

		///<summary>set: more columns, "InsPayAmt=5,WriteOff=3".</summary>
		private ClaimProc MakeClaimProc(Procedure procedure,InsPlan insPlan,ClaimProcStatus claimProcStatus,string set,long insSubNum=0,long claimNum=0) {
			ClaimProc claimProc=ClaimProcT.CreateClaimProc(procedure.PatNum,procedure.ProcNum,insPlan.PlanNum,insSubNum,procedure.ProcDate,cps:claimProcStatus,claimNum:claimNum);
			DataCore.NonQ("UPDATE claimproc SET DateCP="+POut.Date(procedure.ProcDate.AddDays(1))+",ProvNum="+POut.Long(procedure.ProvNum)+",ClinicNum="+POut.Long(procedure.ClinicNum)+",FeeBilled="
				+POut.Double(procedure.ProcFee)+(set=="" ? "" : ",")+set+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
			return claimProc;
		}

		private long MakeClaim(Procedure procedure,InsPlan insPlan,string claimType,string claimStatus) {
			long claimNum=Claims.Insert(new Claim { PatNum=procedure.PatNum,PlanNum=insPlan.PlanNum,DateService=procedure.ProcDate,DateSent=procedure.ProcDate.AddDays(2),ClaimType=claimType,ClaimStatus=claimStatus,
				ClaimFee=procedure.ProcFee,ClinicNum=procedure.ClinicNum,ProvTreat=procedure.ProvNum,ProvBill=procedure.ProvNum });
			return claimNum;
		}
		#endregion Rows

		#region The stand-in
		private static object? ClinicNumOf(string abbr) {
			return Clinics.GetDeepCopy().Find(x => abbr!="" && x.Abbr==abbr)?.ClinicNum;
		}

		private static object? ProvNumOfAbbr(string abbr) {
			return Providers.GetFirstOrDefault(x => abbr!="" && x.Abbr==abbr)?.ProvNum;
		}

		private static long NumOfType(string name) {
			return Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType).First(x => x.ItemName==name).DefNum;
		}

		private static string Text(DataRow row,string column) {
			return row[column].ToString()!;
		}

		private static object? MoneyOrNull(DataRow row,string column) {
			return Text(row,column)=="" ? null : (object)Money(row,column);
		}

		private static object? DateOrNull(DataRow row,string column) {
			DateTime date=PIn.Date(Text(row,column));
			return date.Year<1880 ? null : (object)date;
		}

		private static List<long> SplitToNums(string text,Func<string,long> funcGet) {
			return text.Split(new[] { ", " },StringSplitOptions.RemoveEmptyEntries).Select(funcGet).ToList();
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			DateTime dateFrom=reportRunRequest.DateFrom?.ToDateTime(default)??DateTime.MinValue;
			DateTime dateTo=reportRunRequest.DateTo?.ToDateTime(default)??DateTime.MinValue;
			List<long> listClinicNums=reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser);
			List<long> listProvNums=reportRunRequest.ProvNums??new List<long>();
			string text=reportRunRequest.Text??"";
			ReportStandInTable table;
			switch(report) {
				case "Capitation":
					table=new ReportStandInTable("Procedures","","Carrier:Text","Subscriber:Text","SubscriberSSN:Text:Masked","Patient:Text","PatientBirthdate:Date","ProcCode:Text","Descript:Text","ToothNum:Text",
						"Surf:Text","Date:Date","Fee:Money:Sum","CoPay:Money:Sum");
					foreach(DataRow row in RpCapitation.GetCapitationTable(dateFrom,dateTo,text,false,listClinicNums).Rows) {
						table.Add(row[0].ToString(),row[1].ToString(),row[2].ToString(),row[3].ToString(),PIn.Date(row[4].ToString()),row[5].ToString(),row[6].ToString(),row[7].ToString(),row[8].ToString(),
							PIn.Date(row[9].ToString()),PIn.Decimal(row[10].ToString()),PIn.Decimal(row[11].ToString()));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "FinanceCharge":
					table=new ReportStandInTable("FinanceCharges","","PatNum:Patient","Patient:Text","Preferred:Text","Amount:Money:Sum");
					foreach(DataRow row in RpFinanceCharge.GetFinanceChargeTable(dateFrom,dateTo,PrefC.GetLong(PrefName.FinanceChargeAdjustmentType),listProvNums,GetOption(reportRunRequest,"BillingTypes",new List<long>()),
						listClinicNums).Rows)
					{
						table.Add(PIn.Long(Text(row,"PatNum")),Text(row,"PatName"),Text(row,"Preferred"),Money(row,"AdjAmt"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "PPOWriteoffs":
					bool isByCarrier=GetOption(reportRunRequest,"ByCarrier",false);
					PPOWriteoffDateCalc ppoWriteoffDateCalc=Enum.Parse<PPOWriteoffDateCalc>(GetOption(reportRunRequest,"WriteOffsBy",""));
					bool isBySnapshot=ppoWriteoffDateCalc==PPOWriteoffDateCalc.ClaimPayDate;
					int first=isByCarrier ? 1 : 4;
					table=new ReportStandInTable(isByCarrier ? "Carriers" : "Claims","",(isByCarrier ? new[] { "Carrier:Text" } : new[] { "Date:Date","Patient:Text","Carrier:Text","ProvNums:Provider:List" })
						.Concat(new[] { "Fee:Money:Sum" }).Concat(isBySnapshot ? new[] { "WriteOffEstimate:Money:Sum","WriteOffAdjustment:Money:Sum" } : new[] { "WriteOff:Money:Sum" }).Concat(new[] { "PPOFee:Money:Sum" })
						.ToArray());
					foreach(DataRow row in RpPPOwriteoff.GetWriteoffTable(dateFrom,dateTo,!isByCarrier,text,ppoWriteoffDateCalc,listClinicNums).Rows) {
						List<object?> listCells=new List<object?>();
						if(!isByCarrier) {
							listCells.AddRange(new object?[] { PIn.Date(row[0].ToString()),row[1].ToString(),row[2].ToString(),SplitToNums(row[3].ToString()!,x => (long)ProvNumOfAbbr(x)!) });
						}
						else {
							listCells.Add(row[0].ToString());
						}
						for(int i=first;i<first+(isBySnapshot ? 4 : 3);i++) {
							listCells.Add(PIn.Decimal(row[i].ToString()));
						}
						table.Add(listCells.ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "InsuranceOverpaid":
					bool isByProcedure=GetOption(reportRunRequest,"ByProcedure",false);
					table=new ReportStandInTable(isByProcedure ? "Procedures" : "Days","","Patient:Text","Date:Date","Fee:Money:Sum","InsPaidAndWriteOff:Money:Sum");
					foreach(DataRow row in RpInsOverpaid.GetInsuranceOverpaid(dateFrom,dateTo,listClinicNums,isByProcedure).Rows) {
						table.Add(row[0].ToString(),PIn.Date(row[1].ToString()),PIn.Decimal(row[2].ToString()),PIn.Decimal(row[3].ToString()));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "PaymentPlans":
					bool isV2=PrefC.GetInt(PrefName.PayPlansVersion)==(int)PayPlanVersions.AgeCreditsAndDebits;
					bool hasFamilyBalance=GetOption(reportRunRequest,"ShowFamilyBalance",false);
					table=new ReportStandInTable("PayPlans","ClinicNum",new[] { "ClinicNum:Clinic","GuarantorName:Text","GuarantorFullName:Text","ProvNums:Provider:List","IsInsurance:YesNo","Principal:Money:Sum","Interest:Money:Sum","Paid:Money:Sum",
						"Balance:Money:Sum","Due:Money:Sum" }.Concat(isV2 ? new[] { "NotDue:Money:Sum" } : new string[0]).Concat(hasFamilyBalance ? new[] { "FamBalance:Money:Sum" } : new string[0]).ToArray());
					foreach(DataRow row in RpPayPlan.GetPayPlanTable(dateFrom,dateTo,listProvNums,listClinicNums,reportRunRequest.ProvNums==null,Enum.Parse<DisplayPayPlanType>(GetOption(reportRunRequest,"Kind","")),
						GetOption(reportRunRequest,"ExcludeClosed",false),hasFamilyBalance,!GetOption(reportRunRequest,"AllDates",false),isV2).Tables["Clinic"]!.Rows)
					{
						List<object?> listCells=new List<object?> { ClinicNumOf(Text(row,"clinicName")),"not shown",Text(row,"guarantor"),
							SplitToNums(Text(row,"provider"),x => Providers.GetFirstOrDefault(y => y.LName==x).ProvNum),Text(row,"ins")=="X",Money(row,"princ"),Money(row,"accumInt"),Money(row,"paid"),
							Money(row,"balance"),Money(row,"due") };
						if(isV2) {
							listCells.Add(Money(row,"notDue"));
						}
						if(hasFamilyBalance) {
							listCells.Add(Money(row,"famBal"));
						}
						table.Add(listCells.ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "ReceivablesBreakdown":
					return ReportStandIn.MakeRun(report,new[] { MakeReceivables(_listTablesDb.Single()) });
				case "UnearnedIncome":
					return StandInUnearned(report,reportRunRequest,dateFrom,dateTo,listClinicNums,listProvNums);
				case "ClaimsNotSent":
					table=new ReportStandInTable("Claims","","ClaimNum:Claim","PatNum:Patient","Patient:Text","ClinicNum:Clinic","Date:Date","ClaimType:Text","ClaimStatus:Text","Carrier:Text","ProcCodes:Text:List",
						"Amount:Money:Sum");
					foreach(DataRow row in RpClaimNotSent.GetClaimsNotSent(dateFrom,dateTo,listClinicNums,false,Enum.Parse<ClaimNotSentStatuses>(GetOption(reportRunRequest,"Claims",""))).Rows) {
						Claim claim=Claims.GetClaim(PIn.Long(Text(row,"ClaimNum")));
						table.Add(claim.ClaimNum,claim.PatNum,Text(row,"Patient Name"),claim.ClinicNum==0 ? null : (object)claim.ClinicNum,PIn.Date(Text(row,"DateService")),claim.ClaimType,claim.ClaimStatus,
							Text(row,"CarrierName"),Text(row,"ProcCodes").Split(new[] { ", " },StringSplitOptions.None),Money(row,"ClaimFee"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "ProcsNotBilled":
					Dictionary<string,EnumShowProcsBeforeIns> dictBefore=new Dictionary<string,EnumShowProcsBeforeIns> { ["Exclude"]=EnumShowProcsBeforeIns.None,["Include"]=EnumShowProcsBeforeIns.All,
						["WithinEffectiveDates"]=EnumShowProcsBeforeIns.Effectve };
					List<string> listCodes=GetOption(reportRunRequest,"ProcCodes","").Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).ToList();
					table=new ReportStandInTable("Procedures","","ProcNum:Procedure","PatNum:Patient","Patient:Text","IsInProcess:YesNo","Date:Date","Descript:Text","ClinicNum:Clinic","Fee:Money:Sum");
					foreach(DataRow row in RpProcNotBilledIns.GetProcsNotBilled(listClinicNums,GetOption(reportRunRequest,"IncludeMedical",false),dateFrom,dateTo,
						dictBefore[GetOption(reportRunRequest,"BeforeInsurance","")],GetOption(reportRunRequest,"IncludeInProcess",false)).Rows)
					{
						if(listCodes.Count>0
							&& listCodes.Contains(ProcedureCodes.GetStringProcCode(PIn.Long(Text(row,"CodeNum"))))!=(GetOption(reportRunRequest,"ProcCodesAre","Only")=="Only"))
						{
							continue;
						}
						table.Add(PIn.Long(Text(row,"ProcNum")),PIn.Long(Text(row,"PatNum")),Text(row,"PatientName"),Text(row,"Stat")!=ProcStat.C.ToString(),PIn.Date(Text(row,"ProcDate")),Text(row,"Descript"),
							Text(row,"ClinicNum")=="0" ? null : (object)PIn.Long(Text(row,"ClinicNum")),Money(row,"procFee"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "DynamicPayPlanOvercharged":
					table=new ReportStandInTable("Items","","PayPlanNum:PayPlan","LinkType:Text","FKey:Number","PatNum:Patient","Patient:Text","GuarantorName:Text","Date:Date","ProvNum:Provider","ClinicNum:Clinic","ProcCode:Text",
						"IsOverridden:YesNo","PatPortion:Money:Sum","PatPaidOutsidePlan:Money:Sum","PatPortionOnPlan:Money:Sum","PlanDebits:Money:Sum","Overcharged:Money:Sum","PatPaidOnPlan:Money:Sum",
						"Overpaid:Money:Sum");
					foreach(DataRow row in RpDPPOvercharged.GetDPPOvercharged(dateFrom,dateTo,listClinicNums,listProvNums,reportRunRequest.PatNums?.Single()??0).Rows) {
						PayPlanLinkType payPlanLinkType=(PayPlanLinkType)PIn.Int(Text(row,"LinkType"));
						table.Add(PIn.Long(Text(row,"PayPlanNum")),payPlanLinkType.ToString(),PIn.Long(Text(row,"FKey")),PIn.Long(Text(row,"PatNum")),Text(row,"patientName"),Text(row,"guarName"),
							PIn.Date(Text(row,"DatePayPlanStart")),Text(row,"ProvNum")=="" ? null : (object)PIn.Long(Text(row,"ProvNum")),Text(row,"ClinicNum")=="0" ? null : (object)PIn.Long(Text(row,"ClinicNum")),
							payPlanLinkType==PayPlanLinkType.Adjustment ? null : Text(row,"description"),Text(row,"overridden")=="X",MoneyOrNull(row,"patPortion"),Money(row,"patPaidOutsidePlan"),
							MoneyOrNull(row,"patPortionOnPlan"),Money(row,"planDebits"),MoneyOrNull(row,"amtOvercharged"),Money(row,"patPaidOnPlan"),MoneyOrNull(row,"amtOverpaid"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "InsPendingSupplementals":
					table=new ReportStandInTable("ClaimProcs","","ClaimNum:Claim","PatNum:Patient","Patient:Text","Date:Date","Carrier:Text","ClinicNum:Clinic","DateSent:Date","Amount:Money:Sum");
					foreach(DataRow row in RpInsPendingSupplementals.GetTable(listClinicNums,Enum.Parse<RpInsPendingSupplementals.PendingSupplementalFilter>(GetOption(reportRunRequest,"Supplementals","")),dateFrom,dateTo)
						.Rows)
					{
						table.Add(PIn.Long(Text(row,"ClaimNum")),PIn.Long(Text(row,"PatNum")),Text(row,"PatName"),PIn.Date(Text(row,"ProcDate")),Text(row,"CarrierName"),
							Text(row,"ClinicNum")=="0" ? null : (object)PIn.Long(Text(row,"ClinicNum")),DateOrNull(row,"DateSent"),Money(row,"Amount"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "InsuranceAging":
					bool isClaims=GetOption(reportRunRequest,"OutstandingClaims",false);
					string[] arrayIns=new[] { "InsPayEst_0_30","InsPayEst_31_60","InsPayEst_61_90","InsPayEst_90","InsPayEst_Total" };
					string[] arrayPat=new[] { "PatBal_0_30","PatBal_31_60","PatBal_61_90","PatBal_90","PatBal_Total","InsWoChange","PatBalEst" };
					table=new ReportStandInTable(isClaims ? "Claims" : "Balances","",new[] { "PatNum:Patient","Patient:Text" }.Concat(isClaims ? new[] { "Carrier:Text","GroupName:Text" } : new string[0])
						.Concat(new[] { "InsPayEst0To30","InsPayEst31To60","InsPayEst61To90","InsPayEstOver90","InsPayEstTotal" }.Concat(isClaims ? new string[0]
							: new[] { "PatBal0To30","PatBal31To60","PatBal61To90","PatBalOver90","PatBalTotal","InsWriteOffEst","PatientPortion" }).Select(x => x+":Money:Sum")).ToArray());
					DateTime dateAsOf=reportRunRequest.AsOf!.Value.ToDateTime(default);
					RpAgingParamObject rpAgingParamObject=new RpAgingParamObject { AsOfDate=dateAsOf,IsHistoric=dateAsOf!=DateTime.Today,IsGroupByFam=GetOption(reportRunRequest,"ByFamily",false),
						ListBillTypes=GetOption(reportRunRequest,"BillingTypes",new List<long>()),ListProvNums=listProvNums,ListClinicNums=reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser),
						AccountAge=Enum.Parse<AgeOfAccount>(GetOption(reportRunRequest,"Age","")),IsDetailedBreakdown=isClaims,GroupByCarrier=isClaims,GroupByGroupName=isClaims,
						CarrierNameFilter=GetOption(reportRunRequest,"Carrier",""),GroupNameFilter=GetOption(reportRunRequest,"GroupName",""),IsWoAged=true,IsIncludeNeg=true,IsForInsAging=true,IsIncludeInsNoBal=true,
						IsInsPayWoCombined=false };
					foreach(DataRow row in RpInsAging.GetInsAgingTable(rpAgingParamObject).Rows) {
						table.Add(new object?[] { 1L,Text(row,"PatName") }.Concat(isClaims ? new object?[] { Text(row,"CarrierName"),Text(row,"GroupName") } : new object?[0])
							.Concat(arrayIns.Concat(isClaims ? new string[0] : arrayPat).Select(x => (object?)Money(row,x))).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "PresentedTreatmentProd":
					bool isDetailed=GetOption(reportRunRequest,"Detailed",false);
					table=isDetailed ? new ReportStandInTable("Procedures","","UserName:Text","DatePresented:Date","Date:Date","Descript:Text","GrossProduction:Money:Sum","WriteOff:Money:Sum","Adjustment:Money:Sum",
							"NetProduction:Money:Sum")
						: new ReportStandInTable("Users","","UserName:Text","ProcCount:Count:Sum","GrossProduction:Money:Sum","WriteOff:Money:Sum","Adjustment:Money:Sum","NetProduction:Money:Sum");
					foreach(DataRow row in RpPresentedTreatmentProduction.GetPresentedTreatmentProductionTable(dateFrom,dateTo,listClinicNums,reportRunRequest.ClinicNums==null,true,
						GetOption(reportRunRequest,"UserIs","")=="Presenter",GetOption(reportRunRequest,"TreatPlan","")=="First",GetOption<List<long>?>(reportRunRequest,"Users",null)==null,
						GetOption(reportRunRequest,"Users",new List<long>()),isDetailed).Rows)
					{
						string userName=Text(row,"Presenter")=="None" ? "" : Text(row,"Presenter");
						object?[] arrayAmounts=new[] { "GrossProd","WriteOffs","Adjustments","NetProduction" }.Select(x => (object?)Money(row,x)).ToArray();
						table.Add((isDetailed ? new object?[] { userName,row["DatePresented"],row["DateCompleted"],Text(row,"Descript") } : new object?[] { userName,PIn.Long(Text(row,"# of Procs")) }).Concat(arrayAmounts)
							.ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "TreatmentPresentationStats":
					string kind=GetOption(reportRunRequest,"Net",false) ? "Net" : "Gross";
					table=new ReportStandInTable("Users","","UserName:Text","PlanCount:Count:Sum","ProcCount:Count:Sum","ProcsScheduled:Count:Sum","ProcsCompleted:Count:Sum","Amount:Money:Sum","AmountScheduled:Money:Sum",
						"AmountCompleted:Money:Sum");
					foreach(DataRow row in RpTreatPlanPresentationStatistics.GetTreatPlanPresentationStatistics(dateFrom,dateTo,GetOption(reportRunRequest,"TreatPlan","")=="First",reportRunRequest.ClinicNums==null,true,
						GetOption(reportRunRequest,"UserIs","")=="Presenter",kind=="Gross",GetOption<List<long>?>(reportRunRequest,"Users",null)==null,GetOption(reportRunRequest,"Users",new List<long>()),listClinicNums)
						.Rows)
					{
						table.Add(Text(row,"Presenter")=="None" ? "" : Text(row,"Presenter"),PIn.Long(Text(row,"# of Plans")),PIn.Long(Text(row,"# of Procs")),PIn.Long(Text(row,"# of ProcsSched")),
							PIn.Long(Text(row,"# of ProcsComp")),Money(row,kind+"TpAmt"),Money(row,kind+"SchedAmt"),Money(row,kind+"CompAmt"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "CustomAging":
					return ReportStandIn.MakeRun(report,new[] { MakeCustomAging(reportRunRequest) });
				case "InsurancePayPlansPastDue":
					table=new ReportStandInTable("PayPlans","",new[] { "Patient:Text","DateLastPayment:Date","ChargesOverdue:Count","Amount:Money","DaysOverdue:Count","Carrier:Text","CarrierPhone:Text",
						"ProvNum:Provider" }.Concat(PrefC.HasClinicsEnabled ? new[] { "ClinicNum:Clinic" } : new string[0]).ToArray());
					Assert.IsNull(reportRunRequest.ProvNums);
					Assert.IsNull(reportRunRequest.ClinicNums);
					foreach(string[] cells in _listRowsShown) {
						DataRow rowCharge=DataCore.GetTable("SELECT ProvNum,ClinicNum FROM payplancharge WHERE PatNum="+POut.Long(_listPatients.Single(x => x.LName+", "+x.FName==cells[0]).PatNum)
							+" ORDER BY ChargeDate,PayPlanChargeNum LIMIT 1").Rows[0];
						string[] arrayCarrier=cells[5].Split(new[] { "\r\nPh: " },StringSplitOptions.None);
						DateTime dateLast=PIn.Date(cells[1]);
						table.Add(new object?[] { cells[0],dateLast.Year<1880 ? null : (object)dateLast,PIn.Long(cells[2]),PIn.Decimal(cells[3]),PIn.Long(cells[4]),arrayCarrier[0],arrayCarrier[1],PIn.Long(rowCharge[0].ToString()) }
							.Concat(PrefC.HasClinicsEnabled ? new object?[] { PIn.Long(rowCharge[1].ToString()) } : new object?[0]).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "BalanceSheet":
				case "ProfitLoss":
				case "GeneralLedger":
					return StandInAccounting(report);
				default:
					throw new AssertFailedException(report);
			}
		}

		///<summary>The days of the window's own table: their columns are the report's, but for the balance as text.</summary>
		private static ReportStandInTable MakeReceivables(DataTable tableDb) {
			bool isV2=PrefC.GetInt(PrefName.PayPlansVersion)==(int)PayPlanVersions.AgeCreditsAndDebits;
			string[] arrayKeys=isV2 ? new[] { "Production","PayPlanProduction","ProductionLessPayPlans","PayPlanCharges","Adjustment","WriteOff","PatientIncome","InsuranceIncome","Change" }
				: new[] { "Production","Adjustment","WriteOff","PatientIncome","InsuranceIncome","Change" };
			Assert.AreEqual(arrayKeys.Length+2,tableDb.Columns.Count);
			ReportStandInTable table=new ReportStandInTable("Days","",new[] { "Date:Date" }.Concat(arrayKeys.Select(x => x+":Money:Sum")).Concat(new[] { "Balance:Money" }).ToArray());
			foreach(DataRow row in tableDb.Rows) {
				table.Add(new object?[] { PIn.Date(row[0].ToString()) }.Concat(Enumerable.Range(1,arrayKeys.Length+1).Select(x => (object?)PIn.Decimal(row[x].ToString()))).ToArray());
			}
			return table;
		}

		private JsonObject StandInUnearned(string report,ReportRunRequest reportRunRequest,DateTime dateFrom,DateTime dateTo,List<long> listClinicNums,List<long> listProvNums) {
			bool hasProvider=GetOption(reportRunRequest,"ShowProvider",false);
			List<long> listTypes=GetOption(reportRunRequest,"UnearnedTypes",new List<long>());
			ReportStandInTable table;
			switch(GetOption(reportRunRequest,"View","")) {
				case "Accounts":
					//with a type that is gone, which has no name
					table=new ReportStandInTable("Accounts","","GuarantorName:Text","UnearnedTypes:Definition:List","ClinicNum:Clinic","Amount:Money:Sum");
					foreach(DataRow row in RpUnearnedIncome.GetUnearnedAccountData(listClinicNums).Rows) {
						table.Add(row[0].ToString(),row[1].ToString()!.Split(new[] { ',' },StringSplitOptions.RemoveEmptyEntries).Select(NumOfType).Append(999999999).ToList(),ClinicNumOf(row[2].ToString()!),PIn.Decimal(row[3].ToString()));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "Net":
					table=new ReportStandInTable("Patients","","Patient:Text","GuarantorName:Text","Amount:Money:Sum","FamBalance:Money");
					foreach(DataRow row in RpUnearnedIncome.GetNetUnearnedData(listClinicNums,listProvNums,listTypes,GetOption(reportRunRequest,"ExcludeNetZeroPatients",false)).Rows) {
						table.Add(Text(row,"PatientName"),Text(row,"GuarantorName"),Money(row,"PatUnearnedAmt"),Money(row,"FamBal"));
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				case "LineItems":
					table=new ReportStandInTable("LineItems","",new[] { "Date:Date","Patient:Text","UnearnedType:Definition","ClinicNum:Clinic" }.Concat(hasProvider ? new[] { "ProvNum:Provider" } : new string[0])
						.Concat(new[] { "Amount:Money:Sum" }).ToArray());
					foreach(DataRow row in RpUnearnedIncome.GetLineItemUnearnedData(listClinicNums,dateFrom,dateTo,hasProvider).Rows) {
						table.Add(new object?[] { PIn.Date(row[0].ToString()),row[1].ToString(),NumOfType(row[2].ToString()!),ClinicNumOf(row[3].ToString()!) }
							.Concat(hasProvider ? new[] { ProvNumOfAbbr(row[4].ToString()!) } : new object?[0]).Concat(new object?[] { Money(row,"SplitAmt") }).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { table });
				default:
					table=new ReportStandInTable("Families","",new[] { "Guarantor:Patient","GuarantorName:Text","GuarantorFullName:Text","FamBalance:Money","Amount:Money","Remaining:Money" }
						.Concat(hasProvider ? new[] { "ProvNum:Provider" } : new string[0]).ToArray());
					ReportStandInTable tableProcedures=new ReportStandInTable("Procedures","","Guarantor:Patient","Patient:Text","PatientFullName:Text","ProcCode:Text","Date:Date","Fee:Money","Remaining:Money");
					long guarantor=0;
					bool isAfterProcedure=true;
					foreach(DataRow row in RpUnearnedIncome.GetUnearnedAllocationData(listClinicNums,listProvNums,listTypes,GetOption(reportRunRequest,"ExcludeNetZeroFamilies",false),hasProvider).Rows) {
						bool isProcedure=Text(row,"FamBal")=="";
						if(isProcedure) {
							tableProcedures.Add(guarantor,"not shown",Text(row,"Patient"),Text(row,"Code"),PIn.Date(Text(row,"Date")),Money(row,"Fee"),Money(row,"RemAmt"));
						}
						else {
							guarantor+=isAfterProcedure ? 1 : 0;//the next family
							table.Add(new object?[] { guarantor,"not shown",Text(row,"Guar"),Money(row,"FamBal"),Money(row,"FamUnearned"),Money(row,"FamRemAmt") }
								.Concat(hasProvider ? new[] { ProvNumOfAbbr(Text(row,"Prov")) } : new object?[0]).ToArray());
						}
						isAfterProcedure=isProcedure;
					}
					return ReportStandIn.MakeRun(report,new[] { table,tableProcedures });
			}
		}

		private static ReportStandInTable MakeCustomAging(ReportRunRequest reportRunRequest) {
			AgingOptions.AgingInclude agingInclude=AgingOptions.AgingInclude.None;
			foreach(string value in GetOption(reportRunRequest,"Include",new List<string>())) {
				agingInclude|=value=="Procedures" ? AgingOptions.AgingInclude.ProcedureFees : value=="Adjustments" ? AgingOptions.AgingInclude.Adjustments : value=="PayPlanCharges" ? AgingOptions.AgingInclude.PayPlanCharges
					: value=="PayPlanProduction" ? AgingOptions.AgingInclude.PayPlanCredits : value=="PatientPayments" ? AgingOptions.AgingInclude.PatPayments : value=="InsurancePayments" ? AgingOptions.AgingInclude.InsPayments
					: value=="InsuranceEstimates" ? AgingOptions.AgingInclude.InsEsts : value=="WriteOffs" ? AgingOptions.AgingInclude.Writeoffs : AgingOptions.AgingInclude.WriteoffEsts;
			}
			string credits=GetOption(reportRunRequest,"Credits","");
			AgingOptions agingOptions=new AgingOptions {
				DateAsOf=reportRunRequest.AsOf!.Value.ToDateTime(default),
				AgingInc=agingInclude,
				WriteoffOptions=Enum.Parse<PPOWriteoffDateCalc>(GetOption(reportRunRequest,"WriteOffsBy","")),
				FamGroup=GetOption(reportRunRequest,"ByFamily",false) ? AgingOptions.FamilyGrouping.Family : AgingOptions.FamilyGrouping.Individual,
				AgeCredits=GetOption(reportRunRequest,"AgeCredits",false),
				AgeAccount=Enum.Parse<AgeOfAccount>(GetOption(reportRunRequest,"Age","")),
				NegativeBalOptions=credits=="Only" ? AgingOptions.NegativeBalAgingOptions.ShowOnly : Enum.Parse<AgingOptions.NegativeBalAgingOptions>(credits),
				ExcludeInactive=GetOption(reportRunRequest,"ExcludeInactive",false),
				ExcludeArchive=GetOption(reportRunRequest,"ExcludeArchived",false),
				ExcludeBadAddress=GetOption(reportRunRequest,"ExcludeBadAddress",false),
				ListProvs=reportRunRequest.ProvNums?.Select(x => Providers.GetProv(x)).ToList(),
				ListClins=Clinics.GetClinicNumsOfAll(Security.CurUser).Count==0 && reportRunRequest.ClinicNums==null ? null
					: (reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser)).Select(x => x==0 ? new Clinic { ClinicNum=0,Abbr="Unassigned" } : Clinics.GetClinic(x)).ToList(),
				ListBillTypes=GetOption<List<long>?>(reportRunRequest,"BillingTypes",null)?.Select(x => Defs.GetDef(DefCat.BillingTypes,x)).ToList(),
			};
			ReportStandInTable table=new ReportStandInTable("Balances","","PatNum:Patient","Patient:Text","PatientFullName:Text","Bal0To30:Money:Sum","Bal31To60:Money:Sum","Bal61To90:Money:Sum","BalOver90:Money:Sum","BalTotal:Money:Sum");
			foreach(AgingPat agingPat in RpCustomAging.GetAgingList(agingOptions)) {
				table.Add(agingPat.Pat.PatNum,agingPat.Pat.LName+", "+agingPat.Pat.FName,agingPat.Pat.GetNameLF(),(decimal)agingPat.BalZeroThirty,(decimal)agingPat.BalThirtySixty,(decimal)agingPat.BalSixtyNinety,(decimal)agingPat.BalOverNinety,
					(decimal)agingPat.BalTotal);
			}
			return table;
		}

		///<summary>From the tables that the window made from the database.</summary>
		private JsonObject StandInAccounting(string report) {
			if(report=="GeneralLedger") {
				ReportStandInTable tableEntries=new ReportStandInTable("Entries","AccountNum","AccountNum:Account","Description:Text","Date:Date","Memo:Text","Splits:Text","CheckNumber:Text","Debit:Money","Credit:Money",
					"Balance:Money");
				foreach(DataRow row in _listTablesDb.SelectMany(x => x.Rows.Cast<DataRow>())) {//a table for each account
					long accountNum=PIn.Long(Text(row,"AccountNum"));
					tableEntries.Add(accountNum,Accounts.GetAccount(accountNum).Description,DateOrNull(row,"DateDisplayed"),Text(row,"Memo"),Text(row,"Splits"),Text(row,"CheckNumber"),MoneyOrNull(row,"DebitAmt"),
						MoneyOrNull(row,"CreditAmt"),Money(row,"Balance"));
				}
				return ReportStandIn.MakeRun(report,new[] { tableEntries });
			}
			string[] arrayKeys=report=="BalanceSheet" ? new[] { "Assets","Liabilities","Equity" } : new[] { "Income","Expenses" };
			List<ReportStandInTable> listTables=arrayKeys.Select(x => x=="Equity" ? new ReportStandInTable(x,"","Description:Text","Amount:Money:Sum","IsNetIncome:YesNo")
				: new ReportStandInTable(x,"","Description:Text","Amount:Money:Sum")).ToList();
			for(int i=0;i<listTables.Count;i++) {
				foreach(DataRow row in _listTablesDb[i].Rows) {
					bool isNetIncome=row[0].ToString()=="NetIncomeThisYear";
					decimal amount=PIn.Decimal(row[1].ToString());
					listTables[i].Add(arrayKeys[i]=="Equity" ? new object?[] { isNetIncome ? null : row[0].ToString(),amount,isNetIncome } : new object?[] { row[0].ToString(),amount });
				}
			}
			JsonObject jsonObject=ReportStandIn.MakeRun(report,listTables);
			ReportStandIn.AddTotal(jsonObject,report=="BalanceSheet" ? "LiabilitiesAndEquity" : "NetIncome",
				report=="BalanceSheet" ? listTables[1].Sum("Amount")+listTables[2].Sum("Amount") : listTables[0].Sum("Amount")-listTables[1].Sum("Amount"));
			return jsonObject;
		}
		#endregion The stand-in

		[TestMethod]
		public void Capitation_WithTheNumberHiddenWhereItIs_IsTheSame() {
			InsPlan insPlan=MakePlan("c");
			foreach(Patient patient in _listPatients) {
				InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
				MakeClaimProc(MakeProcedure(patient,"D0150",ProcStat.C,80.25,DATE.AddDays(1)),insPlan,ClaimProcStatus.CapComplete,"WriteOff=30.1",insSub.InsSubNum);
			}
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("Capitation",() => new FormRpCapitation(),"FormRpCapitation_Load",form => {
				SetText(form,"textDateStart",DATE.ToShortDateString());
				SetText(form,"textDateEnd",DATE.AddDays(9).ToShortDateString());
				SetText(form,"textCarrier",_carrierName);
			});
			AssertLimited(listAnswers);
			StringAssert.Contains(listAnswers[2].file,"xxx-xx-3456");
			Assert.AreEqual(_carrierName,listAnswers[0].reportRunRequest.Text);
		}

		[TestMethod]
		public void FinanceCharges_AreTheSame() {
			long adjTypeWas=PrefC.GetLong(PrefName.FinanceChargeAdjustmentType);
			try {
				long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Late "),"+").DefNum;
				Prefs.UpdateLong(PrefName.FinanceChargeAdjustmentType,adjType);
				foreach(Patient patient in _listPatients) {
					Adjustments.Insert(new Adjustment { PatNum=patient.PatNum,AdjType=adjType,AdjAmt=4.55,AdjDate=DATE,ProcDate=DATE,ProvNum=ProvNumOf(patient),ClinicNum=patient.ClinicNum });
				}
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("FinanceCharge",() => new FormRpFinanceCharge(),"FormRpFinanceCharge_Load",form => {
					SetText(form,"textDateFrom",DATE.ToShortDateString());
					SetText(form,"textDateTo",DATE.ToShortDateString());
					Check(form,"checkAllProv");
					Check(form,"checkAllBilling");
				});
				AssertLimited(listAnswers);
				StringAssert.Contains(listAnswers[0].file,"18.20");
				Assert.IsNull(listAnswers[0].reportRunRequest.ProvNums,"All");
			}
			finally {
				Prefs.UpdateLong(PrefName.FinanceChargeAdjustmentType,adjTypeWas);
			}
		}

		[TestMethod]
		public void PPOWriteoffs_ByClaimAndByCarrier_OnEachDay_AreTheSame() {
			InsPlan insPlan=MakePlan("p");
			foreach(Patient patient in _listPatients) {
				Procedure procedure=MakeProcedure(patient,"D2740",ProcStat.C,1000.4,DATE.AddDays(1));
				ClaimProc claimProc=MakeClaimProc(procedure,insPlan,ClaimProcStatus.Received,"WriteOff=120.35",claimNum:MakeClaim(procedure,insPlan,"P","R"));
				long claimSnapshotNum=ClaimSnapshots.Insert(new ClaimSnapshot { ProcNum=procedure.ProcNum,ClaimType="P",Writeoff=110.2,InsPayEst=500,Fee=1000.4,ClaimProcNum=claimProc.ClaimProcNum });
				DataCore.NonQ("UPDATE claimsnapshot SET DateTEntry="+POut.DateT(DATE.AddDays(1).AddHours(9))+" WHERE ClaimSnapshotNum="+POut.Long(claimSnapshotNum));
			}
			foreach(string radioDay in new[] { "radioWriteoffInsPayDate","radioWriteoffProcDate","radioWriteoffClaimDate" }) {
				foreach(string radioKind in new[] { "radioIndividual","radioGroup" }) {
					List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("PPOWriteoffs",() => new FormRpPPOwriteoffs(),"FormRpPPOwriteoffs_Load",form => {
						SetDay(form,"date1",DATE);
						SetDay(form,"date2",DATE.AddDays(9));
						SetText(form,"textCarrier",_carrierName);
						SetRadio(form,radioDay);
						SetRadio(form,radioKind);
					});
					StringAssert.Contains(listAnswers[0].file,_carrierName);
					if(radioKind=="radioIndividual") {
						AssertLimited(listAnswers);
					}
				}
			}
		}

		[TestMethod]
		public void InsuranceOverpaid_ByProcedureAndByDay_IsTheSame() {
			InsPlan insPlan=MakePlan("");
			foreach(Patient patient in _listPatients) {
				MakeClaimProc(MakeProcedure(patient,"D0150",ProcStat.C,80.25,DATE.AddDays(1)),insPlan,ClaimProcStatus.Received,"InsPayAmt=90.1,WriteOff=5");
			}
			foreach(string radio in new[] { "radioGroupByProc","radioGroupByPat" }) {
				AssertLimited(CompareForEach("InsuranceOverpaid",() => new FormRpInsOverpaid(),"FormRpInsOverpaid_Load",form => {
					SetDay(form,"dateStart",DATE);
					SetDay(form,"dateEnd",DATE.AddDays(9));
					Check(form,"checkAllClin");
					SetRadio(form,radio);
				}));
			}
		}

		private long MakePayPlan(Patient patient,InsPlan? insPlan=null) {
			PayPlan payPlan=new PayPlan { PatNum=patient.PatNum,Guarantor=insPlan==null ? patient.PatNum : 0,PayPlanDate=DATE,DatePayPlanStart=DATE,PlanNum=insPlan?.PlanNum??0,CompletedAmt=300,Note="" };
			long payPlanNum=PayPlans.Insert(payPlan);
			foreach((DateTime date,double principal,PayPlanChargeType payPlanChargeType) in new[] { (DATE,100.25,PayPlanChargeType.Debit),(DATE.AddMonths(1),100.25,PayPlanChargeType.Debit),
				(DATE,300,PayPlanChargeType.Credit) })
			{
				PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patient.PatNum,Guarantor=insPlan==null ? patient.PatNum : 0,ChargeDate=date,Principal=principal,
					Interest=payPlanChargeType==PayPlanChargeType.Debit ? 1.5 : 0,ProvNum=ProvNumOf(patient),ClinicNum=patient.ClinicNum,ChargeType=payPlanChargeType,Note="" });
			}
			return payPlanNum;
		}

		[TestMethod]
		public void PaymentPlans_WithTheClinicsSums_AreTheSame() {
			foreach(Patient patient in _listPatients) {
				long payPlanNum=MakePayPlan(patient);
				Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,50.1,DATE.AddDays(3));
				PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,PayPlanNum=payPlanNum,ProvNum=ProvNumOf(patient),ClinicNum=patient.ClinicNum,SplitAmt=50.1,DatePay=DATE.AddDays(3) });
				DataCore.NonQ("UPDATE patient SET BalTotal=12.5,InsEst=0 WHERE PatNum="+POut.Long(patient.PatNum));
			}
			DataCore.NonQ("UPDATE payplan SET Guarantor=999999999 WHERE PayPlanNum="+POut.Long(MakePayPlan(_listPatients[0])));//gone: no name and no balance
			foreach((bool hasFamilyBalance,string radio) in new[] { (false,"radioBoth"),(true,"radioPatient") }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("PaymentPlans",() => new FormRpPayPlans(),"FormRpPayPlans_Load",form => {
					Check(form,"checkHasDateRange");
					WindowRig.Get<DateTimePicker>(form,"dateStart").Value=DATE;
					WindowRig.Get<DateTimePicker>(form,"dateEnd").Value=DATE.AddDays(9);
					Check(form,"checkAllProv");
					Check(form,"checkAllClin");
					Check(form,"checkShowFamilyBalance",hasFamilyBalance);
					SetRadio(form,radio);
				});
				AssertLimited(listAnswers);
				StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),"\"AllDates\":false");
			}
		}

		[TestMethod]
		public void ReceivablesBreakdown_OfBothVersionsOfPlans_IsTheSame() {
			foreach(PayPlanVersions payPlanVersions in new[] { PayPlanVersions.DoNotAge,PayPlanVersions.AgeCreditsAndDebits }) {
				int versionWas=PrefC.GetInt(PrefName.PayPlansVersion);
				try {
					Prefs.UpdateInt(PrefName.PayPlansVersion,(int)payPlanVersions);
					foreach(string radio in new[] { "radioWriteoffPay","radioWriteoffProc" }) {
						List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("ReceivablesBreakdown",() => new FormRpReceivablesBreakdown(),"FormRpReceivablesBreakdown_Load",form => {
							SetDay(form,"date1",DATE.AddDays(20));
							SetRadio(form,radio);
						});
						Assert.AreEqual(DateOnly.FromDateTime(DATE.AddDays(20)),listAnswers[0].reportRunRequest.AsOf);
						StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),radio=="radioWriteoffPay" ? "InsPayDate" : "ProcDate");
					}
				}
				finally {
					Prefs.UpdateInt(PrefName.PayPlansVersion,versionWas);
				}
			}
		}

		///<summary>Of each kind of money one row dated 0001-01-01 and one 0000-00-00: the balance of every day has them, as the aging has.</summary>
		[DataTestMethod]
		[DataRow(PayPlanVersions.DoNotAge,51)]
		[DataRow(PayPlanVersions.AgeCreditsAndDebits,57)]
		public void ReceivablesBreakdown_MoneyWithoutADate_IsFromBeforeTheFirstDay(PayPlanVersions payPlanVersions,double expected) {
			int versionWas=PrefC.GetInt(PrefName.PayPlansVersion);
			try {
				Prefs.UpdateInt(PrefName.PayPlansVersion,(int)payPlanVersions);
				List<decimal> GetBalances(string radio) {
					OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride=null;
					RunWindow(() => {
						using Form form=new FormRpReceivablesBreakdown();
						WindowRig.Call(form,"FormRpReceivablesBreakdown_Load");
						SetDay(form,"date1",DATE.AddDays(20));
						SetRadio(form,radio);
						WindowRig.Call(form,"butOK_Click");
					});
					DataTable table=_listTablesPrinted.Single();
					return table.Rows.Cast<DataRow>().Select(x => PIn.Decimal(x[table.Columns.Count-1].ToString())).ToList();
				}
				string[] arrayRadios={ "radioWriteoffPay","radioWriteoffProc" };
				List<decimal> listBefore=arrayRadios.SelectMany(GetBalances).ToList();
				Patient patient=_listPatients[0];
				foreach(string empty in new[] { "0001-01-01","0000-00-00" }) {
					long procNum=MakeProcedure(patient,"D0150",ProcStat.C,100,DATE).ProcNum;
					DataCore.NonQ("UPDATE procedurelog SET ProcDate='"+empty+"' WHERE ProcNum="+POut.Long(procNum));
					long adjNum=AdjustmentT.MakeAdjustment(patient.PatNum,10,DATE,DATE,provNum:ProvNumOf(patient)).AdjNum;
					DataCore.NonQ("UPDATE adjustment SET AdjDate='"+empty+"',ProcDate='"+empty+"' WHERE AdjNum="+POut.Long(adjNum));
					Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,7,DATE);
					PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,ProvNum=ProvNumOf(patient),SplitAmt=7,DatePay=DATE });
					DataCore.NonQ("UPDATE paysplit SET DatePay='"+empty+"' WHERE PayNum="+POut.Long(payment.PayNum));
					foreach((ClaimProcStatus claimProcStatus,double insPayAmt,double writeOff) in new[] { (ClaimProcStatus.Received,44.0,3.0),(ClaimProcStatus.CapComplete,0,5) }) {
						ClaimProc claimProc=ClaimProcT.CreateClaimProc(patient.PatNum,procNum,MakePlan("").PlanNum,0,DATE,cps:claimProcStatus);
						DataCore.NonQ("UPDATE claimproc SET InsPayAmt="+POut.Double(insPayAmt)+",WriteOff="+POut.Double(writeOff)+",DateCP='"+empty+"',ProcDate='"+empty+"' WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
					}
					long payPlanNum=PayPlans.Insert(new PayPlan { PatNum=patient.PatNum,Guarantor=patient.PatNum,PayPlanDate=DATE,DatePayPlanStart=DATE,CompletedAmt=15,Note="" });
					foreach((PayPlanChargeType payPlanChargeType,double principal,double interest) in new[] { (PayPlanChargeType.Debit,20.0,1.0),(PayPlanChargeType.Credit,15.0,0.0) }) {
						PayPlanCharges.Insert(new PayPlanCharge { PayPlanNum=payPlanNum,PatNum=patient.PatNum,Guarantor=patient.PatNum,ChargeDate=DATE,Principal=principal,Interest=interest,ProvNum=ProvNumOf(patient),
							ChargeType=payPlanChargeType,Note="" });
					}
					DataCore.NonQ("UPDATE payplancharge SET ChargeDate='"+empty+"' WHERE PayPlanNum="+POut.Long(payPlanNum));
				}
				List<decimal> listAfter=arrayRadios.SelectMany(GetBalances).ToList();
				Assert.AreEqual(2*22,listBefore.Count);
				CollectionAssert.AreEqual(listBefore.Select(x => x+2*(decimal)expected).ToList(),listAfter);
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=x => false;//the balance is worked out in this database
				Ledgers.ComputeAging(patient.PatNum,DateTime.Today);
				//When plans are not aged, the aging takes the completed amount of each plan (15) off the patient's balance; this report has nothing of a plan then.
				double amountOfPlans=payPlanVersions==PayPlanVersions.DoNotAge ? 2*15 : 0;
				Assert.AreEqual(2*expected-amountOfPlans,Patients.GetPat(patient.PatNum).BalTotal,0.001,"The aging.");
			}
			finally {
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsRoutedOverride=null;
				Prefs.UpdateInt(PrefName.PayPlansVersion,versionWas);
			}
		}

		///<summary>Three rows of 10.005 are 30.02, not three times 10.01. The page of Payment Plans had one sum under the clinic and another one in its totals.</summary>
		[TestMethod]
		public void TheSumUnderAColumn_AddsWhatIsStored_AndIsRoundedOnce() {
			void AssertSum(string report,string expected,string wrong,Func<Form> funcNew,string load,Action<Form> actionChoose,string button="butOK_Click") {
				(string file,string _,string title)=RunWindow(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					actionChoose(form);
					WindowRig.Call(form,button);
				});
				StringAssert.Contains(file,expected,report+": "+title);
				Assert.IsFalse(file.Contains(wrong),report+": "+file);
			}
			DateTime date=DATE.AddYears(-3);
			for(int i=0;i<3;i++) {
				Procedure procedure=MakeProcedure(_listPatients[i],"D0150",ProcStat.C,1,date.AddDays(i));
				DataCore.NonQ("UPDATE procedurelog SET ProcFee=10.005 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			AssertSum("Receivables Breakdown","30.02","30.03",() => new FormRpReceivablesBreakdown(),"FormRpReceivablesBreakdown_Load",form => SetDay(form,"date1",date.AddDays(20)));
			AssertSum("Custom Aging","30.02","30.03",() => new FormRpCustomAging(),"FormRpCustomAging_Load",form => {
				SetText(form,"textDate",date.AddDays(20).ToShortDateString());
				Check(form,"checkAllProv");
				Check(form,"checkAllClin");
				Check(form,"checkAllBillType");
				WindowRig.Call(form,"butRefresh_Click");
			},"butPrint_Click");
			for(int i=0;i<3;i++) {
				DataCore.NonQ("UPDATE payplancharge SET Principal=Principal+0.005 WHERE ChargeType="+POut.Int((int)PayPlanChargeType.Debit)+" AND ChargeDate="+POut.Date(DATE)+" AND PayPlanNum="+POut.Long(MakePayPlan(_listPatients[0])));
			}
			foreach(bool hasRange in new[] { true,false }) {
				AssertSum("Payment Plans, "+hasRange,"610.52","610.53",() => new FormRpPayPlans(),"FormRpPayPlans_Load",form => {
					Check(form,"checkHasDateRange",hasRange);
					WindowRig.Get<DateTimePicker>(form,"dateStart").Value=DATE;
					WindowRig.Get<DateTimePicker>(form,"dateEnd").Value=DATE.AddDays(9);
					Check(form,"checkAllProv");
					Check(form,"checkAllClin");
					SetRadio(form,"radioBoth");
				});
			}
		}

		[TestMethod]
		public void UnearnedIncome_InItsFourViews_IsTheSame() {
			long unearnedType=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Retainer ")).DefNum;
			int count=0;
			foreach(Patient patient in _listPatients) {
				count++;
				Payment payment=PaymentT.MakePaymentNoSplits(patient.PatNum,75.5,DATE.AddDays(1));
				PaySplits.Insert(new PaySplit { PatNum=patient.PatNum,PayNum=payment.PayNum,UnearnedType=unearnedType,ProvNum=count==1 ? 0 : ProvNumOf(patient),ClinicNum=patient.ClinicNum,SplitAmt=75.5,
					DatePay=DATE.AddDays(1) });
				MakeProcedure(patient,"D0150",ProcStat.C,60.4,DATE.AddDays(4));
			}
			void Compare4(string button,Action<Form> actionChoose,string view) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("UnearnedIncome",() => new FormRpUnearnedIncome(),"FormRpUnearnedIncome_Load",actionChoose,button);
				StringAssert.Contains(GetOptions(listAnswers[0].reportRunRequest),"\"View\":\""+view+"\"");
				StringAssert.Contains(listAnswers[0].file,_lName);
				Assert.AreNotEqual(listAnswers[0].file,listAnswers[2].file);
			}
			Compare4("butUnearnedAcctOk_Click",form => Check(form,"checkUnearnedAcctAllClins"),"Accounts");
			foreach(bool hasProvider in new[] { false,true }) {
				Compare4("butUnearnedAllocationOK_Click",form => {
					Check(form,"checkUnearnedAllocationAllTypes");
					Check(form,"checkUnearnedAllocationAllProvs");
					Check(form,"checkUnearnedAllocationAllClins");
					Check(form,"checkUnearnedAllocationShowProv",hasProvider);
				},"Allocation");
				Compare4("butLineItemOK_Click",form => {
					SetDay(form,"dateLineItemFrom",DATE);
					SetDay(form,"dateLineItemTo",DATE.AddDays(9));
					Check(form,"checkLineItemAllClins");
					Check(form,"checkLineItemShowProv",hasProvider);
				},"LineItems");
			}
			DataCore.NonQ("UPDATE procedurelog SET ProcStatus="+POut.Int((int)ProcStat.D)+" WHERE PatNum IN ("+string.Join(",",_listPatients.Select(x => x.PatNum))+")");//this view leaves out who has something to pay
			Compare4("butNetUnearnedOK_Click",form => {
				Check(form,"checkNetUnearnedAllTypes");
				Check(form,"checkNetUnearnedAllProvs");
				Check(form,"checkNetUnearnedAllClins");
			},"Net");
		}

		[TestMethod]
		public void ClaimsNotSent_ShowAndPrintTheSame() {
			InsPlan insPlan=MakePlan("");
			string[] arrayStatuses=new[] { "U","H","W","I" };
			for(int i=0;i<_listPatients.Count;i++) {
				Procedure procedure=MakeProcedure(_listPatients[i],"D0150",ProcStat.C,80.25+i,DATE.AddDays(i));
				MakeClaimProc(procedure,insPlan,ClaimProcStatus.NotReceived,"",claimNum:MakeClaim(procedure,insPlan,i==1 ? "S" : "P",arrayStatuses[i]));
			}
			void Choose(Form form) {
				ODDateRangePicker odDateRangePicker=WindowRig.Get<ODDateRangePicker>(form,"odDateRangePicker");
				odDateRangePicker.SetDateTimeFrom(DATE);
				odDateRangePicker.SetDateTimeTo(DATE.AddDays(9));
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinicMulti").IsAllSelected=true;
				WindowRig.Call(form,"butRefresh_Click");
			}
			List<string> listShown=CompareGrids(() => new FormRpClaimNotSent(),"FormClaimNotSent_Load",Choose);
			StringAssert.Contains(listShown[0],"Person3");
			Assert.IsFalse(listShown[2].Contains("Person3"));
			AssertPrints(() => new FormRpClaimNotSent(),"FormClaimNotSent_Load",Choose,"butRunReport_Click");
		}

		[TestMethod]
		public void ProceduresNotBilled_ShowAndPrintTheSame() {
			InsPlan insPlan=MakePlan("");
			foreach(Patient patient in _listPatients) {
				InsSub insSub=InsSubT.CreateInsSub(patient.PatNum,insPlan.PlanNum);
				PatPlanT.CreatePatPlan(1,patient.PatNum,insSub.InsSubNum);
				MakeClaimProc(MakeProcedure(patient,"D0150",ProcStat.C,80.25,DATE.AddDays(1)),insPlan,ClaimProcStatus.Estimate,"",insSub.InsSubNum);
				MakeProcedure(patient,"D2740",ProcStat.C,900.1,DATE.AddDays(2));
			}
			foreach((int before,string box) in new[] { (0,""),(1,"checkOnlyProcCodes"),(1,"checkExcludeProcCodes") }) {
				void Choose(Form form) {
					ODDateRangePicker dateRangePicker=WindowRig.Get<ODDateRangePicker>(form,"dateRangePicker");
					dateRangePicker.SetDateTimeFrom(DATE);
					dateRangePicker.SetDateTimeTo(DATE.AddDays(9));
					WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxShowProcsBeforeIns").SetSelected(before);
					if(box!="") {
						SetText(form,"textProcedureCodes","D2740");
						Check(form,box);
					}
					WindowRig.Call(form,"butRefresh_Click");
				}
				List<string> listShown=CompareGrids(() => new FormRpProcNotBilledIns(new Control()),"FormProcNotAttach_Load",Choose);
				StringAssert.Contains(listShown[0],"Person3",box);
				Assert.IsFalse(listShown[2].Contains("Person3"),box);
				Assert.AreEqual(box!="checkExcludeProcCodes" && before==1,listShown[0].Contains("900.10"),box);
				AssertPrints(() => new FormRpProcNotBilledIns(new Control()),"FormProcNotAttach_Load",Choose,"butPrint_Click");
			}
		}

		[TestMethod]
		public void OverchargedPlans_ShowAndPrintTheSame() {
			foreach(Patient patient in _listPatients) {
				Procedure procedure=MakeProcedure(patient,"D2740",ProcStat.C,100,DATE);
				PayPlan payPlan=PayPlanT.CreateDynamicPaymentPlan(patient.PatNum,patient.PatNum,DateTime.Today,0,0,20,new List<Procedure> { procedure },new List<Adjustment>(),PayPlanFrequency.Monthly,
					runService:false,doInsertChargeForToday:false);
				PayPlanCharges.Insert(PayPlanEdit.CreateDebitChargeDynamic(payPlan,Patients.GetFamily(patient.PatNum),0,0,130.4,0,DateTime.Today,"",procedure.ProcNum,PayPlanLinkType.Procedure));
			}
			void Choose(Form form) {
				ODDateRangePicker dateRangePicker=WindowRig.Get<ODDateRangePicker>(form,"dateRangePicker");
				dateRangePicker.SetDateTimeFrom(DateTime.Today.AddDays(-1));
				dateRangePicker.SetDateTimeTo(DateTime.Today.AddDays(1));
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboBoxMultiClinics").IsAllSelected=true;
				WindowRig.Call(form,"butRefresh_Click");
			}
			List<string> listShown=CompareGrids(() => new FormRpDPPOvercharged(),"FormRpDPPOvercharged_Load",Choose);
			StringAssert.Contains(listShown[0],"Person3");
			StringAssert.Contains(listShown[0],"30.40");
			Assert.IsFalse(listShown[2].Contains("Person3"));
			AssertPrints(() => new FormRpDPPOvercharged(),"FormRpDPPOvercharged_Load",Choose,"butPrint_Click");
		}

		[TestMethod]
		public void PendingSupplementals_ShowAndPrintTheSame() {
			InsPlan insPlan=MakePlan("");
			for(int i=0;i<_listPatients.Count;i++) {
				Procedure procedure=MakeProcedure(_listPatients[i],"D0150",ProcStat.C,80.25,DATE.AddDays(i));
				MakeClaimProc(procedure,insPlan,ClaimProcStatus.NotReceived,"IsOverpay=1,InsEstTotalOverride="+(i==1 ? "-22.35" : "40.1"),claimNum:MakeClaim(procedure,insPlan,"P","S"));
			}
			void Choose(Form form) {
				ODDateRangePicker dateRangePicker=WindowRig.Get<ODDateRangePicker>(form,"dateRangePicker");
				dateRangePicker.SetDateTimeFrom(DATE);
				dateRangePicker.SetDateTimeTo(DATE.AddDays(9));
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
				WindowRig.Call(form,"butRefresh_Click");
			}
			List<string> listShown=CompareGrids(() => new FormRpInsPendingSupplementals(),"FormRpInsPendingSupplementals_Load",Choose);
			StringAssert.Contains(listShown[0],"Person3");
			Assert.IsFalse(listShown[2].Contains("Person3"));
			AssertPrints(() => new FormRpInsPendingSupplementals(),"FormRpInsPendingSupplementals_Load",Choose,"butPrint_Click");
		}

		[TestMethod]
		public void InsuranceAging_OfFamiliesPatientsAndClaims_IsTheSame() {
			InsPlan insPlan=MakePlan("");
			foreach(Patient patient in _listPatients) {
				MakeClaimProc(MakeProcedure(patient,"D2740",ProcStat.C,1000.4,DATE.AddDays(1)),insPlan,ClaimProcStatus.NotReceived,"InsPayEst=400.15,WriteOff=20");
				MakeClaimProc(MakeProcedure(patient,"D0150",ProcStat.C,80.25,DATE.AddDays(40)),insPlan,ClaimProcStatus.NotReceived,"InsPayEst=60.05");
			}
			foreach((string radio,bool isClaims) in new[] { ("radioGroupByFam",false),("radioGroupByPat",false),("radioGroupByFam",true) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("InsuranceAging",() => new FormRpInsAging(),"FormRpInsAging_Load",form => {
					SetText(form,"textDate",DATE.AddDays(50).ToShortDateString());
					Check(form,"checkProvAll");
					Check(form,"checkBillTypesAll");
					Check(form,"checkAllClin");
					SetRadio(form,"radioAny");
					SetRadio(form,radio);
					Check(form,"checkOnlyShowPatsOutstandingClaims",isClaims);
					SetText(form,"textCarrier",isClaims ? _carrierName : "");
				});
				AssertLimited(listAnswers);
				StringAssert.Contains(listAnswers[0].file,"400.15");
				Assert.AreEqual(isClaims,GetOptions(listAnswers[0].reportRunRequest).Contains(_carrierName));
			}
		}

		[TestMethod]
		public void CustomAging_ShowsAndPrintsTheSame() {
			foreach(Patient patient in _listPatients) {
				MakeProcedure(patient,"D2740",ProcStat.C,1000.4,DATE.AddDays(1));
				MakeProcedure(patient,"D0150",ProcStat.C,80.25,DATE.AddDays(40));
			}
			foreach((string radioFamily,string radioCredits,bool isAgeCredits) in new[] { ("radioGroupByFam","radioIncludeNeg",false),("radioGroupByPat","radioExcludeNeg",true) }) {
				void Choose(Form form) {
					SetText(form,"textDate",DATE.AddDays(50).ToShortDateString());
					Check(form,"checkAllProv");
					Check(form,"checkAllClin");
					Check(form,"checkAllBillType");
					SetRadio(form,radioFamily);
					SetRadio(form,radioCredits);
					Check(form,"checkAgeCredits",isAgeCredits);
					WindowRig.Call(form,"butRefresh_Click");
				}
				List<string> listShown=CompareGrids(() => new FormRpCustomAging(),"FormRpCustomAging_Load",Choose,
					form => string.Join("|",WindowRig.Get<GridOD>(form,"gridTotals").ListGridRows.SelectMany(x => x.Cells.Select(y => y.Text))));
				StringAssert.Contains(listShown[0],"Person3");
				Assert.IsFalse(listShown[2].Contains("Person3"));
			}
		}

		private static void ChooseAllClinics(Form form) {
			WindowRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
			WindowRig.Call(form,"ComboClinics_SelectionChangeCommitted");
		}

		[TestMethod]
		public void InsurancePlansPastDue_ShowTheSame_AndTheDaysAskNothing() {
			InsPlan insPlan=MakePlan("");
			foreach(Patient patient in _listPatients.Take(2)) {
				MakePayPlan(patient,insPlan);
			}
			FillRowsShown(() => new FormRpInsPayPlansPastDue(),"FormRpInsPayPlansPastDue_Load",form => {
				SetText(form,"textDaysPastDue","0");
				ChooseAllClinics(form);
			});
			List<string> listShown=CompareGrids(() => new FormRpInsPayPlansPastDue(),"FormRpInsPayPlansPastDue_Load",form => {
				SetText(form,"textDaysPastDue","30");
				ChooseAllClinics(form);
			},isOnlyFirstUser:true);
			StringAssert.Contains(listShown[0],"Person1");
			StringAssert.Contains(listShown[0],"555-0110");
			Assert.AreEqual(1,_listAsked.Count,"The days are left to the window.");
			_listAsked.Clear();
			listShown=CompareGrids(() => new FormRpInsPayPlansPastDue(),"FormRpInsPayPlansPastDue_Load",form => {
				SetText(form,"textDaysPastDue","30");
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboProvs").IsAllSelected=false;
				WindowRig.Get<OpenPmsDental.UI.ComboBox>(form,"comboProvs").SetSelectedProvNum(ProvNumOf(_listPatients[1]));
				ChooseAllClinics(form);
			},isOnlyFirstUser:true);
			StringAssert.Contains(listShown[0],"Person2");
			Assert.IsFalse(listShown[0].Contains("Person1"),"Of another provider.");
			Assert.AreEqual(1,_listAsked.Count,"So are the providers.");
		}

		///<summary>The answer has no column with the clinic then.</summary>
		[TestMethod]
		public void InsurancePlansPastDue_InAPracticeWithoutClinics_ShowTheSame() {
			bool isClinicsOnWas=PrefC.HasClinicsEnabled;
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			try {
				MakePayPlan(_listPatients[0],MakePlan(""));
				void Choose(Form form,string days) {
					SetText(form,"textDaysPastDue",days);
					WindowRig.Call(form,"ComboClinics_SelectionChangeCommitted");
				}
				FillRowsShown(() => new FormRpInsPayPlansPastDue(),"FormRpInsPayPlansPastDue_Load",form => Choose(form,"0"));
				List<string> listShown=CompareGrids(() => new FormRpInsPayPlansPastDue(),"FormRpInsPayPlansPastDue_Load",form => Choose(form,"30"),isOnlyFirstUser:true);
				StringAssert.Contains(listShown[0],"Person1");
			}
			finally {
				Prefs.UpdateBool(PrefName.EasyNoClinics,!isClinicsOnWas);
			}
		}

		///<summary>A user who doesn't have the plan's clinic got an empty window, as everybody did when no open plan was past due.</summary>
		[TestMethod]
		public void InsurancePlansPastDue_WithNoneOfTheUser_SaysSo() {
			InsPlan insPlan=MakePlan("");
			long payPlanNum=MakePayPlan(_listPatients[2],insPlan);
			string Open(Userod userod) {
				Security.CurUser=userod;
				OpenPmsDentalBusiness.Api.ApiRouting.FuncIsReadRoutedOverride=null;
				return RunWindow(() => {
					using Form form=new FormRpInsPayPlansPastDue();
					WindowRig.Call(form,"FormRpInsPayPlansPastDue_Load");
				}).title;
			}
			try {
				Assert.AreEqual("",Open(_userodWas!),"The administrator has it in the list.");
				StringAssert.Contains(Open(_userodLimited!),"There are no insurance payment plans past due.");
				DataCore.NonQ("UPDATE payplancharge SET ChargeDate="+POut.Date(DateTime.Today.AddDays(5))+" WHERE PayPlanNum="+POut.Long(payPlanNum));
				StringAssert.Contains(Open(_userodWas!),"There are no insurance payment plans past due.");
			}
			finally {
				Security.CurUser=_userodWas;
			}
		}

		[TestMethod]
		public void PresentedTreatment_AndItsStatistics_AreTheSame() {
			foreach(Patient patient in _listPatients) {
				Procedure procedure=MakeProcedure(patient,"D2740",ProcStat.C,1000.4,DATE.AddDays(5));
				MakeClaimProc(procedure,MakePlan("p"),ClaimProcStatus.Received,"WriteOff=20.15");
				Procedure procedurePlanned=MakeProcedure(patient,"D0150",ProcStat.TP,80.25,DATE.AddDays(5));
				TreatPlan treatPlan=new TreatPlan { PatNum=patient.PatNum,DateTP=DATE.AddDays(2),Heading="Example plan",Note="",TPStatus=TreatPlanStatus.Saved,
					UserNumPresenter=patient==_listPatients[0] ? 0 : _userodOwn.UserNum,SecUserNumEntry=_userodLimited.UserNum };
				TreatPlans.Insert(treatPlan);
				DataCore.NonQ("UPDATE treatplan SET SecUserNumEntry="+POut.Long(_userodLimited.UserNum)+" WHERE TreatPlanNum="+POut.Long(treatPlan.TreatPlanNum));//the one who is signed in, when it was inserted
				foreach(Procedure procedurePresented in new[] { procedure,procedurePlanned }) {
					ProcTPs.Insert(new ProcTP { TreatPlanNum=treatPlan.TreatPlanNum,PatNum=patient.PatNum,ProcNumOrig=procedurePresented.ProcNum,Descript="Example",ProcCode="D2740",FeeAmt=procedurePresented.ProcFee });
				}
			}
			void Choose(Form form,string radioUser,string radioWhich) {
				SetDay(form,"date1",DATE);
				SetDay(form,"date2",DATE.AddDays(9));
				Check(form,"checkAllUsers");
				Check(form,"checkAllClinics");
				SetRadio(form,radioUser);
				SetRadio(form,radioWhich);
			}
			foreach((string radioUser,string radioWhich,bool isFirst) in new[] { ("radioPresenter","radioFirstPresented",true),("radioEntryUser","radioLastPresented",false) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareForEach("PresentedTreatmentProd",() => new FormRpPresentedTreatmentProduction(),"FormRpTreatPlanPresenter_Load",form => {
					Choose(form,radioUser,radioWhich);
					SetRadio(form,isFirst ? "radioDetailed" : "radioTotals");
				});
				Assert.AreNotEqual(listAnswers[0].file,listAnswers[2].file);
				StringAssert.Contains(listAnswers[0].file,isFirst ? _userodOwn.UserName : _userodLimited.UserName);
				listAnswers=CompareForEach("TreatmentPresentationStats",() => new FormRpTreatPlanPresentationStatistics(),"FormRpTreatPlanPresenter_Load",form => {
					Choose(form,radioUser,radioWhich);
					SetRadio(form,isFirst ? "radioGross" : "radioNet");
				});
				Assert.AreNotEqual(listAnswers[0].file,listAnswers[2].file);
			}
		}

		[TestMethod]
		public void AccountingReports_WithTwoAccountsOfOneName_AreTheSame() {
			List<Account> listAccounts=new List<Account>();
			string name=Unique("Checking ");
			foreach((string description,AccountType accountType) in new[] { (name,AccountType.Asset),(name,AccountType.Asset),(Unique("Loan "),AccountType.Liability),(Unique("Owner "),AccountType.Equity),
				(Unique("Fees "),AccountType.Income),(Unique("Rent "),AccountType.Expense) })
			{
				Account account=new Account { Description=description,AcctType=accountType,BankNumber="" };
				account.AccountNum=Accounts.Insert(account);
				listAccounts.Add(account);
			}
			if(DataCore.GetScalar("SELECT COUNT(*) FROM account WHERE IsRetainedEarnings=1")=="0") {//every practice has it; another test's clean-up can have removed it here
				Accounts.Insert(new Account { Description="Retained Earnings",AcctType=AccountType.Equity,IsRetainedEarnings=true,BankNumber="" });
			}
			Accounts.RefreshCache();
			int count=0;
			foreach(DateTime date in new[] { DATE.AddYears(-1),DATE,DATE.AddDays(3) }) {
				count++;
				foreach((int debit,int credit,double amount) in new[] { (0,4,1000.25*count),(5,1,200.4*count),(1,2,500.0),(0,3,50.05) }) {
					long transactionNum=Transactions.Insert(new Transaction { DateTimeEntry=date,UserNum=_userodWas!.UserNum });
					foreach((int account,bool isDebit) in new[] { (debit,true),(credit,false) }) {
						JournalEntries.Insert(new JournalEntry { TransactionNum=transactionNum,AccountNum=listAccounts[account].AccountNum,DateDisplayed=date,DebitAmt=isDebit ? amount : 0,CreditAmt=isDebit ? 0 : amount,
							Memo="Example entry",Splits=listAccounts[isDebit ? credit : debit].Description,CheckNumber=count==2 ? "101" : "" });
					}
				}
			}
			CompareForEach("BalanceSheet",() => new FormRpAccountingBalanceSheet(),"FormRpAccountingBalanceSheet_Load",form => SetMonthCalendar(form,"monthCalendar",DATE.AddDays(9)));
			void ChoosePeriod(Form form) {
				SetMonthCalendar(form,"monthCalendarStart",DATE.AddDays(-1));
				SetMonthCalendar(form,"monthCalendarEnd",DATE.AddDays(9));
			}
			CompareForEach("ProfitLoss",() => new FormRpAccountingProfitLoss(),"FormRpAccountingProfitLoss_Load",ChoosePeriod);
			string file=CompareForEach("GeneralLedger",() => new FormRpAccountingGenLedg(),"FormRpAccountingGenLedg_Load",ChoosePeriod)[0].file;
			StringAssert.Contains(file,name);
		}

		private static void SetMonthCalendar(Form form,string field,DateTime date) {
			object calendar=WindowRig.Get<object>(form,field);
			calendar.GetType().GetMethod("SetDateSelected")!.Invoke(calendar,new object[] { date });
		}
	}
}
