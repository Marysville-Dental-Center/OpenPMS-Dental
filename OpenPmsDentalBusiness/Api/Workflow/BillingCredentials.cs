// OS-BILLING (docs/specs/od-service-jobs-api.md, section 7; owner 2026-12-12, "Desk card charges stay in the program"): the card processors' credentials
// kept in both places. The setup windows of PayConnect, EdgeExpress, X-Charge and Global Payments V2 save the program's own encrypted copy as before
// (for the charges, refunds and voids at the desk) and send a changed credential to the OpenPMS API (setSystemProgramLinkCredentials), whose copy
// charges the recurring charges; their Test also asks the API's test (testSystemProgramLink) where the API offers one. A credential's value is never
// logged, kept or read back; the log gets the program, the clinic number and the credentials' names only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;

namespace OpenPmsDentalBusiness.Api.Workflow {
	///<summary>One credential of a card processor: its name in the API (the specification's CredentialNames), the program link property that holds the
	///program's copy, and whether only the practice's value exists (no clinic's own).</summary>
	public sealed class BillingCredential {
		public string Name { get; }
		public string PropertyDesc { get; }
		public bool IsPracticeOnly { get; }

		public BillingCredential(string name,string propertyDesc,bool isPracticeOnly=false) {
			Name=name;
			PropertyDesc=propertyDesc;
			IsPracticeOnly=isPracticeOnly;
		}
	}

	///<summary>The values of one clinic's credentials to send: each name with its value, null clearing it (the clinic then uses the default).</summary>
	public sealed class BillingCredentialChange {
		public long ClinicNum { get; }
		public Dictionary<string,string?> DictValues { get; }=new Dictionary<string,string?>(StringComparer.Ordinal);

		public BillingCredentialChange(long clinicNum) {
			ClinicNum=clinicNum;
		}
	}

	///<summary>The card processors' credentials (pure functions, and the two calls through a session).</summary>
	public static class BillingCredentials {
		///<summary>The longest value the program sends; a longer one is refused by the window's own checks before.</summary>
		public const int ValueLengthMax=500;
		public const string CodeTestNotOffered="test_not_offered";

		///<summary>The credentials of a card processor program link, or an empty list for any other program.</summary>
		public static List<BillingCredential> GetCredentials(ProgramName programName) {
			switch(programName) {
				case ProgramName.PayConnect:
					return new List<BillingCredential> {
						new BillingCredential("ApiKey",PayConnect.ProgramProperties.ApiKey,true),
						new BillingCredential("Secret",PayConnect.ProgramProperties.ApiSecret),
					};
				case ProgramName.EdgeExpress:
					return new List<BillingCredential> {
						new BillingCredential("XWebID",ProgramProperties.PropertyDescs.EdgeExpress.XWebID),
						new BillingCredential("AuthKey",ProgramProperties.PropertyDescs.EdgeExpress.AuthKey),
						new BillingCredential("TerminalID",ProgramProperties.PropertyDescs.EdgeExpress.TerminalID),
					};
				case ProgramName.Xcharge:
					return new List<BillingCredential> {
						new BillingCredential("XWebID","XWebID"),
						new BillingCredential("AuthKey","AuthKey"),
						new BillingCredential("TerminalID","TerminalID"),
					};
				case ProgramName.MeetInTheCloud:
					return new List<BillingCredential> {
						new BillingCredential("AppId",GlobalPaymentsV2.PropAppId),
						new BillingCredential("AppKey",GlobalPaymentsV2.PropAppKey),
					};
				default:
					return new List<BillingCredential>();
			}
		}

		///<summary>Whether the API offers a test of the processor's credentials (PayConnect and Global Payments V2; EdgeExpress and X-Charge answer
		///test_not_offered, as the program has no test for them).</summary>
		public static bool IsTestOffered(ProgramName programName) {
			return programName==ProgramName.PayConnect || programName==ProgramName.MeetInTheCloud;
		}

		///<summary>The program's copy of the credentials, read from the program link's properties: (clinic, name) to the plain value, "" when blank.
		///Null for a value that does not decrypt, or that the OpenPMS API did not tell: one is stored, and what it is is not known here.</summary>
		public static Dictionary<(long clinicNum,string name),string?> Read(ProgramName programName,IEnumerable<ProgramProperty> enumerableProperties) {
			Dictionary<(long clinicNum,string name),string?> dictValues=new Dictionary<(long clinicNum,string name),string?>();
			List<BillingCredential> listCredentials=GetCredentials(programName);
			foreach(ProgramProperty programProperty in enumerableProperties) {
				BillingCredential? billingCredential=listCredentials.FirstOrDefault(x => x.PropertyDesc==programProperty.PropertyDesc);
				if(billingCredential==null || (billingCredential.IsPracticeOnly && programProperty.ClinicNum!=0)) {
					continue;
				}
				SecretReadResult secretReadResult=SecretValue.ReadProperty(programProperty,LegacyPolicy.AcceptPlaintext);
				bool isKnown=secretReadResult.Status!=SecretReadStatus.Unreadable && secretReadResult.Status!=SecretReadStatus.NotTold;
				dictValues[(programProperty.ClinicNum,billingCredential.Name)]=isKnown ? secretReadResult.PlainText.Trim() : null;
			}
			return dictValues;
		}

