// READS-INS, pieces 3 and 4 (docs/port-notes/READS-INS.md): the lists of insurance plans and carriers, and the change logs of a plan and of a coverage, through the OpenPMS API: what a window asks, and the
// answer made into the rows that it reads from the database otherwise, so that it fills itself the same either way. And the plans that are combined.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbBenefit=OpenPmsDentalBusiness.Benefit;
using DbInsPlan=OpenPmsDentalBusiness.InsPlan;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class InsuranceLists {
		///<summary>The column that AskPlans adds to InsPlans.GetBigList with a procedure code: the plan's override for it (InsPlanPreference.ValueString), "" for none.</summary>
		public const string COLUMN_NO_BILL_INS="NoBillIns";
		private const string FIELD_VERIFIED="DateLastVerified";
		private const string VALUE_NEW="NEW";

		///<summary>Whether this build reads them through the API, answered without the API.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.InsuranceSetup);
		}

		#region What the answers have in common
		///<summary>Throws ApiException (invalid_answer) for an answer that cannot be used, never an empty list.</summary>
		internal static T Read<T>(ApiOperation apiOperation,JsonObject jsonObject) where T:class {
			try {
				return jsonObject.Deserialize<T>(ApiJson.Options)??throw new JsonException();
			}
			catch(Exception ex) when(ex is JsonException || ex is InvalidOperationException || ex is FormatException) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");//the reason could quote a value
			}
		}

		///<summary>The answer with its further pages in Items, for whoever waits for it. A row that comes twice because the list changed between two pages is there once. Throws ApiException.</summary>
		public static JsonObject ReadNow(ApiListQuestion apiListQuestion,string? key=null) {
			JsonObject jsonObject=SetupListCalls.Send<JsonObject>(apiListQuestion.MakeCall()).Value!;
			JsonArray jsonArrayItems=GetItems(apiListQuestion,jsonObject);
			int countRead=jsonArrayItems.Count,countPage=countRead;
			HashSet<string> setKeys=jsonArrayItems.Select(x => GetKey(x,key)).ToHashSet();
			for(bool isMore=IsMore(jsonObject,countRead);isMore && countPage>0 && !apiListQuestion.IsFirstPageOnly;) {
				ApiCall apiCall=apiListQuestion.MakeCall();
				apiCall.Query=apiCall.Query!.Append(KeyValuePair.Create("Offset",ToKey(countRead))).ToList();
				JsonObject jsonObjectPage=SetupListCalls.Send<JsonObject>(apiCall).Value!;
				JsonArray jsonArrayPage=GetItems(apiListQuestion,jsonObjectPage);
				countPage=jsonArrayPage.Count;
				countRead+=countPage;
				foreach(JsonNode? jsonNode in jsonArrayPage) {
					if(key==null || setKeys.Add(GetKey(jsonNode,key))) {
						jsonArrayItems.Add(jsonNode?.DeepClone());
					}
				}
				isMore=IsMore(jsonObjectPage,countRead);
			}
			return jsonObject;
		}

		///<summary>A list says it with Next, or with the number of all its rows (TotalCount).</summary>
		private static bool IsMore(JsonObject jsonObjectPage,int countRead) {
			return jsonObjectPage["Next"]!=null || (jsonObjectPage["TotalCount"] is JsonValue jsonValue && jsonValue.TryGetValue(out int countTotal) && countTotal>countRead);
		}

		private static JsonArray GetItems(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			return jsonObject["Items"] as JsonArray??throw ApiRowValues.MakeInvalidAnswer(apiListQuestion.MakeCall().Operation.OperationId,"Items");
		}

		private static string GetKey(JsonNode? jsonNode,string? key) {
			return key==null ? "" : (jsonNode as JsonObject)?[key]?.ToJsonString()??"";
		}

		private static TEnum ToEnum<TEnum>(ApiOperation apiOperation,string name,string field) where TEnum:struct,Enum {
			if(!Enum.TryParse(name,out TEnum value) || !Enum.IsDefined(typeof(TEnum),value)) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,field);
			}
			return value;
		}

		private static string ToText(bool value) => value ? "true" : "";

		private static string ToFlag(bool value) => value ? "1" : "0";

		private static string ToMark(bool value) => value ? "X" : "";

		private static string ToKey(long key) => key<=0 ? "" : key.ToString(CultureInfo.InvariantCulture);
		#endregion What the answers have in common

		#region Insurance plans
		///<summary>Insurance Plans, and with a procedure code the window for its overrides. The texts as typed.</summary>
		public static ApiListQuestion AskPlans(bool byEmployer,string empName,string carrierName,string groupName,string groupNum,string planNum,string trojanID,bool showHidden,bool isIncludeAll,long codeNum=0) {
			return new ApiListQuestion(ApiOperations.ListInsPlansShown,new (string,string?)[] { ("CarrierName",carrierName.Trim()),("EmpName",empName.Trim()),("GroupName",groupName.Trim()),("GroupNum",groupNum.Trim()),
				("PlanNumHas",planNum.Trim()),("TrojanID",trojanID.Trim()),("WithHidden",ToText(showHidden)),("CodeNum",ToKey(codeNum)),("OrderBy",byEmployer ? "Employer" : ""),
				("Limit",isIncludeAll ? "" : ToKey(InsPlans.BigListFirst)) },isFirstPageOnly:!isIncludeAll);
		}

		///<summary>As InsPlans.GetBigList, with the column COLUMN_NO_BILL_INS.</summary>
		public static DataTable ReadPlans(JsonObject jsonObject) {
			DataTable table=InsPlans.MakeBigListTable();
			table.Columns.Add(COLUMN_NO_BILL_INS);
			foreach(InsPlanShown insPlanShown in Read<InsPlansShown>(ApiOperations.ListInsPlansShown,jsonObject).Items) {
				DataRow row=table.NewRow();
				row["Address"]=insPlanShown.Address;
				row["City"]=insPlanShown.City;
				row["CarrierName"]=insPlanShown.CarrierName;
				row["ElectID"]=insPlanShown.ElectID;
				row["EmpName"]=insPlanShown.EmpName??"";
				row["GroupName"]=insPlanShown.GroupName;
				row["GroupNum"]=insPlanShown.GroupNum;
				row["noSendElect"]=ToMark(insPlanShown.NoSendElect==nameof(NoSendElectType.NoSendElect));
				row["Phone"]=insPlanShown.Phone;
				row["PlanNum"]=ToKey(insPlanShown.PlanNum);
				row["State"]=insPlanShown.State;
				row["subscribers"]=insPlanShown.SubscriberCount.ToString(CultureInfo.InvariantCulture);
				row["IsHidden"]=ToFlag(insPlanShown.IsHidden);
				row["trojanID"]=insPlanShown.TrojanID;
				row["Zip"]=insPlanShown.Zip;
				row["IsCDA"]=ToFlag(insPlanShown.IsCDA);
				row["PlanType"]=insPlanShown.PlanType;
				row["InNet"]=ToMark(InsPlans.IsInNetworkPlanType(insPlanShown.PlanType));
				row[COLUMN_NO_BILL_INS]=insPlanShown.NoBillIns??"";
				table.Rows.Add(row);
			}
			return table;
		}

		///<summary>InsPlans.GetBigList. Throws ApiException.</summary>
		internal static DataTable GetPlans(ApiListQuestion apiListQuestion) {
			DataTable table=ReadPlans(ReadNow(apiListQuestion,"PlanNum"));
			if(!apiListQuestion.Has("CodeNum")) {
				table.Columns.Remove(COLUMN_NO_BILL_INS);
			}
			return table;
		}

		///<summary>Adds the column to InsPlans.GetBigList, from the database.</summary>
		internal static void AddNoBillIns(DataTable table,long codeNum) {
			table.Columns.Add(COLUMN_NO_BILL_INS);
			List<long> listPlanNums=table.Rows.Cast<DataRow>().Select(x => PIn.Long(x["PlanNum"].ToString())).ToList();
			ILookup<long,InsPlanPreference> lookupInsPlanPreferences=InsPlanPreferences.GetManyForPlanNums(codeNum,InsPlanPrefFKeyType.ProcCodeNoBillIns,listPlanNums).ToLookup(x => x.PlanNum);
			for(int i=0;i<table.Rows.Count;i++) {
				table.Rows[i][COLUMN_NO_BILL_INS]=lookupInsPlanPreferences[listPlanNums[i]].FirstOrDefault()?.ValueString??"";
			}
		}

		///<summary>How many plans "Hide Unused" would hide. Throws ApiException.</summary>
		public static int CountUnused() {
			return SetupListCalls.Send<InsPlanCount>(new ApiCall(ApiOperations.CountUnusedInsPlans)).Value!.Count;
		}

		///<summary>The plans as they are stored now, in the order of the keys; one that is gone is not there. Throws ApiException when they are read through the API and it gives no answer.</summary>
		public static List<DbInsPlan> GetPlans(List<long> listPlanNums) {
			Meth.NoCheckMiddleTierRole();
			List<DbInsPlan> listInsPlans=ApiRouting.IsReadRouted(ApiArea.InsuranceSetup) ? ApiRows.GetMany<DbInsPlan>(listPlanNums) : InsPlans.GetPlans(listPlanNums);
			return listInsPlans.OrderBy(x => listPlanNums.IndexOf(x.PlanNum)).ToList();
		}

		///<summary>InsPlanMergeMismatches.GetPlanLevelBenefits. Throws ApiException.</summary>
		internal static List<DbBenefit> GetPlanLevelBenefits(List<long> listPlanNums) {
			return ApiRows.List(new BenefitFilter { PlanNums=listPlanNums }).FindAll(x => x.PatPlanNum==0);
		}
		#endregion Insurance plans

		#region Check Insurance Plan Fees
		///<summary>insPlanType: "none" for all, "" for category percentage.</summary>
		public static ApiListQuestion AskFeeCheck(string carrierName,string carrierNameNot,long feeSchedWithout,long feeSchedWith,FeeScheduleType feeScheduleType,string insPlanType) {
			string planType=insPlanType switch {
				"" => "CategoryPercentage",
				"p" => "PpoPercentage",
				"f" => "FlatCopay",
				"c" => "Capitation",
				_ => "",
			};
			return new ApiListQuestion(ApiOperations.ListInsPlansShown,new (string,string?)[] { ("CarrierName",carrierName.Trim()),("CarrierNameNot",carrierNameNot.Trim()),("WithHidden","true"),("PlanType",planType),
				("FeeSchedType",feeScheduleType.ToString()),("FeeSchedNum",ToKey(feeSchedWith)),("FeeSchedNumNot",ToKey(feeSchedWithout)) });
		}

		///<summary>InsPlans.GetListFeeCheck. Throws ApiException.</summary>
		internal static DataTable GetFeeCheck(ApiListQuestion apiListQuestion) {
			return ReadFeeCheck(apiListQuestion,ReadNow(apiListQuestion,"PlanNum"));
		}

		///<summary>As InsPlans.GetListFeeCheck.</summary>
		public static DataTable ReadFeeCheck(ApiListQuestion apiListQuestion,JsonObject jsonObject) {
			FeeScheduleType feeScheduleType=Enum.Parse<FeeScheduleType>(apiListQuestion.Get("FeeSchedType"));
			DataTable table=new DataTable();
			foreach(string name in new[] { "PlanNum","GroupName","GroupNum","CopayFeeSched","EmpName","CarrierName","EmployerNum","CarrierNum","FeeSchedName","PlanType","IsBlueBookEnabled","feeSched" }) {
				table.Columns.Add(name);
			}
			Dictionary<long,string> dictFeeScheds=FeeScheds.GetDeepCopy().ToDictionary(x => x.FeeSchedNum,x => x.Description);
			foreach(InsPlanShown insPlanShown in Read<InsPlansShown>(ApiOperations.ListInsPlansShown,jsonObject).Items) {
				long feeSchedNum=feeScheduleType switch {
					FeeScheduleType.OutNetwork => insPlanShown.AllowedFeeSched,
					FeeScheduleType.CoPay => insPlanShown.CopayFeeSched,
					FeeScheduleType.FixedBenefit => insPlanShown.CopayFeeSched,
					FeeScheduleType.ManualBlueBook => insPlanShown.ManualFeeSchedNum,
					_ => insPlanShown.FeeSched,
				}??0;
				table.Rows.Add(insPlanShown.PlanNum,insPlanShown.GroupName,insPlanShown.GroupNum,insPlanShown.CopayFeeSched??0,insPlanShown.EmpName??"",insPlanShown.CarrierName,
					insPlanShown.EmployerNum??0,insPlanShown.CarrierNum,dictFeeScheds.GetValueOrDefault(feeSchedNum,""),insPlanShown.PlanType,ToFlag(insPlanShown.IsBlueBookEnabled),feeSchedNum);
			}
			return table;
		}
		#endregion Check Insurance Plan Fees

		#region Carriers
		///<summary>Lists, Carriers. The texts as typed.</summary>
		public static ApiListQuestion AskCarriers(bool isCanadian,bool showHidden,string carrierName,string carrierPhone,string carrierElectId) {
			return new ApiListQuestion(ApiOperations.ListCarriersShown,new (string,string?)[] { ("CarrierName",carrierName.Trim()),("ElectID",carrierElectId.Trim()),
				("Phone",string.Concat(carrierPhone.Where(x => x>='0' && x<='9'))),("WithHidden",ToText(showHidden)),("IsCDA",ToText(isCanadian)) });
		}

		///<summary>Carriers.GetBigList. Throws ApiException.</summary>
		internal static DataTable GetCarriers(ApiListQuestion apiListQuestion) {
			return ReadCarriers(ReadNow(apiListQuestion,"CarrierNum"));
		}

		///<summary>As Carriers.GetBigList.</summary>
		public static DataTable ReadCarriers(JsonObject jsonObject) {
			DataTable table=Carriers.MakeBigListTable();
			foreach(CarrierShown carrierShown in Read<CarriersShown>(ApiOperations.ListCarriersShown,jsonObject).Items) {
				DataRow row=table.NewRow();
				row["Address"]=carrierShown.Address;
				row["Address2"]=carrierShown.Address2;
				row["CarrierNum"]=ToKey(carrierShown.CarrierNum);
				row["CarrierName"]=carrierShown.CarrierName;
				row["City"]=carrierShown.City;
				row["ElectID"]=carrierShown.ElectID;
				row["insPlanCount"]=carrierShown.PlanCount.ToString(CultureInfo.InvariantCulture);
				row["isCDA"]=ToMark(carrierShown.IsCDA);
				row["isHidden"]=ToMark(carrierShown.IsHidden);
				row["Phone"]=carrierShown.Phone;
				row["State"]=carrierShown.State;
				row["Zip"]=carrierShown.Zip;
				table.Rows.Add(row);
			}
			return table;
		}
		#endregion Carriers

		#region Change logs
		///<summary>The changes of a plan on these days, dateFrom 0001-01-01 for all until dateTo. The window looks at the time of day itself.</summary>
		public static ApiListQuestion AskPlanChanges(long planNum,DateTime dateFrom,DateTime dateTo) {
			return AskChanges(ApiOperations.ListInsPlanChanges,(nameof(DbInsPlan.PlanNum),planNum),dateFrom,dateTo);
		}

		///<summary>As AskPlanChanges, of a coverage, its subscription and its adjustments.</summary>
		public static ApiListQuestion AskPatPlanChanges(long patPlanNum,DateTime dateFrom,DateTime dateTo) {
			return AskChanges(ApiOperations.ListPatPlanChanges,(nameof(PatPlan.PatPlanNum),patPlanNum),dateFrom,dateTo);
		}

		private static ApiListQuestion AskChanges(ApiOperation apiOperation,(string name,long key) path,DateTime dateFrom,DateTime dateTo) {
			if(dateTo<dateFrom) {
				dateTo=dateFrom;//the window then finds none by the time of day
			}
			return new ApiListQuestion(apiOperation,new (string,string?)[] { ("DateFrom",dateFrom.Year>1 ? ToDay(dateFrom) : ""),("DateTo",ToDay(dateTo)) },path:path);
		}

		private static string ToDay(DateTime dateTime) => dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);

		///<summary>As InsEditLogs.GetLogsForPlan, those of the days asked for.</summary>
		public static List<InsEditLog> ReadPlanChanges(JsonObject jsonObject) {
			return Read<InsPlanChanges>(ApiOperations.ListInsPlanChanges,jsonObject).Items.Select(x => new InsEditLog {
				InsEditLogNum=x.InsEditLogNum??0,DateTStamp=PracticeClock.FromApi(x.DateTStamp),UserNum=x.UserNum??0,
				LogType=ToEnum<InsEditLogType>(ApiOperations.ListInsPlanChanges,x.LogType,nameof(InsPlanChange.LogType)),FKey=x.FKey,ParentKey=x.ParentKey,Description=x.Description,
				FieldName=IsVerified(x.InsEditLogNum,x.FieldName) ? Lans.g("FormInsEditLog","Benefits Last Verified") : x.FieldName,
				OldValue=ToShown(x.InsEditLogNum,x.FieldName,x.OldValue,"FormInsEditLog"),NewValue=ToShown(x.InsEditLogNum,x.FieldName,x.NewValue,"FormInsEditLog"),
			}).ToList();
		}

		///<summary>As InsEditPatLogs.GetLogsForPatPlan, those of the days asked for.</summary>
		public static List<InsEditPatLog> ReadPatPlanChanges(JsonObject jsonObject) {
			return Read<PatPlanChanges>(ApiOperations.ListPatPlanChanges,jsonObject).Items.Select(x => new InsEditPatLog {
				InsEditPatLogNum=x.InsEditPatLogNum??0,DateTStamp=PracticeClock.FromApi(x.DateTStamp),UserNum=x.UserNum??0,
				LogType=ToEnum<InsEditPatLogType>(ApiOperations.ListPatPlanChanges,x.LogType,nameof(PatPlanChange.LogType)),FKey=x.FKey,ParentKey=x.ParentKey,Description=x.Description,
				FieldName=IsVerified(x.InsEditPatLogNum,x.FieldName) ? Lans.g("FormInsEditPatLog","Eligibility Last Verified") : x.FieldName,
				OldValue=ToShown(x.InsEditPatLogNum,x.FieldName,x.OldValue,"FormInsEditPatLog"),NewValue=ToShown(x.InsEditPatLogNum,x.FieldName,x.NewValue,"FormInsEditPatLog"),
			}).ToList();
		}

		///<summary>A verification has no row in the log.</summary>
		private static bool IsVerified(long? key,string fieldName) {
			return key==null && fieldName==FIELD_VERIFIED;
		}

		private static string ToShown(long? key,string fieldName,string value,string classType) {
			if(!IsVerified(key,fieldName)) {
				return value;
			}
			if(value==VALUE_NEW) {
				return Lans.g(classType,VALUE_NEW);
			}
			return DateTime.TryParseExact(value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime date) ? date.ToShortDateString() : value;
		}
		#endregion Change logs
	}
}
