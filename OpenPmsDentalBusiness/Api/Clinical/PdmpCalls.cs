// READS-L1 (docs/port-notes/READS-L1.md, "A patient's prescription monitoring report"): the state's service asked by the OpenPMS API: the report of a patient, the check of the setup, and the client
// certificate. This computer gets no password and no certificate. While the server's switch for it is off (409 not_by_server) the program asks the service itself, as without the API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using CodeBase.VendorDirect;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class PdmpCalls {
		public const string CodeNotByServer="not_by_server";
		public const string StateReport="Report";
		public const string StateNoReport="NoReport";
		public const string StateDisallowed="Disallowed";
		public const string StateRefused="Refused";
		///<summary>The server waits 30 seconds for the service. The two questions to it are never repeated by the program (ApiOperation.IsNeverRepeated): each stays on the state's record.</summary>
		public static readonly TimeSpan Timeout=TimeSpan.FromSeconds(60);

		public static IReadOnlyList<ApiOperation> Operations { get; }=new[] { ApiOperations.RequestPdmpReport,ApiOperations.OpenPdmpReport,ApiOperations.TestPdmpSetup,ApiOperations.ImportPdmpCertificate,
			ApiOperations.GetProgramWhole };

		///<summary>Whether the server is asked first. Sends nothing.</summary>
		public static bool IsOn() {
			return ApiRouting.IsReadInThisBuild(ApiArea.ReferenceData);
		}

		///<summary>Asks the service about the patient, once. Null when the server doesn't make these calls. An answer that is no report throws, as every refusal: PdmpException, with words for the user.</summary>
		public static PdmpReport? Request(string progName,long patNum,long clinicNum) {
			PdmpReport? pdmpReport=null;
			try {
				pdmpReport=ClinicalCalls.GetSession().Send<PdmpReport>(new ApiCall(ApiOperations.RequestPdmpReport) { Timeout=Timeout,IsAnswerSecret=true,
					Body=new RequestPdmpReportRequest { PatNum=patNum,ProgName=progName,ClinicNum=clinicNum } }).Value!;
			}
			catch(ApiException ex) when(ex.Code==CodeNotByServer) {
				return null;
			}
			catch(ApiException ex) {
				throw ToPdmpException(ex,progName);
			}
			CheckState(pdmpReport,progName);
			if(progName==ProgramName.PDMP.ToString()) {
				if(pdmpReport.State==StateNoReport) {
					throw new PdmpException(PdmpErrorKind.VendorError,string.IsNullOrWhiteSpace(pdmpReport.Message) ? Lans.g("PDMP","No report was returned.") : Clean(pdmpReport.Message));
				}
				CheckAddress(pdmpReport.Url,progName);
			}
			return pdmpReport;
		}

		///<summary>The address of the whole report, for a window at once, and once. The server has recorded that it was opened. Throws PdmpException.</summary>
		public static string Open(string progName,string queryID) {
			PdmpReport pdmpReport;
			try {
				pdmpReport=ClinicalCalls.GetSession().Send<PdmpReport>(new ApiCall(ApiOperations.OpenPdmpReport) { Timeout=Timeout,IsAnswerSecret=true,Body=new OpenPdmpReportRequest { QueryID=queryID } }).Value!;
			}
			catch(ApiException ex) {
				throw ToPdmpException(ex,progName);
			}
			CheckState(pdmpReport,progName);
			CheckAddress(pdmpReport.Url,progName);
			return pdmpReport.Url!.Trim();
		}

		private static void CheckState(PdmpReport pdmpReport,string progName) {
			if(pdmpReport.State==StateReport || pdmpReport.State==StateNoReport) {
				return;
			}
			string lan=progName==ProgramName.Bamboo.ToString() ? "Bamboo" : "PDMP";
			string text=PDMPBamboo.MakeErrorText(Clean(pdmpReport.Message),pdmpReport.Details.Select(Clean).ToArray(),Clean(pdmpReport.Source),lan);
			throw pdmpReport.State==StateDisallowed ? new PdmpException(PdmpErrorKind.Disallowed,text+PdmpHttp.MessageSearchPortal) : new PdmpException(PdmpErrorKind.VendorError,text);
		}

		private static void CheckAddress(string? url,string progName) {
			string lan=progName==ProgramName.Bamboo.ToString() ? "Bamboo" : "PDMP";
			if(string.IsNullOrWhiteSpace(url)) {
				throw new PdmpException(PdmpErrorKind.VendorError,Lans.g(lan,"No report was returned."));
			}
			VendorUrlProblem vendorUrlProblem=VendorUrlPolicy.Check(url!.Trim());
			if(vendorUrlProblem!=VendorUrlProblem.None) {
				throw new PdmpException(PdmpErrorKind.UrlRefused,Lans.g(lan,"The report address was refused.")+" "+VendorUrlPolicy.Describe(vendorUrlProblem));
			}
		}

		///<summary>What Check setup shows, with the settings as they are saved. Null when the server doesn't make these calls. Throws PdmpException.</summary>
		public static List<PdmpSetupCheckItem>? CheckSetup(string progName,long clinicNum) {
			PdmpSetupTested pdmpSetupTested;
			try {
				pdmpSetupTested=ClinicalCalls.GetSession().Send<PdmpSetupTested>(new ApiCall(ApiOperations.TestPdmpSetup) { Timeout=Timeout,
					Body=new TestPdmpSetupRequest { ProgName=progName,ClinicNum=clinicNum } }).Value!;
			}
			catch(ApiException ex) when(ex.Code==CodeNotByServer) {
				return null;
			}
			catch(ApiException ex) {
				throw new PdmpException(GetKind(ex.Code),GetText(ex,progName,isPatientAsked:false),ex.Status,ex.GetType().Name);
			}
			return pdmpSetupTested.Items.Select(x => new PdmpSetupCheckItem(x.Level=="Ok" ? PdmpSetupCheckLevel.Ok : x.Level=="Warning" ? PdmpSetupCheckLevel.Warning : PdmpSetupCheckLevel.Error,
				(string.IsNullOrEmpty(x.StateAbbr) ? "" : (PdmpProperty.DictLogicoyStates.TryGetValue(x.StateAbbr!,out string? state) ? state : Clean(x.StateAbbr))+": ")+Clean(x.Message))).ToList();
		}

		///<summary>The setup's line about the client certificate of a clinic, in the words of PdmpProperty.GetCertificateStatusText: the server reads it, so this computer needs none of it. Null when the
		///server tells nothing about it. Throws ApiException.</summary>
		public static string? GetCertificateText(long programNum,long clinicNum,DateTime dateTimeUtcNow) {
			List<ProgramClientCertificate>? listCertificates=ClinicalCalls.GetSession().Send<ProgramWhole>(new ApiCall(ApiOperations.GetProgramWhole) {
				PathValues=SetupListCalls.Path("ProgramNum",programNum) }).Value!.ClientCertificates;
			//A clinic without settings of its own has the practice's.
			ProgramClientCertificate? certificate=listCertificates?.FirstOrDefault(x => x.ClinicNum==clinicNum)??listCertificates?.FirstOrDefault(x => x.ClinicNum==0);
			if(certificate==null) {
				return null;
			}
			switch(certificate.Problem) {
				case "not_set": return PdmpCertificate.MessageNotSet;
				case "on_computer": return GetTextOnComputer();
				case "unreadable": return Lans.g("PDMP","The client certificate in Setup could not be opened. Import it again.");
			}
			DateTime? dateEnds=certificate.NotAfter?.LocalDateTime;
			string text=Clean(certificate.Subject);
			if(!string.IsNullOrWhiteSpace(certificate.Issuer)) {
				text+="; "+Lans.g("PDMP","issued by")+" "+Clean(certificate.Issuer);
			}
			if(dateEnds!=null) {
				text+="; "+Lans.g("PDMP","expires")+" "+dateEnds.Value.ToShortDateString();
			}
			text+="; "+certificate.Thumbprint;
			if(string.IsNullOrEmpty(certificate.Problem) && certificate.NotAfter?.UtcDateTime<dateTimeUtcNow.AddDays(PdmpCertificate.DaysWarnBeforeExpiry)) {
				text+=" ("+Lans.g("PDMP","expires soon")+")";
			}
			switch(certificate.Problem) {
				case null:
				case "": return text;
				case "no_private_key": return text+" - "+Lans.g("PDMP","The certificate has no private key. Use the .pfx or .p12 file that includes the key.");
				case "not_yet_valid": return text+" - "+Lans.g("PDMP","The certificate is not valid until")+" "+certificate.NotBefore?.LocalDateTime.ToShortDateString()+".";
				case "expired": return text+" - "+Lans.g("PDMP","The certificate expired on")+" "+dateEnds?.ToShortDateString()+".";
				case "not_for_client_sign_in": return text+" - "+Lans.g("PDMP","The certificate is not issued for client authentication.");
				default: return text+" - "+Lans.g("PDMP","The server can't use this certificate.");
			}
		}

		private static string GetTextOnComputer() {
			return Lans.g("PDMP","The client certificate is in a computer's own certificate store, where the server can't use it. Import it in Setup > Program Links > Bamboo, Client Certificate.");
		}

		///<summary>Stores the client certificate in the link, checked by the server, which writes the line in the audit trail. Nothing of it is kept here, so a press after a lost answer imports it again,
		///which changes nothing. Throws ApiException.</summary>
		public static ProgramClientCertificate ImportCertificate(long clinicNum,byte[] arrayPkcs12,string password) {
			return SetupListCalls.Send<ProgramClientCertificate>(new ApiCall(ApiOperations.ImportPdmpCertificate) {
				Body=new ImportPdmpCertificateRequest { ClinicNum=clinicNum,Pkcs12=Convert.ToBase64String(arrayPkcs12),Password=password } }).Value!;
		}

		#region Words
		private static string Clean(string? text) {
			return ApiTransport.CleanText(text,2000);
		}

		private static PdmpException ToPdmpException(ApiException apiException,string progName) {
			return new PdmpException(GetKind(apiException.Code),GetText(apiException,progName),apiException.Status,apiException.GetType().Name);
		}

		private static PdmpErrorKind GetKind(string code) {
			switch(code) {
				case "pdmp_unreachable": return PdmpErrorKind.Unreachable;
				case "pdmp_unexpected": return PdmpErrorKind.MalformedResponse;
				case "pdmp_busy": return PdmpErrorKind.ServiceUnavailable;
				case "credentials_refused": return PdmpErrorKind.Unauthorized;
				case "certificate_refused": return PdmpErrorKind.CertificateRejected;
				case "link_off":
				case "certificate_on_computer": return PdmpErrorKind.NotConfigured;
				default: return PdmpErrorKind.HttpError;
			}
		}

		///<summary>A refusal in words for the user. isPatientAsked: the call was a question about a patient, which counts.</summary>
		public static string GetText(ApiException apiException,string progName,bool isPatientAsked=true) {
			switch(apiException.Code) {
				case "link_off":
					return progName+Lans.g("PDMP"," must be enabled in Program Links.");
				case "no_provider":
					return Lans.g("PDMP","Logged in user must be associated with a provider to access this feature.");
				case "pdmp_unreachable":
					return PdmpHttp.MessageUnreachable;
				case "pdmp_unexpected":
					return PdmpHttp.MessageMalformed;
				case "pdmp_busy":
					return PdmpHttp.MessageUnavailable;
				case "credentials_refused":
					return PdmpHttp.MessageUnauthorized;
				case "certificate_refused":
					return PdmpHttp.MessageCertificateRejected;
				case "certificate_on_computer":
					return GetTextOnComputer();
				case "pdmp_query_ended":
					return Lans.g("PDMP","The time to open this report is over. Start again from the patient's chart.");
				case "audit_unavailable":
					return Lans.g("PDMP","The service was not asked, because the server could not enter the question in its log. Try again later.");
				case "record_failed":
					return Lans.g("PDMP","The report can't be shown, because the server could not record that it was opened. The state's service was asked, and each question is kept on its record.");
			}
			if(apiException.Status==422 && apiException.FieldErrors.Count>0) {
				return string.Join("\r\n",apiException.FieldErrors.Select(x => GetText(x,progName)).Distinct());
			}
			if(isPatientAsked && apiException.IsMaybeDone) {
				return Lans.g("PDMP","No answer came. The state's service may have been asked already, and each question is kept on its record. Ask again only if you need the report.");
			}
			return apiException.Message;
		}

		private static string GetText(ApiFieldError apiFieldError,string progName) {
			string hint=" "+Lans.g("PDMP","Set it in Setup > Program Links >")+" "+progName+".";
			switch(apiFieldError.Field) {
				case "Provider.DEANum":
					return Lans.g("PDMP","DEA number is required for provider.")+" "+Lans.g("PDMP","DEA number must be comprised of 9 alphanumeric characters.");
				case "Provider.StateLicense":
					return Lans.g("PDMP","Provider's State License Number or Rx ID is required.");
				case "Provider.Name":
					return Lans.g("PDMP","Provider must have a first and last name.");
				case "Provider.StateWhereLicensed":
					return Lans.g("PDMP","State Where Licensed is invalid for user's provider.");
				case "Patient.Birthdate":
					return Lans.g("PDMP","Patient's birthday is invalid.");
				case "Patient.Address":
				case "Patient.City":
				case "Patient.State":
					return Lans.g("PDMP","Patient's full address is required");
				case "Patient.Zip":
					return Lans.g("PDMP","Patient's zipcode is invalid");
				case "Patient.SSN":
					return Lans.g("PDMP","Patient's social security number is required.");
				case "Program.Url":
					return Lans.g("PDMP","Program url is not valid.")+hint;
				case "Program.Credentials":
					return Lans.g("PDMP","Username and password are required.")+hint;
				case "Program.Certificate":
					return Lans.g("PDMP","The client certificate in Setup could not be opened. Import it again.")+hint;
			}
			return apiFieldError.Message;
		}
		#endregion Words
	}
}