		///<summary>What changed between the program's copy before the window's Save and after, per clinic (Headquarters first): a value set or changed is
		///sent, a value made blank or removed is sent as null (cleared). One that was not known before is sent when a new one was typed; what
		///cannot be told is in GetNotKnown and never sent.</summary>
		public static List<BillingCredentialChange> GetChanges(Dictionary<(long clinicNum,string name),string?> dictBefore,
			Dictionary<(long clinicNum,string name),string?> dictAfter)
		{
			HashSet<(long clinicNum,string name)> hashSetNotKnown=new HashSet<(long clinicNum,string name)>(GetNotKnown(dictBefore,dictAfter));
			Dictionary<long,BillingCredentialChange> dictChanges=new Dictionary<long,BillingCredentialChange>();
			foreach((long clinicNum,string name) key in dictBefore.Keys.Union(dictAfter.Keys)) {
				bool isKnownBefore=!dictBefore.TryGetValue(key,out string? before) || before!=null;
				bool isKnownAfter=!dictAfter.TryGetValue(key,out string? after) || after!=null;
				if(!isKnownAfter || hashSetNotKnown.Contains(key)) {
					continue;
				}
				string valueAfter=after??"";
				if(isKnownBefore && string.Equals(before??"",valueAfter,StringComparison.Ordinal)) {
					continue;
				}
				if(valueAfter.Length>ValueLengthMax) {
					continue;//Not a value the program could have saved through its window; never sent.
				}
				if(!dictChanges.TryGetValue(key.clinicNum,out BillingCredentialChange? billingCredentialChange)) {
					billingCredentialChange=new BillingCredentialChange(key.clinicNum);
					dictChanges[key.clinicNum]=billingCredentialChange;
				}
				billingCredentialChange.DictValues[key.name]=valueAfter=="" ? null : valueAfter;
			}
			return dictChanges.Values.OrderBy(x => x.ClinicNum).ToList();
		}

		///<summary>The saved credentials of which nobody can tell whether the window's Save changed them: not known before and blank or gone now, since a window shows a value that it can't read as blank; or
		///known before and no longer. Nothing of them is sent, and the window says so (GetNotKnownText). One that is not known on both sides was left alone.</summary>
		public static List<(long clinicNum,string name)> GetNotKnown(Dictionary<(long clinicNum,string name),string?> dictBefore,Dictionary<(long clinicNum,string name),string?> dictAfter) {
			List<(long clinicNum,string name)> listNotKnown=new List<(long clinicNum,string name)>();
			foreach((long clinicNum,string name) key in dictBefore.Keys.Union(dictAfter.Keys)) {
				bool isKnownBefore=!dictBefore.TryGetValue(key,out string? before) || before!=null;
				bool isKnownAfter=!dictAfter.TryGetValue(key,out string? after) || after!=null;
				if((!isKnownBefore && isKnownAfter && (after??"")=="") || (isKnownBefore && (before??"")!="" && !isKnownAfter)) {
					listNotKnown.Add(key);
				}
			}
			return listNotKnown.OrderBy(x => x.clinicNum).ThenBy(x => x.name,StringComparer.Ordinal).ToList();
		}

		///<summary>Whether the API takes the credentials of a card processor: setSystemProgramLinkCredentials served, and RecurringCharges listed
		///on /workflow/jobs (the only work the API does with them, with EdgeExpress's reconciliation).</summary>
		public static bool IsSendServed(SystemCapabilities? systemCapabilities) {
			return systemCapabilities!=null && ApiRouting.IsApiVersionSupported(systemCapabilities.ApiVersion)
				&& BillingChargesClient.IsServed(systemCapabilities,BillingChargeTool.RecurringCharges)
				&& ApiRouting.IsServed(systemCapabilities,new[] { ApiOperations.SetSystemProgramLinkCredentials.OperationId });
		}

