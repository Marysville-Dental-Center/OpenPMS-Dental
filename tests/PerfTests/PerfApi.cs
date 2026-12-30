// READS-L5 (docs/specs/api-reads.md, section 15.2): the stand-in OpenPMS API of a measured start, in the test's process, as the service is not in the program's either: it answers with the lists of the
// synthetic database, read past the relay that counts the program's own trips. Nothing but the lists is read through it; the other areas stay on the database, as in the build that is measured.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsApi.Tests;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using TestProbeHost;

namespace PerfTests {
	///<summary>The program's side.</summary>
	internal static class PerfApiClient {
		///<summary>Before the program starts: arg is PerfApi.Arg.</summary>
		internal static void Connect(string arg) {
			string[] arrayArgs=ProbeText.SplitList(arg);
			X509Certificate2 x509Certificate2Client=X509CertificateLoader.LoadPkcs12(Convert.FromBase64String(arrayArgs[2]),"",X509KeyStorageFlags.UserKeySet);
			ApiAddress apiAddress=ApiAddress.Parse(arrayArgs[0]);
			ApiServerCertificateValidator apiServerCertificateValidator=new ApiServerCertificateValidator(
				new X509Certificate2Collection(X509CertificateLoader.LoadCertificate(Convert.FromBase64String(arrayArgs[1]))),TimeProvider.System);
			ApiConnection.TransportOverride=new ApiTransport(apiAddress,ApiHttp.CreateHttpClient(apiAddress,x509Certificate2Client,apiServerCertificateValidator,x => { }),apiServerCertificateValidator,
				x => { },true);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.ReferenceData;
		}
	}

	///<summary>The test's side.</summary>
	internal sealed class PerfApi:IDisposable {
		private readonly FakeApiServer _fakeApiServer;
		private readonly System.Threading.Timer _timer;
		private readonly object _lockPosition=new object();
		private readonly System.Diagnostics.Stopwatch _stopwatchPosition=System.Diagnostics.Stopwatch.StartNew();
		private int _countConnections;

		internal PerfApi(string dbName) {
			ApiTestKit.MakeCertificates();
			_fakeApiServer=ApiTestKit.StartServer();
			_fakeApiServer.Events=new FakeEventsApi();
			_timer=new System.Threading.Timer(x => TellPosition(),null,TimeSpan.FromMilliseconds(100),TimeSpan.FromMilliseconds(100));
			_fakeApiServer.Heartbeat=new ComputerHeartbeat { CompName=Environment.MachineName,SecondsBetween=60 };
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.FindSystemTimeZoneById("Pacific Standard Time"),true);//as FakeApiServer.TimeZone
			using MySqlConnection connection=PerfDb.Open(dbName);
			_fakeApiServer.ReferenceLists=ReadLists(connection);
			_fakeApiServer.ProgramStatus=ReadStatus(connection);
		}

		///<summary>For PerfApiClient.Connect: the address, the test CA and the test client certificate.</summary>
		internal string Arg => ProbeText.JoinList(new[] { _fakeApiServer.Address,Convert.ToBase64String(ApiTestKit.Pki.Ca.RawData),
			Convert.ToBase64String(ApiTestKit.Pki.Client.Export(X509ContentType.Pfx,"")) });

		///<summary>What the program asked, in the order it did: method and path without its query, the beginning of that, the bytes that came, and the stand-in's own time.</summary>
		internal List<(string call,string query,long bytes,double ms,DateTime received)> GetCalls() {
			return _fakeApiServer.GetRequests().Select(x => (x.Method+" "+x.PathAndQuery.Split('?')[0],string.Concat(x.PathAndQuery.SkipWhile(y => y!='?').Take(200)),(long)x.CountBytesAnswered,x.MsAnswer,x.DateTimeReceived)).ToList();
		}

		///<summary>"Up to N" as the service says it: when a stream is opened, then every 5 seconds. A program that asked for it takes nothing else as a sign of life: without it the stream is
		///opened anew after 15 seconds and the lists are read once more, in the middle of what is measured.</summary>
		private void TellPosition() {
			lock(_lockPosition) {
				int count=_fakeApiServer.Events.GetConnections().Count;
				if(count==0 || (count==_countConnections && _stopwatchPosition.Elapsed<TimeSpan.FromSeconds(5))) {
					return;
				}
				_countConnections=count;
				_stopwatchPosition.Restart();
				_fakeApiServer.Events.SendPosition("perf",1);
			}
		}

