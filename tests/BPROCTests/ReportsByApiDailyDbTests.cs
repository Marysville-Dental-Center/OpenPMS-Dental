// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): the daily reports show, print and export the same through the OpenPMS API as from the database: Adjustments, Write-offs, Production by Procedure,
// Procedures, Hidden PaySplits, Procedures Overpaid, Incomplete Procedure Notes, Patient Portion Uncollected, Unfinalized Insurance Payments and Routing Slips. Through the windows, with made-up rows; the API's
// answers are made by StandIn from the program's own queries for what the question asks, cut into the tables of the report's definition.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.ReportingComplex;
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
	public class ReportsByApiDailyDbTests:ReportsByApiDbTestsBase {
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;
		private Def _defAdjType=new Def();
		private Def _defHiddenUnearned=new Def();
		private Patient _patient=new Patient();
		private Claim _claim=new Claim();
		private ClaimPayment _claimPayment=new ClaimPayment();
		private string _carrierName="";

		///<summary>What only the daily reports show: prepayments that are hidden from the account, procedures that are paid too much, notes that are not finished, and insurance payments that are not.</summary>
		[TestInitialize]
		public void MakeDailyRows() {
			_defAdjType=DefT.CreateDefinition(DefCat.AdjTypes,Unique("Courtesy "));
			_defHiddenUnearned=DefT.CreateDefinition(DefCat.PaySplitUnearnedType,Unique("Planned "),"X");
			_carrierName=Unique("Sample Dental ");
			Carrier carrier=CarrierT.CreateCarrier(_carrierName);
			Carriers.RefreshCache();
			InsPlan insPlan=InsPlanT.CreateInsPlan(carrier.CarrierNum);
			_patient=PatientT.CreatePatient(lName:Unique("Demoson"),fName:"Drew",middleI:"T");
			InsSub insSub=InsSubT.CreateInsSub(_patient.PatNum,insPlan.PlanNum,"ID-1");
			int day=0;
			foreach((long provNum,long clinicNum) in new[] { (_provNumOwn,_clinicMain.ClinicNum),(_provNumOther,_clinicHidden.ClinicNum),(0L,0L),(_provNumOwn,_clinicOther.ClinicNum) }) {
				DateTime date=DATE.AddDays(day);
				day++;
				Adjustments.Insert(new Adjustment { PatNum=_patient.PatNum,AdjType=_defAdjType.DefNum,AdjAmt=12.5*day,AdjDate=date,ProcDate=date,ProvNum=provNum,ClinicNum=clinicNum,AdjNote="Agreed by telephone" });
				Payment payment=PaymentT.MakePaymentNoSplits(_patient.PatNum,170,date);
				PaySplitT.CreateSplit(clinicNum,_patient.PatNum,payment.PayNum,0,date,0,provNum,40.25,_defHiddenUnearned.DefNum,datePay:date);
				Procedure procedure=ProcedureT.CreateProcedure(_patient,"D2150",ProcStat.C,"14",100,date,provNum:_provNumOwn);
				DataCore.NonQ("UPDATE procedurelog SET Surf='MO',ClinicNum="+POut.Long(clinicNum)+",ProvNum="+POut.Long(provNum==0 ? _provNumOther : provNum)+" WHERE ProcNum="+POut.Long(procedure.ProcNum));
				PaySplitT.CreateSplit(clinicNum,_patient.PatNum,payment.PayNum,0,date,procedure.ProcNum,provNum,100+day,0,datePay:date);
				if(day==2) {//insurance paid too much
					ClaimProc claimProc=ClaimProcT.CreateClaimProc(_patient.PatNum,procedure.ProcNum,insPlan.PlanNum,insSub.InsSubNum,date,cps:ClaimProcStatus.Received,insPayAmt:60);
					DataCore.NonQ("UPDATE claimproc SET InsPayAmt=60,WriteOff=5,ClinicNum="+POut.Long(clinicNum)+" WHERE ClaimProcNum="+POut.Long(claimProc.ClaimProcNum));
				}
				string note=day switch { 1 => "Used \"\" carpules",2 => "Finished",_ => "" };
				if(note!="") {
					ProcNotes.Insert(new ProcNote { PatNum=_patient.PatNum,ProcNum=procedure.ProcNum,UserNum=_userodWas!.UserNum,EntryDateTime=date.AddHours(10),Note=note,Signature="" });
				}
			}
			//Two procedures of a patient on one day: a row of several.
			ProcedureT.CreateProcedure(_patient,"D1110",ProcStat.C,"",80,DATE,provNum:_provNumOwn);
			//Not paid in full, from before the days asked.
			ProcedureT.CreateProcedure(_patient,"D0120",ProcStat.C,"",45.5,DATE.AddDays(-30),provNum:_provNumOwn);
			_claim=new Claim { PatNum=_patient.PatNum,PlanNum=insPlan.PlanNum,InsSubNum=insSub.InsSubNum,ClaimStatus="R",ClaimType="P",DateSent=DATE,DateSentOrig=DATE,DateService=DATE,ClaimFee=100,
				ClinicNum=_clinicMain.ClinicNum };
			Claims.Insert(_claim);
			ClaimProc claimProcOfClaim=ClaimProcT.CreateClaimProc(_patient.PatNum,0,insPlan.PlanNum,insSub.InsSubNum,DATE,cps:ClaimProcStatus.Received);
			DataCore.NonQ("UPDATE claimproc SET ClaimNum="+POut.Long(_claim.ClaimNum)+",InsPayAmt=33.4,DateCP="+POut.Date(DATE.AddDays(9))+",ClinicNum="+POut.Long(_clinicMain.ClinicNum)
				+" WHERE ClaimProcNum="+POut.Long(claimProcOfClaim.ClaimProcNum));
			_claimPayment=ClaimPaymentT.CreateClaimPayment(DATE.AddDays(8),75.25,"EFT-8","","",_carrierName,DATE.AddDays(8),0,0,0,isPartial:true);
			DataCore.NonQ("UPDATE claimpayment SET ClinicNum="+POut.Long(_clinicHidden.ClinicNum)+" WHERE ClaimPaymentNum="+POut.Long(_claimPayment.ClaimPaymentNum));
		}

		#region The stand-in
		private static object? ClinicNumOf(string text,string textHidden="(hidden)") {
			return Clinics.GetDeepCopy().Find(x => text!="" && text==x.Abbr+(x.IsHidden ? textHidden : ""))?.ClinicNum;
		}

		private static object? ProvNumOf(string abbr) {
			return Providers.GetFirstOrDefault(x => abbr!="" && x.Abbr==abbr)?.ProvNum;
		}

		private static object? OrNull(string text) {
			return text=="" ? null : text;
		}

		private static object? OrNull(long num) {
			return num==0 ? null : (object)num;
		}

		private static DateTime Date(DataRow row,string column) {
			return PIn.Date(row[column].ToString());
		}

		private static string[] Columns(params string[] arrayColumns) {
			return arrayColumns.Where(x => PrefC.HasClinicsEnabled || x!="ClinicNum:Clinic").ToArray();
		}

		private static object?[] Values(params object?[] arrayValues) {
			return arrayValues.Where(x => PrefC.HasClinicsEnabled || !(x is ClinicValue)).Select(x => x is ClinicValue clinicValue ? clinicValue.ClinicNum : x).ToArray();
		}

		private sealed class ClinicValue {
			public ClinicValue(object? clinicNum) {
				ClinicNum=clinicNum;
			}

			public object? ClinicNum { get; }
		}

		protected override JsonObject StandIn(string report,ReportRunRequest reportRunRequest) {
			DateTime dateFrom=reportRunRequest.DateFrom?.ToDateTime(default)??DateTime.MinValue;
			DateTime dateTo=reportRunRequest.DateTo?.ToDateTime(default)??DateTime.MinValue;
			List<long> listClinicNums=reportRunRequest.ClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser);
			bool isOwnOnly=new[] { "Adjustments","Writeoffs","Procedures","ProductionByProcedure" }.Contains(report) && !Security.IsAuthorized(EnumPermType.ReportDailyAllProviders,true);
			List<long> listProvNums=reportRunRequest.ProvNums??(isOwnOnly ? new List<long> { Security.CurUser.ProvNum } : new List<long>());
			switch(report) {
				case "Adjustments":
					ReportStandInTable tableAdjustments=new ReportStandInTable("Adjustments","",Columns("Date:Date","Patient:Text","ProvNum:Provider","ClinicNum:Clinic","AdjType:Definition","AdjNote:Text",
						"Amount:Money:Sum"));
					List<long> listAdjTypes=GetOption(reportRunRequest,"AdjTypes",new List<long>());
					foreach(DataRow row in RpAdjSheet.GetAdjTable(dateFrom,dateTo,listProvNums,listClinicNums,listAdjTypes.Select(x => x.ToString()).ToList(),false,PrefC.HasClinicsEnabled).Rows) {
						tableAdjustments.Add(Values(PIn.Date(row[0].ToString()),row[1].ToString(),ProvNumOf(row["Abbr"].ToString()!),
							new ClinicValue(PrefC.HasClinicsEnabled ? ClinicNumOf(row["Clinic"].ToString()!) : null),
							row["ItemName"].ToString()=="" ? null : OrNull(Defs.GetByExactName(DefCat.AdjTypes,row["ItemName"].ToString())),OrNull(row["AdjNote"].ToString()!),Money(row,"AdjAmt")));
					}
					return ReportStandIn.MakeRun(report,new[] { tableAdjustments });
				case "Writeoffs":
					PPOWriteoffDateCalc writeoffType=Enum.Parse<PPOWriteoffDateCalc>(GetOption(reportRunRequest,"WriteOffsBy",""));
					bool isBoth=writeoffType==PPOWriteoffDateCalc.ClaimPayDate;
					ReportStandInTable tableWriteoffs=new ReportStandInTable("Writeoffs","",Columns("Date:Date","Patient:Text","Carriers:Text:List","ProvNum:Provider","ClinicNum:Clinic")
						.Concat(isBoth ? new[] { "WriteOffEstimate:Money:Sum","WriteOffAdjustment:Money:Sum" } : new string[0]).Append("WriteOff:Money:Sum").ToArray());
					foreach(DataRow row in RpWriteoffSheet.GetWriteoffTable(dateFrom,dateTo,listProvNums,listClinicNums,false,PrefC.HasClinicsEnabled,writeoffType).Rows) {
						object?[] arrayValues=Values(PIn.Date(row[0].ToString()),row[1].ToString(),row["CarrierName"].ToString()!.Split(", ",StringSplitOptions.RemoveEmptyEntries),
							ProvNumOf(row["Abbr"].ToString()!),new ClinicValue(PrefC.HasClinicsEnabled ? ClinicNumOf(row["Clinic"].ToString()!) : null));
						tableWriteoffs.Add(arrayValues.Concat(isBoth ? new object?[] { Money(row,"Estimate"),Money(row,"Adjustment") } : new object?[0]).Append(Money(row,"$writeoff")).ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { tableWriteoffs });
				case "ProductionByProcedure":
					ReportStandInTable tableCodes=new ReportStandInTable("Codes","","CategoryDefNum:Definition","ProcCode:Text","Descript:Text","ProcCount:Count:Sum","AverageFee:Money","Fee:Money:Sum");
					foreach(DataRow row in RpProcSheet.GetGroupedTable(dateFrom,dateTo,listProvNums,listClinicNums,reportRunRequest.Text??"",listProvNums.Count==0).Rows) {
						tableCodes.Add(OrNull(Defs.GetByExactName(DefCat.ProcCodeCats,row["ItemName"].ToString())),row["ProcCode"].ToString(),row["Descript"].ToString(),PIn.Long(row[3].ToString()),
							decimal.Parse(row["$AvgFee"].ToString()!,NumberStyles.Number,CultureInfo.InvariantCulture),Money(row,"$TotFee"));
					}
					return ReportStandIn.MakeRun(report,new[] { tableCodes });
				case "Procedures":
					ReportStandInTable tableProcedures=new ReportStandInTable("Procedures","",Columns("Date:Date","PatNum:Patient","Patient:Text","ProcCode:Text","ToothNum:Text","Surf:Text","Descript:Text",
						"ProvNum:Provider","ClinicNum:Clinic","Fee:Money:Sum"));
					foreach(DataRow row in RpProcSheet.GetProceduresTable(dateFrom,dateTo,listProvNums,listClinicNums,reportRunRequest.Text??"",false,listProvNums.Count==0,PrefC.HasClinicsEnabled).Rows) {
						tableProcedures.Add(Values(Date(row,"ProcDate"),PIn.Long(row["PatNum"].ToString()),row["plfname"].ToString(),row["ProcCode"].ToString(),OrNull(row["ToothNum"].ToString()!),
							OrNull(row["Area"].ToString()!),row["Descript"].ToString(),ProvNumOf(row["Abbr"].ToString()!),new ClinicValue(PrefC.HasClinicsEnabled ? ClinicNumOf(row["Clinic"].ToString()!) : null),
							Money(row,"$fee")));
					}
					return ReportStandIn.MakeRun(report,new[] { tableProcedures });
				case "HiddenPaySplits":
					ReportStandInTable tableSplits=new ReportStandInTable("Splits","",Columns("Date:Date","Patient:Text","ProvNum:Provider","ClinicNum:Clinic","ProcCode:Text","Descript:Text","Amount:Money:Sum"));
					foreach(DataRow row in RpHiddenPaySplits.GetReportData(listProvNums,GetOption(reportRunRequest,"UnearnedTypes",new List<long>()),listClinicNums,PrefC.HasClinicsEnabled,dateFrom,dateTo).Rows) {
						tableSplits.Add(Values(Date(row,"DatePay"),row[1].ToString(),ProvNumOf(row["Abbr"].ToString()!),new ClinicValue(PrefC.HasClinicsEnabled ? ClinicNumOf(row["Clinic"].ToString()!) : null),
							OrNull(row["ProcCode"].ToString()!),OrNull(row["Descript"].ToString()!),Money(row,"SplitAmt")));
					}
					return ReportStandIn.MakeRun(report,new[] { tableSplits });
				case "ProcOverpaid":
					ReportStandInTable tableOverpaid=new ReportStandInTable("Procedures","","PatNum:Patient","Patient:Text","Date:Date","ProcCode:Text","ToothNum:Text","ProvNum:Provider","Fee:Money:Sum",
						"InsPaid:Money:Sum","WriteOff:Money:Sum","PatPaid:Money:Sum","Adjustment:Money:Sum","Overpaid:Money:Sum");
					IEnumerable<DataRow> rows=RpProcOverpaid.GetOverPaidProcs(reportRunRequest.PatNums?.Single()??0,listProvNums,listClinicNums,dateFrom,dateTo,
						GetOption(reportRunRequest,"ExcludeWithoutInsurance",false)).Rows.Cast<DataRow>();
					string GetName(DataRow row) => PrefC.GetBool(PrefName.ReportsShowPatNum) ? row["patientName"].ToString()!.Substring(row["PatNum"].ToString()!.Length+1) : row["patientName"].ToString()!;
					foreach(DataRow row in rows.OrderBy(x => Date(x,"ProcDate")).ThenBy(GetName,StringComparer.OrdinalIgnoreCase)) {
						tableOverpaid.Add(PIn.Long(row["PatNum"].ToString()),GetName(row),Date(row,"ProcDate"),row["ProcCode"].ToString(),OrNull(row["ToothNum"].ToString()!),ProvNumOf(row["Abbr"].ToString()!),
							Money(row,"fee"),Money(row,"insPaid"),Money(row,"wo"),Money(row,"ptPaid"),Money(row,"adjAmt"),Money(row,"overPay"));
					}
					return ReportStandIn.MakeRun(report,new[] { tableOverpaid });
				case "IncompleteProcNotes":
					bool isWithoutNote=GetOption(reportRunRequest,"IncludeWithoutNote",false);
					bool isNoNotes=GetOption(reportRunRequest,"IncludeDaysWithoutNotes",false);
					bool isUnsigned=GetOption(reportRunRequest,"IncludeUnsigned",false);
					RpProcNote.ProcNoteGroupBy procNoteGroupBy=GetOption(reportRunRequest,"RowFor","") switch { "Patient" => RpProcNote.ProcNoteGroupBy.Patient,
						"PatientAndDay" => RpProcNote.ProcNoteGroupBy.DateAndPatient,_ => RpProcNote.ProcNoteGroupBy.Procedure };
					ReportStandInTable tableNotes=new ReportStandInTable("Procedures","",new[] { "Date:Date","PatNum:Patient","Patient:Text","ProcCode:Text","Descript:Text","ToothNum:Text","Surf:Text",
						"IsIncomplete:YesNo" }.Concat(isNoNotes || isWithoutNote ? new[] { "HasNoNote:YesNo" } : new string[0]).Concat(isUnsigned ? new[] { "IsUnsigned:YesNo" } : new string[0]).ToArray());
					foreach(DataRow row in RpProcNote.GetData(listProvNums,listClinicNums,dateFrom,dateTo,isNoNotes,isUnsigned,ToothNumberingNomenclature.Universal,procNoteGroupBy,
						GetOption(reportRunRequest,"IncludeExcludedCodes",false),isWithoutNote).Rows)
					{
						bool isOne=row["Descript"].ToString()!="Multiple procedures";
						List<object?> listValues=new List<object?> { Date(row,"ProcDate"),PIn.Long(row["PatNum"].ToString()),row["PatName"].ToString(),isOne ? row["ProcCode"].ToString() : null,
							isOne ? row["Descript"].ToString() : null,OrNull(row["ToothNum"].ToString()!),OrNull(row["Surf"].ToString()!),
							!row.Table.Columns.Contains("Incomplete") || row["Incomplete"].ToString()=="X" };
						if(isNoNotes || isWithoutNote) {
							listValues.Add(row["HasNoNote"].ToString()=="X");
						}
						if(isUnsigned) {
							listValues.Add(row["HasUnsignedNote"].ToString()=="X");
						}
						tableNotes.Add(listValues.ToArray());
					}
					return ReportStandIn.MakeRun(report,new[] { tableNotes });
				case "PatPortionUncollected":
					bool isPriorToo=GetOption(reportRunRequest,"IncludePrior",false);
					DataTable tableUncollected=RpPatPortionUncollected.GetPatUncollected(dateFrom,dateTo,listClinicNums,isPriorToo);
					ReportStandInTable MakeUncollected(string key,string isPrior) {
						ReportStandInTable table=new ReportStandInTable(key,"","Date:Date","PatNum:Patient","Patient:Text","AbbrDesc:Text","Fee:Money:Sum","PatPortion:Money:Sum","Adjustment:Money:Sum",
							"PatPaid:Money:Sum","Uncollected:Money:Sum","PayPlanAmount:Money:Sum");
						foreach(DataRow row in tableUncollected.Rows.Cast<DataRow>().Where(x => x[RpPatPortionUncollected.ColumnIsPrior].ToString()==isPrior)) {
							table.Add(Date(row,"ProcDate"),PIn.Long(row["PatNum"].ToString()),row["Patient"].ToString(),row["AbbrDesc"].ToString(),Money(row,"Fee"),Money(row,"PatPortion"),Money(row,"Adjustment"),
								Money(row,"Payment"),Money(row,"Uncollected"),Money(row,RpPatPortionUncollected.ColumnPayPlan));
						}
						return table;
					}
					return ReportStandIn.MakeRun(report,isPriorToo ? new[] { MakeUncollected("Procedures","0"),MakeUncollected("PriorProcedures","1") } : new[] { MakeUncollected("Procedures","0") });
				case "UnfinalizedInsPay":
					ReportStandInTable tablePayments=new ReportStandInTable("Payments","",Columns("Type:Text","ClaimPaymentNum:ClaimPayment","ClaimNum:Claim","PatCount:Count","PatNum:Patient","Patient:Text",
						"Carrier:Text","ClinicNum:Clinic","Date:Date","DateService:Date","Amount:Money"));
					foreach(RpUnfinalizedInsPay.UnfinalizedInsPay unfinalizedInsPay in RpUnfinalizedInsPay.GetUnfinalizedInsPay(reportRunRequest.Text??"")
						.Where(x => listClinicNums.Count==0 || listClinicNums.Contains(x.ClinicCur.ClinicNum)))
					{
						long patNum=unfinalizedInsPay.PatientCur.PatNum;
						tablePayments.Add(Values(unfinalizedInsPay.Type.ToString(),OrNull(unfinalizedInsPay.ClaimPaymentCur?.ClaimPaymentNum??0),OrNull(unfinalizedInsPay.ClaimCur?.ClaimNum??0),
							(long)unfinalizedInsPay.CountPats,OrNull(patNum),patNum==0 ? null : unfinalizedInsPay.PatientName,unfinalizedInsPay.CarrierCur.CarrierName,
							new ClinicValue(OrNull(unfinalizedInsPay.ClinicCur.ClinicNum)),unfinalizedInsPay.Date,unfinalizedInsPay.DateOfService.Year<1880 ? null : (object)unfinalizedInsPay.DateOfService,
							(decimal)unfinalizedInsPay.Amount));
					}
					return ReportStandIn.MakeRun(report,new[] { tablePayments });
				case "RoutingSlips":
					ReportStandInTable tableAppointments=new ReportStandInTable("Appointments","","AptNum:Appointment");
					foreach(long aptNum in RpRouting.GetRouting(reportRunRequest.AsOf!.Value.ToDateTime(default),listProvNums,listClinicNums)) {
						tableAppointments.Add(aptNum);
					}
					return ReportStandIn.MakeRun(report,new[] { tableAppointments });
				default:
					throw new AssertFailedException(report);
			}
		}
		#endregion The stand-in

		#region Both ways
		private static void ChooseDays(Form form,DateTime dateFrom,DateTime dateTo) {
			foreach((string calendar,DateTime date) in new[] { ("date1",dateFrom),("date2",dateTo) }) {
				object control=WindowRig.Get<object>(form,calendar);
				control.GetType().GetProperty("SelectionStart")!.SetValue(control,date);
			}
		}

		private static void ChooseRange(Form form,string picker,DateTime dateFrom,DateTime dateTo) {
			ODDateRangePicker odDateRangePicker=WindowRig.Get<ODDateRangePicker>(form,picker);
			odDateRangePicker.SetDateTimeFrom(DateTime.MinValue);//so that neither moves the other
			odDateRangePicker.SetDateTimeTo(dateTo);
			odDateRangePicker.SetDateTimeFrom(dateFrom);
		}

		private static string GetShown(Form form,string grid) {
			GridOD gridOD=WindowRig.Get<GridOD>(form,grid);
			return string.Join("|",gridOD.Columns.Select(x => x.Heading))+"\r\n"+string.Join("\r\n",gridOD.ListGridRows.Select(x => string.Join("|",x.Cells.Select(y => y.Text))+" "+x.ColorBackG.Name));
		}

		///<summary>A window with a grid: what it shows after actionChoose and its Refresh, and what its Print prints and exports when it makes a page.</summary>
		private static string Show(Func<Form> funcNew,string load,string grid,Action<Form> actionChoose,string refresh,string print) {
			string shown="";
			List<string> listTexts=WindowRig.Run(() => {
				using Form form=funcNew();
				WindowRig.Call(form,load);
				actionChoose(form);
				WindowRig.Call(form,refresh);
				shown=GetShown(form,grid)+"\r\n";
				if(print!="") {
					WindowRig.Call(form,print);
				}
			},formOpen => {
				if(formOpen is FormReportComplex) {
					(string file,string pages)=ReportPages.PrintSubmitted(WindowRig.Get<ReportComplex>(formOpen,"_myReport"));
					shown+=file+"\r\n"+pages;
				}
				return false;
			});
			Assert.AreEqual(print=="" ? 0 : 1,listTexts.Count(x => !x.Contains("Progress")),"A message, or no page: "+string.Join(" | ",listTexts));
			return shown;
		}

		///<summary>The same from the database and through the API. Gives the last question and what is shown.</summary>
		private (ReportRunRequest reportRunRequest,string shown) CompareShown(string report,Func<string> funcShow) {
			ApiRouting.FuncIsReadRoutedOverride=null;
			string shownDb=funcShow();
			_listAsked.Clear();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(reportAsked,reportRunRequest) => {
				_listAsked.Add((reportAsked,reportRunRequest));
				return ReportStandIn.ToRun(StandIn(reportAsked,reportRunRequest));
			};
			string shownApi=funcShow();
			Assert.AreEqual(shownDb,shownApi);
			Assert.IsTrue(_listAsked.Count>0 && _listAsked.All(x => x.report==report));
			return (_listAsked.Last().reportRunRequest,shownApi);
		}

		private List<(ReportRunRequest reportRunRequest,string shown)> CompareShownAsEachUser(string report,Func<string> funcShow) {
			List<(ReportRunRequest,string)> listAnswers=new List<(ReportRunRequest,string)>();
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				listAnswers.Add(CompareShown(report,funcShow));
			}
			return listAnswers;
		}
		#endregion Both ways

		#region Printed at once
		[TestMethod]
		public void Adjustments_ThePageAndTheFile_AreTheSame() {
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("Adjustments",() => new FormRpAdjSheet(),x => ChooseDays(x,DATE,DATE.AddDays(20)),"FormDailyAdjustment_Load");
			AssertEachSeesTheirs(listAnswers);
			Assert.AreEqual("{}",GetOptions(listAnswers[0].reportRunRequest),"All types");
			foreach(string text in new[] { "\tUnassigned\t","\t"+_clinicHidden.Abbr+"(hidden)\t","\t"+_defAdjType.ItemName+"\t","\tAgreed by telephone\t" }) {
				StringAssert.Contains(listAnswers[0].file,text);
			}
			listAnswers=CompareAsEachUser("Adjustments",() => new FormRpAdjSheet(),form => {
				ChooseDays(form,DATE,DATE.AddDays(20));
				Check(form,"checkAllAdjs",false);
				WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listType").SetSelected(WindowRig.Get<List<Def>>(form,"_listAdjTypeDefs").FindIndex(x => x.DefNum==_defAdjType.DefNum));
			},"FormDailyAdjustment_Load");
			Assert.AreEqual("{\"AdjTypes\":["+_defAdjType.DefNum+"]}",GetOptions(listAnswers[0].reportRunRequest));
			Assert.IsFalse(listAnswers[0].file.Contains("\tDiscount "));
		}

		///<summary>With "all types" it was left out, and its money with it.</summary>
		[TestMethod]
		public void Adjustments_WhoseTypeAndPatientAreGone_ArePrinted() {
			Adjustments.Insert(new Adjustment { PatNum=987654321,AdjType=987654321,AdjAmt=-12.34,AdjDate=DATE,ProcDate=DATE,ProvNum=_provNumOwn,ClinicNum=_clinicMain.ClinicNum,AdjNote="Of an old record" });
			List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("Adjustments",() => new FormRpAdjSheet(),x => ChooseDays(x,DATE,DATE.AddDays(20)),"FormDailyAdjustment_Load");
			foreach((ReportRunRequest _,string file) in listAnswers) {
				string line=file.Split('\n').Single(x => x.Contains("Of an old record"));
				StringAssert.Contains(line,"12.34");
			}
		}

		[TestMethod]
		public void Writeoffs_ThePageAndTheFile_AreTheSame() {
			foreach((string radio,string writeOffsBy) in new[] { ("radioWriteoffPay","InsPayDate"),("radioWriteoffProc","ProcDate"),("radioWriteoffClaim","ClaimPayDate") }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("Writeoffs",() => new FormRpWriteoffSheet(),form => {
					ChooseDays(form,DATE,DATE.AddDays(20));
					WindowRig.Get<RadioButton>(form,radio).Checked=true;
				},"FormDailyWriteoff_Load");
				AssertEachSeesTheirs(listAnswers);
				Assert.AreEqual("{\"WriteOffsBy\":\""+writeOffsBy+"\"}",GetOptions(listAnswers[0].reportRunRequest));
				StringAssert.Contains(listAnswers[0].file,"\tExample Mutual ");
			}
		}

		[TestMethod]
		public void ProductionByProcedure_ThePageAndTheFile_AreTheSame() {
			foreach(string code in new[] { "","2_" }) {
				List<(ReportRunRequest reportRunRequest,string file)> listAnswers=CompareAsEachUser("ProductionByProcedure",() => new FormRpProcSheet(),form => {
					ChooseDays(form,DATE,DATE.AddDays(20));
					WindowRig.Get<Control>(form,"textCode").Text=code;
				},"FormDailySummary_Load");
				AssertEachSeesTheirs(listAnswers);
				Assert.AreEqual(code=="" ? null : code,listAnswers[0].reportRunRequest.Text);
				StringAssert.Contains(listAnswers[0].file,"D2740");
				Assert.AreEqual(code=="",listAnswers[0].file.Contains("D1110"));
			}
		}

		[TestMethod]
		public void PrintedAtOnce_WithoutClinics_AskNothingAboutThem() {
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			foreach((string report,Func<Form> funcNew,string load) in new (string,Func<Form>,string)[] { ("Adjustments",() => new FormRpAdjSheet(),"FormDailyAdjustment_Load"),
				("Writeoffs",() => new FormRpWriteoffSheet(),"FormDailyWriteoff_Load"),("ProductionByProcedure",() => new FormRpProcSheet(),"FormDailySummary_Load") })
			{
				Assert.IsNull(CompareAsEachUser(report,funcNew,x => ChooseDays(x,DATE,DATE.AddDays(20)),load)[0].reportRunRequest.ClinicNums);
			}
		}

		[TestMethod]
		public void HiddenPaySplits_ThePageAndTheFile_AreTheSame() {
			void Open(bool isOne) {
				using Form form=new FormRpHiddenPaySplits();
				WindowRig.Call(form,"FormRpTpPreAllocation_Load");
				ChooseRange(form,"odDateRangePicker",DATE,DATE.AddDays(20));
				if(isOne) {
					Check(form,"checkAllProv",false);
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxProv").SetSelected(0);//none
					Check(form,"checkAllClinics",false);
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxClinic").SetSelected(0);//Unassigned
					Check(form,"checkAllUnearnedTypes",false);
					WindowRig.Get<OpenPmsDental.UI.ListBox>(form,"listBoxUnearnedTypes").SetSelected(WindowRig.Get<List<Def>>(form,"_listUnearnedTypes").FindIndex(x => x.DefNum==_defHiddenUnearned.DefNum));
				}
				WindowRig.Call(form,"ButOK_Click");
			}
			List<string> listFiles=new List<string>();
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				(ReportRunRequest reportRunRequest,string file)=Compare("HiddenPaySplits",() => Open(false));
				Assert.IsNull(reportRunRequest.ProvNums);
				Assert.IsNull(reportRunRequest.ClinicNums);
				Assert.AreEqual("{}",GetOptions(reportRunRequest));
				listFiles.Add(file);
			}
			Assert.AreEqual(listFiles[0],listFiles[1],"This report asks for no right to see all providers.");
			StringAssert.Contains(listFiles[0],_clinicOther.Abbr);
			StringAssert.Contains(listFiles[2],_clinicHidden.Abbr+"(hidden)");
			Assert.IsFalse(listFiles[2].Contains(_clinicOther.Abbr));
			Security.CurUser=_userodWas;
			(ReportRunRequest reportRunRequestOne,string fileOne)=Compare("HiddenPaySplits",() => Open(true));
			CollectionAssert.AreEqual(new[] { 0L },reportRunRequestOne.ProvNums);
			CollectionAssert.AreEqual(new[] { 0L },reportRunRequestOne.ClinicNums);
			Assert.AreEqual("{\"UnearnedTypes\":["+_defHiddenUnearned.DefNum+"]}",GetOptions(reportRunRequestOne));
			StringAssert.Contains(fileOne,"40.25");
		}

		///<summary>An answer without a column that the page needs is told, and no page opens.</summary>
		[TestMethod]
		public void AnAnswerWithoutAColumn_IsTold() {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
			ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => ReportStandIn.ToRun(ReportStandIn.MakeRun(report,new[] { "Adjustments","Writeoffs","Codes","Splits" }
				.Select(x => new ReportStandInTable(x,"","ClinicNum:Clinic").Add(new object?[] { null }))));
			foreach((Func<Form> funcNew,string load,string ok) in new (Func<Form>,string,string)[] {
				(() => new FormRpAdjSheet(),"FormDailyAdjustment_Load","butOK_Click"),
				(() => new FormRpWriteoffSheet(),"FormDailyWriteoff_Load","butOK_Click"),
				(() => new FormRpProcSheet(),"FormDailySummary_Load","butOK_Click"),
				(() => new FormRpHiddenPaySplits(),"FormRpTpPreAllocation_Load","ButOK_Click"),
			}) {
				(string file,string pages,string title)=RunWindow(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					Check(form,"checkAllProv");
					WindowRig.Call(form,ok);
				});
				Assert.AreEqual("",pages);
				Assert.AreNotEqual("",title,"It is said.");
			}
		}
		#endregion Printed at once

		#region With a list on the screen
		[TestMethod]
		public void Procedures_WhosePatientCodeProviderAndClinicAreGone_AreListed() {
			Procedure procedure=ProcedureT.CreateProcedure(PatientT.CreatePatient(),"D2740",ProcStat.C,"",77.31,DATE);
			DataCore.NonQ("UPDATE procedurelog SET PatNum=987654321,CodeNum=987654321,ProvNum=987654321,ClinicNum=987654321 WHERE ProcNum="+POut.Long(procedure.ProcNum));
			string shown=Show(() => new FormRpProcedures(),"FormRpProcedures_Load","gridMain",form => {
				ChooseRange(form,"dateRangePicker",DATE,DATE.AddDays(20));
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
			},"butRefresh_Click","butPrint_Click");
			StringAssert.Contains(shown,"77.31");
		}

		[TestMethod]
		public void Procedures_TheListThePageAndTheFile_AreTheSame() {
			string Show(string code) => ReportsByApiDailyDbTests.Show(() => new FormRpProcedures(),"FormRpProcedures_Load","gridMain",form => {
				ChooseRange(form,"dateRangePicker",DATE,DATE.AddDays(20));
				WindowRig.Get<Control>(form,"textCode").Text=code;
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
			},"butRefresh_Click","butPrint_Click");
			List<(ReportRunRequest reportRunRequest,string shown)> listAnswers=CompareShownAsEachUser("Procedures",() => Show(""));
			AssertEachSeesTheirs(listAnswers);
			foreach(string text in new[] { "|14|MO|","|"+_clinicHidden.Abbr+"(hidden)|","|Unassigned|" }) {
				StringAssert.Contains(listAnswers[0].shown,text);
			}
			Prefs.UpdateBool(PrefName.EasyNoClinics,true);
			(ReportRunRequest reportRunRequest,string shown)=CompareShown("Procedures",() => Show("d27"));
			Assert.AreEqual("d27",reportRunRequest.Text);
			Assert.IsNull(reportRunRequest.ClinicNums);
			Assert.IsFalse(shown.Contains("D2150"));
		}

		[TestMethod]
		public void ProcOverpaid_TheListThePageAndTheFile_AreTheSame() {
			long patNumWas=FormOpenDental.PatNumCur;
			bool isPatNumShownWas=PrefC.GetBool(PrefName.ReportsShowPatNum);
			try {
				foreach((bool isPatNumShown,bool isWithInsurance,bool isOnePatient) in new[] { (false,false,false),(true,false,false),(false,true,true) }) {
					Prefs.UpdateBool(PrefName.ReportsShowPatNum,isPatNumShown);
					string Show() => ReportsByApiDailyDbTests.Show(() => new FormRpProcOverpaid(),"FormProcOverpaid_Load","gridMain",form => {
						ChooseRange(form,"dateRangePicker",DATE,DATE.AddDays(20));
						WindowRig.Set(form,"_patNum",isOnePatient ? _patient.PatNum : 0L);
						Check(form,"checkExcludeOverpaidWithIns",isWithInsurance);
						WindowRig.Get<ComboBoxClinicPicker>(form,"comboBoxMultiClinics").IsAllSelected=true;
					},"butRefresh_Click","butPrint_Click");
					List<(ReportRunRequest reportRunRequest,string shown)> listAnswers=CompareShownAsEachUser("ProcOverpaid",Show);
					Assert.IsNull(listAnswers[2].reportRunRequest.ClinicNums);
					Assert.IsNull(listAnswers[1].reportRunRequest.ProvNums);
					Assert.AreEqual("{\"ExcludeWithoutInsurance\":"+(isWithInsurance ? "true" : "false")+"}",GetOptions(listAnswers[0].reportRunRequest));
					Assert.AreEqual(isOnePatient ? _patient.PatNum : 0L,listAnswers[0].reportRunRequest.PatNums?.Single()??0);
					StringAssert.Contains(listAnswers[0].shown,(isPatNumShown ? _patient.PatNum+"-" : "\n")+_patient.LName+", Drew T|");
					StringAssert.Contains(listAnswers[0].shown,"|60.00|5.00|".Replace("60.00","$60.00").Replace("|5.00","|$5.00"));
				}
			}
			finally {
				Prefs.UpdateBool(PrefName.ReportsShowPatNum,isPatNumShownWas);
				Assert.AreEqual(patNumWas,FormOpenDental.PatNumCur);
			}
		}

		[TestMethod]
		public void IncompleteProcNotes_TheListIsTheSame() {
			string toothNumbersWas=PrefC.GetString(PrefName.UseInternationalToothNumbers);
			try {
				Prefs.UpdateInt(PrefName.UseInternationalToothNumbers,(int)ToothNumberingNomenclature.FDI);
				foreach((string radio,string rowFor) in new[] { ("radioProc","Procedure"),("radioPatient","Patient"),("radioProcDate","PatientAndDay") }) {
					foreach((bool isNoNotes,bool isUnsigned,bool isAllNoNotes) in new[] { (false,false,false),(true,false,false),(false,true,false),(true,true,true) }) {
						string Show() => ReportsByApiDailyDbTests.Show(() => new FormRpProcNote(new Control()),"FormRpProcNote_Load","gridMain",form => {
							ChooseRange(form,"dateRangePicker",DATE,DATE.AddDays(20));
							WindowRig.Get<RadioButton>(form,radio).Checked=true;
							Check(form,"checkAllNoNotes",isAllNoNotes);
							Check(form,"checkNoNotes",isNoNotes);
							Check(form,"checkUnsignedNote",isUnsigned);
							WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
						},"butRefresh_Click","");
						List<(ReportRunRequest reportRunRequest,string shown)> listAnswers=CompareShownAsEachUser("IncompleteProcNotes",Show);
						Assert.IsNull(listAnswers[2].reportRunRequest.ClinicNums);
						Assert.AreEqual("{\"RowFor\":\""+rowFor+"\",\"IncludeDaysWithoutNotes\":"+(isNoNotes ? "true" : "false")+",\"IncludeWithoutNote\":"+(isAllNoNotes ? "true" : "false")
							+",\"IncludeUnsigned\":"+(isUnsigned ? "true" : "false")+",\"IncludeExcludedCodes\":false}",GetOptions(listAnswers[0].reportRunRequest));
						StringAssert.Contains(listAnswers[0].shown,_patient.LName+", Drew|");
						if(rowFor=="Procedure") {
							StringAssert.Contains(listAnswers[0].shown,"|D2150|");
							StringAssert.Contains(listAnswers[0].shown,"|26|MO");//14 in FDI
						}
						if(rowFor=="Patient" && isAllNoNotes) {
							StringAssert.Contains(listAnswers[0].shown,"||Multiple procedures||");
						}
					}
				}
			}
			finally {
				Prefs.UpdateString(PrefName.UseInternationalToothNumbers,toothNumbersWas);
			}
		}

		[TestMethod]
		public void PatPortionUncollected_TheListThePageAndTheFile_AreTheSame() {
			foreach(bool isPrior in new[] { false,true }) {
				string Show() => ReportsByApiDailyDbTests.Show(() => new FormRpPatPortionUncollected(),"FormPaymentSheet_Load","gridOD",form => {
					ChooseRange(form,"odDateRangePicker",DATE,DATE.AddDays(20));
					Check(form,"checkShowPrior",isPrior);
					WindowRig.Get<ComboBoxClinicPicker>(form,"comboBoxClinicPicker").IsAllSelected=true;
				},"butRefresh_Click","butPrint_Click");
				List<(ReportRunRequest reportRunRequest,string shown)> listAnswers=CompareShownAsEachUser("PatPortionUncollected",Show);
				Assert.AreEqual("{\"IncludePrior\":"+(isPrior ? "true" : "false")+"}",GetOptions(listAnswers[0].reportRunRequest));
				Assert.IsNull(listAnswers[2].reportRunRequest.ClinicNums);
				Assert.AreNotEqual(listAnswers[0].shown,listAnswers[2].shown,"The clinic West is not in the limited user's.");
				Assert.AreEqual(isPrior,listAnswers[0].shown.Contains(DATE.AddDays(-30).ToShortDateString()));
			}
		}

		///<summary>The rows, and what a click does with one: the claim, the payment and the patient are read then.</summary>
		[TestMethod]
		public void UnfinalizedInsPay_TheListIsTheSame_AndARowHasItsRecords() {
			string Show(string carrierName) => ReportsByApiDailyDbTests.Show(() => new FormRpUnfinalizedInsPay(),"FormRpInsPayPlansPastDue_Load","gridMain",form => {
				WindowRig.Get<Control>(form,"textCarrier").Text=carrierName;
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
			},"butRefresh_Click","");
			foreach(string carrierName in new[] { ""," "+_carrierName+" " }) {
				List<(ReportRunRequest reportRunRequest,string shown)> listAnswers=CompareShownAsEachUser("UnfinalizedInsPay",() => Show(carrierName));
				Assert.AreEqual(carrierName=="" ? null : _carrierName,listAnswers[0].reportRunRequest.Text);
				StringAssert.Contains(listAnswers[0].shown,"Unfinalized Payment|"+_patient.LName+", Drew T|"+_carrierName+"|"+_clinicMain.Abbr+"|"+DATE.AddDays(9).ToShortDateString()+"|");
				StringAssert.Contains(listAnswers[0].shown,"|"+_clinicHidden.Abbr+" (Hidden)|"+DATE.AddDays(8).ToShortDateString()+"||75.25");
			}
			Security.CurUser=_userodWas;//the last one may not see the hidden clinic
			WindowRig.Run(() => {
				using Form form=new FormRpUnfinalizedInsPay();
				WindowRig.Call(form,"FormRpInsPayPlansPastDue_Load");
				WindowRig.Get<Control>(form,"textCarrier").Text=_carrierName;
				WindowRig.Get<ComboBoxClinicPicker>(form,"comboClinics").IsAllSelected=true;
				WindowRig.Call(form,"butRefresh_Click");
				List<RpUnfinalizedInsPay.UnfinalizedInsPay> listUnfinalizedInsPay=WindowRig.Get<List<RpUnfinalizedInsPay.UnfinalizedInsPay>>(form,"_listUnfinalizedInsPay");
				RpUnfinalizedInsPay.UnfinalizedInsPay payment=listUnfinalizedInsPay.Find(x => x.Type==RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType.PartialPayment)!;
				payment.ReadRecords();
				Assert.AreEqual("EFT-8",payment.ClaimPaymentCur.CheckNum);
				Assert.IsNull(payment.ClaimCur);
				RpUnfinalizedInsPay.UnfinalizedInsPay claim=listUnfinalizedInsPay.Find(x => x.Type==RpUnfinalizedInsPay.UnfinalizedInsPay.UnfinalizedPaymentType.UnfinalizedPayment && x.Amount==33.4)!;
				claim.ReadRecords();
				Assert.AreEqual(_claim.PlanNum,claim.ClaimCur.PlanNum);
				Assert.AreEqual("Drew",claim.PatientCur.FName);
				Assert.IsNull(claim.ClaimPaymentCur);
			});
		}

		///<summary>A question that fails leaves the list as it was, and says so.</summary>
		[TestMethod]
		public void AnAnswerThatDoesNotFit_LeavesTheListAsItWas() {
			foreach((Func<Form> funcNew,string load,string grid,string picker,string clinics) in new (Func<Form>,string,string,string,string)[] {
				(() => new FormRpProcedures(),"FormRpProcedures_Load","gridMain","dateRangePicker","comboClinics"),
				(() => new FormRpProcOverpaid(),"FormProcOverpaid_Load","gridMain","dateRangePicker","comboBoxMultiClinics"),
				(() => new FormRpProcNote(new Control()),"FormRpProcNote_Load","gridMain","dateRangePicker","comboClinics"),
				(() => new FormRpPatPortionUncollected(),"FormPaymentSheet_Load","gridOD","odDateRangePicker","comboBoxClinicPicker"),
				(() => new FormRpUnfinalizedInsPay(),"FormRpInsPayPlansPastDue_Load","gridMain","","comboClinics"),
			}) {
				ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Reports;
				ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => ReportStandIn.ToRun(StandIn(report,reportRunRequest));
				List<string> listTexts=WindowRig.Run(() => {
					using Form form=funcNew();
					WindowRig.Call(form,load);
					if(picker!="") {
						ChooseRange(form,picker,DATE,DATE.AddDays(20));
					}
					WindowRig.Get<ComboBoxClinicPicker>(form,clinics).IsAllSelected=true;
					WindowRig.Call(form,"butRefresh_Click");
					string shown=GetShown(form,grid);
					Assert.IsTrue(shown.Contains("Drew"),form.Name);
					ReportRuns.FuncAnswerOverride=(report,reportRunRequest) => ReportStandIn.ToRun(ReportStandIn.MakeRun(report,new[] { "Procedures","Payments" }
						.Select(x => new ReportStandInTable(x,"","ClinicNum:Clinic").Add(new object?[] { null }))));
					WindowRig.Call(form,"butRefresh_Click");
					Assert.AreEqual(shown,GetShown(form,grid));
				});
				Assert.AreEqual(1,listTexts.Count(x => !x.Contains("Progress")),string.Join(" | ",listTexts));
			}
		}
		#endregion With a list on the screen

		///<summary>The same appointments in the same order: all of a day, one provider's (hygienist too) and one clinic's.</summary>
		[TestMethod]
		public void RoutingSlips_AreOfTheSameAppointments() {
			MethodInfo methodInfo=typeof(FormRpRouting).GetMethod("GetAptNums",FLAGS)!;
			List<long> Get(List<long> listProvNums,List<long>? listClinicNums) {
				List<long> listAptNums=new List<long>();
				WindowRig.Run(() => listAptNums=(List<long>)methodInfo.Invoke(null,new object?[] { DATE.AddDays(15),listProvNums,listClinicNums??Clinics.GetClinicNumsOfAll(Security.CurUser),listClinicNums })!);
				return listAptNums;
			}
			foreach(Userod userod in new[] { _userodWas!,_userodOwn,_userodLimited }) {
				Security.CurUser=userod;
				foreach((List<long> listProvNums,List<long>? listClinicNums) in new (List<long>,List<long>?)[] { (new List<long>(),null),(new List<long> { _provNumOwn },null),
					(new List<long>(),new List<long> { _clinicMain.ClinicNum }) })
				{
					(ReportRunRequest reportRunRequest,string shown)=CompareShown("RoutingSlips",() => string.Join(",",Get(listProvNums,listClinicNums)));
					Assert.AreNotEqual("",shown);
					Assert.AreEqual(DateOnly.FromDateTime(DATE.AddDays(15)),reportRunRequest.AsOf);
					Assert.IsNull(reportRunRequest.DateFrom);
					Assert.AreEqual(listProvNums.Count==0,reportRunRequest.ProvNums==null);
					Assert.AreEqual(listClinicNums==null,reportRunRequest.ClinicNums==null);
				}
			}
		}
	}
}
