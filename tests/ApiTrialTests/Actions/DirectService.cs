// A service of a few lines for the direct side: a window that can only ask the API gets its answer from the program's code of before (docs/specs/api-trial.md, 4.6).
// Nothing leaves the process.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace ApiTrialTests.Actions {
	///<summary>funcAnswer: gets the method, the path after the version and the body, and gives the object to answer with. An ArgumentException is a refusal, 422 with its message.</summary>
	public sealed class DirectService:HttpMessageHandler {
		private readonly Func<string,string,string,object> _funcAnswer;

		private DirectService(Func<string,string,string,object> funcAnswer) {
			_funcAnswer=funcAnswer;
		}

		///<summary>A session of the user who is signed in.</summary>
		public static ApiSession Open(Func<string,string,string,object> funcAnswer) {
			ApiAddress apiAddress=ApiAddress.Parse("api.example.com:8443");
			HttpClient httpClient=new HttpClient(new DirectService(funcAnswer)) { BaseAddress=apiAddress.BaseUri };
			return ApiSession.Open(new ApiTransport(apiAddress,httpClient,null,Console.Error.WriteLine),TimeProvider.System,Security.CurUser.UserNum,ApiAuthMethod.Password,"trial");
		}

		public static T Read<T>(string body) {
			return JsonSerializer.Deserialize<T>(body,ApiJson.Options)!;
		}

		protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken cancellationToken) {
			string body="";
			if(request.Content!=null) {
				using StreamReader streamReader=new StreamReader(request.Content.ReadAsStream(cancellationToken),Encoding.UTF8);
				body=streamReader.ReadToEnd();
			}
			string path=request.RequestUri!.AbsolutePath;
			if(path.EndsWith("/auth/sessions",StringComparison.Ordinal)) {
				return Answer(HttpStatusCode.Created,"application/json",new AuthSessionIssued { AccessToken="direct",AccessTokenExpiresAt=DateTimeOffset.UtcNow.AddHours(1),
					ExpiresAt=DateTimeOffset.UtcNow.AddHours(12),DateTimeStart=DateTimeOffset.UtcNow,RefreshToken="direct",Kind="Staff",SessionNum=1 });
			}
			try {
				return Answer(HttpStatusCode.OK,"application/json",_funcAnswer(request.Method.Method,path,body));
			}
			catch(ArgumentException ex) {
				return Answer(HttpStatusCode.UnprocessableEntity,"application/problem+json",new { type="about:blank",title="Refused",status=422,code="refused",detail=ex.Message });
			}
		}

		protected override System.Threading.Tasks.Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) {
			return System.Threading.Tasks.Task.FromResult(Send(request,cancellationToken));
		}

		private static HttpResponseMessage Answer(HttpStatusCode httpStatusCode,string mediaType,object value) {
			return new HttpResponseMessage(httpStatusCode) { Content=new StringContent(JsonSerializer.Serialize(value,value.GetType(),ApiJson.Options),Encoding.UTF8,mediaType) };
		}
	}
}
