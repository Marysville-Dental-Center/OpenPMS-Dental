// ERA-AGAIN (docs/specs/deleted-era-again.md): the ERAs that staff deleted and the OpenPMS API can bring back, and what staff are asked before they delete one whose claims are still open.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clearinghouse;

namespace OpenPmsDentalBusiness.Eclaims {
	///<summary>A line of the window Deleted ERAs: a report of which one ERA or more was deleted.</summary>
	public sealed class DeletedEraRow {
		public long ReportNum { get; set; }
		///<summary>A clearinghouse connector brought it, not the server's own clearinghouse. Each has numbers of its own.</summary>
		public bool IsOfConnector { get; set; }
		///<summary>When the report was there, by the practice's clock.</summary>
		public DateTime DateTimeReport { get; set; }
		public string CarrierName { get; set; }="";
		public string TraceNumber { get; set; }="";
		///<summary>Of the whole report. Null: it doesn't say.</summary>
		public decimal? Amount { get; set; }
		///<summary>The same until the server has answered, so that a click after a lost answer asks for nothing new.</summary>
		public string IdempotencyKey { get; internal set; }=Guid.NewGuid().ToString();
	}

	public sealed class DeletedEraList {
		///<summary>The newest first.</summary>
		public List<DeletedEraRow> ListRows { get; internal set; }=new List<DeletedEraRow>();
		///<summary>Why the list isn't whole. "": it is.</summary>
		public string Problem { get; internal set; }="";
		///<summary>Which of the two sources this user may not see, with the permissions that would be enough. "": none.</summary>
		public string NotListed { get; internal set; }="";
	}

	public static class DeletedEras {
		///<summary>The most that the API goes back for a connector's reports.</summary>
		public const int DaysBack=90;
		public const string TextList="ERAs of the last 90 days that were deleted. Import Again brings back every deleted ERA of a payment file.";
		public const string TextListFile="ERAs that Open PMS fetched itself come back with their file: put it from the archive folder into the clearinghouse's Report Path and click Get Reports.";
		public const string TextNone="No ERA was deleted.";
		public const string TextNotServed="The server can't bring back deleted ERAs yet. It needs a newer version.";
		public const string TextQuestion="This brings the ERA back as the payer sent it. If this carrier's ERAs are posted automatically, it is posted too. Don't import it if its payment was entered by hand meanwhile.\r\n\r\nImport it?";
		public const string TextDone="The ERA is on its way back. It will be in the list of ERAs in a moment.";
		public const string TextBackAlready="This ERA is back already.";
		///<summary>The most claims that the question before a deletion names.</summary>
		public const int CountClaimsNamed=10;

		///<summary>Whether the program's own connections fetch the reports. False when it can't be told: whatever is asked of the API next says why.</summary>
		public static bool IsProgramFetching() {
			try {
				return ApiClaims.IsProgramSendingForApi();
			}
			catch(ApiAreaUnavailableException) {
				return false;
			}
		}

		#region The window
		///<summary>Off the window's thread. Of both of the server's sources; one that can't be read doesn't hide the other. Throws ApiException when the server can't be asked at all, and ClearinghouseApiNotServedException when it
		///can't say of either what was deleted. funcHasPermission: of the user; each source is read by the permission that the specification names for its list.</summary>
		public static DeletedEraList Read(ClearinghouseApiClient clearinghouseApiClient,DateTimeOffset dateTimeNow,Func<EnumPermType,bool> funcHasPermission) {
			(bool isReports,bool isConnectors)=clearinghouseApiClient.GetImportAgainServed();
			if(!isReports && !isConnectors) {
				throw new ClearinghouseApiNotServedException(TextNotServed);
			}
			DeletedEraList deletedEraList=new DeletedEraList();
			List<string> listProblems=new List<string>();
			List<string> listNotListed=new List<string>();
			bool isAllowed(ApiOperation apiOperation,string source) {
				if(OperationRights.IsAllowed(apiOperation,funcHasPermission)) {
					return true;
				}
				listNotListed.Add(string.Format(Lans.g("FormDeletedEras",source),OperationRights.GetNames(apiOperation)));
				return false;
			}
			void add(Func<IEnumerable<DeletedEraRow>> func) {
				try {
					deletedEraList.ListRows.AddRange(func());
				}
				catch(ApiException ex) {
					listProblems.Add(OpenPmsApiClearinghouse.GetFailureMessage(ex));
				}
			}
			if(isReports && isAllowed(ApiOperations.ListClearinghouseReports,"ERAs of the server's clearinghouse (needs {0})")) {
				add(() => ReadReports(clearinghouseApiClient,dateTimeNow));
			}
			if(isConnectors && isAllowed(ApiOperations.ListClearinghouseConnectors,"ERAs of the clearinghouse connectors (needs {0})")) {
				add(() => clearinghouseApiClient.ListConnectorReportsOfDeletedEras(DaysBack).ConvertAll(MakeRow));
			}
			deletedEraList.ListRows=deletedEraList.ListRows.OrderByDescending(x => x.DateTimeReport).ThenByDescending(x => x.ReportNum).ToList();
			if(listNotListed.Count>0) {
				deletedEraList.NotListed=Lans.g("FormDeletedEras","Not listed:")+" "+string.Join(", ",listNotListed)+".";
			}
			deletedEraList.Problem=string.Join("\r\n",listProblems.Distinct());
			return deletedEraList;
		}

