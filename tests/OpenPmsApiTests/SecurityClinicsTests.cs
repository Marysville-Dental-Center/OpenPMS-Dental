// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.8, 4.9 and 3.7): clinics, their own preferences, SSH host keys, replication servers, the Audit Trail's old entries and Database
// Maintenance's checks once they are routed, against the fake API. The bodies are read by the generated request types. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecurityClinicsTests {
		private const string PATH_WHOLE="/clinics/1/Whole";
		private const string SAVE="POST /clinics/Save";
		private SecurityKit _kit=null!;
		private Clinic _clinic=null!;
		private Clinic _clinicOld=null!;
		private ClinicEditRows _rows=null!;
		private ClinicEditRows _rowsOld=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			_clinicOld=new Clinic { ClinicNum=1,Abbr="A",Description="Clinic A",InsBillingProv=-1,ItemOrder=1,MedLabAccountNum="M1",TimeZone="Pacific Standard Time" };
			_clinic=_clinicOld.Copy();
			_rowsOld=MakeRows();
			_rows=MakeRows();
			StoreWhole();
			_kit.Api.Serve(ApiOperations.SaveClinic,call => new JsonObject { ["ClinicNum"]=call.Body["ClinicNum"]?.DeepClone()??9 },call => call.Body["ClinicNum"]==null ? "" : PATH_WHOLE);
		}

		[TestCleanup]
		public void TestCleanup() {
			ClinicPrefs.ClearCache();
			_kit.Dispose();
		}

		private static ClinicEditRows MakeRows() {
			return new ClinicEditRows { SpecialtyDefNums=new List<long> { 70 },DefaultBillingType=40,AutoReceiveNoAssign=true };
		}

		private JsonObject StoreWhole() {
			JsonObject jsonObject=new JsonObject { ["Clinic"]=ApiRowValues.ToJson(ApiRowTables.Get<Clinic>(),_clinicOld),["MedLabAccountNum"]="M1",["SpecialtyDefNums"]=new JsonArray(70),
				["DefaultBillingType"]=40,["IsBenefitToPatient"]=false,["AutoReceiveNoAssign"]=true };
			_kit.Api.Documents[PATH_WHOLE]=jsonObject;
			return jsonObject;
		}

		private bool Save() {
			return ClinicEdit.Save(this,_clinic,_clinicOld,_rows,_rowsOld);
		}

		#region Clinics
		[TestMethod]
		public void OnlyWhatChanged_IsSent() {
			Assert.IsFalse(Save());
			_kit.AssertRequests();
			_clinic.Phone="5035550100";
			_clinic.InsBillingProv=0;
			_clinic.ItemOrder=5;//reorderClinics'
			_clinic.MedLabAccountNum="M2";//the window does not show it
			_rows.SpecialtyDefNums=new List<long>();
			_rows.DefaultBillingType=0;
			_rows.IsBenefitToPatient=true;
			_rows.AutoReceiveNoAssign=null;
			Assert.IsTrue(Save());
			_kit.AssertBody("{'ClinicNum':1,'Clinic':{'InsBillingProv':null,'Phone':'5035550100'},'SpecialtyDefNums':[],'DefaultBillingType':null,'IsBenefitToPatient':true,'AutoReceiveNoAssign':null}");
			_kit.AssertRequests("GET "+PATH_WHOLE,SAVE);
			_rows=MakeRows();
			_clinic=_clinicOld.Copy();
			_clinic.MedLabAccountNum="";
			_rows.IsMedLabShown=true;
			Save();
			_kit.AssertBody("{'ClinicNum':1,'MedLabAccountNum':''}");
		}

		[TestMethod]
		public void ANewClinic_IsSentWhole_AndGetsItsNumber() {
			_clinic=new Clinic { Abbr="N",Description="New",IsMedicalOnly=true,InsBillingProv=-1 };
			_clinicOld=new Clinic();
			_rows=new ClinicEditRows();
			_rowsOld=new ClinicEditRows();
			Assert.IsTrue(Save());
			Assert.AreEqual(9,_clinic.ClinicNum);
			JsonObject jsonObject=_kit.GetBody();
			CollectionAssert.AreEqual(new[] { "Clinic" },jsonObject.Select(x => x.Key).ToList());
			JsonObject jsonObjectClinic=jsonObject["Clinic"]!.AsObject();
			Assert.AreEqual(-1,jsonObjectClinic["InsBillingProv"]!.GetValue<long>());
			Assert.IsFalse(jsonObjectClinic.ContainsKey("ItemOrder") || jsonObjectClinic.ContainsKey("IsConfirmEnabled"),"Refused with 400.");
			_kit.AssertRequests(SAVE);
		}

		[TestMethod]
		public void SomebodyElsesChange_OfTheSamePart_StopsTheSave() {
			JsonObject jsonObject=StoreWhole();
			jsonObject["Clinic"]!["Phone"]="5035550111";
			jsonObject["DefaultBillingType"]=41;
			_clinic.Phone="5035550100";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save());
			_clinic=_clinicOld.Copy();
			_rows.DefaultBillingType=42;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save());
			_rows=MakeRows();
			_clinic.City="Exampleton";
			Assert.IsTrue(Save(),"Another part.");
			//-1 is the treating provider, not a number of an old row: somebody chose the practice's default provider meanwhile.
			_clinic=_clinicOld.Copy();
			jsonObject=StoreWhole();
			jsonObject["Clinic"]!["InsBillingProv"]=null;
			_clinic.InsBillingProv=7;
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save());
		}

		[TestMethod]
		public void TheOrder_IsOneSave() {
			_kit.Api.Serve(ApiOperations.ReorderClinics,call => null);
			ClinicEdit.Reorder(this,new List<long> { 2,1,3 });
			_kit.AssertBody("{'ClinicNums':[2,1,3]}");
			_kit.AssertRequests("POST /clinics/Reorder");
		}
		#endregion Clinics

		#region A clinic's own preferences
		private void StorePrefs(params ClinicPref[] arrayClinicPrefs) {
			ClinicPrefs.FillCacheFromTable(OpenPmsDentalBusiness.Crud.ClinicPrefCrud.ListToTable(arrayClinicPrefs.ToList(),"ClinicPref"));
			_kit.Api.Serve(ApiOperations.SetClinicPrefs,call => new JsonObject { ["Changed"]=new JsonArray() });
		}

		[TestMethod]
		public void OnlyValuesThatDiffer_WithWhatWasShown() {
			StorePrefs();
			Dictionary<PrefName,string?> dictShown=new Dictionary<PrefName,string?> { [PrefName.SheetsDefaultRx]="5",[PrefName.SheetsDefaultChartModule]=null };
			Assert.IsFalse(ClinicPrefSaves.Set(this,1,new Dictionary<PrefName,string?> { [PrefName.SheetsDefaultRx]="5",[PrefName.SheetsDefaultTreatmentPlan]=null },dictShown,isAllSent:true));
			_kit.AssertRequests();
			Assert.IsTrue(ClinicPrefSaves.Set(this,1,new Dictionary<PrefName,string?> { [PrefName.SheetsDefaultRx]=null,[PrefName.SheetsDefaultChartModule]="7",
				[PrefName.SheetsDefaultTreatmentPlan]=null },dictShown));
			_kit.AssertBody("{'ClinicNum':1,'Items':[{'PrefName':'SheetsDefaultRx','ValueString':null,'ValueOld':'5'},{'PrefName':'SheetsDefaultChartModule','ValueString':'7','ValueOld':null}]}");
			_kit.AssertRequests("POST /clinicprefs/Set");
		}

		///<summary>Billing Defaults: an e-mail's text and its type go together, also when one of them changed, and the practice's values are asked for by taking the clinic's away.</summary>
		[TestMethod]
		public void BillingDefaults_OfAClinic_AreOneSave() {
			StorePrefs(new ClinicPref { ClinicPrefNum=1,ClinicNum=1,PrefName=PrefName.BillingEmailBodyText,ValueString="Text" },
				new ClinicPref { ClinicPrefNum=2,ClinicNum=1,PrefName=PrefName.BillingEmailType,ValueString="0" });
			BillingDefaultsSettings settingsOld=BillingDefaultsByClinic.GetSettings(1);
			BillingDefaultsSettings settings=settingsOld.Copy();
			settings.EmailBody="Other text";
			SaveWithoutDatabase(() => BillingDefaultsByClinic.SaveSettings(settings,settingsOld));
			_kit.AssertBody("{'ClinicNum':1,'Items':[{'PrefName':'BillingEmailBodyText','ValueString':'Other text','ValueOld':'Text'},{'PrefName':'BillingEmailType','ValueString':'0','ValueOld':'0'}]}");
			settings=settingsOld.Copy();
			settings.UsePracticeDefaults=true;
			SaveWithoutDatabase(() => BillingDefaultsByClinic.SaveSettings(settings,settingsOld));
			_kit.AssertBody("{'ClinicNum':1,'Items':[{'PrefName':'BillingEmailBodyText','ValueString':null,'ValueOld':'Text'},{'PrefName':'BillingEmailType','ValueString':null,'ValueOld':'0'}]}");
			_kit.AssertRequests("POST /clinicprefs/Set","POST /clinicprefs/Set");
		}

		[TestMethod]
		public void BillingOptions_OfAClinic_AreOneSave_WithTheRowsShown() {
			StorePrefs(new ClinicPref { ClinicPrefNum=1,ClinicNum=1,PrefName=PrefName.BillingExcludeInactive,ValueString="1" });
			//As the window showed them, before another computer changed one.
			List<ClinicPref> listShown=new List<ClinicPref> { new ClinicPref { ClinicPrefNum=1,ClinicNum=1,PrefName=PrefName.BillingExcludeInactive,ValueString="0" } };
			SaveWithoutDatabase(() => BillingOptionsClinicDefaults.SaveForClinic(1,new List<KeyValuePair<PrefName,string>> {
				new KeyValuePair<PrefName,string>(PrefName.BillingExcludeInactive,"1"),new KeyValuePair<PrefName,string>(PrefName.BillingAgeOfAccount,"30") },listShown));
			_kit.AssertBody("{'ClinicNum':1,'Items':[{'PrefName':'BillingExcludeInactive','ValueString':'1','ValueOld':'0'},{'PrefName':'BillingAgeOfAccount','ValueString':'30','ValueOld':null}]}");
		}

		///<summary>The cache is read again afterwards, from the database, which this suite does not have.</summary>
		private static void SaveWithoutDatabase(Action action) {
			try {
				action();
			}
			catch(Exception ex) when(!(ex is ApiException) && !(ex is UnitTestAssertException) && !(ex is InvalidOperationException && ex.Message.Contains("OpenPMS API"))) {
				//the read
			}
		}
		#endregion A clinic's own preferences

		#region Servers
		private static JsonObject MakeKey() {
			return new JsonObject { ["SshHostKeyNum"]=4,["Host"]="sftp.example.com",["Port"]=22,["KeyType"]="ssh-ed25519",["FingerprintSha256"]="AAA",["IsAccepted"]=false,["UserNum"]=7,
				["DateTStored"]="2026-12-25T10:00:00Z",["RefusedKeyType"]="",["RefusedFingerprintSha256"]="",["DateTRefused"]=null };
		}

		[TestMethod]
		public void AnSshKey_IsRecorded_AndAnUnknownServerIsNotTrusted_WithoutTheApi() {
			_kit.Api.Serve(ApiOperations.RecordSshHostKey,call => new JsonObject { ["Outcome"]="Stored",["SshHostKey"]=MakeKey() });
			SshHostKey sshHostKey=SshHostKeys.InsertFirstUse(" SFTP.example.com ",22,"ssh-ed25519","AAA");
			Assert.AreEqual((4L,"ssh-ed25519","AAA"),(sshHostKey.SshHostKeyNum,sshHostKey.KeyType,sshHostKey.FingerprintSha256));
			_kit.AssertBody("{'Host':'sftp.example.com','Port':22,'KeyType':'ssh-ed25519','FingerprintSha256':'AAA'}");
			_kit.AssertRequests("POST /sshhostkeys/Record");
			ApiRows.FuncGetSessionOverride=() => throw new ApiUnavailableException("createAuthSession","Not answering.");
			Assert.ThrowsExactly<ApiUnavailableException>(() => SshHostKeys.InsertFirstUse("sftp.example.com",22,"ssh-ed25519","AAA"),"SshHostKeyCheck closes the connection then.");
		}

		[TestMethod]
		public void AnSshKey_IsAcceptedAsSeen_AndRemoved() {
			_kit.Api.Serve(ApiOperations.AcceptSshHostKey,call => MakeKey());
			_kit.Api.Serve(ApiOperations.DeleteSshHostKey,call => null,call => "/sshhostkeys/4");
			_kit.Api.Documents["/sshhostkeys/4"]=MakeKey();
			SshHostKeys.AcceptRefusedKey(4,"ssh-rsa","BBB");
			_kit.AssertBody("{'RefusedKeyType':'ssh-rsa','RefusedFingerprintSha256':'BBB'}");
			SshHostKeys.Delete(4);
			_kit.AssertRequests("POST /sshhostkeys/4/Accept","GET /sshhostkeys/4","DELETE /sshhostkeys/4");
		}

		[TestMethod]
		public void ReplicationServers_WithTheOneForUserQueries() {
			JsonObject MakeServer() => new JsonObject { ["ReplicationServerNum"]=6,["Descript"]="New",["ServerId"]=2,["RangeStart"]=0,["RangeEnd"]=0,["AtoZpath"]="",["UpdateBlocked"]=false,
				["IsUserQueryServer"]=false };
			_kit.Api.Serve(ApiOperations.CreateReplicationServer,call => MakeServer());
			_kit.Api.Serve(ApiOperations.UpdateReplicationServer,call => MakeServer(),call => "/replicationservers/6");
			_kit.Api.Serve(ApiOperations.DeleteReplicationServer,call => null,call => "/replicationservers/6");
			_kit.Api.Serve(ApiOperations.SetReplicationRanges,call => null);
			_kit.Api.Documents["/replicationservers/6"]=MakeServer();
			ReplicationServer replicationServer=new ReplicationServer { Descript="New",ServerId=2,AtoZpath="" };
			ReplicationSaves.Save(this,replicationServer,new ReplicationServer(),true,false);
			Assert.AreEqual(6,replicationServer.ReplicationServerNum);
			_kit.AssertBody("{'Descript':'New','ServerId':2,'RangeStart':0,'RangeEnd':0,'AtoZpath':'','UpdateBlocked':false,'IsUserQueryServer':true}");
			ReplicationServer replicationServerOld=replicationServer.Copy();
			Assert.IsFalse(ReplicationSaves.Save(this,replicationServer,replicationServerOld,true,true));
			replicationServer.AtoZpath="Z:/images";
			Assert.IsTrue(ReplicationSaves.Save(this,replicationServer,replicationServerOld,false,true));
			_kit.AssertBody("{'AtoZpath':'Z:/images','IsUserQueryServer':false}");
			_kit.Api.Documents["/replicationservers/6"]["AtoZpath"]="elsewhere";
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ReplicationSaves.Save(this,replicationServer,replicationServerOld,true,true));
			ReplicationSaves.Delete(6);
			ReplicationSaves.SetRanges();
			_kit.AssertRequests("POST /replicationservers","GET /replicationservers/6","PUT /replicationservers/6","GET /replicationservers/6","GET /replicationservers/6","DELETE /replicationservers/6",
				"POST /replicationservers/SetRanges");
		}
		#endregion Servers

		#region Old entries and maintenance
		[TestMethod]
		public void OldEntries_GoInParts_UntilNoneIsLeft_OrSomebodyCancels() {
			Queue<(int count,bool isDone)> queueAnswers=new Queue<(int,bool)>(new[] { (100,false),(50,true),(100,false),(0,false) });
			_kit.Api.Serve(ApiOperations.DeleteOldSecurityLogs,call => {
				(int count,bool isDone)=queueAnswers.Dequeue();
				return new JsonObject { ["DeletedCount"]=count,["IsDone"]=isDone };
			});
			List<long> listProgress=new List<long>();
			Assert.AreEqual(150,OldSecurityLogs.DeleteUpTo(new DateTime(2025,1,31),listProgress.Add));
			CollectionAssert.AreEqual(new long[] { 0,100,150 },listProgress);
			_kit.AssertBody("{'DateTo':'2025-01-31'}");
			_kit.AssertRequests("POST /securitylogs/DeleteOld","POST /securitylogs/DeleteOld");
			using(CancellationTokenSource cancellationTokenSource=new CancellationTokenSource()) {
				using(ODCancellation.Use(cancellationTokenSource.Token)) {
					Assert.ThrowsExactly<OperationCanceledException>(() => OldSecurityLogs.DeleteUpTo(new DateTime(2025,1,31),count => {
						if(count==100) {
							cancellationTokenSource.Cancel();
						}
					}));
				}
			}
			_kit.AssertRequests("POST /securitylogs/DeleteOld");
			Assert.ThrowsExactly<ApiException>(() => OldSecurityLogs.DeleteUpTo(new DateTime(2025,1,31),x => { }),"It would never end.");
		}

		///<summary>503 not_set_up is a code of its own, with a sentence for people. Any other failure of the server keeps its detail to itself, though this area shows a refusal's.</summary>
		[TestMethod]
		public void OldEntries_AServerThatIsNotSetUp_SaysWhatHasToBeDone() {
			_kit.Api.Serve(ApiOperations.DeleteOldSecurityLogs,call => new JsonObject());
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"not_set_up","The server is not set up to delete Audit Trail entries",x => x["detail"]="Whoever runs the server has to prepare it once.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => OldSecurityLogs.DeleteUpTo(new DateTime(2025,1,31),x => { }));
			Assert.AreEqual("The server is not set up to delete Audit Trail entries\r\nWhoever runs the server has to prepare it once.",ClaimsAreaRouted.GetUserText(ex));
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(503,"busy","The server is busy",x => x["detail"]="Synthetic detail of a failure.");
			ex=Assert.ThrowsExactly<ApiException>(() => OldSecurityLogs.DeleteUpTo(new DateTime(2025,1,31),x => { }));
			Assert.AreEqual("The server is busy",ClaimsAreaRouted.GetUserText(ex));
		}

		[TestMethod]
		public void TheChecksFixes_AreTheApis_AndARefusalSaysSo() {
			_kit.Api.Serve(ApiOperations.RunSecurityMaintenanceCheck,call => new JsonObject { ["Check"]=call.Body["Check"]!.DeepClone(),["Mode"]="Fix",["NumberFound"]=2,["Log"]="Fixed: 2\r\n" });
			foreach((string check,Func<bool,DbmMode,string> func) in new (string,Func<bool,DbmMode,string>)[] { ("ClinicNumMissingInvalid",DatabaseMaintenances.ClinicNumMissingInvalid),
				("GroupPermissionInvalidNewerDays",DatabaseMaintenances.GroupPermissionInvalidNewerDays),("ProviderMissingFromDB",DatabaseMaintenances.ProviderMissingFromDB),
				("ProviderWithInvalidFeeSched",DatabaseMaintenances.ProviderWithInvalidFeeSched),("UserodInvalidClinicNum",DatabaseMaintenances.UserodInvalidClinicNum),
				("UserodInvalidRestrictedClinic",DatabaseMaintenances.UserodInvalidRestrictedClinic) })
			{
				Assert.AreEqual("Fixed: 2\r\n",func(true,DbmMode.Fix));
				_kit.AssertBody("{'Check':'"+check+"','Mode':'Fix','Verbose':true}");
				_kit.AssertRequests("POST /userods/MaintenanceCheck");
			}
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"not_granted","No.",x => x["detail"]="You need Setup.");
			Assert.AreEqual("UserodInvalidClinicNum: not fixed: You need Setup.\r\n",SecurityMaintenance.Run("UserodInvalidClinicNum",false));
			_kit.AssertBody("{'Check':'UserodInvalidClinicNum','Mode':'Fix'}");
			Assert.IsFalse(SecurityMaintenance.IsRouted(DbmMode.Check));
			WideArea wideArea=WideMaintenance.GetAreas(DbmMode.Fix).Single();
			Assert.AreEqual(ApiArea.Security,wideArea.Area);
			Assert.IsTrue(wideArea.HasTable("userod") && wideArea.HasTable("sshhostkey") && !wideArea.HasTable("securitylog"));
		}
		#endregion Old entries and maintenance
	}
}
