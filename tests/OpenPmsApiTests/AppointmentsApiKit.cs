// MA-ROUTE-APPT (docs/specs/api-appointments.md, 7.1): what the tests of the appointments area share: a session to the fake API with the area routed, appointments,
// blockouts, views and laboratories served as the API serves them. No database exists in this suite, so a routed writer that touches one fails. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Procs;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public sealed class AppointmentsApiKit:IDisposable {
		private readonly ApiTransport _transport;
		private readonly bool _isPrefsFilled;
		public FakeApiServer Server { get; }
		public FakeRowsApi Rows { get; }
		public FakeSetupListsApi Api { get; }
		public List<string> ListLog { get; }=new List<string>();
		public List<long> ListProcNumsCompleted { get; }=new List<long>();

		public AppointmentsApiKit() {
			if(B.Prefs.DictIsNull()) {//no database, and a new Procedure asks for DxIcdVersion
				_isPrefsFilled=true;
				B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
			}
			Server=ApiTestKit.StartServer();
			Rows=new FakeRowsApi(ApiRowTables.Get<B.AppointmentRule>(),ApiRowTables.Get<B.Operatory>(),ApiRowTables.Get(typeof(B.AppointmentType)));
			Api=new FakeSetupListsApi();
			Server.Rows=Rows;
			Server.SetupLists=Api;
			_transport=ApiTestKit.CreateTransport(Server.Address,ListLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Appointments || x==ApiArea.Procedures;//switched on together
			ProcedureSaves.ActionRefreshMultiVisitsOverride=() => { };
			B.InventoryTracking.ProcCompleted+=ListProcNumsCompleted.Add;
			B.Security.CurUser=new B.Userod { UserNum=7,UserName="Example" };
			Server.ClearRequests();
		}

		public void Dispose() {
			B.Security.CurUser=null;
			B.InventoryTracking.ProcCompleted-=ListProcNumsCompleted.Add;
			ProcedureSaves.ActionRefreshMultiVisitsOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			if(_isPrefsFilled) {
				B.Prefs.ClearCache();
			}
			_transport.Dispose();
			Server.Dispose();
		}

		///<summary>A scheduled appointment as the program reads one: no text is null.</summary>
		public static B.Appointment MakeAppointment(long aptNum,Action<B.Appointment>? action=null) {
			B.Appointment appointment=new B.Appointment { AptNum=aptNum,PatNum=5,AptStatus=B.ApptStatus.Scheduled,Pattern="//XXXX//",Confirmed=19,Op=2,Note="",
				ProvNum=3,ProvHyg=0,AptDateTime=new DateTime(2026,12,28,9,0,0),ProcDescript="Exam",ProcsColored="",ProvBarText="",PatternSecondary="",ClinicNum=0,
				DateTStamp=new DateTime(2026,12,20,8,0,0) };
			action?.Invoke(appointment);
			return appointment;
		}

		public static string PathOf(long aptNum) {
			return "/appointments/"+aptNum.ToString(CultureInfo.InvariantCulture);
		}

		///<summary>The appointment stored, as the window or the schedule loaded it, and the copy the user changes.</summary>
		public (B.Appointment appointment,B.Appointment appointmentOld) Open(long aptNum=61,Action<B.Appointment>? action=null) {
			B.Appointment appointment=MakeAppointment(aptNum,action);
			Api.Documents[PathOf(aptNum)]=ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),appointment);
			return (appointment.Copy(),appointment);
		}

		///<summary>Someone else's change of one column.</summary>
		public void ChangeElsewhere(string path,string column,JsonNode? value) {
			Api.Documents[path][column]=value;
		}

		///<summary>An operation answered with AppointmentPlaced. action changes the stored appointment (of the path, of the body's AptNum, or a new one) and the answer.
		///An appointment that is stored needs its ETag, unless hasETag is false.</summary>
		public void ServePlaced(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject,JsonObject>? action=null,bool hasETag=true) {
			long GetAptNum(FakeSetupListsApi.Call call) {
				return call.Values.Length>0 ? long.Parse(call.Values[0],CultureInfo.InvariantCulture) : (long?)call.Body["AptNum"]??0;
			}
			Api.Serve(apiOperation,call => {
				long aptNum=GetAptNum(call);
				JsonObject jsonObject=(aptNum==0 ? ApiRowValues.ToJson(ApiRowTables.Get<B.Appointment>(),MakeAppointment(0)) : Api.Documents[PathOf(aptNum)]).DeepClone().AsObject();
				foreach(KeyValuePair<string,JsonNode?> keyValuePair in (call.Body["Appointment"] as JsonObject??call.Body).Where(x => jsonObject.ContainsKey(x.Key))) {
					jsonObject[keyValuePair.Key]=keyValuePair.Value?.DeepClone();
				}
				if(aptNum==0) {
					jsonObject["AptNum"]=Api.NextKey();
				}
				JsonObject answer=new JsonObject { ["Placement"]="Kept",["DeletedAptNums"]=new JsonArray(),["ProcNumsCompleted"]=new JsonArray(),
					["ProcNumsScheduled"]=new JsonArray(),["ProcNumsElsewhere"]=new JsonArray(),["Warnings"]=new JsonArray() };
				action?.Invoke(call,jsonObject,answer);
				Api.Documents[PathOf((long)jsonObject["AptNum"]!)]=jsonObject;
				answer["Appointment"]=jsonObject.DeepClone();
				return answer;
			},hasETag ? (Func<FakeSetupListsApi.Call,string>)(call => GetAptNum(call)==0 ? "" : PathOf(GetAptNum(call))) : null);
		}

		///<summary>A small save of one appointment, answered with it.</summary>
		public void ServeOne(ApiOperation apiOperation,Action<FakeSetupListsApi.Call,JsonObject>? action=null,bool hasETag=false) {
			Api.Serve(apiOperation,call => {
				JsonObject jsonObject=Api.Documents["/appointments/"+call.Values[0]];
				action?.Invoke(call,jsonObject);
				return jsonObject.DeepClone();
			},hasETag ? (Func<FakeSetupListsApi.Call,string>)(call => "/appointments/"+call.Values[0]) : null);
		}

		public static JsonArray Nums(params long[] arrayNums) {
			return new JsonArray(arrayNums.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray());
		}

		///<summary>The row of the schedule as it was drawn.</summary>
		public static DataRow MakeRowShown(B.Appointment appointment) {
			DataTable table=new DataTable();
			foreach(string column in new[] { "AptDateTime","Op","AptStatus" }) {
				table.Columns.Add(column);
			}
			DataRow dataRow=table.NewRow();
			dataRow["AptDateTime"]=appointment.AptDateTime.ToString(CultureInfo.CurrentCulture);
			dataRow["Op"]=appointment.Op.ToString(CultureInfo.InvariantCulture);
			dataRow["AptStatus"]=((int)appointment.AptStatus).ToString(CultureInfo.InvariantCulture);
			table.Rows.Add(dataRow);
			return dataRow;
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		public List<string> TakeRequests() {
			List<string> listRequests=Server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			Server.ClearRequests();
			return listRequests;
		}

		public void AssertRequests(params string[] arrayRequests) {
			CollectionAssert.AreEqual(arrayRequests,TakeRequests());
		}

		///<summary>The body of the last request that had one.</summary>
		public JsonObject GetBody() {
			return JsonNode.Parse(Server.GetRequests().Last(x => x.Body!="").Body)!.AsObject();
		}

		///<summary>The direct code ran: there is no database here, so it fails, and not as the API refuses.</summary>
		public static void AssertTouchesTheDatabase(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException) && !(ex is AssertFailedException)) {
				return;
			}
			Assert.Fail("The direct code did not run.");
		}

		///<summary>The node with its times as the practice's clock says them, whatever the zone of the computer the test runs on.</summary>
		public static JsonNode? WithoutZones(JsonNode? jsonNode) {
			return jsonNode==null ? null : JsonNode.Parse(Regex.Replace(jsonNode.ToJsonString(),@"(T\d\d:\d\d:\d\d)(\\u002B|[+-])\d\d:\d\d","$1"));
		}

		public void AssertNotLogged(string words) {
			Assert.IsFalse(ListLog.Any(x => x.Contains(words,StringComparison.Ordinal)),words);
		}
	}
}
