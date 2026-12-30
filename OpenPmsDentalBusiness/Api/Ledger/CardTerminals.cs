// The card windows (docs/specs/api-card-windows.md): the card companies' terminals asked by the OpenPMS API, for the setup windows of PayConnect and Global Payments V2. What was typed there and not saved
// yet goes with the one question and is kept nowhere.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace OpenPmsDentalBusiness.Api.Ledger {
	public static class CardTerminals {
		private static readonly string[] _arrayOperationIds={ ApiOperations.ListCardTerminals.OperationId,ApiOperations.CheckCardTerminal.OperationId };
		///<summary>Tests only: decides IsOffered instead of the capabilities.</summary>
		public static Func<bool>? FuncIsOfferedOverride { get; set; }
		private static readonly TimeSpan _timeout=TimeSpan.FromSeconds(60);

		public static bool IsOffered() {
			if(FuncIsOfferedOverride!=null) {
				return FuncIsOfferedOverride();
			}
			SystemCapabilities? systemCapabilities=CardWait.IsOffered() ? ApiConnection.GetCapabilities() : null;
			return systemCapabilities!=null && ApiRouting.IsServed(systemCapabilities,_arrayOperationIds);
		}

		///<summary>The terminals that PayConnect has. apiKey and secret: as typed, "" for the stored one. Throws ApiException.</summary>
		public static List<(string terminalID,string name)> GetAtPayConnect(long clinicNum,string apiKey,string secret,bool isSandbox) {
			return LedgerCalls.GetSession().Send<CardTerminalList>(new ApiCall(ApiOperations.ListCardTerminals) { Timeout=_timeout,
				Body=new ListCardTerminalsRequest { ClinicNum=Math.Max(clinicNum,0),ApiKey=ToTyped(apiKey),Secret=ToTyped(secret),IsSandbox=isSandbox } }).Value!.Items
				.Select(x => (x.TerminalID,x.Name)).ToList();
		}

		///<summary>Global Payments' word for the state of a terminal, "" for none. appId and appKey: as typed, "" for the stored one. Throws ApiException.</summary>
		public static string Check(long clinicNum,string terminalID,string appId,string appKey,bool isSandbox) {
			return LedgerCalls.GetSession().Send<CheckCardTerminalResponse>(new ApiCall(ApiOperations.CheckCardTerminal) { Timeout=_timeout,
				Body=new CheckCardTerminalRequest { ClinicNum=Math.Max(clinicNum,0),TerminalID=terminalID,AppId=ToTyped(appId),AppKey=ToTyped(appKey),IsSandbox=isSandbox } }).Value!.Status;
		}

		#region Test connection
		private const string ResourcePathLinks="/programlinks";
		private const string FeatureTestDetails="TestDetails";
		///<summary>Tests only: decides IsTestOffered instead of the capabilities.</summary>
		public static Func<bool>? FuncIsTestOfferedOverride { get; set; }

		///<summary>Whether the server's test says what the setup window shows: the merchant, the accounts, and the test environment as ticked.</summary>
		public static bool IsTestOffered() {
			if(FuncIsTestOfferedOverride!=null) {
				return FuncIsTestOfferedOverride();
			}
			SystemCapabilities? systemCapabilities=CardWait.IsOffered() ? ApiConnection.GetCapabilities() : null;
			return systemCapabilities!=null && ApiRouting.IsFeatureServed(systemCapabilities,ResourcePathLinks,FeatureTestDetails)
				&& ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.TestSystemProgramLink.OperationId });
		}

		///<summary>Asks the card company whether it knows the practice. values: as typed; a blank one is left out, and without any the stored ones are tested. Refused values are an answer (Passed false).
		///Throws ApiException.</summary>
		public static SystemProgramLinkTest Test(long programNum,long clinicNum,bool isSandbox,params (string name,string value)[] values) {
			Dictionary<string,string> dictValues=values.Where(x => ToTyped(x.value)!=null).ToDictionary(x => x.name,x => ToTyped(x.value)!);
			SystemProgramLinkTestRequest systemProgramLinkTestRequest=new SystemProgramLinkTestRequest { ClinicNum=Math.Max(clinicNum,0),IsSandbox=isSandbox };
			if(dictValues.Count>0) {
				systemProgramLinkTestRequest.Values=JsonSerializer.SerializeToElement(dictValues);
			}
			return LedgerCalls.GetSession().Send<SystemProgramLinkTest>(new ApiCall(ApiOperations.TestSystemProgramLink) { Timeout=_timeout,PathValues=LedgerCalls.Path("ProgramNum",programNum),
				Body=systemProgramLinkTestRequest }).Value!;
		}
		#endregion Test connection

		private static string? ToTyped(string text) {
			return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
		}
	}
}
