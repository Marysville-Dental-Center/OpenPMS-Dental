// READS-SETUP (docs/port-notes/READS-SETUP.md, section 3): what the lists of carriers and insurance plans show, through the OpenPMS API: one answer in place of a statement over four tables.
// The tables have the columns, and the values, that the windows read from the database's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.InsuranceSetup {
	public static class InsuranceListReads {
		private const int RowsMax=1000;

		///<summary>Carriers.GetBigList: by name.</summary>
		public static DataTable GetCarriers(bool isCanadian,bool showHidden,string carrierName,string carrierPhone,string carrierElectId) {
			List<CarrierShown> listCarriers=ReadAll<CarriersShown,CarrierShown>(ApiOperations.ListCarriersShown,Query(("CarrierName",carrierName),("ElectID",carrierElectId),("Phone",carrierPhone),
				("WithHidden",ToText(showHidden)),("IsCDA",ToText(isCanadian))),0,x => x.Items,x => x.Next,x => x.CarrierNum);
			DataTable table=MakeTable("Address","Address2","CarrierNum","CarrierName","City","ElectID","insPlanCount","isCDA","isHidden","Phone","State","Zip");
			foreach(CarrierShown carrierShown in listCarriers) {
				table.Rows.Add(carrierShown.Address,carrierShown.Address2,ToText(carrierShown.CarrierNum),carrierShown.CarrierName,carrierShown.City,carrierShown.ElectID,carrierShown.PlanCount.ToString(CultureInfo.InvariantCulture),
					ToMark(carrierShown.IsCDA),ToMark(carrierShown.IsHidden),carrierShown.Phone,carrierShown.State,carrierShown.Zip);
			}
			return table;
		}

		///<summary>InsPlans.GetBigList. isIncludeAll false: the first 200 in the order shown. codeNum: a procedure code whose billing override (NoBillIns) each plan is shown with, "" without one.</summary>
		public static DataTable GetPlans(bool byEmployer,string empName,string carrierName,string groupName,string groupNum,string planNum,string trojanID,bool showHidden,bool isIncludeAll,long codeNum) {
			List<InsPlanShown> listInsPlans=ReadPlans(Query(("OrderBy",byEmployer ? "Employer" : ""),("EmpName",empName),("CarrierName",carrierName),("GroupName",groupName),("GroupNum",groupNum),
				("PlanNumHas",planNum),("TrojanID",trojanID),("WithHidden",ToText(showHidden)),("CodeNum",ToText(codeNum))),isIncludeAll ? 0 : 200);
			DataTable table=MakeTable("Address","City","CarrierName","ElectID","EmpName","GroupName","GroupNum","noSendElect","Phone","PlanNum","State","subscribers","IsHidden","trojanID","Zip","IsCDA",
				"PlanType","InNet","NoBillIns");
			foreach(InsPlanShown insPlanShown in listInsPlans) {
				table.Rows.Add(insPlanShown.Address,insPlanShown.City,insPlanShown.CarrierName,insPlanShown.ElectID,insPlanShown.EmpName??"",insPlanShown.GroupName,insPlanShown.GroupNum,
					ToMark(insPlanShown.NoSendElect==nameof(NoSendElectType.NoSendElect)),insPlanShown.Phone,ToText(insPlanShown.PlanNum),insPlanShown.State,insPlanShown.SubscriberCount.ToString(CultureInfo.InvariantCulture),
					insPlanShown.IsHidden ? "1" : "0",insPlanShown.TrojanID,insPlanShown.Zip,insPlanShown.IsCDA ? "1" : "0",insPlanShown.PlanType,ToMark(InsPlans.IsInNetworkPlanType(insPlanShown.PlanType)),
					insPlanShown.NoBillIns??"");
			}
			return table;
		}

		///<summary>InsPlans.GetListFeeCheck. insPlanType "none": every type; "" is a type of its own.</summary>
		public static DataTable GetPlansForFees(string carrierName,string carrierNameNot,long feeSchedWithout,long feeSchedWith,FeeScheduleType feeScheduleType,string insPlanType) {
			string planType=insPlanType switch { "none" => "","" => "CategoryPercentage","p" => "PpoPercentage","f" => "FlatCopay","c" => "Capitation",_ => throw new ArgumentException("No such plan type.") };
			List<InsPlanShown> listInsPlans=ReadPlans(Query(("CarrierName",carrierName),("CarrierNameNot",carrierNameNot),("FeeSchedType",feeScheduleType.ToString()),("FeeSchedNum",ToText(feeSchedWith)),
				("FeeSchedNumNot",ToText(feeSchedWithout)),("PlanType",planType),("WithHidden","true")),0);
			DataTable table=MakeTable("PlanNum","GroupName","GroupNum","CopayFeeSched","EmpName","CarrierName","EmployerNum","CarrierNum","FeeSchedName","PlanType","IsBlueBookEnabled","feeSched");
			foreach(InsPlanShown insPlanShown in listInsPlans) {
				long feeSchedNum=(feeScheduleType switch {
					FeeScheduleType.OutNetwork => insPlanShown.AllowedFeeSched,
					FeeScheduleType.CoPay => insPlanShown.CopayFeeSched,
					FeeScheduleType.FixedBenefit => insPlanShown.CopayFeeSched,
					FeeScheduleType.ManualBlueBook => insPlanShown.ManualFeeSchedNum,
					_ => insPlanShown.FeeSched,
				})??0;
				table.Rows.Add(ToText(insPlanShown.PlanNum),insPlanShown.GroupName,insPlanShown.GroupNum,(insPlanShown.CopayFeeSched??0).ToString(CultureInfo.InvariantCulture),insPlanShown.EmpName??"",
					insPlanShown.CarrierName,(insPlanShown.EmployerNum??0).ToString(CultureInfo.InvariantCulture),ToText(insPlanShown.CarrierNum),
					FeeScheds.GetFirstOrDefault(x => x.FeeSchedNum==feeSchedNum)?.Description??"",insPlanShown.PlanType,insPlanShown.IsBlueBookEnabled ? "1" : "0",
					feeSchedNum.ToString(CultureInfo.InvariantCulture));
			}
			return table;
		}

		///<summary>InsPlans.UnusedGetCount: how many plans HideUnused would hide.</summary>
		public static int CountUnusedPlans() {
			return SetupListCalls.Send<InsPlanCount>(new ApiCall(ApiOperations.CountUnusedInsPlans)).Value!.Count;
		}

		private static List<InsPlanShown> ReadPlans(List<KeyValuePair<string,string>> listQuery,int rowsShown) {
			return ReadAll<InsPlansShown,InsPlanShown>(ApiOperations.ListInsPlansShown,listQuery,rowsShown,x => x.Items,x => x.Next,x => x.PlanNum);
		}

		///<summary>The first rows, rowsShown of them, or every page (0). A row that comes a second time because the list changed between two pages stays once.</summary>
		private static List<TItem> ReadAll<TList,TItem>(ApiOperation apiOperation,List<KeyValuePair<string,string>> listQuery,int rowsShown,Func<TList,List<TItem>> funcItems,Func<TList,string?> funcNext,
			Func<TItem,long> funcKey) where TList:class
		{
			List<TItem> listItems=new List<TItem>();
			TList page;
			do {
				page=SetupListCalls.Send<TList>(new ApiCall(apiOperation) { Query=listQuery.Concat(Query(("Offset",ToText(listItems.Count)),
					("Limit",ToText(rowsShown==0 ? RowsMax : rowsShown)))).ToList() }).Value!;
				listItems.AddRange(funcItems(page));
			} while(rowsShown==0 && funcNext(page)!=null && funcItems(page).Count>0);
			return listItems.DistinctBy(funcKey).ToList();
		}

		private static List<KeyValuePair<string,string>> Query(params (string name,string value)[] arrayParameters) {
			return arrayParameters.Where(x => x.value!="").Select(x => KeyValuePair.Create(x.name,x.value)).ToList();
		}

		private static DataTable MakeTable(params string[] arrayColumns) {
			DataTable table=new DataTable();
			table.Columns.AddRange(arrayColumns.Select(x => new DataColumn(x)).ToArray());
			return table;
		}

		///<summary>"" for what is not asked for: 0 or no.</summary>
		private static string ToText(long number) {
			return number==0 ? "" : number.ToString(CultureInfo.InvariantCulture);
		}

		private static string ToText(bool isAsked) {
			return isAsked ? "true" : "";
		}

		private static string ToMark(bool isMarked) {
			return isMarked ? "X" : "";
		}
	}
}
