// ERA-AGAIN (docs/specs/deleted-era-again.md): the reports of the fake API's two sources of which an ERA was deleted, and the two requests that bring it back, as the specification (OpenPMS-Dental-API 1.1.0) has them.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsApi.Tests {
	public sealed partial class FakeClearinghouseApi {
		///<summary>What is required and has no value is null in the answer, and not left out.</summary>
		private static readonly JsonSerializerOptions _optionsWithNulls=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=System.Text.Json.Serialization.JsonIgnoreCondition.Never };
		public bool IsImportAgainServed { get; set; }
		public bool IsImportAgainOfConnectorsServed { get; set; }
		public List<ClearinghouseConnectorReport> ListConnectorReports { get; }=new List<ClearinghouseConnectorReport>();
		///<summary>listClearinghouseReports is refused (403).</summary>
		public bool IsReportsForbidden { get; set; }
		///<summary>So many decisions are refused as busy (409) before one is taken.</summary>
		public int CountDecideBusy { get; set; }

		private void AddImportAgain(SystemPart systemPart) {
			if(IsImportAgainServed) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=ClearinghouseApiClient.ResourcePathReports,Since="1.0",Operations=new List<string>(),Features=new List<string> { ClearinghouseApiClient.FeatureImportAgain } });
			}
			if(IsImportAgainOfConnectorsServed) {
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=ClearinghouseApiClient.ResourcePathConnectors,Since="1.0",Operations=new List<string>(),
					Features=new List<string> { ClearinghouseApiClient.FeatureImportAgain } });
			}
		}

		private (int,string,string,string,bool,bool)? AnswerDeletedEras(RecordedRequest recordedRequest,string method,string path,Dictionary<string,string> dictQuery) {
			if(method=="GET" && path=="/clearinghouse/reports" && dictQuery.GetValueOrDefault("State","")=="Acknowledged") {
				if(IsReportsForbidden) {
					return FakeApiServer.Problem(403,"forbidden","Claim Send is missing.");
				}
				DateTimeOffset dateTimeFrom=DateTimeOffset.Parse(Uri.UnescapeDataString(dictQuery["From"]),CultureInfo.InvariantCulture);
				return Page(ListReports.FindAll(x => x.State=="Acknowledged" && x.Type==dictQuery["Type"] && x.DateTimeAvailable>=dateTimeFrom),dictQuery,"/api/v1/clearinghouse/reports?",
					(listItems,next) => new ClearinghouseReportList { Items=listItems,Next=next,ServerDateTime=DateTimeOffset.UtcNow });
			}
			if(method=="POST" && path.StartsWith("/clearinghouse/reports/",StringComparison.Ordinal) && recordedRequest.Body.Contains("ImportAgain",StringComparison.Ordinal)) {
				ClearinghouseReport clearinghouseReport=ListReports.First(x => path=="/clearinghouse/reports/"+x.ReportNum.ToString(CultureInfo.InvariantCulture)+"/Acknowledge");
				if(!(clearinghouseReport.DeletedEras>0)) {
					return FakeApiServer.Problem(409,ClearinghouseApiClient.CodeReportNotWaiting,"None of its ERAs was deleted.");
				}
				clearinghouseReport.State="Waiting";
				return FakeApiServer.Json(200,clearinghouseReport);
			}
			if(method=="GET" && path=="/clearinghouse/connectors") {
				JsonElement jsonElement=JsonSerializer.SerializeToElement(new ClearinghouseConnectorList { Reports=ListConnectorReports },_optionsWithNulls);
				return FakeApiServer.Json(200,jsonElement);
			}
			if(method=="POST" && path.StartsWith("/clearinghouse/connectors/reports/",StringComparison.Ordinal)) {
				if(CountDecideBusy>0) {
					CountDecideBusy--;
					return FakeApiServer.Problem(409,"record_busy","Reports are being imported.");
				}
				ClearinghouseConnectorReport clearinghouseConnectorReport=ListConnectorReports.First(x => path=="/clearinghouse/connectors/reports/"+x.ReportNum.ToString(CultureInfo.InvariantCulture)+"/Decide");
				if(!(clearinghouseConnectorReport.DeletedEras>0)) {
					return FakeApiServer.Problem(409,ClearinghouseApiClient.CodeReportNotWaiting,"None of its ERAs was deleted.");
				}
				clearinghouseConnectorReport.DeletedEras=0;
				return FakeApiServer.Json(200,JsonSerializer.SerializeToElement(clearinghouseConnectorReport,_optionsWithNulls));
			}
			return null;
		}
	}
}
