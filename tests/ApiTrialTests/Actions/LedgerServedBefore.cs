// What only the OpenPMS API answers in every build, for the ledger's windows: the aging of all families (Finance Charges and Late Charges ask for it when they open and after a run) and a dynamic
// payment plan's charges due and to come. The direct side has no service, so that these windows ask a stand-in in this process, which does what the program did itself before that: the direct
// side's rows are then the program's, and the windows show what the routed ones do. It is on for one action only (docs/specs/api-trial.md, 4.6).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;
using OpenPmsDentalBusiness.Api.Workflow;
using PayPlan=OpenPmsDentalBusiness.PayPlan;
using Signalods=OpenPmsDentalBusiness.Signalods;
using Task=System.Threading.Tasks.Task;

namespace ApiTrialTests.Actions {
	internal static class LedgerServedBefore {
		private const BindingFlags STATIC=BindingFlags.Static|BindingFlags.NonPublic;
		///<summary>As the API answers: a field without a value is null, and not left out as the program does in what it sends.</summary>
		private static readonly JsonSerializerOptions _jsonSerializerOptionsAnswer=new JsonSerializerOptions(ApiJson.Options) { DefaultIgnoreCondition=JsonIgnoreCondition.Never };

		///<summary>Does the action with a service that the windows can ask: the kit's on the routed side, the stand-in on the direct one.</summary>
		public static void Do(Action action) {
			//The windows look for the address of FreeDentalConfig.xml, which no trial has.
			FieldInfo fieldInfoAddress=typeof(ApiConnection).GetField("_apiAddress",STATIC)!;
			ApiConnection.GetAddress();//it reads the file only once
			object? address=fieldInfoAddress.GetValue(null);
			if(LedgerCalls.IsOn()) {
				fieldInfoAddress.SetValue(null,ApiConnection.TransportOverride!.Address);
				try {
					action();
				}
				finally {
					fieldInfoAddress.SetValue(null,address);
				}
				return;
			}
			ApiAddress apiAddress=ApiAddress.Parse("127.0.0.1:1");//nothing listens there, and nothing is sent
			using StandIn standIn=new StandIn();
			using HttpClient httpClient=new HttpClient(standIn) { BaseAddress=apiAddress.BaseUri,Timeout=Timeout.InfiniteTimeSpan };
			fieldInfoAddress.SetValue(null,apiAddress);
			ApiConnection.TransportOverride=new ApiTransport(apiAddress,httpClient,null,x => { },false,TimeProvider.System);
			try {
				action();
			}
			finally {
				ApiConnection.EndSession();
				ApiConnection.TransportOverride=null;
				fieldInfoAddress.SetValue(null,address);
			}
		}

		private sealed class StandIn:HttpMessageHandler {
			protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken cancellationToken) {
				return Task.Run(() => Answer(request),cancellationToken);
			}

			///<summary>The program asks this way from the UI thread, too.</summary>
			protected override HttpResponseMessage Send(HttpRequestMessage request,CancellationToken cancellationToken) {
				return Task.Run(() => Answer(request),cancellationToken).GetAwaiter().GetResult();
			}

			private static async Task<HttpResponseMessage> Answer(HttpRequestMessage request) {
				string path=request.RequestUri!.AbsolutePath;
				string body=request.Content==null ? "" : await request.Content.ReadAsStringAsync().ConfigureAwait(false);
				if(path.EndsWith("/auth/sessions",StringComparison.Ordinal)) {
					return Make(HttpStatusCode.Created,IssueSession(JsonSerializer.Deserialize<CreateAuthSessionRequest>(body,ApiJson.Options)!));
				}
				if(path.EndsWith("/capabilities",StringComparison.Ordinal)) {
					return Make(HttpStatusCode.OK,GetCapabilities());
				}
				if(path.EndsWith("/accountmodules/RunAging",StringComparison.Ordinal)) {
					return Make(HttpStatusCode.OK,RunAging(request.Method==HttpMethod.Post,body));
				}
				if(path.EndsWith("/IssueCharges",StringComparison.Ordinal)) {
					return IssueCharges(long.Parse(path.Split('/')[^2],CultureInfo.InvariantCulture));
				}
				if(path.EndsWith("/payplancharges/Projected",StringComparison.Ordinal)) {
					return Make(HttpStatusCode.OK,Project(long.Parse(request.RequestUri.Query.Split('=').Last(),CultureInfo.InvariantCulture)));
				}
				return new HttpResponseMessage(path.EndsWith("/SignOut",StringComparison.Ordinal) ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);
			}

			private static HttpResponseMessage Make(HttpStatusCode httpStatusCode,object answer) {
				HttpResponseMessage httpResponseMessage=new HttpResponseMessage(httpStatusCode) {
					Content=new StringContent(JsonSerializer.Serialize(answer,answer.GetType(),_jsonSerializerOptionsAnswer),Encoding.UTF8,"application/json") };
				httpResponseMessage.Headers.ETag=new EntityTagHeaderValue("\"s1\"");
				return httpResponseMessage;
			}

