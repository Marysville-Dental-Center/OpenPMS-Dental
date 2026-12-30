// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md, section 12): the graphic reports have the same points through the OpenPMS API as from the database: each of the ten sources, with a period and without,
// for a user who sees everything, one who sees their own provider only and one who is limited to clinics. The API's answers are made by StandIn from the program's own query for what the question asks.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Threading;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ReportsArea;
using OpenPmsDentalGraph.Cache;
using OpenPmsTestsShared;
using UnitTestsCore;
using Adjustment=OpenPmsDentalBusiness.Adjustment;
using ApiException=OpenPmsDentalBusiness.Api.ApiException;
using ApiRouting=OpenPmsDentalBusiness.Api.ApiRouting;
using ReportRunRequest=OpenPmsDentalBusiness.Api.ReportRunRequest;

namespace BPROCTests {
	[TestClass]
	public class ReportsByApiGraphsDbTests:ReportsByApiDbTestsBase {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private List<long> _listClinicNumsWas=new List<long>();
		private bool _useProvFilterWas;
		private long _provNumWas;

		[TestInitialize]
		public void RememberFilter() {
			_listClinicNumsWas=DashboardCache.ListClinicNums;
			_useProvFilterWas=DashboardCache.UseProvFilter;
			_provNumWas=DashboardCache.ProvNum;
		}

		[TestCleanup]
		public void RestoreFilter() {
			DashboardCache.ListClinicNums=_listClinicNumsWas;
			DashboardCache.UseProvFilter=_useProvFilterWas;
			DashboardCache.ProvNum=_provNumWas;
		}

		///<summary>By the report: the cache, and the program's columns for the day, what else the report has, and how each of these is made of the row.</summary>
		private static readonly Dictionary<string,(Func<object> funcNew,string date,string[] columns,Func<DataRow,object?>[] arrayValues)> _dictGraphs
			=new Dictionary<string,(Func<object>,string,string[],Func<DataRow,object?>[])> {
			["Graph.Adjustments"]=(() => new DashboardCacheAdjustment(),"AdjDate",new[] { "Amount:Money:Sum" },new Func<DataRow,object?>[] { x => Money(x,"AdjTotal") }),
			["Graph.BrokenAdjustments"]=(() => new DashboardCacheBrokenAdj(),"AdjDate",new[] { "AdjType:Definition","Amount:Money:Sum","Count:Count:Sum" },
				new Func<DataRow,object?>[] { x => Num(x,"AdjType"),x => Money(x,"AdjAmt"),x => Num(x,"AdjCount") }),
			["Graph.BrokenAppointments"]=(() => new DashboardCacheBrokenAppt(),"ApptDate",new[] { "Count:Count:Sum" },new Func<DataRow,object?>[] { x => Num(x,"ApptCount") }),
			["Graph.BrokenProcs"]=(() => new DashboardCacheBrokenProcedure(),"ProcDate",new[] { "ProcCode:Text","Amount:Money:Sum","Count:Count:Sum" },
				new Func<DataRow,object?>[] { x => x["ProcCode"].ToString(),x => Money(x,"ProcFee"),x => Num(x,"ProcCount") }),
			["Graph.InsurancePayments"]=(() => new DashboardCacheClaimPayment(),"DateCP",new[] { "Amount:Money:Sum" },new Func<DataRow,object?>[] { x => Money(x,"GrossIncome") }),
			["Graph.CompletedProcs"]=(() => new DashboardCacheCompletedProc(),"ProcDate",new[] { "Amount:Money:Sum","Count:Count:Sum" },new Func<DataRow,object?>[] { x => Money(x,"GrossProd"),x => Num(x,"ProcCount") }),
			["Graph.NewPatients"]=(() => new DashboardCacheNewPatient(),"FirstProc",new[] { "Count:Count:Sum" },new Func<DataRow,object?>[] { x => 1L }),
			["Graph.PatientPayments"]=(() => new DashboardCachePaySplit(),"DatePay",new[] { "Amount:Money:Sum" },new Func<DataRow,object?>[] { x => Money(x,"GrossSplit") }),
			["Graph.WriteOffs"]=(() => new DashboardCacheWriteoff(),"ProcDate",new[] { "IsCapitation:YesNo","Amount:Money:Sum" },
				new Func<DataRow,object?>[] { x => x["IsCap"].ToString()=="1",x => -Money(x,"WriteOffs") }),
		};