		private static List<DeletedEraRow> ReadReports(ClearinghouseApiClient clearinghouseApiClient,DateTimeOffset dateTimeNow) {
			List<ClearinghouseReport> listReports=clearinghouseApiClient.ListReportsOfDeletedEras(dateTimeNow.AddDays(-DaysBack));
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			if(listReports.Exists(x => x.PayerNum!=null)) {
				dictNames=clearinghouseApiClient.ListPayers().GroupBy(x => x.PayerNum).ToDictionary(x => x.Key,x => x.First().Name);
			}
			return listReports.ConvertAll(x => new DeletedEraRow { ReportNum=x.ReportNum,DateTimeReport=PracticeClock.FromApi(x.DateTimeAvailable),
				CarrierName=dictNames.GetValueOrDefault(x.PayerNum??0,""),TraceNumber=x.TraceNumber??"",Amount=x.PaymentAmount });
		}

		///<summary>The connector's name where the report names no payer. Payments that go to the payer count negative.</summary>
		private static DeletedEraRow MakeRow(ClearinghouseConnectorReport clearinghouseConnectorReport) {
			List<ClearinghouseConnectorPayment> listPayments=clearinghouseConnectorReport.Payments??new List<ClearinghouseConnectorPayment>();
			string join(Func<ClearinghouseConnectorPayment,string?> func) {
				return string.Join(", ",listPayments.Select(x => func(x)??"").Where(x => x!="").Distinct());
			}
			string carrierName=join(x => x.PayerName);
			decimal? amount=null;
			if(listPayments.Count>0 && listPayments.TrueForAll(x => x.Amount!=null)) {
				amount=listPayments.Sum(x => x.IsCredit ? x.Amount!.Value : -x.Amount!.Value);
			}
			return new DeletedEraRow { ReportNum=clearinghouseConnectorReport.ReportNum,IsOfConnector=true,DateTimeReport=PracticeClock.FromApi(clearinghouseConnectorReport.DateTimeMade),
				CarrierName=carrierName=="" ? clearinghouseConnectorReport.ConnectorName : carrierName,TraceNumber=join(x => x.TraceNumber),Amount=amount };
		}

		///<summary>False: it is back already, as another did it. Throws ApiException.</summary>
		public static bool ImportAgain(ClearinghouseApiClient clearinghouseApiClient,DeletedEraRow deletedEraRow) {
			try {
				if(deletedEraRow.IsOfConnector) {
					clearinghouseApiClient.ImportConnectorReportAgain(deletedEraRow.ReportNum,deletedEraRow.IdempotencyKey);
				}
				else {
					clearinghouseApiClient.ImportReportAgain(deletedEraRow.ReportNum,deletedEraRow.IdempotencyKey);
				}
				return true;
			}
			catch(ApiException ex) when(ex.Status==409 && ex.Code==ClearinghouseApiClient.CodeReportNotWaiting) {
				return false;
			}
			catch(ApiException ex) when(ex.Status>=400 && ex.Status<500) {//refused: nothing was done, and the next click is another request
				deletedEraRow.IdempotencyKey=Guid.NewGuid().ToString();
				throw;
			}
		}
		#endregion The window

		#region Before one is deleted
		///<summary>The claims of the ERA that are still open, each as staff know it. Only of an ERA that was read through the API.</summary>
		public static List<string> GetOpenClaims(X835 x835) {
			return x835.ListClaimsPaid.Select(x => x.StateOfApi).Where(x => x?.Claim!=null && x.Claim.ClaimStatus!="R")
				.GroupBy(x => x!.Claim!.ClaimNum).Select(x => x.First()!)
				.Select(x => (x.Patient?.GetNameLF()??"")+", "+x.Claim!.DateService.ToShortDateString()).ToList();
		}

		///<summary>"" when no claim is open: then nothing more is asked. isProgramFetching: the program's own connections fetch the reports. isImportAgainServed: the server brings a deleted ERA back; an older one doesn't take its
		///file again either.</summary>
		public static string GetQuestionOpenClaims(List<string> listClaims,bool isProgramFetching,bool isImportAgainServed) {
			if(listClaims.Count==0) {
				return "";
			}
			List<string> listLines=new List<string> { Lans.g("X835","Claims of this ERA are still open:") };
			listLines.AddRange(listClaims.Take(CountClaimsNamed));
			if(listClaims.Count>CountClaimsNamed) {
				listLines.Add(string.Format(Lans.g("X835","and {0} more"),listClaims.Count-CountClaimsNamed));
			}
			listLines.Add("");
			listLines.Add(Lans.g("X835","Once it is deleted, nobody is reminded that the payer has paid them."));
			if(isImportAgainServed) {
				listLines.Add(isProgramFetching ? Lans.g("X835","It comes back only when its file is imported again from the archive folder.")
					: Lans.g("X835","Until it is 90 days old, it can be brought back in the ERAs window, under Deleted ERAs."));
			}
			listLines.Add("");
			listLines.Add(Lans.g("X835","Delete it all the same?"));
			return string.Join("\r\n",listLines);
		}

		///<summary>By what the server listed when somebody signed in; asked without a call.</summary>
		public static string GetQuestionOpenClaims(List<string> listClaims) {
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilities();
			return GetQuestionOpenClaims(listClaims,IsProgramFetching(),ClearinghouseApiClient.IsImportAgainServed(systemCapabilities,ClearinghouseApiClient.ResourcePathReports)
				|| ClearinghouseApiClient.IsImportAgainServed(systemCapabilities,ClearinghouseApiClient.ResourcePathConnectors));
		}
		#endregion Before one is deleted
	}
}