		public void Dispose() {
			PracticeClock.FuncGetPracticeTimeOverride=null;
			_timer.Dispose();
			_fakeApiServer.Dispose();
		}

		private static FakeReferenceDataApi ReadLists(MySqlConnection connection) {
			FakeReferenceDataApi fakeReferenceDataApi=new FakeReferenceDataApi();
			foreach(ApiReferenceList apiReferenceList in ApiReferenceLists.All) {
				DataTable table=GetTable(connection,"SELECT * FROM `"+apiReferenceList.Table.TableName+"`"+(apiReferenceList.Name=="WikiPages" ? " WHERE PageTitle='_Master'" : ""));
				MethodInfo methodInfo=typeof(OpenPmsDentalBusiness.Crud.PrefCrud).Assembly.GetType("OpenPmsDentalBusiness.Crud."+apiReferenceList.Table.TypeRow.Name+"Crud",throwOnError:true)!
					.GetMethod("TableToList",BindingFlags.Public|BindingFlags.Static,new[] { typeof(DataTable) })!;
				IEnumerable<TableBase> enumerableRows=((System.Collections.IEnumerable)methodInfo.Invoke(null,new object[] { table })!).Cast<TableBase>();
				if(apiReferenceList.Table.TypeRow==typeof(Pref)) {
					enumerableRows=enumerableRows.Cast<Pref>().Where(x => !apiReferenceList.RowsLeftOut.Contains(x.PrefName)
						&& (apiReferenceList.OnlyRows.Count==0 || apiReferenceList.OnlyRows.Contains(x.PrefName)));
				}
				fakeReferenceDataApi.DictRows[apiReferenceList.Name]=new JsonArray(enumerableRows.Select(x => (JsonNode?)ApiRowValues.ToJson(apiReferenceList.Table,x)).ToArray());
			}
			return fakeReferenceDataApi;
		}

		private static SystemProgramStatus ReadStatus(MySqlConnection connection) {
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.Ordinal);
			foreach(DataRow row in GetTable(connection,"SELECT PrefName,ValueString FROM preference").Rows) {
				dictValues[row["PrefName"].ToString()!]=row["ValueString"].ToString()!;
			}
			string? Get(string prefName) => dictValues.TryGetValue(prefName,out string? value) ? value : null;
			ReleaseIdentity? releaseIdentity=ForkReleases.ParseProgramVersion(Get(ForkVersions.PREF_FORK_PROGRAM_VERSION));
			return new SystemProgramStatus {
				DataBaseVersion=Get("DataBaseVersion"),ProgramVersion=Get("ProgramVersion"),SchemaLevel=Get(ForkVersions.PREF_FORK_SCHEMA_LEVEL),SchemaCompat=Get(ForkVersions.PREF_OD_SCHEMA_COMPAT),
				AdoptedFrom=Get(ForkVersions.PREF_FORK_ADOPTED_FROM),ReleaseVersion=releaseIdentity?.ReleaseVersion,BuildId=releaseIdentity?.BuildId,
				MigrationsApplied=(Get(ForkVersions.PREF_FORK_MIGRATIONS_APPLIED)??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).ToList(),
				ServerDateTime=DateTimeOffset.UtcNow,
			};
		}

		///<summary>As the program's own data layer has it: every column as text.</summary>
		private static DataTable GetTable(MySqlConnection connection,string command) {
			using MySqlCommand mySqlCommand=new MySqlCommand(command,connection);
			using MySqlDataReader reader=mySqlCommand.ExecuteReader();
			DataTable table=new DataTable();
			for(int i=0;i<reader.FieldCount;i++) {
				table.Columns.Add(reader.GetName(i));
			}
			while(reader.Read()) {
				DataRow row=table.NewRow();
				for(int i=0;i<reader.FieldCount;i++) {
					object value=reader.GetValue(i);
					row[i]=value is bool isTrue ? (isTrue ? "1" : "0") : value is DBNull ? "" : value is byte[] arrayBytes ? System.Text.Encoding.UTF8.GetString(arrayBytes) : value.ToString();
				}
				table.Rows.Add(row);
			}
			return table;
		}
	}
}