		private static long Num(DataRow row,string column) {
			return PIn.Long(row[column].ToString());
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			DateTime dateFrom=reportRunRequest.DateFrom!.Value.ToDateTime(default);
			DateTime dateTo=reportRunRequest.DateTo!.Value.ToDateTime(default);
			Assert.IsNull(reportRunRequest.ClinicNums,"The clinics are the user's.");
			if(report=="Graph.AccountsReceivable") {
				ReportStandInTable tableMonths=new ReportStandInTable("Months","","Date:Date","Balance:Money","InsEst:Money");
				foreach(DashboardAR dashboardAR in DashboardQueries.GetAR(dateFrom,dateTo,new List<DashboardAR>()).SkipWhile(x => x.BalTotal==0)) {//the answer begins with the first entry
					tableMonths.Add(dashboardAR.DateCalc,(decimal)dashboardAR.BalTotal,(decimal)dashboardAR.InsEst);
				}
				return ReportStandIn.MakeRun(report,new[] { tableMonths });
			}
			(Func<object> funcNew,string date,string[] columns,Func<DataRow,object?>[] arrayValues)=_dictGraphs[report];
			DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=dateFrom,DateTo=dateTo,UseProvFilter=reportRunRequest.ProvNums!=null,ProvNum=reportRunRequest.ProvNums?.Single()??0 };
			object cache=funcNew();
			string command=(string)cache.GetType().GetMethod("GetCommand",FLAGS)!.Invoke(cache,new object[] { dashboardFilter })!;
			ReportStandInTable reportStandInTable=new ReportStandInTable("Days","",new[] { "Date:Date","ProvNum:Provider","ClinicNum:Clinic" }.Concat(columns).ToArray());
			foreach(DataRow row in DataCore.GetTable(command).Rows) {
				long provNum=Num(row,"ProvNum");
				long clinicNum=Num(row,"ClinicNum");
				reportStandInTable.Add(new object?[] { PIn.Date(row[date].ToString()),provNum==0 ? null : (object)provNum,clinicNum==0 ? null : (object)clinicNum }.Concat(arrayValues.Select(x => x(row))).ToArray());
			}
			return ReportStandIn.MakeRun(report,new[] { reportStandInTable });
		}

		///<summary>What the graph gets, a line for each point.</summary>
		private static List<string> GetPoints(object cache,DashboardFilter dashboardFilter) {
			IList listPoints;
			try {
				listPoints=(IList)cache.GetType().GetMethod("GetCache",FLAGS)!.Invoke(cache,new object[] { dashboardFilter })!;
			}
			catch(TargetInvocationException ex) when(ex.InnerException!=null) {
				throw ex.InnerException;
			}
			return listPoints.Cast<object>().Select(x => string.Join("|",x.GetType().GetFields().OrderBy(y => y.Name,StringComparer.Ordinal).Select(y => y.Name+"="+(y.GetValue(x) is double number ? number.ToString("n4") : y.GetValue(x)))))
				.OrderBy(x => x,StringComparer.Ordinal).ToList();
		}

		private void SetUser(Userod userod) {
			Security.CurUser=userod;
			DashboardCache.UseProvFilter=userod==_userodOwn;
			DashboardCache.ProvNum=userod.ProvNum;
			DashboardCache.ListClinicNums=Clinics.GetClinicNumsOfAll(userod);
		}

