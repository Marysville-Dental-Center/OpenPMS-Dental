// UPDATE-API (docs/specs/update-through-api.md, sections 2 and 3): the updater reads the published release from the service, from a stand-in for it: the same installation as from the database, one
// source for the whole of it, downloads that break off, a service that asks to wait, a release that is replaced, and a server that offers what this computer must not take.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalUpdater;

namespace UpdaterServiceTests {
	///<summary>The service's three operations over the rows of a TestRelease.</summary>
	internal class ReleaseServer:HttpMessageHandler {
		private readonly MemoryUpdaterDatabase _database;
		public readonly List<string> ListAsked=new List<string>();
		public string UpdateComputerName="";
		///<summary>Asked first, with the path: an answer of its own, or null for the ordinary one. May throw.</summary>
		public Func<string,HttpResponseMessage?>? FuncBefore;

		public ReleaseServer(MemoryUpdaterDatabase database) {
			_database=database;
		}

		public byte[] Archive {
			get { return Convert.FromBase64String(_database.DictSegments[ForkReleasePartTypeNumber.ProgramSegment][0]); }
		}

		public static HttpResponseMessage Refuse(int status,string code,int retryAfter=0) {
			HttpResponseMessage httpResponseMessage=Json(new { type="about:blank",title="Refused",status,code },status);
			if(retryAfter>0) {
				httpResponseMessage.Headers.RetryAfter=new RetryConditionHeaderValue(TimeSpan.FromSeconds(retryAfter));
			}
			return httpResponseMessage;
		}

		private static HttpResponseMessage Json(object value,int status=200) {
			return new HttpResponseMessage((HttpStatusCode)status) { Content=new StringContent(JsonSerializer.Serialize(value),Encoding.UTF8,"application/json") };
		}

		protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) {
			return System.Threading.Tasks.Task.FromResult(Send(request,cancellationToken));
		}

		protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken cancellationToken) {
			string path=request.RequestUri!.AbsolutePath.Substring("/api/v1/".Length);
			ListAsked.Add(path+(request.Headers.Range==null ? "" : " "+request.Headers.Range));
			HttpResponseMessage? httpResponseMessageBefore=FuncBefore?.Invoke(path);
			if(httpResponseMessageBefore!=null) {
				return httpResponseMessageBefore;
			}
			switch(path) {
				case "programstatus":
					return Json(new { UpdateComputerName,UpdateServerName="SERVER1" });
				case "programrelease": {
					string? manifest=_database.DictParts.TryGetValue(ForkReleasePartTypeNumber.ProgramManifest,out string? value) ? value : null;
					string eTag="\""+Hash(Encoding.UTF8.GetBytes(string.Concat(_database.DictParts.OrderBy(x => x.Key).Select(x => x.Value))))+"\"";
					if(request.Headers.IfNoneMatch.ToString()==eTag) {
						return new HttpResponseMessage(HttpStatusCode.NotModified);
					}
					HttpResponseMessage httpResponseMessage=Json(new { ReleaseVersion="",BuildId="",Manifest=manifest,
						Signature=_database.DictParts.TryGetValue(ForkReleasePartTypeNumber.ProgramManifestSignature,out string? signature) ? signature : null,RuntimeManifest=(string?)null,ReleaseKey=(string?)null,
						Program=manifest==null ? null : new { Sha256=Hash(Archive),Size=Archive.Length },Runtime=(object?)null });
					httpResponseMessage.Headers.ETag=new EntityTagHeaderValue(eTag);
					return httpResponseMessage;
				}
				case "programrelease/Files": {
					byte[] arrayArchive=Archive;
					if(request.RequestUri.Query!="?Sha256="+Hash(arrayArchive)) {
						return Refuse(404,"release_replaced");
					}
					RangeItemHeaderValue range=request.Headers.Range!.Ranges.Single();
					HttpResponseMessage httpResponseMessage=new HttpResponseMessage(HttpStatusCode.PartialContent) {
						Content=new ByteArrayContent(arrayArchive,(int)range.From!.Value,(int)(range.To!.Value-range.From.Value+1)) };
					httpResponseMessage.Content.Headers.ContentRange=new ContentRangeHeaderValue(range.From.Value,range.To.Value,arrayArchive.Length);
					httpResponseMessage.Headers.ETag=new EntityTagHeaderValue("\""+Hash(arrayArchive)+"\"");
					return httpResponseMessage;
				}
				default:
					return Refuse(404,"not_found");
			}
		}

		public static string Hash(byte[] arrayBytes) {
			return Convert.ToHexString(SHA256.HashData(arrayBytes)).ToLowerInvariant();
		}
	}

	[TestClass]
	public class ApiReleaseSourceTests {
		private static readonly UpdateCaller _updateCaller=new UpdateCaller { ProcessId=4242,SessionId=2 };
		private readonly List<TimeSpan> _listWaits=new List<TimeSpan>();
		private readonly List<string> _listLog=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			UpdaterReleaseSources.FuncIsApiAskedOverride=() => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			UpdaterReleaseSources.FuncIsApiAskedOverride=null;
		}

		private ApiReleaseSource? Open(ReleaseServer releaseServer) {
			return ApiReleaseSource.TryOpen(new HttpClient(releaseServer,false) { BaseAddress=new Uri("https://pms.example.com/api/v1/") },_listWaits.Add,_listLog.Add);
		}

		///<summary>A runner that asks the server first, and else the database, if there is one.</summary>
		private UpdateRunner NewRunner(TestRelease testRelease,ReleaseServer releaseServer,IUpdaterDatabase? updaterDatabase=null) {
			return new UpdateRunner(testRelease.FolderProgram,testRelease.FolderTemp,() => UpdaterReleaseSources.Open(() => ApiUpdaterDatabase.From(Open(releaseServer)),() => updaterDatabase),
				new OfficeKeyTrust(testRelease.TrustedKeyStore),testRelease.Inspector,testRelease.Launcher,x => x=="THIS-PC",testRelease.ListLog.Add,folder => testRelease.Installed);
		}

		private static string Prepare(UpdateRunner updateRunner,out PreparedUpdate? preparedUpdate) {
			return updateRunner.Prepare(_updateCaller,out preparedUpdate).Format();
		}

		///<summary>The database is asked only when the API has no answer.</summary>
		[TestMethod]
		public void InThisBuild_TheApiIsAskedFirst() {
			UpdaterReleaseSources.FuncIsApiAskedOverride=null;
			MemoryUpdaterDatabase fromApi=new MemoryUpdaterDatabase();
			MemoryUpdaterDatabase database=new MemoryUpdaterDatabase();
			Assert.AreSame(fromApi,UpdaterReleaseSources.Open(() => fromApi,() => throw new InvalidOperationException("asked")));
			Assert.AreSame(database,UpdaterReleaseSources.Open(() => null,() => database));
			Assert.IsNull(UpdaterReleaseSources.Open(() => null,() => null));
		}

		[TestMethod]
		public void FromTheService_TheSameInstallation_AsFromTheDatabase() {
			using TestRelease testRelease=new TestRelease("api-same");
			ReleaseServer releaseServer=new ReleaseServer(testRelease.Database);
			UpdateRunner updateRunner=NewRunner(testRelease,releaseServer);
			Assert.AreEqual("ok installing",Prepare(updateRunner,out PreparedUpdate? preparedUpdate),string.Join("\r\n",testRelease.ListLog));
			Assert.AreEqual(ReleaseInstallOutcome.Installed,updateRunner.Install(preparedUpdate!,_updateCaller));
			Assert.AreEqual(testRelease.Manifest.BuildId,ForkReleases.ComputeBuildId(testRelease.FolderProgram));
			Assert.AreEqual("programrelease programstatus programrelease/Files bytes=0-"+(releaseServer.Archive.Length-1)+" programrelease",string.Join(" ",releaseServer.ListAsked),
				"The release, whether a publish is running, its files, and whether it is still the same.");
		}

		[TestMethod]
		public void AServiceThatCannotBeTheSource_LeavesItToTheDatabase_Whole() {
			foreach(Func<string,HttpResponseMessage?> func in new Func<string,HttpResponseMessage?>[] { x => ReleaseServer.Refuse(404,"not_found"),x => ReleaseServer.Refuse(503,"store_unavailable"),
				x => ReleaseServer.Refuse(403,"client_unregistered"),x => throw new HttpRequestException("no connection"),x => new HttpResponseMessage(HttpStatusCode.OK) { Content=new StringContent("<html>") } })
			{
				using TestRelease testRelease=new TestRelease("api-older");
				ReleaseServer releaseServer=new ReleaseServer(testRelease.Database) { FuncBefore=func };
				Assert.AreEqual("ok installing",Prepare(NewRunner(testRelease,releaseServer,testRelease.Database),out _),string.Join("\r\n",testRelease.ListLog));
				CollectionAssert.AreEqual(new[] { "programrelease" },releaseServer.ListAsked,"Asked once, and then nothing from there.");
				Assert.AreEqual("refused no-database",Prepare(NewRunner(testRelease,releaseServer),out _),"Without the database: the program stays as it is.");
			}
		}

		[TestMethod]
		public void AfterTheServiceAnswered_TheDatabaseIsNotAsked_WhateverHappens() {
			using TestRelease testRelease=new TestRelease("api-notmixed");
			ReleaseServer releaseServer=new ReleaseServer(testRelease.Database) { FuncBefore=x => x=="programrelease/Files" ? throw new HttpRequestException("gone") : null };
			UpdateRunner updateRunner=new UpdateRunner(testRelease.FolderProgram,testRelease.FolderTemp,
				() => UpdaterReleaseSources.Open(() => ApiUpdaterDatabase.From(Open(releaseServer)),() => throw new InvalidOperationException("the database was asked")),new OfficeKeyTrust(testRelease.TrustedKeyStore),
				testRelease.Inspector,testRelease.Launcher,x => false,testRelease.ListLog.Add,folder => testRelease.Installed);
			Assert.AreEqual("refused download-failed",Prepare(updateRunner,out _));
			Assert.IsFalse(testRelease.ListLog.Exists(x => x.Contains("InvalidOperation")),string.Join("\r\n",testRelease.ListLog));
			Assert.AreEqual(0,Directory.GetDirectories(testRelease.FolderTemp).Length,"No half download stays.");
			releaseServer.FuncBefore=x => ReleaseServer.Refuse(503,"release_not_ready",retryAfter:200);
			Assert.AreEqual("refused busy",Prepare(updateRunner,out _),"Asked to come back later: neither there nor elsewhere now.");
		}

		[TestMethod]
		public void ALargeArchive_ComesInParts_AndGoesOnWhereItBrokeOff() {
			MemoryUpdaterDatabase database=new MemoryUpdaterDatabase();
			byte[] arrayArchive=new byte[ApiReleaseSource.PART_BYTES*2+1000];
			new Random(5).NextBytes(arrayArchive);
			database.DictParts[ForkReleasePartTypeNumber.ProgramManifest]="AAAA";
			database.DictSegments[ForkReleasePartTypeNumber.ProgramSegment]=new List<string> { Convert.ToBase64String(arrayArchive) };
			int countFiles=0;
			ReleaseServer releaseServer=new ReleaseServer(database);
			releaseServer.FuncBefore=path => {
				if(path!="programrelease/Files") {
					return null;
				}
				countFiles++;
				return countFiles==2 ? throw new HttpRequestException("broke off") : countFiles==3 ? ReleaseServer.Refuse(503,"busy",retryAfter:7) : null;
			};
			using ApiReleaseSource apiReleaseSource=Open(releaseServer)!;
			byte[] arrayRead=apiReleaseSource.GetSegmentsBase64(ForkReleasePartTypeNumber.ProgramSegment).SelectMany(x => Convert.FromBase64String(x)).ToArray();
			Assert.AreEqual(ReleaseServer.Hash(arrayArchive),ReleaseServer.Hash(arrayRead));
			CollectionAssert.AreEqual(new[] { "0-8388607","8388608-16777215","8388608-16777215","8388608-16777215","16777216-16778215" },
				releaseServer.ListAsked.Where(x => x.Contains("bytes=")).Select(x => x.Substring(x.IndexOf('=')+1)).ToArray());
			Assert.AreEqual(2,_listWaits.Count);
			Assert.IsTrue(_listWaits[1]>=TimeSpan.FromSeconds(7) && _listWaits[1]<TimeSpan.FromSeconds(10),"As told, and a little longer by chance: "+_listWaits[1]);
		}

		[TestMethod]
		public void AReleaseReplacedMeanwhile_IsReadAnew_ThreeTimesAtMost() {
			using TestRelease testRelease=new TestRelease("api-replaced");
			int countFiles=0;
			ReleaseServer releaseServer=new ReleaseServer(testRelease.Database);
			void PublishAnother() {
				File.WriteAllText(Path.Combine(testRelease.FolderBuild,"OpenPmsDental.dll"),"synthetic program newer "+countFiles);
				testRelease.Publish(new ReleaseIdentity { ReleaseVersion="0.5",BuildId=ForkReleases.ComputeBuildId(testRelease.FolderBuild),BuildUtc=new DateTime(2026,12,13,0,countFiles,0,DateTimeKind.Utc),
					Runtime=ReleaseRuntime.GetRunning() });
			}
			releaseServer.FuncBefore=path => {
				if(path=="programrelease/Files" && ++countFiles==1) {
					PublishAnother();
				}
				return null;
			};
			UpdateRunner updateRunner=NewRunner(testRelease,releaseServer);
			Assert.AreEqual("ok installing",Prepare(updateRunner,out PreparedUpdate? preparedUpdate),string.Join("\r\n",testRelease.ListLog));
			Assert.AreEqual("0.5",preparedUpdate!.Manifest.ReleaseVersion,"The one that is published now, whole.");
			updateRunner.Install(preparedUpdate,_updateCaller);
			testRelease.Installed.ReleaseVersion="0.3.1";
			testRelease.Installed.BuildId="other";
			releaseServer.FuncBefore=path => {
				if(path=="programrelease/Files") {
					countFiles++;
					PublishAnother();
				}
				return null;
			};
			int countBefore=countFiles;
			Assert.AreEqual("refused busy",Prepare(updateRunner,out _));
			Assert.AreEqual(3,countFiles-countBefore);
		}

		///<summary>Whatever address stands in the settings, it can lead to no update at most.</summary>
		[TestMethod]
		public void AForeignServer_CanOfferNothingThatIsInstalled() {
			using(TestRelease testRelease=new TestRelease("api-foreign-older",versionInstalled:"0.4",versionPublished:"0.3.1")) {
				Assert.AreEqual("refused not-newer",Prepare(NewRunner(testRelease,new ReleaseServer(testRelease.Database)),out _),"An older release, with its good signature.");
			}
			using(TestRelease testRelease=new TestRelease("api-foreign-key")) {
				using(ECDsa ecdsaOther=ECDsa.Create(ECCurve.NamedCurves.nistP256)) {
					testRelease.Sign(ecdsaOther);
				}
				Assert.AreEqual("refused other-key",Prepare(NewRunner(testRelease,new ReleaseServer(testRelease.Database)),out _));
				testRelease.Sign(testRelease.Key);
				testRelease.Database.DictSegments[ForkReleasePartTypeNumber.ProgramSegment]=new List<string> { Convert.ToBase64String(new byte[] { 1,2,3 }) };
				Assert.AreEqual("refused check-failed",Prepare(NewRunner(testRelease,new ReleaseServer(testRelease.Database)),out _),"Other files than those that were signed.");
			}
		}

		[TestMethod]
		public void APublishThatRuns_AndNothingPublished() {
			using TestRelease testRelease=new TestRelease("api-busy");
			ReleaseServer releaseServer=new ReleaseServer(testRelease.Database) { UpdateComputerName="SERVER1" };
			Assert.AreEqual("refused busy",Prepare(NewRunner(testRelease,releaseServer),out _));
			releaseServer.UpdateComputerName="";
			testRelease.Database.DictParts.Clear();
			Assert.AreEqual("refused nothing-to-update",Prepare(NewRunner(testRelease,releaseServer),out _));
		}
	}
}
