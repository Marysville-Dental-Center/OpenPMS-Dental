// What the trial refuses (docs/specs/api-trial.md, section 10), and what it sends again (4.7). No service.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using Task=System.Threading.Tasks.Task;

namespace ApiTrialTests {
	[TestClass]
	[DoNotParallelize]
	public class GuardTests {
		#region Addresses and databases
		[TestMethod]
		public void OnlyThisComputer() {
			foreach(string host in new[] { "127.0.0.1","localhost","::1","127.0.0.2" }) {
				TrialGuard.CheckAddress(host);
			}
			foreach(string host in new[] { "192.0.2.10","0.0.0.0","198.51.100.7","2001:db8::1" }) {//documentation addresses
				Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.CheckAddress(host),host);
			}
		}

		///<summary>On the tests' MariaDB only the harness's own databases, and nothing is asked of the server first.</summary>
		[TestMethod]
		public void ADatabaseThatIsNoTrials_IsRefused() {
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.CheckDatabase(new TrialDatabaseAddress { Name="practice" })).Message,"practice is on the port");
			TrialDatabaseAddress trialDatabaseAddress=new TrialDatabaseAddress { Name="apitrial_x" };
			Assert.AreEqual("",TrialGuard.CheckDatabase(trialDatabaseAddress));
			Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.CheckDatabase(new TrialDatabaseAddress { Host="192.0.2.10",Port=13306,Name="openpms_trial" }));
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.CheckPair(trialDatabaseAddress,trialDatabaseAddress.WithName("APITRIAL_X"))).Message,
				"is on the port");
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.CheckPair(trialDatabaseAddress,trialDatabaseAddress)).Message,"the same database");
			TrialGuard.CheckMarks(trialDatabaseAddress,trialDatabaseAddress.WithName("apitrial_y"));//before a reset nothing else is asked: a connection that an action left on is what the reset takes away
		}

		///<summary>The start and the mark, one row each, and the mark is this side's own.</summary>
		[TestMethod]
		public void ADatabaseOfATrial_HasItsStartAndItsOwnMark() {
			string? skipReason=ScratchPair.GetSkipReason();
			if(skipReason!=null) {
				Assert.Inconclusive(skipReason);
			}
			TrialDatabaseAddress trialDatabaseAddress=new TrialDatabaseAddress { Name=ScratchPair.MakePrefix()+"a" };
			using MySqlConnection mySqlConnection=trialDatabaseAddress.Open(isDatabaseNamed:false);
			void Execute(string command) {
				using MySqlCommand mySqlCommand=new MySqlCommand(command,mySqlConnection);
				mySqlCommand.ExecuteNonQuery();
			}
			string GetMarksRefusal() {
				return Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.ReadStart(mySqlConnection,"x","m1")).Message;
			}
			try {
				Execute("CREATE DATABASE `"+trialDatabaseAddress.Name+"`");
				Execute("USE `"+trialDatabaseAddress.Name+"`");
				StringAssert.Contains(GetMarksRefusal(),"it has no openpms_trial_start");
				Execute("CREATE TABLE openpms_trial_start (SchemaCommit VARCHAR(40),Seed INT,MadeOn DATETIME)");
				StringAssert.Contains(GetMarksRefusal(),"has 0 rows");
				Execute("INSERT INTO openpms_trial_start VALUES ('abc',7,'2026-01-02 03:04:05')");
				StringAssert.Contains(GetMarksRefusal(),"it has no openpms_trial_mark");
				Execute("CREATE TABLE openpms_trial_mark (Mark VARCHAR(40))");
				Execute("INSERT INTO openpms_trial_mark VALUES ('m1')");
				StringAssert.StartsWith(TrialGuard.ReadStart(mySqlConnection,"x","m1"),"abc|7|","The start, which must be the same on both sides.");
				StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.ReadStart(mySqlConnection,"x","m2")).Message,"its mark is m1, not m2");
				StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => TrialGuard.ReadStart(mySqlConnection,"x","")).Message,"not named");
			}
			finally {
				Execute("DROP DATABASE IF EXISTS `"+trialDatabaseAddress.Name+"`");
			}
		}
		#endregion Addresses and databases

		#region Answers of the service
		///<summary>An answering stand-in: what it was asked, and one answer for each request.</summary>
		private sealed class StubHandler:HttpMessageHandler {
			public readonly List<string> Requests=new List<string>();
			public Func<int,(HttpStatusCode,string)> Answer=x => (HttpStatusCode.OK,"{}");
			public string Mark="mark 1";
			public string ETag="";
			public readonly List<string> Authorizations=new List<string>();
			///<summary>Whether the last request named somebody else who signs.</summary>
			public bool HasSigner;
			public bool IsReplayed;
			public bool IsGzip;
			///<summary>What the service still has to do, by the number of the request.</summary>
			public Func<int,string> Waiting=x => "0";

			private readonly object _lock=new object();

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				lock(_lock) {
					return Take(httpRequestMessage,cancellationToken);
				}
			}

			private HttpResponseMessage Take(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				string body="";
				if(httpRequestMessage.Content!=null) {
					using StreamReader streamReader=new StreamReader(httpRequestMessage.Content.ReadAsStream(cancellationToken));
					body=streamReader.ReadToEnd();
				}
				Authorizations.Add(GetHeader(httpRequestMessage,"Authorization"));
				HasSigner=httpRequestMessage.Headers.Contains(ApiTransport.HeaderSigner);
				Requests.Add(httpRequestMessage.Method+" "+httpRequestMessage.RequestUri!.AbsolutePath+" "+GetHeader(httpRequestMessage,"Idempotency-Key")+" "
					+GetHeader(httpRequestMessage,"If-Match")+" "+body);
				(HttpStatusCode status,string answer)=Answer(Requests.Count);
				HttpResponseMessage httpResponseMessage=new HttpResponseMessage(status) { Content=new StringContent(answer,Encoding.UTF8,"application/json") };
				if(IsGzip) {
					httpResponseMessage.Content=new ByteArrayContent(Pack(answer));
					httpResponseMessage.Content.Headers.TryAddWithoutValidation("Content-Type","application/json");
					httpResponseMessage.Content.Headers.ContentEncoding.Add("gzip");
				}
				httpResponseMessage.Headers.Add("X-Request-Id","req-"+Requests.Count);
				if(Mark!="") {
					httpResponseMessage.Headers.Add(RequestRecorder.HEADER_MARK,Mark);
				}
				httpResponseMessage.Headers.Add(RequestRecorder.HEADER_WAITING,Waiting(Requests.Count));
				if(IsReplayed) {
					httpResponseMessage.Headers.Add("Idempotent-Replayed","true");
				}
				if(ETag!="" && (int)status<400) {
					httpResponseMessage.Headers.TryAddWithoutValidation("ETag",ETag);
				}
				return httpResponseMessage;
			}

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				return Task.FromResult(Send(httpRequestMessage,cancellationToken));
			}

			///<summary>With the number of the request in it, so that no two are the same bytes.</summary>
			private byte[] Pack(string answer) {
				using MemoryStream memoryStream=new MemoryStream();
				using(GZipStream gZipStream=new GZipStream(memoryStream,CompressionLevel.Fastest,leaveOpen:true)) {
					gZipStream.Write(Encoding.UTF8.GetBytes(answer+new string(' ',Requests.Count%2)));
				}
				return memoryStream.ToArray();
			}

			private static string GetHeader(HttpRequestMessage httpRequestMessage,string name) {
				return httpRequestMessage.Headers.TryGetValues(name,out IEnumerable<string>? values) ? string.Join(",",values) : "-";
			}
		}

		private static string Send(HttpClient httpClient,HttpMethod httpMethod,string path,string key="",string etag="",string body="{\"City\":\"Salem\"}") {
			using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(httpMethod,"https://localhost/api/v1"+path);
			if(httpMethod!=HttpMethod.Get) {
				httpRequestMessage.Content=new StringContent(body,Encoding.UTF8,"application/json");
			}
			if(key!="") {
				httpRequestMessage.Headers.TryAddWithoutValidation("Idempotency-Key",key);
			}
			if(etag!="") {
				httpRequestMessage.Headers.TryAddWithoutValidation("If-Match",etag);
			}
			using HttpResponseMessage httpResponseMessage=httpClient.Send(httpRequestMessage,HttpCompletionOption.ResponseHeadersRead);
			using StreamReader streamReader=new StreamReader(httpResponseMessage.Content.ReadAsStream());
			return streamReader.ReadToEnd();
		}

		///<summary>Asked of every answer, not only of the first.</summary>
		[TestMethod]
		public void AnAnswerWithoutTheMark_OrWithAnother_EndsTheRun() {
			StubHandler stubHandler=new StubHandler();
			using HttpClient httpClient=new HttpClient(new RequestRecorder("mark 1","/api/v1",stubHandler));
			Assert.AreEqual("{}",Send(httpClient,HttpMethod.Get,"/patients/5"));
			stubHandler.Mark="mark 2";
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => Send(httpClient,HttpMethod.Get,"/patients/5")).Message,"its mark is mark 2, not mark 1");
			stubHandler.Mark="mark 1";
			Assert.ThrowsExactly<TrialRefusedException>(() => Send(httpClient,HttpMethod.Put,"/patients/5"));
			Assert.AreEqual(2,stubHandler.Requests.Count,"After that nothing more is sent.");
			using HttpClient httpClientOther=new HttpClient(new RequestRecorder("mark 1","/api/v1",new StubHandler { Mark="" }));
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => Send(httpClientOther,HttpMethod.Get,"/patients/5")).Message,"is not a trial's");
		}

		[TestMethod]
		public void Requests_AreNamed_ByOperationStatusAndId() {
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",new StubHandler { Answer=x => (x==2 ? HttpStatusCode.Conflict : HttpStatusCode.OK,"{}") });
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Put,"/patients/5");
			Assert.AreEqual("getPatient 200 req-1; updatePatient 409 req-2, {}",string.Join("; ",requestRecorder.GetRequests()),"A refusal comes with its answer.");
			CollectionAssert.AreEqual(new[] { "getPatient" },requestRecorder.GetOperationIds(),"Only what succeeded counts as called.");
			requestRecorder.Clear();
			Assert.AreEqual(0,requestRecorder.GetRequests().Count);
			Send(httpClient,HttpMethod.Get,"/operatories/All");
			CollectionAssert.AreEqual(new[] { "getAllOperatorys" },requestRecorder.GetOperationIds(),"The whole list is not the row with the number \"All\".");
		}

		[TestMethod]
		public void SentAgain_WithTheSameKeyBodyAndETag_MustGiveTheSameAnswer() {
			StubHandler stubHandler=new StubHandler();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			Assert.AreEqual(3,stubHandler.Requests.Count,"A read is not sent again.");
			Assert.AreEqual("PUT /api/v1/patients/5 key-1 \"e1\" {\"City\":\"Salem\"}",stubHandler.Requests[2]);
			Assert.AreEqual(stubHandler.Requests[1],stubHandler.Requests[2]);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"Second\":true}");
			StringAssert.Contains(requestRecorder.SendAgain()[0],"gave another answer");
		}

		///<summary>A long answer comes compressed. It is compared by what it says, and the program gets it as it came.</summary>
		[TestMethod]
		public void SentAgain_ACompressedAnswer_IsReadAsText() {
			StubHandler stubHandler=new StubHandler { IsGzip=true,Answer=x => (HttpStatusCode.OK,"{\"ClaimNum\":5,\"Note\":\"x\"}") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			using(HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Post,"https://localhost/api/v1/claims/5/ReceivePayment") { Content=new StringContent("{}",Encoding.UTF8,"application/json") }) {
				httpRequestMessage.Headers.TryAddWithoutValidation("Idempotency-Key","key-1");
				using HttpResponseMessage httpResponseMessage=httpClient.Send(httpRequestMessage);
				Assert.AreEqual("gzip",httpResponseMessage.Content.Headers.ContentEncoding.Single());
			}
			stubHandler.IsReplayed=true;
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"ClaimNum\":6}");
			StringAssert.Contains(requestRecorder.SendAgain()[0],"gave another answer");
		}

		///<summary>Who made a row may take it back without the right to delete; once it is gone, the right is asked. A change that is refused for its right tells nothing of the ETag.</summary>
		[TestMethod]
		public void SentWithTheOldETag_ADeleteOfWhatIsGone_MayAskTheRight() {
			StubHandler stubHandler=new StubHandler();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Delete,"/documents/5","key-1","\"e1\"");
			stubHandler.Answer=x => (HttpStatusCode.Forbidden,"{}");
			Assert.AreEqual(0,requestRecorder.SendStale().Count);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{}");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-2","\"e1\"");
			stubHandler.Answer=x => (HttpStatusCode.Forbidden,"{}");
			Assert.AreEqual(1,requestRecorder.SendStale().Count,"a change");
		}

		[TestMethod]
		public void SentWithTheOldETag_MustBeRefused() {
			StubHandler stubHandler=new StubHandler();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			foreach(HttpStatusCode httpStatusCode in new[] { HttpStatusCode.PreconditionFailed,HttpStatusCode.Conflict,HttpStatusCode.NotFound }) {
				stubHandler.Answer=x => (httpStatusCode,"{}");
				Assert.AreEqual(0,requestRecorder.SendStale().Count,httpStatusCode.ToString());
			}
			StringAssert.Contains(stubHandler.Requests[1]," \"e1\" ");
			Assert.IsFalse(stubHandler.Requests[1].Contains("key-1"),"A new key, or the first answer would come back.");
			stubHandler.Answer=x => (HttpStatusCode.OK,"{}");
			StringAssert.Contains(requestRecorder.SendStale()[0],"was not refused");
		}

		///<summary>An account's own content sent once more finishes the texts of its transactions, whatever its ETag. Nothing else may pass with an old one.</summary>
		[TestMethod]
		public void SentWithTheOldETag_AnAccountAsStored_IsNoChange() {
			int CountNotRefused(string path,string body,string stored) {
				string answerRead="{}";
				StubHandler stubHandler=new StubHandler { ETag="\"e1\"" };
				stubHandler.Answer=x => (HttpStatusCode.OK,answerRead);
				RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
				using HttpClient httpClient=new HttpClient(requestRecorder);
				Send(httpClient,HttpMethod.Get,path);
				stubHandler.ETag="\"e2\"";
				answerRead=stored;
				Send(httpClient,HttpMethod.Put,path,"","\"e1\"",body);
				return requestRecorder.SendStale().Count;
			}
			const string stored="{\"AccountNum\":5,\"Description\":\"Checking\",\"AcctColor\":-1}";
			Assert.AreEqual(0,CountNotRefused("/accounts/5","{\"Description\":\"Checking\",\"AcctColor\":-1}",stored));
			Assert.AreEqual(1,CountNotRefused("/accounts/5","{\"Description\":\"Savings\"}",stored),"Another name.");
			Assert.AreEqual(1,CountNotRefused("/accounts/5","{\"AcctColor\":-1}",stored),"No name among the fields.");
			Assert.AreEqual(1,CountNotRefused("/patients/5","{\"Description\":\"Checking\"}",stored),"No account.");
		}

		///<summary>What is on hand is no part of a supply's version. Every other save must change its own.</summary>
		[TestMethod]
		public void SentWithTheOldETag_TheStockAlone_IsTaken() {
			int CountNotRefused(HttpMethod httpMethod,string path,string eTagAnswered) {
				const string ANSWER_PART=".0123456789abcdef01234567";
				StubHandler stubHandler=new StubHandler { ETag="\"e1"+ANSWER_PART+"\"" };
				RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
				using HttpClient httpClient=new HttpClient(requestRecorder);
				Send(httpClient,HttpMethod.Get,"/supplies/5");
				stubHandler.ETag=eTagAnswered;
				Send(httpClient,httpMethod,path,"key-1","\"e1"+ANSWER_PART+"\"");
				return requestRecorder.SendStale().Count;
			}
			Assert.AreEqual(0,CountNotRefused(HttpMethod.Post,"/supplies/Save","\"e1\""));
			Assert.AreEqual(1,CountNotRefused(HttpMethod.Post,"/supplies/Save","\"e2\""),"More than the stock was changed.");
			Assert.AreEqual(1,CountNotRefused(HttpMethod.Put,"/supplies/5","\"e1\""),"Another save.");
		}

		///<summary>A file's save with its own FileKey finishes one that stopped: answered as the first time. Under the same key, another file is refused.</summary>
		[TestMethod]
		public void SentWithTheOldETag_AFileWithItsKey_IsAnsweredAsBefore() {
			const string answer="{\"EhrAmendmentNum\":5,\"FileName\":\"1.png\"}";
			int CountNotRefused(string answerAgain,HttpStatusCode statusOtherFile,string file="picture",string sha256="") {
				StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,answer) };
				RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
				using HttpClient httpClient=new HttpClient(requestRecorder);
				using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Post,"https://localhost/api/v1/ehramendments/5/File");
				httpRequestMessage.Headers.TryAddWithoutValidation("If-Match","\"e1\"");
				MultipartFormDataContent multipartFormDataContent=new MultipartFormDataContent();
				string sha256Sent=sha256!="" ? sha256 : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(file))).ToLowerInvariant();
				multipartFormDataContent.Add(new StringContent("{\"FileKey\":\"aaaa-1\",\"Sha256\":\""+sha256Sent+"\"}",Encoding.UTF8,"application/json"),"Scan");
				multipartFormDataContent.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(file)),"File","File");
				httpRequestMessage.Content=multipartFormDataContent;
				httpClient.Send(httpRequestMessage).Dispose();
				stubHandler.Answer=x => (stubHandler.Requests[^1].Contains(file,StringComparison.Ordinal) ? HttpStatusCode.OK : statusOtherFile,answerAgain);
				return requestRecorder.SendStale().Count;
			}
			Assert.AreEqual(0,CountNotRefused(answer,HttpStatusCode.Conflict));
			Assert.AreEqual(1,CountNotRefused(answer,HttpStatusCode.OK),"Another file was taken under the same key.");
			Assert.AreEqual(1,CountNotRefused("{\"EhrAmendmentNum\":5,\"FileName\":\"2.png\"}",HttpStatusCode.Conflict),"Another answer than the first.");
			Assert.AreEqual(1,CountNotRefused(answer,HttpStatusCode.Conflict,sha256:new string('0',64)),"Not the file that it names: the other content can't be tried.");
		}

		///<summary>In the session that was opened last, whose requests are not the action's.</summary>
		[TestMethod]
		public void SentWithoutThePermission_MustBeRefused() {
			StubHandler stubHandler=new StubHandler();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","Bearer first");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			requestRecorder.IsRecording=false;
			httpClient.DefaultRequestHeaders.Remove("Authorization");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","Bearer second");
			Send(httpClient,HttpMethod.Get,"/patients/6");
			CollectionAssert.AreEqual(new[] { "updatePatient 200 req-1" },requestRecorder.GetRequests());
			stubHandler.Answer=x => (HttpStatusCode.Forbidden,"{}");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission().Count);
			Assert.AreEqual("Bearer second",stubHandler.Authorizations[2]);
			Assert.IsFalse(stubHandler.Requests[2].Contains("key-1"),"A new key, or the first answer would come back.");
			stubHandler.Answer=x => (HttpStatusCode.OK,"{}");
			StringAssert.Contains(requestRecorder.SendWithoutPermission()[0],"was not refused with 403");
		}

		///<summary>In a run of refusals each save goes out first in the session of the one who may not do it, with a key of its own. The first that is done ends the tries.</summary>
		[TestMethod]
		public void ARunOfRefusals_SendsEachSaveAsTheOtherFirst_UntilOneIsDone() {
			TableShape tableShape=new TableShape("popup",new[] { "PopupNum","PatNum","ClinicNum" },new[] { "PopupNum" },true);
			TableRows tableRowsPatients=new TableRows(new TableShape("patient",new[] { "PatNum","ClinicNum" },new[] { "PatNum" },true),Array.Empty<Row>());
			tableRowsPatients=new TableRows(tableRowsPatients.Shape,new[] { new Row(tableRowsPatients.Shape,new[] { "5","2" }) });
			bool isRowAdded=false;
			SideResult ReadChanges() {
				SideResult sideResult=new SideResult();
				if(isRowAdded) {
					sideResult.Add(new TableRows(tableShape,Array.Empty<Row>()),new TableRows(tableShape,new[] { new Row(tableShape,new[] { "9","5","0" }) }));
				}
				return sideResult;
			}
			StubHandler stubHandler=new StubHandler();
			stubHandler.Answer=x => stubHandler.Authorizations[x-1]!="Bearer other" ? (HttpStatusCode.OK,"{}") : isRowAdded ? (HttpStatusCode.Created,"{}")
				: (HttpStatusCode.Forbidden,"{\"code\":\"not_granted\",\"Permissions\":[\"PatientEdit\"]}");
			RefusalTries refusalTries=new RefusalTries(ReadChanges,() => tableRowsPatients,() => "other",new Uri("https://localhost/"),Array.Empty<string>());
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler) { Refusals=refusalTries };
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","Bearer own");
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			List<int> listSaves=Enumerable.Range(0,stubHandler.Requests.Count).Where(x => stubHandler.Requests[x].StartsWith("PUT",StringComparison.Ordinal)).ToList();
			CollectionAssert.AreEqual(new[] { "Bearer other","Bearer own" },listSaves.Select(x => stubHandler.Authorizations[x]).ToArray());
			Assert.IsFalse(stubHandler.Requests[listSaves[0]].Contains("key-1"),"A key of its own, or the action would get the refusal.");
			StringAssert.Contains(stubHandler.Requests[listSaves[0]],"\"e1\"");
			Assert.AreEqual("updatePatient 403 not_granted PatientEdit",string.Join(" ",refusalTries.Tries.Select(x => x.OperationId+" "+x.Status+" "+x.Code+" "+string.Join(",",x.Permissions))));
			CollectionAssert.AreEqual(new[] { "getPatient 200","updatePatient 200" },requestRecorder.GetRequests().Select(x => x.Substring(0,x.LastIndexOf(' '))).ToArray(),"The other's request is not the action's.");
			isRowAdded=true;
			Send(httpClient,HttpMethod.Put,"/patients/5","key-2","\"e1\"");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-3","\"e1\"");
			Assert.AreEqual(2,refusalTries.Tries.Count,"After one that was done, the rows are not as the action read them.");
			CollectionAssert.AreEqual(new[] { "added popup 9: PopupNum=9, PatNum=5" },refusalTries.Tries[1].Changes);
			CollectionAssert.AreEqual(new[] { "patient 2","row 0" },refusalTries.Tries[1].Clinics);
			Assert.IsFalse(new RefusalTries(ReadChanges,() => null,() => "other",new Uri("https://localhost/"),new[] { "updatePatient " }).IsToBeTried("updatePatient",null),"found before");
		}

		///<summary>In a run of saves at once each save with an ETag goes out four times, each with a key of its own; the program gets the answer of the one that was taken.</summary>
		[TestMethod]
		public void ARunOfSavesAtOnce_SendsEachSaveFourTimes_AndOneMayBeTaken() {
			StubHandler stubHandler=new StubHandler { ETag="\"e2\"" };
			List<TogetherTry> listTogetherTries=new List<TogetherTry>();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler) { Together=listTogetherTries };
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-0");
			Assert.AreEqual(2,stubHandler.Requests.Count,"A read, and a save without an ETag, go out as always.");
			stubHandler.Answer=x => x==5 ? (HttpStatusCode.OK,"{\"PatNum\":5}") : (HttpStatusCode.PreconditionFailed,"{\"code\":\"precondition_failed\"}");
			StringAssert.Contains(Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\""),"PatNum");
			Assert.AreEqual(6,stubHandler.Requests.Count);
			Assert.AreEqual(4,stubHandler.Requests.Skip(2).Distinct().Count(),"a key of its own for each");
			Assert.AreEqual(1,stubHandler.Requests.Count(x => x.Contains("key-1")));
			Assert.IsTrue(stubHandler.Requests.Skip(2).All(x => x.Contains("\"e1\"") && x.Contains("Salem")));
			Assert.AreEqual("updatePatient One precondition_failed",listTogetherTries[0].OperationId+" "+listTogetherTries[0].GetVerdict()+" "+string.Join(",",listTogetherTries[0].Codes.Distinct()));
			Assert.AreEqual(3,requestRecorder.GetRequests().Count,"The others' requests are not the action's.");
			stubHandler.Answer=x => x==11 ? (HttpStatusCode.PreconditionFailed,"{}") : (HttpStatusCode.OK,"{}");//the one that is sent when the four are through
			Send(httpClient,HttpMethod.Put,"/patients/5","key-2","\"e1\"");
			Assert.AreEqual(11,stubHandler.Requests.Count);
			Send(httpClient,HttpMethod.Put,"/patients/5","key-3","\"e2\"");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-4","\"e1\"");
			CollectionAssert.AreEqual(new[] { TogetherVerdict.One,TogetherVerdict.Several,TogetherVerdict.Unchanged,TogetherVerdict.Repeated },listTogetherTries.Select(x => x.GetVerdict()).ToArray());
			TogetherResult togetherResult=new TogetherResult("Patients",new[] { "deletePatient","updatePatient" });
			togetherResult.Add("A patient is saved",listTogetherTries[0]);
			Assert.IsTrue(togetherResult.IsGood);
			togetherResult.Add("A patient is saved again",listTogetherTries[1]);
			Assert.IsFalse(togetherResult.IsGood);
			StringAssert.Contains(togetherResult.ToString(),"no action sends 1: deletePatient");
			StringAssert.Contains(togetherResult.ToString(),"in: A patient is saved again");
			Assert.AreEqual(TogetherVerdict.Unclear,new TogetherTry { Statuses=new List<int> { 200,500,412,412 },ETagsBack=new List<string> { "" } }.GetVerdict());
		}

		[TestMethod]
		public void ARefusal_NamesTheRight_AndChangesNothing() {
			RefusalResult Make(string user) => new RefusalResult("Patients",user,new KnownFaults(""),x => x=="updatePatient" ? "PatientEdit" : "");
			static RefusalTry MakeTry(string operationId,int status,string permission="",string change="",string clinic="") {
				return new RefusalTry { OperationId=operationId,Status=status,Permissions=permission=="" ? new List<string>() : new List<string> { permission },Changes=change=="" ? new List<string>() : new List<string> { change },
					Clinics=clinic=="" ? new List<string>() : new List<string> { clinic } };
			}
			RefusalResult refusalResult=Make(TrialUser.NoPermission);
			Assert.AreEqual(RefusalVerdict.Refused,refusalResult.GetVerdict(MakeTry("updatePatient",403,"PatientEdit")));
			Assert.AreEqual(RefusalVerdict.Unclear,refusalResult.GetVerdict(MakeTry("updatePatient",403)),"without the right's name");
			Assert.AreEqual(RefusalVerdict.NotNamed,refusalResult.GetVerdict(MakeTry("updatePatient",403,"Setup")),"another right");
			Assert.AreEqual(RefusalVerdict.Unclear,refusalResult.GetVerdict(MakeTry("updatePatient",412)),"nobody looked at the right");
			Assert.AreEqual(RefusalVerdict.Fault,refusalResult.GetVerdict(MakeTry("updatePatient",403,"PatientEdit","added securitylog 1: ")));
			Assert.AreEqual(RefusalVerdict.Fault,refusalResult.GetVerdict(MakeTry("updatePatient",200)));
			Assert.AreEqual(RefusalVerdict.Open,refusalResult.GetVerdict(MakeTry("updatePatField",200,"","changed patfield 1: ")));
			refusalResult=Make(TrialUser.AllButNamed);
			Assert.AreEqual(RefusalVerdict.Fault,refusalResult.GetVerdict(MakeTry("updatePatient",200)),"another right let them in");
			Assert.AreEqual(RefusalVerdict.Fault,refusalResult.GetVerdict(new RefusalTry { OperationId="updatePatField",Status=200,Rights="*Setup" }),"refused without any right, and let in by another one");
			Assert.AreEqual(RefusalVerdict.NotLetIn,refusalResult.GetVerdict(new RefusalTry { OperationId="updatePatient",Status=403,Rights="PatientEdit",MustBeDone=true }));
			Assert.AreEqual(RefusalVerdict.LetIn,refusalResult.GetVerdict(new RefusalTry { OperationId="updatePatient",Status=200,Rights="PatientEdit",MustBeDone=true }));
			refusalResult=Make(TrialUser.OneClinic);
			Assert.AreEqual(RefusalVerdict.Refused,refusalResult.GetVerdict(MakeTry("updatePatient",404)),"not found");
			Assert.AreEqual(RefusalVerdict.Fault,refusalResult.GetVerdict(MakeTry("updatePatient",200,"","changed patient 5: ","row 6000002")));
			Assert.AreEqual(RefusalVerdict.OwnClinic,refusalResult.GetVerdict(MakeTry("updatePatient",200,"","changed patient 5: ","row 6000001")));
		}

		///<summary>Whoever tries an operation has every right but the operation's own: a name of the specification that the program does not know would leave the right in their hands.</summary>
		[TestMethod]
		public void EveryRightOfTheSpecification_IsOneOfTheProgram() {
			string[] arrayUnknown=RequestRecorder._arrayOperations.SelectMany(x => RefusalRights.Split(x.Permission)).Distinct().Where(x => !Enum.IsDefined(typeof(EnumPermType),x)).OrderBy(x => x).ToArray();
			Assert.AreEqual("",string.Join(", ",arrayUnknown));
			Assert.ThrowsExactly<InvalidOperationException>(() => RefusalRights.GetNumbers("PatientEdit,NoSuchRight"));
			CollectionAssert.AreEqual(new[] { (int)EnumPermType.PatientEdit,(int)EnumPermType.Setup },RefusalRights.GetNumbers("PatientEdit, Setup"));
			Assert.AreEqual("",RefusalRights.AllBut(""),"An operation that asks none is tried without any.");
		}

		///<summary>A request by hand takes keys, settings and what an earlier answer said.</summary>
		[TestMethod]
		public void ARequestsKind_ByHand_IsFilled() {
			string Fill(string text) => RefusalByHand.Fill(text,x => x=="PatNum" ? 12 : 0,x => x=="ShowFeeSchedGroups" ? "0" : "1",new List<string> { "{\"CardTransaction\":{\"Reference\":\"r-1\",\"CardTransactionNum\":5}}" });
			Assert.AreEqual("/cardtransactions/5/Result",Fill("/cardtransactions/<answer:CardTransactionNum>/Result"));
			Assert.AreEqual("{\"PatNum\":12,\"Reference\":\"r-1\"}",Fill("{\"PatNum\":\"<key:PatNum>\",\"Reference\":\"<answer:Reference>\"}"),"A key is a number.");
			Assert.AreEqual("0 1",Fill("<pref:ShowFeeSchedGroups> <flip:ShowFeeSchedGroups>"));
			Assert.ThrowsExactly<InvalidOperationException>(() => Fill("<answer:PayNum>"));
		}

		///<summary>The rights are set before what the database has is read, so that they are no change of the request, and are gone when the action goes on.</summary>
		[TestMethod]
		public void TheRightsOfATry_AreSetForItAlone() {
			List<string> listSteps=new List<string>();
			RefusalTries refusalTries=new RefusalTries(() => {
				listSteps.Add("read");
				return new SideResult();
			},() => null,() => "token",new Uri("https://localhost/"),Array.Empty<string>(),x => listSteps.Add("rights "+x));
			refusalTries.Begin("*PatientEdit");
			refusalTries.Add(new RefusalTry { OperationId="updatePatient",Status=403 });
			Assert.AreEqual("rights *PatientEdit, read, read, rights ",string.Join(", ",listSteps));
		}

		///<summary>An operation that no action sends gets a row's own values, and what else it needs.</summary>
		[TestMethod]
		public void ARequestsKind_WithoutAnAction_IsMadeFromItsTypesAndARow() {
			ApiOperation Find(string operationId) => RequestRecorder._arrayOperations.First(x => x.OperationId==operationId);
			foreach(string operationId in new[] { "createMaintField","updateMaintField","deleteMaintField" }) {
				Assert.AreEqual("getMaintField",RefusalRequest.FindRead(Find(operationId),RequestRecorder._arrayOperations)?.OperationId,operationId);
			}
			static long GetKey(string name) => name=="MaintItemNum" ? 12 : name=="MaintFieldNum" ? 7 : 0;
			Assert.AreEqual("/maintfields/7",RefusalRequest.GetPath(Find("updateMaintField").PathTemplate,GetKey));
			System.Text.Json.Nodes.JsonObject jsonObject=RefusalRequest.MakeBody(Find("createMaintField").TypeRequest!,new System.Text.Json.Nodes.JsonObject { ["FieldName"]="Pressure",["MaintFieldNum"]=7 },GetKey);
			Assert.AreEqual("Pressure",(string?)jsonObject["FieldName"]);
			Assert.AreEqual("x",(string?)jsonObject["FieldType"],"needed, and a text");
			Assert.IsFalse(jsonObject.ContainsKey("MaintFieldNum"),"The request has no such field.");
			Assert.AreEqual(12,(long?)jsonObject["MaintItemNum"],"needed, and not in the row");
		}

		[TestMethod]
		public void ARequestsKind_IsItsFields_AndTheValuesThatDecide() {
			static string GetShape(string body) => RefusalTry.GetShape(Encoding.UTF8.GetBytes(body));
			Assert.AreEqual("",GetShape(""));
			Assert.AreEqual("(file)",GetShape("--boundary"));
			Assert.AreEqual("{Items,Items.PrefName=A,Items.PrefName=B,Items.ValueString}",GetShape("{\"Items\":[{\"PrefName\":\"B\",\"ValueString\":\"1\"},{\"PrefName\":\"A\",\"ValueString\":\"2\"}]}"));
			Assert.AreEqual(GetShape("{\"City\":\"a\"}"),GetShape("{\"City\":\"b\"}"));
		}

		///<summary>A request that another person signed is good only in that person's session, so it is sent again just before that one is closed. Who has no permission sends it alone.</summary>
		[TestMethod]
		public void SignedByAnother_IsSentAgain_BeforeTheSessionIsClosed() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,x==2 ? "{\"Second\":true}" : "{}") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","first");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation(ApiTransport.HeaderSigner,"signer");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			httpClient.DefaultRequestHeaders.Remove(ApiTransport.HeaderSigner);
			Send(httpClient,HttpMethod.Post,"/auth/sessions/SignOut","key-2");
			Assert.AreEqual(3,stubHandler.Requests.Count);
			Assert.AreEqual(stubHandler.Requests[0],stubHandler.Requests[1],"Before the session is closed.");
			StringAssert.StartsWith(stubHandler.Requests[2],"POST /api/v1/auth/sessions/SignOut");
			StringAssert.Contains(requestRecorder.SendAgain().Single(),"gave another answer");
			Assert.AreEqual(3,stubHandler.Requests.Count,"Afterwards it is not sent again, and the end of a session never.");
			stubHandler.Answer=x => (HttpStatusCode.Forbidden,"{}");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission().Count);
			Assert.AreEqual(4,stubHandler.Requests.Count);
			Assert.IsFalse(stubHandler.HasSigner,"The other person's session is not theirs.");
		}

		///<summary>A save of several rows has their ETags in its body. An old one is refused before the right is looked at, so the right must refuse it with the ETags of now.</summary>
		[TestMethod]
		public void SentWithoutThePermission_ABodysETags_AreThoseOfNow() {
			StubHandler stubHandler=new StubHandler();
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","first");
			stubHandler.ETag="\"row-as-read\"";
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Post,"/patients/5","key-1",body:"{\"Rows\":[{\"ETag\":\"\\\"row-as-read\\\"\"}]}");
			stubHandler.ETag="\"row-as-now\"";
			//Somebody else signs in, and the session of the action has ended.
			requestRecorder.IsRecording=false;
			httpClient.DefaultRequestHeaders.Remove("Authorization");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","second");
			Send(httpClient,HttpMethod.Get,"/session");
			stubHandler.Answer=x => stubHandler.Authorizations[^1]!="second" ? (HttpStatusCode.Unauthorized,"{}")
				: stubHandler.Requests[^1].Contains("row-as-read") ? (HttpStatusCode.PreconditionFailed,"{}") : stubHandler.Requests[^1].StartsWith("GET") ? (HttpStatusCode.OK,"{}")
				: (HttpStatusCode.Forbidden,"{}");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission().Count);
			StringAssert.Contains(stubHandler.Requests[^1],"row-as-now");
			stubHandler.Answer=x => stubHandler.Requests[^1].Contains("row-as-read") ? (HttpStatusCode.PreconditionFailed,"{}") : (HttpStatusCode.OK,"{}");
			StringAssert.Contains(requestRecorder.SendWithoutPermission()[0],"was not refused with 403");
		}

		///<summary>Who may not save may often not read either. Another person then reads the ETag of now, but the save is still sent by who may not do it.</summary>
		[TestMethod]
		public void SentWithoutThePermission_WhatTheUserMayNotRead_AnotherReads() {
			StubHandler stubHandler=new StubHandler { ETag="\"as-read\"" };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","Bearer first");
			Send(httpClient,HttpMethod.Get,"/patients/5");
			Send(httpClient,HttpMethod.Put,"/patients/5","key-1","\"as-read\"");
			requestRecorder.IsRecording=false;
			httpClient.DefaultRequestHeaders.Remove("Authorization");
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","Bearer second");
			Send(httpClient,HttpMethod.Get,"/session");
			stubHandler.ETag="\"as-now\"";
			HttpStatusCode httpStatusCodeOfNow=HttpStatusCode.Forbidden;
			stubHandler.Answer=x => stubHandler.Requests[^1].StartsWith("GET") ? (stubHandler.Authorizations[^1]=="Bearer reader" ? HttpStatusCode.OK : HttpStatusCode.Forbidden,"{}")
				: (stubHandler.Requests[^1].Contains("as-read") ? HttpStatusCode.PreconditionFailed : httpStatusCodeOfNow,"{}");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission(() => "reader").Count);
			StringAssert.Contains(stubHandler.Requests[^1],"as-now");
			Assert.AreEqual("Bearer second",stubHandler.Authorizations[^1]);
			httpStatusCodeOfNow=HttpStatusCode.OK;
			StringAssert.Contains(requestRecorder.SendWithoutPermission(() => "reader").Single(),"was not refused with 403");
			StringAssert.Contains(requestRecorder.SendWithoutPermission().Single(),"could not be tried");
		}

		///<summary>A deletion without a key is the same request whoever sends it, and is answered once more when the record is gone. That proves nothing about a right that ends with a date.</summary>
		[TestMethod]
		public void SentWithoutThePermission_ADeletionOnceMore_ProvesNothingOfADate() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.NoContent,"") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","first");
			Send(httpClient,HttpMethod.Delete,"/payments/5","","\"e1\"");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission(isRefusedByDateOnly:true).Count);
			StringAssert.Contains(requestRecorder.SendWithoutPermission().Single(),"was not refused with 403","Who has not the right at all is refused before.");
			stubHandler.Answer=x => (HttpStatusCode.OK,"{}");
			Assert.AreEqual(1,requestRecorder.SendWithoutPermission(isRefusedByDateOnly:true).Count,"Another answer than the first.");
			stubHandler.Answer=x => (HttpStatusCode.NotFound,"{}");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission(isRefusedByDateOnly:true).Count,"The row is gone, and its date with it.");
			Assert.AreEqual(1,requestRecorder.SendWithoutPermission().Count,"Who has not the right at all is refused before.");
			stubHandler.Answer=x => (HttpStatusCode.OK,"{}");
			requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClientSave=new HttpClient(requestRecorder);
			httpClientSave.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","first");
			Send(httpClientSave,HttpMethod.Put,"/patients/5","key-1","\"e1\"");
			Assert.AreEqual(1,requestRecorder.SendWithoutPermission(isRefusedByDateOnly:true).Count,"No deletion.");
		}

		///<summary>The module sends it when it shows a patient, whatever the action's right: it is refused to who has not the right it needs itself.</summary>
		[TestMethod]
		public void SentBesideTheSave_IsJudgedByTheRightItNeedsItself() {
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",new StubHandler());
			using HttpClient httpClient=new HttpClient(requestRecorder);
			httpClient.DefaultRequestHeaders.TryAddWithoutValidation("Authorization","first");
			Send(httpClient,HttpMethod.Post,"/documents/Adopt","key-1");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission(null,x => x==EnumPermType.ImagingModule).Count);
			StringAssert.Contains(requestRecorder.SendWithoutPermission(null,x => false).Single(),"was not refused with 403");
			Assert.AreEqual(0,requestRecorder.SendWithoutPermission(null,x => false,new[] { "adoptPatientFiles" }).Count,"The action says that anybody may send it so.");
			Assert.AreEqual(1,requestRecorder.SendWithoutPermission(null,x => false,new[] { "updateTask" }).Count);
		}

		///<summary>A file that is uploaded is named again with the document that has it by then (the specification).</summary>
		[TestMethod]
		public void SentAgain_WhatIsOfNow_IsLeftOut() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,x==1 ? "{\"FileName\":\"1.png\",\"DocNum\":null}" : "{\"FileName\":\"1.png\",\"DocNum\":5}") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Post,"/documents/Files","key-1");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"FileName\":\"2.png\",\"DocNum\":5}");
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"another name");
		}

		///<summary>A file that the action itself took back is not given again; another one is.</summary>
		[TestMethod]
		public void SentAgain_AFileThatWasTakenBack_IsNot() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,"{\"FileKey\":\"aaaa-1\",\"FileName\":\"1.png\"}") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Post,"/documents/Files","key-1");
			stubHandler.Answer=x => (HttpStatusCode.NoContent,"");
			using(HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Post,"https://localhost/api/v1/documents/Files/Discard")) {
				httpRequestMessage.Content=new StringContent("{\"FileKey\":\"aaaa-1\"}");
				using HttpResponseMessage httpResponseMessage=httpClient.Send(httpRequestMessage);
			}
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"FileKey\":\"aaaa-1\",\"FileName\":\"2.png\"}");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"FileKey\":\"bbbb-2\",\"FileName\":\"3.png\"}");
			Send(httpClient,HttpMethod.Post,"/documents/Files","key-2");
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"FileKey\":\"bbbb-2\",\"FileName\":\"4.png\"}");
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"another file");
		}

		///<summary>A capture that is filed again says that it was there; it must be the same picture.</summary>
		[TestMethod]
		public void SentAgain_ACapture_SaysThatItIsRepeated() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,x==1 ? "{\"Document\":{\"DocNum\":5},\"IsRepeated\":false}" : "{\"Document\":{\"DocNum\":5},\"IsRepeated\":true}") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Post,"/documents/Captures","key-1");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"Document\":{\"DocNum\":6},\"IsRepeated\":true}");
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"another picture");
		}

		///<summary>Answered with the claims as they are by then: the same ones, and marked as answered before.</summary>
		[TestMethod]
		public void SentAgain_AnsweredWithTheClaimOfNow_NamesTheSameClaims_AndSaysSo() {
			StubHandler stubHandler=new StubHandler { Answer=x => (HttpStatusCode.OK,"{\"Claim\":{\"ClaimNum\":5,\"ClaimStatus\":\""+x+"\"},\"NewClaim\":{\"ClaimNum\":6}}"),IsReplayed=true };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Post,"/claims/5/Split","key-1");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
			stubHandler.IsReplayed=false;
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"split a second time");
			stubHandler.IsReplayed=true;
			stubHandler.Answer=x => (HttpStatusCode.OK,"{\"Claim\":{\"ClaimNum\":5},\"NewClaim\":{\"ClaimNum\":7}}");
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"another new claim");
		}

		///<summary>The check that the action made and then deleted is not found any more; one that nobody deleted has to be.</summary>
		[TestMethod]
		public void SentAgain_WhatTheActionDeletedSince_IsNotFound() {
			StubHandler stubHandler=new StubHandler { Answer=x => (x==1 ? HttpStatusCode.Created : HttpStatusCode.NoContent,x==1 ? "{\"ClaimPaymentNum\":5}" : "") };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			using HttpClient httpClient=new HttpClient(requestRecorder);
			Send(httpClient,HttpMethod.Post,"/claimpayments/Batch","key-1");
			Send(httpClient,HttpMethod.Delete,"/claimpayments/15","","\"e1\"");
			stubHandler.Answer=x => (HttpStatusCode.NotFound,"{}");
			Assert.AreEqual(1,requestRecorder.SendAgain().Count,"another one was deleted");
			stubHandler.Answer=x => (HttpStatusCode.NoContent,"");
			Send(httpClient,HttpMethod.Delete,"/claimpayments/5","","\"e1\"");
			stubHandler.Answer=x => (HttpStatusCode.NotFound,"{}");
			Assert.AreEqual(0,requestRecorder.SendAgain().Count);
		}

		///<summary>The program deletes a file that it has sent: nothing may hold it open.</summary>
		[TestMethod]
		public void AFileThatWasSent_IsClosed() {
			string path=Path.GetTempFileName();
			try {
				RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",new StubHandler());
				using HttpClient httpClient=new HttpClient(requestRecorder);
				using HttpRequestMessage httpRequestMessage=new HttpRequestMessage(HttpMethod.Post,"https://localhost/api/v1/documents/Files") {
					Content=new StreamContent(new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)) };
				using HttpResponseMessage httpResponseMessage=httpClient.Send(httpRequestMessage);
				File.Delete(path);
				Assert.IsFalse(File.Exists(path));
			}
			finally {
				File.Delete(path);
			}
		}

		///<summary>What the service still does after its answer is waited for.</summary>
		[TestMethod]
		public void TheServicesOwnWork_IsWaitedFor() {
			StubHandler stubHandler=new StubHandler { Waiting=x => x<3 ? "1" : "0" };
			RequestRecorder requestRecorder=new RequestRecorder("mark 1","/api/v1",stubHandler);
			requestRecorder.WaitUntilIdle(new Uri("https://localhost/api/v1/"));
			Assert.AreEqual(3,stubHandler.Requests.Count);
			Assert.AreEqual(0,requestRecorder.GetRequests().Count,"It is no action's.");
			stubHandler.Mark="mark 2";
			Assert.ThrowsExactly<TrialRefusedException>(() => requestRecorder.WaitUntilIdle(new Uri("https://localhost/api/v1/")));
			Assert.ThrowsExactly<TrialRefusedException>(() => requestRecorder.ThrowIfRefused());
		}
		#endregion Answers of the service

		#region The settings file
		private static readonly string[] _arrayLines=new[] { "# made up","ApiAddress=127.0.0.1:8090","DatabaseServer=127.0.0.1:13306","DatabaseUser=trial_user","DatabasePassword=a=b","DatabaseDirect=trial_a",
			"DatabaseDirectMark=mark a","DatabaseRouted=trial_b","DatabaseRoutedMark=mark b" };

		[TestMethod]
		public void TheSettings_NameTheServiceAndBothDatabases() {
			TrialSettings trialSettings=new TrialSettings("trial-info.txt",_arrayLines);
			Assert.AreEqual("https://127.0.0.1:8090/api/v1/",trialSettings.Address.BaseUri.ToString());
			Assert.AreEqual("127.0.0.1 13306 trial_b trial_user a=b mark b",string.Join(" ",trialSettings.DatabaseRouted.Host,trialSettings.DatabaseRouted.Port,trialSettings.DatabaseRouted.Name,
				trialSettings.DatabaseRouted.User,trialSettings.DatabaseRouted.Password,trialSettings.DatabaseRouted.Mark));
			Assert.AreEqual("trial_a mark a",trialSettings.DatabaseDirect.Name+" "+trialSettings.DatabaseDirect.Mark);
			StringAssert.Contains(Assert.ThrowsExactly<TrialRefusedException>(() => trialSettings.PasswordClientCertificate).Message,"trial-info.txt does not say ClientCertificatePassword");
		}

		[TestMethod]
		public void Settings_ThatLeadElsewhere_OrLackSomething_AreRefused_WithoutTheirValues() {
			foreach((string line,string words) in new[] { ("ApiAddress=192.0.2.1:8090","is not a loopback address"),("DatabaseServer=127.0.0.1","is no server:port"),("DatabaseRoutedMark=","does not say DatabaseRoutedMark"),
				("a line with a secret","no Name=value") }) {
				TrialRefusedException trialRefusedException=Assert.ThrowsExactly<TrialRefusedException>(() => new TrialSettings("trial-info.txt",_arrayLines.Append(line)));
				StringAssert.Contains(trialRefusedException.Message,words);
				Assert.IsFalse(trialRefusedException.Message.Contains("secret") || trialRefusedException.Message.Contains("a=b"),trialRefusedException.Message);
			}
		}
		#endregion The settings file
	}
}
