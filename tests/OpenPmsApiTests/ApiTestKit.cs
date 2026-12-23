// API-0: what the tests share: the test certificates (made once per run), a transport to the fake API, a clock the tests move, and the log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Security.Cryptography.X509Certificates;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

//The fake API listens on loopback ports and the certificates are made once for the run: the tests take turns.
[assembly: DoNotParallelize]

namespace OpenPmsApi.Tests {
	[TestClass]
	public static class ApiTestKit {
		private static TestPki? _testPki;

		public static TestPki Pki {
			get {
				return _testPki??throw new InvalidOperationException("The test certificates are made in AssemblyInitialize.");
			}
		}

		[AssemblyInitialize]
		public static void AssemblyInitialize(TestContext testContext) {
			OpenPmsDentalTests.TestCodePages.Register();
			//CA-GPO: no Group Policy root certificates, whatever the computer has, so a missing office CA means what it says.
			DataConnectionBase.OfficeCaGroupPolicy.FuncRootsForTests=() => new System.Collections.Generic.List<System.Security.Cryptography.X509Certificates.X509Certificate2>();
			_testPki=new TestPki();
		}

		[AssemblyCleanup]
		public static void AssemblyCleanup() {
			_testPki?.Dispose();
			_testPki=null;
		}

		public static FakeApiServer StartServer(X509Certificate2? x509Certificate2Server=null) {
			return new FakeApiServer(x509Certificate2Server??Pki.Server,Pki.Ca);
		}

		///<summary>A transport to address with the test client certificate and the office CA (or another collection), logging into listLog;
		///apiFailFast, when given, is told of each answer and each call that got none (PERF-FIX).</summary>
		public static ApiTransport CreateTransport(string address,List<string> listLog,TimeProvider? timeProvider=null,
			X509Certificate2Collection? x509Certificate2CollectionCa=null,ApiFailFast? apiFailFast=null)
		{
			ApiAddress apiAddress=ApiAddress.Parse(address);
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(
				x509Certificate2CollectionCa??Pki.GetOfficeCaCollection(),TimeProvider.System);
			Action<string> actionLog=line => {
				lock(listLog) {
					listLog.Add(line);
				}
			};
			HttpClient httpClient=ApiHttp.CreateHttpClient(apiAddress,Pki.Client,apiServerCertificateValidator,actionLog);
			return new ApiTransport(apiAddress,httpClient,apiServerCertificateValidator,actionLog,true,timeProvider,apiFailFast);
		}
	}

	///<summary>A clock the tests move by hand.</summary>
	public sealed class ManualTimeProvider:TimeProvider {
		private DateTimeOffset _dateTimeNow;
		private readonly object _lock=new object();

		public ManualTimeProvider() {
			_dateTimeNow=DateTimeOffset.UtcNow;
		}

		///<summary>Now, or three hours earlier in the last three hours of the day: for tests that let up to three hours pass and have something of "today",
		///which would become yesterday's when they run shortly before midnight.</summary>
		public static ManualTimeProvider MakeWithinTheDay() {
			ManualTimeProvider manualTimeProvider=new ManualTimeProvider();
			if(manualTimeProvider.GetLocalNow().TimeOfDay>=TimeSpan.FromHours(21)) {
				manualTimeProvider.Advance(TimeSpan.FromHours(-3));
			}
			return manualTimeProvider;
		}

		public override DateTimeOffset GetUtcNow() {
			lock(_lock) {
				return _dateTimeNow;
			}
		}

		public void Advance(TimeSpan timeSpan) {
			lock(_lock) {
				_dateTimeNow+=timeSpan;
			}
		}
	}
}
