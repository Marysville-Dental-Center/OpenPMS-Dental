// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): Production and Income with its entries in the menu, Provider Payroll, Net Production Detail and Monthly Production Goal print the same page and write
// the same file through the OpenPMS API as from the database, for an administrator, for a user who may see their own provider only and for one who is limited to their clinics. Through the windows, on this run's
// scratch database, with made-up rows. The API's answers are made by StandIn from the program's own queries for what the question asks, cut into the tables of the report's definition.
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
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsTestsShared;
using UnitTestsCore;
using ApiArea=OpenPmsDentalBusiness.Api.ApiArea;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiProdIncDbTests:ReportsByApiDbTestsBase {
		#region The stand-in
		///<summary>What the question asks for, of what the user may see.</summary>
		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			DateTime dateFrom=reportRunRequest.DateFrom!.Value.ToDateTime(default);
			DateTime dateTo=reportRunRequest.DateTo!.Value.ToDateTime(default);
			List<Provider> listProvs=Providers.GetWhere(x => x.ProvStatus!=ProviderStatus.Deleted);
			listProvs.Insert(0,Providers.GetUnearnedProv());
			bool isAllProvs=reportRunRequest.ProvNums==null && Security.IsAuthorized(EnumPermType.ReportProdIncAllProviders,true);
			if(!isAllProvs) {
				List<long> listProvNums=reportRunRequest.ProvNums??new List<long> { Security.CurUser.ProvNum };
				listProvs=listProvs.FindAll(x => listProvNums.Contains(x.ProvNum));
			}
			List<Clinic> listClinics=new List<Clinic>();
			if(PrefC.HasClinicsEnabled) {
				listClinics=Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned");
				if(reportRunRequest.ClinicNums!=null) {
					listClinics=listClinics.FindAll(x => reportRunRequest.ClinicNums.Contains(x.ClinicNum));
				}
			}
			bool isAllClinics=PrefC.HasClinicsEnabled && reportRunRequest.ClinicNums==null && !Security.CurUser.ClinicIsRestricted;
			string writeOffsByDefault=((PPOWriteoffDateCalc)PrefC.GetInt(PrefName.ReportsPPOwriteoffDefaultToProcDate)).ToString();
			PPOWriteoffDateCalc writeoffType=Enum.Parse<PPOWriteoffDateCalc>(GetOption(reportRunRequest,"WriteOffsBy",writeOffsByDefault));
			bool isBoth=writeoffType==PPOWriteoffDateCalc.ClaimPayDate;
			bool isUnearned=GetOption(reportRunRequest,"IncludeUnearned",true);
			bool isByClinic=PrefC.HasClinicsEnabled && GetOption(reportRunRequest,"ByClinic",PrefC.GetBool(PrefName.ReportPandIhasClinicBreakdown));
			string[] arrayWriteOffs=isBoth ? new[] { "WriteOffEstimate:Money:Sum","WriteOffAdjustment:Money:Sum" } : new[] { "WriteOff:Money:Sum" };
			object?[] WriteOffs(DataRow row) => isBoth ? new object?[] { Money(row,"Writeoff Est"),Money(row,"Writeoff Adj") } : new object?[] { Money(row,"Writeoff") };
			object? ProvNumOf(string abbr) => abbr=="" || abbr=="No Provider" || abbr=="Unearned" ? null : (object)Providers.GetFirst(x => x.Abbr==abbr).ProvNum;
			object? ClinicNumOf(long clinicNum) => clinicNum==0 ? null : (object)clinicNum;
			///One of the tables of days, months or providers, and the same by clinic.
			List<ReportStandInTable> MakeTables(string key,string column,string[] arrayColumns,Func<List<Clinic>,DataSet> funcGet,Func<DataRow,object?> funcGetFirst,Func<DataRow,object?[]> funcGetAmounts) {
				ReportStandInTable table=new ReportStandInTable(key,"",new[] { column }.Concat(arrayColumns).ToArray());
				foreach(DataRow row in funcGet(listClinics).Tables["Total"]!.Rows) {
					table.Add(new[] { funcGetFirst(row) }.Concat(funcGetAmounts(row)).ToArray());
				}
				List<ReportStandInTable> listTables=new List<ReportStandInTable> { table };
				if(isByClinic) {
					ReportStandInTable tableByClinic=new ReportStandInTable(key+"ByClinic","ClinicNum",new[] { "ClinicNum:Clinic",column }.Concat(arrayColumns).ToArray());
					foreach(Clinic clinic in listClinics) {
						foreach(DataRow row in funcGet(new List<Clinic> { clinic }).Tables["Clinic"]!.Rows) {
							tableByClinic.Add(new[] { ClinicNumOf(clinic.ClinicNum),funcGetFirst(row) }.Concat(funcGetAmounts(row)).ToArray());
						}
					}
					foreach(DataRow row in funcGet(listClinics).Tables["Clinic"]!.Select().Where(x => !listClinics.Exists(y => y.ClinicNum==PIn.Long(x["ClinicNum"].ToString())))) {//clinics that are gone
						tableByClinic.Add(new[] { PIn.Long(row["ClinicNum"].ToString()),funcGetFirst(row) }.Concat(funcGetAmounts(row)).ToArray());
					}
					listTables.Add(tableByClinic);
				}
				return listTables;
			}
			bool IsAll(List<Clinic> list) => isAllClinics && list.Count==listClinics.Count;
			switch(report) {
				case "ProductionIncome":
					string view=GetOption(reportRunRequest,"View","Daily");
					if(view=="Daily") {
						return MakeDaily();
					}
					string[] arrayColumns=new[] { "Production:Money:Sum" }.Concat(view=="Monthly" ? new[] { "Scheduled:Money:Sum" } : new string[0]).Append("Adjustment:Money:Sum").Concat(arrayWriteOffs)
						.Append("TotalProduction:Money:Sum").Append("PatientIncome:Money:Sum").Concat(isUnearned ? new[] { "UnearnedIncome:Money:Sum" } : new string[0])
						.Concat(new[] { "TotalPatientIncome:Money:Sum","InsuranceIncome:Money:Sum","TotalIncome:Money:Sum" }).ToArray();
					object?[] Amounts(DataRow row) => new object?[] { Money(row,"Production") }.Concat(view=="Monthly" ? new object?[] { Money(row,"Sched") } : new object?[0]).Append(Money(row,"Adjustments"))
						.Concat(WriteOffs(row)).Append(Money(row,"Tot Prod")).Append(Money(row,"Pt Income")).Concat(isUnearned ? new object?[] { Money(row,"Unearned Pt Income") } : new object?[0])
						.Concat(new object?[] { Money(row,"Total Pt Income"),Money(row,"Ins Income"),Money(row,"Total Income") }).ToArray();
					bool isPayDate=writeoffType==PPOWriteoffDateCalc.InsPayDate;
					if(view=="Provider") {
						return ReportStandIn.MakeRun(report,MakeTables("Providers","ProvNum:Provider",arrayColumns,
							x => RpProdInc.GetProviderDataForClinics(dateFrom,dateTo,listProvs,x,isAllProvs,IsAll(x),isUnearned,writeoffType),row => ProvNumOf(row[0].ToString()!),Amounts));
					}
					if(view=="Annual") {
						return ReportStandIn.MakeRun(report,MakeTables("Months","Month:Date",arrayColumns,
							x => RpProdInc.GetAnnualData(dateFrom,dateTo,listProvs,x,isPayDate,isAllProvs,IsAll(x),isBoth,isUnearned),
							row => DateTime.ParseExact(row["Month"].ToString()!,"MMM yyyy",CultureInfo.CurrentCulture),Amounts));
					}
					return ReportStandIn.MakeRun(report,MakeTables("Days","Date:Date",arrayColumns,
						x => RpProdInc.GetMonthlyData(dateFrom,dateTo,listProvs,x,isPayDate,isAllProvs,IsAll(x),isBoth,isUnearned),row => PIn.Date(row["Month"].ToString()),Amounts));
				case "MonthlyProductionGoal":
					ReportStandInTable tableConflicts=new ReportStandInTable("Conflicts","","Date:Date","ProvNum:Provider","ClinicNum:Clinic","StartTime:Time","StopTime:Time");
					if(PrefC.HasClinicsEnabled) {
						foreach(Schedule schedule in listProvs.SelectMany(x => Schedules.GetClinicOverlapsForProv(dateFrom,dateTo,x.ProvNum,listClinics.Select(y => y.ClinicNum).ToList()))) {
							tableConflicts.Add(schedule.SchedDate,schedule.ProvNum,ClinicNumOf(schedule.ClinicNum),schedule.StartTime.ToString("c"),schedule.StopTime.ToString("c"));
						}
					}
					if(tableConflicts.Count>0) {
						return ReportStandIn.MakeRun(report,new[] { tableConflicts });
					}
					return ReportStandIn.MakeRun(report,MakeTables("Days","Date:Date",
						new[] { "Production:Money:Sum","Goal:Money:Sum","Scheduled:Money:Sum","Adjustment:Money:Sum" }.Concat(arrayWriteOffs).Append("TotalProduction:Money:Sum").ToArray(),
						x => RpProdGoal.GetData(dateFrom,dateTo,listProvs,x,isAllProvs,IsAll(x),writeoffType),row => PIn.Date(row["Date"].ToString()),
						row => new object?[] { Money(row,"Production"),Money(row,"Prod Goal"),Money(row,"Scheduled"),Money(row,"Adjusts") }.Concat(WriteOffs(row)).Append(Money(row,"Tot Prod")).ToArray()));
				case "ProviderPayroll":
					bool isDetailed=GetOption(reportRunRequest,"IsDetailed",false);
					string[] arrayAmounts="Production WriteOffEstimate Adjustment WriteOffAdjustment NetProduction AllocatedPatientIncome UnallocatedPatientIncome InsuranceIncome InsuranceNotFinalized NetIncome".Split(' ');
					ReportStandInTable tablePayroll=new ReportStandInTable(isDetailed ? "Patients" : "Days","",
						(isDetailed ? new[] { "Date:Date","PatNum:Patient","Patient:Text" } : new[] { "Date:Date" }).Concat(arrayAmounts.Select(x => x+":Money:Sum")).ToArray());
					foreach(DataRow row in RpProdInc.GetProviderPayrollDataForClinics(dateFrom,dateTo,listProvs,listClinics,isAllProvs,isAllClinics,isDetailed).Tables["Total"]!.Rows) {
						IEnumerable<object?> amounts=Enumerable.Range(2,10).Select(x => (object?)PIn.Decimal(row[x].ToString()));
						tablePayroll.Add((isDetailed ? new object?[] { PIn.Date(row[0].ToString()),null,row[1].ToString() } : new object?[] { PIn.Date(row[0].ToString()) }).Concat(amounts).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { tablePayroll });
				case "NetProductionDetail":
					ReportStandInTable tableEntries=new ReportStandInTable("Entries","",new[] { "Type:Text","Date:Date","ClinicNum:Clinic","PatNum:Patient","Patient:Text","ProcNum:Procedure","ProcCode:Text",
						"ProvNum:Provider","Fee:Money:Sum","WriteOffEstimate:Money:Sum","WriteOffAdjustment:Money:Sum","Adjustment:Money:Sum","NetProduction:Money:Sum" }
						.Where(x => PrefC.HasClinicsEnabled || !x.StartsWith("ClinicNum")).ToArray());
					foreach(DataRow row in RpProdInc.GetNetProductionDetailDataSet(dateFrom,dateTo,listProvs,
						isAllClinics ? new List<Clinic>() : listClinics,isAllProvs,PrefC.GetBool(PrefName.NetProdDetailUseSnapshotToday)).Rows) {
						string type=row["TranType"].ToString() switch { "Claim Received" => "ClaimReceived","Procedure Completed" => "ProcedureCompleted",_ => "ProductionAdjustment" };
						string clinicName=PrefC.HasClinicsEnabled ? row["ClinicName"].ToString()! : "";
						Clinic? clinic=listClinics.Find(x => x.ClinicNum!=0 && clinicName==x.Abbr+(x.IsHidden ? "(hidden)" : ""));
						Provider? provider=Providers.GetFirstOrDefault(x => row["ProvName"].ToString()==x.LName+", "+x.FName);
						List<object?> listValues=new List<object?> { type,PIn.Date(row["CalendarDate"].ToString()) };
						if(PrefC.HasClinicsEnabled) {
							listValues.Add(clinic?.ClinicNum);
						}
						string procCode=row["ProcCode"].ToString()!;
						listValues.AddRange(new object?[] { PIn.Long(row["PatNum"].ToString()),row["PatName"].ToString(),procCode=="" ? null : (object)1L,procCode=="" ? null : procCode,provider?.ProvNum });
						listValues.AddRange(new[] { "UCR","OrigEstWO","EstVsActualWO","Adjustment","NPR" }.Select(x => (object?)Money(row,x)));
						tableEntries.Add(listValues.ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { tableEntries });
				default:
					throw new AssertFailedException(report);
			}
			JsonObject MakeDaily() {
				bool isClinicInfo=PrefC.HasClinicsEnabled && GetOption(reportRunRequest,"ClinicInfo",PrefC.GetBool(PrefName.ReportPandIhasClinicInfo));
				ReportStandInTable table=new ReportStandInTable("Transactions",isClinicInfo ? "ClinicNum" : "",
					new[] { "Date:Date","PatNum:Patient","Patient:Text","Type:Text","Description:Text","ProvNum:Provider" }.Concat(isClinicInfo ? new[] { "ClinicNum:Clinic" } : new string[0])
					.Concat(new[] { "Production:Money:Sum","Adjustment:Money:Sum" }).Concat(arrayWriteOffs).Concat(new[] { "PatientIncome:Money:Sum","InsuranceIncome:Money:Sum" }).ToArray());
				decimal totalProduction=0;
				decimal totalIncome=0;
				foreach(DataRow row in RpProdInc.GetDailyData(dateFrom,dateTo,listProvs,listClinics,isAllProvs,isAllClinics,false,isClinicInfo,isUnearned,writeoffType).Tables["DailyProd"]!.Rows) {
					string description=row["Description"].ToString()!;
					List<object?> listValues=new List<object?> { PIn.Date(row["Date"].ToString()),null,row["Name"].ToString(),Money(row,"Pt Income")!=0 ? "PatientPayment" : "Procedure",
						description=="" ? null : description,ProvNumOf(row["Provider"].ToString()!) };
					if(isClinicInfo) {
						listValues.Add(ClinicNumOf(PIn.Long(row["ClinicNum"].ToString())));
					}
					listValues.AddRange(new object?[] { Money(row,"Production"),Money(row,"Adjust") });
					listValues.AddRange(WriteOffs(row));
					listValues.AddRange(new object?[] { Money(row,"Pt Income"),Money(row,"Ins Income") });
					table.Add(listValues.ToArray());
					totalProduction+=Money(row,"Production")+Money(row,"Adjust")+WriteOffs(row).Sum(x => (decimal)x!);
					totalIncome+=Money(row,"Pt Income")+Money(row,"Ins Income");
				}
				JsonObject jsonObject=ReportStandIn.MakeRun(report,new[] { table });
				ReportStandIn.AddTotal(jsonObject,"TotalProduction",totalProduction);
				ReportStandIn.AddTotal(jsonObject,"TotalIncome",totalIncome);
				return jsonObject;
			}
		}
		#endregion The stand-in

		private static Action<Form> ChooseProdInc(string radioView,string radioWriteOffs,bool isClinicInfo,bool isBreakdown,bool isUnearned,DateTime dateFrom,DateTime dateTo) {
			return form => {
				WindowRig.Get<RadioButton>(form,radioView).Checked=true;
				WindowRig.Get<RadioButton>(form,radioWriteOffs).Checked=true;
				Check(form,"checkUnearned",isUnearned);
				if(PrefC.HasClinicsEnabled) {
					Check(form,"checkClinicInfo",isClinicInfo);
					Check(form,"checkClinicBreakdown",isBreakdown);
				}
				WindowRig.Get<Control>(form,"textDateFrom").Text=dateFrom.ToShortDateString();
				WindowRig.Get<Control>(form,"textDateTo").Text=dateTo.ToShortDateString();
			};
		}

		#region Production and Income
		[TestMethod]
		public void Daily_ThePageAndTheFile_AreTheSame() {
			foreach((string radio,bool isClinicInfo,bool isBreakdown,bool isUnearned) in new[] { ("radioWriteoffBoth",true,true,true),("radioWriteoffPay",true,false,false),("radioWriteoffProc",false,false,true) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProductionIncome",() => new FormRpProdInc(),
					ChooseProdInc("radioDaily",radio,isClinicInfo,isBreakdown,isUnearned,DATE,DATE.AddDays(20)));
				AssertEachSeesTheirs(listAnswers);
				string writeOffsBy=radio=="radioWriteoffBoth" ? "ClaimPayDate" : radio=="radioWriteoffPay" ? "InsPayDate" : "ProcDate";
				Assert.AreEqual("{\"View\":\"Daily\",\"WriteOffsBy\":\""+writeOffsBy+"\",\"IncludeUnearned\":"+(isUnearned ? "true" : "false")+",\"ClinicInfo\":"+(isClinicInfo ? "true" : "false")+"}",
					GetOptions(listAnswers[0].reportRunRequest));
				if(isClinicInfo) {
					StringAssert.Contains(listAnswers[2].file,_clinicMain.Description);
					Assert.IsFalse(listAnswers[2].file.Contains(_clinicOther.Description));
				}
			}
		}

		[TestMethod]
		public void MonthlyAnnualAndByProvider_ThePageAndTheFile_AreTheSame() {
			foreach((string radioView,string view,DateTime dateTo) in new[] { ("radioMonthly","Monthly",DATE.AddDays(28)),("radioAnnual","Annual",new DateTime(2004,12,31)),("radioProvider","Provider",DATE.AddDays(28)) }) {
				foreach((string radio,bool isBreakdown,bool isUnearned) in new[] { ("radioWriteoffBoth",true,true),("radioWriteoffPay",false,false),("radioWriteoffProc",true,false) }) {
					List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProductionIncome",() => new FormRpProdInc(),
						ChooseProdInc(radioView,radio,isBreakdown,isBreakdown,isUnearned,DATE,dateTo));
					AssertEachSeesTheirs(listAnswers);
					string options=GetOptions(listAnswers[0].reportRunRequest);
					StringAssert.StartsWith(options,"{\"View\":\""+view+"\",");
					StringAssert.EndsWith(options,"\"ByClinic\":"+(isBreakdown ? "true" : "false")+"}");
				}
			}
		}

		[TestMethod]
		public void ProductionAndIncome_WithoutClinics_AsksNothingAboutThem() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			foreach(string radioView in new[] { "radioDaily","radioMonthly","radioAnnual","radioProvider" }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProductionIncome",() => new FormRpProdInc(),
					ChooseProdInc(radioView,"radioWriteoffBoth",false,false,true,DATE,DATE.AddDays(28)));
				Assert.IsNull(listAnswers[0].reportRunRequest.ClinicNums);
				Assert.IsFalse(GetOptions(listAnswers[0].reportRunRequest).Contains("Clinic"));
			}
		}

		///<summary>Today, Yesterday, This Month, Last Month and This Year run at once and ask for the view and its days alone: who may open only these may choose nothing else.</summary>
		[TestMethod]
		public void TheEntriesOfTheMenu_AskForTheirDaysAlone() {
			foreach((string view,DateTime dateTo) in new[] { ("Daily",DATE),("Monthly",new DateTime(2004,3,31)),("Annual",new DateTime(2004,12,31)) }) {
				foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
					Security.CurUser=userod;
					(ReportRunRequest reportRunRequest,string file)=Compare("ProductionIncome",() => {
						using FormRpProdInc formRpProdInc=new FormRpProdInc { DailyMonthlyAnnual=view,DateStart=view=="Annual" ? new DateTime(2004,1,1) : view=="Monthly" ? new DateTime(2004,3,1) : DATE,DateEnd=dateTo };
						WindowRig.Call(formRpProdInc,"FormProduction_Load");
					});
					Assert.AreEqual("{\"View\":\""+view+"\"}",GetOptions(reportRunRequest));
					Assert.IsNull(reportRunRequest.ProvNums);
					Assert.IsNull(reportRunRequest.ClinicNums);
				}
			}
		}

		[TestMethod]
		public void OneClinicAndOneProvider_AreAsked() {
			(ReportRunRequest reportRunRequest,string file)=Compare("ProductionIncome",() => {
				using Form form=new FormRpProdInc();
				WindowRig.Call(form,"FormProduction_Load");
				ChooseProdInc("radioDaily","radioWriteoffBoth",true,true,true,DATE,DATE.AddDays(20))(form);
				Check(form,"checkAllProv",false);
				OpenPmsDental.UI.ListBox listProv=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listProv");
				listProv.ClearSelected();
				listProv.SetSelected(WindowRig.Get<List<Provider>>(form,"_listFilteredProviders").FindIndex(x => x.ProvNum==_provNumOther));
				Check(form,"checkAllClin",false);
				OpenPmsDental.UI.ListBox listClin=WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listClin");
				listClin.ClearSelected();
				listClin.SetSelected(0);//Unassigned
				WindowRig.Call(form,"butOK_Click");
			});
			CollectionAssert.AreEqual(new[] { _provNumOther },reportRunRequest.ProvNums);
			CollectionAssert.AreEqual(new[] { 0L },reportRunRequest.ClinicNums);
		}

		///<summary>An answer without a column that the page needs is told, and no page opens.</summary>
		[TestMethod]
		public void AnAnswerWithoutAColumn_IsTold() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			foreach((Func<Form> funcNew,string load,Action<Form> actionChoose) in new (Func<Form>,string,Action<Form>)[] {
				(() => new FormRpProdInc(),"FormProduction_Load",x => Check(x,"checkAllProv")),
				(() => new FormRpProviderPayroll(),"FormProduction_Load",x => Check(x,"checkAllProv")),
				(() => new FormRpNetProdDetail(),"FormProduction_Load",x => Check(x,"checkAllProv")),
				(() => new FormRpProdGoal(),"FormRpProdGoal_Load",x => Check(x,"checkAllProv")),
			}) {
				ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => ReportStandIn.ToRun(ReportStandIn.MakeRun(report,new[] { "Transactions","Days","DaysByClinic","Entries" }
					.Select(x => new ReportStandInTable(x,x=="DaysByClinic" || x=="Transactions" ? "ClinicNum" : "","ClinicNum:Clinic").Add(new object?[] { null }))));
				(string file,string pages,string title)=RunWindow(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					Check(form,"checkAllClin");
					actionChoose(form);
					WindowRig.Call(form,"butOK_Click");
				});
				Assert.AreEqual("",pages);
				Assert.AreNotEqual("",title,"It is said.");
			}
		}

		///<summary>Two procedures, each in a clinic that is gone: they were in the totals, and in no table by clinic. In the day they were left out altogether.</summary>
		[TestMethod]
		public void WhatWasDoneInClinicsThatAreGone_HasATableOfItsOwnForEach() {
			Patient patient=PatientT.CreatePatient(lName:"Goneclinic");
			foreach((long clinicNum,double fee) in new[] { (987654321L,43.21),(987654322L,21.43) }) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7613",ProcStat.C,"",fee,DATE,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			foreach(string radioView in new[] { "radioDaily","radioMonthly","radioAnnual","radioProvider" }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProductionIncome",() => new FormRpProdInc(),
					ChooseProdInc(radioView,"radioWriteoffBoth",true,true,true,DATE,DATE.AddDays(28)));
				foreach(string fee in new[] { "43.21","21.43" }) {
					StringAssert.Contains(listAnswers[0].file,fee,radioView);
					Assert.IsFalse(listAnswers[2].file.Contains(fee),radioView+", limited to other clinics");
				}
				if(radioView=="radioDaily") {
					Assert.AreEqual(2,listAnswers[0].file.Split('\n').Count(x => x.Contains("Goneclinic") && x.Contains("\tUnassigned\t")));
				}
			}
			Security.CurUser=_userodWas!;
			StringAssert.Contains(CompareGoal("radioWriteoffClaim",true).file,"43.21");
			//Each table by clinic adds up to the totals
			List<Clinic> listClinics=Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned");
			List<Provider> listProvs=Providers.GetListReports();
			foreach((string view,DataSet dataSet) in new[] {
				("Monthly",RpProdInc.GetMonthlyData(DATE,DATE.AddDays(28),listProvs,listClinics,true,true,true,false,true)),
				("Annual",RpProdInc.GetAnnualData(DATE,DATE.AddDays(28),listProvs,listClinics,true,true,true,false,true)),
				("Provider",RpProdInc.GetProviderDataForClinics(DATE,DATE.AddDays(28),listProvs,listClinics,true,true,true,PPOWriteoffDateCalc.InsPayDate)),
				("Goal",RpProdGoal.GetData(DATE,DATE.AddDays(28),listProvs,listClinics,true,true,PPOWriteoffDateCalc.InsPayDate)) })
			{
				Assert.AreEqual(dataSet.Tables["Total"]!.Select().Sum(x => Money(x,"Production")),dataSet.Tables["Clinic"]!.Select().Sum(x => Money(x,"Production")),view);
				CollectionAssert.AreEqual(new[] { "987654321","987654322" },
					dataSet.Tables["Clinic"]!.Select().Where(x => x["Clinic"].ToString()=="Unassigned" && x["ClinicNum"].ToString()!="0").Select(x => x["ClinicNum"].ToString()).Distinct().ToArray(),view);
			}
		}

		///<summary>A hidden clinic without a description made " (hidden)" of what has no clinic. And rows of the same patient and day came in the order of the query.</summary>
		[TestMethod]
		public void Daily_NoClinicIsUnassigned_AndTheOrderIsAlwaysTheSame() {
			DataCore.NonQ("UPDATE clinic SET Description='' WHERE ClinicNum="+POut.Long(_clinicHidden.ClinicNum));
			Clinics.RefreshCache();
			Patient patient=PatientT.CreatePatient(lName:"Tie");
			foreach(string descript in new[] { "Second","First" }) {
				ProcedureCode procedureCode=ProcedureCodeT.CreateProcCode("Z761"+descript[0]);
				DataCore.NonQ("UPDATE procedurecode SET Descript='"+descript+"' WHERE CodeNum="+POut.Long(procedureCode.CodeNum));
				Procedure procedure=ProcedureT.CreateProcedure(patient,procedureCode.ProcCode,ProcStat.C,"",10,DATE,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			DataTable table=RpProdInc.GetDailyData(DATE,DATE,Providers.GetListReports(),Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned"),true,true,true,true,true,PPOWriteoffDateCalc.ProcDate).Tables["DailyProd"]!;
			CollectionAssert.AreEqual(new[] { "First Unassigned Unassigned","Second Unassigned Unassigned" },
				table.Select().Where(x => x["Name"].ToString()!.StartsWith("Tie,",StringComparison.Ordinal)).Select(x => x["Description"]+" "+x["Clinic"]+" "+x["ClinicSplit"]).ToArray());
		}

		///<summary>As every list of the database: the apostrophe was passed over, and the comma after the last name counted.</summary>
		[TestMethod]
		public void Daily_TheNamesStandAsTheDatabaseSortsThem() {
			DateTime date=DATE.AddYears(-2);
			foreach(string lName in new[] { "Smith Lee","Oates","Smith","O'Brien" }) {
				Procedure procedure=ProcedureT.CreateProcedure(PatientT.CreatePatient(lName:lName,fName:"Ann"),"Z7615",ProcStat.C,"",10,date,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			DataTable table=RpProdInc.GetDailyData(date,date,Providers.GetListReports(),Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned"),true,true,true,true,true,PPOWriteoffDateCalc.ProcDate).Tables["DailyProd"]!;
			Assert.AreEqual("O'Brien, Oates, Smith, Smith Lee",string.Join(", ",table.Select().Select(x => x["Name"].ToString()!.Split(',')[0])));
			CollectionAssert.IsSubsetOf(new[] { "LName","FName","PatNum","Type","ProvNum" }.Intersect(table.Columns.Cast<DataColumn>().Select(x => x.ColumnName)).ToArray(),new string[0],"Not in the export.");
		}

		///<summary>10.005 and 16.06 added in the database are 26.064999999999998: the report said 26.06.</summary>
		[TestMethod]
		public void AnAmountThatEndsInHalfACent_IsNotRoundedDownInASum() {
			DateTime date=DATE.AddYears(-1);
			Patient patient=PatientT.CreatePatient(lName:"Half");
			foreach(string fee in new[] { "10.005","16.06" }) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7614",ProcStat.C,"",1,date,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET ProcFee="+fee+",ClinicNum=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			List<Clinic> listClinics=Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned");
			List<Provider> listProvs=Providers.GetListReports();
			foreach((string view,DataSet dataSet) in new[] {
				("Monthly",RpProdInc.GetMonthlyData(date,date,listProvs,listClinics,true,true,true,false,true)),
				("Annual",RpProdInc.GetAnnualData(date,date,listProvs,listClinics,true,true,true,false,true)),
				("Provider",RpProdInc.GetProviderDataForClinics(date,date,listProvs,listClinics,true,true,true,PPOWriteoffDateCalc.InsPayDate)),
				("Goal",RpProdGoal.GetData(date,date,listProvs,listClinics,true,true,PPOWriteoffDateCalc.InsPayDate)) })
			{
				foreach(string table in new[] { "Total","Clinic" }) {
					Assert.AreEqual(26.07m,Math.Round(dataSet.Tables[table]!.Select().Sum(x => Money(x,"Production")),2,MidpointRounding.AwayFromZero),view+", "+table);
				}
			}
		}

		///<summary>Three days of 10.005 are 30.02 in a month, as in the year, not three times 10.01.</summary>
		[TestMethod]
		public void TheSumOfTheDays_AddsWhatIsStored_AndIsRoundedOnce() {
			DateTime date=DATE.AddYears(-3);
			Patient patient=PatientT.CreatePatient(lName:"Half");
			for(int i=0;i<3;i++) {
				Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7614",ProcStat.C,"",1,date.AddDays(i),provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
				DataCore.NonQ("UPDATE procedurelog SET ProcFee=10.005,ClinicNum=0 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			}
			foreach(string radioView in new[] { "radioDaily","radioMonthly","radioAnnual","radioProvider" }) {
				string file=CompareAsEachUser("ProductionIncome",() => new FormRpProdInc(),ChooseProdInc(radioView,"radioWriteoffPay",true,true,true,date,date.AddDays(20)))[0].file;
				StringAssert.Contains(file,"30.02",radioView);
				Assert.IsFalse(file.Contains("30.03"),radioView+": "+file);
			}
			Security.CurUser=_userodWas!;
			Assert.AreEqual(30.015m,RpProdGoal.GetData(date,date.AddDays(20),Providers.GetListReports(),Clinics.GetClinicsOfAll(Security.CurUser,"Unassigned"),true,true,PPOWriteoffDateCalc.InsPayDate).Tables["Total"]!
				.Select().Sum(x => Money(x,"Production")));
		}
		#endregion Production and Income

		#region Payroll and net production
		private static Action<Form> ChooseDays(string radio) {
			return form => {
				WindowRig.Get<RadioButton>(form,radio).Checked=true;
				WindowRig.Get<DateTimePicker>(form,"dtPickerFrom").Value=DATE;
				WindowRig.Get<DateTimePicker>(form,"dtPickerTo").Value=DATE.AddDays(28);
			};
		}

		[TestMethod]
		public void ProviderPayroll_ThePageAndTheFile_AreTheSame() {
			foreach(bool isDetailed in new[] { false,true }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProviderPayroll",() => new FormRpProviderPayroll(isDetailed),
					ChooseDays(isDetailed ? "radioDetailedReport" : "radioSimpleReport"));
				AssertEachSeesTheirs(listAnswers);
				Assert.AreEqual("{\"IsDetailed\":"+(isDetailed ? "true" : "false")+"}",GetOptions(listAnswers[0].reportRunRequest));
				StringAssert.Contains(listAnswers[0].file,"\tUCR Production\t");
			}
		}

		[TestMethod]
		public void NetProductionDetail_ThePageAndTheFile_AreTheSame() {
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("NetProductionDetail",() => new FormRpNetProdDetail(),ChooseDays("radioTransactionalHistorical"));
			AssertEachSeesTheirs(listAnswers);
			foreach(string text in new[] { "Claim Received\t","Procedure Completed\t","Prod Adjustment\t","\tUnassigned\t","\t"+_clinicHidden.Abbr+"(hidden)\t","\tUCR\t" }) {
				StringAssert.Contains(listAnswers[0].file,text);
			}
			StringAssert.Contains(listAnswers[0].file,"\tClinic\t");
			//Without clinics no column of them, also where the rows still have their old clinic
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			string file=CompareAsEachUser("NetProductionDetail",() => new FormRpNetProdDetail(),ChooseDays("radioTransactionalHistorical"))[0].file;
			Assert.IsFalse(file.Contains("Clinic") || file.Contains(_clinicHidden.Abbr),file);
		}

		///<summary>With all clinics it was left out, and its production with it.</summary>
		[TestMethod]
		public void NetProductionDetail_WhatWasDoneInAClinicThatIsGone_IsInIt() {
			Patient patient=PatientT.CreatePatient(lName:"Goneclinic");
			Procedure procedure=ProcedureT.CreateProcedure(patient,"Z7612",ProcStat.C,"",43.21,DATE,provNum:PrefC.GetLong(PrefName.PracticeDefaultProv));
			DataCore.NonQ("UPDATE procedurelog SET ClinicNum=987654321,DateComplete="+POut.Date(DATE)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("NetProductionDetail",() => new FormRpNetProdDetail(),ChooseDays("radioTransactionalHistorical"));
			string line=listAnswers[0].file.Split('\n').Single(x => x.Contains("Goneclinic"));//the first user isn't limited to clinics
			StringAssert.Contains(line,"\tUnassigned\t");
			StringAssert.Contains(line,"43.21");
			Assert.IsFalse(listAnswers[2].file.Contains("Goneclinic"),"The third is.");
		}
		#endregion Payroll and net production

		#region Monthly Production Goal
		private (ReportRunRequest reportRunRequest,string file) CompareGoal(string radioWriteOffs,bool isBreakdown) {
			return Compare("MonthlyProductionGoal",() => OpenGoal(radioWriteOffs,isBreakdown));
		}

		private void OpenGoal(string radioWriteOffs,bool isBreakdown) {
			using Form form=new FormRpProdGoal();
			WindowRig.Call(form,"FormRpProdGoal_Load");
			if(Security.CurUser!=_userodOwn) {
				Check(form,"checkAllProv");
			}
			if(PrefC.HasClinicsEnabled) {
				Check(form,"checkAllClin");
				Check(form,"checkClinicBreakdown",isBreakdown);
			}
			WindowRig.Get<RadioButton>(form,radioWriteOffs).Checked=true;
			WindowRig.Get<Control>(form,"textDateFrom").Text=DATE.ToShortDateString();
			WindowRig.Get<Control>(form,"textDateTo").Text=DATE.AddDays(28).ToShortDateString();
			WindowRig.Call(form,"butOK_Click");
		}

		[TestMethod]
		public void MonthlyProductionGoal_ThePageAndTheFile_AreTheSame() {
			foreach((string radio,bool isBreakdown) in new[] { ("radioWriteoffClaim",true),("radioWriteoffPay",false) }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=new List<(ReportRunRequest,string)>();
				foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
					Security.CurUser=userod;
					listAnswers.Add(CompareGoal(radio,isBreakdown));
				}
				AssertEachSeesTheirs(listAnswers);
				StringAssert.Contains(listAnswers[0].file,"\t675.00\t","Four and a half hours at 150.");
			}
		}

		///<summary>A provider in two clinics at the same time: the same words, and no page.</summary>
		[TestMethod]
		public void MonthlyProductionGoal_AClashOfSchedules_IsSaidTheSame() {
			Operatory operatory=OperatoryT.CreateOperatory(Unique("op"),Unique("op"),_provNumOther,0,_clinicOther.ClinicNum);
			Operatories.RefreshCache();
			ScheduleT.CreateSchedule(DATE.AddDays(1),TimeSpan.FromHours(11),TimeSpan.FromHours(15),ScheduleType.Provider,provNum:_provNumOther,listOpNums:new List<long> { operatory.OperatoryNum });
			string Say() {
				string text="";
				WindowRig.Run(() => OpenGoal("radioWriteoffClaim",true),formOpen => {
					Assert.IsFalse(formOpen is FormReportComplex);
					if(formOpen is CodeBase.MsgBoxCopyPaste) {
						text=string.Join("\r\n",formOpen.Controls.Cast<Control>().Select(x => x.Text).Where(x => x.Contains("Conflicts:")));
					}
					return false;
				});
				return text;
			}
			string textDb=Say();
			StringAssert.Contains(textDb,Providers.GetAbbr(_provNumOther)+" "+DATE.AddDays(1).ToShortDateString()+" ");
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => ReportStandIn.ToRun(StandIn(report,reportRunRequest));
			Assert.AreEqual(textDb,Say());
		}
		#endregion Monthly Production Goal
	}
}
