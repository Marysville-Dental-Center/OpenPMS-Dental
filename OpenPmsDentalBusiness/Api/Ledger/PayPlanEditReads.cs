// READS-PAYMENTS, piece P5 (docs/port-notes/READS-PAYMENTS.md, section 8): one payment plan with what its window shows, in one answer of the OpenPMS API: getPayPlanEdit, or getNewPayPlanEdit for one that
// nothing has stored yet. The facts are made into the rows that the program's two windows work with.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness.Api.Ledger {
	using PayPlan=OpenPmsDentalBusiness.PayPlan;//the API has classes of its own by these names
	using PayPlanCharge=OpenPmsDentalBusiness.PayPlanCharge;
	using PayPlanLink=OpenPmsDentalBusiness.PayPlanLink;

	///<summary>Two are equal when they ask the same.</summary>
	public sealed class PayPlanEditQuestion:IApiScreenAsked,IEquatable<PayPlanEditQuestion> {
		///<summary>0 for one that nothing has stored yet.</summary>
		public long PayPlanNum { get; }
		public long PatNum { get; }

		private PayPlanEditQuestion(long payPlanNum,long patNum) {
			PayPlanNum=payPlanNum;
			PatNum=patNum;
		}

		///<summary>For a plan of PayPlanNum 0 what the window of a new one needs.</summary>
		public static PayPlanEditQuestion For(PayPlan payPlan) {
			return new PayPlanEditQuestion(payPlan.PayPlanNum,payPlan.PatNum);
		}

		internal ApiOperation Operation => PayPlanNum>0 ? ApiOperations.GetPayPlanEdit : ApiOperations.GetNewPayPlanEdit;

		public ApiCall MakeCall() {
			return new ApiCall(Operation) { PathValues=PayPlanNum>0 ? LedgerCalls.Path("PayPlanNum",PayPlanNum) : null,
				Query=PayPlanNum>0 ? new List<KeyValuePair<string,string>>() : new List<KeyValuePair<string,string>> { KeyValuePair.Create("PatNum",ProcedureCalls.ToText(PatNum)) } };
		}

		public ApiNamedScreen? ToNamed() {
			return ApiNamedScreen.Of(MakeCall(),typeof(JsonObject));
		}

		public ApiScreenScope ToScope() {
			return new ApiScreenScope(patNums:PatNum>0 ? new[] { PatNum } : null).WithRequest(MakeCall().Query!.Select(x => x.Key),key:PayPlanNum>0 ? PayPlanNum : (long?)null);
		}

		public bool Equals(PayPlanEditQuestion? other) {
			return other!=null && PayPlanNum==other.PayPlanNum && PatNum==other.PatNum;
		}

		public override bool Equals(object? obj) {
			return Equals(obj as PayPlanEditQuestion);
		}

		public override int GetHashCode() {
			return HashCode.Combine(PayPlanNum,PatNum);
		}
	}

	///<summary>One answer, made into what the windows work with off their thread. The lists and tables are not changed by a window, which copies what it works on.</summary>
	public sealed class PayPlanEditData {
		public PayPlanEditQuestion Question { get; }
		public PayPlanEditWindow Answer { get; }
		///<summary>The plan with its charges (by date) and links; null for a new one.</summary>
		public PayPlanStored? Stored { get; }
		///<summary>The version that the plan's saves take; "" for a new one.</summary>
		public string WholeETag { get; }
		///<summary>What was paid on it: by patients, or on an insurance plan by insurance.</summary>
		public double AmtPaid { get; }
		public List<PaySplit> ListPaySplits { get; }
		///<summary>As PaySplits.GetForPayPlan: ListPaySplits row by row, each with CheckNum, PayAmt and PayType of its payment.</summary>
		public DataTable TablePaySplits { get; }
		///<summary>As ClaimProcs.GetBundlesForPayPlan.</summary>
		public DataTable TableInsurancePayments { get; }
		///<summary>A dynamic plan's charges to come.</summary>
		public List<PayPlanCharge> ListProjected { get; }
		///<summary>Those that a dynamic plan is for and whose status is not in the answer (an API of before): whole rows, asked for beside it.</summary>
		public List<Procedure> ListProcedures { get; }
		///<summary>The status of each procedure of an older plan's credits. Null: the answer doesn't have them.</summary>
		public IReadOnlyDictionary<long,ProcStat>? CreditedProcedures { get; }
		///<summary>What is paid and left of each installment. Null: a new plan, or a server that doesn't work it out yet (PayPlanReckoning).</summary>
		public PayPlanStandingShown? Standing { get; }
		private readonly Dictionary<long,ProcStat> _dictStatusesProduction;
		///<summary>Null: the answer doesn't have them.</summary>
		private readonly List<DateTime>? _listDatesSkipped;
		///<summary>The family has the insurance: its subscriber is one of them, or it covers one of them. Null: the answer doesn't have it.</summary>
		private readonly bool? _isInsuranceOfFamily;
		///<summary>Name, guarantor, provider and clinic of everybody in the answer.</summary>
		public List<Patient> ListPatients { get; }
		public Patient Patient { get; }
		///<summary>The patient's family, with the same columns. Not whole: a window that is opened from here and takes a whole family gets it read.</summary>
		public Family Family { get; }

		///<summary>For a window that needs the answer at once, after its save. Waits for it.</summary>
		public static PayPlanEditData Read(PayPlanEditQuestion payPlanEditQuestion) {
			return new PayPlanEditData(payPlanEditQuestion,LedgerCalls.ReadNow(payPlanEditQuestion.MakeCall()));
		}

		///<summary>Throws ApiException when something is missing or cannot be read.</summary>
		public PayPlanEditData(PayPlanEditQuestion payPlanEditQuestion,JsonObject jsonObject) {
			Question=payPlanEditQuestion;
			ApiOperation apiOperation=payPlanEditQuestion.Operation;
			try {
				Answer=jsonObject.Deserialize<PayPlanEditWindow>(ApiJson.Options)!;
			}
			catch(JsonException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"a part");//the reason could quote a value
			}
			WholeETag=Answer.WholeETag??"";
			Standing=Answer.Standing==null ? null : PayPlanStandingShown.Of(Answer.Standing);
			ListProjected=new List<PayPlanCharge>();
			ListProcedures=new List<Procedure>();
			//Read from the answer itself: an API of before leaves them out.
			_dictStatusesProduction=ReadStatuses(jsonObject,nameof(Answer.Production),"FKey");
			CreditedProcedures=jsonObject.ContainsKey("CreditedProcedures") ? ReadStatuses(jsonObject,"CreditedProcedures","ProcNum") : null;
			_isInsuranceOfFamily=(bool?)(jsonObject["InsurancePlan"] as JsonObject)?["IsOfFamily"];
			_listDatesSkipped=(jsonObject["PeriodsSkipped"] as JsonArray)?.Select(x => DateTime.TryParseExact((string?)x,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date) ? date
				: throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"PeriodsSkipped")).ToList();
			if(payPlanEditQuestion.PayPlanNum>0) {
				Stored=PayPlanSaves.ToStored(jsonObject,apiOperation);
				if(Stored.PayPlanCur.PayPlanNum!=payPlanEditQuestion.PayPlanNum || WholeETag=="") {
					throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,WholeETag=="" ? nameof(Answer.WholeETag) : nameof(Answer.PayPlan));
				}
				ListProjected=PayPlanProjections.ToPayPlanCharges(new PayPlanChargeList { Items=Answer.Projected },Stored.PayPlanCur);
				List<long> listProcNums=Answer.Production.Where(x => x.LinkType==nameof(PayPlanLinkType.Procedure) && !_dictStatusesProduction.ContainsKey(x.FKey)).Select(x => x.FKey).Distinct().ToList();
				if(listProcNums.Count>0) {
					ListProcedures=ApiRows.List(new ProcedureFilter { ProcNums=listProcNums });
				}
			}
			ListPaySplits=LedgerCalls.ToRows<PaySplit>(jsonObject[nameof(Answer.Splits)],apiOperation);
			TablePaySplits=MakeTablePaySplits();
			TableInsurancePayments=MakeTableInsurancePayments();
			AmtPaid=Stored?.PayPlanCur.PlanNum>0 ? (double)Answer.InsurancePayments.Sum(x => x.InsPayAmt) : (double)ListPaySplits.Sum(x => (decimal)x.SplitAmt);
			ListPatients=Answer.Patients.Select(LedgerCalls.ToPatient).ToList();
			Patient=ListPatients.Find(x => x.PatNum==Answer.PatNum)??throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,nameof(Answer.Patients));
			HashSet<long> hashSetFamily=Answer.Patients.Where(x => x.IsInFamily).Select(x => x.PatNum).ToHashSet();
			Family=new Family(ListPatients.FindAll(x => hashSetFamily.Contains(x.PatNum) || x==Patient).OrderByDescending(x => x.PatNum==x.Guarantor).ToList());
		}

		///<summary>Of the procedures whose status is there.</summary>
		private Dictionary<long,ProcStat> ReadStatuses(JsonObject jsonObject,string name,string nameNum) {
			Dictionary<long,ProcStat> dictStatuses=new Dictionary<long,ProcStat>();
			foreach(JsonNode? jsonNode in jsonObject[name] as JsonArray??new JsonArray()) {
				string? status=(string?)jsonNode?["ProcStatus"];
				if(status==null) {
					continue;
				}
				dictStatuses[(long)jsonNode![nameNum]!]=Enum.TryParse(status,out ProcStat procStat) ? procStat : throw ApiRowValues.MakeInvalidAnswer(Question.Operation.OperationId,name);
			}
			return dictStatuses;
		}

		///<summary>Null for somebody who is not in the answer.</summary>
		public Patient? GetPatient(long patNum) {
			return ListPatients.Find(x => x.PatNum==patNum);
		}

		///<summary>The insurance of an insurance plan, in the words of InsPlans.GetDescript. "" when it is gone.</summary>
		public string GetInsuranceText() {
			if(Answer.InsurancePlan==null) {
				return "";
			}
			return GetInsuranceText(Answer.InsurancePlan.CarrierName,GetPatient(Answer.InsurancePlan.Subscriber)?.GetNameFL()??"",
				isOfOtherFamily:!(_isInsuranceOfFamily??Answer.Patients.Exists(x => x.PatNum==Answer.InsurancePlan.Subscriber && x.IsInFamily)));
		}

		///<summary>As InsPlans.GetDescript.</summary>
		public static string GetInsuranceText(string carrierName,string subscriberNameFL,bool isOfOtherFamily) {
			return (isOfOtherFamily ? "(other fam):" : "")+(carrierName.Length>20 ? carrierName.Substring(0,20)+"..." : carrierName)+" ("+subscriberNameFL+")";
		}

		#region A dynamic plan
		///<summary>What the window of a dynamic plan works on, as PayPlanEdit.GetDynamicPaymentPlanModuleData. payPlan: the window's.</summary>
		public DynamicPaymentPlanModuleData ToModuleData(PayPlan payPlan) {
			DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=new DynamicPaymentPlanModuleData { PayPlan=payPlan,Patient=Patient,Family=Family,AmountPaid=AmtPaid };
			dynamicPaymentPlanModuleData.Facts=new PayPlanFacts(dynamicPaymentPlanModuleData,Family,GetDatesSkipped(),TablePaySplits,ListPaySplits,WholeETag);
			if(Stored==null) {
				return dynamicPaymentPlanModuleData;
			}
			dynamicPaymentPlanModuleData.ListPayPlanChargesDb=Stored.ListCharges.OrderBy(x => x.ChargeDate).ThenBy(x => x.PayPlanChargeNum).Select(x => x.Copy()).ToList();
			dynamicPaymentPlanModuleData.ListPayPlanLinks=Stored.ListLinks.Select(x => x.Copy()).ToList();
			dynamicPaymentPlanModuleData.ListPayPlanProductionEntries=dynamicPaymentPlanModuleData.ListPayPlanLinks.Select(MakeEntry).OfType<PayPlanProductionEntry>().ToList();
			dynamicPaymentPlanModuleData.ListPayPlanProductionEntries.Sort(PayPlanEdit.OrderDynamicPayPlanProductionEntries);
			dynamicPaymentPlanModuleData.ListPaySplits=ListPaySplits.ToList();
			dynamicPaymentPlanModuleData.ListPaySplitsForCharges=ListPaySplits.FindAll(x => Stored.ListCharges.Exists(y => y.PayPlanChargeNum==x.PayPlanChargeNum));
			dynamicPaymentPlanModuleData.ListPayPlanChargesExpected=PayPlanProjections.Combine(dynamicPaymentPlanModuleData.ListPayPlanChargesDb,ListProjected);
			dynamicPaymentPlanModuleData.TotalInterest=dynamicPaymentPlanModuleData.ListPayPlanChargesExpected.Sum(x => x.Interest);
			return dynamicPaymentPlanModuleData;
		}

		///<summary>Null when the procedure or the adjustment is gone.</summary>
		private PayPlanProductionEntry? MakeEntry(PayPlanLink payPlanLink) {
			PayPlanProduction? payPlanProduction=Answer.Production.Find(x => x.PayPlanLinkNum==payPlanLink.PayPlanLinkNum);
			if(payPlanProduction==null) {
				return null;
			}
			DateTime dateProduction=payPlanProduction.DateProduction?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue;
			if(payPlanLink.LinkType==PayPlanLinkType.Procedure) {
				if(_dictStatusesProduction.TryGetValue(payPlanLink.FKey,out ProcStat procStat)) {
					Procedure procedureOfAnswer=new Procedure { ProcNum=payPlanLink.FKey,PatNum=payPlanProduction.PatNum,ProcDate=dateProduction,ProvNum=payPlanProduction.ProvNum??0,ClinicNum=payPlanProduction.ClinicNum??0,
						CodeNum=payPlanProduction.CodeNum??0,ToothNum=payPlanProduction.ToothNum,Surf="",ProcStatus=procStat };
					return new PayPlanProductionEntry(procedureOfAnswer,payPlanLink,null,null,null,amountOriginal:payPlanProduction.Amount) {
						Description=PayPlanProductionEntry.GetDescription(procedureOfAnswer,payPlanProduction.Descript) };//with its surfaces, which the answer has only there
				}
				Procedure procedure=ListProcedures.Find(x => x.ProcNum==payPlanLink.FKey)??new Procedure { ProcNum=payPlanLink.FKey,PatNum=payPlanProduction.PatNum,ProcDate=dateProduction,
					ProvNum=payPlanProduction.ProvNum??0,ClinicNum=payPlanProduction.ClinicNum??0,CodeNum=payPlanProduction.CodeNum??0,ToothNum=payPlanProduction.ToothNum,ProcStatus=ProcStat.D };//deleted, it is not listed
				return new PayPlanProductionEntry(procedure,payPlanLink,null,null,null,amountOriginal:payPlanProduction.Amount);
			}
			return new PayPlanProductionEntry(new Adjustment { AdjNum=payPlanLink.FKey,PatNum=payPlanProduction.PatNum,AdjDate=dateProduction,AdjType=payPlanProduction.AdjType??0,ProvNum=payPlanProduction.ProvNum??0,
				ClinicNum=payPlanProduction.ClinicNum??0,AdjAmt=(double)payPlanProduction.Amount },payPlanLink,null,amountOriginal:payPlanProduction.Amount);
		}

		///<summary>The periods of the stored terms before the last charge to come that have neither a charge nor one to come: theirs was deleted or moved away.</summary>
		internal List<DateTime> GetDatesSkipped() {
			if(_listDatesSkipped!=null) {
				return _listDatesSkipped;
			}
			List<DateTime> listDatesSkipped=new List<DateTime>();
			if(ListProjected.Count==0) {
				return listDatesSkipped;
			}
			PayPlan payPlan=Stored!.PayPlanCur;
			DateTime dateLast=ListProjected.Max(x => x.ChargeDate.Date);
			HashSet<DateTime> hashSetDates=Stored.ListCharges.Where(x => !x.IsDownPayment).Concat(ListProjected).Select(x => x.ChargeDate.Date).ToHashSet();
			int periodFirst=PayPlanEdit.CalcPeriodsForFrequency(payPlan.DatePayPlanStart.Date,payPlan.ChargeFrequency);
			for(int i=0;i<2*PayPlanProjections.MaxCharges;i++) {
				DateTime datePeriod=PayPlanEdit.CalcNextPeriodDate(payPlan.DatePayPlanStart,periodFirst+i,payPlan.ChargeFrequency).Date;
				if(datePeriod>=dateLast) {
					break;
				}
				if(!hashSetDates.Contains(datePeriod)) {
					listDatesSkipped.Add(datePeriod);
				}
			}
			return listDatesSkipped;
		}
		#endregion A dynamic plan

		private DataTable MakeTablePaySplits() {
			Dictionary<long,PayPlanEditWindowPaymentsItem> dictPayments=Answer.Payments.GroupBy(x => x.PayNum).ToDictionary(x => x.Key,x => x.First());
			DataTable table=MakeTable(("PayNum",typeof(long)),("ProvNum",typeof(long)),("CheckNum",typeof(string)),("PayAmt",typeof(double)),("PayType",typeof(long)));
			foreach(PaySplit paySplit in ListPaySplits) {
				if(!dictPayments.TryGetValue(paySplit.PayNum,out PayPlanEditWindowPaymentsItem? payment)) {
					table.Rows.Add(paySplit.PayNum,paySplit.ProvNum,DBNull.Value,DBNull.Value,DBNull.Value);//its payment is gone, as with the database
					continue;
				}
				table.Rows.Add(paySplit.PayNum,paySplit.ProvNum,payment.CheckNum,(double)payment.PayAmt,payment.PayType??0);
			}
			return table;
		}

		private DataTable MakeTableInsurancePayments() {
			DataTable table=MakeTable(("ClaimNum",typeof(long)),("CheckNum",typeof(string)),("DateCP",typeof(DateTime)),("CheckAmt",typeof(double)),("ClaimPaymentNum",typeof(long)),("PayType",typeof(long)),
				("ProvNum",typeof(long)),("InsPayAmt",typeof(double)));
			foreach(PayPlanEditWindowInsurancePaymentsItem payment in Answer.InsurancePayments) {
				table.Rows.Add(payment.ClaimNum,payment.CheckNum??"",payment.DateCP?.ToDateTime(TimeOnly.MinValue)??DateTime.MinValue,(double)(payment.CheckAmt??0),payment.ClaimPaymentNum??0,payment.PayType??0,payment.ProvNum??0,
					(double)payment.InsPayAmt);
			}
			return table;
		}

		///<summary>With the types that the database gives them.</summary>
		private static DataTable MakeTable(params (string name,Type type)[] arrayColumns) {
			DataTable table=new DataTable();
			foreach((string name,Type type) in arrayColumns) {
				table.Columns.Add(name,type);
			}
			return table;
		}

		///<summary>The question of Select Payment Plan. A plan that is gone is not in the answer.</summary>
		public static ApiListQuestion AskFigures(IEnumerable<PayPlan> enumerablePayPlans) {
			List<PayPlan> listPayPlans=enumerablePayPlans.ToList();
			return new ApiListQuestion(ApiOperations.ListPayPlanFigures,new (string,string?)[] { ("PayPlanNums",string.Join(",",listPayPlans.Select(x => x.PayPlanNum).Distinct().Select(ProcedureCalls.ToText))) },
				patNums:listPayPlans.Select(x => x.PatNum).Distinct().ToArray());
		}
	}
}
