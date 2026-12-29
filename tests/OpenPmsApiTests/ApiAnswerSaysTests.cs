// READS-G, piece G2 (docs/specs/api-reads.md, sections 4.1, 4.2, 5.2 and 15.1): what an answer says of itself (how new it is, that nothing changed, where the time went, the screen of
// a save), compression, and connections that are kept. Over TLS against the stand-in, each once with Send and once with SendAsync. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ApiAnswerSaysTests {
		private const string ITEM="{\"ItemNum\":5,\"Name\":\"Example item\"}";
		private const string ETAG="\"v1\"";
		///<summary>A GET that is a screen: its answer always says how new it is.</summary>
		private static readonly ApiOperation _apiOperationScreen=Make("getTestScreen","GET",typeof(TestItem),isAsOfAlways:true);
		private static readonly ApiOperation _apiOperationSave=Make("saveTestItem","PUT",typeof(TestItem),typeRequest:typeof(TestItem),screens:new[] { "getTestScreen" });
		private static readonly ApiOperation _apiOperationDelete=Make("deleteTestItem","DELETE",null,screens:new[] { "getTestScreen" });
		private static readonly ApiOperation _apiOperationSecret=Make("getTestSecret","GET",typeof(TestItem),isAnswerSecret:true);
		private static readonly ApiOperation _apiOperationSearch=new ApiOperation("searchTestItems","POST","/test/items/Search","1.0",needsToken:true,takesIdempotencyKey:false,
			requiresIfMatch:false,permission:"",typeRequest:typeof(TestItem),typeResponse:typeof(TestItem),isReadsOnly:true);

		private static ApiOperation Make(string operationId,string method,Type? typeResponse,Type? typeRequest=null,bool isAsOfAlways=false,bool isAnswerSecret=false,string[]? screens=null) {
			return new ApiOperation(operationId,method,"/test/items/{ItemNum}","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:typeRequest,
				typeResponse:typeResponse,isAsOfAlways:isAsOfAlways,isAnswerSecret:isAnswerSecret,screens:screens);
		}

		#region How new it is
		[TestMethod]
		public void AsOf_IsReadFromEveryAnswer_AndNothingElseIsTakenForIt() {
			using Kit kit=new Kit();
			kit.Server.AsOf="7f3a9c21.81234";
			kit.BothWays(send => {
				ApiAsOf? asOf=send(kit.Call(TestOperations.GetItem)).AsOf;
				Assert.AreEqual(new ApiAsOf("7f3a9c21",81234),asOf);
				Assert.IsNotNull(send(kit.Call(TestOperations.CreateItem,new TestItem())).AsOf,"A save's too.");
			});
			foreach(string text in new[] { "81234","7f3a9c21.","7f3a9c21","7f3a9c21.-1","7f3a9c21.8 1",".5","a b.5","7f3a9c21.99999999999999999999","7f.3a.5",new string('a',101)+".5" }) {
				kit.Server.AsOf=text;
				kit.BothWays(send => Assert.IsNull(send(kit.Call(TestOperations.GetItem)).AsOf,text));
				Assert.IsTrue(kit.ListLog.Any(x => x.Contains(ApiAnswerSays.HEADER_AS_OF,StringComparison.Ordinal)),"The log says so: "+text);
				kit.ListLog.Clear();
			}
			kit.Server.AsOf="";
			kit.BothWays(send => Assert.IsNull(send(kit.Call(TestOperations.GetItem)).AsOf));
			Assert.AreEqual(0,kit.ListLog.Count,"An answer without it is no failure: "+string.Join("|",kit.ListLog));
		}

		///<summary>A screen, and the lists in memory: without the number nobody can say whether the answer has the last save, so it is not used.</summary>
		[TestMethod]
		public void AnAnswerThatPromisesItsAge_AndDoesNotTellIt_IsAFailedRead_AndLogged() {
			using Kit kit=new Kit();
			kit.Server.IsConditional=true;
			foreach(string text in new[] { "","broken" }) {
				kit.Server.AsOf=text;
				foreach(string? eTag in new[] { null,ETAG }) {
					kit.BothWays(send => {
						ApiCall apiCall=kit.Call(_apiOperationScreen);
						apiCall.IfNoneMatch=eTag;
						ApiException apiException=Assert.ThrowsExactly<ApiException>(() => send(apiCall));
						Assert.AreEqual("invalid_answer",apiException.Code);
						Assert.AreEqual(eTag==null ? 200 : 304,apiException.Status);
						StringAssert.Contains(kit.ListLog.Single(),"getTestScreen");
						kit.ListLog.Clear();
					});
				}
			}
			kit.Server.AsOf="s1.5";
			kit.BothWays(send => Assert.AreEqual(5L,send(kit.Call(_apiOperationScreen)).AsOf!.Value.Num));
		}
		#endregion How new it is

		#region Has it changed?
		[TestMethod]
		public void Unchanged_IsAnAnswerWithoutAValue_WithItsAge_AndNoBytes() {
			using Kit kit=new Kit();
			kit.Server.IsConditional=true;
			kit.Server.AsOf="s1.7";
			kit.Server.ServerTiming="total;dur=1.5";
			kit.BothWays(send => {
				ApiResponse<TestItem> apiResponse=send(kit.Call(_apiOperationScreen));
				Assert.IsFalse(apiResponse.IsUnchanged);
				ApiCall apiCall=kit.Call(_apiOperationScreen);
				apiCall.IfNoneMatch=apiResponse.ETag;
				ApiResponse<TestItem> apiResponseSecond=send(apiCall);
				Assert.IsTrue(apiResponseSecond.IsUnchanged);
				Assert.IsNull(apiResponseSecond.Value);
				Assert.AreEqual(apiResponse.ETag,apiResponseSecond.ETag);
				Assert.AreEqual(new ApiAsOf("s1",7),apiResponseSecond.AsOf);
				Assert.AreEqual(1.5,apiResponseSecond.ServerTiming!.GetMs("total"));
				RecordedRequest recordedRequest=kit.Server.GetRequests().Last();
				Assert.AreEqual(ETAG,recordedRequest.GetHeader("If-None-Match"));
				Assert.AreEqual(0,recordedRequest.CountBytesAnswered);
				kit.Server.ChangeItemElsewhere(5);
				ApiResponse<TestItem> apiResponseChanged=send(apiCall);
				Assert.IsFalse(apiResponseChanged.IsUnchanged);
				Assert.AreEqual("Example item",apiResponseChanged.Value!.Name);
				Assert.AreNotEqual(apiResponse.ETag,apiResponseChanged.ETag);
				kit.Server.ResetItems();
			});
			Assert.AreEqual(0,kit.ListLog.Count);
		}

		///<summary>A 304 to somebody who did not ask is no answer: there is nothing that it could mean.</summary>
		[TestMethod]
		public void Unchanged_WithoutTheQuestion_IsAFailure() {
			using Kit kit=new Kit();
			kit.Server.FuncRaw=x => x.Method=="GET" ? new FakeRawAnswer { Status=304 } : null;
			kit.BothWays(send => Assert.AreEqual(304,Assert.ThrowsExactly<ApiException>(() => send(kit.Call(TestOperations.GetItem))).Status));
		}

		[TestMethod]
		public void AVersion_GoesOnlyWithAReadOfJson() {
			using Kit kit=new Kit();
			kit.Server.ClearRequests();
			kit.BothWays(send => {
				foreach((ApiOperation apiOperation,string eTag) in new[] { (_apiOperationSave,ETAG),(_apiOperationSearch,ETAG),(TestOperations.GetItem,"v1"),(TestOperations.GetItem,"\"v1\"\r\nX: 1") }) {
					ApiCall apiCall=kit.Call(apiOperation,apiOperation.TypeRequest==null ? null : new TestItem());
					apiCall.IfNoneMatch=eTag;
					Assert.ThrowsExactly<ArgumentException>(() => send(apiCall),apiOperation.OperationId+" "+eTag);
				}
			});
			Assert.AreEqual(0,kit.Server.GetRequests().Count);
		}
		#endregion Has it changed?

		#region Compression
		[TestMethod]
		public void ALargeAnswer_ComesCompressed_AndIsTheSame() {
			using Kit kit=new Kit();
			string name=string.Join(" ",Enumerable.Range(1,20000).Select(x => "Example "+x));
			byte[] arrayPlain=Encoding.UTF8.GetBytes(new JsonObject { ["ItemNum"]=5,["Name"]=name }.ToJsonString());
			kit.Server.FuncRaw=x => x.PathAndQuery.EndsWith("/test/items/5",StringComparison.Ordinal) ? new FakeRawAnswer { Body=FakeApiServer.Compress(arrayPlain),
				DictHeaders={ ["Content-Encoding"]="gzip" } } : null;
			kit.BothWays(send => {
				Assert.AreEqual(name,send(kit.Call(TestOperations.GetItem)).Value!.Name);
				RecordedRequest recordedRequest=kit.Server.GetRequests().Last();
				Assert.AreEqual("gzip",recordedRequest.GetHeader("Accept-Encoding"));
				Assert.IsTrue(recordedRequest.CountBytesAnswered*3<arrayPlain.Length,recordedRequest.CountBytesAnswered+" of "+arrayPlain.Length);
			});
		}

		///<summary>All lists in memory at once are 4.0 MB: at most 0.5 MB of them may go over the network (15.1). Rows like those of procedure codes and fees.</summary>
		[TestMethod]
		public void FourMegabytes_AreLessThanHalfAMegabyteOnTheNetwork() {
			using Kit kit=new Kit();
			Random random=new Random(1);
			StringBuilder stringBuilder=new StringBuilder();
			for(int i=1;stringBuilder.Length<4000000;i++) {
				stringBuilder.Append("{\\\"CodeNum\\\":"+i+",\\\"ProcCode\\\":\\\"D"+(i%10000).ToString("0000")+"\\\",\\\"Descript\\\":\\\"example procedure "+random.Next(1000)
					+"\\\",\\\"AbbrDesc\\\":\\\"ex"+random.Next(100)+"\\\",\\\"ProcTime\\\":\\\"/X/\\\",\\\"ProcCat\\\":"+random.Next(80,95)+",\\\"NoBillIns\\\":false,\\\"IsProsth\\\":false,\\\"IsHygiene\\\":true},");
			}
			byte[] arrayPlain=Encoding.UTF8.GetBytes("{\"ItemNum\":5,\"Name\":\""+stringBuilder+"\"}");
			kit.Server.FuncRaw=x => x.Method=="GET" ? new FakeRawAnswer { Body=FakeApiServer.Compress(arrayPlain),DictHeaders={ ["Content-Encoding"]="gzip" } } : null;
			kit.BothWays(send => {
				Assert.IsTrue(send(kit.Call(TestOperations.GetItem)).Value!.Name.Length>3000000);
				int count=kit.Server.GetRequests().Last().CountBytesAnswered;
				Assert.IsTrue(count<=500000,"On the network: "+count);
			});
		}

		///<summary>The limit counts what is unpacked, so a small answer cannot fill the memory. And what is not gzip, or cut short, is refused as a whole.</summary>
		[TestMethod]
		public void TooLargeUnpacked_NotGzip_CutShort_OrAnotherEncoding_IsRefused() {
			using Kit kit=new Kit();
			byte[] arrayGood=FakeApiServer.Compress(Encoding.UTF8.GetBytes(ITEM+new string(' ',5000)));
			byte[] arrayHuge=FakeApiServer.Compress(Enumerable.Repeat((byte)' ',ApiTransport.MaxAnswerBytes+1).ToArray());
			Assert.IsTrue(arrayHuge.Length<200000);
			foreach((string what,byte[] arrayBody,string encoding,string textExpected) in new[] {
				("too large",arrayHuge,"gzip","not available right now"),
				("not gzip",Encoding.UTF8.GetBytes(ITEM),"gzip","could not be unpacked"),
				("cut short",arrayGood.Take(30).ToArray(),"gzip","could not be "),//unpacked, or read: .NET hands out what came before the cut, and JSON without its end is refused
				("another encoding",arrayGood,"br","not asked for"),
				("twice",FakeApiServer.Compress(arrayGood),"gzip, gzip","not asked for"),
			}) {
				kit.Server.FuncRaw=x => x.Method=="GET" || x.Method=="PUT" ? new FakeRawAnswer { Body=arrayBody,DictHeaders={ ["Content-Encoding"]=encoding } } : null;
				kit.BothWays(send => {
					ApiException apiException=Assert.Throws<ApiException>(() => send(kit.Call(TestOperations.GetItem)),what);
					StringAssert.Contains(apiException.Message,textExpected,what);
					Assert.IsTrue(kit.ListLog.Count>0,what);
				});
			}
			kit.Server.FuncRaw=x => new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(ITEM),DictHeaders={ ["Content-Encoding"]="identity" } };
			kit.BothWays(send => Assert.AreEqual(5L,send(kit.Call(TestOperations.GetItem)).Value!.ItemNum));
		}

		///<summary>A save whose answer cannot be unpacked was done all the same, and is not said to have failed.</summary>
		[TestMethod]
		public void ASaveWhoseAnswerCannotBeUnpacked_IsSaidToBeDone() {
			using Kit kit=new Kit();
			kit.Server.FuncRaw=x => x.Method=="PUT" ? new FakeRawAnswer { Body=new byte[] { 1,2,3 },DictHeaders={ ["Content-Encoding"]="gzip" } } : null;
			kit.BothWays(send => {
				ApiCall apiCall=kit.Call(ApiOperations.UpdateAppointment,new AppointmentUpdate());
				apiCall.PathValues=new Dictionary<string,long> { { "AptNum",5 } };
				ApiException apiException=Assert.ThrowsExactly<ApiException>(() => kit.SendAs<JsonObject>(apiCall));
				Assert.IsTrue(apiException.IsSavedUnread,apiException.Message);
			});
		}

		///<summary>The length of a compressed answer could tell something of a token in it: it is not asked for so, and refused if it comes so.</summary>
		[TestMethod]
		public void AnAnswerWithASecret_IsNotAskedForCompressed_AndRefusedWhenItIs() {
			using Kit kit=new Kit();//it signed in
			Assert.AreEqual("",kit.Server.GetRequests().Single().GetHeader("Accept-Encoding"),"createAuthSession answers with tokens.");
			foreach(ApiOperation apiOperation in new[] { ApiOperations.CreateAuthSession,ApiOperations.RefreshAuthSession }) {
				Assert.IsTrue(apiOperation.IsAnswerSecret,apiOperation.OperationId);
			}
			kit.Server.FuncRaw=x => new FakeRawAnswer { Body=FakeApiServer.Compress(Encoding.UTF8.GetBytes(ITEM)),DictHeaders={ ["Content-Encoding"]="gzip" } };
			ApiCall apiCallShownOnce=kit.Call(TestOperations.GetItem);
			apiCallShownOnce.IsAnswerSecret=true;
			foreach(ApiCall apiCall in new[] { kit.Call(_apiOperationSecret),apiCallShownOnce }) {
				kit.BothWays(send => {
					StringAssert.Contains(Assert.ThrowsExactly<ApiException>(() => send(apiCall)).Message,"not asked for");
					Assert.AreEqual("",kit.Server.GetRequests().Last().GetHeader("Accept-Encoding"));
				});
			}
		}

		///<summary>What was typed or stored as a secret goes in the body of its call and stands nowhere else: in no address, header, line of the log or text of an error.</summary>
		[TestMethod]
		public void ASecretThatIsSent_StandsOnlyInTheBody() {
			const string KEY="example-postcard-key";
			using Kit kit=new Kit();
			FakeRawAnswer[] arrayAnswers={ new FakeRawAnswer { Status=422,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes("{\"type\":\"x\",\"title\":\"The vendor refused the keys.\",\"status\":422,\"code\":\"validation_failed\"}") },
				new FakeRawAnswer { Status=500 },new FakeRawAnswer { Body=Encoding.UTF8.GetBytes("no JSON") } };
			foreach(FakeRawAnswer fakeRawAnswer in arrayAnswers) {
				kit.Server.FuncRaw=x => fakeRawAnswer;
				kit.BothWays(send => {
					ApiException apiException=Assert.ThrowsExactly<ApiException>(() => kit.SendAs<PostcardAccountTested>(kit.Call(ApiOperations.TestPostcardAccount,
						new TestPostcardAccountRequest { ClinicNum=0,ApiKey=KEY,ApiSecret=KEY })));
					Assert.IsFalse(apiException.ToString().Contains(KEY),"In the error.");
					RecordedRequest recordedRequest=kit.Server.GetRequests().Last();
					StringAssert.Contains(recordedRequest.Body,KEY);
					Assert.IsFalse(recordedRequest.PathAndQuery.Contains(KEY) || recordedRequest.DictHeaders.Values.Any(x => x.Contains(KEY)),"Beside the body.");
				});
			}
			Assert.IsFalse(kit.ListLog.Any(x => x.Contains(KEY)),"In the log.");
		}

		///<summary>The bytes of an answer with a secret are cleared once it is read, by the operation's own mark too; what was read of it stays, also as plain JSON.</summary>
		[TestMethod]
		public void AnAnswerWithASecret_IsReadBeforeItsBytesAreCleared() {
			foreach(ApiOperation apiOperation in new[] { ApiOperations.RequestPdmpReport,ApiOperations.OpenPdmpReport,ApiOperations.OpenPostcardDesign,ApiOperations.ShowProgramLinkCredentials }) {
				Assert.IsTrue(apiOperation.IsAnswerSecret,apiOperation.OperationId);
			}
			using Kit kit=new Kit();
			kit.BothWays(send => {
				Assert.AreEqual(5L,send(kit.Call(_apiOperationSecret)).Value!.ItemNum);
				Assert.AreEqual(5L,(long)kit.SendAs<JsonObject>(kit.Call(_apiOperationSecret)).Value!["ItemNum"]!);
			});
		}

		///<summary>An error's text comes compressed too, and is read.</summary>
		[TestMethod]
		public void ACompressedProblem_IsRead() {
			using Kit kit=new Kit();
			kit.Server.FuncRaw=x => new FakeRawAnswer { Status=422,ContentType="application/problem+json",DictHeaders={ ["Content-Encoding"]="gzip" },
				Body=FakeApiServer.Compress(Encoding.UTF8.GetBytes("{\"type\":\"x\",\"title\":\"The plan changed.\",\"status\":422,\"code\":\"plan_changed\"}")) };
			kit.BothWays(send => Assert.AreEqual("plan_changed",Assert.ThrowsExactly<ApiException>(() => send(kit.Call(TestOperations.GetItem))).Code));
		}
		#endregion Compression

		#region Server-Timing
		[TestMethod]
		public void ServerTiming_IsReadWhenItIsAskedFor_AndNeverAFailure() {
			using Kit kit=new Kit();
			kit.Server.ServerTiming="caller;dur=0.1, wait;dur=0.0, db;dur=8.4;desc=\"9\", total;dur=12.3";
			kit.BothWays(send => {
				ApiServerTiming apiServerTiming=send(kit.Call(TestOperations.GetItem)).ServerTiming!;
				Assert.AreEqual(8.4,apiServerTiming.GetMs("db"));
				Assert.AreEqual(9,apiServerTiming.GetCountStatements());
				Assert.AreEqual(12.3,apiServerTiming.GetMs("total"));
				Assert.IsNull(apiServerTiming.GetMs("screen"));
			});
			kit.Server.ServerTiming=";;,,db;dur=x;desc=y,total";
			kit.BothWays(send => {
				ApiServerTiming apiServerTiming=send(kit.Call(TestOperations.GetItem)).ServerTiming!;
				Assert.IsNull(apiServerTiming.GetMs("db"));
				Assert.IsNull(apiServerTiming.GetCountStatements());
				Assert.IsNull(apiServerTiming.GetMs("total"));
			});
			kit.Server.ServerTiming="";
			kit.BothWays(send => Assert.IsNull(send(kit.Call(TestOperations.GetItem)).ServerTiming));
		}
		#endregion Server-Timing

		#region A save that names its screen
		[TestMethod]
		public void TheScreen_IsNamedInAHeader_WithItsParameters() {
			ApiCall apiCall=new ApiCall(_apiOperationScreen) { PathValues=new Dictionary<string,long> { { "ItemNum",912 } },
				Query=new[] { KeyValuePair.Create("Date","2026-12-27"),KeyValuePair.Create("Text","a&b=c d\u00e9\r\n") } };
			Assert.AreEqual("getTestScreen?ItemNum=912&Date=2026-12-27&Text=a%26b%3Dc%20d%C3%A9%0D%0A",ApiNamedScreen.Of(apiCall)!.Text);
			Assert.AreEqual("getTestScreen?ItemNum=12,$Saved",new ApiNamedScreen(_apiOperationScreen,new[] { KeyValuePair.Create("ItemNum","12,"+ApiNamedScreen.KEY_SAVED) }).Text);
			Assert.ThrowsExactly<ArgumentException>(() => new ApiNamedScreen(_apiOperationScreen,new KeyValuePair<string,string>[0]),"The path's value is missing.");
			Assert.ThrowsExactly<ArgumentException>(() => new ApiNamedScreen(_apiOperationSave,new[] { KeyValuePair.Create("ItemNum","5") }),"A save is no screen.");
			Assert.ThrowsExactly<ArgumentException>(() => new ApiNamedScreen(_apiOperationScreen,new[] { KeyValuePair.Create("ItemNum","5") },typeof(SystemHealth)));
		}

		///<summary>A read by POST, as the mailbox: the members of its body are written like parameters, but never what is searched for.</summary>
		[TestMethod]
		public void AReadByPost_IsNamedByTheMembersOfItsBody_WithoutWhatIsPersonal() {
			ApiOperation MakePost(params string[]? personal) {
				return new ApiOperation("searchTestItems","POST","/test/items/Search","1.0",needsToken:true,takesIdempotencyKey:false,requiresIfMatch:false,permission:"",typeRequest:typeof(JsonObject),
					typeResponse:typeof(TestItem),isReadsOnly:true,personal:personal);
			}
			string? Name(ApiOperation apiOperation,string body) {
				return ApiNamedScreen.Of(new ApiCall(apiOperation) { Body=JsonNode.Parse(body)!.AsObject() })?.Text;
			}
			ApiOperation apiOperationPost=MakePost("Text","Address");
			Assert.AreEqual("searchTestItems?EmailAddressNum=3&Box=Inbox&DateStart=2026-12-01&WithoutHidden=true&MsgTypes=Regular,Reminder&Limit=100",
				Name(apiOperationPost,"{\"EmailAddressNum\":3,\"Box\":\"Inbox\",\"Text\":null,\"DateStart\":\"2026-12-01\",\"WithoutHidden\":true,\"MsgTypes\":[\"Regular\",\"Reminder\"],\"Limit\":100}"));
			Assert.AreEqual("searchTestItems",Name(apiOperationPost,"{}"));
			//The program then asks for the screen itself.
			Assert.IsNull(Name(apiOperationPost,"{\"EmailAddressNum\":3,\"Text\":\"Example\"}"),"What is searched for stands in no header.");
			Assert.IsNull(Name(MakePost(null),"{\"EmailAddressNum\":3}"),"It is not known what is personal.");
			Assert.IsNull(Name(apiOperationPost,"{\"More\":{\"A\":1}}"));
			Assert.IsNull(Name(apiOperationPost,"{\"MsgTypes\":[\"a,b\"]}"),"It would be read as two.");
			Assert.ThrowsExactly<ArgumentException>(() => new ApiNamedScreen(apiOperationPost,new[] { KeyValuePair.Create("Text","Example") }));
			Assert.ThrowsExactly<ArgumentException>(() => new ApiNamedScreen(MakePost(null),new KeyValuePair<string,string>[0]));
			Assert.IsFalse(apiOperationPost.IsSave);
			Assert.IsTrue(_apiOperationSave.IsSave && _apiOperationDelete.IsSave && ApiOperations.SetRecallStatus.IsSave);
		}

		[TestMethod]
		public void TheSavesAnswer_BringsTheScreen_WithItsOwnAgeAndVersion() {
			using Kit kit=new Kit();
			kit.Server.AsOf="s1.100";
			kit.Server.FuncScreen=(header,request,answer) => "{\"New\":{\"Screen\":1},\"Operation\":\"getTestScreen\",\"Body\":{\"Name\":\"The screen\",\"ItemNum\":5,\"More\":[{}]},\"Result\":\"There\",\"ETag\":\"\\\"s7\\\"\","
				+"\"AsOf\":\"s1.101\"}";
			kit.BothWays(send => {
				foreach(ApiOperation apiOperation in new[] { _apiOperationSave,_apiOperationDelete }) {
					ApiCall apiCall=kit.CallWithScreen(apiOperation);
					(ApiNamedScreenAnswer? apiNamedScreenAnswer,ApiAsOf? asOf)=kit.SendSave(send,apiCall);
					Assert.AreEqual("getTestScreen?ItemNum=5",kit.Server.GetRequests().Last().GetHeader("Openpms-Screen"));
					Assert.AreEqual(ApiNamedScreenOutcome.There,apiNamedScreenAnswer!.Outcome,apiOperation.OperationId);
					Assert.IsFalse(apiNamedScreenAnswer.IsToAsk);
					Assert.AreEqual("The screen",apiNamedScreenAnswer.GetValue<TestItem>().Name);
					Assert.AreEqual(new ApiAsOf("s1",101),apiNamedScreenAnswer.AsOf);
					Assert.AreEqual("\"s7\"",apiNamedScreenAnswer.ETag);
					Assert.AreEqual(new ApiAsOf("s1",100),asOf,"The save's own.");
				}
				ApiCall apiCallJson=kit.CallWithScreen(_apiOperationSave);
				ApiResponse<JsonObject> apiResponse=kit.SendAs<JsonObject>(apiCallJson);
				Assert.IsFalse(apiResponse.Value!.ContainsKey("Screen"),"The value is the save's own answer.");
				Assert.AreEqual(ApiNamedScreenOutcome.There,apiResponse.Screen!.Outcome);
				Assert.IsNull(send(kit.Call(_apiOperationSave,new TestItem())).Screen,"None was named.");
			});
			Assert.AreEqual(0,kit.ListLog.Count,string.Join("|",kit.ListLog));
		}

		///<summary>Whatever became of the screen, the save is done and answers with its own value; the program knows whether to ask.</summary>
		[TestMethod]
		public void AScreenThatIsNotThere_NeverFailsTheSave() {
			using Kit kit=new Kit();
			const string There="\"Operation\":\"getTestScreen\",\"Result\":\"There\"";
			foreach((string? screen,ApiNamedScreenOutcome apiNamedScreenOutcome,bool isToAsk,bool isLogged) in new (string?,ApiNamedScreenOutcome,bool,bool)[] {
				("{\"Operation\":\"getTestScreen\",\"Result\":\"LeftOut\"}",ApiNamedScreenOutcome.LeftOut,true,false),
				("{\"Operation\":\"getTestScreen\",\"Result\":\"NotAllowed\"}",ApiNamedScreenOutcome.NotAllowed,false,false),
				("{\"Operation\":\"getTestScreen\",\"Result\":\"Failed\",\"Code\":\"database_down\"}",ApiNamedScreenOutcome.Failed,true,false),
				(null,ApiNamedScreenOutcome.NotAnswered,true,false),
				("{\"Operation\":\"getTestScreen\",\"Result\":\"SomethingNew\"}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{\"Operation\":\"getOther\",\"Result\":\"There\",\"AsOf\":\"s1.5\",\"Body\":"+ITEM+"}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{"+There+",\"Body\":"+ITEM+"}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{"+There+",\"AsOf\":\"5\",\"Body\":"+ITEM+"}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{"+There+",\"AsOf\":\"s1.5\"}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{"+There+",\"AsOf\":\"s1.5\",\"Body\":null}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("{"+There+",\"AsOf\":\"s1.5\",\"Body\":{\"ItemNum\":\"secret text\"}}",ApiNamedScreenOutcome.NotAnswered,true,true),
				("[]",ApiNamedScreenOutcome.NotAnswered,true,true),
				("\"x\"",ApiNamedScreenOutcome.NotAnswered,true,true),
			}) {
				kit.Server.FuncScreen=(header,request,answer) => screen;
				kit.BothWays(send => {
					foreach(ApiOperation apiOperation in new[] { _apiOperationSave,_apiOperationDelete }) {
						(ApiNamedScreenAnswer? apiNamedScreenAnswer,ApiAsOf? _)=kit.SendSave(send,kit.CallWithScreen(apiOperation));
						Assert.AreEqual(apiNamedScreenOutcome,apiNamedScreenAnswer!.Outcome,screen);
						Assert.AreEqual(isToAsk,apiNamedScreenAnswer.IsToAsk,screen);
						Assert.AreEqual(apiNamedScreenOutcome==ApiNamedScreenOutcome.Failed ? "database_down" : "",apiNamedScreenAnswer.Code);
						Assert.ThrowsExactly<InvalidOperationException>(() => apiNamedScreenAnswer.GetValue<TestItem>());
						Assert.AreEqual(isLogged ? 1 : 0,kit.ListLog.Count,screen+": "+string.Join("|",kit.ListLog));
						Assert.IsFalse(kit.ListLog.Any(x => x.Contains("secret",StringComparison.Ordinal)),"No value of the answer in the log.");
						kit.ListLog.Clear();
					}
				});
			}
		}

		///<summary>Only what the specification lists for the save is named, and nothing longer than the API takes.</summary>
		[TestMethod]
		public void AScreenThatTheSaveDoesNotOffer_IsRefusedBeforeAnythingIsSent_AndATooLongOneIsNotNamed() {
			using Kit kit=new Kit();
			kit.Server.ClearRequests();
			kit.BothWays(send => {
				ApiCall apiCall=kit.Call(TestOperations.CreateItem,new TestItem());
				apiCall.Screen=ApiNamedScreen.Of(kit.Call(_apiOperationScreen));
				Assert.ThrowsExactly<ArgumentException>(() => send(apiCall));
			});
			Assert.AreEqual(0,kit.Server.GetRequests().Count);
			kit.BothWays(send => {
				ApiCall apiCall=kit.Call(_apiOperationSave,new TestItem());
				apiCall.Screen=new ApiNamedScreen(_apiOperationScreen,new[] { KeyValuePair.Create("ItemNum","5"),KeyValuePair.Create("Text",new string('x',ApiNamedScreen.MaxChars)) });
				ApiResponse<TestItem> apiResponse=send(apiCall);
				Assert.AreEqual("",kit.Server.GetRequests().Last().GetHeader("Openpms-Screen"));
				Assert.IsTrue(apiResponse.Screen!.IsToAsk);
			});
		}
		#endregion A save that names its screen

		#region A POST that only reads
		[TestMethod]
		public void APostThatOnlyReads_IsSentAgainWithoutAKey_AndCountsAsNoSave() {
			using Kit kit=new Kit();
			int countLeft=0;
			kit.Server.FuncRaw=x => new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(ITEM) };
			kit.BothWays(send => {
				kit.Server.ClearRequests();
				long countWrites=ProgramWrites.Count;
				kit.FailNext(1);
				Assert.AreEqual(5L,send(kit.Call(_apiOperationSearch,new TestItem { Name="Example" })).Value!.ItemNum);
				Assert.AreEqual("",kit.Server.GetRequests().Single().GetHeader("Idempotency-Key"));
				StringAssert.Contains(kit.ListLog.Single(),"trying once more");
				Assert.IsFalse(kit.ListLog.Single().Contains("Example",StringComparison.Ordinal),"What was searched for is in no log.");
				kit.ListLog.Clear();
				Assert.AreEqual(countWrites,ProgramWrites.Count);
				countLeft++;
			});
			Assert.AreEqual(2,countLeft);
		}
		#endregion A POST that only reads

		#region Connections
		///<summary>One connection for all calls, however they are sent; and one that the server closed while nobody used it is replaced without a failure, also for a save that is never sent twice.</summary>
		[TestMethod]
		public void AConnectionIsKept_AndOneThatTheServerClosed_IsReplaced() {
			using Kit kit=new Kit();
			kit.BothWays(send => send(kit.Call(TestOperations.GetItem)));
			kit.BothWays(send => send(kit.Call(_apiOperationSave,new TestItem())));
			Assert.AreEqual(1,kit.Server.GetRequests().Select(x => x.ConnectionId).Distinct().Count());
			kit.BothWays(send => {
				kit.Server.FuncRaw=x => new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(ITEM),IsConnectionClosedAfter=true };
				send(kit.Call(TestOperations.GetItem));
				string connectionId=kit.Server.GetRequests().Last().ConnectionId;
				Thread.Sleep(500);//nobody uses it
				kit.Server.FuncRaw=null;
				send(kit.Call(_apiOperationSave,new TestItem()));
				Assert.AreNotEqual(connectionId,kit.Server.GetRequests().Last().ConnectionId);
			});
			Assert.AreEqual(0,kit.ListLog.Count,string.Join("|",kit.ListLog));
		}

		[TestMethod]
		public void AnUnusedConnection_IsKeptForAnHour_AndWatchedByWindows() {
			using SocketsHttpHandler socketsHttpHandler=ApiTls.CreateHandler("api.example.com",ApiTestKit.Pki.Client,null,null);
			Assert.IsTrue(socketsHttpHandler.PooledConnectionIdleTimeout>=TimeSpan.FromHours(1));
			Assert.IsTrue(socketsHttpHandler.PooledConnectionLifetime>=TimeSpan.FromHours(12));
			Assert.AreEqual(System.Net.DecompressionMethods.None,socketsHttpHandler.AutomaticDecompression,"The limit of an answer counts what is unpacked, so the transport unpacks it.");
			using Socket socket=new Socket(SocketType.Stream,ProtocolType.Tcp);
			ApiTls.WatchWhileUnused(socket);
			Assert.AreNotEqual(0,(int)socket.GetSocketOption(SocketOptionLevel.Socket,SocketOptionName.KeepAlive)!);
			Assert.AreEqual(ApiTls.KeepAliveSeconds,(int)socket.GetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveTime)!);
			Assert.AreEqual(ApiTls.KeepAliveIntervalSeconds,(int)socket.GetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveInterval)!);
			Assert.AreEqual(ApiTls.KeepAliveRetries,(int)socket.GetSocketOption(SocketOptionLevel.Tcp,SocketOptionName.TcpKeepAliveRetryCount)!);
		}
		#endregion Connections

		#region Helpers
		///<summary>The stand-in, a transport and a session on it.</summary>
		private sealed class Kit:IDisposable {
			public FakeApiServer Server { get; }=ApiTestKit.StartServer();
			public List<string> ListLog { get; }=new List<string>();
			private readonly ApiTransport _apiTransport;
			private readonly FailingHandler _failingHandler;
			private readonly string _accessToken;
			private bool _isAsync;

			public Kit() {
				ApiAddress apiAddress=ApiAddress.Parse(Server.Address);
				ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(ApiTestKit.Pki.GetOfficeCaCollection(),TimeProvider.System);
				SocketsHttpHandler socketsHttpHandler=ApiTls.CreateHandler(apiAddress.BaseUri.Host,ApiTestKit.Pki.Client,apiServerCertificateValidator.CertificateCheck,ListLog.Add);
				_failingHandler=new FailingHandler(socketsHttpHandler);
				_apiTransport=new ApiTransport(apiAddress,new HttpClient(_failingHandler) { Timeout=Timeout.InfiniteTimeSpan },apiServerCertificateValidator,ListLog.Add);
				_accessToken=_apiTransport.Send<AuthSessionIssued>(new ApiCall(ApiOperations.CreateAuthSession) {
					Body=new CreateAuthSessionRequest { Method="Client",UserNum=7,AuthMethod="Password" } }).Value!.AccessToken;
			}

			public ApiCall Call(ApiOperation apiOperation,object? body=null) {
				return new ApiCall(apiOperation) { AccessToken=_accessToken,Body=body,IfMatch=apiOperation.Method=="PUT" || apiOperation.Method=="DELETE" ? Server.GetItemETag(5) : null,
					PathValues=apiOperation.PathTemplate.Contains('{') ? new Dictionary<string,long> { { "ItemNum",5 } } : null };
			}

			public ApiCall CallWithScreen(ApiOperation apiOperation) {
				ApiCall apiCall=Call(apiOperation,apiOperation.TypeRequest==null ? null : new TestItem { Name="Saved" });
				apiCall.Screen=ApiNamedScreen.Of(Call(_apiOperationScreen));
				return apiCall;
			}

			///<summary>A save that answers with a value, or one that answers with none.</summary>
			public (ApiNamedScreenAnswer? screen,ApiAsOf? asOf) SendSave(Func<ApiCall,ApiResponse<TestItem>> send,ApiCall apiCall) {
				if(apiCall.Operation.TypeResponse==null) {
					ApiResponse<ApiEmpty> apiResponseEmpty=SendAs<ApiEmpty>(apiCall);
					return (apiResponseEmpty.Screen,apiResponseEmpty.AsOf);
				}
				ApiResponse<TestItem> apiResponse=send(apiCall);
				Assert.AreEqual("Saved",apiResponse.Value!.Name);
				return (apiResponse.Screen,apiResponse.AsOf);
			}

			public ApiResponse<T> SendAs<T>(ApiCall apiCall) where T:class {
				return _isAsync ? Task.Run(() => _apiTransport.SendAsync<T>(apiCall)).GetAwaiter().GetResult() : _apiTransport.Send<T>(apiCall);
			}

			public void BothWays(Action<Func<ApiCall,ApiResponse<TestItem>>> action) {
				foreach(bool isAsync in new[] { false,true }) {
					_isAsync=isAsync;
					action(SendAs<TestItem>);
				}
			}

			public void FailNext(int count) {
				_failingHandler.CountToFail=count;
			}

			public void Dispose() {
				_apiTransport.Dispose();
				Server.Dispose();
			}
		}

		///<summary>Loses the connection of the next requests before they go out.</summary>
		private sealed class FailingHandler:DelegatingHandler {
			public int CountToFail;

			public FailingHandler(HttpMessageHandler httpMessageHandler):base(httpMessageHandler) {
			}

			protected override HttpResponseMessage Send(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				ThrowIfToFail();
				return base.Send(httpRequestMessage,cancellationToken);
			}

			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				ThrowIfToFail();
				return base.SendAsync(httpRequestMessage,cancellationToken);
			}

			private void ThrowIfToFail() {
				if(CountToFail>0) {
					CountToFail--;
					throw new HttpRequestException("The connection failed.",new SocketException((int)SocketError.ConnectionReset));
				}
			}
		}
		#endregion Helpers
	}
}