			private static AuthSessionIssued IssueSession(CreateAuthSessionRequest createAuthSessionRequest) {
				DateTimeOffset now=DateTimeOffset.UtcNow;
				return new AuthSessionIssued { SessionNum=1,Kind="Staff",ClientNum=1,UserNum=createAuthSessionRequest.UserNum,DateTimeStart=now,ExpiresAt=now.AddHours(12),IdleTimeout="PT1H",
					State="Active",AccessToken="stand-in",AccessTokenExpiresAt=now.AddHours(1),TokenType="Bearer",RefreshToken="stand-in" };
			}

			private static SystemCapabilities GetCapabilities() {
				SystemCapabilities systemCapabilities=new SystemCapabilities { Implementation="Stand-in",Version="1",ApiVersion="1.0",TimeZone="America/Los_Angeles" };
				SystemPart systemPart=new SystemPart { Name="workflow",Enabled=true };
				systemPart.Resources.Add(new SystemPartResourcesItem { Path=BillingChargesClient.ResourcePath,Since="1.0",Features=new List<string> { BillingChargesClient.FeaturePayPlanCharges },
					Operations=new List<string> { ApiOperations.IssueDynamicPayPlanCharges.OperationId,ApiOperations.ListProjectedPayPlanCharges.OperationId } });
				systemCapabilities.Parts.Add(systemPart);
				return systemCapabilities;
			}

			///<summary>FormFinanceCharges.RunAgingEnterprise before 4182fed91.</summary>
			private static AccountModuleAgingRun RunAging(bool isStarted,string body) {
				DateTime dateToday=DateTime.Today;
				bool isForced=isStarted && JsonSerializer.Deserialize<RunAgingRequest>(body,ApiJson.Options)!.Force==true;
				bool isDone=PrefC.GetDate(PrefName.DateLastAging).Date==dateToday;
				if(isStarted && (isForced || !isDone)) {
					SecurityLogs.MakeLogEntry(EnumPermType.AgingRan,0,"Starting Aging - Finance Charges window");
					Prefs.UpdateString(PrefName.AgingBeginDateTime,POut.DateT(MiscData.GetNowDateTime(),false));
					Signalods.SetInvalid(InvalidType.Prefs);
					Ledgers.ComputeAging(0,dateToday);
					Prefs.UpdateString(PrefName.DateLastAging,POut.Date(dateToday,false));
					Prefs.UpdateString(PrefName.AgingBeginDateTime,"");
					Signalods.SetInvalid(InvalidType.Prefs);
					SecurityLogs.MakeLogEntry(EnumPermType.AgingRan,0,"Aging complete - Finance Charges window");
				}
				return new AccountModuleAgingRun { AlreadyToday=isDone && !isForced,DateLastAging=DateOnly.FromDateTime(dateToday),State="Succeeded" };
			}

			///<summary>What the program did when it opened the plan, before its service took it over.</summary>
			private static HttpResponseMessage IssueCharges(long payPlanNum) {
				PayPlan payPlan=PayPlans.GetOne(payPlanNum);
				if(!payPlan.IsDynamic || payPlan.IsClosed) {
					return new HttpResponseMessage(HttpStatusCode.Conflict) { Content=new StringContent("{\"status\":409,\"code\":\""+BillingChargesClient.CodeNotOpenDynamic+"\",\"detail\":\"\"}",
						Encoding.UTF8,"application/problem+json") };
				}
				PayPlanEdit.IssueChargesDueForDynamicPaymentPlans(new List<PayPlan> { payPlan },new LogWriter(LogLevel.Information,"PaymentPlan"));
				return Make(HttpStatusCode.OK,Activator.CreateInstance(ApiOperations.IssueDynamicPayPlanCharges.TypeResponse!)!);
			}

			private static PayPlanChargeList Project(long payPlanNum) {
				PayPlan payPlan=PayPlans.GetOne(payPlanNum);
				DynamicPaymentPlanModuleData dynamicPaymentPlanModuleData=PayPlanEdit.GetDynamicPaymentPlanModuleData(payPlan);
				List<PayPlanCharge> listCharges=PayPlanEdit.GetPayPlanChargesForDynamicPaymentPlanSchedule(payPlan,PayPlanEdit.GetPayPlanTerms(payPlan,dynamicPaymentPlanModuleData.ListPayPlanLinks),
					dynamicPaymentPlanModuleData.ListPayPlanChargesDb,dynamicPaymentPlanModuleData.ListPayPlanLinks,dynamicPaymentPlanModuleData.ListPaySplits);
				return new PayPlanChargeList { ServerDateTime=DateTimeOffset.Now,Items=listCharges.Where(x => x.PayPlanChargeNum==0 && !x.IsDownPayment).Select(x => new ApiPayPlanCharge {
					PayPlanNum=payPlanNum,ChargeDate=DateOnly.FromDateTime(x.ChargeDate),Principal=(decimal)x.Principal,Interest=(decimal)x.Interest,ProvNum=x.ProvNum,ClinicNum=x.ClinicNum,
					ProcNum=x.ProcNum,FKey=x.FKey,LinkType=x.LinkType.ToString(),IsOffset=x.IsOffset,ChargeType=nameof(PayPlanChargeType.Debit) }).ToList() };
			}
		}
	}
}