		private void MakeBroken() {
			long adjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Broken "),"+").DefNum;
			int day=0;
			foreach((long provNum,long clinicNum) in new[] { (_provNumOwn,_clinicMain.ClinicNum),(_provNumOther,_clinicOther.ClinicNum),(_provNumOwn,0L) }) {
				day++;
				Patient patient=PatientT.CreatePatient();
				Procedure procedure=ProcedureT.CreateProcedure(patient,day==1 ? "D9986" : "D9987",ProcStat.C,"",25,DATE.AddDays(day),provNum:provNum);
				DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(clinicNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				Adjustments.Insert(new Adjustment { PatNum=patient.PatNum,AdjType=adjType,AdjAmt=30.5,AdjDate=DATE.AddDays(day),ProcDate=DATE.AddDays(day),ProvNum=provNum,ClinicNum=clinicNum });
				AppointmentT.CreateAppointment(patient.PatNum,DATE.AddDays(day).AddHours(9),0,provNum,clinicNum:clinicNum,aptStatus:ApptStatus.Broken);
			}
			Procedure procedureOther=ProcedureT.CreateProcedure(PatientT.CreatePatient(),"D0150",ProcStat.C,"",45,DATE,provNum:_provNumOwn);//a new patient of the clinic that the limited user does not see
			DataCore.NonQ("UPDATE procedurelog SET ClinicNum="+POut.Long(_clinicOther.ClinicNum)+" WHERE ProcNum="+POut.Long(procedureOther.ProcNum));
			DataCore.NonQ("UPDATE claimproc SET ClaimPaymentNum="+DataCore.GetScalar("SELECT MAX(ClaimPaymentNum) FROM claimpayment")+" WHERE ProvNum="+POut.Long(_provNumOther));
			DataCore.NonQ("UPDATE claimproc SET Status="+(int)ClaimProcStatus.CapComplete+" WHERE ProvNum="+POut.Long(_provNumOwn)+" AND ClinicNum="+POut.Long(_clinicMain.ClinicNum)+" LIMIT 1");
		}

		[TestMethod]
		public void EveryGraphByDay_HasTheSamePoints() {
			MakeBroken();
			foreach(string report in _dictGraphs.Keys) {
				List<int> listCounts=new List<int>();
				foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
					SetUser(userod);
					foreach(bool useDateFilter in new[] { true,false }) {
						string which=report+" "+useDateFilter;
						DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=DATE,DateTo=DATE.AddDays(1),UseDateFilter=useDateFilter };
						ApiRouting.FuncIsReadRoutedOverride=null;
						List<string> listPoints=GetPoints(_dictGraphs[report].funcNew(),dashboardFilter);
						RouteByApi();
						if(report=="Graph.NewPatients") {
							dashboardFilter.UseDateFilter=false;//as Run has it: the first procedure is looked for in the whole history
						}
						CollectionAssert.AreEqual(listPoints,GetPoints(_dictGraphs[report].funcNew(),dashboardFilter),which);
						Assert.AreEqual(report,_listAsked.Single().report);
						Assert.AreEqual(dashboardFilter.UseDateFilter ? DateOnly.FromDateTime(DATE.AddDays(1)) : new DateOnly(2199,12,31),_listAsked[0].reportRunRequest.DateTo);
						CollectionAssert.AreEqual(userod==_userodOwn ? new List<long> { _provNumOwn } : null,_listAsked[0].reportRunRequest.ProvNums);
						if(!useDateFilter) {
							listCounts.Add(listPoints.Count);
						}
					}
				}
				Assert.IsTrue(listCounts[0]>listCounts[1] && listCounts[0]>listCounts[2] && listCounts[1]>0 && listCounts[2]>0,report+" "+string.Join(" ",listCounts));
			}
		}

		///<summary>Someone without a provider who sees only their own has no points, and nothing is asked.</summary>
		[TestMethod]
		public void WithoutAProvider_NothingIsAsked() {
			SetUser(_userodOwn);
			DashboardCache.ProvNum=0;
			RouteByApi();
			Assert.AreEqual(0,GetPoints(new DashboardCacheCompletedProc(),new DashboardFilter()).Count);
			Assert.AreEqual(0,GetPoints(new DashboardCacheAR(),new DashboardFilter()).Count);
			Assert.AreEqual(0,_listAsked.Count);
		}

		[TestMethod]
		public void AccountsReceivable_HasTheSameMonths_AlsoBeforeTheFirstEntry_AndKeepsNone() {
			SetUser(_userodWas!);
			DashboardFilter GetFilter() => new DashboardFilter { DateFrom=DATE.AddMonths(-3),DateTo=DATE.AddMonths(3) };
			DashboardARs.Truncate();
			List<string> listPoints=GetPoints(new DashboardCacheAR(),GetFilter());
			Assert.AreEqual(7,listPoints.Count);
			Assert.AreEqual(3,listPoints.Count(x => x.Contains("BalTotal=0.0000")),string.Join("\r\n",listPoints));
			DashboardARs.Truncate();
			RouteByApi();
			ReportRun_KeepNoMonths();
			string GetText(IEnumerable<string> listTexts) => string.Join("\r\n",listTexts.Select(x => string.Join("|",x.Split('|').Where(y => !y.StartsWith("DashboardARNum=",StringComparison.Ordinal)))).OrderBy(x => x,StringComparer.Ordinal));
			Assert.AreEqual(GetText(listPoints),GetText(GetPoints(new DashboardCacheAR(),GetFilter())));
			Assert.AreEqual("0",DataCore.GetScalar("SELECT COUNT(*) FROM dashboardar"));
			Assert.AreEqual(1,_listAsked.Count);
		}

		///<summary>The stand-in works out the months with the program's own function, which keeps them: they go again before the answer is used.</summary>
		private void ReportRun_KeepNoMonths() {
			Func<string,ReportRunRequest,OpenPmsDentalBusiness.Api.ReportRun> funcAnswer=ReportRuns.FuncAnswerOverride!;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => {
				OpenPmsDentalBusiness.Api.ReportRun reportRun=funcAnswer(report,reportRunRequest);
				DataCore.NonQ("TRUNCATE dashboardar");//not DashboardARs.Truncate: with this report read through the API that asks the service, which keeps the months then
				return reportRun;
			};
		}

		///<summary>What failed is said above its graph alone, and goes when the graph was read.</summary>
		[TestMethod]
		public void AFailure_IsSaidAboveItsGraph() {
			SetUser(_userodWas!);
			RouteByApi();
			Func<string,ReportRunRequest,OpenPmsDentalBusiness.Api.ReportRun> funcAnswer=ReportRuns.FuncAnswerOverride!;
			bool isFailing=true;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => isFailing && report=="Graph.InsurancePayments" ? throw new ApiException("runReport",503,"unavailable","","Example: not now.") : funcAnswer(report,reportRunRequest);
			DashboardFilter dashboardFilter=new DashboardFilter { DateFrom=DATE,DateTo=DATE.AddDays(20) };
			DashboardCache.RefreshCellTypeIfInvalid(DashboardCellType.IncomeGraph,dashboardFilter,waitToReturn:true,invalidateFirst:true);
			DashboardCache.RefreshCellTypeIfInvalid(DashboardCellType.ProductionGraph,dashboardFilter,waitToReturn:true,invalidateFirst:true);
			Assert.AreEqual("Example: not now.",DashboardCache.GetTextError(DashboardCellType.IncomeGraph));
			Assert.AreEqual("",DashboardCache.GetTextError(DashboardCellType.ProductionGraph));
			Assert.IsTrue(DashboardCache.PaySplits.Cache.Count>0,"The other half is there.");
			void AssertLabel(string expected,bool isGraphShown) {
				WindowRig.Run(() => {
					using OpenPmsDentalGraph.GraphQuantityOverTimeFilter graphIncome=new OpenPmsDentalGraph.GraphQuantityOverTimeFilter(DashboardCellType.IncomeGraph);
					WindowRig.Get<OpenPmsDentalGraph.GraphQuantityOverTime>(graphIncome,"graph").GraphTitle="Income";
					graphIncome.GetType().GetMethod("ShowWhyNotRead",FLAGS)!.Invoke(graphIncome,null);
					Assert.AreEqual(expected,graphIncome.Controls["labelNotShown"]?.Text??"");
					Assert.AreEqual(isGraphShown,WindowRig.Get<System.Windows.Forms.SplitContainer>(graphIncome,"splitContainer").Visible);
				});
			}
			AssertLabel("Example: not now.",true);
			var listPaySplits=DashboardCache.PaySplits.Cache.ToList();
			var listClaimPayments=DashboardCache.ClaimPayments.Cache.ToList();
			DashboardCache.PaySplits.Cache.Clear();
			DashboardCache.ClaimPayments.Cache.Clear();
			AssertLabel("Income\r\nExample: not now.",false);//nothing was read before: no empty box
			DashboardCache.PaySplits.Cache.AddRange(listPaySplits);
			DashboardCache.ClaimPayments.Cache.AddRange(listClaimPayments);
			isFailing=false;
			DashboardCache.RefreshCellTypeIfInvalid(DashboardCellType.IncomeGraph,dashboardFilter,waitToReturn:true,invalidateFirst:false);
			Assert.AreEqual("",DashboardCache.GetTextError(DashboardCellType.IncomeGraph));
			Assert.IsTrue(DashboardCache.ClaimPayments.Cache.Count>0);
			AssertLabel("",true);
		}
	}
}
