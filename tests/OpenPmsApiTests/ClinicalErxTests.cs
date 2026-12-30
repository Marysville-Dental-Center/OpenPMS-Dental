// The prescribing service through the OpenPMS API (docs/specs/api-chart-clinical.md, 4.18): the credentials that are given for as long as a user is signed in, and the server's own way to DoseSpot.
// Synthetic data only. Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class ClinicalErxTests {
		private const long NUM_ERX=4;
		private static readonly string[] _arraySecrets={ "sub-secret","clinic-secret","newcrop-secret","signed-in-code" };
		private ClinicalKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new ClinicalKit();
			B.Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames(typeof(B.PrefName)).Where(x => x!=nameof(B.PrefName.IntrospectionItems))//it is for tests of vendors, and not a number
				.Select(x => new B.Pref { PrefName=x,ValueString="0" }).ToList()));
			B.Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(new List<B.Program> { new B.Program { ProgramNum=NUM_ERX,ProgName=B.ProgramName.eRx.ToString(),ProgDesc="eRx",Enabled=true } },
				"Program"));
			FillProperties();
			_kit.Api.Serve(ApiOperations.ShowErxCredentials,call => (string?)call.Body["Service"]==ErxKeys.ServiceNewCrop
				? new JsonObject { ["Service"]="NewCrop",["Environment"]="Production",["PartnerName"]="partner",["AccountName"]="account",["Password"]="newcrop-secret",["AccountId"]="EXAMPLE1" }
				: new JsonObject { ["Service"]="DoseSpot",["Environment"]="Staging",["SubscriptionKey"]="sub-secret",["ClinicId"]=call.Body["ClinicNum"]!.ToString()+"00",["ClinicKey"]="clinic-secret" });
		}

		[TestCleanup]
		public void TestCleanup() {
			ErxKeys.Forget();
			List<string> listLog=_kit.ListLog;
			_kit.Dispose();
			foreach(string secret in _arraySecrets) {
				Assert.IsFalse(listLog.Any(x => x.Contains(secret)),"A credential in the log.");
			}
		}

		private static B.ProgramProperty MakeProperty(long key,string desc,string value,long clinicNum=0) {
			return new B.ProgramProperty { ProgramPropertyNum=key,ProgramNum=NUM_ERX,PropertyDesc=desc,PropertyValue=value,ComputerName="",ClinicNum=clinicNum };
		}

		private static void FillProperties(params B.ProgramProperty[] arrayProperties) {
			B.ProgramProperties.FillCacheFromTable(B.Crud.ProgramPropertyCrud.ListToTable(arrayProperties.ToList(),"ProgramProperty"));
		}

		private static void SetByServer(bool isByServer) {
			FillProperties(MakeProperty(1,ErxServer.PropThroughService,isByServer ? "1" : "0"));
		}

		private static FakeSetupListsApi.Refusal Refuse(int status,string code,string detail) {
			return new FakeSetupListsApi.Refusal(status,code,"A title",x => x["detail"]=detail);
		}

		#region The credentials
		[TestMethod]
		public void Credentials_AreAskedForOnce_AndForgottenAtLogOffAndWhenTheLinkIsReadAgain() {
			Assert.AreEqual("500",ErxKeys.GetDoseSpot(5).ClinicId);
			Assert.AreEqual("500",ErxKeys.GetDoseSpot(5).ClinicId);
			Assert.AreEqual("600",ErxKeys.GetDoseSpot(6).ClinicId,"No other clinic's.");
			Assert.AreEqual(2,_kit.TakeRequests().Count);
			Assert.IsNotNull(ErxKeys.FindDoseSpot("500","clinic-secret"));
			ErxKeys.Forget();
			Assert.IsNull(ErxKeys.FindDoseSpot("500","clinic-secret"));
			ErxKeys.GetDoseSpot(5);
			FillProperties();
			Assert.IsNull(ErxKeys.FindDoseSpot("500","clinic-secret"));
			ErxKeys.GetDoseSpot(5);
			B.Security.CurUser=new B.Userod { UserNum=8,UserName="Other" };
			ErxKeys.GetDoseSpot(5);
			CollectionAssert.AreEqual(new[] { "POST /rxpats/ErxCredentials","POST /rxpats/ErxCredentials","POST /rxpats/ErxCredentials" },_kit.TakeRequests(),"Another user asks for themselves.");
		}

		[TestMethod]
		public void Credentials_ThatComeAfterALogOff_AreNotKept() {
			_kit.Api.Serve(ApiOperations.ShowErxCredentials,call => {
				ErxKeys.Forget();
				return new JsonObject { ["Service"]="DoseSpot",["Environment"]="Production",["SubscriptionKey"]="sub-secret",["ClinicId"]="500",["ClinicKey"]="clinic-secret" };
			});
			Assert.AreEqual("500",ErxKeys.GetDoseSpot(5).ClinicId);
			Assert.IsNull(ErxKeys.FindDoseSpot("500","clinic-secret"));
		}

		[TestMethod]
		public void NotSetUp_IsSaidInTheServicesWords_AndNotAskedForEveryPatient() {
			_kit.Api.Serve(ApiOperations.ShowErxCredentials,call => throw Refuse(409,"not_configured","DoseSpot is not set up for this clinic. Missing: the clinic key."));
			for(int i=0;i<2;i++) {
				ApiException apiException=Assert.Throws<ApiException>(() => ErxKeys.GetDoseSpot(5));
				Assert.AreEqual("DoseSpot is not set up for this clinic. Missing: the clinic key.",ErxServer.GetText(apiException));
			}
			Assert.AreEqual(1,_kit.TakeRequests().Count);
			FillProperties();
			Assert.Throws<ApiException>(() => ErxKeys.GetDoseSpot(5));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void DoseSpot_IsReachedWithWhatTheApiGave() {
			B.DoseSpot.GetClinicIdAndKey(5,"77",null,null,out string clinicId,out string clinicKey);
			Assert.AreEqual("500",clinicId);
			B.DoseSpotCredentials doseSpotCredentials=B.DoseSpotCredentials.FromConfig(clinicId,clinicKey,"77");
			Assert.AreEqual(B.DoseSpotConfig.UrlApiStaging,doseSpotCredentials.ApiBaseUrl);
			Assert.AreEqual("sub-secret",doseSpotCredentials.SubscriptionKey);
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}

		[TestMethod]
		public void NewCrop_IsReachedWithWhatTheApiGave_AndSaysWhyNot() {
			B.NewCropConfig newCropConfig=B.NewCropConfig.Load();
			Assert.AreEqual("newcrop-secret",newCropConfig.Password);
			Assert.IsTrue(newCropConfig.IsConfigured());
			ErxKeys.Forget();
			_kit.Api.Serve(ApiOperations.ShowErxCredentials,call => throw Refuse(409,"not_configured","NewCrop is not set up. Missing: the password."));
			newCropConfig=B.NewCropConfig.Load();
			Assert.IsFalse(newCropConfig.IsConfigured());
			Assert.AreEqual("NewCrop is not set up. Missing: the password.",newCropConfig.GetNotConfiguredMessage());
		}
		#endregion The credentials

		#region Which way
		[TestMethod]
		public void TheSettingCounts_OnlyWhileTheAreaIsTheApis() {
			SetByServer(true);
			Assert.IsTrue(ErxServer.IsByServer());
			SetByServer(false);
			Assert.IsFalse(ErxServer.IsByServer());
			SetByServer(true);
			ApiRouting.FuncIsRoutedOverride=null;
			Assert.IsFalse(ErxServer.IsByServer());
			Assert.IsTrue(ErxServer.MayAskByItself(false),"Read from the database, as before.");
		}

		///<summary>READS-CLINICAL: with the area read through the API there is no other way, whatever the setting says or the API answers.</summary>
		[TestMethod]
		public void WithTheAreaReadThroughTheApi_OnlyTheServerAsks() {
			SetByServer(false);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
			try {
				Assert.IsTrue(ErxServer.IsAlwaysByServer() && ErxServer.IsByServer());
				ApiException apiException=new ApiException("refreshErx",409,ErxServer.CodeNotByServer,"","The other way.");
				int count=0;
				Assert.Throws<ApiException>(() => ErxServer.Run(() => throw apiException,() => count++));
				Assert.AreEqual(0,count);
				Assert.IsFalse(ErxServer.IsOtherWay(apiException));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.IsFalse(ErxServer.IsAlwaysByServer() || ErxServer.IsByServer());
		}

		[TestMethod]
		public void ASettingChangedElsewhere_TakesTheOtherWay_Once() {
			foreach(bool isByServer in new[] { true,false }) {
				SetByServer(isByServer);
				List<string> listDone=new List<string>();
				ApiException apiException=new ApiException("refreshErx",409,isByServer ? ErxServer.CodeNotByServer : ErxServer.CodeByServer,"","The other way.");
				ErxServer.Run(() => {
					listDone.Add("server");
					if(isByServer) {
						throw apiException;
					}
				},() => {
					listDone.Add("program");
					if(!isByServer) {
						throw apiException;
					}
				});
				CollectionAssert.AreEqual(isByServer ? new[] { "server","program" } : new[] { "program","server" },listDone);
				Assert.IsTrue(ErxServer.IsOtherWay(apiException));
			}
			SetByServer(true);
			int count=0;
			Assert.Throws<ApiException>(() => ErxServer.Run(() => throw new ApiException("refreshErx",409,ErxServer.CodeOff,"","Off."),() => count++));
			Assert.AreEqual(0,count,"Another refusal is no reason for the other way.");
		}
		#endregion Which way

		#region Calls
		[TestMethod]
		public void Refresh_ShowsRedOnlyForWhatStaffCanActOn_AndGivesTheNewPrescriptions() {
			_kit.Api.Serve(ApiOperations.RefreshErx,call => new JsonObject { ["IsChanged"]=true,["CountsStatus"]="Asked",["PatientStatus"]="Asked",
				["Counts"]=new JsonObject { ["RefillRequests"]=2,["TransactionErrors"]=1,["PendingPrescriptions"]=0,["AsOf"]="2026-03-04T10:00:00Z" },
				["Prescriptions"]=new JsonObject { ["Changed"]=true,["DeletedRxNums"]=new JsonArray(),["StoppedMedicationPatNums"]=new JsonArray(),["New"]=new JsonArray(
					new JsonObject { ["ExternalId"]="1001",["MedicationPatNum"]=61,["RxNum"]=51 },
					new JsonObject { ["ExternalId"]="DS_PatientReported2",["MedicationPatNum"]=62,["RxNum"]=null,["IsControlled"]=true }) } });
			ErxRefreshed erxRefreshed=ErxServer.Refresh(5,3,true);
			ClinicalKit.AssertJson("{\"PatNum\":5,\"ClinicNum\":3,\"IsForced\":true}",_kit.GetBody());
			Assert.IsFalse(ErxServer.IsRed(erxRefreshed));
			List<long> listAsked=new List<long>();
			List<B.RxPat> listRxPats=ErxServer.GetNew(5,erxRefreshed,x => {
				listAsked.AddRange(x);
				return new List<B.RxPat> { new B.RxPat { RxNum=51,PatNum=5 } };
			});
			CollectionAssert.AreEqual(new long[] { 51 },listAsked);
			Assert.AreEqual(2,listRxPats.Count);
			Assert.IsTrue(listRxPats[1].IsControlled);
			Assert.AreEqual(5,listRxPats[1].PatNum);
			foreach(string status in new[] { "Asked","NotDue","NotConfigured","NotAllowed","Paused" }) {
				Assert.IsFalse(ErxServer.IsRed(new ErxRefreshed { CountsStatus=status,PatientStatus=status }),status);
			}
			foreach(string status in new[] { "Incomplete","Rejected","Unreachable","Failed" }) {
				Assert.IsTrue(ErxServer.IsRed(new ErxRefreshed { CountsStatus="NotDue",PatientStatus=status }),status);
				Assert.IsTrue(ErxServer.IsRed(new ErxRefreshed { CountsStatus=status,PatientStatus="Asked" }),status);
			}
			Assert.AreEqual(0,ErxServer.GetNew(5,new ErxRefreshed(),x => throw new AssertFailedException("Nothing to read.")).Count);
		}

		[TestMethod]
		public void OpenPage_GivesAnAddressOfDoseSpotOnly() {
			string url="https://my.staging.dosespot.com/LoginSingleSignOn.aspx?b=2&code=signed-in-code";
			_kit.Api.Serve(ApiOperations.OpenErxPage,call => new JsonObject { ["Url"]=url });
			Assert.AreEqual(url,ErxServer.OpenPage(5,3,ErxServer.PagePatient,9));
			ClinicalKit.AssertJson("{\"PatNum\":5,\"ClinicNum\":3,\"Page\":\"Patient\",\"ProvNum\":9}",_kit.GetBody());
			ErxServer.OpenPage(5,3,ErxServer.PageRefillsErrors,0);
			Assert.IsFalse(_kit.GetBody().ContainsKey("ProvNum"));
			foreach(string wrong in new[] { "https://dosespot.example.com/?code=signed-in-code","http://my.dosespot.com/?code=signed-in-code","https://my.dosespot.com@example.com/","" }) {
				url=wrong;
				ApiException apiException=Assert.Throws<ApiException>(() => ErxServer.OpenPage(5,3,ErxServer.PagePatient,9),wrong);
				Assert.IsFalse(apiException.ToString().Contains("signed-in-code"));
			}
		}

		[TestMethod]
		public void OpenPage_TellsWhatIsMissing() {
			_kit.Api.Serve(ApiOperations.OpenErxPage,call => throw new FakeSetupListsApi.Refusal(422,"erx_incomplete","A title",x => {
				x["detail"]="DoseSpot cannot be opened yet.";
				x["errors"]=new JsonArray(new JsonObject { ["field"]="Patient.Zip",["code"]="required",["message"]="The patient has no zip code." });
			}));
			ApiException apiException=Assert.Throws<ApiException>(() => ErxServer.OpenPage(5,3,ErxServer.PagePatient,9));
			Assert.AreEqual("DoseSpot cannot be opened yet.\r\nThe patient has no zip code.",ErxServer.GetText(apiException));
		}

		[TestMethod]
		public void TheClinicsTest_SendsOnlyWhatIsNotStored() {
			B.DoseSpotCredentials stored=new B.DoseSpotCredentials { SubscriptionKey="sub-secret",ClinicId="500",ClinicKey="clinic-secret" };
			_kit.Api.Serve(ApiOperations.TestErxClinic,call => new JsonObject { ["IsAccepted"]=false,["Reason"]="The clinic key was not accepted." });
			B.DoseSpotCredentials shown=new B.DoseSpotCredentials { SubscriptionKey="sub-secret",ClinicId="501",ClinicKey="clinic-secret" };
			Assert.IsFalse(ErxServer.TestClinic(ErxServer.MakeTest(5,shown,B.DoseSpotEnvironment.Staging,stored,B.DoseSpotEnvironment.Staging),out string reason));
			Assert.AreEqual("The clinic key was not accepted.",reason);
			ClinicalKit.AssertJson("{\"ClinicNum\":5,\"ClinicId\":\"501\"}",_kit.GetBody());
			TestErxClinicRequest testErxClinicRequest=ErxServer.MakeTest(5,stored,B.DoseSpotEnvironment.Production,stored,B.DoseSpotEnvironment.Staging);
			Assert.AreEqual("Production",testErxClinicRequest.Environment);
			Assert.AreEqual("sub-secret",testErxClinicRequest.SubscriptionKey,"The API sends no stored key to another environment.");
			Assert.AreEqual("clinic-secret",testErxClinicRequest.ClinicKey);
			Assert.IsNull(testErxClinicRequest.ClinicId);
		}

		[TestMethod]
		public void RegisteringAClinic_IsSentOnce_AndShowsWhy() {
			_kit.Api.Serve(ApiOperations.RegisterErxClinic,call => throw Refuse(502,"erx_unreachable","DoseSpot did not answer. Look there before you try again."));
			ApiException apiException=Assert.Throws<ApiException>(() => ErxServer.RegisterClinic(5));
			Assert.AreEqual("DoseSpot did not answer. Look there before you try again.",ErxServer.GetText(apiException));
			CollectionAssert.AreEqual(new[] { "POST /rxpats/ErxClinic" },_kit.TakeRequests());
			_kit.Api.Serve(ApiOperations.RegisterErxClinic,call => null);
			_kit.Api.CountAnswersToLose=1;
			Assert.Throws<ApiException>(() => ErxServer.RegisterClinic(5));
			Assert.AreEqual(1,_kit.TakeRequests().Count);
		}
		#endregion Calls

		///<summary>Registering a clinic stores its ID and key at once. eRx Setup's own list had the blank ones still, and its Save put them back when the clinic's window was cancelled.</summary>
		[TestMethod]
		public void ARegisteredClinic_KeepsItsIdAndKey_WhenERxSetupIsSaved() {
			List<B.ProgramProperty> listShown=new List<B.ProgramProperty> { MakeProperty(11,B.Erx.PropertyDescs.ClinicID,"",5),MakeProperty(12,B.Erx.PropertyDescs.ClinicKey,"",5),
				MakeProperty(13,B.Erx.PropertyDescs.ClinicID,"typed",6) };
			FillProperties(MakeProperty(11,B.Erx.PropertyDescs.ClinicID,"500",5),MakeProperty(12,B.Erx.PropertyDescs.ClinicKey,"stored-key",5),MakeProperty(13,B.Erx.PropertyDescs.ClinicID,"",6));
			B.DoseSpotConfig.TakeStored(listShown,5);
			CollectionAssert.AreEquivalent(new[] { "11:500","12:stored-key","13:typed" },listShown.Select(x => x.ProgramPropertyNum+":"+x.PropertyValue).ToArray());
		}
	}
}