		///<summary>Whether the API's test can be asked for (testSystemProgramLink served).</summary>
		public static bool IsTestServed(SystemCapabilities? systemCapabilities) {
			return IsSendServed(systemCapabilities) && ApiRouting.IsServed(systemCapabilities!,new[] { ApiOperations.TestSystemProgramLink.OperationId });
		}

		///<summary>Sends one clinic's changed credentials (setSystemProgramLinkCredentials). Throws ApiException.</summary>
		public static void Send(ApiSession apiSession,long programNum,BillingCredentialChange billingCredentialChange) {
			if(billingCredentialChange.DictValues.Count==0) {
				return;
			}
			SystemProgramLinkCredentialsSet systemProgramLinkCredentialsSet=new SystemProgramLinkCredentialsSet {
				ClinicNum=billingCredentialChange.ClinicNum,
				Values=JsonSerializer.SerializeToElement(billingCredentialChange.DictValues),
			};
			apiSession.Send<SystemProgramLink>(new ApiCall(ApiOperations.SetSystemProgramLinkCredentials) {
				PathValues=new Dictionary<string,long> { { "ProgramNum",programNum } },Body=systemProgramLinkCredentialsSet });
			ApiLog.Write("OS-BILLING: program link "+programNum.ToString(CultureInfo.InvariantCulture)+" credentials sent for clinic "
				+billingCredentialChange.ClinicNum.ToString(CultureInfo.InvariantCulture)+": "
				+string.Join(",",billingCredentialChange.DictValues.Keys.OrderBy(x => x,StringComparer.Ordinal))+".");
		}

		///<summary>The API's test of the values typed (not saved yet) for a clinic (testSystemProgramLink). Throws ApiException.</summary>
		public static SystemProgramLinkTest Test(ApiSession apiSession,long programNum,long clinicNum,IReadOnlyDictionary<string,string> dictValues) {
			SystemProgramLinkTestRequest systemProgramLinkTestRequest=new SystemProgramLinkTestRequest { ClinicNum=clinicNum };
			Dictionary<string,string> dictSent=dictValues.Where(x => !string.IsNullOrWhiteSpace(x.Value)).ToDictionary(x => x.Key,x => x.Value.Trim());
			if(dictSent.Count>0) {
				systemProgramLinkTestRequest.Values=JsonSerializer.SerializeToElement(dictSent);
			}
			return apiSession.Send<SystemProgramLinkTest>(new ApiCall(ApiOperations.TestSystemProgramLink) {
				PathValues=new Dictionary<string,long> { { "ProgramNum",programNum } },Body=systemProgramLinkTestRequest }).Value!;
		}

		///<summary>The line the window adds after its own test: the API's result.</summary>
		public static string GetTestText(SystemProgramLinkTest systemProgramLinkTest) {
			string message=ApiTransport.CleanText(systemProgramLinkTest.Message??"",300);
			return (systemProgramLinkTest.Passed ? "The OpenPMS API's test passed." : "The OpenPMS API's test failed.")+(message=="" ? "" : " "+message);
		}

		///<summary>What the window says of GetNotKnown. funcGetClinic: a clinic's name, blank for an office without clinics.</summary>
		public static string GetNotKnownText(IEnumerable<(long clinicNum,string name)> enumerableNotKnown,Func<long,string> funcGetClinic) {
			IEnumerable<string> enumerableNames=enumerableNotKnown.Select(x => {
				string clinic=funcGetClinic(x.clinicNum);
				return GetLabel(x.name)+(clinic=="" ? "" : " ("+clinic+")");
			});
			return "These saved credentials can't be read on this computer, so they were not sent to the OpenPMS API: "+string.Join(", ",enumerableNames)+".\r\n"
				+"The recurring charges go on with the ones the OpenPMS API has. To change them, type them here again and Save.";
		}

		///<summary>A credential's name as the setup windows write it.</summary>
		private static string GetLabel(string name) {
			switch(name) {
				case "ApiKey":
					return "API Key";
				case "Secret":
					return "API Secret";
				case "XWebID":
					return "XWeb ID";
				case "AuthKey":
					return "Auth Key";
				case "TerminalID":
					return "Terminal ID";
				case "AppId":
					return "App ID";
				case "AppKey":
					return "App Key";
				default:
					return name;
			}
		}

		///<summary>What the window says when the program's copy was saved but the API's was not.</summary>
		public static string GetNotSentText(string reason) {
			return "The credentials were saved in Open PMS, for the charges at the desk, but not sent to the OpenPMS API, which charges the recurring "
				+"charges: "+reason+"\r\nUntil they are sent, the recurring charges use the credentials the OpenPMS API had. Enter them again and Save "
				+"when the OpenPMS API answers.";
		}
	}
}
