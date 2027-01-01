// The routed side's connection to the trial's service: as ApiHttp makes it for a practice computer, but with the kit's certificate file, and with the recorder in between.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests {
	public static class RoutedConnection {
		///<summary>"1": the routed side also reads through the service, every area that the release reads so, in place of its database. For a run of its own: what an ordinary run compares is the saves, and a
		///difference is then a save's; here it can be a read's too.</summary>
		public const string VARIABLE_READS_ON="OPMS_API_TRIAL_READS_ON";
		private static volatile bool _isArranging;

		public static bool IsReadsOn => Environment.GetEnvironmentVariable(VARIABLE_READS_ON)=="1";

		///<summary>From here on this process sends to the service. The areas are on for this process alone (docs/specs/api-trial.md, section 6).</summary>
		public static RequestRecorder Connect(TrialSettings trialSettings,IReadOnlyCollection<ApiArea> collectionAreas) {
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(ApiServerCertificateValidator.LoadOfficeCa(trialSettings.PathCertificateAuthority),TimeProvider.System);
			X509Certificate2 x509Certificate2Client=X509CertificateLoader.LoadPkcs12FromFile(trialSettings.PathClientCertificate,trialSettings.PasswordClientCertificate);
			RequestRecorder requestRecorder=new RequestRecorder(trialSettings.DatabaseRouted.Mark,trialSettings.Address.BaseUri.AbsolutePath.TrimEnd('/'),
				ApiTls.CreateHandler(trialSettings.Address.Host,x509Certificate2Client,apiServerCertificateValidator.CertificateCheck,Console.Error.WriteLine));
			HttpClient httpClient=new HttpClient(requestRecorder) { BaseAddress=trialSettings.Address.BaseUri,Timeout=System.Threading.Timeout.InfiniteTimeSpan };
			httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OpenPmsDental");
			ApiConnection.TransportOverride=new ApiTransport(trialSettings.Address,httpClient,apiServerCertificateValidator,Console.Error.WriteLine,true,TimeProvider.System,ApiConnection.FailFast);
			requestRecorder.WaitUntilIdle(trialSettings.Address.BaseUri);//the mark, before anything is written
			ApiRouting.FuncIsRoutedOverride=x => !_isArranging && collectionAreas.Contains(x);
			if(IsReadsOn) {
				ApiRouting.FuncIsReadRoutedOverride=x => !_isArranging && ApiRouting.AreasReadOfRelease.Contains(x);
			}
			return requestRecorder;
		}

		///<summary>With the reads on, the lists in memory are asked of the service again: another user is signed in, or rows were written straight into the database, which no event tells.</summary>
		public static void ReadListsAgain() {
			if(IsReadsOn) {
				ApiLists.ListsOverride=new ListsInMemory(new ReferenceData(ApiConnection.GetSession),() => null);
				OpenPmsDentalBusiness.Cache.ClearCaches();
			}
		}

		///<summary>What an action needs is written straight into the database on both sides, as rows that were there before: only the action itself goes through the service, and the
		///program refuses to write a routed area's tables itself.</summary>
		public static void Arrange(Action action) {
			bool isArrangingBefore=_isArranging;//what is arranged may set a preference, which arranges by itself
			_isArranging=true;
			try {
				action();
			}
			finally {
				_isArranging=isArrangingBefore;
				if(!isArrangingBefore) {
					ReadListsAgain();
				}
			}
		}

		///<summary>The areas that this service does not serve to this build, each with what is missing; "" when it serves them all. A user must be signed in.</summary>
		///<param name="isClaimsTested">The claims are what the run is for: then the service must take part in the program's own sending of claims too (the feature ClaimsLegacySending), which a
		///trial lists before an office's service does.</param>
		public static string GetNotServed(IReadOnlyCollection<ApiArea> collectionAreas,bool isClaimsTested=false) {
			SystemCapabilities? systemCapabilities=ApiConnection.GetCapabilitiesOpening();
			if(systemCapabilities==null) {
				return "The service's capabilities could not be read.";
			}
			HashSet<string> hashSetListed=ApiRouting.GetOperationsListed(systemCapabilities);
			List<string> listNotServed=collectionAreas.Where(x => !ApiRouting.IsAreaServed(systemCapabilities,x)).Select(x => {
				string[] arrayMissing=ApiRouting.GetOperationIds(x).Where(y => !hashSetListed.Contains(y)).ToArray();
				return x+" is not served: "+(arrayMissing.Length==0 ? "its feature is not listed" : string.Join(", ",arrayMissing));
			}).ToList();
			if(isClaimsTested && !ApiRouting.IsFeatureServed(systemCapabilities,ApiClaims.ResourcePath,ApiClaims.FeatureLegacySending)) {
				listNotServed.Add("the program's own sending of claims is not served: "+ApiClaims.FeatureLegacySending+" is not listed");
			}
			else if(isClaimsTested && !ApiRouting.IsServed(systemCapabilities,ApiClaims.OperationIdsLegacySending)) {
				listNotServed.Add("the program's own sending of claims is not served: "+string.Join(", ",ApiClaims.OperationIdsLegacySending.Where(x => !hashSetListed.Contains(x))));
			}
			return string.Join("; ",listNotServed);
		}
	}
}
