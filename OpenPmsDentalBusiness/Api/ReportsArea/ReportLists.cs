// API-READS, piece RD-8 (docs/port-notes/READS-REPORTS.md): the lists of the Reports menu that are no report of runReport: each has an operation of its own, whose pages are read one after the other.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ReportsArea {
	///<summary>Every method throws ApiException, whose Message is for the user, and OperationCanceledException once the token is cancelled.</summary>
	public static class ReportLists {
		///<summary>The most rows that the service gives at once.</summary>
		private const int LIMIT=1000;

		///<summary>The lists that the program reads this way while ApiRouting has ApiArea.Reports on. Each is added with its window.</summary>
		public static IReadOnlyCollection<string> ListsInThisBuild { get; }=new[] { "ReferredProcTracking","SupplyUsage","LaserLabels" };

		///<summary>Tests of the windows only, which have a database and no API: answers a call.</summary>
		public static Func<ApiCall,object>? FuncAnswerOverride { get; set; }

		///<summary>Whether the list is read through the API. Asks nothing, so it is for the window's thread.</summary>
		public static bool IsByApi(string list) {
			return ListsInThisBuild.Contains(list) && ApiRouting.IsReadInThisBuild(ApiArea.Reports);
		}

		///<summary>The referrals of procedures, by day. withCompleted: also those whose procedure is done. isOpening (ReportOpenings.IsTold): the first page is asked for as the opening of the window, which
		///the API enters in the Audit Trail before it answers.</summary>
		public static List<ProcedureReferred> GetProceduresReferred(DateTime dateFrom,DateTime dateTo,bool withCompleted,CancellationToken cancellationToken=default,bool isOpening=false) {
			return ReadPages<ProceduresReferred,ProcedureReferred>(offset => new ApiCall(ApiOperations.ListProceduresReferred) {
				Query=ToQuery(("DateFrom",ToText(dateFrom)),("DateTo",ToText(dateTo)),("WithCompleted",withCompleted ? "true" : "false"),("Offset",ToText(offset)),("Limit",ToText(LIMIT)))
					.Concat(isOpening && offset==0 ? ToQuery((ReportOpenings.Parameter,"true")) : ToQuery()).ToArray()
			},x => x.Items,(x,count) => x.Count>count,cancellationToken);
		}

		///<summary>What was used of each supply, or of each supply by the procedure's code.</summary>
		public static List<SupplyUsageReportRow> GetSupplyUsage(DateTime dateFrom,DateTime dateTo,bool isByProcCode,CancellationToken cancellationToken=default) {
			return ReadPages<SupplyUsageReport,SupplyUsageReportRow>(offset => new ApiCall(ApiOperations.GetSupplyUsageReport) {
				Query=ToQuery(("DateFrom",ToText(dateFrom)),("DateTo",ToText(dateTo)),("GroupBy",isByProcCode ? "ProcCode" : "Supply"),("Offset",ToText(offset)),("Limit",ToText(LIMIT)))
			},x => x.Items,(x,count) => x.Count>count,cancellationToken);
		}

		///<summary>The patients, or with ByFamily their guarantors, for a sheet of labels. Names stand in the body, not in the URL.</summary>
		public static List<PatientsForLabelsItemsItem> GetPatientsForLabels(PatientsForLabelsQuery patientsForLabelsQuery,CancellationToken cancellationToken=default) {
			return ReadPages<PatientsForLabels,PatientsForLabelsItemsItem>(offset => {
				patientsForLabelsQuery.Offset=offset;
				patientsForLabelsQuery.Limit=LIMIT;
				return new ApiCall(ApiOperations.ListPatientsForLabels) { Body=patientsForLabelsQuery };
			},x => x.Items,(x,count) => x.HasMore,cancellationToken);
		}

		///<summary>funcHasMore: whether there are rows after this page, told the number that are here.</summary>
		private static List<TItem> ReadPages<TPage,TItem>(Func<int,ApiCall> funcMakeCall,Func<TPage,List<TItem>> funcGetItems,Func<TPage,int,bool> funcHasMore,CancellationToken cancellationToken) where TPage:class {
			List<TItem> listItems=new List<TItem>();
			while(true) {
				cancellationToken.ThrowIfCancellationRequested();
				ApiCall apiCall=funcMakeCall(listItems.Count);
				apiCall.CancellationToken=cancellationToken;
				TPage page=Send<TPage>(apiCall);
				List<TItem> listItemsOfPage=funcGetItems(page);
				listItems.AddRange(listItemsOfPage);
				if(!funcHasMore(page,listItems.Count)) {
					return listItems;
				}
				if(listItemsOfPage.Count==0) {//would ask without end
					throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"the next rows");
				}
			}
		}

		private static T Send<T>(ApiCall apiCall) where T:class {
			if(FuncAnswerOverride!=null) {
				return (T)FuncAnswerOverride(apiCall);
			}
			ApiRouting.IsReadRouted(ApiArea.Reports);//throws when the API cannot be used
			return SetupListCalls.GetSession().Send<T>(apiCall).Value??throw ApiRowValues.MakeInvalidAnswer(apiCall.Operation.OperationId,"the answer");
		}

		private static KeyValuePair<string,string>[] ToQuery(params (string name,string value)[] arrayQuery) {
			return arrayQuery.Select(x => new KeyValuePair<string,string>(x.name,x.value)).ToArray();
		}

		private static string ToText(int number) {
			return number.ToString(CultureInfo.InvariantCulture);
		}

		private static string ToText(DateTime date) {
			return date.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
		}
	}
}
